using System;
using System.IO;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Integration
{
    [InitializeOnLoad]
    public static class TrainingGymLivePlayModeCheck
    {
        private const string Armed = "AiBA.TrainingGymLiveCheck.Armed";
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private static bool started;
        private static double deadline;

        static TrainingGymLivePlayModeCheck()
        {
            if (SessionState.GetBool(Armed, false)) Watch();
        }

        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var presenter = UnityEngine.Object.FindFirstObjectByType<RackRushScenePresenter>();
            Require(presenter != null, "TrainingGym presenter");
            var driver = presenter.gameObject.AddComponent<TrainingGymRackRushDriver>();
            var binding = new SerializedObject(driver);
            binding.FindProperty("heldBallVisual").objectReferenceValue =
                new SerializedObject(presenter).FindProperty("heldBallVisual").objectReferenceValue;
            binding.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EnterPlayMode();
        }

        public static void RunWiredScene()
        {
            EditorSceneManager.OpenScene(ScenePath);
            var drivers = UnityEngine.Object.FindObjectsByType<TrainingGymRackRushDriver>(FindObjectsSortMode.None);
            Require(drivers.Length == 1 && drivers[0].enabled && drivers[0].gameObject.activeInHierarchy,
                "The saved TrainingGym scene needs exactly one enabled TrainingGymRackRushDriver.");
            var driver = drivers[0];
            var presenter = driver.GetComponent<RackRushScenePresenter>();
            Require(driver.GetComponent<RackRushCommandAdapter>() != null &&
                presenter != null && presenter.FlightBallTransform != null,
                "Attach the production command adapter and a presenter with a flight ball.");
            var heldBall = new SerializedObject(driver).FindProperty("heldBallVisual").objectReferenceValue;
            var presentedHeldBall = new SerializedObject(presenter).FindProperty("heldBallVisual").objectReferenceValue;
            Require(heldBall != null && heldBall == presentedHeldBall,
                "Bind the live driver and presenter to the same held ball in the saved scene.");
            EnterPlayMode();
        }

        private static void EnterPlayMode()
        {
            SessionState.SetBool(Armed, true);
            Watch();
            EditorApplication.EnterPlaymode();
        }

        private static void Watch()
        {
            deadline = EditorApplication.timeSinceStartup + 45;
            EditorApplication.update -= Check;
            EditorApplication.update += Check;
        }

        private static void Check()
        {
            try
            {
                Require(EditorApplication.timeSinceStartup < deadline, "TrainingGym Play Mode timed out");
                if (!EditorApplication.isPlaying) return;

                var driver = UnityEngine.Object.FindFirstObjectByType<TrainingGymRackRushDriver>();
                Require(driver != null, "live driver in TrainingGym");
                if (!started)
                {
                    AudioListener.volume = 0;
                    driver.StartInteractiveRun();
                    Require(!driver.IsInMenu && driver.Session.Current.runId == 1, "starting from the live entry must open run 1");
                    var replayer = driver.GetComponent<RackRushSampleReplayer>();
                    var sampleDriver = driver.GetComponent<RackRushSampleSessionDriver>();
                    Require((replayer == null || !replayer.enabled) && (sampleDriver == null || !sampleDriver.enabled),
                        "exactly one active rules loop");
                    started = true;
                    return;
                }

                if (driver.Session.Current.tick < 2) return;
                Time.timeScale = 0;
                VerifyRound(driver);
                Finish(true, "live TrainingGym start, shot, pause, concurrent ball visibility, result and retry");
            }
            catch (Exception error)
            {
                Finish(false, error.ToString());
            }
        }

        private static void VerifyRound(TrainingGymRackRushDriver driver)
        {
            var session = driver.Session;
            var commands = driver.GetComponent<RackRushCommandAdapter>();
            var presenter = driver.GetComponent<RackRushScenePresenter>();
            var held = (GameObject)new SerializedObject(driver).FindProperty("heldBallVisual").objectReferenceValue;
            Require(held != null && held.activeSelf && session.RackStock == 4, "initial held ball and rack stock");
            void Step(int ticks) => driver.Advance(ticks / 60.0);

            commands.RequestBeginCharge();
            Step(41);
            commands.RequestRelease();
            Step(6);
            Require(presenter.BallReleasedTriggerCount == 1 && presenter.FlightBallTransform.gameObject.activeSelf && !held.activeSelf,
                "first shot released from the live core");
            commands.RequestBeginCharge();
            Require(!commands.IsHoldingCharge, "a press before supply is ready must not latch the command adapter");

            Step(20);
            commands.HandleAppBackgrounded();
            Step(1);
            var paused = session.Current;
            Step(60);
            Require(paused.paused && session.Current.remainingTicks == paused.remainingTicks &&
                session.Current.ballPosition.Equals(paused.ballPosition), "background pause freezes the ball and the game clock");

            commands.RequestResume();
            Step(27);
            Require(held.activeSelf && presenter.FlightBallTransform.gameObject.activeSelf && session.CanShoot,
                "live scene must display the held ball and the previous flight at the same time");
            CaptureIfRequested();

            Step(240);
            Require(presenter.TotalScore == 2 && session.Attempts == 1 && session.Makes == 1,
                "well-timed shot must score once");
            commands.RequestBeginCharge();
            Step(1);
            commands.RequestRelease();
            Step(240);
            Require(presenter.TotalScore == 2 && session.Attempts == 2 && session.Makes == 1,
                "early release must miss");

            Step(1800);
            Require(driver.IsResultVisible && session.LevelResults.Count == 1 && !session.LevelResults[0].Passed,
                "timeout must show the real round result");
            driver.RetryInteractiveRun();
            Require(!driver.IsResultVisible && session.Current.runId == 2 && session.Current.remainingTicks == 1800 &&
                session.Attempts == 0 && session.Makes == 0 && session.RackStock == 4, "retry must open a clean run");
            driver.QuitToMenu();
            Require(driver.IsInMenu && !session.AcceptsInput && !held.activeSelf &&
                !presenter.FlightBallTransform.gameObject.activeSelf, "leaving must stop gameplay and clear visual objects");
        }

        private static void CaptureIfRequested()
        {
            var output = Environment.GetEnvironmentVariable("AIBA_TRAINING_GYM_CAPTURE");
            if (string.IsNullOrEmpty(output)) return;
            Directory.CreateDirectory(output);
            var rig = UnityEngine.Object.FindFirstObjectByType<TrainingGymCameraRig>();
            var camera = Camera.main;
            var initialPreset = rig.ActivePreset;
            var initialTarget = camera.targetTexture;
            var initialActive = RenderTexture.active;
            var render = new RenderTexture(1152, 704, 24);
            var pixels = new Texture2D(render.width, render.height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = render;
                foreach (var preset in new[] { GymCameraPreset.Match, GymCameraPreset.SideClear })
                {
                    rig.SetCameraPreset(preset);
                    camera.Render();
                    RenderTexture.active = render;
                    pixels.ReadPixels(new Rect(0, 0, render.width, render.height), 0, 0);
                    pixels.Apply();
                    File.WriteAllBytes(Path.Combine(output, $"{preset}.png"), pixels.EncodeToPNG());
                }
            }
            finally
            {
                camera.targetTexture = initialTarget;
                RenderTexture.active = initialActive;
                rig.SetCameraPreset(initialPreset);
                UnityEngine.Object.DestroyImmediate(pixels);
                UnityEngine.Object.DestroyImmediate(render);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void Finish(bool passed, string result)
        {
            EditorApplication.update -= Check;
            SessionState.EraseBool(Armed);
            if (passed) Debug.Log("[AiBA][INT-01] PASS " + result);
            else Debug.LogError("[AiBA][INT-01] " + result);
            EditorApplication.Exit(passed ? 0 : 1);
        }
    }
}
