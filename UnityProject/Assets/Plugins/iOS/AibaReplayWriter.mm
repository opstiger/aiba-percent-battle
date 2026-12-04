#import <AVFoundation/AVFoundation.h>
#import <TargetConditionals.h>
#if TARGET_OS_IOS
#import <UIKit/UIKit.h>
#endif
#include <atomic>
#include <cstring>

namespace {
AVAssetWriter *writer;
AVAssetWriterInput *videoInput;
AVAssetWriterInput *audioInput;
AVAssetWriterInputPixelBufferAdaptor *pixels;
CMAudioFormatDescriptionRef audioFormat;
NSURL *outputUrl;
int frameWidth, frameHeight, samplesPerSecond, channels;
bool finishing;

bool ready(AVAssetWriterInput *input)
{
    CFTimeInterval deadline = NSProcessInfo.processInfo.systemUptime + 0.15;
    while (writer.status == AVAssetWriterStatusWriting && !input.readyForMoreMediaData) {
        if (NSProcessInfo.processInfo.systemUptime >= deadline) return false;
        [NSThread sleepForTimeInterval:0.001];
    }
    return writer.status == AVAssetWriterStatusWriting;
}

void clear(bool removeFile)
{
    if (writer.status == AVAssetWriterStatusWriting) [writer cancelWriting];
    if (removeFile && outputUrl) [NSFileManager.defaultManager removeItemAtURL:outputUrl error:nil];
    if (audioFormat) CFRelease(audioFormat);
    audioFormat = nullptr;
    outputUrl = nil;
    pixels = nil;
    audioInput = nil;
    videoInput = nil;
    writer = nil;
    finishing = false;
}
}

extern "C" int AibaReplayBegin(const char *path, int width, int height, int rate, int sampleRate, int channelCount)
{
    if (writer || !path || width < 160 || height < 160 || width % 2 || height % 2 ||
        rate <= 0 || sampleRate <= 0 || (channelCount != 1 && channelCount != 2))
        return 0;

    frameWidth = width;
    frameHeight = height;
    samplesPerSecond = sampleRate;
    channels = channelCount;
    outputUrl = [NSURL fileURLWithPath:[NSString stringWithUTF8String:path]];
    writer = [[AVAssetWriter alloc] initWithURL:outputUrl fileType:AVFileTypeMPEG4 error:nil];
    if (!writer) { clear(false); return 0; }
    writer.shouldOptimizeForNetworkUse = YES;

    NSDictionary *videoSettings = @{
        AVVideoCodecKey: AVVideoCodecTypeH264, AVVideoWidthKey: @(width), AVVideoHeightKey: @(height),
        AVVideoCompressionPropertiesKey: @{AVVideoExpectedSourceFrameRateKey: @(rate),
                                            AVVideoAverageBitRateKey: @2400000}
    };
    NSDictionary *audioSettings = @{
        AVFormatIDKey: @(kAudioFormatMPEG4AAC), AVSampleRateKey: @(sampleRate),
        AVNumberOfChannelsKey: @(channelCount), AVEncoderBitRateKey: @96000
    };
    AudioStreamBasicDescription pcm = {};
    pcm.mSampleRate = sampleRate;
    pcm.mFormatID = kAudioFormatLinearPCM;
    pcm.mFormatFlags = kAudioFormatFlagIsFloat | kAudioFormatFlagIsPacked;
    pcm.mBytesPerPacket = pcm.mBytesPerFrame = channels * sizeof(float);
    pcm.mFramesPerPacket = 1;
    pcm.mChannelsPerFrame = channels;
    pcm.mBitsPerChannel = 8 * sizeof(float);

    if (CMAudioFormatDescriptionCreate(kCFAllocatorDefault, &pcm, 0, nullptr, 0, nullptr,
                                       nullptr, &audioFormat) != noErr ||
        ![writer canApplyOutputSettings:videoSettings forMediaType:AVMediaTypeVideo] ||
        ![writer canApplyOutputSettings:audioSettings forMediaType:AVMediaTypeAudio]) {
        clear(true);
        return 0;
    }

    videoInput = [AVAssetWriterInput assetWriterInputWithMediaType:AVMediaTypeVideo outputSettings:videoSettings];
    audioInput = [AVAssetWriterInput assetWriterInputWithMediaType:AVMediaTypeAudio
                                                   outputSettings:audioSettings sourceFormatHint:audioFormat];
    if (![writer canAddInput:videoInput] || ![writer canAddInput:audioInput]) { clear(true); return 0; }
    [writer addInput:videoInput];
    [writer addInput:audioInput];
    pixels = [AVAssetWriterInputPixelBufferAdaptor assetWriterInputPixelBufferAdaptorWithAssetWriterInput:videoInput
          sourcePixelBufferAttributes:@{(id)kCVPixelBufferPixelFormatTypeKey: @(kCVPixelFormatType_32BGRA),
                                        (id)kCVPixelBufferWidthKey: @(width), (id)kCVPixelBufferHeightKey: @(height)}];
    if (![writer startWriting]) { clear(true); return 0; }
    [writer startSessionAtSourceTime:kCMTimeZero];
    return 1;
}

