using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// G2 automated EditMode gates for U-FX-01 and U-VENUE-LUNAR.
    /// Written after G1 sign-off (tracker 2026-12-07 15:49, c472f17f).
    /// Does not implement either unit: feature code stays blocked on golden standard §9.4
    /// until a P0 path passes G4. This assembly only adds the gates + L2 ledger hook.
    /// Entry: -executeMethod AiBA.Tests.Presentation.UFx01UVenueLunarParityCheck.Run
    /// </summary>
    public static class UFx01UVenueLunarParityCheck
    {
        public const float VisualBallDiameterMeters = 0.2496f;
        public const float VisibleFlightFrameRatioMin = 0.95f;
        public const string ReportPath = "artifacts/g2-ufx01-uvenue-lunar/g2-run.txt";

        /// <summary>
        /// Mixamo-normalized suffixes used as the 9 key joints.
        /// DEVICE-9-CARDS names "9 个关键关节" but does not list them; this is the gate set.
        /// </summary>
        public static readonly string[] KeyJointSuffixes =
        {
            "Head", "Spine", "Hips",
            "LeftArm", "RightArm",
            "LeftHand", "RightHand",
            "LeftFoot", "RightFoot"
        };

        public static float VisualBallRadiusMeters => VisualBallDiameterMeters * 0.5f;

        public struct OcclusionHit
        {
            public string TargetName;
            public string ColliderName;
            public float Distance;
        }

        [MenuItem("AiBA/Verify/U-FX-01 + U-VENUE-LUNAR G2 Parity Check")]
        public static void Run()
        {
            var failures = new List<string>();
            try
            {
                CheckFirstPerfectTrigger(failures);
                CheckFivePointStarSdf(failures);
                CheckColorProgressionTable(failures);
                CheckTrailFollowsBallRadius(failures);
                CheckSixCameraPresets(failures);
                CheckNineJointGateSynthetic(failures);
                CheckL2LedgerPresent(failures);
            }
            catch (Exception ex)
            {
                failures.Add("Unhandled: " + ex.GetType().Name + ": " + ex.Message);
            }

            var sb = new StringBuilder();
            sb.AppendLine("U-FX-01 / U-VENUE-LUNAR G2 gate  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("experience: 待复核 (compile/EditMode only; not 1:1)");
            if (failures.Count == 0)
            {
                sb.AppendLine("RESULT: PASS");
            }
            else
            {
                sb.AppendLine("RESULT: FAIL  count=" + failures.Count);
                for (int i = 0; i < failures.Count; i++)
                    sb.AppendLine("  - " + failures[i]);
            }

            WriteReport(sb.ToString());
            if (failures.Count > 0)
            {
                Debug.LogError("[AiBA][G2][U-FX-01/U-VENUE-LUNAR] FAIL:\n" + sb);
                throw new InvalidOperationException("[AiBA][G2][U-FX-01/U-VENUE-LUNAR] FAIL: " + failures.Count + " check(s). See " + ReportPath);
            }

            Debug.Log("[AiBA][G2][U-FX-01/U-VENUE-LUNAR] PASS: all G2 automated parity checks passed");
        }

        public static List<OcclusionHit> RaycastJointsAndBall(Camera cam, IList<Transform> joints, Transform ball, int sceneMask)
        {
            var hits = new List<OcclusionHit>();
            if (cam == null) throw new ArgumentNullException(nameof(cam));
            Vector3 origin = cam.transform.position;
            if (joints != null)
            {
                for (int i = 0; i < joints.Count; i++)
                    AccumulateRayHit(hits, origin, joints[i], sceneMask, joints, ball);
            }
            AccumulateRayHit(hits, origin, ball, sceneMask, joints, ball);
            return hits;
        }

        public static bool BallPathClearsColliders(IList<Vector3> path, int sceneMask, out string blocker)
        {
            blocker = null;
            if (path == null || path.Count < 2) return true;
            float radius = VisualBallRadiusMeters;
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 a = path[i - 1];
                Vector3 b = path[i];
                Vector3 delta = b - a;
                float dist = delta.magnitude;
                if (dist <= 1e-5f) continue;
                if (Physics.SphereCast(a, radius, delta / dist, out RaycastHit hit, dist, sceneMask, QueryTriggerInteraction.Ignore))
                {
                    blocker = hit.collider != null ? hit.collider.name : "unknown";
                    return false;
                }
            }
            return true;
        }

        public static float VisibleFlightFrameRatio(Camera cam, IList<Vector3> path, int sceneMask)
        {
            if (cam == null || path == null || path.Count == 0) return 0f;
            int visible = 0;
            Vector3 origin = cam.transform.position;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 p = path[i];
                Vector3 vp = cam.WorldToViewportPoint(p);
                if (vp.z <= 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f)
                    continue;
                Vector3 dir = p - origin;
                float dist = dir.magnitude;
                if (dist <= 1e-5f) { visible++; continue; }
                if (!Physics.Raycast(origin, dir / dist, out RaycastHit hit, dist, sceneMask, QueryTriggerInteraction.Ignore))
                    visible++;
            }
            return visible / (float)path.Count;
        }

        private static void CheckFirstPerfectTrigger(List<string> failures)
        {
            // Web shots.js:976 — b.perfect && (fly|path) triggers emitFire; streak is not the gate.
            var t = typeof(BallStreakTrailController);
            bool hasPerfectApi = HasMethodContaining(t, "Perfect") || HasMethodContaining(t, "EmitOnPerfect");
            var gateField = t.GetField("StreakGate", BindingFlags.Public | BindingFlags.Static);
            int gate = gateField != null ? (int)gateField.GetValue(null) : -1;

            var go = new GameObject("G2_UFx01_Trigger");
            try
            {
                var trail = go.AddComponent<BallStreakTrailController>();
                var ballGo = new GameObject("G2_UFx01_Ball");
                try
                {
                    trail.ResetOnSwitch();
                    trail.AttachToBall(ballGo.transform);
                    trail.SetStreak(0);
                    if (!hasPerfectApi && (gate > 0 || !trail.IsTrailActive))
                    {
                        failures.Add(
                            "U-FX-01 trigger: first perfect flight must emit at streak 0 (shots.js:976). " +
                            "Current StreakGate=" + gate + ", IsTrailActive=" + trail.IsTrailActive +
                            ", no perfect-flight API. Official LateUpdate still waits for streak>=" + gate + ".");
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(ballGo);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void CheckFivePointStarSdf(List<string> failures)
        {
            // comet-trail.js:86-130 sdStar5. Current builder is BuildFourPointStarTexture.
            var t = typeof(BallStreakTrailController);
            var fourPoint = t.GetMethod("BuildFourPointStarTexture", BindingFlags.NonPublic | BindingFlags.Static);
            bool hasSdStar5 = Shader.Find("AiBA/CometTrailStar5") != null
                              || Shader.Find("AiBA/sdStar5") != null
                              || FindShaderContaining("sdStar5");
            if (fourPoint != null && !hasSdStar5)
            {
                failures.Add(
                    "U-FX-01 stars: must be 5-point SDF (comet-trail.js sdStar5). " +
                    "Controller still has BuildFourPointStarTexture and no sdStar5 shader was found.");
            }
        }

        private static void CheckColorProgressionTable(List<string> failures)
        {
            var t = typeof(BallStreakTrailController);
            var colorsField = t.GetField("RainbowFlameColors", BindingFlags.NonPublic | BindingFlags.Static);
            if (colorsField == null)
            {
                failures.Add("U-FX-01 color: missing RainbowFlameColors table for level progression.");
                return;
            }

            var colors = colorsField.GetValue(null) as Color[];
            if (colors == null || colors.Length < 3)
            {
                failures.Add("U-FX-01 color: RainbowFlameColors must have at least 3 distinct level colors.");
                return;
            }

            bool distinct = false;
            for (int i = 1; i < colors.Length; i++)
            {
                if (ColorDistance(colors[0], colors[i]) > 0.04f) { distinct = true; break; }
            }
            if (!distinct)
                failures.Add("U-FX-01 color: RainbowFlameColors levels are not distinct (expected progression by hot level).");
        }

        private static void CheckTrailFollowsBallRadius(List<string> failures)
        {
            var go = new GameObject("G2_UFx01_Follow");
            var ballGo = new GameObject("G2_UFx01_FollowBall");
            try
            {
                var trail = go.AddComponent<BallStreakTrailController>();
                trail.ResetOnSwitch();
                Vector3 p = new Vector3(0.4f, 1.8f, 2.1f);
                ballGo.transform.position = p;
                trail.AttachToBall(ballGo.transform);
                trail.EmitFire(p);
                var posField = typeof(BallStreakTrailController).GetField("firePos", BindingFlags.NonPublic | BindingFlags.Instance);
                var pos = posField != null ? posField.GetValue(trail) as Vector3[] : null;
                if (pos == null || pos.Length == 0)
                {
                    failures.Add("U-FX-01 follow: cannot read firePos ring to assert ball-center fit.");
                    return;
                }

                // Newest slot is the one just written: fireIdx already advanced.
                var idxField = typeof(BallStreakTrailController).GetField("fireIdx", BindingFlags.NonPublic | BindingFlags.Instance);
                int idx = idxField != null ? (int)idxField.GetValue(trail) : 0;
                int last = (idx + BallStreakTrailController.FireN - 1) % BallStreakTrailController.FireN;
                float err = Vector3.Distance(pos[last], p);
                // emit jitter is ±0.05; visual radius is 0.1248. Threshold is ≤ ball radius.
                if (err > VisualBallRadiusMeters)
                {
                    failures.Add(
                        "U-FX-01 follow: emit offset " + err.ToString("F4") +
                        " m exceeds visual ball radius " + VisualBallRadiusMeters.ToString("F4") + " m.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(ballGo);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void CheckSixCameraPresets(List<string> failures)
        {
            var names = Enum.GetNames(typeof(GymCameraPreset));
            if (names == null || names.Length != 6)
            {
                failures.Add("U-VENUE-LUNAR cameras: GymCameraPreset must have 6 slots, found " + (names == null ? 0 : names.Length) + ".");
                return;
            }

            var required = new[] { "Match", "Front", "SideClear", "FirstPerson", "BroadcastCorner", "PregameOrbit" };
            for (int i = 0; i < required.Length; i++)
            {
                if ((GymCameraPreset)i != (GymCameraPreset)Enum.Parse(typeof(GymCameraPreset), required[i]))
                    failures.Add("U-VENUE-LUNAR cameras: expected " + required[i] + " at index " + i + ".");
            }
        }

        private static void CheckNineJointGateSynthetic(List<string> failures)
        {
            if (KeyJointSuffixes == null || KeyJointSuffixes.Length != 9)
            {
                failures.Add("U-VENUE-LUNAR joints: KeyJointSuffixes must list exactly 9 joints.");
                return;
            }

            // Algorithm self-check in an isolated EditMode physics scene. Not a formal venue run.
            var root = new GameObject("G2_UVenue_Synthetic");
            try
            {
                var camGo = new GameObject("G2_UVenue_Cam");
                camGo.transform.SetParent(root.transform, false);
                camGo.transform.position = new Vector3(0f, 2.4f, 6f);
                camGo.transform.LookAt(new Vector3(0f, 2.0f, 0f));
                var cam = camGo.AddComponent<Camera>();

                var joints = new List<Transform>();
                for (int i = 0; i < KeyJointSuffixes.Length; i++)
                {
                    var j = new GameObject("j_" + KeyJointSuffixes[i]);
                    j.transform.SetParent(root.transform, false);
                    j.transform.position = new Vector3(0f, 0.9f + i * 0.08f, 0f);
                    joints.Add(j.transform);
                }

                var ball = new GameObject("G2_UVenue_Ball");
                ball.transform.SetParent(root.transform, false);
                ball.transform.position = new Vector3(0.1f, 1.8f, 1.2f);

                int mask = ~0;
                var clearHits = RaycastJointsAndBall(cam, joints, ball.transform, mask);
                if (clearHits.Count != 0)
                    failures.Add("U-VENUE-LUNAR ray gate (synthetic clear): expected 0 hits, got " + clearHits.Count + ".");

                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "G2_UVenue_Blocker";
                wall.transform.SetParent(root.transform, false);
                wall.transform.position = new Vector3(0f, 1.8f, 3.5f);
                wall.transform.localScale = new Vector3(4f, 3f, 0.3f);
                BakePhysicsForEditModeQueries();

                var blockedHits = RaycastJointsAndBall(cam, joints, ball.transform, mask);
                if (blockedHits.Count == 0)
                    failures.Add("U-VENUE-LUNAR ray gate (synthetic blocked): expected hits on G2_UVenue_Blocker, got 0.");

                var pathClear = new List<Vector3> { new Vector3(0f, 2f, 2f), new Vector3(0f, 2.4f, 0.5f), new Vector3(0f, 3.05f, -8f) };
                if (!BallPathClearsColliders(pathClear, mask, out _))
                    failures.Add("U-VENUE-LUNAR ball path (synthetic clear arc) should not hit a collider.");

                var pathBlocked = new List<Vector3> { new Vector3(0f, 1.8f, 6f), new Vector3(0f, 1.8f, 0f) };
                if (BallPathClearsColliders(pathBlocked, mask, out string blocker) || string.IsNullOrEmpty(blocker))
                    failures.Add("U-VENUE-LUNAR ball path (synthetic through wall) must fail and name the collider.");

                float ratioBlocked = VisibleFlightFrameRatio(cam, pathBlocked, mask);
                if (ratioBlocked >= VisibleFlightFrameRatioMin)
                    failures.Add("U-VENUE-LUNAR visible-frame ratio through a wall should be < 0.95, got " + ratioBlocked.ToString("F3") + ".");

                // Live LunarCrater formal-session evaluation is intentionally not force-built here
                // (no Editor ForceShow / SetShotProgress). Hook is ready for a real kickoff later.
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CheckL2LedgerPresent(List<string> failures)
        {
            string rel = "docs/migration/L2-LEDGER-U-VENUE-LUNAR.zh-CN.md";
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", rel));
            if (!File.Exists(path))
            {
                // UnityProject/Assets -> repo root is two levels up; also try cwd-relative.
                string alt = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), rel));
                if (!File.Exists(alt))
                    failures.Add("U-VENUE-LUNAR L2 ledger missing: " + rel);
            }
        }

        private static void BakePhysicsForEditModeQueries()
        {
            Physics.SyncTransforms();
            var previous = Physics.simulationMode;
            try
            {
                Physics.simulationMode = SimulationMode.Script;
                Physics.Simulate(0.02f);
            }
            finally
            {
                Physics.simulationMode = previous;
            }
        }

        private static void AccumulateRayHit(List<OcclusionHit> hits, Vector3 origin, Transform target, int sceneMask, IList<Transform> joints, Transform ball)
        {
            if (target == null) return;
            Vector3 dest = target.position;
            Vector3 dir = dest - origin;
            float dist = dir.magnitude;
            if (dist <= 1e-5f) return;
            if (!Physics.Raycast(origin, dir / dist, out RaycastHit hit, dist, sceneMask, QueryTriggerInteraction.Ignore))
                return;
            if (IsSelfOrBall(hit.collider, joints, ball))
                return;
            hits.Add(new OcclusionHit
            {
                TargetName = target.name,
                ColliderName = hit.collider != null ? hit.collider.name : "unknown",
                Distance = hit.distance
            });
        }

        private static bool IsSelfOrBall(Collider col, IList<Transform> joints, Transform ball)
        {
            if (col == null) return false;
            Transform t = col.transform;
            if (ball != null && (t == ball || t.IsChildOf(ball))) return true;
            if (joints == null) return false;
            for (int i = 0; i < joints.Count; i++)
            {
                if (joints[i] == null) continue;
                if (t == joints[i] || t.IsChildOf(joints[i]) || joints[i].IsChildOf(t))
                    return true;
            }
            return false;
        }

        private static bool HasMethodContaining(Type t, string token)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            var methods = t.GetMethods(flags);
            for (int i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static bool FindShaderContaining(string token)
        {
            string[] guids = AssetDatabase.FindAssets("t:Shader");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path)) continue;
                if (path.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                var sh = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (sh != null && sh.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static float ColorDistance(Color a, Color b)
        {
            float dr = a.r - b.r, dg = a.g - b.g, db = a.b - b.b;
            return Mathf.Sqrt(dr * dr + dg * dg + db * db);
        }

        private static void WriteReport(string text)
        {
            try
            {
                string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
                string path = Path.Combine(root, ReportPath);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, text, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[AiBA][G2] could not write report: " + ex.Message);
            }
        }
    }
}
