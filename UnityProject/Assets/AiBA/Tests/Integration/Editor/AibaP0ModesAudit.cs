using System;
using System.IO;
using System.Linq;
using System.Reflection;
using AiBA.Bootstrap;
using AiBA.Gameplay;
using AiBA.Presentation;
using AiBA.Runtime;

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AiBA.Tests.Integration
{
    [InitializeOnLoad]
    internal static class AibaP0ModesAudit
    {
        private const string Armed = "AiBA.P0ModesAudit";
        static AibaP0ModesAudit()
        {
            if (SessionState.GetBool(Armed, false)) EditorApplication.update += WaitForScene;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/AiBA/Content/Scenes/TrainingGym.unity");
            SessionState.SetBool(Armed, true);
            EditorApplication.EnterPlaymode();
        }

        private static void WaitForScene()
        {
            if (!EditorApplication.isPlaying) return;
            EditorApplication.update -= WaitForScene;
            SessionState.EraseBool(Armed);
            try
            {
                AudioListener.volume = 0;
                Time.timeScale = 0;
                var shot = new RackRushShotSettings(new AiBA.Contracts.CourtPoint { y = 2.52, z = -.37 }, 1.35, 74, 95 * 1.13, 5.5 * 1.10);
                foreach (var method in new[] { "VerifySpeed100", "VerifyThreePointContest", "VerifyPercentBattle" })
                    typeof(Core03ModesCheck).GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { shot });
                Exercise();
                Debug.Log("[AiBA][MODE-06] PASS primary modes from saved TrainingGym");
                EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.Exit(1);
            }
        }

        private static void Exercise()
        {
            var driver = Object.FindFirstObjectByType<TrainingGymRackRushDriver>();
            var camera = Camera.main;
            Require(driver && camera, "real TrainingGym driver and camera");
            var commands = driver.GetComponent<RackRushCommandAdapter>();
            bool baseline = Environment.GetEnvironmentVariable("AIBA_P0_BASELINE") == "1";
            var modes = baseline
                ? new[] { GameModeKind.ThreePointContest }
                : new[] { GameModeKind.ThreePointContest, GameModeKind.RackRushSpeed100, GameModeKind.PercentBattle };
            foreach (var mode in modes)
            {
                driver.SelectMode(mode);
                driver.RetryInteractiveRun();
                var session = driver.Session;
                Require(!driver.IsInMenu && session.Mode == mode, "mode selected and ready");
                int previousAttempts = -1;
                int limit = baseline ? 18 : int.MaxValue;
                for (int tick = 0; tick < 12000 && !driver.IsResultVisible && session.Attempts < limit; tick++)
                {
                    if (session.CanShoot)
                    {
                        if (mode == GameModeKind.ThreePointContest && previousAttempts != session.Attempts &&
                            (session.Attempts == 10 || session.Attempts == 16))
                        {
                            previousAttempts = session.Attempts;
                            var pos = session.CurrentShooterOrigin;
                            var sync = Object.FindFirstObjectByType<TrainingGymSpotSynchronizer>();
                            typeof(TrainingGymSpotSynchronizer).GetMethod("LateUpdate", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(sync, null);
                            if (!baseline)
                            {
                                var shooter = Object.FindFirstObjectByType<TrainingGymShooterAnimator>();
                                Require(Math.Abs(shooter.transform.position.x - pos.x) < .02 &&
                                    Math.Abs(shooter.transform.position.z - pos.z) < .02, "production scene moves shooter to deep spot");
                            }
                            var captureFocus = new Vector3(session.Attempts == 10 ? -3.7f : 3.7f, 1.2f, .95f);
                            Capture(camera, captureFocus, new Vector3(0.45f, 2.9f, 6.1f), $"ball-{session.Attempts+1}-top");
                            Capture(camera, captureFocus, new Vector3(session.Attempts == 10 ? 4f : -4f, 1.45f, -.65f),
                                $"ball-{session.Attempts+1}-side");
                            Debug.Log($"[AiBA][P0] contest ball {session.Attempts+1}: {session.ActiveSpotLabel} at ({pos.x},{pos.z})");
                        }
                        commands.RequestBeginCharge();
                    }
                    bool charging = session.Current.phase == AiBA.Contracts.RackRushPhase.Charging;
                    double ideal = mode == GameModeKind.PercentBattle
                        ? PercentBattleSpots.Get(session.ActiveSpotIndex).IdealPower
                        : mode == GameModeKind.ThreePointContest && !baseline && (session.Attempts == 10 || session.Attempts == 16)
                            ? 86 : 74;
                    if (charging && session.Charge01 >= ideal / 100.0) commands.RequestRelease();
                    driver.Advance(1.0 / 60);
                }
                if (!baseline)
                {
                    Require(driver.IsResultVisible, $"{mode} reaches result via commands");
                    if (mode == GameModeKind.ThreePointContest)
                        Require(session.Attempts == 27, $"official Contest scene used {session.Attempts} balls");
                    if (mode == GameModeKind.PercentBattle)
                        Require(session.Current.totalScore >= 100 || session.OpponentScore >= 100, "Percent Battle reaches 100");
                    if (mode == GameModeKind.RackRushSpeed100)
                        Require(session.Completed && session.Current.totalScore >= 100, "Speed 100 reaches 100");
                    Debug.Log($"[AiBA][P0] {mode}: {session.Attempts} attempts, {session.Current.totalScore} PTS, opponent {session.OpponentScore}");
                    driver.RetryInteractiveRun();
                    Require(session.Attempts == 0 && !driver.IsResultVisible, $"{mode} retry clears previous result");
                }
                driver.QuitToMenu();
                Require(driver.IsInMenu, $"{mode} returns to the menu");
            }
        }

        private static void SetField(object host, string name, object value)
        {
            host.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(host, value);
        }

        private static void Require(bool success, string label)
        {
            if (!success) throw new InvalidOperationException(label);
        }

        private static void Capture(Camera source, Vector3 focus, Vector3 offset, string label)
        {
            string dir = Environment.GetEnvironmentVariable("AIBA_MODE06_CAPTURE");
            Directory.CreateDirectory(dir);
            using var release = new TemporaryCamera(source, focus, offset);
            File.WriteAllBytes(Path.Combine(dir, label + ".png"), release.Render());
        }

        private sealed class TemporaryCamera : IDisposable
        {
            private readonly Camera camera;
            private readonly RenderTexture buffer = new RenderTexture(1000, 720, 24);
            private readonly Texture2D image = new Texture2D(1000, 720, TextureFormat.RGB24, false);
            public TemporaryCamera(Camera source, Vector3 focus, Vector3 offset)
            {
                camera = new GameObject("MODE-06 audit camera").AddComponent<Camera>();
                camera.CopyFrom(source);
                camera.enabled = false;
                camera.fieldOfView = 50;
                camera.transform.position = focus + offset;
                camera.transform.LookAt(focus);
                camera.targetTexture = buffer;
            }
            public byte[] Render()
            {
                var previous = RenderTexture.active;
                try
                {
                    camera.Render();
                    RenderTexture.active = buffer;
                    image.ReadPixels(new Rect(0, 0, 1000, 720), 0, 0);
                    return image.EncodeToPNG();
                }
                finally { RenderTexture.active = previous; }
            }
            public void Dispose()
            {
                camera.targetTexture = null;
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(buffer);
            }
        }
    }
}
