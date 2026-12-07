using System;
using System.IO;
using AiBA.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// Star30 shot-pose acceptance stills for the TT-AVA-04 keyframes.
    /// Entry: -executeMethod AiBA.Tests.Presentation.ShotPoseParityCapture.Capture
    /// Renders set-point, ball release, mid/finished wrist snap and landing from side and
    /// front three-quarter views, and logs the arm/elbow/knee angles of each pose.
    /// </summary>
    public static class ShotPoseParityCapture
    {
        private const string LabScenePath = "Assets/AiBA/Content/Scenes/CharacterLab.unity";

        private struct Pose
        {
            public string name;
            public AvatarShotPhase phase;
            public float t;
        }

        public static void Capture()
        {
            EditorSceneManager.OpenScene(LabScenePath, OpenSceneMode.Single);

            AvatarShotMotionController star30 = null;
            foreach (var c in UnityEngine.Object.FindObjectsByType<AvatarShotMotionController>(FindObjectsSortMode.None))
            {
                var profile = c.GetComponent<AvatarBodyProfile>();
                if (profile != null && profile.modelId == "star30") star30 = c;
                else c.gameObject.SetActive(false);
            }
            if (star30 == null) throw new InvalidOperationException("star30 AvatarShotMotionController missing in CharacterLab");

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../artifacts/qd-11"));
            Directory.CreateDirectory(outDir);

            var camera = Camera.main;
            if (camera == null) throw new InvalidOperationException("CharacterLab has no main camera");

            Vector3 anchor = new Vector3(0f, 0f, -0.8f);
            Quaternion facing = Quaternion.identity;
            Vector3 focus = anchor + new Vector3(0f, 1.35f, 0f);

            var poses = new[]
            {
                new Pose { name = "charge_setpoint", phase = AvatarShotPhase.Charge, t = 1f },
                new Pose { name = "release_mid", phase = AvatarShotPhase.Release, t = 0.5f },
                new Pose { name = "release", phase = AvatarShotPhase.Release, t = 1f },
                new Pose { name = "follow_snap_half", phase = AvatarShotPhase.FollowThrough, t = 0.23f },
                new Pose { name = "follow_snap_done", phase = AvatarShotPhase.FollowThrough, t = 0.46f },
                new Pose { name = "land_touchdown", phase = AvatarShotPhase.Land, t = 0.15f }
            };

            star30.ResetPoseBlend();
            star30.ResetBackstepTracker();

            foreach (var pose in poses)
            {
                star30.EvaluatePhase(pose.phase, pose.t, anchor, facing);
                LogAngles(star30, pose);

                camera.fieldOfView = 42f;
                camera.transform.position = anchor + new Vector3(3.6f, 1.25f, 0.15f);
                camera.transform.LookAt(focus, Vector3.up);
                CaptureCamera(camera, 900, 900, Path.Combine(outDir, $"shot_{pose.name}_side.png"));

                camera.fieldOfView = 40f;
                camera.transform.position = anchor + new Vector3(-2.3f, 1.55f, 2.7f);
                camera.transform.LookAt(focus, Vector3.up);
                CaptureCamera(camera, 900, 900, Path.Combine(outDir, $"shot_{pose.name}_front34.png"));
            }

            Debug.Log($"[AiBA][QD-11] captured {poses.Length} shot poses to {outDir}");
        }

        private static void LogAngles(AvatarShotMotionController controller, Pose pose)
        {
            Transform shoulder = Bone(controller, "RightArm");
            Transform elbow = Bone(controller, "RightForeArm");
            Transform wrist = Bone(controller, "RightHand");
            Transform finger = Bone(controller, "RightHandMiddle1") ?? Bone(controller, "RightHandIndex1");
            Transform lThigh = Bone(controller, "LeftUpLeg");
            Transform lKnee = Bone(controller, "LeftLeg");
            Transform lAnkle = Bone(controller, "LeftFoot");
            Transform rThigh = Bone(controller, "RightUpLeg");
            Transform rKnee = Bone(controller, "RightLeg");
            Transform rAnkle = Bone(controller, "RightFoot");
            Transform hips = Bone(controller, "Hips");
            Transform spine = Bone(controller, "Spine");
            if (shoulder == null || elbow == null || wrist == null || finger == null) return;

            Vector3 upper = elbow.position - shoulder.position;
            Vector3 fore = wrist.position - elbow.position;
            Vector3 hand = finger.position - wrist.position;
            Vector3 torso = spine.position - hips.position;
            float armElev = Elevation(upper);
            float foreElev = Elevation(fore);
            float handElev = Elevation(hand);
            float elbowAngle = Vector3.Angle(upper, fore);
            float handAngle = Vector3.Angle(fore, hand);
            float spineLean = Mathf.Asin(Mathf.Clamp(torso.normalized.z, -1f, 1f)) * Mathf.Rad2Deg;
            float kneeL = lThigh != null && lKnee != null && lAnkle != null
                ? Vector3.Angle(lKnee.position - lThigh.position, lAnkle.position - lKnee.position) : 0f;
            float kneeR = rThigh != null && rKnee != null && rAnkle != null
                ? Vector3.Angle(rKnee.position - rThigh.position, rAnkle.position - rKnee.position) : 0f;
            Vector3 wristLocal = controller.transform.InverseTransformPoint(wrist.position);
            var profile = controller.GetComponent<AvatarBodyProfile>();
            var ball = profile != null ? profile.heldBall : null;
            string ballInfo = "";
            if (ball != null && ball.gameObject.activeSelf)
            {
                Vector3 ballLocal = controller.transform.InverseTransformPoint(ball.position);
                float wristToBall = Vector3.Distance(ball.position, wrist.position);
                ballInfo = $" ballLocal=({ballLocal.x:F3},{ballLocal.y:F3},{ballLocal.z:F3})" +
                           $" ballScale={ball.lossyScale.x:F3} wristToBall={wristToBall:F3}";
            }

            Debug.Log($"[AiBA][QD-11] {pose.name}: arm={armElev:F1} fore={foreElev:F1} elbow={elbowAngle:F1} " +
                      $"hand={handElev:F1} handFore={handAngle:F1} spine={Mathf.Abs(spineLean):F1} " +
                      $"kneeL={kneeL:F1} kneeR={kneeR:F1} wristLocal=({wristLocal.x:F3},{wristLocal.y:F3},{wristLocal.z:F3})" + ballInfo);
        }

        private static float Elevation(Vector3 dir)
        {
            return dir.sqrMagnitude < 1e-8f ? 0f : Mathf.Asin(Mathf.Clamp(dir.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        private static Transform Bone(AvatarShotMotionController controller, string name)
        {
            string wanted = Normalize(name);
            Transform suffixMatch = null;
            foreach (var t in controller.GetComponentsInChildren<Transform>(true))
            {
                string candidate = Normalize(t.name);
                if (candidate == wanted) return t;
                if (suffixMatch == null && candidate.EndsWith(wanted, StringComparison.Ordinal)) suffixMatch = t;
            }
            return suffixMatch;
        }

        private static string Normalize(string raw)
        {
            var chars = new System.Text.StringBuilder(raw.Length);
            foreach (char c in raw)
            {
                if (char.IsLetterOrDigit(c)) chars.Append(char.ToLowerInvariant(c));
            }
            return chars.ToString();
        }

        private static void CaptureCamera(Camera cam, int w, int h, string filePath)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(filePath, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }
    }
}
