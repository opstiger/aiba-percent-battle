using System;
using System.IO;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// U-LOOK-01 evidence stills: 720×1280 portrait same-camera ball + hoop look.
    /// Not ForceShow score / not G4. Entry:
    /// -executeMethod AiBA.Tests.Presentation.ULook01ParityCapture.Capture
    /// Output: artifacts/u-look-01/*.png
    /// </summary>
    public static class ULook01ParityCapture
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private const string OutDir = "artifacts/u-look-01";

        public static void Capture()
        {
            Directory.CreateDirectory(OutDir);
            EditorSceneManager.OpenScene(ScenePath);

            BasketballFactory.InvalidateSharedMaterial();
            BasketballFactory.UpgradeSceneBalls();

            var venue = UnityEngine.Object.FindFirstObjectByType<VenuePresetManager>();
            var camera = Camera.main;
            if (camera == null)
            {
                Debug.LogError("[AiBA][U-LOOK-01] Camera.main missing");
                return;
            }

            // Ensure hoop look even if venue manager absent in batch.
            if (venue != null) venue.ApplyVenue(VenuePresetKind.Indoor);
            else HoopLookParity.Apply(VenuePresetKind.Indoor);

            camera.aspect = 720f / 1280f;
            CaptureBallCloseup(camera, Path.Combine(OutDir, "unity-indoor-ball-closeup-720x1280.png"));
            CaptureHoopThreeQuarter(camera, Path.Combine(OutDir, "unity-indoor-hoop-net-45-720x1280.png"), VenuePresetKind.Indoor);

            if (venue != null) venue.ApplyVenue(VenuePresetKind.Theater90s);
            else HoopLookParity.Apply(VenuePresetKind.Theater90s);
            CaptureHoopThreeQuarter(camera, Path.Combine(OutDir, "unity-theater90s-hoop-net-45-720x1280.png"), VenuePresetKind.Theater90s);

            if (venue != null) venue.ApplyVenue(VenuePresetKind.WalkingCastle);
            else HoopLookParity.Apply(VenuePresetKind.WalkingCastle);
            CaptureHoopThreeQuarter(camera, Path.Combine(OutDir, "unity-walkingCastle-hoop-chain-45-720x1280.png"), VenuePresetKind.WalkingCastle);

            if (venue != null) venue.ApplyVenue(VenuePresetKind.FlowerCourt);
            else HoopLookParity.Apply(VenuePresetKind.FlowerCourt);
            CaptureHoopThreeQuarter(camera, Path.Combine(OutDir, "unity-flowerCourt-hoop-chain-45-720x1280.png"), VenuePresetKind.FlowerCourt);

            File.WriteAllText(Path.Combine(OutDir, "CAMERA.txt"),
                "U-LOOK-01 Unity stills\n" +
                "resolution: 720x1280 portrait\n" +
                "ball cam: hoop-center + (0.42, 0.10, 0.55), LookAt ball, FOV 34\n" +
                "hoop cam: HoopCenter + (0.95, 0.15, 1.15), LookAt HoopCenter+(0,-0.12,0), FOV 40\n" +
                "venues: indoor / theater90s (cloth), walkingCastle / flowerCourt (chain)\n" +
                "NOT device 1:1; NOT G4; Editor RenderTexture capture after HoopLookParity.Apply\n" +
                "Web paired stills: see WEB-STILLS.txt (may be incomplete if headless Web blocked)\n");
            Debug.Log("[AiBA][U-LOOK-01] capture complete -> " + Path.GetFullPath(OutDir));
        }

        static void CaptureBallCloseup(Camera camera, string path)
        {
            var ball = GameObject.Find("ReferenceBasketball");
            if (ball == null)
            {
                ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ball.name = "ReferenceBasketball";
                ball.transform.position = TrainingGymConfig.HoopCenter + new Vector3(0f, -1.2f, 2.4f);
                BasketballFactory.Apply(ball);
                ball.transform.localScale = Vector3.one * BasketballFactory.VisualDiameter;
            }
            else
            {
                BasketballFactory.Apply(ball);
                ball.transform.localScale = Vector3.one * BasketballFactory.VisualDiameter;
            }

            var pos = camera.transform.position;
            var rot = camera.transform.rotation;
            float fov = camera.fieldOfView;
            try
            {
                camera.fieldOfView = 34f;
                camera.transform.position = ball.transform.position + new Vector3(0.42f, 0.10f, 0.55f);
                camera.transform.LookAt(ball.transform.position);
                Render(camera, path, 720, 1280);
            }
            finally
            {
                camera.transform.position = pos;
                camera.transform.rotation = rot;
                camera.fieldOfView = fov;
            }
        }

        static void CaptureHoopThreeQuarter(Camera camera, string path, VenuePresetKind venue)
        {
            HoopLookParity.Apply(venue);
            Vector3 target = TrainingGymConfig.HoopCenter + new Vector3(0f, -0.12f, 0f);
            var pos = camera.transform.position;
            var rot = camera.transform.rotation;
            float fov = camera.fieldOfView;
            try
            {
                camera.fieldOfView = 40f;
                camera.transform.position = TrainingGymConfig.HoopCenter + new Vector3(0.95f, 0.15f, 1.15f);
                camera.transform.LookAt(target);
                Render(camera, path, 720, 1280);
            }
            finally
            {
                camera.transform.position = pos;
                camera.transform.rotation = rot;
                camera.fieldOfView = fov;
            }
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
                Debug.Log("[AiBA][U-LOOK-01] wrote " + path);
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
