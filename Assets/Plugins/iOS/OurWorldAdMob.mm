#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>
#import <objc/message.h>

// Native iOS Google Mobile Ads (v13+) + Google UMP (v3+) + Apple ATT bridge for OurWorldAdsManager.
// Uses dynamic ObjC runtime lookup (matching OurWorldAnalytics.mm & OurWorldCrashlytics.mm) so Xcode builds
// cleanly whether AdMobConfig.enabled is false (dormant, no SPM) or true (GoogleMobileAds SPM linked).

extern "C" void UnitySendMessage(const char* obj, const char* method, const char* msg);
extern "C" UIViewController* UnityGetGLViewController(void);

static NSString* sCallbackObject = @"OurWorld_AdsCallbackBridge";
static id sRewardedAd = nil;
static id sInterstitialAd = nil;
static UIView* sBannerView = nil;
static BOOL sSdkInitialized = NO;

static NSString* OWAdStr(const char* cstr) {
    if (cstr == NULL) return @"";
    NSString* s = [NSString stringWithUTF8String:cstr];
    return s != nil ? s : @"";
}

static void OWSendUnity(NSString* method, NSString* payload) {
    if (sCallbackObject == nil || method == nil) return;
    const char* obj = [sCallbackObject UTF8String];
    const char* m = [method UTF8String];
    const char* p = payload != nil ? [payload UTF8String] : "";
    UnitySendMessage(obj, m, p);
}

static UIViewController* OWRootVC(void) {
    UIViewController* vc = UnityGetGLViewController();
    if (vc != nil) return vc;
    for (UIScene* scene in [UIApplication sharedApplication].connectedScenes) {
        if ([scene isKindOfClass:[UIWindowScene class]]) {
            UIWindowScene* ws = (UIWindowScene*)scene;
            for (UIWindow* w in ws.windows) {
                if (w.isKeyWindow && w.rootViewController != nil) return w.rootViewController;
            }
        }
    }
    return nil;
}

static NSArray<NSString*>* OWParseCsv(const char* csv) {
    NSString* raw = OWAdStr(csv);
    if (raw.length == 0) return @[];
    NSMutableArray<NSString*>* list = [NSMutableArray array];
    for (NSString* part in [raw componentsSeparatedByString:@","]) {
        NSString* t = [part stringByTrimmingCharactersInSet:[NSCharacterSet whitespaceAndNewlineCharacterSet]];
        if (t.length > 0) [list addObject:t];
    }
    return list;
}

static int OWMapUmpConsentStatus(NSInteger umpStatus) {
    // UMP: 0=Unknown, 1=Required, 2=NotRequired, 3=Obtained
    // C# AdConsentStatus: 0=Unknown, 1=NotRequired, 2=Required, 3=Obtained
    switch (umpStatus) {
        case 2: return 1;
        case 1: return 2;
        case 3: return 3;
        default: return 0;
    }
}

static void OWEmitUmpConsent(id consentInfo) {
    if (consentInfo == nil) {
        OWSendUnity(@"OnNativeConsent", @"1|0|0");
        return;
    }
    NSInteger rawStatus = 0;
    BOOL canReq = NO;
    NSInteger privStatus = 0;
    SEL statusSel = NSSelectorFromString(@"consentStatus");
    SEL canReqSel = NSSelectorFromString(@"canRequestAds");
    SEL privSel = NSSelectorFromString(@"privacyOptionsRequirementStatus");
    if ([consentInfo respondsToSelector:statusSel]) {
        rawStatus = ((NSInteger (*)(id, SEL))objc_msgSend)(consentInfo, statusSel);
    }
    if ([consentInfo respondsToSelector:canReqSel]) {
        canReq = ((BOOL (*)(id, SEL))objc_msgSend)(consentInfo, canReqSel);
    }
    if ([consentInfo respondsToSelector:privSel]) {
        privStatus = ((NSInteger (*)(id, SEL))objc_msgSend)(consentInfo, privSel);
    }
    int mapped = OWMapUmpConsentStatus(rawStatus);
    int privFlag = (privStatus == 1) ? 1 : 0; // UMPPrivacyOptionsRequirementStatusRequired == 1
    OWSendUnity(@"OnNativeConsent", [NSString stringWithFormat:@"%d|%d|%d", mapped, canReq ? 1 : 0, privFlag]);
}

