using System;
using System.IO;
using AiBA.Presentation;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// U-COLOR-01 evidence stills: 720×1280 portrait same-camera mid-court for 7 flagship venues.
    /// Not ForceShow / not G4. Entry:
    /// -executeMethod AiBA.Tests.Presentation.UColor01ParityCapture.Capture
    /// MUST omit -nographics (gray frames). Output: artifacts/u-color-01/*.png
    /// </summary>
    public static class UColor01ParityCapture
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string OutDir = "artifacts/u-color-01";

        private static readonly (VenuePresetKind kind, string id)[] Venues =
        {
            (VenuePresetKind.Indoor, "indoor"),
            (VenuePresetKind.Theater90s, "theater90s"),
            (VenuePresetKind.LunarCrater, "lunarCrater"),
            (VenuePresetKind.WalkingCastle, "walkingCastle"),
            (VenuePresetKind.FlowerCourt, "flowerCourt"),
            (VenuePresetKind.Rainforest, "rainforest"),
            (VenuePresetKind.ChristmasEve, "christmasEve"),
        };

        public static void Capture()
        {
            Directory.CreateDirectory(OutDir);
            EditorSceneManager.OpenScene(ScenePath);

            var venue = UnityEngine.Object.FindFirstObjectByType<VenuePresetManager>();
            var camera = Camera.main;
            if (camera == null)
            {
                Debug.LogError("[AiBA][U-COLOR-01] Camera.main missing");
                return;
            }

            camera.aspect = 720f / 1280f;
            // Mid-court / shot-zone camera (same for all venues).
            Vector3 camPos = new Vector3(0.35f, 1.85f, 6.2f);
            Vector3 lookAt = new Vector3(0f, 1.55f, -2.5f);

            foreach (var (kind, id) in Venues)
            {
                if (venue != null) venue.ApplyVenue(kind);
                var grade = camera.GetComponent<AiBAFilmicGrade>() ?? camera.gameObject.AddComponent<AiBAFilmicGrade>();
                grade.ApplyVenuePreset(id);
                // Quiet re-assert like runtime GRK-05
                if (FlagshipLightingCalibrationProfile.TryGet(kind, out var entry))
                    FlagshipLightingCalibrationProfile.ApplyToGrade(grade, entry);

                var pos = camera.transform.position;
                var rot = camera.transform.rotation;
                float fov = camera.fieldOfView;
                try
                {
                    camera.fieldOfView = 58f;
                    camera.transform.position = camPos;
                    camera.transform.LookAt(lookAt);
                    string path = Path.Combine(OutDir, $"unity-{id}-midcourt-720x1280.png");
                    Render(camera, path, 720, 1280);
                }
                finally
                {
                    camera.transform.position = pos;
                    camera.transform.rotation = rot;
                    camera.fieldOfView = fov;
                }
            }

            File.WriteAllText(Path.Combine(OutDir, "CAMERA.txt"),
                "U-COLOR-01 Unity stills\n" +
                "resolution: 720x1280 portrait\n" +
                "cam: (0.35, 1.85, 6.2) LookAt (0, 1.55, -2.5) FOV 58\n" +
                "venues: indoor theater90s lunarCrater walkingCastle flowerCourt rainforest christmasEve\n" +
                "grade: AiBAFilmicGrade.ApplyVenuePreset after VenuePresetManager.ApplyVenue\n" +
                "MUST run WITHOUT -nographics\n" +
                "NOT device 1:1; NOT G4; Editor RenderTexture only\n" +
                "Web paired stills: see WEB-STILLS.txt\n");
            Debug.Log("[AiBA][U-COLOR-01] capture complete -> " + Path.GetFullPath(OutDir));
        }

        static void Render(Camera camera, string path, int width, int height)
        {
            var target = camera.targetTexture;
            var active = RenderTexture.active;
            var render = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = render;
                camera.Render();
                RenderTexture.active = render;
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(path, pixels.EncodeToPNG());
                Debug.Log("[AiBA][U-COLOR-01] wrote " + path);
            }
            finally
            {
                camera.targetTexture = target;
                RenderTexture.active = active;
                UnityEngine.Object.DestroyImmediate(pixels);
                UnityEngine.Object.DestroyImmediate(render);
            }
        }
    }
}
