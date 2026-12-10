// Идентификаторы SDK. В репозитории их нет: репозиторий открытый, поэтому при сборке в GitHub они берутся
// из секретов репозитория (Fitil.EditorTools.SdkSetup) и кладутся в Resources/sdk_ids.json, которого нет в git.
// Без секретов остаются пробные рекламные блоки Google (показывают пробные ролики и денег не приносят),
// а Tenjin не запускается.
using System;
using UnityEngine;

namespace Fitil.Platform
{
    [Serializable]
    public sealed class SdkIdsData
    {
        public string admobRewardedAndroid = "";
        public string admobRewardedIos = "";
        public string tenjinKey = "";
    }

    public static class SdkIds
    {
        // пробные блоки Google «с вознаграждением»
        const string TestRewardedAndroid = "ca-app-pub-3940256099942544/5224354917";
        const string TestRewardedIos = "ca-app-pub-3940256099942544/1712485313";

        static SdkIdsData data;
        static SdkIdsData Data
        {
            get
            {
                if (data != null) return data;
                data = new SdkIdsData();
                try
                {
                    var file = Resources.Load<TextAsset>("sdk_ids");
                    if (file != null) JsonUtility.FromJsonOverwrite(file.text, data);
                }
                catch (Exception e) { Debug.LogWarning("sdk_ids: " + e.Message); }
                return data;
            }
        }

        static bool Ios => Application.platform == RuntimePlatform.IPhonePlayer;
        static bool Set(string id) => !string.IsNullOrWhiteSpace(id);

        /// <summary>Свои рекламные блоки вписаны: реклама настоящая. В пробной сборке (Development Build) всегда пробные блоки.</summary>
        public static bool OwnAds => !Debug.isDebugBuild && Set(Ios ? Data.admobRewardedIos : Data.admobRewardedAndroid);

        public static string AdMobRewarded => OwnAds ? (Ios ? Data.admobRewardedIos : Data.admobRewardedAndroid).Trim() : Ios ? TestRewardedIos : TestRewardedAndroid;

        // ---- Unity Ads напрямую, без AdMob (Android и iOS). Это не секреты: Game ID и плейсменты из кабинета Unity →
        // Monetization → Placements, у каждой платформы свои. Аккаунт AdMob студии заблокирован до начала января 2027:
        // пока AdsProvider = "unity", ролики идут через Unity Ads. Когда AdMob вернётся, поставить "admob" и выпустить
        // обновление. Пустой Game ID платформы — эта платформа остаётся на AdMob. iOS: 800522218 (Glory, 10.12.2026).
        public const string AdsProvider = "unity";
        public const string UnityGameIdAndroid = "800460557";
        public const string UnityRewardedAndroid = "BP_Rewarded_Android";
        public const string UnityGameIdIos = "800522218";
        public const string UnityRewardedIos = "BP_Rewarded_iOS";

        public static string UnityGameId => Ios ? UnityGameIdIos : UnityGameIdAndroid;
        public static string UnityRewarded => Ios ? UnityRewardedIos : UnityRewardedAndroid;

        public static bool UnityDirect => AdsProvider == "unity"
            && (Application.platform == RuntimePlatform.Android || Ios) && Set(UnityGameId);

        public static string TenjinKey => Set(Data.tenjinKey) ? Data.tenjinKey.Trim() : null;
    }
}
