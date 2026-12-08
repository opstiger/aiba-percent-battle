using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Synchronizes the shooter avatar, ball rack, Qingzi passer assistant, and match camera
    /// across all 5 NBA 3-point arc spots during 3PT Contest and Free Practice modes.
    /// </summary>
    public sealed class TrainingGymSpotSynchronizer : MonoBehaviour
    {
        private TrainingGymRackRushDriver liveDriver;
        private TrainingGymCameraRig cameraRig;
        private BallRackStockVisual rackVisual;
        private Transform qingziRoot;
        private int lastSpotIndex = -1;
        private Vector3 defaultCamPos;
        private Quaternion defaultCamRot;
        private Vector3 defaultQingziPos;
        private Quaternion defaultQingziRot;
        private bool defaultsSaved;

        private void Start()
        {
            liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            cameraRig = FindFirstObjectByType<TrainingGymCameraRig>();
            rackVisual = FindFirstObjectByType<BallRackStockVisual>();
            var qGo = GameObject.Find("QingziAssistant") ?? GameObject.Find("PasserQingzi");
            if (qGo != null) qingziRoot = qGo.transform;
        }

        private void LateUpdate()
        {
            if (liveDriver == null || liveDriver.Session == null) return;
            if (!liveDriver.IsInMenu && liveDriver.Session.Mode == GameModeKind.Panoramic)
            {
                // iOS CoreMotion Gyro feed when running on device with gyroscope
                if (SystemInfo.supportsGyroscope && !liveDriver.Session.Panoramic.UsingSimulatedAngle)
                {
                    if (!Input.gyro.enabled) Input.gyro.enabled = true;
                    Quaternion att = Input.gyro.attitude;
                    // Convert right-handed iOS CoreMotion attitude to Unity world direction
                    Quaternion unityAtt = new Quaternion(att.x, att.y, -att.z, -att.w);
                    Vector3 fwd = unityAtt * Vector3.forward;
                    Vector3 up = unityAtt * Vector3.up;
                    double heading = PanoramicArcController.ExtractHorizontalHeading(fwd.x, fwd.y, fwd.z, up.x, up.z);
                    liveDriver.Session.Panoramic.FeedHeadingRadians(heading);
                }
                ApplyCustomOrigin(liveDriver.Session.CurrentShooterOrigin, false);
                lastSpotIndex = -999;
                return;
            }

            int spotIdx = 2;
            bool isBattle = false;
            if (!liveDriver.IsInMenu)
            {
                var mode = liveDriver.Session.Mode;
                isBattle = mode == GameModeKind.PercentBattle;
                spotIdx = (mode == GameModeKind.ThreePointContest || mode == GameModeKind.FreePractice ||
                    mode == GameModeKind.RackRushClassic || mode == GameModeKind.RackRushSpeed100 || isBattle)
                    ? liveDriver.Session.ActiveSpotIndex
                    : 2;
            }

            int key = (isBattle ? 100 : 0) + spotIdx;
            if (key == lastSpotIndex) return;
            lastSpotIndex = key;
            if (!isBattle) cameraRig?.SetSpotIndex(spotIdx, applyAnchors: false);
            ApplySpot(spotIdx, isBattle);
        }

        public void ApplySpot(int spotIndex, bool battleMode = false)
        {
            CourtPoint origin = battleMode
                ? PercentBattleSpots.Get(spotIndex).Origin
                : ThreePointSpots.Get(spotIndex).Origin;
            ApplyCustomOrigin(origin, spotIndex == 2);
        }

        public void ApplyCustomOrigin(CourtPoint origin, bool useDefaultTopPose)
        {
            Vector3 hoopGround = new Vector3(TrainingGymConfig.HoopCenter.x, 0f, TrainingGymConfig.HoopCenter.z);
            Vector3 shooterPos = new Vector3((float)origin.x, 0f, (float)origin.z);
            Vector3 toHoop = hoopGround - shooterPos;
            toHoop.y = 0f;
            if (toHoop.sqrMagnitude < 0.01f) toHoop = Vector3.back;
            Vector3 fwd = toHoop.normalized;
            Quaternion faceHoop = Quaternion.LookRotation(fwd, Vector3.up);
            Vector3 right = faceHoop * Vector3.right;

            var cam = Camera.main;
            if (!defaultsSaved)
            {
                if (cam != null)
                {
                    defaultCamPos = cam.transform.position;
                    defaultCamRot = cam.transform.rotation;
                }
                if (qingziRoot != null)
                {
                    defaultQingziPos = qingziRoot.position;
                    defaultQingziRot = qingziRoot.rotation;
                }
                defaultsSaved = true;
            }

            var anim = FindFirstObjectByType<TrainingGymShooterAnimator>();
            if (anim != null)
                anim.transform.SetPositionAndRotation(shooterPos, faceHoop);

            if (rackVisual != null)
            {
                CurryPreviewRackGeometry.Mount(shooterPos, TrainingGymConfig.HoopCenter, 1,
                    out var rackPosition, out var rackRotation);
                rackVisual.transform.SetPositionAndRotation(rackPosition, rackRotation);
            }

            if (qingziRoot != null)
            {
                if (useDefaultTopPose)
                    qingziRoot.SetPositionAndRotation(defaultQingziPos, defaultQingziRot);
                else
                    qingziRoot.SetPositionAndRotation(shooterPos + right * 1.48f + fwd * 0.25f, Quaternion.LookRotation(-right, Vector3.up));
            }

            if (cam != null && cameraRig == null)
            {
                if (useDefaultTopPose)
                {
                    cam.transform.SetPositionAndRotation(defaultCamPos, defaultCamRot);
                }
                else
                {
                    Vector3 backDir = -fwd;
                    cam.transform.position = shooterPos + backDir * 3.65f + Vector3.up * 3.05f;
                    cam.transform.LookAt(new Vector3(0f, 2.25f, TrainingGymConfig.HoopCenter.z), Vector3.up);
                }
            }
        }
    }
}
