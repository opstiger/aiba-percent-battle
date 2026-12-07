using System;
using System.IO;
using AiBA.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// Renders the iOS camera presets and a basketball close-up for visual parity review.
    /// Evidence only; run with -executeMethod AiBA.Tests.Presentation.CameraBallParityCapture.Capture.
    /// </summary>
    public static class CameraBallParityCapture
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";

        public static void Capture()
        {
            string output = Environment.GetEnvironmentVariable("AIBA_PARITY_CAPTURE");
            if (string.IsNullOrWhiteSpace(output)) output = "/tmp/aiba_parity";
            Directory.CreateDirectory(output);

            EditorSceneManager.OpenScene(ScenePath);
            var rig = UnityEngine.Object.FindFirstObjectByType<TrainingGymCameraRig>();
            var camera = Camera.main;
            if (rig == null || camera == null)
            {
                Debug.LogError("[AiBA][PARITY] TrainingGym camera rig missing");
                return;
            }

            BasketballFactory.UpgradeSceneBalls();
            rig.SetSpotIndex(2);
            var original = rig.ActivePreset;

            Regrade(camera);
            float originalAspect = camera.aspect;
            foreach (var (width, height, label) in new[] { (1280, 720, "landscape"), (720, 1280, "portrait") })
            {
                camera.aspect = width / (float)height;
                foreach (var preset in new[] { GymCameraPreset.Match, GymCameraPreset.BroadcastCorner, GymCameraPreset.FirstPerson })
                {
                    rig.SetCameraPreset(preset);
                    string path = Path.Combine(output, $"{preset}_{label}.png");
                    Render(camera, path, width, height);
                    Debug.Log($"[AiBA][PARITY] {preset} {label} -> {path}");
                }
            }
            camera.aspect = originalAspect;

            rig.SetCameraPreset(original);
            rig.SetSpotIndex(2);
            var ball = GameObject.Find("ReferenceBasketball");
            if (ball != null)
            {
                RenderBallCloseup(camera, ball.transform, Path.Combine(output, "BallCloseup.png"));
                Debug.Log($"[AiBA][PARITY] BallCloseup -> {Path.Combine(output, "BallCloseup.png")}");
            }
        }

        private static void RenderBallCloseup(Camera camera, Transform ball, string path)
        {
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            float fov = camera.fieldOfView;
            try
            {
                camera.fieldOfView = 36f;
                camera.transform.position = ball.position + new Vector3(0.42f, 0.14f, 0.52f);
                camera.transform.LookAt(ball.position);
                Render(camera, path, 768, 768);
            }
            finally
            {
                camera.transform.position = position;
                camera.transform.rotation = rotation;
                camera.fieldOfView = fov;
            }
        }

        private static void Render(Camera camera, string path, int width, int height)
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
            }
            finally
            {
                camera.targetTexture = target;
                RenderTexture.active = active;
                UnityEngine.Object.DestroyImmediate(pixels);
                UnityEngine.Object.DestroyImmediate(render);
            }
        }

        private static void Regrade(Camera camera)
        {
            camera.allowHDR = true;
            camera.allowMSAA = true;
        }
    }
}
