using UnityEngine;

namespace AiBA.Runtime
{
    /// <summary>
    /// Pre-G3 dual-body character verification harness (AVA-01 / AVA-02 prep).
    /// Drives star30 (65-bone guard) and nvidia23 (35-bone forward) through parallel,
    /// crossover, and close-guard contact drills with real capsule separation & telemetry.
    /// </summary>
    public sealed class CharacterLabController : MonoBehaviour
    {
        [SerializeField] private AvatarBodyProfile avatarA; // star30 (65-bone)
        [SerializeField] private AvatarBodyProfile avatarB; // nvidia23 (35-bone)
        [SerializeField] private Camera labCamera;
        [SerializeField] private CharacterLabDrill activeDrill = CharacterLabDrill.IdlePose;
        [SerializeField] private int cameraAngleIndex = 0; // 0=Front, 1=Side, 2=Match

        private float drillTime;
        private float lastCenterDistance;
        private float lastMinAllowedDistance;
        private float lastPenetrationMm;

        private void Awake()
        {
            if (labCamera == null) labCamera = Camera.main;
            if (avatarA != null) avatarA.CacheMixamoBones();
            if (avatarB != null) avatarB.CacheMixamoBones();
            ApplyDrill(0f);
            ApplyCamera();
        }

        private void Update()
        {
            drillTime += Time.deltaTime;
            ApplyDrill(drillTime);
            ResolveCapsuleContact();
            ApplyCamera();
        }

        public void SetDrill(CharacterLabDrill drill)
        {
            activeDrill = drill;
            drillTime = 0f;
            ApplyDrill(0f);
            ResolveCapsuleContact();
        }

        private void ApplyDrill(float t)
        {
            if (avatarA == null || avatarB == null) return;

            Vector3 posA;
            Vector3 posB;
            Vector3 lookA = Vector3.back; // face -Z toward hoop
            Vector3 lookB = Vector3.back;

            switch (activeDrill)
            {
                case CharacterLabDrill.ParallelRun:
                    float zShift = Mathf.Sin(t * 2.2f) * 2.2f;
                    posA = new Vector3(-0.65f, 0f, -1.0f + zShift);
                    posB = new Vector3(0.65f, 0f, -1.0f + zShift);
                    break;

                case CharacterLabDrill.CrossOver:
                    float phase = Mathf.PingPong(t * 0.55f, 1f);
                    float xA = Mathf.Lerp(-1.6f, 1.6f, phase);
                    float xB = Mathf.Lerp(1.6f, -1.6f, phase);
                    posA = new Vector3(xA, 0f, -1.0f);
                    posB = new Vector3(xB, 0f, -1.0f + Mathf.Sin(phase * Mathf.PI) * 0.25f);
                    lookA = new Vector3(xA < 0 ? 1f : -1f, 0f, -0.3f).normalized;
                    lookB = new Vector3(xB < 0 ? 1f : -1f, 0f, -0.3f).normalized;
                    break;

                case CharacterLabDrill.CloseGuard:
                    float sway = Mathf.Sin(t * 3.0f) * 0.45f;
                    posA = new Vector3(sway, 0f, -0.6f);
                    posB = new Vector3(sway * 0.85f, 0f, -1.25f);
                    lookA = Vector3.back;
                    lookB = Vector3.forward; // defender facing shooter
                    break;

                default: // IdlePose side-by-side comparison
                    posA = new Vector3(-0.72f, 0f, -0.8f);
                    posB = new Vector3(0.72f, 0f, -0.8f);
                    break;
            }

            avatarA.transform.position = posA;
            avatarA.transform.rotation = Quaternion.LookRotation(lookA, Vector3.up);
            avatarB.transform.position = posB;
            avatarB.transform.rotation = Quaternion.LookRotation(lookB, Vector3.up);
        }

        private void ResolveCapsuleContact()
        {
            if (avatarA == null || avatarB == null) return;

            Vector3 a = avatarA.transform.position;
            Vector3 b = avatarB.transform.position;
            Vector2 delta = new Vector2(b.x - a.x, b.z - a.z);
            float dist = delta.magnitude;
            float minDist = avatarA.capsuleRadiusMeters + avatarB.capsuleRadiusMeters;

            lastCenterDistance = dist;
            lastMinAllowedDistance = minDist;

            if (dist < minDist)
            {
                float overlap = minDist - dist;
                lastPenetrationMm = overlap * 1000f;
                Vector2 dir = dist > 0.0001f ? delta / dist : Vector2.right;
                Vector3 push = new Vector3(dir.x, 0f, dir.y) * (overlap * 0.5f);
                avatarA.transform.position = a - push;
                avatarB.transform.position = b + push;
            }
            else
            {
                lastPenetrationMm = 0f;
            }
        }

        private void ApplyCamera()
        {
            if (labCamera == null || avatarA == null || avatarB == null) return;
            Vector3 mid = (avatarA.transform.position + avatarB.transform.position) * 0.5f;
            Vector3 target = mid + Vector3.up * 0.98f;

            switch (cameraAngleIndex)
            {
                case 0: // Front comparison
                    labCamera.fieldOfView = 40f;
                    labCamera.transform.position = mid + new Vector3(0f, 1.12f, -3.55f);
                    break;
                case 1: // Side full-body
                    labCamera.fieldOfView = 42f;
                    labCamera.transform.position = mid + new Vector3(3.8f, 1.02f, -0.15f);
                    break;
                default: // Match angle
                    labCamera.fieldOfView = 56f;
                    labCamera.transform.position = mid + new Vector3(0f, 2.75f, 3.8f);
                    break;
            }
            labCamera.transform.LookAt(target, Vector3.up);
        }

        private void OnGUI()
        {
            Rect safe = Screen.safeArea;
            float x = safe.x + 14f;
            float y = Screen.height - (safe.y + safe.height) + 14f;

            GUI.Box(new Rect(x, y, 360f, 132f), "AiBA CharacterLab (AVA-01 / AVA-02 Prep)");
            GUI.Label(new Rect(x + 12f, y + 26f, 340f, 22f),
                $"Drill: {activeDrill}  |  Dist: {lastCenterDistance:F2}m (Min {lastMinAllowedDistance:F2}m)");
            GUI.Label(new Rect(x + 12f, y + 48f, 340f, 22f),
                $"Capsule Overlap Resolved: {lastPenetrationMm:F1} mm  |  A=star30(65b) B=nvidia23(35b)");

            if (GUI.Button(new Rect(x + 12f, y + 76f, 104f, 28f), "Next Drill"))
            {
                SetDrill((CharacterLabDrill)(((int)activeDrill + 1) % 4));
            }
            if (GUI.Button(new Rect(x + 124f, y + 76f, 114f, 28f), "Switch Cam"))
            {
                cameraAngleIndex = (cameraAngleIndex + 1) % 3;
                ApplyCamera();
            }
        }
    }
}
