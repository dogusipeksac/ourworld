#import <Foundation/Foundation.h>

// Native iOS CFBundleVersion bridge for AppVersionCode.cs (guarantees accurate build number for Remote Config Soft/Force Update).
extern "C" {

int OurWorld_GetIosBuildNumber(void) {
    id raw = [[NSBundle mainBundle] objectForInfoDictionaryKey:@"CFBundleVersion"];
    if (raw == nil) return 0;
    NSString* str = [raw isKindOfClass:[NSString class]] ? (NSString*)raw : [raw description];
    if (str == nil || [str length] == 0) return 0;
    NSInteger value = [str integerValue];
    return value > 0 ? (int)value : 0;
}

}
