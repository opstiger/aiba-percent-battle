#import <Foundation/Foundation.h>
#include <string.h>

extern "C" {

const char* AibaGetIosBuildNumber() {
    NSString *val = [[NSBundle mainBundle] objectForInfoDictionaryKey:@"CFBundleVersion"];
    const char *utf8 = (val != nil && [val isKindOfClass:[NSString class]]) ? [val UTF8String] : "";
    return strdup(utf8 != NULL ? utf8 : "");
}

}
