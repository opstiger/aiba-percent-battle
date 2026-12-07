#import <UIKit/UIKit.h>

static UIViewController* FindTopMostViewController(void) {
    UIWindow *keyWin = nil;
    if (@available(iOS 13.0, *)) {
        for (UIScene *scene in [UIApplication sharedApplication].connectedScenes) {
            if (![scene isKindOfClass:[UIWindowScene class]]) continue;
            UIWindowScene *ws = (UIWindowScene *)scene;
            for (UIWindow *w in ws.windows) {
                if (w.isKeyWindow) { keyWin = w; break; }
            }
            if (keyWin != nil) break;
            if (keyWin == nil && ws.windows.count > 0) keyWin = ws.windows.firstObject;
        }
    }
    if (keyWin == nil) {
#pragma clang diagnostic push
#pragma clang diagnostic ignored "-Wdeprecated-declarations"
        keyWin = [UIApplication sharedApplication].keyWindow;
#pragma clang diagnostic pop
    }
    UIViewController *vc = keyWin.rootViewController;
    while (vc.presentedViewController != nil) {
        vc = vc.presentedViewController;
    }
    return vc;
}

extern "C" {

void AibaShareSheet_PresentImage(const char *imagePathUtf8, const char *textUtf8) {
    NSString *path = imagePathUtf8 ? [NSString stringWithUTF8String:imagePathUtf8] : nil;
    NSString *shareText = textUtf8 ? [NSString stringWithUTF8String:textUtf8] : @"";
    dispatch_async(dispatch_get_main_queue(), ^{
        UIViewController *root = FindTopMostViewController();
        if (root == nil) return;

        NSMutableArray *items = [NSMutableArray array];
        if (path.length > 0) {
            UIImage *img = [UIImage imageWithContentsOfFile:path];
            if (img != nil) [items addObject:img];
        }
        if (shareText.length > 0) [items addObject:shareText];
        if (items.count == 0) return;

        UIActivityViewController *avc = [[UIActivityViewController alloc] initWithActivityItems:items applicationActivities:nil];
        if (avc.popoverPresentationController != nil) {
            avc.popoverPresentationController.sourceView = root.view;
            avc.popoverPresentationController.sourceRect = CGRectMake(
                CGRectGetMidX(root.view.bounds),
                CGRectGetMaxY(root.view.bounds) - 80.0,
                1.0,
                1.0);
        }
        [root presentViewController:avc animated:YES completion:nil];
    });
}

}
