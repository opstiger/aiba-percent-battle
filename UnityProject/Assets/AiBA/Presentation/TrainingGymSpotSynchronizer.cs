using AiBA.Bootstrap;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Synchronizes the shooter avatar, ball rack, and match camera smoothly around all 5
    /// 3-point arc spots during 3PT Contest and Free Practice modes.
    /// </summary>
    public sealed class TrainingGymSpotSynchronizer : MonoBehaviour
    {
        private TrainingGymRackRushDriver liveDriver;
        private TrainingGymCameraRig cameraRig;
        private BallRackStockVisual rackVisual;
        private int lastSpotIndex = -1;
        private Vector3 defaultCamPos;
        private Quaternion defaultCamRot;
        private bool camSaved;

        private void Start()
        {
            liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            cameraRig = FindFirstObjectByType<TrainingGymCameraRig>();
            rackVisual = FindFirstObjectByType<BallRackStockVisual>();
        }

        private void LateUpdate()
        {
            if (liveDriver == null || liveDriver.Session == null || liveDriver.IsInMenu) return;
            var mode = liveDriver.Session.Mode;
            int spotIdx = (mode == GameModeKind.ThreePointContest || mode == GameModeKind.FreePractice)
                ? liveDriver.Session.ActiveSpotIndex
                : 2;

            if (spotIdx == lastSpotIndex) return;
            lastSpotIndex = spotIdx;
            ApplySpot(spotIdx);
        }

        public void ApplySpot(int spotIndex)
        {
            var spot = ThreePointSpots.Get(spotIndex);
            Vector3 hoopGround = new Vector3(0f, 0f, -7.25f);
            Vector3 shooterPos = new Vector3((float)spot.Origin.x, 0f, (float)spot.Origin.z);
            Vector3 toHoop = (hoopGround - shooterPos);
            toHoop.y = 0f;
            if (toHoop.sqrMagnitude < 0.01f) toHoop = Vector3.back;
            Quaternion faceHoop = Quaternion.LookRotation(toHoop.normalized, Vector3.up);

            // Reposition active shooter avatar
            var anim = FindFirstObjectByType<TrainingGymShooterAnimator>();
            if (anim != null)
            {
                anim.transform.SetPositionAndRotation(shooterPos, faceHoop);
            }

            // Reposition ball rack to the shooter's right flank
            if (rackVisual != null)
            {
                Vector3 right = faceHoop * Vector3.right;
                rackVisual.transform.SetPositionAndRotation(shooterPos + right * 0.92f - toHoop.normalized * 0.15f, faceHoop);
            }

            // Orbit main match camera behind the shooter looking through the shooter to the rim
            var cam = Camera.main;
            if (cam != null && (cameraRig == null || cameraRig.ActivePreset.ToString() == "Match"))
            {
                if (!camSaved)
                {
                    defaultCamPos = cam.transform.position;
                    defaultCamRot = cam.transform.rotation;
                    camSaved = true;
                }
                if (spotIndex == 2)
                {
                    cam.transform.SetPositionAndRotation(defaultCamPos, defaultCamRot);
                }
                else
                {
                    Vector3 backDir = -toHoop.normalized;
                    cam.transform.position = shooterPos + backDir * 3.65f + Vector3.up * 3.05f;
                    cam.transform.LookAt(new Vector3(0f, 2.25f, -7.25f), Vector3.up);
                }
            }
        }
    }
}