@interface OurWorldAdMobDelegate : NSObject
@property (nonatomic, assign) BOOL isRewarded;
@end

@implementation OurWorldAdMobDelegate

- (void)adWillPresentFullScreenContent:(id)ad {
    OWSendUnity(self.isRewarded ? @"OnNativeRewardedOpened" : @"OnNativeInterstitialOpened", @"");
}

- (void)adDidDismissFullScreenContent:(id)ad {
    OWSendUnity(self.isRewarded ? @"OnNativeRewardedClosed" : @"OnNativeInterstitialClosed", @"");
}

- (void)ad:(id)ad didFailToPresentFullScreenContentWithError:(NSError*)error {
    NSString* msg = error != nil ? [NSString stringWithFormat:@"%ld:%@", (long)error.code, error.localizedDescription] : @"PresentFailed";
    OWSendUnity(self.isRewarded ? @"OnNativeRewardedFailedToShow" : @"OnNativeInterstitialFailedToShow", msg);
}

- (void)bannerViewDidReceiveAd:(id)bannerView {
    if (sBannerView != nil) sBannerView.hidden = NO;
    OWSendUnity(@"OnNativeBannerLoaded", @"");
}

- (void)bannerView:(id)bannerView didFailToReceiveAdWithError:(NSError*)error {
    NSString* msg = error != nil ? [NSString stringWithFormat:@"%ld:%@", (long)error.code, error.localizedDescription] : @"BannerLoadFailed";
    OWSendUnity(@"OnNativeBannerFailedToLoad", msg);
}

- (void)bannerViewDidRecordClick:(id)bannerView {
    OWSendUnity(@"OnNativeBannerClicked", @"");
}

@end

static OurWorldAdMobDelegate* sRewardedDelegate = nil;
static OurWorldAdMobDelegate* sInterstitialDelegate = nil;
static OurWorldAdMobDelegate* sBannerDelegate = nil;

static void OWEnsureDelegates(void) {
    if (sRewardedDelegate == nil) {
        sRewardedDelegate = [OurWorldAdMobDelegate new];
        sRewardedDelegate.isRewarded = YES;
    }
    if (sInterstitialDelegate == nil) {
        sInterstitialDelegate = [OurWorldAdMobDelegate new];
        sInterstitialDelegate.isRewarded = NO;
    }
    if (sBannerDelegate == nil) {
        sBannerDelegate = [OurWorldAdMobDelegate new];
        sBannerDelegate.isRewarded = NO;
    }
}

