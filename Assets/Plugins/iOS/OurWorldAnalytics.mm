#import <Foundation/Foundation.h>
#import <objc/message.h>

// Firebase Analytics bridge for AnalyticsService.cs (thread-safe & exception-safe on iOS).

static NSString* OurWorldAnalyticsString(const char* str) {
    if (str == NULL) return @"";
    NSString* result = [NSString stringWithUTF8String:str];
    return result != nil ? result : @"";
}

static void OurWorldAnalyticsEnsureApp(void) {
    @synchronized ([NSBundle mainBundle]) {
        @try {
            Class appCls = NSClassFromString(@"FIRApp");
            if (appCls == Nil) return;
            SEL defaultSel = NSSelectorFromString(@"defaultApp");
            SEL configSel = NSSelectorFromString(@"configure");
            id existing = [appCls respondsToSelector:defaultSel] ? ((id (*)(id, SEL))objc_msgSend)(appCls, defaultSel) : nil;
            if (existing == nil && [appCls respondsToSelector:configSel] &&
                [[NSBundle mainBundle] pathForResource:@"GoogleService-Info" ofType:@"plist"] != nil) {
                ((void (*)(id, SEL))objc_msgSend)(appCls, configSel);
            }
        } @catch (NSException* ex) {
            NSLog(@"[OurWorld Analytics] FIRApp configure exception caught: %@", ex.reason);
        }
    }
}

extern "C" {

void OurWorld_AnalyticsInit(void) {
    @autoreleasepool {
        @try {
            OurWorldAnalyticsEnsureApp();
            Class cls = NSClassFromString(@"FIRAnalytics");
            SEL sel = NSSelectorFromString(@"setAnalyticsCollectionEnabled:");
            if (cls != Nil && [cls respondsToSelector:sel]) {
                ((void (*)(id, SEL, BOOL))objc_msgSend)(cls, sel, YES);
                NSLog(@"[OurWorld Analytics] FIRAnalytics initialized and enabled.");
            } else {
                NSLog(@"[OurWorld Analytics] WARNING: FIRAnalytics class not linked in binary!");
            }
        } @catch (NSException* ex) {
            NSLog(@"[OurWorld Analytics] Init exception caught: %@", ex.reason);
        }
    }
}

void OurWorld_AnalyticsLogEvent(const char* name, const char* paramsJson) {
    @autoreleasepool {
        @try {
            OurWorldAnalyticsEnsureApp();
            Class cls = NSClassFromString(@"FIRAnalytics");
            SEL sel = NSSelectorFromString(@"logEventWithName:parameters:");
            if (cls == Nil || ![cls respondsToSelector:sel]) return;
            NSDictionary* params = nil;
            NSData* data = [OurWorldAnalyticsString(paramsJson) dataUsingEncoding:NSUTF8StringEncoding];
            if (data != nil) {
                id parsed = [NSJSONSerialization JSONObjectWithData:data options:0 error:nil];
                if ([parsed isKindOfClass:[NSDictionary class]] && [(NSDictionary*)parsed count] > 0) params = parsed;
            }
            ((void (*)(id, SEL, NSString*, NSDictionary*))objc_msgSend)(cls, sel, OurWorldAnalyticsString(name), params);
        } @catch (NSException* ex) {
            NSLog(@"[OurWorld Analytics] LogEvent exception caught: %@", ex.reason);
        }
    }
}

void OurWorld_AnalyticsSetUserProperty(const char* name, const char* value) {
    @autoreleasepool {
        @try {
            Class cls = NSClassFromString(@"FIRAnalytics");
            SEL sel = NSSelectorFromString(@"setUserPropertyString:forName:");
            if (cls == Nil || ![cls respondsToSelector:sel]) return;
            ((void (*)(id, SEL, NSString*, NSString*))objc_msgSend)(cls, sel, OurWorldAnalyticsString(value), OurWorldAnalyticsString(name));
        } @catch (NSException* ex) {
            NSLog(@"[OurWorld Analytics] SetUserProperty exception caught: %@", ex.reason);
        }
    }
}

}
