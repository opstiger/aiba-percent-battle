using System;
using System.IO;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// QD-09 evidence: ported steel five-ball rack replaces the gray training block and the
    /// passer assistant sits clear of the rack footprint.
    /// Evidence only; run with -executeMethod AiBA.Tests.Presentation.Qd09RackIntegrationCapture.Capture.
    /// </summary>
    public static class Qd09RackIntegrationCapture
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));

        public static void Capture()
        {
            string output = Path.Combine(RepoRoot, "artifacts/qd-09");
            Directory.CreateDirectory(output);

            EditorSceneManager.OpenScene(ScenePath);
            BasketballFactory.UpgradeSceneBalls();

            var rackStock = UnityEngine.Object.FindFirstObjectByType<BallRackStockVisual>();
            if (rackStock == null)
            {
                Debug.LogError("[QD-09] ShootingBallRack / BallRackStockVisual missing");
                return;
            }
            rackStock.InstallRackGeometry();

            var rig = UnityEngine.Object.FindFirstObjectByType<TrainingGymCameraRig>();
            if (rig != null) rig.SetSpotIndex(2);

            var camera = Camera.main;
            var rack = rackStock.transform;
            if (camera == null)
            {
                Debug.LogError("[QD-09] TrainingGym main camera missing");
                return;
            }

            var frame = rack.Find("RackFrame");
            var geometry = rack.Find("RackGeometry");
            var assistant = rack.Find("RackRushAssistant");
            var spare = FindInactive("AssistantSpareBall");
            if (spare != null) spare.gameObject.SetActive(false);

            Debug.Log($"[QD-09] frame={(frame == null ? "replaced" : "still present")} geometry={(geometry != null)}");
            Debug.Log($"[QD-09] assistant local {assistant?.localPosition} yaw {assistant?.localEulerAngles.y:F1}");
            if (assistant != null)
            {
                float side = -CurryPreviewRackGeometry.BodyDepth * 0.5f;
                float worst = float.NegativeInfinity;
                foreach (var bone in assistant.GetComponentsInChildren<Transform>(true))
                {
                    if (!bone.name.EndsWith("Foot") && !bone.name.EndsWith("ToeBase")) continue;
                    var local = rack.InverseTransformPoint(bone.position);
                    worst = Mathf.Max(worst, local.z);
                    Debug.Log($"[QD-09] foot bone {bone.name}: rack-local ({local.x:F2}, {local.y:F2}, {local.z:F2})");
                }
                Debug.Log($"[QD-09] rack back face {side:F2}, foot/toe clearance {side - worst:F2} m");
            }

            Vector3 pivot = rack.TransformPoint(new Vector3(0f, CurryPreviewRackGeometry.BallCenterHeight, 0f));
            RenderFrom(camera, rack, new Vector3(1.25f, 1.55f, 2.35f), pivot,
                Path.Combine(output, "01_rack_front.png"), 46f, 1280, 720);
            RenderFrom(camera, rack, new Vector3(-1.35f, 1.45f, -1.95f),
                rack.TransformPoint(new Vector3(0f, 0.55f, -0.25f)),
                Path.Combine(output, "02_rack_assistant_side.png"), 48f, 1280, 720);
            RenderFrom(camera, rack, new Vector3(0.15f, 4.15f, -0.95f),
                rack.TransformPoint(new Vector3(0f, 0f, -0.30f)),
                Path.Combine(output, "03_rack_top_clearance.png"), 52f, 1024, 1024);

            Debug.Log($"[QD-09] outputs -> {output}");
        }

        private static Transform FindInactive(string name)
        {
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == name) return t;
            return null;
        }

        private static void RenderFrom(Camera camera, Transform rack, Vector3 localPosition, Vector3 lookAt,
            string path, float fov, int width, int height)
        {
            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            float originalFov = camera.fieldOfView;
            try
            {
                camera.fieldOfView = fov;
                camera.transform.position = rack.TransformPoint(localPosition);
                camera.transform.LookAt(lookAt);
                Render(camera, path, width, height);
            }
            finally
            {
                camera.transform.position = position;
                camera.transform.rotation = rotation;
                camera.fieldOfView = originalFov;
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
                Debug.Log($"[QD-09] {path}");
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
