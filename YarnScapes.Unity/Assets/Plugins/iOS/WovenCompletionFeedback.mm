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

// The light tick a button press gives. Distinct from the completion reward above: that one is a
// single deliberate impact, this one repeats with every press and must stay as faint as a
// keyboard click.
extern "C" void WovenPressTick()
{
    void (^apply)(void) = ^{
        if (UIApplication.sharedApplication.applicationState != UIApplicationStateActive) return;
        // UISelectionFeedbackGenerator is the faintest of the three styles and is what the system
        // itself uses for a picker detent, which is the closest thing iOS has to Android's
        // HapticFeedbackConstants.VIRTUAL_KEY. A light impact is noticeably stronger.
        static UISelectionFeedbackGenerator *generator;
        if (!generator) generator = [[UISelectionFeedbackGenerator alloc] init];
        [generator selectionChanged];
        // Re-arm rather than tear down: a press is usually followed by another within a second,
        // and a warm Taptic engine fires without the first-press latency. The system releases an
        // unused prepared generator on its own.
        [generator prepare];
    };
    if ([NSThread isMainThread]) apply();
    else dispatch_async(dispatch_get_main_queue(), apply);
}

extern "C" void WovenCompletionTouch(int phase)
{
    void (^apply)(void) = ^{
        static UIImpactFeedbackGenerator *generator;
        if (phase == 0 || UIApplication.sharedApplication.applicationState != UIApplicationStateActive
            || UIAccessibilityIsReduceMotionEnabled())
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
