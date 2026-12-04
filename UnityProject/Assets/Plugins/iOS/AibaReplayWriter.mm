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

enum WriteResult { Failed = 0, Accepted = 1, Busy = 2 };
int lastWriteStage;

int failure(int stage, int status = 0)
{
    lastWriteStage = stage;
    NSLog(@"[AiBA][NAT-02] Writer stage %d, code %d, status %ld: %@",
        stage, status, static_cast<long>(writer.status), writer.error.localizedDescription ?: @"unknown");
    return Failed;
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
    bool hasAudio = sampleRate > 0 && (channelCount == 1 || channelCount == 2);
    if (writer || !path || width < 160 || height < 160 || width % 2 || height % 2 || rate <= 0 ||
        (!hasAudio && (sampleRate != 0 || channelCount != 0))) return 0;

    lastWriteStage = 0;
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
    if (![writer canApplyOutputSettings:videoSettings forMediaType:AVMediaTypeVideo]) { clear(true); return 0; }
    videoInput = [AVAssetWriterInput assetWriterInputWithMediaType:AVMediaTypeVideo outputSettings:videoSettings];
    if (![writer canAddInput:videoInput]) { clear(true); return 0; }
    [writer addInput:videoInput];

    if (hasAudio) {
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
            ![writer canApplyOutputSettings:audioSettings forMediaType:AVMediaTypeAudio]) { clear(true); return 0; }

        audioInput = [AVAssetWriterInput assetWriterInputWithMediaType:AVMediaTypeAudio
                                                       outputSettings:audioSettings sourceFormatHint:audioFormat];
        if (![writer canAddInput:audioInput]) { clear(true); return 0; }
        [writer addInput:audioInput];
    }
    pixels = [AVAssetWriterInputPixelBufferAdaptor assetWriterInputPixelBufferAdaptorWithAssetWriterInput:videoInput
          sourcePixelBufferAttributes:@{(id)kCVPixelBufferPixelFormatTypeKey: @(kCVPixelFormatType_32BGRA),
                                        (id)kCVPixelBufferWidthKey: @(width), (id)kCVPixelBufferHeightKey: @(height),
                                        (id)kCVPixelBufferIOSurfacePropertiesKey: @{}}];
    if (![writer startWriting]) { clear(true); return 0; }
    [writer startSessionAtSourceTime:kCMTimeZero];
    return 1;
}

extern "C" int AibaReplayLastWriteStage() { return lastWriteStage; }

extern "C" int AibaReplayVideo(const uint8_t *rgba, int length, int index, int rate)
{
    @autoreleasepool {
        if (!writer || finishing || !rgba || length != frameWidth * frameHeight * 4) return failure(1);
        if (writer.status != AVAssetWriterStatusWriting) return failure(2);
        if (!videoInput.readyForMoreMediaData) return Busy;

        CVPixelBufferRef frame = nullptr;
        CVPixelBufferPoolRef pool = pixels.pixelBufferPool;
        CVReturn result = pool ? CVPixelBufferPoolCreatePixelBuffer(kCFAllocatorDefault, pool, &frame)
                               : kCVReturnInvalidArgument;
        if (result != kCVReturnSuccess) {
            NSDictionary *attributes = @{(id)kCVPixelBufferIOSurfacePropertiesKey: @{}};
            result = CVPixelBufferCreate(kCFAllocatorDefault, frameWidth, frameHeight, kCVPixelFormatType_32BGRA,
                                         (__bridge CFDictionaryRef)attributes, &frame);
            if (result != kCVReturnSuccess) return failure(3, result);
        }
        result = CVPixelBufferLockBaseAddress(frame, 0);
        if (result != kCVReturnSuccess) {
            CVPixelBufferRelease(frame);
            return failure(4, result);
        }
        auto *dest = static_cast<uint8_t *>(CVPixelBufferGetBaseAddress(frame));
        size_t stride = CVPixelBufferGetBytesPerRow(frame);
        // Unity RGBA32 rows start at the bottom. Video BGRA rows start at the top.
        for (int y = 0; y < frameHeight; y++) {
            const uint8_t *row = rgba + (frameHeight - 1 - y) * frameWidth * 4;
            uint8_t *out = dest + y * stride;
            for (int x = 0; x < frameWidth; x++, row += 4, out += 4) {
                out[0] = row[2];
                out[1] = row[1];
                out[2] = row[0];
                out[3] = 255;
            }
        }
        CVPixelBufferUnlockBaseAddress(frame, 0);
        BOOL ok = [pixels appendPixelBuffer:frame withPresentationTime:CMTimeMake(index, rate)];
        CVPixelBufferRelease(frame);
        if (ok) return Accepted;
        if (writer.status == AVAssetWriterStatusWriting && !videoInput.readyForMoreMediaData) return Busy;
        return failure(5);
    }
}

extern "C" int AibaReplayAudio(const float *pcm, int count, int64_t offset)
{
    @autoreleasepool {
        if (!writer || finishing || !audioInput || !pcm || count <= 0) return failure(6);
        if (writer.status != AVAssetWriterStatusWriting) return failure(2);
        if (!audioInput.readyForMoreMediaData) return Busy;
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
        if (ok) return Accepted;
        if (result == noErr && writer.status == AVAssetWriterStatusWriting && !audioInput.readyForMoreMediaData)
            return Busy;
        return failure(7, result);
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
