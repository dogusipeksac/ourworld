#import <Foundation/Foundation.h>
#import <objc/message.h>

// Firebase Analytics bridge for AnalyticsService.cs (resolved at runtime so the build links with or without the SDK).

static NSString* OurWorldAnalyticsString(const char* str) {
    if (str == NULL) return @"";
    NSString* result = [NSString stringWithUTF8String:str];
    return result != nil ? result : @"";
}

static void OurWorldAnalyticsEnsureApp(void) {
    Class appCls = NSClassFromString(@"FIRApp");
    if (appCls == Nil) return;
    SEL defaultSel = NSSelectorFromString(@"defaultApp");
    SEL configSel = NSSelectorFromString(@"configure");
    id existing = [appCls respondsToSelector:defaultSel] ? ((id (*)(id, SEL))objc_msgSend)(appCls, defaultSel) : nil;
    if (existing == nil && [appCls respondsToSelector:configSel] &&
        [[NSBundle mainBundle] pathForResource:@"GoogleService-Info" ofType:@"plist"] != nil) {
        ((void (*)(id, SEL))objc_msgSend)(appCls, configSel);
    }
}

extern "C" {

void OurWorld_AnalyticsInit(void) {
    OurWorldAnalyticsEnsureApp();
    Class cls = NSClassFromString(@"FIRAnalytics");
    SEL sel = NSSelectorFromString(@"setAnalyticsCollectionEnabled:");
    if (cls != Nil && [cls respondsToSelector:sel]) {
        ((void (*)(id, SEL, BOOL))objc_msgSend)(cls, sel, YES);
        NSLog(@"[OurWorld Analytics] FIRAnalytics initialized and enabled.");
    } else {
        NSLog(@"[OurWorld Analytics] WARNING: FIRAnalytics class not linked in binary!");
    }
}

void OurWorld_AnalyticsLogEvent(const char* name, const char* paramsJson) {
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
}

void OurWorld_AnalyticsSetUserProperty(const char* name, const char* value) {
    Class cls = NSClassFromString(@"FIRAnalytics");
    SEL sel = NSSelectorFromString(@"setUserPropertyString:forName:");
    if (cls == Nil || ![cls respondsToSelector:sel]) return;
    ((void (*)(id, SEL, NSString*, NSString*))objc_msgSend)(cls, sel, OurWorldAnalyticsString(value), OurWorldAnalyticsString(name));
}

}