extern "C" {

void OurWorld_AdMobSetCallbackObject(const char* gameObjectName) {
    @autoreleasepool {
        NSString* s = OWAdStr(gameObjectName);
        if (s.length > 0) sCallbackObject = s;
    }
}

void OurWorld_AdMobRequestConsent(bool tagUnderAge, bool debugEea, const char* testDevicesCsv) {
    NSArray<NSString*>* testDevices = OWParseCsv(testDevicesCsv);
    dispatch_async(dispatch_get_main_queue(), ^{
        @autoreleasepool {
            @try {
                Class infoCls = NSClassFromString(@"UMPConsentInformation");
                Class paramsCls = NSClassFromString(@"UMPRequestParameters");
                Class formCls = NSClassFromString(@"UMPConsentForm");
                if (infoCls == Nil || paramsCls == Nil || formCls == Nil) {
                    NSLog(@"[OurWorld AdMob] UMP SDK not linked in binary.");
                    OWSendUnity(@"OnNativeConsent", @"1|0|0");
                    return;
                }

                id info = ((id (*)(id, SEL))objc_msgSend)(infoCls, NSSelectorFromString(@"sharedInstance"));
                id params = [[paramsCls alloc] init];
                SEL tagSel = NSSelectorFromString(@"setTagForUnderAgeOfConsent:");
                if ([params respondsToSelector:tagSel]) {
                    ((void (*)(id, SEL, BOOL))objc_msgSend)(params, tagSel, tagUnderAge ? YES : NO);
                }

                if (debugEea) {
                    Class dbgCls = NSClassFromString(@"UMPDebugSettings");
                    if (dbgCls != Nil) {
                        id dbg = [[dbgCls alloc] init];
                        SEL geoSel = NSSelectorFromString(@"setGeography:");
                        if ([dbg respondsToSelector:geoSel]) {
                            ((void (*)(id, SEL, NSInteger))objc_msgSend)(dbg, geoSel, 1); // UMPDebugGeographyEEA
                        }
                        SEL devSel = NSSelectorFromString(@"setTestDeviceIdentifiers:");
                        if (testDevices.count > 0 && [dbg respondsToSelector:devSel]) {
                            ((void (*)(id, SEL, id))objc_msgSend)(dbg, devSel, testDevices);
                        }
                        SEL setDbgSel = NSSelectorFromString(@"setDebugSettings:");
                        if ([params respondsToSelector:setDbgSel]) {
                            ((void (*)(id, SEL, id))objc_msgSend)(params, setDbgSel, dbg);
                        }
                    }
                }

                SEL reqSel = NSSelectorFromString(@"requestConsentInfoUpdateWithParameters:completionHandler:");
                void (^updateDone)(NSError*) = ^(NSError* error) {
                    if (error != nil) {
                        NSLog(@"[OurWorld AdMob] UMP update error: %@", error.localizedDescription);
                        OWEmitUmpConsent(info);
                        return;
                    }
                    UIViewController* vc = OWRootVC();
                    SEL loadPresentSel = NSSelectorFromString(@"loadAndPresentIfRequiredFromViewController:completionHandler:");
                    if (vc != nil && [formCls respondsToSelector:loadPresentSel]) {
                        void (^formDone)(NSError*) = ^(NSError* formError) {
                            if (formError != nil) {
                                NSLog(@"[OurWorld AdMob] UMP form warning: %@", formError.localizedDescription);
                            }
                            OWEmitUmpConsent(info);
                        };
                        ((void (*)(id, SEL, UIViewController*, void (^)(NSError*)))objc_msgSend)(formCls, loadPresentSel, vc, formDone);
                    } else {
                        OWEmitUmpConsent(info);
                    }
                };
                ((void (*)(id, SEL, id, void (^)(NSError*)))objc_msgSend)(info, reqSel, params, updateDone);
            } @catch (NSException* ex) {
                NSLog(@"[OurWorld AdMob] RequestConsent exception: %@", ex.reason);
                OWSendUnity(@"OnNativeConsent", @"1|0|0");
            }
        }
    });
}

void OurWorld_AdMobShowPrivacyOptionsForm(void) {
    dispatch_async(dispatch_get_main_queue(), ^{
        @autoreleasepool {
            @try {
                Class formCls = NSClassFromString(@"UMPConsentForm");
                Class infoCls = NSClassFromString(@"UMPConsentInformation");
                UIViewController* vc = OWRootVC();
                SEL sel = NSSelectorFromString(@"presentPrivacyOptionsFormFromViewController:completionHandler:");
                if (formCls == Nil || vc == nil || ![formCls respondsToSelector:sel]) {
                    OWSendUnity(@"OnNativePrivacyFormClosed", @"PrivacyFormUnavailable");
                    return;
                }
                void (^done)(NSError*) = ^(NSError* err) {
                    if (infoCls != Nil) {
                        id info = ((id (*)(id, SEL))objc_msgSend)(infoCls, NSSelectorFromString(@"sharedInstance"));
                        OWEmitUmpConsent(info);
                    }
                    OWSendUnity(@"OnNativePrivacyFormClosed", err != nil ? err.localizedDescription : @"");
                };
                ((void (*)(id, SEL, UIViewController*, void (^)(NSError*)))objc_msgSend)(formCls, sel, vc, done);
            } @catch (NSException* ex) {
                OWSendUnity(@"OnNativePrivacyFormClosed", ex.reason ?: @"Exception");
            }
        }
    });
}

void OurWorld_AdMobRequestAtt(void) {
    dispatch_async(dispatch_get_main_queue(), ^{
        @autoreleasepool {
            @try {
                Class attCls = NSClassFromString(@"ATTrackingManager");
                if (attCls == Nil) {
                    OWSendUnity(@"OnNativeAtt", @"4"); // NotApplicable
                    return;
                }
                SEL statusSel = NSSelectorFromString(@"trackingAuthorizationStatus");
                NSUInteger status = ((NSUInteger (*)(id, SEL))objc_msgSend)(attCls, statusSel);
                if (status != 0) {
                    OWSendUnity(@"OnNativeAtt", [NSString stringWithFormat:@"%lu", (unsigned long)status]);
                    return;
                }
                SEL reqSel = NSSelectorFromString(@"requestTrackingAuthorizationWithCompletionHandler:");
                void (^done)(NSUInteger) = ^(NSUInteger newStatus) {
                    OWSendUnity(@"OnNativeAtt", [NSString stringWithFormat:@"%lu", (unsigned long)newStatus]);
                };
                ((void (*)(id, SEL, void (^)(NSUInteger)))objc_msgSend)(attCls, reqSel, done);
            } @catch (NSException* ex) {
                NSLog(@"[OurWorld AdMob] ATT request exception: %@", ex.reason);
                OWSendUnity(@"OnNativeAtt", @"4");
            }
        }
    });
}

void OurWorld_AdMobInitialize(const char* maxRating, bool tagChildDirected, bool tagUnderAge, const char* testDevicesCsv) {
    NSString* rating = OWAdStr(maxRating);
    NSArray<NSString*>* testDevices = OWParseCsv(testDevicesCsv);
    dispatch_async(dispatch_get_main_queue(), ^{
        @autoreleasepool {
            @try {
                if (sSdkInitialized) {
                    OWSendUnity(@"OnNativeInitialized", @"1|AlreadyInitialized");
                    return;
                }
                Class adsCls = NSClassFromString(@"GADMobileAds");
                if (adsCls == Nil) {
                    NSLog(@"[OurWorld AdMob] GADMobileAds not linked in binary.");
                    OWSendUnity(@"OnNativeInitialized", @"0|GoogleMobileAdsNotLinked");
                    return;
                }
                id shared = ((id (*)(id, SEL))objc_msgSend)(adsCls, NSSelectorFromString(@"sharedInstance"));
                SEL rcSel = NSSelectorFromString(@"requestConfiguration");
                if ([shared respondsToSelector:rcSel]) {
                    id rc = ((id (*)(id, SEL))objc_msgSend)(shared, rcSel);
                    if (rc != nil) {
                        SEL setRatingSel = NSSelectorFromString(@"setMaxAdContentRating:");
                        if (rating.length > 0 && [rc respondsToSelector:setRatingSel]) {
                            ((void (*)(id, SEL, NSString*))objc_msgSend)(rc, setRatingSel, rating);
                        }
                        if (tagChildDirected) {
                            SEL setChildSel = NSSelectorFromString(@"setTagForChildDirectedTreatment:");
                            if ([rc respondsToSelector:setChildSel]) {
                                ((void (*)(id, SEL, NSNumber*))objc_msgSend)(rc, setChildSel, @YES);
                            }
                        }
                        if (tagUnderAge) {
                            SEL setUnderSel = NSSelectorFromString(@"setTagForUnderAgeOfConsent:");
                            if ([rc respondsToSelector:setUnderSel]) {
                                ((void (*)(id, SEL, NSNumber*))objc_msgSend)(rc, setUnderSel, @YES);
                            }
                        }
                        SEL setDevSel = NSSelectorFromString(@"setTestDeviceIdentifiers:");
                        if (testDevices.count > 0 && [rc respondsToSelector:setDevSel]) {
                            ((void (*)(id, SEL, id))objc_msgSend)(rc, setDevSel, testDevices);
                        }
                    }
                }
                SEL startSel = NSSelectorFromString(@"startWithCompletionHandler:");
                void (^done)(id) = ^(id status) {
                    sSdkInitialized = YES;
                    OWSendUnity(@"OnNativeInitialized", @"1|OK");
                };
                ((void (*)(id, SEL, void (^)(id)))objc_msgSend)(shared, startSel, done);
            } @catch (NSException* ex) {
                NSLog(@"[OurWorld AdMob] Initialize exception: %@", ex.reason);
                OWSendUnity(@"OnNativeInitialized", [NSString stringWithFormat:@"0|%@", ex.reason ?: @"Exception"]);
            }
        }
    });
}

void OurWorld_AdMobLoadRewarded(const char* adUnitId) {
    NSString* unit = OWAdStr(adUnitId);
    dispatch_async(dispatch_get_main_queue(), ^{
        @autoreleasepool {
            @try {
                Class adCls = NSClassFromString(@"GADRewardedAd");
                Class reqCls = NSClassFromString(@"GADRequest");
                if (adCls == Nil || reqCls == Nil) {
                    OWSendUnity(@"OnNativeRewardedFailedToLoad", @"GoogleMobileAdsNotLinked");
                    return;
                }
                id req = ((id (*)(id, SEL))objc_msgSend)(reqCls, NSSelectorFromString(@"request"));
                SEL loadSel = NSSelectorFromString(@"loadWithAdUnitID:request:completionHandler:");
                void (^done)(id, NSError*) = ^(id ad, NSError* error) {
                    if (error != nil || ad == nil) {
                        sRewardedAd = nil;
                        NSString* msg = error != nil ? [NSString stringWithFormat:@"%ld:%@", (long)error.code, error.localizedDescription] : @"NullAd";
                        OWSendUnity(@"OnNativeRewardedFailedToLoad", msg);
                        return;
                    }
                    sRewardedAd = ad;
                    OWSendUnity(@"OnNativeRewardedLoaded", @"");
                };
                ((void (*)(id, SEL, NSString*, id, void (^)(id, NSError*)))objc_msgSend)(adCls, loadSel, unit, req, done);
            } @catch (NSException* ex) {
                sRewardedAd = nil;
                OWSendUnity(@"OnNativeRewardedFailedToLoad", ex.reason ?: @"Exception");
            }
        }
    });
}

bool OurWorld_AdMobShowRewarded(void) {
    if (sRewardedAd == nil) return false;
    id ad = sRewardedAd;
    sRewardedAd = nil;
    dispatch_async(dispatch_get_main_queue(), ^{
        @autoreleasepool {
            @try {
                OWEnsureDelegates();
                UIViewController* vc = OWRootVC();
                if (vc == nil) {
                    OWSendUnity(@"OnNativeRewardedFailedToShow", @"RootViewControllerUnavailable");
                    return;
                }
                SEL delSel = NSSelectorFromString(@"setFullScreenContentDelegate:");
                if ([ad respondsToSelector:delSel]) {
                    ((void (*)(id, SEL, id))objc_msgSend)(ad, delSel, sRewardedDelegate);
                }
                SEL presSel = NSSelectorFromString(@"presentFromRootViewController:userDidEarnRewardHandler:");
                void (^onReward)(void) = ^{
                    NSString* type = @"reward";
                    int amount = 1;
                    SEL rwSel = NSSelectorFromString(@"adReward");
                    if ([ad respondsToSelector:rwSel]) {
                        id rw = ((id (*)(id, SEL))objc_msgSend)(ad, rwSel);
                        if (rw != nil) {
                            SEL tSel = NSSelectorFromString(@"type");
                            SEL aSel = NSSelectorFromString(@"amount");
                            if ([rw respondsToSelector:tSel]) {
                                NSString* t = ((id (*)(id, SEL))objc_msgSend)(rw, tSel);
                                if (t.length > 0) type = t;
                            }
                            if ([rw respondsToSelector:aSel]) {
                                NSDecimalNumber* a = ((id (*)(id, SEL))objc_msgSend)(rw, aSel);
                                if (a != nil) amount = [a intValue];
                            }
                        }
                    }
                    OWSendUnity(@"OnNativeRewardedEarned", [NSString stringWithFormat:@"%@|%d", type, amount]);
                };
                ((void (*)(id, SEL, UIViewController*, void (^)(void)))objc_msgSend)(ad, presSel, vc, onReward);
            } @catch (NSException* ex) {
                OWSendUnity(@"OnNativeRewardedFailedToShow", ex.reason ?: @"Exception");
            }
        }
    });
    return true;
}

void OurWorld_AdMobLoadInterstitial(const char* adUnitId) {
    NSString* unit = OWAdStr(adUnitId);
    dispatch_async(dispatch_get_main_queue(), ^{
        @autoreleasepool {
            @try {
                Class adCls = NSClassFromString(@"GADInterstitialAd");
                Class reqCls = NSClassFromString(@"GADRequest");
                if (adCls == Nil || reqCls == Nil) {
                    OWSendUnity(@"OnNativeInterstitialFailedToLoad", @"GoogleMobileAdsNotLinked");
                    return;
                }
                id req = ((id (*)(id, SEL))objc_msgSend)(reqCls, NSSelectorFromString(@"request"));
                SEL loadSel = NSSelectorFromString(@"loadWithAdUnitID:request:completionHandler:");
                void (^done)(id, NSError*) = ^(id ad, NSError* error) {
                    if (error != nil || ad == nil) {
                        sInterstitialAd = nil;
                        NSString* msg = error != nil ? [NSString stringWithFormat:@"%ld:%@", (long)error.code, error.localizedDescription] : @"NullAd";
                        OWSendUnity(@"OnNativeInterstitialFailedToLoad", msg);
                        return;
                    }
                    sInterstitialAd = ad;
                    OWSendUnity(@"OnNativeInterstitialLoaded", @"");
                };
                ((void (*)(id, SEL, NSString*, id, void (^)(id, NSError*)))objc_msgSend)(adCls, loadSel, unit, req, done);
            } @catch (NSException* ex) {
                sInterstitialAd = nil;
                OWSendUnity(@"OnNativeInterstitialFailedToLoad", ex.reason ?: @"Exception");
            }
        }
    });
}

bool OurWorld_AdMobShowInterstitial(void) {
    if (sInterstitialAd == nil) return false;
    id ad = sInterstitialAd;
    sInterstitialAd = nil;
    dispatch_async(dispatch_get_main_queue(), ^{
        @autoreleasepool {
            @try {
                OWEnsureDelegates();
                UIViewController* vc = OWRootVC();
                if (vc == nil) {
                    OWSendUnity(@"OnNativeInterstitialFailedToShow", @"RootViewControllerUnavailable");
                    return;
                }
                SEL delSel = NSSelectorFromString(@"setFullScreenContentDelegate:");
                if ([ad respondsToSelector:delSel]) {
                    ((void (*)(id, SEL, id))objc_msgSend)(ad, delSel, sInterstitialDelegate);
                }
                SEL presSel = NSSelectorFromString(@"presentFromRootViewController:");
                ((void (*)(id, SEL, UIViewController*))objc_msgSend)(ad, presSel, vc);
            } @catch (NSException* ex) {
                OWSendUnity(@"OnNativeInterstitialFailedToShow", ex.reason ?: @"Exception");
            }
        }
    });
    return true;
}

void OurWorld_AdMobShowBanner(const char* adUnitId, int position) {
    NSString* unit = OWAdStr(adUnitId);
    dispatch_async(dispatch_get_main_queue(), ^{
        @autoreleasepool {
            @try {
                if (sBannerView != nil) {
                    [sBannerView removeFromSuperview];
                    sBannerView = nil;
                }
                Class bannerCls = NSClassFromString(@"GADBannerView");
                Class reqCls = NSClassFromString(@"GADRequest");
                UIViewController* vc = OWRootVC();
                if (bannerCls == Nil || reqCls == Nil || vc == nil || vc.view == nil) {
                    OWSendUnity(@"OnNativeBannerFailedToLoad", @"GoogleMobileAdsNotLinked");
                    return;
                }
                OWEnsureDelegates();

                BOOL isPad = ([[UIDevice currentDevice] userInterfaceIdiom] == UIUserInterfaceIdiomPad);
                CGFloat width = isPad ? 728.0 : 320.0;
                CGFloat height = isPad ? 90.0 : 50.0;
                UIView* banner = [[bannerCls alloc] initWithFrame:CGRectMake(0, 0, width, height)];
                banner.translatesAutoresizingMaskIntoConstraints = NO;
                banner.hidden = YES;

                SEL unitSel = NSSelectorFromString(@"setAdUnitID:");
                SEL rootSel = NSSelectorFromString(@"setRootViewController:");
                SEL delSel = NSSelectorFromString(@"setDelegate:");
                SEL loadSel = NSSelectorFromString(@"loadRequest:");

                if ([banner respondsToSelector:unitSel]) ((void (*)(id, SEL, NSString*))objc_msgSend)(banner, unitSel, unit);
                if ([banner respondsToSelector:rootSel]) ((void (*)(id, SEL, UIViewController*))objc_msgSend)(banner, rootSel, vc);
                if ([banner respondsToSelector:delSel]) ((void (*)(id, SEL, id))objc_msgSend)(banner, delSel, sBannerDelegate);

                [vc.view addSubview:banner];
                UILayoutGuide* safe = vc.view.safeAreaLayoutGuide;
                NSLayoutConstraint* vConstraint = (position == 1)
                    ? [banner.topAnchor constraintEqualToAnchor:safe.topAnchor]
                    : [banner.bottomAnchor constraintEqualToAnchor:safe.bottomAnchor];
                [NSLayoutConstraint activateConstraints:@[
                    [banner.centerXAnchor constraintEqualToAnchor:safe.centerXAnchor],
                    [banner.widthAnchor constraintEqualToConstant:width],
                    [banner.heightAnchor constraintEqualToConstant:height],
                    vConstraint
                ]];

                sBannerView = banner;
                id req = ((id (*)(id, SEL))objc_msgSend)(reqCls, NSSelectorFromString(@"request"));
                if ([banner respondsToSelector:loadSel]) {
                    ((void (*)(id, SEL, id))objc_msgSend)(banner, loadSel, req);
                }
            } @catch (NSException* ex) {
                OWSendUnity(@"OnNativeBannerFailedToLoad", ex.reason ?: @"Exception");
            }
        }
    });
}

void OurWorld_AdMobHideBanner(void) {
    dispatch_async(dispatch_get_main_queue(), ^{
        if (sBannerView != nil) sBannerView.hidden = YES;
    });
}

void OurWorld_AdMobDestroyBanner(void) {
    dispatch_async(dispatch_get_main_queue(), ^{
        if (sBannerView != nil) {
            [sBannerView removeFromSuperview];
            sBannerView = nil;
        }
    });
}

}
