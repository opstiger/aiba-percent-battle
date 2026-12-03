#import <AVFoundation/AVFoundation.h>
#import <Vision/Vision.h>
#include <mutex>
#include <cmath>
#include <cstring>

namespace {
constexpr int jointCount = 9;
constexpr int sampleSize = jointCount * 3 + 1;
enum CameraState { Off, Starting, Running, Denied, Unavailable };

std::mutex sampleLock;
float latest[sampleSize] = {};
int sequence = 0;
CameraState state = Off;

void publishState(CameraState value)
{
    std::lock_guard<std::mutex> guard(sampleLock);
    state = value;
    sequence = 0;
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
    unsigned _generation;
}

- (instancetype)init
{
    if ((self = [super init])) {
        _queue = dispatch_queue_create("aiBA.pose.camera", DISPATCH_QUEUE_SERIAL);
        _request = [VNDetectHumanBodyPoseRequest new];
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
    output.alwaysDiscardsLateVideoFrames = YES;
    AVCaptureConnection *connection = [output connectionWithMediaType:AVMediaTypeVideo];
    if (connection.isVideoOrientationSupported) connection.videoOrientation = AVCaptureVideoOrientationPortrait;
    if (connection.isVideoMirroringSupported) {
        connection.automaticallyAdjustsVideoMirroring = NO;
        connection.videoMirrored = NO;
    }
    [output setSampleBufferDelegate:self queue:_queue];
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
        if ([handler performRequests:@[_request] error:nil] && _request.results.count == 1) {
            VNHumanBodyPoseObservation *pose = _request.results.firstObject;
            for (int i = 0; i < jointCount; i++) {
                VNRecognizedPoint *point = [pose recognizedPointForJointName:_joints[i] error:nil];
                if (!point) continue;
                sample[i * 3] = point.location.x;
                sample[i * 3 + 1] = 1.0 - point.location.y;
                sample[i * 3 + 2] = point.confidence;
            }
        }
        double age = CMTimeGetSeconds(CMTimeSubtract(CMClockGetTime(CMClockGetHostTimeClock()),
                                                     CMSampleBufferGetPresentationTimeStamp(buffer)));
        sample[sampleSize - 1] = std::isfinite(age) && age >= 0 ? static_cast<float>(age) : -1;
        std::lock_guard<std::mutex> guard(sampleLock);
        memcpy(latest, sample, sizeof latest);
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
extern "C" int AibaPosePoll(int *frame, float *sample, int length)
{
    std::lock_guard<std::mutex> guard(sampleLock);
    *frame = sequence;
    if (state == Running && sequence != 0 && length == sampleSize)
        memcpy(sample, latest, sizeof latest);
    return state;
}