extern "C" int AibaReplayVideo(const uint8_t *rgb, int length, int index, int rate)
{
    @autoreleasepool {
        if (!writer || finishing || !rgb || length != frameWidth * frameHeight * 3 || !ready(videoInput)) return 0;
        CVPixelBufferRef frame = nullptr;
        if (CVPixelBufferPoolCreatePixelBuffer(kCFAllocatorDefault, pixels.pixelBufferPool, &frame) != kCVReturnSuccess)
            return 0;
        if (CVPixelBufferLockBaseAddress(frame, 0) != kCVReturnSuccess) {
            CVPixelBufferRelease(frame);
            return 0;
        }
        auto *dest = static_cast<uint8_t *>(CVPixelBufferGetBaseAddress(frame));
        size_t stride = CVPixelBufferGetBytesPerRow(frame);
        // Unity RGB24 rows start at the bottom. Video rows start at the top.
        for (int y = 0; y < frameHeight; y++) {
            const uint8_t *row = rgb + (frameHeight - 1 - y) * frameWidth * 3;
            uint8_t *out = dest + y * stride;
            for (int x = 0; x < frameWidth; x++, row += 3, out += 4) {
                out[0] = row[2];
                out[1] = row[1];
                out[2] = row[0];
                out[3] = 255;
            }
        }
        CVPixelBufferUnlockBaseAddress(frame, 0);
        BOOL ok = [pixels appendPixelBuffer:frame withPresentationTime:CMTimeMake(index, rate)];
        CVPixelBufferRelease(frame);
        return ok;
    }
}

extern "C" int AibaReplayAudio(const float *pcm, int count, int64_t offset)
{
    @autoreleasepool {
        if (!writer || finishing || !pcm || count <= 0 || !ready(audioInput)) return 0;
        const size_t stride = channels * sizeof(float);
        const size_t length = count * stride;
        CMBlockBufferRef data = nullptr;
        CMSampleBufferRef sample = nullptr;
        OSStatus result = CMBlockBufferCreateWithMemoryBlock(kCFAllocatorDefault, nullptr, length,
                            kCFAllocatorDefault, nullptr, 0, length, 0, &data);
        if (result == noErr) result = CMBlockBufferReplaceDataBytes(pcm, data, 0, length);
        if (result == noErr) {
            CMSampleTimingInfo timing = {CMTimeMake(1, samplesPerSecond),
                                          CMTimeMake(offset, samplesPerSecond), kCMTimeInvalid};
            result = CMSampleBufferCreateReady(kCFAllocatorDefault, data, audioFormat, count,
                                               1, &timing, 1, &stride, &sample);
        }
        BOOL ok = result == noErr && [audioInput appendSampleBuffer:sample];
        if (sample) CFRelease(sample);
        if (data) CFRelease(data);
        return ok;
    }
}

extern "C" int AibaReplayFinish(int frames, int rate)
{
    if (!writer || finishing || frames <= 0 || writer.status != AVAssetWriterStatusWriting) return 0;
    finishing = true;
    [writer endSessionAtSourceTime:CMTimeMake(frames, rate)];
    [videoInput markAsFinished];
    [audioInput markAsFinished];
    [writer finishWritingWithCompletionHandler:^{}];
    return 1;
}

// 0 means the writer is still working, 1 is ready, and -1 indicates failure.
extern "C" int AibaReplayPoll()
{
    if (!writer) return -1;
    switch (writer.status) {
        case AVAssetWriterStatusCompleted: clear(false); return 1;
        case AVAssetWriterStatusFailed:
        case AVAssetWriterStatusCancelled: clear(true); return -1;
        default: return 0;
    }
}

extern "C" void AibaReplayCancel() { if (writer) clear(true); }

#if TARGET_OS_IOS
namespace {
std::atomic<int> shareState{0};
}

extern "C" int AibaReplayShare(const char *path)
{
    if (!path) return 0;
    NSURL *url = [NSURL fileURLWithPath:[NSString stringWithUTF8String:path]];
    if (![NSFileManager.defaultManager fileExistsAtPath:url.path]) return 0;
    if (shareState.exchange(1) == 1) return 0;
    dispatch_async(dispatch_get_main_queue(), ^{
        UIViewController *controller = nil;
        for (UIScene *scene in UIApplication.sharedApplication.connectedScenes) {
            if (scene.activationState != UISceneActivationStateForegroundActive ||
                ![scene isKindOfClass:UIWindowScene.class]) continue;
            UIWindow *window = ((UIWindowScene *)scene).keyWindow;
            if (window.rootViewController) { controller = window.rootViewController; break; }
        }
        while (controller.presentedViewController) controller = controller.presentedViewController;
        if (!controller || [controller isKindOfClass:UIActivityViewController.class]) {
            shareState.store(-1);
            return;
        }
        UIActivityViewController *sheet = [[UIActivityViewController alloc] initWithActivityItems:@[url] applicationActivities:nil];
        sheet.popoverPresentationController.sourceView = controller.view;
        sheet.popoverPresentationController.sourceRect = CGRectMake(CGRectGetMidX(controller.view.bounds),
                                                                     CGRectGetMidY(controller.view.bounds), 1, 1);
        sheet.completionWithItemsHandler = ^(UIActivityType, BOOL completed, NSArray *, NSError *error) {
            shareState.store(error ? -1 : completed ? 2 : 3);
        };
        [controller presentViewController:sheet animated:YES completion:nil];
    });
    return 1;
}

extern "C" int AibaReplayShareState() { return shareState.load(); }
#endif
