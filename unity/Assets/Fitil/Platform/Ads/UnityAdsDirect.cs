// Unity Ads напрямую, без медиации AdMob: rewarded и interstitial через родной Android SDK Unity Ads.
// Общий файл студии Protek Games, перенесён из Cat Exorcist (там этот путь работает в выпущенной сборке).
// От кода игры не зависит: ни своих классов, ни объектов на сцене.
//
// Что нужно в проекте:
//   1. Пакет com.google.ads.mobile.mediation.unity в Packages/manifest.json. Он приносит в сборку сам SDK
//      (com.unity3d.ads:unity-ads). Пакет Advertisement из Package Manager НЕ ставить: будет второй экземпляр SDK
//      и дубли классов при сборке. Поэтому вызовы идут через JNI.
//   2. Если включено сжатие кода (R8/Minify): правило  -keep class com.unity3d.ads.** { *; }
//   3. Окно согласия остаётся от Google UMP. Игра вызывает Start(...) после ответа игрока и передаёт
//      UnityAdsDirect.ConsentFromCmp(). Если окно Google не ответило вовсе, Start(null, ...): тогда Unity Ads
//      покажет игроку из Европы своё окно согласия.
//
// Плейсменты берутся из кабинета Unity (Monetization → Placements). Новый кабинет создаёт только
// bidding-плейсменты (BP_Rewarded_Android, BP_Interstitial_Android).
// Только Android. На других платформах Available() == false, и игра идёт своим прежним путём (AdMob).
using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Scripting;

namespace Protek.Ads
{
#if UNITY_ANDROID
    public sealed class UnityAdsDirect
    {
        /// <summary>Id Unity Ads в списке рекламных партнёров Google (Additional Consent), как в адаптере медиации.</summary>
        public const int GoogleProviderId = 3234;

        const string SdkClass = "com.unity3d.ads.UnityAds";

        readonly string gameId, rewardedUnit, interUnit;
        readonly bool testMode;
        AndroidJavaClass sdk;
        AndroidJavaObject activity;
        Action onReady;
        bool started, inited, initializing, showing;
        bool rewardedLoaded, rewardedLoading, interLoaded, interLoading;
        int initRetry, rewardedRetry, interRetry;
        string version = "?";
        // слушатели держим в полях, пока SDK может их вызвать
        AndroidJavaProxy initListener, rewardedLoadListener, interLoadListener, showListener;

        public string LastError { get; private set; } = "";

        /// <param name="interUnit">Пустая строка, если в игре нет рекламы между уровнями.</param>
        /// <param name="testMode">true — тестовая реклама Unity (сборки для команды).</param>
        public UnityAdsDirect(string gameId, string rewardedUnit, string interUnit, bool testMode)
        {
            this.gameId = gameId; this.rewardedUnit = rewardedUnit; this.interUnit = interUnit; this.testMode = testMode;
        }

        /// <summary>Есть ли SDK Unity Ads в сборке (он приходит с адаптером медиации).</summary>
        public static bool Available()
        {
            if (Application.platform != RuntimePlatform.Android) return false;
            try { using (new AndroidJavaClass(SdkClass)) return true; }
            catch (Exception) { return false; }
        }

        /// <summary>Строка для окна диагностики.</summary>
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

        // ---------------- главный поток и паузы. Ответы SDK приходят из потоков Android.
        static SynchronizationContext main;

        static void Post(Action a)
        {
            if (a == null) return;
            main.Post(_ => { try { a(); } catch (Exception e) { Debug.LogException(e); } }, null);
        }

        static void Later(double seconds, Action a) => Task.Delay(TimeSpan.FromSeconds(seconds)).ContinueWith(_ => Post(a));

        /// <summary>Повтор с паузой 2, 4 … 64 с.</summary>
        static void Retry(ref int attempt, Action load)
        {
            attempt = Math.Min(attempt + 1, 6);
            Later(Math.Pow(2, attempt), load);
        }

        /// <summary>Запуск SDK, вызывать из главного потока. gdprConsent: согласие игрока из Европы на персональную
        /// рекламу; null — не передаём (тогда Unity Ads решает сама: вне Европы ничего не спрашивает, в Европе
        /// показывает своё окно). ready вызывается один раз, когда SDK ответил (успехом или ошибкой).
        /// Бросает исключение, если SDK в сборке нет.</summary>
        public void Start(bool? gdprConsent, Action ready)
        {
            if (started) { ready?.Invoke(); return; }
            main = SynchronizationContext.Current;
            if (main == null) throw new InvalidOperationException("Start must be called from the Unity main thread");
            var cls = new AndroidJavaClass(SdkClass);
            using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) activity = up.GetStatic<AndroidJavaObject>("currentActivity");
            sdk = cls;
            started = true; onReady = ready;
            try { version = sdk.CallStatic<string>("getVersion") ?? "?"; } catch (Exception e) { Debug.LogException(e); }
            if (testMode) Debug.Log("Unity Ads: test mode");
            SetGdprConsent(gdprConsent);
            Initialize();
        }

