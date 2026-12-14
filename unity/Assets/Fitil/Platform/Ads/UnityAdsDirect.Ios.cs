// Unity Ads напрямую на iOS: тот же класс, что и на Android (UnityAdsDirect.cs), но вызовы идут в мост на Objective-C
// Assets/Plugins/iOS/UnityAdsBridge.mm. Сам SDK (под UnityAds) приходит в проект Xcode с адаптером медиации
// com.google.ads.mobile.mediation.unity (под GoogleMobileAdsMediationUnity), после «pod install».
// Если SDK в проекте нет (мост собран без заголовка UnityAds.h), Available() == false и реклама идёт через AdMob.
// Согласие: окно Google UMP пишет ответ в NSUserDefaults по стандарту IAB TCF, читаем его так же, как на Android.
#if UNITY_IOS
using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using AOT;
using UnityEngine;

namespace Protek.Ads
{
    public sealed class UnityAdsDirect
    {
        public const int GoogleProviderId = 3234;

        // события моста: kind — что случилось, code — код ошибки SDK или 1/0 «досмотрен» для показа
        const int InitOk = 1, InitFail = 2, LoadOk = 3, LoadFail = 4, ShowDone = 5, ShowFail = 6;
        delegate void BridgeCallback(int kind, int code, string placement, string message);

        [DllImport("__Internal")] [return: MarshalAs(UnmanagedType.U1)] static extern bool UADAvailable();
        [DllImport("__Internal")] static extern string UADVersion();
        [DllImport("__Internal")] static extern void UADSetCallback(BridgeCallback cb);
        [DllImport("__Internal")] static extern void UADInitialize(string gameId, [MarshalAs(UnmanagedType.U1)] bool testMode);
        [DllImport("__Internal")] static extern void UADLoad(string placement);
        [DllImport("__Internal")] static extern void UADShow(string placement);
        [DllImport("__Internal")] static extern void UADSetGdprConsent([MarshalAs(UnmanagedType.U1)] bool consent);
        [DllImport("__Internal")] static extern int UADPrefInt(string key, int def);
        [DllImport("__Internal")] static extern string UADPrefString(string key);

        static UnityAdsDirect current;

        readonly string gameId, rewardedUnit, interUnit;
        readonly bool testMode;
        Action onReady;
        Action<bool> showDone;
        bool started, inited, initializing, showing;
        bool rewardedLoaded, rewardedLoading, interLoaded, interLoading;
        int initRetry, rewardedRetry, interRetry;
        string version = "?";

        public string LastError { get; private set; } = "";

        public UnityAdsDirect(string gameId, string rewardedUnit, string interUnit, bool testMode)
        {
            this.gameId = gameId; this.rewardedUnit = rewardedUnit; this.interUnit = interUnit; this.testMode = testMode;
        }

        /// <summary>Есть ли SDK Unity Ads в сборке.</summary>
        public static bool Available()
        {
            if (Application.platform != RuntimePlatform.IPhonePlayer) return false;
            try { return UADAvailable(); }
            catch (Exception) { return false; }
        }

        public string Status =>
            "init=" + (inited ? "ok" : started ? "pending" : "no") + " sdk=" + version + " unit=" + rewardedUnit
            + " rewarded=" + (RewardedReady ? "ready" : rewardedLoading ? "loading" : "none")
            + (string.IsNullOrEmpty(interUnit) ? "" : " inter=" + (InterstitialReady ? "ready" : interLoading ? "loading" : "none"))
            + (testMode ? " test" : "");

        void Fail(string where, string msg)
        {
            LastError = where + ": " + msg;
            Debug.LogWarning("Unity Ads " + LastError);
        }

        void Clear(string where) { if (LastError.StartsWith(where, StringComparison.Ordinal)) LastError = ""; }

        // ---------------- главный поток и паузы
        static SynchronizationContext main;

        static void Post(Action a)
        {
            if (a == null) return;
            main.Post(_ => { try { a(); } catch (Exception e) { Debug.LogException(e); } }, null);
        }

        static void Later(double seconds, Action a) => Task.Delay(TimeSpan.FromSeconds(seconds)).ContinueWith(_ => Post(a));

        static void Retry(ref int attempt, Action load)
        {
            attempt = Math.Min(attempt + 1, 6);
            Later(Math.Pow(2, attempt), load);
        }

        [MonoPInvokeCallback(typeof(BridgeCallback))]
        static void OnBridge(int kind, int code, string placement, string message)
        {
            var self = current;
            if (self == null || main == null) return;
            message = message ?? "";
            Post(() => self.Handle(kind, code, placement ?? "", message));
        }

        void Handle(int kind, int code, string placement, string message)
        {
            switch (kind)
            {
                case InitOk:
                    initializing = false; inited = true; initRetry = 0; Clear("init");
                    LoadRewarded(); LoadInter(); FireReady();
                    break;
                case InitFail:
                    initializing = false;
                    Fail("init", code + " " + message);
                    FireReady();
                    if (initRetry < 5) Retry(ref initRetry, Initialize);
                    break;
                case LoadOk:
                case LoadFail:
                {
                    bool ok = kind == LoadOk;
                    if (placement == rewardedUnit)
                    {
                        if (ok) Clear("rewarded load"); else Fail("rewarded load", code + " " + message);
                        rewardedLoading = false; rewardedLoaded = ok;
                        if (ok) rewardedRetry = 0; else Retry(ref rewardedRetry, LoadRewarded);
                    }
                    else if (placement == interUnit)
                    {
                        if (ok) Clear("inter load"); else Fail("inter load", code + " " + message);
                        interLoading = false; interLoaded = ok;
                        if (ok) interRetry = 0; else Retry(ref interRetry, LoadInter);
                    }
                    break;
                }
                case ShowDone:
                    Clear(placement == interUnit ? "inter show" : "rewarded show");
                    FinishShow(code == 1);
                    break;
                case ShowFail:
                    Fail(placement == interUnit ? "inter show" : "rewarded show", code + " " + message);
                    FinishShow(false);
                    break;
            }
        }

