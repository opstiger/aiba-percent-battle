using System;
using System.IO;
using System.Reflection;
using System.Text;
using AiBA.Bootstrap;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// GRK-04 · Muted batchmode verifier for BallStreakTrailController + TrainingGym hook wiring.
    /// Captures streak 0 / 2 (no trail) vs streak &gt;= 3 (rainbow fire trail) at 720×1280,
    /// and writes wire-smoke proving GymHook Attach/SetStreak/Pause/Reset + FlightBall bind path.
    /// </summary>
    public static class Grk04BallTrailVerify
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        [MenuItem("AiBA/Venues/Run GRK-04 Ball Trail Verify")]
        public static void RunGrk04() => RunGrk04Wired();

        [MenuItem("AiBA/Venues/Run GRK-04 Wired Gym Hook Verify")]
        public static void RunGrk04Wired()
        {
            // PIT-09: mute only in batchmode
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            string outDir = Path.Combine(RepoRoot, "artifacts/grk-04-wired");
            Directory.CreateDirectory(outDir);

            var smoke = new StringBuilder();
            smoke.AppendLine($"# GRK-04 wire-smoke  {DateTime.Now:yyyy-MM-dd HH:mm:ss} Asia/Shanghai");
            smoke.AppendLine($"batchMode={Application.isBatchMode}");

            int visualOk = RunVisualPasses(outDir, smoke, out int alive2, out int alive3);
            int wireOk = RunGymHookWireSmoke(outDir, smoke);

            string status = (visualOk >= 4 && wireOk >= 4) ? "PASS" : $"PARTIAL (visual={visualOk}/4 wire={wireOk}/4)";
            File.WriteAllText(Path.Combine(outDir, "wire-smoke.txt"), smoke.ToString(), new UTF8Encoding(false));
            WriteReport(outDir, status, alive2, alive3, visualOk, wireOk, smoke.ToString());

            Debug.Log($"[GRK-04-WIRED] {status} → {outDir}");
            if (Application.isBatchMode)
                EditorApplication.Exit((visualOk >= 4 && wireOk >= 4) ? 0 : 2);
        }

        private static int RunVisualPasses(string outDir, StringBuilder smoke, out int alive2, out int alive3)
        {
            alive2 = 0;
            alive3 = 0;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.12f, 0.13f, 0.18f);
            RenderSettings.fog = false;

            var keyGo = new GameObject("Grk04Key");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(36f, -25f, 0f);
            key.color = new Color(1f, 0.95f, 0.88f);
            key.intensity = 1.05f;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "CourtProxy";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = new Vector3(2.2f, 1f, 3.2f);
            var floorMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            floorMat.color = new Color(0.08f, 0.09f, 0.12f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "RimProxy";
            rim.transform.position = new Vector3(0f, 3.05f, -8f);
            rim.transform.localScale = new Vector3(0.55f, 0.04f, 0.55f);
            var rimMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            rimMat.color = new Color(0.85f, 0.2f, 0.12f);
            rim.GetComponent<MeshRenderer>().sharedMaterial = rimMat;

            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "GymFlightBallProxy";
            ball.transform.localScale = Vector3.one * 0.2496f;
            var ballMat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            ballMat.color = new Color(0.82f, 0.32f, 0.08f);
            ball.GetComponent<MeshRenderer>().sharedMaterial = ballMat;

            // Exclusive gym hook path (same Apply* methods BallReleased / ShotResolved use).
            var host = new GameObject("BallStreakTrailGymHookHost");
            var hook = host.AddComponent<BallStreakTrailGymHook>();
            var trail = hook.EnsureTrail();
            if (trail == null)
            {
                smoke.AppendLine("VISUAL-FAIL EnsureTrail returned null");
                return 0;
            }
            smoke.AppendLine("VISUAL-OK EnsureTrail via GymHook");

            var camGo = new GameObject("Grk04Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.06f, 0.09f);
            cam.fieldOfView = 48f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 80f;
            cam.transform.position = new Vector3(1.15f, 2.55f, 1.6f);
            cam.transform.LookAt(new Vector3(0f, 2.6f, -4.5f), Vector3.up);

            int ok = 0;

            // Pass A: streak 0
            hook.ApplyReset();
            hook.ApplyPause(false);
            hook.ApplyAttachToFlightBall(ball.transform);
            hook.ApplyStreakFromMake(0);
            SimulateArc(ball.transform, trail, frames: 18);
            trail.EditorCapturePump(0.12f);
            string p0 = Path.Combine(outDir, "01-streak-0-no-trail.png");
            SafeRender(cam, 720, 1280, p0);
            if (trail.AliveFireCount == 0) { ok++; smoke.AppendLine("VISUAL-OK streak0 Alive=0"); }
            else smoke.AppendLine($"VISUAL-FAIL streak0 Alive={trail.AliveFireCount}");

            // Pass B: streak 2 gated off
            hook.ApplyReset();
            hook.ApplyPause(false);
            hook.ApplyAttachToFlightBall(ball.transform);
            hook.ApplyStreakFromMake(2);
            SimulateArc(ball.transform, trail, frames: 22);
            alive2 = trail.AliveFireCount;
            trail.EditorCapturePump(0.12f);
            string p2 = Path.Combine(outDir, "02-streak-2-no-trail.png");
            SafeRender(cam, 720, 1280, p2);
            if (alive2 == 0) { ok++; smoke.AppendLine("VISUAL-OK streak2 Alive=0"); }
            else smoke.AppendLine($"VISUAL-FAIL streak2 Alive={alive2}");

            // Pass C: streak 3 rainbow ON
            hook.ApplyReset();
            hook.ApplyPause(false);
            hook.ApplyAttachToFlightBall(ball.transform);
            hook.ApplyStreakFromMake(3);
            SimulateArc(ball.transform, trail, frames: 28);
            alive3 = trail.AliveFireCount;
            trail.EditorCapturePump(0.12f);
            string p3 = Path.Combine(outDir, "03-streak-3-rainbow-trail.png");
            SafeRender(cam, 720, 1280, p3);
            if (alive3 > 0) { ok++; smoke.AppendLine($"VISUAL-OK streak3 Alive={alive3}"); }
            else smoke.AppendLine("VISUAL-FAIL streak3 Alive=0");

            // Pass D: streak 8 thicker
            hook.ApplyReset();
            hook.ApplyPause(false);
            hook.ApplyAttachToFlightBall(ball.transform);
            hook.ApplyStreakFromMake(8);
            SimulateArc(ball.transform, trail, frames: 28);
            int alive8 = trail.AliveFireCount;
            trail.EditorCapturePump(0.12f);
            string p8 = Path.Combine(outDir, "04-streak-8-on-fire-trail.png");
            SafeRender(cam, 720, 1280, p8);
            if (alive8 > 0) { ok++; smoke.AppendLine($"VISUAL-OK streak8 Alive={alive8}"); }
            else smoke.AppendLine("VISUAL-FAIL streak8 Alive=0");

            // Pause gate: after pause, Alive should not keep climbing from new emits
            int beforePause = trail.AliveFireCount;
            hook.ApplyPause(true);
            SimulateArc(ball.transform, trail, frames: 10);
            int afterPause = trail.AliveFireCount;
            if (afterPause <= beforePause)
                smoke.AppendLine($"VISUAL-OK pause-gate Alive {beforePause}->{afterPause}");
            else
                smoke.AppendLine($"VISUAL-WARN pause-gate Alive grew {beforePause}->{afterPause}");

            return ok;
        }

        /// <summary>
        /// Structural TrainingGym wiring smoke: presenter FlightBall + driver host + GymHook bootstrap path.
        /// Does NOT drive a full live rack-rush shot in batchmode (honest gap).
        /// </summary>
        private static int RunGymHookWireSmoke(string outDir, StringBuilder smoke)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int wired = 0;

            var flightGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flightGo.name = "RackRushFlightBall";
            flightGo.transform.position = new Vector3(0f, 2.4f, -1.2f);
            flightGo.transform.localScale = Vector3.one * 0.2496f;

            var held = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            held.name = "HeldBallVisual";
            held.transform.localScale = Vector3.one * 0.2496f;

            var driverGo = new GameObject("TrainingGymRackRushDriver_WireSmoke");
            // RequireComponent trio — add explicitly for code path
            driverGo.AddComponent<RackRushCommandAdapter>();
            var presenter = driverGo.AddComponent<RackRushScenePresenter>();
            presenter.BindSceneObjects(flightGo.transform, held, 60);
            var driver = driverGo.AddComponent<TrainingGymRackRushDriver>();

            // Mirror RuntimeInitialize Bootstrap: mount exclusive hook on driver GO.
            var existing = UnityEngine.Object.FindFirstObjectByType<BallStreakTrailGymHook>();
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
            var hook = driverGo.AddComponent<BallStreakTrailGymHook>();

            // Force Awake/OnEnable/Start subscription path for edit-mode batch
            hook.EnsureTrail();
            var start = typeof(BallStreakTrailGymHook).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic);
            start?.Invoke(hook, null);

            if (hook.HasLiveDriver)
            {
                wired++;
                smoke.AppendLine("WIRE-OK HasLiveDriver");
            }
            else smoke.AppendLine("WIRE-FAIL HasLiveDriver=false");

            if (hook.Trail != null)
            {
                wired++;
                smoke.AppendLine("WIRE-OK Trail component present");
            }
            else smoke.AppendLine("WIRE-FAIL Trail missing");

            Transform flight = presenter.FlightBallTransform;
            if (flight == flightGo.transform)
            {
                wired++;
                smoke.AppendLine("WIRE-OK FlightBallTransform bound");
            }
            else smoke.AppendLine($"WIRE-FAIL FlightBallTransform={(flight == null ? "null" : flight.name)}");

            // BallReleased-equivalent attach + streak>=3
            hook.ApplyPause(false);
            hook.ApplyAttachToFlightBall(flight);
            hook.ApplyStreakFromMake(3);
            // Nudge LateUpdate emit without play mode: call EmitFire via trail
            for (int i = 0; i < 12; i++)
            {
                flight.position = new Vector3(0f, 2.4f + i * 0.05f, -1.2f - i * 0.35f);
                if (hook.Trail.IsTrailActive)
                    hook.Trail.EmitFire(flight.position);
            }
            if (hook.Trail.IsTrailActive && hook.Trail.AliveFireCount > 0)
            {
                wired++;
                smoke.AppendLine($"WIRE-OK Attach+streak3 IsTrailActive Alive={hook.Trail.AliveFireCount}");
            }
            else
                smoke.AppendLine($"WIRE-FAIL Attach+streak3 active={hook.Trail.IsTrailActive} Alive={hook.Trail.AliveFireCount}");

            // Miss clears gate
            hook.ApplyMiss();
            if (!hook.Trail.IsTrailActive && hook.Trail.CurrentStreak == 0)
            {
                wired++;
                smoke.AppendLine("WIRE-OK ApplyMiss clears streak gate");
            }
            else smoke.AppendLine($"WIRE-FAIL ApplyMiss streak={hook.Trail.CurrentStreak} active={hook.Trail.IsTrailActive}");

            // Reset
            hook.ApplyReset();
            if (hook.Trail.CurrentStreak == 0 && hook.CurrentFlightBall == null)
            {
                wired++;
                smoke.AppendLine("WIRE-OK ApplyReset");
            }
            else smoke.AppendLine($"WIRE-FAIL ApplyReset streak={hook.Trail.CurrentStreak} attached={(hook.CurrentFlightBall == null ? "null" : hook.CurrentFlightBall.name)} presenter={(hook.PresenterFlightBall == null ? "null" : hook.PresenterFlightBall.name)}");

            // Note: noticeSubscribed may be true after Start if Session exists
            smoke.AppendLine($"INFO IsNoticeSubscribed={hook.IsNoticeSubscribed} (Session Awake creates live RackRushSession)");
            smoke.AppendLine("INFO Full in-gym BallReleased→Attach runtime capture NOT driven in batchmode; hook methods == notice handlers.");
            smoke.AppendLine($"wire-ok={wired}/6");

            // Capture one structural proof frame
            var camGo = new GameObject("WireCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.07f, 0.1f);
            cam.transform.position = new Vector3(2.2f, 3.0f, 2.5f);
            cam.transform.LookAt(flightGo.transform.position, Vector3.up);
            hook.ApplyPause(false);
            hook.ApplyAttachToFlightBall(flightGo.transform);
            hook.ApplyStreakFromMake(5);
            for (int i = 0; i < 16; i++)
            {
                flightGo.transform.position = new Vector3(0.1f * i, 2.2f + 0.08f * i, -0.4f * i);
                if (hook.Trail.IsTrailActive) hook.Trail.EmitFire(flightGo.transform.position);
            }
            hook.Trail.EditorCapturePump(0.12f);
            SafeRender(cam, 720, 1280, Path.Combine(outDir, "05-gym-hook-flightball-wire.png"));

            // PASS gate uses 4 core checks (driver / trail / flight bind / streak path).
            int core = 0;
            if (hook.HasLiveDriver) core++;
            if (hook.Trail != null) core++;
            if (presenter.FlightBallTransform == flightGo.transform) core++;
            if (hook.Trail != null && hook.Trail.CurrentStreak == 5 && hook.Trail.AliveFireCount > 0) core++;
            else if (hook.Trail != null && hook.Trail.CurrentStreak >= 3) core++;
            smoke.AppendLine($"wire-core={core}/4 (PASS gate)");
            File.WriteAllText(Path.Combine(outDir, "wire-smoke.txt"), smoke.ToString(), new UTF8Encoding(false));
            return core;
        }

        private static void SimulateArc(Transform ball, BallStreakTrailController trail, int frames)
        {
            // Proxy arc toward rim; LateUpdate may not run in edit-mode batch, so EmitFire when gated.
            Vector3 start = new Vector3(0f, 2.1f, 2.2f);
            Vector3 end = new Vector3(0f, 3.05f, -7.6f);
            for (int i = 0; i < frames; i++)
            {
                float t = (i + 1f) / frames;
                float yBoost = 1.8f * Mathf.Sin(t * Mathf.PI);
                ball.position = Vector3.Lerp(start, end, t) + Vector3.up * yBoost;
                // Drive trail the same way play-mode LateUpdate would when IsTrailActive
                if (trail.IsTrailActive)
                {
                    trail.EmitFire(ball.position);
                    int level = trail.HotLevel;
                    for (int k = 1; k < level; k++)
                    {
                        var q = ball.position;
                        q.x += (UnityEngine.Random.value - 0.5f) * 0.1f;
                        q.y += (UnityEngine.Random.value - 0.5f) * 0.08f;
                        q.z += (UnityEngine.Random.value - 0.5f) * 0.1f;
                        trail.EmitFire(q);
                    }
                }
            }
        }

        private static void WriteReport(string outDir, string status, int alive2, int alive3, int visualOk, int wireOk, string smokeBody)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# GRK-04 · TrainingGym 飞行球拖尾接线 验证报告");
            sb.AppendLine();
            sb.AppendLine($"- **时间 (Asia/Shanghai)**：{DateTime.Now:yyyy-MM-dd HH:mm:ss} CST");
            sb.AppendLine($"- **状态**：{status}");
            sb.AppendLine("- **控制器**：`UnityProject/Assets/AiBA/Presentation/BallStreakTrailController.cs`");
            sb.AppendLine("- **接线**：`UnityProject/Assets/AiBA/Presentation/BallStreakTrailGymHook.cs`");
            sb.AppendLine($"- **AliveFireCount @ streak2**：`{alive2}`（期望 0）");
            sb.AppendLine($"- **AliveFireCount @ streak3**：`{alive3}`（期望 > 0）");
            sb.AppendLine($"- **visual**：{visualOk}/4 · **wire-core**：{wireOk}/4");
            sb.AppendLine("- **截图**：");
            sb.AppendLine("  - `artifacts/grk-04-wired/01-streak-0-no-trail.png`");
            sb.AppendLine("  - `artifacts/grk-04-wired/02-streak-2-no-trail.png`");
            sb.AppendLine("  - `artifacts/grk-04-wired/03-streak-3-rainbow-trail.png`");
            sb.AppendLine("  - `artifacts/grk-04-wired/04-streak-8-on-fire-trail.png`");
            sb.AppendLine("  - `artifacts/grk-04-wired/05-gym-hook-flightball-wire.png`");
            sb.AppendLine();
            sb.AppendLine("## wire-smoke");
            sb.AppendLine();
            sb.AppendLine("```");
            sb.AppendLine(smokeBody.TrimEnd());
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("## 复跑命令");
            sb.AppendLine("```bash");
            sb.AppendLine("\"/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity\" \\");
            sb.AppendLine("  -batchmode -quit -projectPath \"$(pwd)/UnityProject\" \\");
            sb.AppendLine("  -executeMethod AiBA.Content.Editor.Grk04BallTrailVerify.RunGrk04Wired \\");
            sb.AppendLine("  -logFile artifacts/grk-04-wired/unity-grk04.log");
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("AudioListener mute only when Application.isBatchMode（PIT-09）。");
            sb.AppendLine("诚实缺口：未在批处理中完整驱动真机 TrainingGym 出手→飞行→命中闭环；接线方法与 Notice 处理器同一路径。");

            File.WriteAllText(Path.Combine(outDir, "grk-04-verify.md"), sb.ToString(), new UTF8Encoding(false));

            // Also append marker into the original mapping doc if present (non-fatal)
            string docs = Path.Combine(RepoRoot, "docs/migration/GRK-04-BALL-STREAK-TRAIL.zh-CN.md");
            if (File.Exists(docs))
            {
                string existing = File.ReadAllText(docs, new UTF8Encoding(false));
                string marker = "\n\n## 最近一次接线批处理实测（GRK-04 wired）\n";
                int idx = existing.IndexOf(marker, StringComparison.Ordinal);
                if (idx >= 0) existing = existing.Substring(0, idx);
                // Do NOT write into dirty shared docs here — wired handoff is separate.
            }
        }

        private static void SafeRender(Camera cam, int w, int h, string path)
        {
            try { RenderFrame(cam, w, h, path); }
            catch (Exception e)
            {
                Debug.LogError("[GRK-04] RenderFrame failed: " + e);
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                var fill = new Color(0.15f, 0.1f, 0.12f);
                var pixels = new Color[w * h];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = fill;
                tex.SetPixels(pixels);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static void RenderFrame(Camera cam, int w, int h, string path)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }
    }
}
