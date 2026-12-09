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
