using System;
using System.IO;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// Captures muted Metal screenshots of TrainingGym from Top-of-Key and Corner/Side viewpoints
    /// for before/after visual verification of VEN-01 Indoor Arena upgrades.
    /// Entry: -executeMethod AiBA.Tests.Presentation.IndoorArenaVisualCheck.CaptureBefore
    ///        -executeMethod AiBA.Tests.Presentation.IndoorArenaVisualCheck.CaptureAfter
    /// </summary>
    public static class IndoorArenaVisualCheck
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";

        public static void CaptureBefore() => Capture("before");
        public static void CaptureAfter() => Capture("after");

        public static void CaptureTheater90s1To1()
        {
            CaptureIndoorOrTheater1To1(true, "unity_theater90s");
        }

        public static void CaptureIndoor1To1()
        {
            CaptureIndoorOrTheater1To1(false, "unity_indoor");
        }

        public static void CaptureMedCliff1To1()
        {
            CaptureOutdoorVenue1To1(VenuePresetKind.MedCliff, "unity_medcliff");
        }

        public static void CaptureShonanCoast1To1()
        {
            CaptureOutdoorVenue1To1(VenuePresetKind.ShonanCoast, "unity_shonancoast");
        }

        public static void CaptureBeachSunset1To1()
        {
            CaptureOutdoorVenue1To1(VenuePresetKind.BeachSunset, "unity_beachsunset");
        }

        public static void CaptureLunarCrater1To1()
        {
            CaptureOutdoorVenue1To1(VenuePresetKind.LunarCrater, "unity_lunarcrater");
        }

        public static void CaptureRainyCourt1To1()
        {
            CaptureOutdoorVenue1To1(VenuePresetKind.RainyCourt, "unity_rainycourt");
        }

        public static void CaptureArcticSnow1To1()
        {
            CaptureOutdoorVenue1To1(VenuePresetKind.ArcticSnow, "unity_arcticsnow");
        }

        public static void CaptureSpanishQuarter1To1()
        {
            CaptureOutdoorVenue1To1(VenuePresetKind.SpanishQuarter, "unity_spanishquarter");
        }

        public static void CaptureViceStreet1To1()
        {
            CaptureOutdoorVenue1To1(VenuePresetKind.ViceStreet, "unity_outdoorsunny");
        }

        public static void CaptureFlowerCourt1To1()
        {
            CaptureOutdoorVenue1To1(VenuePresetKind.FlowerCourt, "unity_flowercourt");
        }

        public static void CaptureWalkingCastle1To1()
        {
            CaptureOutdoorVenue1To1(VenuePresetKind.WalkingCastle, "unity_walkingcastle");
        }

        public static void CaptureRainforest1To1()
        {
            CaptureOutdoorVenue1To1(VenuePresetKind.Rainforest, "unity_rainforest");
        }

        public static void CaptureChristmasEve1To1()
        {
            CaptureOutdoorVenue1To1(VenuePresetKind.ChristmasEve, "unity_christmaseve");
        }

        public static void CaptureTokyoRooftop1To1()
        {
            CaptureOutdoorVenue1To1(VenuePresetKind.TokyoRooftop, "unity_tokyorooftop");
        }

        private static void CaptureOutdoorVenue1To1(VenuePresetKind preset, string prefix)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var cam = Camera.main;
            if (cam == null) throw new InvalidOperationException("Main Camera missing");

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../artifacts/web-vs-unity"));
            Directory.CreateDirectory(outDir);

            var tempGo = new GameObject("TempOutdoor1To1Runner");
            var arena = tempGo.AddComponent<IndoorArenaAtmosphere>();
            arena.BuildIfNeeded();
            var mgr = tempGo.AddComponent<VenuePresetManager>();
            mgr.ApplyVenue(preset);

            try
            {
                cam.fieldOfView = 52f;
                cam.transform.position = new Vector3(0f, 2.75f, 3.85f);
                cam.transform.LookAt(new Vector3(0f, 2.05f, -7.8f), Vector3.up);
                RenderToPng(cam, 1280, 720, Path.Combine(outDir, $"{prefix}_top.png"));

                cam.fieldOfView = 54f;
                cam.transform.position = new Vector3(8.2f, 3.2f, 2.2f);
                cam.transform.LookAt(new Vector3(0f, 1.85f, -6.0f), Vector3.up);
                RenderToPng(cam, 1280, 720, Path.Combine(outDir, $"{prefix}_side.png"));

                Debug.Log($"[AiBA][VEN-1TO1] PASS rendered {prefix} screenshots -> {outDir}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempGo);
            }
        }

        private static void CaptureIndoorOrTheater1To1(bool theater, string prefix)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var cam = Camera.main;
            if (cam == null) throw new InvalidOperationException("Main Camera missing");

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../artifacts/web-vs-unity"));
            Directory.CreateDirectory(outDir);

            var tempGo = new GameObject("TempArena1To1Runner");
            var arena = tempGo.AddComponent<IndoorArenaAtmosphere>();
            arena.BuildIfNeeded();
            arena.SetTheaterMode(theater);

            try
            {
                cam.fieldOfView = 52f;
                cam.transform.position = new Vector3(0f, 2.75f, 3.85f);
                cam.transform.LookAt(new Vector3(0f, 2.05f, -7.8f), Vector3.up);
                arena.RenderForEditModeCapture(cam);
                RenderToPng(cam, 1280, 720, Path.Combine(outDir, $"{prefix}_top.png"));

                cam.fieldOfView = 54f;
                cam.transform.position = new Vector3(8.2f, 3.2f, 2.2f);
                cam.transform.LookAt(new Vector3(0f, 1.85f, -6.0f), Vector3.up);
                arena.RenderForEditModeCapture(cam);
                RenderToPng(cam, 1280, 720, Path.Combine(outDir, $"{prefix}_side.png"));

                Debug.Log($"[AiBA][VEN-1TO1] PASS rendered {prefix} screenshots -> {outDir}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempGo);
            }
        }

        public static void CaptureAllWave1Venues()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var cam = Camera.main;
            if (cam == null) throw new InvalidOperationException("Main Camera missing");

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../artifacts/uni-06-venues"));
            Directory.CreateDirectory(outDir);

            var tempGo = new GameObject("TempWave1VenueRunner");
            var arena = tempGo.AddComponent<IndoorArenaAtmosphere>();
            arena.BuildIfNeeded();
            var mgr = tempGo.AddComponent<VenuePresetManager>();

            try
            {
                var venues = new[] { VenuePresetKind.Theater90s, VenuePresetKind.MedCliff, VenuePresetKind.TokyoRooftop };
                foreach (var v in venues)
                {
                    mgr.ApplyVenue(v);
                    cam.fieldOfView = 54f;
                    cam.transform.position = new Vector3(0f, 3.05f, 3.25f);
                    cam.transform.LookAt(new Vector3(0f, 2.25f, -7.25f), Vector3.up);
                    RenderToPng(cam, 1280, 720, Path.Combine(outDir, $"{v.ToString().ToLower()}_top.png"));

                    cam.fieldOfView = 56f;
                    cam.transform.position = new Vector3(8.6f, 3.6f, 2.4f);
                    cam.transform.LookAt(new Vector3(0f, 2.1f, -5.8f), Vector3.up);
                    RenderToPng(cam, 1280, 720, Path.Combine(outDir, $"{v.ToString().ToLower()}_side.png"));
                }
                Debug.Log($"[AiBA][UNI-06] PASS rendered Theater90s, MedCliff, TokyoRooftop screenshots -> {outDir}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempGo);
            }
        }

        private static void Capture(string tag)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // If IndoorArenaAtmosphere exists in Presentation, instantiate & build it for "after" preview in Edit Mode
            GameObject tempArena = null;
            if (tag == "after")
            {
                var arenaType = Type.GetType("AiBA.Presentation.IndoorArenaAtmosphere, AiBA.Presentation");
                if (arenaType != null && UnityEngine.Object.FindFirstObjectByType(arenaType) == null)
                {
                    tempArena = new GameObject("TempIndoorArenaPreview");
                    var comp = tempArena.AddComponent(arenaType);
                    var buildMethod = arenaType.GetMethod("BuildIfNeeded");
                    buildMethod?.Invoke(comp, null);
                }
            }

            var cam = Camera.main;
            if (cam == null) throw new InvalidOperationException("Main Camera missing in TrainingGym.unity");

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../artifacts/ven-01-indoor", tag));
            Directory.CreateDirectory(outDir);

            Vector3 prevPos = cam.transform.position;
            Quaternion prevRot = cam.transform.rotation;
            float prevFov = cam.fieldOfView;

            try
            {
                // View 1: Top-of-Key Match Camera (standard gameplay framing)
                cam.fieldOfView = 54f;
                cam.transform.position = new Vector3(0f, 3.05f, 3.25f);
                cam.transform.LookAt(new Vector3(0f, 2.25f, -7.25f), Vector3.up);
                RenderToPng(cam, 1280, 720, Path.Combine(outDir, "top_of_key.png"));

                // View 2: Corner / Side 3/4 View (checks bleachers, lighting rigs, depth, and negative space)
                cam.fieldOfView = 56f;
                cam.transform.position = new Vector3(8.6f, 3.6f, 2.4f);
                cam.transform.LookAt(new Vector3(0f, 2.1f, -5.8f), Vector3.up);
                RenderToPng(cam, 1280, 720, Path.Combine(outDir, "corner_side.png"));

                Debug.Log($"[AiBA][VEN-01] Captured {tag} arena shots -> {outDir}");
            }
            finally
            {
                cam.transform.SetPositionAndRotation(prevPos, prevRot);
                cam.fieldOfView = prevFov;
                if (tempArena != null) UnityEngine.Object.DestroyImmediate(tempArena);
            }
        }

        private static void RenderToPng(Camera cam, int w, int h, string path)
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
                File.WriteAllBytes(path, tex.EncodeToPNG());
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
