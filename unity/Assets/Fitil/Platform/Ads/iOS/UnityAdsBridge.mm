// Мост к SDK Unity Ads на iOS для UnityAdsDirect.Ios.cs (Unity Ads напрямую, без AdMob).
// SDK (под UnityAds) приходит с адаптером медиации AdMob (под GoogleMobileAdsMediationUnity) после «pod install».
// Без него мост собирается пустым: UADAvailable() == NO, и игра показывает рекламу через AdMob, как раньше.
#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>
#include <string.h>
#include <stdlib.h>

#if __has_include(<UnityAds/UnityAds.h>)
#import <UnityAds/UnityAds.h>
#define FITIL_HAS_UNITY_ADS 1
#endif

typedef void (*UADCallback)(int kind, int code, const char *placement, const char *message);
static UADCallback uadCallback = NULL;

static void UADSend(int kind, int code, NSString *placement, NSString *message)
{
    if (uadCallback) uadCallback(kind, code, placement ? placement.UTF8String : "", message ? message.UTF8String : "");
}

static char *UADCopy(NSString *s)
{
    if (s == nil) return NULL;
    const char *u = s.UTF8String;
    char *r = (char *)malloc(strlen(u) + 1);
    strcpy(r, u);
    return r;   // строку освобождает маршалинг IL2CPP
}

#ifdef FITIL_HAS_UNITY_ADS
@interface FitilUnityAdsDelegate : NSObject <UnityAdsInitializationDelegate, UnityAdsLoadDelegate, UnityAdsShowDelegate>
@end

@implementation FitilUnityAdsDelegate
- (void)initializationComplete { UADSend(1, 0, nil, nil); }
- (void)initializationFailed:(UnityAdsInitializationError)error withMessage:(NSString *)message { UADSend(2, (int)error, nil, message); }
- (void)unityAdsAdLoaded:(NSString *)placementId { UADSend(3, 0, placementId, nil); }
- (void)unityAdsAdFailedToLoad:(NSString *)placementId withError:(UnityAdsLoadError)error withMessage:(NSString *)message { UADSend(4, (int)error, placementId, message); }
- (void)unityAdsShowComplete:(NSString *)placementId withFinishState:(UnityAdsShowCompletionState)state { UADSend(5, state == kUnityShowCompletionStateCompleted ? 1 : 0, placementId, nil); }
- (void)unityAdsShowFailed:(NSString *)placementId withError:(UnityAdsShowError)error withMessage:(NSString *)message { UADSend(6, (int)error, placementId, message); }
- (void)unityAdsShowStart:(NSString *)placementId {}
- (void)unityAdsShowClick:(NSString *)placementId {}
@end

static FitilUnityAdsDelegate *uadDelegate = nil;

static FitilUnityAdsDelegate *UADDelegate()
{
    if (uadDelegate == nil) uadDelegate = [[FitilUnityAdsDelegate alloc] init];
    return uadDelegate;
}

// верхний экран приложения: показ ролика открывается поверх него
static UIViewController *UADTopController()
{
    UIWindow *window = nil;
    for (UIScene *scene in UIApplication.sharedApplication.connectedScenes)
    {
        if (![scene isKindOfClass:[UIWindowScene class]]) continue;
        for (UIWindow *w in ((UIWindowScene *)scene).windows) if (w.isKeyWindow) { window = w; break; }
        if (window) break;
    }
    if (window == nil) window = UIApplication.sharedApplication.windows.firstObject;
    UIViewController *vc = window.rootViewController;
    while (vc.presentedViewController) vc = vc.presentedViewController;
    return vc;
}
#endif

extern "C" {

bool UADAvailable()
{
#ifdef FITIL_HAS_UNITY_ADS
    return true;
#else
    return false;
#endif
}

char *UADVersion()
{
#ifdef FITIL_HAS_UNITY_ADS
    return UADCopy([UnityAds getVersion]);
#else
    return UADCopy(@"none");
#endif
}

void UADSetCallback(UADCallback cb) { uadCallback = cb; }

void UADInitialize(const char *gameId, bool testMode)
{
#ifdef FITIL_HAS_UNITY_ADS
    NSString *gid = [NSString stringWithUTF8String:gameId ? gameId : ""];
    dispatch_async(dispatch_get_main_queue(), ^{
        [UnityAds initialize:gid testMode:testMode initializationDelegate:UADDelegate()];
    });
#else
    UADSend(2, -1, nil, @"Unity Ads SDK is not in the Xcode project");
#endif
}

void UADLoad(const char *placement)
{
    NSString *p = [NSString stringWithUTF8String:placement ? placement : ""];
#ifdef FITIL_HAS_UNITY_ADS
    dispatch_async(dispatch_get_main_queue(), ^{ [UnityAds load:p loadDelegate:UADDelegate()]; });
#else
    UADSend(4, -1, p, @"Unity Ads SDK is not in the Xcode project");
#endif
}

void UADShow(const char *placement)
{
    NSString *p = [NSString stringWithUTF8String:placement ? placement : ""];
#ifdef FITIL_HAS_UNITY_ADS
    dispatch_async(dispatch_get_main_queue(), ^{
        UIViewController *vc = UADTopController();
        if (vc == nil) { UADSend(6, -1, p, @"no view controller"); return; }
        [UnityAds show:vc placementId:p showDelegate:UADDelegate()];
    });
#else
    UADSend(6, -1, p, @"Unity Ads SDK is not in the Xcode project");
#endif
}

// согласие по GDPR (Developer Consent API: gdpr.consent)
void UADSetGdprConsent(bool consent)
{
#ifdef FITIL_HAS_UNITY_ADS
    UADSMetaData *md = [[UADSMetaData alloc] init];
    [md set:@"gdpr.consent" value:consent ? @YES : @NO];
    [md commit];
#endif
}

// ответ окна согласия Google: UMP пишет его в NSUserDefaults по стандарту IAB TCF
int UADPrefInt(const char *key, int def)
{
    id v = [[NSUserDefaults standardUserDefaults] objectForKey:[NSString stringWithUTF8String:key]];
    if ([v isKindOfClass:[NSNumber class]]) return [v intValue];
    if ([v isKindOfClass:[NSString class]]) return [v intValue];
    return def;
}

char *UADPrefString(const char *key)
{
    id v = [[NSUserDefaults standardUserDefaults] objectForKey:[NSString stringWithUTF8String:key]];
    return [v isKindOfClass:[NSString class]] ? UADCopy(v) : UADCopy(@"");
}

}
