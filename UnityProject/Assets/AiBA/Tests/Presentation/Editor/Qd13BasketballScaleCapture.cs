using System;
using System.IO;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// QD-13 evidence: held, flight and rack basketballs normalized to the web visual
    /// diameter (0.2496 m) with the pebbled leather / deepened groove material.
    /// Evidence only; run with -executeMethod AiBA.Tests.Presentation.Qd13BasketballScaleCapture.Capture.
    /// </summary>
    public static class Qd13BasketballScaleCapture
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        public static void Capture()
        {
            string output = Path.Combine(RepoRoot, "artifacts/qd-13");
            Directory.CreateDirectory(output);

            EditorSceneManager.OpenScene(ScenePath);
            int upgraded = BasketballFactory.UpgradeSceneBalls();
            Debug.Log($"[QD-13] upgraded {upgraded} scene balls -> {BasketballFactory.VisualDiameter:F4} m visual diameter");

            var rig = UnityEngine.Object.FindFirstObjectByType<TrainingGymCameraRig>();
            if (rig != null) rig.SetSpotIndex(2);

            var camera = Camera.main;
            if (camera == null)
            {
                Debug.LogError("[QD-13] TrainingGym main camera missing");
                return;
            }

            var held = FindInactive("ReferenceBasketball");
            var flight = FindInactive("FlightBasketball");
            var rackBalls = new Transform[CurryPreviewRackGeometry.SlotCount];
            for (int i = 0; i < rackBalls.Length; i++)
                rackBalls[i] = FindInactive($"RackBall_{i + 1}");

            LogDiameter("held", held);
            LogDiameter("flight", flight);
            foreach (var ball in rackBalls) LogDiameter("rack", ball);

            if (held != null) RenderBall(camera, held, Path.Combine(output, "01_held_closeup.png"));

            if (flight != null)
            {
                bool active = flight.gameObject.activeSelf;
                Vector3 position = flight.position;
                try
                {
                    flight.gameObject.SetActive(true);
                    flight.position = new Vector3(0f, 1.60f, 3.30f);
                    RenderBall(camera, flight, Path.Combine(output, "02_flight_closeup.png"));
                }
                finally
                {
                    flight.position = position;
                    flight.gameObject.SetActive(active);
                }
            }

            if (rackBalls[0] != null)
            {
                var stored = new Vector3[rackBalls.Length];
                var rotations = new Quaternion[rackBalls.Length];
                try
                {
                    Vector3 spot = TrainingGymConfig.Racks[2].Position;
                    for (int i = 0; i < rackBalls.Length; i++)
                    {
                        if (rackBalls[i] == null) continue;
                        stored[i] = rackBalls[i].position;
                        rotations[i] = rackBalls[i].rotation;
                        rackBalls[i].position = spot + new Vector3((i - 2) * 0.36f, BasketballFactory.VisualRadius, 1.25f);
                        rackBalls[i].rotation = Quaternion.Euler(18f, i * 41f, 12f);
                    }
                    RenderRow(camera, spot + new Vector3(0f, BasketballFactory.VisualRadius, 1.25f),
                        Path.Combine(output, "03_rack_balls_row.png"));
                }
                finally
                {
                    for (int i = 0; i < rackBalls.Length; i++)
                    {
                        if (rackBalls[i] == null) continue;
                        rackBalls[i].position = stored[i];
                        rackBalls[i].rotation = rotations[i];
                    }
                }
            }

            Debug.Log($"[QD-13] outputs -> {output}");
        }

        private static Transform FindInactive(string name)
        {
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == name) return t;
            return null;
        }

        private static void LogDiameter(string label, Transform ball)
        {
            if (ball == null)
            {
                Debug.LogWarning($"[QD-13] {label} ball not found");
                return;
            }
            float diameter = ball.lossyScale.x;
            Debug.Log($"[QD-13] {label} {ball.name}: world diameter {diameter:F4} m ({(diameter - BasketballFactory.VisualDiameter) * 1000f:+0.0;-0.0} mm)");
        }

        private static void RenderBall(Camera camera, Transform ball, string path)
        {
            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            float fov = camera.fieldOfView;
            try
            {
                camera.fieldOfView = 34f;
                camera.transform.position = ball.position + new Vector3(0.40f, 0.14f, 0.50f);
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

        private static void RenderRow(Camera camera, Vector3 focus, string path)
        {
            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            float fov = camera.fieldOfView;
            try
            {
                camera.fieldOfView = 38f;
                camera.transform.position = focus + new Vector3(0f, 0.52f, 2.30f);
                camera.transform.LookAt(focus);
                Render(camera, path, 1280, 720);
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
            float aspect = camera.aspect;
            var render = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.aspect = width / (float)height;
                camera.targetTexture = render;
                camera.Render();
                RenderTexture.active = render;
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(path, pixels.EncodeToPNG());
                Debug.Log($"[QD-13] {path}");
            }
            finally
            {
                camera.targetTexture = target;
                camera.aspect = aspect;
                RenderTexture.active = active;
                UnityEngine.Object.DestroyImmediate(pixels);
                UnityEngine.Object.DestroyImmediate(render);
            }
        }
    }
}
