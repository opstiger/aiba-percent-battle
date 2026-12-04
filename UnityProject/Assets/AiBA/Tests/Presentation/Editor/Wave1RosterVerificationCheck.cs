using System;
using System.IO;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// AVA-P03..P06 1:1 visual, sole-contact, rig &amp; shot-pose verification for Wave-1 stars
    /// (jean, star8, star1, star15) via PlayerRosterSwitcher in TrainingGym.unity.
    /// Entry: -executeMethod AiBA.Tests.Presentation.Wave1RosterVerificationCheck.Run
    /// </summary>
    public static class Wave1RosterVerificationCheck
    {
        private const string ScenePath = "Assets/AiBA/Content/Scenes/TrainingGym.unity";

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var cam = Camera.main;
            if (cam == null) throw new InvalidOperationException("Main Camera missing");

            var floor = GameObject.Find("MapleCourtFloor");
            float floorY = floor != null ? floor.GetComponent<Renderer>().bounds.max.y : 0f;

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../artifacts/ava-wave1"));
            Directory.CreateDirectory(outDir);

            var tempGo = new GameObject("TempWave1RosterVerifier");
            var arena = tempGo.AddComponent<IndoorArenaAtmosphere>();
            arena.BuildIfNeeded();
            arena.SetTheaterMode(false);
            var switcher = tempGo.AddComponent<PlayerRosterSwitcher>();

            int[] indices = { 2, 3, 4, 5, 6, 7, 8, 9, 10 }; // jean, star8, star1, star15, star3, star30b, husky, cat1, mushroom
            try
            {
                foreach (int idx in indices)
                {
                    switcher.SelectPlayer(idx);
                    string id = switcher.ActivePlayerId;
                    var go = GameObject.Find($"ActiveShooter_{id}");
                    if (go == null) throw new InvalidOperationException($"[AVA] Failed to spawn ActiveShooter_{id}");

                    var motion = go.GetComponent<AvatarShotMotionController>();
                    if (motion == null) throw new InvalidOperationException($"[AVA] {id} missing AvatarShotMotionController");
                    motion.InitializeIfNeeded();

                    Vector3 anchor = new Vector3(go.transform.position.x, 0f, go.transform.position.z);
                    Quaternion rot = go.transform.rotation;

                    // 1. Catch / Ready pose check
                    motion.EvaluatePhase(AvatarShotPhase.Catch, 0.5f, anchor, rot, false, 1f);
                    Bounds b = ComputeSkinnedBounds(go, out int smrCount, out int texCount, out bool hasErrorShader);
                    float soleErr = Mathf.Abs(b.min.y - floorY);
                    float height = b.size.y;

                    Debug.Log($"[AiBA][AVA-WAVE1] {id} Ready: height={height:F3}m center={b.center} min={b.min} max={b.max} goPos={go.transform.position} childPos={go.transform.GetChild(0).localPosition} childScale={go.transform.GetChild(0).localScale}");

                    if (smrCount == 0) throw new InvalidOperationException($"[AVA] {id} has no SkinnedMeshRenderer");
                    if (hasErrorShader) throw new InvalidOperationException($"[AVA] {id} has pink/error shader");
                    if (height < 1.25f || height > 2.45f) throw new InvalidOperationException($"[AVA] {id} abnormal height {height:F3}m");
                    if (soleErr > 0.045f) throw new InvalidOperationException($"[AVA] {id} sole contact error {soleErr:F4}m (>0.045m)");

                    // Render 3/4 Front-Side Ready portrait
                    cam.fieldOfView = 36f;
                    cam.transform.position = anchor + new Vector3(2.15f, 1.38f, -2.55f);
                    cam.transform.LookAt(anchor + new Vector3(0f, 1.02f, 0f), Vector3.up);
                    RenderToPng(cam, 768, 768, Path.Combine(outDir, $"{id}_ready.png"));

                    // 2. Release pose check & render
                    motion.EvaluatePhase(AvatarShotPhase.Release, 0.70f, anchor, rot, false, 1f);
                    Bounds br = ComputeSkinnedBounds(go, out _, out _, out _);
                    if (br.size.y < 1.55f || float.IsNaN(br.center.y))
                        throw new InvalidOperationException($"[AVA] {id} invalid Release pose bounds {br.size}");

                    cam.transform.position = anchor + new Vector3(2.85f, 1.55f, -1.65f);
                    cam.transform.LookAt(anchor + new Vector3(0f, 1.25f, 0f), Vector3.up);
                    RenderToPng(cam, 768, 768, Path.Combine(outDir, $"{id}_release.png"));
                }

                // Restore star30 cleanly
                switcher.SelectPlayer(0);
                Debug.Log($"[AiBA][AVA-WAVE1] PASS all 4 Wave-1 stars (jean, star8, star1, star15) verified -> {outDir}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempGo);
            }
        }

        private static Bounds ComputeSkinnedBounds(GameObject root, out int smrCount, out int texCount, out bool hasErrorShader)
        {
            smrCount = 0;
            texCount = 0;
            hasErrorShader = false;
            var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(false);
            Bounds total = new Bounds();
            bool hasBounds = false;
            var baked = new Mesh();
            try
            {
                foreach (var smr in smrs)
                {
                    if (smr.sharedMesh == null) continue;
                    smrCount++;
                    foreach (var m in smr.sharedMaterials)
                    {
                        if (m == null || m.shader == null || m.shader.name.Contains("Error"))
                            hasErrorShader = true;
                        else if ((m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null) ||
                                 (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null))
                            texCount++;
                    }
                    Bounds rb = smr.bounds;
                    if (!hasBounds) { total = rb; hasBounds = true; }
                    else total.Encapsulate(rb);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baked);
            }
            return total;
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
