#import <UIKit/UIKit.h>

// Unity calls on its main thread. Keep UIKit operations on the main queue even
// when a host embeds the player with a different threading configuration.
extern "C" int WovenSystemReducesMotion()
{
    if ([NSThread isMainThread]) return UIAccessibilityIsReduceMotionEnabled() ? 1 : 0;
    __block int reduced;
    dispatch_sync(dispatch_get_main_queue(), ^{ reduced = UIAccessibilityIsReduceMotionEnabled() ? 1 : 0; });
    return reduced;
}

extern "C" void WovenCompletionTouch(int phase)
{
    void (^apply)(void) = ^{
        static UIImpactFeedbackGenerator *generator;
        // 0 releases, 1 prepares, 2 accompanies the result animation.
        // 3 is a standalone color-completion tap, independent of animation.
        if (phase == 0 || UIApplication.sharedApplication.applicationState != UIApplicationStateActive
            || (phase != 3 && UIAccessibilityIsReduceMotionEnabled()))
        {
            generator = nil;
            return;
        }
        if (!generator) generator = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleLight];
        if (phase == 1) [generator prepare];
        else
        {
            [generator impactOccurred];
            generator = nil;
        }
    };
    if ([NSThread isMainThread]) apply();
    else dispatch_async(dispatch_get_main_queue(), apply);
}