        /// <summary>Запуск SDK из главного потока, как на Android. Бросает исключение, если SDK в сборке нет.</summary>
        public void Start(bool? gdprConsent, Action ready)
        {
            if (started) { ready?.Invoke(); return; }
            main = SynchronizationContext.Current;
            if (main == null) throw new InvalidOperationException("Start must be called from the Unity main thread");
            if (!UADAvailable()) throw new InvalidOperationException("Unity Ads SDK is not in the Xcode project");
            current = this;
            UADSetCallback(OnBridge);
            started = true; onReady = ready;
            try { version = UADVersion() ?? "?"; } catch (Exception e) { Debug.LogException(e); }
            if (testMode) Debug.Log("Unity Ads: test mode");
            SetGdprConsent(gdprConsent);
            Initialize();
        }

        void Initialize()
        {
            initializing = true;
            try { UADInitialize(gameId, testMode); }
            catch (Exception e) { initializing = false; Fail("init", e.Message); FireReady(); }
        }

        void FireReady() { var cb = onReady; onReady = null; cb?.Invoke(); }

        public void SetGdprConsent(bool? consent)
        {
            if (consent == null || !started) return;
            try { UADSetGdprConsent(consent.Value); }
            catch (Exception e) { Fail("consent", e.Message); }
        }

        void LoadRewarded()
        {
            if (!inited || rewardedLoading || rewardedLoaded || string.IsNullOrEmpty(rewardedUnit)) return;
            rewardedLoading = true;
            try { UADLoad(rewardedUnit); }
            catch (Exception e) { rewardedLoading = false; Fail("rewarded load", e.Message); }
        }

        void LoadInter()
        {
            if (!inited || interLoading || interLoaded || string.IsNullOrEmpty(interUnit)) return;
            interLoading = true;
            try { UADLoad(interUnit); }
            catch (Exception e) { interLoading = false; Fail("inter load", e.Message); }
        }

        public bool RewardedReady => inited && rewardedLoaded && !showing;
        public bool InterstitialReady => inited && interLoaded && !showing;
        public bool RewardedLoading => initializing || rewardedLoading;

        public void ShowRewarded(Action<bool> done)
        {
            if (!RewardedReady) { done(false); LoadRewarded(); return; }
            rewardedLoaded = false;
            Show(rewardedUnit, completed => { done(completed); LoadRewarded(); });
        }

        public void ShowInterstitial(Action closed)
        {
            if (!InterstitialReady) { closed?.Invoke(); LoadInter(); return; }
            interLoaded = false;
            Show(interUnit, _ => { closed?.Invoke(); LoadInter(); });
        }

        Action<bool> onFocus;

        void Show(string unit, Action<bool> done)
        {
            showing = true;
            showDone = done;
            // Страховка, как на Android: игра вернулась на экран, а SDK так и не сообщил, чем кончился показ.
            onFocus = focused =>
            {
                if (!focused || showDone == null) return;
                var waiting = showDone;
                Later(5, () => { if (showDone == waiting) { Fail(unit == interUnit ? "inter show" : "rewarded show", "no callback from SDK"); FinishShow(false); } });
            };
            Application.focusChanged += onFocus;
            try { UADShow(unit); }
            catch (Exception e) { Fail(unit == interUnit ? "inter show" : "rewarded show", e.Message); FinishShow(false); }
        }

        void FinishShow(bool completed)
        {
            var cb = showDone;
            if (cb == null) return;
            showDone = null; showing = false;
            if (onFocus != null) { Application.focusChanged -= onFocus; onFocus = null; }
            cb(completed);
        }

        // ---------------- согласие из окна Google UMP (IAB TCF в NSUserDefaults), правила как на Android
        public static bool? ConsentFromCmp()
        {
            if (ReadInt("IABTCF_gdprApplies", 0) != 1) return null;
            string purposes = ReadString("IABTCF_PurposeConsents");
            bool P(int n) => purposes.Length >= n && purposes[n - 1] == '1';
            if (!(P(1) && P(7))) return false;
            return AdditionalConsent(ReadString("IABTCF_AddtlConsent"), GoogleProviderId);
        }

        public static bool? AdditionalConsent(string ac, int providerId)
        {
            if (string.IsNullOrEmpty(ac)) return null;
            var parts = ac.Split('~');
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) return null;
            string id = providerId.ToString(CultureInfo.InvariantCulture);
            if (v == 1)
                return parts.Length == 2 && Array.IndexOf(parts[1].Split('.'), id) >= 0 ? true : (bool?)null;
            if (v < 2 || parts.Length < 3) return null;
            var disclosed = parts[2].Split('.');
            if (disclosed[0] != "dv") return null;
            if (Array.IndexOf(parts[1].Split('.'), id) >= 0) return true;
            if (Array.IndexOf(disclosed, id, 1) >= 0) return false;
            return null;
        }

        static int ReadInt(string k, int def) { try { return UADPrefInt(k, def); } catch (Exception) { return def; } }
        static string ReadString(string k) { try { return UADPrefString(k) ?? ""; } catch (Exception) { return ""; } }
    }
}
#endif
