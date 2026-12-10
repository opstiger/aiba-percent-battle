#import <Foundation/Foundation.h>
#import <AVFoundation/AVFoundation.h>
#include <string.h>

extern "C" {

void AibaActivatePlaybackAudio() {
    AVAudioSession *session = [AVAudioSession sharedInstance];
    NSError *error = nil;
    if (![session setCategory:AVAudioSessionCategoryPlayback error:&error] ||
        ![session setActive:YES error:&error]) {
        NSLog(@"[AiBA-Audio] Playback session setup failed: %@", error);
    }
}

// Unity's Environment.GetCommandLineArgs() does not see iOS launch arguments.
// XCUITest / simctl pass -aibaSilent through NSProcessInfo, and iOS also mirrors
// "-key value" launch arguments into NSUserDefaults.
int AibaHasSilentLaunchArgument() {
    NSArray<NSString *> *args = [[NSProcessInfo processInfo] arguments];
    for (NSString *arg in args) {
        if ([arg isEqualToString:@"-aibaSilent"] || [arg isEqualToString:@"--silent"] ||
            [arg isEqualToString:@"-silent"]) {
            return 1;
        }
    }
    NSUserDefaults *defaults = [NSUserDefaults standardUserDefaults];
    if ([defaults objectForKey:@"aibaSilent"] != nil && [defaults boolForKey:@"aibaSilent"]) {
        return 1;
    }
    if ([defaults objectForKey:@"silent"] != nil && [defaults boolForKey:@"silent"]) {
        return 1;
    }
    return 0;
}

const char* AibaGetIosBuildNumber() {
    NSString *val = [[NSBundle mainBundle] objectForInfoDictionaryKey:@"CFBundleVersion"];
    const char *utf8 = (val != nil && [val isKindOfClass:[NSString class]]) ? [val UTF8String] : "";
    return strdup(utf8 != NULL ? utf8 : "");
}

const char* AibaGetGitSha() {
    NSString *val = [[NSBundle mainBundle] objectForInfoDictionaryKey:@"AibaGitSha"];
    const char *utf8 = (val != nil && [val isKindOfClass:[NSString class]]) ? [val UTF8String] : "";
    return strdup(utf8 != NULL ? utf8 : "");
}

}