        void Initialize()
        {
            initializing = true;
            initListener = new InitListener(
                () => { initializing = false; inited = true; initRetry = 0; Clear("init"); LoadRewarded(); LoadInter(); FireReady(); },
                (code, msg) =>
                {
                    initializing = false;
                    Fail("init", code + " " + msg);
                    FireReady(); // игра не ждёт рекламу
                    if (initRetry < 5) Retry(ref initRetry, Initialize);
                });
            try { sdk.CallStatic("initialize", activity, gameId, testMode, initListener); }
            catch (Exception e) { initializing = false; Fail("init", e.Message); FireReady(); }
        }

        void FireReady() { var cb = onReady; onReady = null; cb?.Invoke(); }

        /// <summary>Согласие по GDPR (Developer Consent API: MetaData gdpr.consent). Можно менять и после запуска,
        /// например когда игрок изменил ответ в настройках конфиденциальности.</summary>
        public void SetGdprConsent(bool? consent)
        {
            if (consent == null || activity == null) return;
            try
            {
                using (var md = new AndroidJavaObject("com.unity3d.ads.metadata.MetaData", activity))
                    if (md.Call<bool>("set", "gdpr.consent", consent.Value)) md.Call("commit");
            }
            catch (Exception e) { Fail("consent", e.Message); }
        }

        // ---------------- загрузка
        void Load(string unit, string where, out AndroidJavaProxy keep, Action<bool> done)
        {
            var l = new LoadListener(
                () => { Clear(where); done(true); },
                (code, msg) => { Fail(where, code + " " + msg); done(false); });
            keep = l;
            try
            {
                using (var options = new AndroidJavaObject("com.unity3d.ads.UnityAdsLoadOptions"))
                    sdk.CallStatic("load", unit, options, l);
            }
            catch (Exception e) { Fail(where, e.Message); done(false); }
        }

        void LoadRewarded()
        {
            if (!inited || rewardedLoading || rewardedLoaded || string.IsNullOrEmpty(rewardedUnit)) return;
            rewardedLoading = true;
            Load(rewardedUnit, "rewarded load", out rewardedLoadListener, ok =>
            {
                rewardedLoading = false; rewardedLoaded = ok;
                if (ok) rewardedRetry = 0; else Retry(ref rewardedRetry, LoadRewarded);
            });
        }

        void LoadInter()
        {
            if (!inited || interLoading || interLoaded || string.IsNullOrEmpty(interUnit)) return;
            interLoading = true;
            Load(interUnit, "inter load", out interLoadListener, ok =>
            {
                interLoading = false; interLoaded = ok;
                if (ok) interRetry = 0; else Retry(ref interRetry, LoadInter);
            });
        }

        // ---------------- показ
        public bool RewardedReady => inited && rewardedLoaded && !showing;
        public bool InterstitialReady => inited && interLoaded && !showing;
        /// <summary>Ролик за награду ещё грузится: игра может немного подождать его, а не отказывать сразу.</summary>
        public bool RewardedLoading => initializing || rewardedLoading;

        /// <summary>done(true) — ролик досмотрен до конца, можно выдавать награду.</summary>
        public void ShowRewarded(Action<bool> done)
        {
            if (!RewardedReady) { done(false); LoadRewarded(); return; }
            rewardedLoaded = false;
            Show(rewardedUnit, "rewarded show", completed => { done(completed); LoadRewarded(); });
        }

        /// <summary>closed вызывается всегда: после показа или сразу, если показать нечего.</summary>
        public void ShowInterstitial(Action closed)
        {
            if (!InterstitialReady) { closed?.Invoke(); LoadInter(); return; }
            interLoaded = false;
            Show(interUnit, "inter show", _ => { closed?.Invoke(); LoadInter(); });
        }

        void Show(string unit, string where, Action<bool> done)
        {
            showing = true;
            bool finished = false;
            Action<bool> onFocus = null;
            void Finish(bool completed)
            {
                if (finished) return;
                finished = true; showing = false;
                Application.focusChanged -= onFocus;
                done(completed);
            }
            // Страховка: игра вернулась на экран, а SDK так и не сообщил, чем кончился показ. Без неё игра осталась бы на паузе.
            onFocus = focused =>
            {
                if (!focused || finished) return;
                Later(5, () => { if (!finished) { Fail(where, "no callback from SDK"); Finish(false); } });
            };
            Application.focusChanged += onFocus;
            showListener = new ShowListener(
                completed => { Clear(where); Finish(completed); },
                (code, msg) => { Fail(where, code + " " + msg); Finish(false); });
            try
            {
                using (var options = new AndroidJavaObject("com.unity3d.ads.UnityAdsShowOptions"))
                    sdk.CallStatic("show", activity, unit, options, showListener);
            }
            catch (Exception e) { Fail(where, e.Message); Finish(false); }
        }

        // ---------------- согласие из окна Google UMP (оно пишет ответ в настройки устройства по стандарту IAB TCF)

