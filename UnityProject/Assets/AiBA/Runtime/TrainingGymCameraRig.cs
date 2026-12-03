using UnityEngine;

namespace AiBA.Runtime
{
    public sealed class TrainingGymCameraRig : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Transform shooterAnchor;
        [SerializeField] private Transform ballRackAnchor;
        [SerializeField] private GymCameraPreset activePreset = GymCameraPreset.Match;
        [SerializeField] private int activeSpotIndex = 2; // Top of Key

        public GymCameraPreset ActivePreset => activePreset;
        public int ActiveSpotIndex => activeSpotIndex;
        public string ActiveSpotName => TrainingGymConfig.Racks[Mathf.Clamp(activeSpotIndex, 0, TrainingGymConfig.Racks.Length - 1)].Name;

        private void Awake()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
            }
            ApplySpotAndCamera();
        }

        private void LateUpdate()
        {
            ApplyCameraOnly();
        }

        public void SetCameraPreset(GymCameraPreset preset)
        {
            activePreset = preset;
            ApplyCameraOnly();
        }

        public void CycleCameraPreset()
        {
            int next = ((int)activePreset + 1) % 3;
            SetCameraPreset((GymCameraPreset)next);
        }

        public void SetSpotIndex(int index)
        {
            int count = TrainingGymConfig.Racks.Length;
            activeSpotIndex = ((index % count) + count) % count;
            ApplySpotAndCamera();
        }

        public void NextSpot()
        {
            SetSpotIndex(activeSpotIndex + 1);
        }

        private void ApplySpotAndCamera()
        {
            Vector3 spot = TrainingGymConfig.Racks[Mathf.Clamp(activeSpotIndex, 0, TrainingGymConfig.Racks.Length - 1)].Position;
            Vector3 toHoop = TrainingGymConfig.HoopCenter - spot;
            toHoop.y = 0f;
            if (toHoop.sqrMagnitude < 0.0001f) toHoop = TrainingGymConfig.AttackDirection;
            toHoop.Normalize();

            if (shooterAnchor != null)
            {
                shooterAnchor.position = spot;
                shooterAnchor.rotation = Quaternion.LookRotation(toHoop, Vector3.up);
            }

            if (ballRackAnchor != null)
            {
                Vector3 leftSide = Vector3.Cross(Vector3.up, toHoop).normalized;
                ballRackAnchor.position = spot + leftSide * 0.95f + toHoop * 0.15f;
                ballRackAnchor.rotation = Quaternion.LookRotation(toHoop, Vector3.up);
            }

            ApplyCameraOnly();
        }

        private void ApplyCameraOnly()
        {
            if (targetCamera == null) return;

            Vector3 spot = shooterAnchor != null
                ? shooterAnchor.position
                : TrainingGymConfig.Racks[Mathf.Clamp(activeSpotIndex, 0, TrainingGymConfig.Racks.Length - 1)].Position;

            Vector3 forward = TrainingGymConfig.HoopCenter - spot;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = TrainingGymConfig.AttackDirection;
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;

            bool isPortrait = Screen.height > Screen.width;

            switch (activePreset)
            {
                case GymCameraPreset.Match:
                    targetCamera.fieldOfView = isPortrait ? 72f : 60f;
                    targetCamera.transform.position = spot - forward * (isPortrait ? 4.9f : 4.2f) + Vector3.up * (isPortrait ? 3.25f : 2.95f);
                    Vector3 matchLook = Vector3.Lerp(spot + Vector3.up * 1.45f, TrainingGymConfig.HoopCenter + Vector3.down * 0.35f, 0.72f);
                    targetCamera.transform.LookAt(matchLook, Vector3.up);
                    break;

                case GymCameraPreset.Front:
                    targetCamera.fieldOfView = 42f;
                    targetCamera.transform.position = spot + forward * 3.2f + Vector3.up * 1.15f;
                    targetCamera.transform.LookAt(spot + Vector3.up * 1.02f, Vector3.up);
                    break;

                case GymCameraPreset.SideClear:
                    targetCamera.fieldOfView = 44f;
                    // Opposite side of the ball rack so shoes and floor contact are unobstructed.
                    targetCamera.transform.position = spot - right * 3.6f + Vector3.up * 1.00f;
                    targetCamera.transform.LookAt(spot + Vector3.up * 0.96f, Vector3.up);
                    break;
            }
        }
    }
}
