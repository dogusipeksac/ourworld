#import <AVFoundation/AVFoundation.h>
#import <UIKit/UIKit.h>

// Unity uses the "ambient" audio category, which the iPhone silent switch mutes.
// "Playback" keeps the game audible in silent mode; mixing leaves the player's own music running.
static void OurWorldApplyPlaybackCategory(void)
{
    AVAudioSession* session = [AVAudioSession sharedInstance];
    if ([session.category isEqualToString:AVAudioSessionCategoryPlayback]
        && (session.categoryOptions & AVAudioSessionCategoryOptionMixWithOthers)) return;

    NSError* error = nil;
    if (![session setCategory:AVAudioSessionCategoryPlayback
                         mode:AVAudioSessionModeDefault
                      options:AVAudioSessionCategoryOptionMixWithOthers
                        error:&error])
    {
        NSLog(@"[OurWorldAudio] setCategory failed: %@", error);
        return;
    }
    if (![session setActive:YES error:&error]) NSLog(@"[OurWorldAudio] setActive failed: %@", error);
}

extern "C" void OurWorld_EnableSoundInSilentMode(void)
{
    static dispatch_once_t once;
    dispatch_once(&once, ^{
        // Unity may put its own category back when its audio restarts (calls, headphones, returning to the game).
        NSNotificationCenter* center = [NSNotificationCenter defaultCenter];
        for (NSNotificationName name in @[UIApplicationDidBecomeActiveNotification,
                                          AVAudioSessionInterruptionNotification,
                                          AVAudioSessionRouteChangeNotification])
        {
            [center addObserverForName:name object:nil queue:[NSOperationQueue mainQueue]
                            usingBlock:^(NSNotification* note) {
                if ([note.name isEqualToString:AVAudioSessionInterruptionNotification]
                    && [note.userInfo[AVAudioSessionInterruptionTypeKey] unsignedIntegerValue] != AVAudioSessionInterruptionTypeEnded) return;
                OurWorldApplyPlaybackCategory();
            }];
        }
    });
    OurWorldApplyPlaybackCategory();
}
