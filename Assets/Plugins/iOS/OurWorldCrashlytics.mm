#import <Foundation/Foundation.h>
#import <objc/message.h>

static NSString* OurWorldNSString(const char* str) {
    if (str == NULL) return @"";
    NSString* result = [NSString stringWithUTF8String:str];
    return result != nil ? result : @"";
}

static void OurWorldEnsureFirebaseAppConfigured(void) {
    @synchronized ([NSBundle mainBundle]) {
        @try {
            Class appCls = NSClassFromString(@"FIRApp");
            if (appCls == Nil) return;
            SEL defaultSel = NSSelectorFromString(@"defaultApp");
            SEL configSel = NSSelectorFromString(@"configure");
            id existing = [appCls respondsToSelector:defaultSel]
                ? ((id (*)(id, SEL))objc_msgSend)(appCls, defaultSel)
                : nil;
            if (existing == nil && [appCls respondsToSelector:configSel]) {
                NSString* plistPath = [[NSBundle mainBundle] pathForResource:@"GoogleService-Info" ofType:@"plist"];
                if (plistPath != nil) {
                    ((void (*)(id, SEL))objc_msgSend)(appCls, configSel);
                } else {
                    NSLog(@"[OurWorldCrashlytics] GoogleService-Info.plist not found in app bundle.");
                }
            }
        } @catch (NSException* ex) {
            NSLog(@"[OurWorldCrashlytics] FIRApp configure exception caught: %@", ex.reason);
        }
    }
}

static id OurWorldCrashlyticsInstance(void) {
    @try {
        Class cls = NSClassFromString(@"FIRCrashlytics");
        if (cls == Nil) return nil;
        SEL sel = NSSelectorFromString(@"crashlytics");
        if (![cls respondsToSelector:sel]) return nil;
        return ((id (*)(id, SEL))objc_msgSend)(cls, sel);
    } @catch (NSException* ex) {
        NSLog(@"[OurWorldCrashlytics] crashlytics instance exception caught: %@", ex.reason);
        return nil;
    }
}

extern "C" {

void OurWorld_CrashlyticsInit(void) {
    @autoreleasepool {
        @try {
            OurWorldEnsureFirebaseAppConfigured();
            id crashlytics = OurWorldCrashlyticsInstance();
            SEL enableSel = NSSelectorFromString(@"setCrashlyticsCollectionEnabled:");
            if (crashlytics != nil && [crashlytics respondsToSelector:enableSel]) {
                ((void (*)(id, SEL, BOOL))objc_msgSend)(crashlytics, enableSel, YES);
            }
        } @catch (NSException* ex) {
            NSLog(@"[OurWorldCrashlytics] Init exception caught: %@", ex.reason);
        }
    }
}

void OurWorld_CrashlyticsLog(const char* message) {
    @autoreleasepool {
        @try {
            id crashlytics = OurWorldCrashlyticsInstance();
            SEL logSel = NSSelectorFromString(@"log:");
            if (crashlytics != nil && [crashlytics respondsToSelector:logSel]) {
                ((void (*)(id, SEL, NSString*))objc_msgSend)(crashlytics, logSel, OurWorldNSString(message));
            }
        } @catch (NSException* ex) {
            NSLog(@"[OurWorldCrashlytics] Log exception caught: %@", ex.reason);
        }
    }
}

void OurWorld_CrashlyticsSetKey(const char* key, const char* value) {
    @autoreleasepool {
        @try {
            id crashlytics = OurWorldCrashlyticsInstance();
            SEL keySel = NSSelectorFromString(@"setCustomValue:forKey:");
            if (crashlytics != nil && [crashlytics respondsToSelector:keySel]) {
                ((void (*)(id, SEL, id, NSString*))objc_msgSend)(
                    crashlytics, keySel, OurWorldNSString(value), OurWorldNSString(key));
            }
        } @catch (NSException* ex) {
            NSLog(@"[OurWorldCrashlytics] SetKey exception caught: %@", ex.reason);
        }
    }
}

void OurWorld_CrashlyticsSetUserId(const char* userId) {
    @autoreleasepool {
        @try {
            id crashlytics = OurWorldCrashlyticsInstance();
            SEL userSel = NSSelectorFromString(@"setUserID:");
            if (crashlytics != nil && [crashlytics respondsToSelector:userSel]) {
                ((void (*)(id, SEL, NSString*))objc_msgSend)(crashlytics, userSel, OurWorldNSString(userId));
            }
        } @catch (NSException* ex) {
            NSLog(@"[OurWorldCrashlytics] SetUserId exception caught: %@", ex.reason);
        }
    }
}

void OurWorld_CrashlyticsRecordException(const char* name, const char* reason, const char* stackTrace) {
    @autoreleasepool {
        @try {
            id crashlytics = OurWorldCrashlyticsInstance();
            Class exCls = NSClassFromString(@"FIRExceptionModel");
            Class frameCls = NSClassFromString(@"FIRStackFrame");
            if (crashlytics == nil || exCls == Nil) return;

            NSString* exName = OurWorldNSString(name);
            NSString* exReason = OurWorldNSString(reason);
            NSString* trace = OurWorldNSString(stackTrace);

            SEL modelSel = NSSelectorFromString(@"exceptionModelWithName:reason:");
            if (![exCls respondsToSelector:modelSel]) return;
            id model = ((id (*)(id, SEL, NSString*, NSString*))objc_msgSend)(
                exCls,
                modelSel,
                exName.length > 0 ? exName : @"UnityException",
                exReason.length > 0 ? exReason : @"Unhandled C# exception");
            if (model == nil) return;

            if (frameCls != Nil) {
                SEL frameSel = NSSelectorFromString(@"stackFrameWithSymbol:file:line:");
                SEL setStackSel = NSSelectorFromString(@"setStackTrace:");
                if ([frameCls respondsToSelector:frameSel] && [model respondsToSelector:setStackSel]) {
                    NSMutableArray* frames = [NSMutableArray array];
                    NSArray<NSString*>* lines = [trace componentsSeparatedByCharactersInSet:[NSCharacterSet newlineCharacterSet]];
                    for (NSString* line in lines) {
                        NSString* trimmed = [line stringByTrimmingCharactersInSet:[NSCharacterSet whitespaceAndNewlineCharacterSet]];
                        if (trimmed.length == 0) continue;
                        id frame = ((id (*)(id, SEL, NSString*, NSString*, NSInteger))objc_msgSend)(
                            frameCls, frameSel, trimmed, @"UnityCSharp", 0);
                        if (frame != nil) {
                            [frames addObject:frame];
                        }
                        if (frames.count >= 64) break;
                    }
                    if (frames.count > 0) {
                        ((void (*)(id, SEL, NSArray*))objc_msgSend)(model, setStackSel, frames);
                    }
                }
            }

            SEL recordSel = NSSelectorFromString(@"recordExceptionModel:");
            if ([crashlytics respondsToSelector:recordSel]) {
                ((void (*)(id, SEL, id))objc_msgSend)(crashlytics, recordSel, model);
            }
        } @catch (NSException* ex) {
            NSLog(@"[OurWorldCrashlytics] RecordException exception caught: %@", ex.reason);
        }
    }
}

void OurWorld_CrashlyticsForceTestCrash(void) {
    NSLog(@"[OurWorldCrashlytics] Forcing intentional test crash for Crashlytics verification.");
    __builtin_trap();
}

}
