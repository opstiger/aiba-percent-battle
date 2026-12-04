#import <AVFoundation/AVFoundation.h>
#import <Vision/Vision.h>
#import <UIKit/UIKit.h>
#include <mutex>
#include <cmath>
#include <cstring>

namespace {
constexpr int jointCount = 9;
constexpr int sampleSize = (jointCount + 2) * 3 + 1;
constexpr size_t previewWidth = 144;
constexpr size_t previewHeight = 192;
constexpr size_t previewSize = previewWidth * previewHeight * 4;
enum CameraState { Off, Starting, Running, Denied, Unavailable };

std::mutex sampleLock;
float latest[sampleSize] = {};
CMTime latestCaptureTime = kCMTimeInvalid;
uint8_t latestPreview[previewSize] = {};
bool hasPreview = false;
int sequence = 0;
CameraState state = Off;

void publishState(CameraState value)
{
    std::lock_guard<std::mutex> guard(sampleLock);
    state = value;
    sequence = 0;
    hasPreview = false;
    latestCaptureTime = kCMTimeInvalid;
}

// The captured buffer and Vision points use the same portrait coordinates.
bool copyMirroredPreview(CVPixelBufferRef source, uint8_t *destination)
{
    if (!source || CVPixelBufferGetPixelFormatType(source) != kCVPixelFormatType_32BGRA ||
        CVPixelBufferLockBaseAddress(source, kCVPixelBufferLock_ReadOnly) != kCVReturnSuccess) return false;

    const auto *base = static_cast<const uint8_t *>(CVPixelBufferGetBaseAddress(source));
    size_t width = CVPixelBufferGetWidth(source);
    size_t height = CVPixelBufferGetHeight(source);
    size_t stride = CVPixelBufferGetBytesPerRow(source);
    if (base && width && height) {
        for (size_t y = 0; y < previewHeight; ++y) {
            const uint8_t *row = base + (height - 1 - y * height / previewHeight) * stride;
            for (size_t x = 0; x < previewWidth; ++x) {
                const uint8_t *pixel = row + (width - 1 - x * width / previewWidth) * 4;
                *destination++ = pixel[2];
                *destination++ = pixel[1];
                *destination++ = pixel[0];
                *destination++ = 255;
            }
        }
    }
    CVPixelBufferUnlockBaseAddress(source, kCVPixelBufferLock_ReadOnly);
    return base && width && height;
}

}

@interface AibaPoseCamera : NSObject <AVCaptureVideoDataOutputSampleBufferDelegate>
- (void)start;
- (void)stop;
@end

@implementation AibaPoseCamera {
    dispatch_queue_t _queue;
    AVCaptureSession *_session;
    VNDetectHumanBodyPoseRequest *_request;
    NSArray<VNHumanBodyPoseObservationJointName> *_joints;
    VNDetectHumanHandPoseRequest *_hands;
    float _skeleton[jointCount * 3];
    CFTimeInterval _lastSkeletonAt;
    unsigned _generation;
}

- (instancetype)init
{
    if ((self = [super init])) {
        _queue = dispatch_queue_create("aiBA.pose.camera", DISPATCH_QUEUE_SERIAL);
        _request = [VNDetectHumanBodyPoseRequest new];
        _hands = [VNDetectHumanHandPoseRequest new];
        _hands.maximumHandCount = 2;
        _joints = @[VNHumanBodyPoseObservationJointNameNose,
                    VNHumanBodyPoseObservationJointNameLeftShoulder, VNHumanBodyPoseObservationJointNameRightShoulder,
                    VNHumanBodyPoseObservationJointNameLeftElbow, VNHumanBodyPoseObservationJointNameRightElbow,
                    VNHumanBodyPoseObservationJointNameLeftWrist, VNHumanBodyPoseObservationJointNameRightWrist,
                    VNHumanBodyPoseObservationJointNameLeftHip, VNHumanBodyPoseObservationJointNameRightHip];
    }
    return self;
}

- (void)start
{
    dispatch_async(_queue, ^{
        const unsigned generation = ++self->_generation;
        [self stopCapture];
        publishState(Starting);
        switch ([AVCaptureDevice authorizationStatusForMediaType:AVMediaTypeVideo]) {
            case AVAuthorizationStatusAuthorized:
                [self startCapture];
                break;
            case AVAuthorizationStatusNotDetermined: {
                [AVCaptureDevice requestAccessForMediaType:AVMediaTypeVideo completionHandler:^(BOOL granted) {
                    dispatch_async(self->_queue, ^{
                        if (generation != self->_generation) return;
                        if (granted) [self startCapture];
                        else publishState(Denied);
                    });
                }];
                break;
            }
            default:
                publishState(Denied);
                break;
        }
    });
}

- (void)stop
{
    dispatch_async(_queue, ^{
        ++self->_generation;
        publishState(Off);
        [self stopCapture];
    });
}

- (void)stopCapture
{
    if (!_session) return;
    for (AVCaptureOutput *output in _session.outputs)
        if ([output isKindOfClass:[AVCaptureVideoDataOutput class]])
            [(AVCaptureVideoDataOutput *)output setSampleBufferDelegate:nil queue:nullptr];
    [_session stopRunning];
    _session = nil;
}

