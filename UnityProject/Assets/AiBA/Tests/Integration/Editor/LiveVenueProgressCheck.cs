using System;
using System.IO;
using AiBA.Bootstrap;
using AiBA.Runtime;
using AiBA.Gameplay;
using AiBA.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Integration
{
    public static class LiveVenueProgressCheck
    {
        public static void Baseline() => Run(false);
        public static void Run() => Run(true);

        private static void Run(bool verify)
        {
            AudioListener.pause = true;
            AudioListener.volume = 0f;
            EditorSceneManager.OpenScene("Assets/AiBA/Content/Scenes/TrainingGym.unity");
            var driver = UnityEngine.Object.FindFirstObjectByType<TrainingGymRackRushDriver>();
            var manager = UnityEngine.Object.FindFirstObjectByType<VenuePresetManager>() ?? driver.gameObject.AddComponent<VenuePresetManager>();
            // EditMode does not invoke the saved runtime driver's Awake/OnEnable.
            typeof(TrainingGymRackRushDriver).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(driver, null);
            typeof(TrainingGymRackRushDriver).GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(driver, null);
            string output = Path.GetFullPath("../artifacts/cdx-01/" + (verify ? "after" : "before"));
            Directory.CreateDirectory(output);
            driver.SelectMode(GameModeKind.FreePractice);
            driver.StartInteractiveRun();
            foreach (var kind in new[] { VenuePresetKind.LunarCrater, VenuePresetKind.ChristmasEve })
            {
                manager.ApplyVenue(kind);
                var ctrl = UnityEngine.Object.FindFirstObjectByType<ProgressiveVenuesEvolutionController>();
                driver.Advance(0.02);
                float before = ctrl.TargetProgress;
                var commands = driver.GetComponent<RackRushCommandAdapter>();
                for (int shot = 0; shot < 3; shot++)
                {
                    while (!driver.Session.CanShoot) driver.Advance(0.1);
                    commands.RequestBeginCharge();
                    driver.Advance(41 / 60.0);
                    commands.RequestRelease();
                    driver.Advance(4);
                }
                Debug.Log($"[CDX-01] {kind} makes={driver.Session.Makes} target={ctrl.TargetProgress:F4} before={before:F4}");
                if (verify && kind == VenuePresetKind.LunarCrater)
                    Require(Math.Abs(ctrl.TargetProgress - driver.Session.Current.totalScore / 24f) < 0.0001f && ctrl.TargetProgress > 0,
                        "real resolved shots must drive lunar progress (score / 24)");
                Capture(output, kind.ToString());
                driver.QuitToMenu();
                driver.StartInteractiveRun();
                if (verify) Require(ctrl.TargetProgress == 0f, "retry/start must clear previous run progress");
            }
            driver.QuitToMenu();
            driver.SelectMode(GameModeKind.RackRushClassic);
            manager.ApplyVenue(VenuePresetKind.ChristmasEve);
            driver.StartInteractiveRun();
            driver.Advance(15);
            var christmas = UnityEngine.Object.FindFirstObjectByType<ProgressiveVenuesEvolutionController>();
            if (verify)
            {
                Require(Math.Abs(christmas.TargetProgress - 0.5f / 6f) < 0.0001f, "Christmas classic must follow level/time, not score/24");
                driver.GetComponent<RackRushCommandAdapter>().RequestPause();
                float paused = christmas.TargetProgress;
                driver.Advance(4);
                Require(christmas.TargetProgress == paused, "paused session progress freezes");
                driver.GetComponent<RackRushCommandAdapter>().RequestResume();
                Debug.Log($"[CDX-01] Christmas classic target={christmas.TargetProgress:F4}; pause freezes progress");
                christmas.SnapToProgress();
                Capture(output, "ChristmasClassic15s");
            }
            manager.ApplyVenue(VenuePresetKind.WalkingCastle);
            var castle = UnityEngine.Object.FindFirstObjectByType<WalkingCastleAtmosphereController>();
            Debug.Log($"[CDX-01] castle controller={(castle != null)} clouds={castle?.CloudCount} joints={castle?.LegJointCount}");
            if (verify)
            {
                Require(castle != null && castle.CloudCount > 0 && castle.LegJointCount > 0, "castle must bind real cloud and leg nodes");
                castle.StepTime(1);
                Require(castle.ElapsedSeconds > 0, "castle clock advances");
                castle.SendMessage("SetPaused", true);
                float clock = castle.ElapsedSeconds;
                castle.StepTime(1);
                Require(castle.ElapsedSeconds == clock, "paused castle clock freezes");
                castle.SendMessage("ResetOnSwitch");
                Require(castle.ElapsedSeconds == 0, "castle resets on switch");
            }
            Capture(output, "WalkingCastle");
            Debug.Log("[CDX-01] " + (verify ? "PASS live shots, reset, castle binding and pause" : "BASELINE captured"));
        }

        private static void Capture(string output, string name)
        {
            var cam = Camera.main;
            cam.transform.position = new Vector3(0f, 2.35f, 3.6f);
            cam.transform.LookAt(new Vector3(0f, 2.15f, -8.36f));
            cam.fieldOfView = 50f;
            var target = RenderTexture.GetTemporary(1280, 720, 24);
            var previous = cam.targetTexture;
            var active = RenderTexture.active;
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = target;
                cam.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(output, name + ".png"), image.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture = previous;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(image);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
