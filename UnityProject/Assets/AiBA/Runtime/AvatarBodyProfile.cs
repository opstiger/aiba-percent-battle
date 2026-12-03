using UnityEngine;

namespace AiBA.Runtime
{
    public enum CharacterLabDrill
    {
        IdlePose = 0,
        ParallelRun = 1,
        CrossOver = 2,
        CloseGuard = 3
    }

    /// <summary>
    /// Per-body-type collision capsule, grounding, and hand-ball contact calibration
    /// derived from FZ-03 measurements (v2.49.16 / 71d3509).
    /// </summary>
    public sealed class AvatarBodyProfile : MonoBehaviour
    {
        public string modelId = "star30";
        public float targetHeightMeters = 1.84f;
        public float capsuleRadiusMeters = 0.34f;
        public float capsuleHeightMeters = 1.84f;
        public float handBallNormalOffsetMeters = 0.015f;
        public float groundToleranceMeters = 0.010f;

        [HideInInspector] public Transform rightHandBone;
        [HideInInspector] public Transform leftHandBone;
        [HideInInspector] public Transform leftToeBone;
        [HideInInspector] public Transform rightToeBone;
        [HideInInspector] public Transform heldBall;

        public void CacheMixamoBones()
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (rightHandBone == null && (n.EndsWith("RightHandMiddle1") || n.EndsWith("RightHand")))
                    rightHandBone = t;
                else if (leftHandBone == null && (n.EndsWith("LeftHandMiddle1") || n.EndsWith("LeftHand")))
                    leftHandBone = t;
                else if (leftToeBone == null && (n.EndsWith("LeftToeBase") || n.EndsWith("LeftFoot")))
                    leftToeBone = t;
                else if (rightToeBone == null && (n.EndsWith("RightToeBase") || n.EndsWith("RightFoot")))
                    rightToeBone = t;
            }
        }

        public float ComputeRendererMinY()
        {
            float minY = float.MaxValue;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (heldBall != null && r.transform == heldBall) continue;
                if (r.bounds.min.y < minY) minY = r.bounds.min.y;
            }
            return minY == float.MaxValue ? transform.position.y : minY;
        }

        public void GroundToFloor(float floorY = 0f)
        {
            float minY = ComputeRendererMinY();
            float delta = floorY - minY;
            if (Mathf.Abs(delta) > 0.0005f)
            {
                transform.position += new Vector3(0f, delta, 0f);
            }
        }
    }
}