- (void)startCapture
{
    AVCaptureDevice *camera = [AVCaptureDevice defaultDeviceWithDeviceType:AVCaptureDeviceTypeBuiltInWideAngleCamera
                                                               mediaType:AVMediaTypeVideo
                                                                position:AVCaptureDevicePositionFront];
    AVCaptureDeviceInput *input = camera ? [AVCaptureDeviceInput deviceInputWithDevice:camera error:nil] : nil;
    AVCaptureSession *session = [AVCaptureSession new];
    AVCaptureVideoDataOutput *output = [AVCaptureVideoDataOutput new];
    if (!input || ![session canAddInput:input] || ![session canAddOutput:output]) {
        publishState(Unavailable);
        return;
    }
    if ([session canSetSessionPreset:AVCaptureSessionPreset640x480])
        session.sessionPreset = AVCaptureSessionPreset640x480;
    [session addInput:input];
    [session addOutput:output];
    output.videoSettings = @{(id)kCVPixelBufferPixelFormatTypeKey: @(kCVPixelFormatType_32BGRA)};
    output.alwaysDiscardsLateVideoFrames = YES;
    AVCaptureConnection *connection = [output connectionWithMediaType:AVMediaTypeVideo];
    if (connection.isVideoOrientationSupported) connection.videoOrientation = AVCaptureVideoOrientationPortrait;
    if (connection.isVideoMirroringSupported) {
        connection.automaticallyAdjustsVideoMirroring = NO;
        connection.videoMirrored = NO;
    }
    [output setSampleBufferDelegate:self queue:_queue];
    _lastSkeletonAt = 0;
    _session = session;
    [session startRunning];
    publishState(session.isRunning ? Running : Unavailable);
}

- (void)captureOutput:(AVCaptureOutput *)output
 didOutputSampleBuffer:(CMSampleBufferRef)buffer
        fromConnection:(AVCaptureConnection *)connection
{
    @autoreleasepool {
        float sample[sampleSize] = {};
        VNImageRequestHandler *handler = [[VNImageRequestHandler alloc] initWithCMSampleBuffer:buffer
                                                                                orientation:kCGImagePropertyOrientationUp
                                                                                    options:@{}];
        // The shot is controlled by hand observations even when the torso is out of frame.
        if ([handler performRequests:@[_hands] error:nil]) {
            int slot = jointCount;
            for (VNHumanHandPoseObservation *hand in _hands.results) {
                VNRecognizedPoint *wrist = [hand recognizedPointForJointName:VNHumanHandPoseObservationJointNameWrist error:nil];
                if (!wrist || slot >= jointCount + 2) continue;
                sample[slot * 3] = wrist.location.x;
                sample[slot * 3 + 1] = 1.0 - wrist.location.y;
                sample[slot * 3 + 2] = wrist.confidence;
                ++slot;
            }
        }
        // Replay still receives an optional upper-body skeleton, sampled independently.
        double now = CMTimeGetSeconds(CMClockGetTime(CMClockGetHostTimeClock()));
        if (now - _lastSkeletonAt >= 0.12) {
            _lastSkeletonAt = now;
            memset(_skeleton, 0, sizeof _skeleton);
            if ([handler performRequests:@[_request] error:nil] && _request.results.count == 1) {
                VNHumanBodyPoseObservation *pose = _request.results.firstObject;
                for (int i = 0; i < jointCount; ++i) {
                    VNRecognizedPoint *point = [pose recognizedPointForJointName:_joints[i] error:nil];
                    if (!point) continue;
                    _skeleton[i * 3] = point.location.x;
                    _skeleton[i * 3 + 1] = 1.0 - point.location.y;
                    _skeleton[i * 3 + 2] = point.confidence;
                }
            }
        }
        memcpy(sample, _skeleton, sizeof _skeleton);
        std::lock_guard<std::mutex> guard(sampleLock);
        latestCaptureTime = CMSampleBufferGetPresentationTimeStamp(buffer);
        memcpy(latest, sample, sizeof latest);
        hasPreview = copyMirroredPreview(CMSampleBufferGetImageBuffer(buffer), latestPreview);
        ++sequence;
    }
}

@end

static AibaPoseCamera *cameraInstance()
{
    static AibaPoseCamera *instance;
    static dispatch_once_t once;
    dispatch_once(&once, ^{ instance = [AibaPoseCamera new]; });
    return instance;
}

extern "C" void AibaPoseStart() { [cameraInstance() start]; }
extern "C" void AibaPoseStop() { [cameraInstance() stop]; }
extern "C" void AibaPoseOpenSettings()
{
    dispatch_async(dispatch_get_main_queue(), ^{
        NSURL *url = [NSURL URLWithString:UIApplicationOpenSettingsURLString];
        [UIApplication.sharedApplication openURL:url options:@{} completionHandler:nil];
    });
}
extern "C" int AibaPosePoll(int *frame, float *sample, int length, uint8_t *preview, int lengthBytes, int *previewAvailable)
{
    std::lock_guard<std::mutex> guard(sampleLock);
    *previewAvailable = 0;
    if (state == Running && sequence != 0 && *frame != sequence && length == sampleSize) {
        memcpy(sample, latest, sizeof latest);
        const double age = CMTimeGetSeconds(CMTimeSubtract(CMClockGetTime(CMClockGetHostTimeClock()), latestCaptureTime));
        sample[sampleSize - 1] = std::isfinite(age) && age >= 0 ? static_cast<float>(age) : -1;
        if (hasPreview && preview && lengthBytes == previewSize) {
            memcpy(preview, latestPreview, previewSize);
            *previewAvailable = 1;
        }
    }
    *frame = sequence;
    return state;
}