        /// <summary>Что передать в Start и SetGdprConsent после ответа игрока в окне Google UMP.
        /// null — GDPR не действует или Unity Ads не было в списке партнёров окна (SDK решает сам);
        /// false — игрок отказал; true — согласился. Правила те же, что в адаптере Google для Unity Ads.</summary>
        public static bool? ConsentFromCmp()
        {
            if (ReadInt("IABTCF_gdprApplies", 0) != 1) return null;
            string purposes = ReadString("IABTCF_PurposeConsents", "");
            bool P(int n) => purposes.Length >= n && purposes[n - 1] == '1';
            // 1 — хранение и доступ к устройству, 7 — измерение эффективности рекламы
            if (!(P(1) && P(7))) return false;
            return AdditionalConsent(ReadString("IABTCF_AddtlConsent", ""), GoogleProviderId);
        }

        /// <summary>Партнёр вне реестра IAB в строке Google Additional Consent: «2~согласен.согласен~dv.показан.показан».
        /// true — игрок согласился, false — партнёр был показан в окне и игрок не согласился, null — неизвестно.</summary>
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

        static AndroidJavaObject Prefs()
        {
            using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var act = up.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var pm = new AndroidJavaClass("android.preference.PreferenceManager"))
                return pm.CallStatic<AndroidJavaObject>("getDefaultSharedPreferences", act);
        }
        static int ReadInt(string k, int def) { try { using (var p = Prefs()) return p.Call<int>("getInt", k, def); } catch (Exception) { return def; } }
        static string ReadString(string k, string def) { try { using (var p = Prefs()) return p.Call<string>("getString", k, def) ?? def; } catch (Exception) { return def; } }

        // ---------------- слушатели SDK. Методы вызывает Java по имени из своих потоков, поэтому всё уходит в главный поток.
        static string Code(AndroidJavaObject e)
        {
            try { return e != null ? e.Call<string>("name") : ""; }
            catch (Exception) { return "?"; }
        }

        [Preserve]
        sealed class InitListener : AndroidJavaProxy
        {
            readonly Action ok; readonly Action<string, string> fail;
            public InitListener(Action ok, Action<string, string> fail) : base("com.unity3d.ads.IUnityAdsInitializationListener") { this.ok = ok; this.fail = fail; }
            [Preserve] public void onInitializationComplete() => Post(ok);
            [Preserve] public void onInitializationFailed(AndroidJavaObject error, string message) { var c = Code(error); Post(() => fail(c, message ?? "")); }
        }

        [Preserve]
        sealed class LoadListener : AndroidJavaProxy
        {
            readonly Action ok; readonly Action<string, string> fail;
            public LoadListener(Action ok, Action<string, string> fail) : base("com.unity3d.ads.IUnityAdsLoadListener") { this.ok = ok; this.fail = fail; }
            [Preserve] public void onUnityAdsAdLoaded(string placementId) => Post(ok);
            [Preserve] public void onUnityAdsFailedToLoad(string placementId, AndroidJavaObject error, string message) { var c = Code(error); Post(() => fail(c, message ?? "")); }
        }

        [Preserve]
        sealed class ShowListener : AndroidJavaProxy
        {
            readonly Action<bool> done; readonly Action<string, string> fail;
            public ShowListener(Action<bool> done, Action<string, string> fail) : base("com.unity3d.ads.IUnityAdsShowListener") { this.done = done; this.fail = fail; }
            [Preserve] public void onUnityAdsShowFailure(string placementId, AndroidJavaObject error, string message) { var c = Code(error); Post(() => fail(c, message ?? "")); }
            [Preserve] public void onUnityAdsShowStart(string placementId) { }
            [Preserve] public void onUnityAdsShowClick(string placementId) { }
            [Preserve] public void onUnityAdsShowComplete(string placementId, AndroidJavaObject state) { bool completed = Code(state) == "COMPLETED"; Post(() => done(completed)); }
        }
    }
#elif !UNITY_IOS
    /// <summary>Вне Android и iOS прямого пути Unity Ads нет: реклама идёт через AdMob. iOS: UnityAdsDirect.Ios.cs.</summary>
    public sealed class UnityAdsDirect
    {
        public const int GoogleProviderId = 3234;
        public UnityAdsDirect(string gameId, string rewardedUnit, string interUnit, bool testMode) { }
        public static bool Available() => false;
        public string Status => "init=no";
        public string LastError => "";
        public void Start(bool? gdprConsent, Action ready) => throw new NotSupportedException();
        public void SetGdprConsent(bool? consent) { }
        public bool RewardedReady => false;
        public bool InterstitialReady => false;
        public bool RewardedLoading => false;
        public void ShowRewarded(Action<bool> done) => done(false);
        public void ShowInterstitial(Action closed) => closed?.Invoke();
        public static bool? ConsentFromCmp() => null;
        public static bool? AdditionalConsent(string ac, int providerId) => null;
    }
#endif
}
