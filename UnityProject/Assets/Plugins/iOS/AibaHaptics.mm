#import <UIKit/UIKit.h>

extern "C" {

void AibaHaptics_Impact(int style) {
    dispatch_async(dispatch_get_main_queue(), ^{
        UIImpactFeedbackStyle s = UIImpactFeedbackStyleMedium;
        if (style == 0) s = UIImpactFeedbackStyleLight;
        else if (style == 1) s = UIImpactFeedbackStyleMedium;
        else if (style == 2) s = UIImpactFeedbackStyleHeavy;
        else if (@available(iOS 13.0, *)) {
            s = (style == 3) ? UIImpactFeedbackStyleSoft : UIImpactFeedbackStyleRigid;
        }
        UIImpactFeedbackGenerator *gen = [[UIImpactFeedbackGenerator alloc] initWithStyle:s];
        [gen prepare];
        [gen impactOccurred];
    });
}

void AibaHaptics_Notify(int kind) {
    dispatch_async(dispatch_get_main_queue(), ^{
        UINotificationFeedbackType t = UINotificationFeedbackTypeSuccess;
        if (kind == 1) t = UINotificationFeedbackTypeWarning;
        else if (kind == 2) t = UINotificationFeedbackTypeError;
        UINotificationFeedbackGenerator *gen = [[UINotificationFeedbackGenerator alloc] init];
        [gen prepare];
        [gen notificationOccurred:t];
    });
}

}
