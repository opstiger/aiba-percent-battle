using System;
using System.Collections.Generic;
using System.IO;
using AiBA.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// AVA-01 automated frame-by-frame verification for star30 (65-bone) and nvidia23 (35-bone).
    /// Entry: -executeMethod AiBA.Tests.Presentation.AvatarMotionVerificationCheck.Run
    /// Evaluates Catch, Charge, Release, FollowThrough, Land, and Backstep across both body types,
    /// asserts sole grounding, hand-ball non-clipping, arm-torso clearance, and stance-foot slide limits,
    /// saves JSON telemetry, and renders Front / Side / Match Metal GPU screenshots.
    /// </summary>
    public static class AvatarMotionVerificationCheck
    {
        private const string LabScenePath = "Assets/AiBA/Content/Scenes/CharacterLab.unity";

        [Serializable]
        private sealed class Report
        {
            public string baselineWebSha = "71d350909d13859c5ad2626d4e6cedce5ad33c3c";
            public int totalFramesEvaluated;
            public float maxSolePenetrationMm;
            public float maxBackstepSlideMm;
            public int backstepSlideFramesOver5Mm;
            public int armCrossingFrames;
            public AvatarFrameTelemetry[] frames = Array.Empty<AvatarFrameTelemetry>();
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(LabScenePath, OpenSceneMode.Single);

            var controllers = UnityEngine.Object.FindObjectsByType<AvatarShotMotionController>(FindObjectsSortMode.None);
            Require(controllers.Length >= 2, $"Expected 2 AvatarShotMotionControllers in CharacterLab, found {controllers.Length}");

            AvatarShotMotionController star30 = null;
            AvatarShotMotionController nvidia23 = null;
            foreach (var c in controllers)
            {
                var p = c.GetComponent<AvatarBodyProfile>();
                if (p != null && p.modelId == "star30") star30 = c;
                else if (p != null && p.modelId == "nvidia23") nvidia23 = c;
            }
            Require(star30 != null && nvidia23 != null, "Both star30 and nvidia23 controllers must exist in CharacterLab");

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../artifacts/ava-01"));
            Directory.CreateDirectory(outDir);

            var phases = new[]
            {
                AvatarShotPhase.Catch,
                AvatarShotPhase.Charge,
                AvatarShotPhase.Release,
                AvatarShotPhase.FollowThrough,
                AvatarShotPhase.Land,
                AvatarShotPhase.Backstep
            };
            float[] samples = { 0f, 0.25f, 0.5f, 0.75f, 1.0f };

            var allFrames = new List<AvatarFrameTelemetry>();
            float maxSolePen = 0f;
            float maxSlide = 0f;
            int slideFramesOver5 = 0;
            int armCrossFrames = 0;

            Vector3 anchorA = new Vector3(-0.72f, 0f, -0.8f);
            Vector3 anchorB = new Vector3(0.72f, 0f, -0.8f);
            Quaternion faceFront = Quaternion.identity; // +Z facing camera for clean front/side inspection

            foreach (var phase in phases)
            {
                star30.ResetBackstepTracker();
                nvidia23.ResetBackstepTracker();
                foreach (float t in samples)
                {
                    var telA = star30.EvaluatePhase(phase, t, anchorA, faceFront);
                    var telB = nvidia23.EvaluatePhase(phase, t, anchorB, faceFront);
                    allFrames.Add(telA);
                    allFrames.Add(telB);

                    foreach (var tel in new[] { telA, telB })
                    {
                        maxSolePen = Mathf.Max(maxSolePen, tel.solePenetrationMm);
                        maxSlide = Mathf.Max(maxSlide, tel.stanceFootSlideMm);
                        if (tel.stanceFootSlideMm > 5.0f) slideFramesOver5++;
                        if (tel.armCrossingTorso) armCrossFrames++;

                        Require(tel.solePenetrationMm <= 10.0f,
                            $"{tel.modelId} {tel.phase}@{tel.phaseProgress:F2} sole penetration {tel.solePenetrationMm:F1}mm > 10mm");
                        if (tel.ballHeld)
                        {
                            Require(tel.rightHandToBallSurfaceMm >= -12.0f,
                                $"{tel.modelId} {tel.phase}@{tel.phaseProgress:F2} right hand clipped ball ({tel.rightHandToBallSurfaceMm:F1}mm)");
                        }
                    }

                    // Render Front, Side, and Match tri-views for key inspection poses (t = 0.5)
                    if (Mathf.Approximately(t, 0.5f) &&
                        (phase == AvatarShotPhase.Catch || phase == AvatarShotPhase.Release || phase == AvatarShotPhase.Land || phase == AvatarShotPhase.Backstep))
                    {
                        var cam = Camera.main;
                        if (cam != null)
                        {
                            Vector3 mid = (star30.transform.position + nvidia23.transform.position) * 0.5f;
                            Vector3 look = mid + Vector3.up * 1.02f;

                            cam.fieldOfView = 38f;
                            cam.transform.position = mid + new Vector3(0f, 1.10f, 3.65f);
                            cam.transform.LookAt(look, Vector3.up);
                            CaptureCamera(cam, 1152, 704, Path.Combine(outDir, $"ava01_{phase.ToString().ToLower()}_front.png"));

                            cam.fieldOfView = 42f;
                            cam.transform.position = mid + new Vector3(3.85f, 1.02f, 0f);
                            cam.transform.LookAt(look, Vector3.up);
                            CaptureCamera(cam, 1152, 704, Path.Combine(outDir, $"ava01_{phase.ToString().ToLower()}_side.png"));

                            cam.fieldOfView = 56f;
                            cam.transform.position = mid + new Vector3(0f, 2.75f, -3.95f);
                            cam.transform.LookAt(look, Vector3.up);
                            CaptureCamera(cam, 1152, 704, Path.Combine(outDir, $"ava01_{phase.ToString().ToLower()}_match.png"));
                        }
                    }
                }
            }

            Require(maxSlide <= 5.0f, $"Backstep stance-foot slide {maxSlide:F2}mm exceeded 5mm budget");
            Require(armCrossFrames == 0, $"Detected {armCrossFrames} arm-crossing-torso frames");

            // Mirror Codex AvatarSoleContactCheck: 60-interval SkinnedMeshRenderer.BakeMesh check on grounded phases
            var floorObj = GameObject.Find("MapleCourtFloor");
            float floorY = floorObj != null ? floorObj.GetComponent<Renderer>().bounds.max.y : 0f;
            var groundedPhases = new[] { AvatarShotPhase.Catch, AvatarShotPhase.Charge, AvatarShotPhase.Land, AvatarShotPhase.Backstep };
            var baked = new Mesh();
            var verts = new List<Vector3>(4096);
            try
            {
                foreach (var ctrl in new[] { star30, nvidia23 })
                {
                    var profile = ctrl.GetComponent<AvatarBodyProfile>();
                    var skins = ctrl.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    foreach (var gp in groundedPhases)
                    {
                        float minH = float.PositiveInfinity;
                        float maxH = float.NegativeInfinity;
                        ctrl.ResetBackstepTracker();
                        for (int s = 0; s <= 60; s++)
                        {
                            ctrl.EvaluatePhase(gp, s / 60f, new Vector3(0f, 0f, -0.8f), Quaternion.identity);
                            float lowest = float.PositiveInfinity;
                            foreach (var sk in skins)
                            {
                                sk.BakeMesh(baked);
                                baked.GetVertices(verts);
                                foreach (var v in verts)
                                {
                                    float hy = sk.transform.TransformPoint(v).y - floorY;
                                    if (hy < lowest) lowest = hy;
                                }
                            }
                            if (lowest < minH) minH = lowest;
                            if (lowest > maxH) maxH = lowest;
                        }
                        Debug.Log($"[AiBA][AVA-01][BakeMesh] {profile.modelId} {gp}: {minH * 1000f:F2}..{maxH * 1000f:F2} mm from floor");
                        Require(minH >= -profile.groundToleranceMeters && maxH <= profile.groundToleranceMeters,
                            $"BakeMesh sole outside tolerance for {profile.modelId} {gp}: {minH * 1000f:F2}..{maxH * 1000f:F2} mm");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baked);
            }

            var report = new Report
            {
                totalFramesEvaluated = allFrames.Count,
                maxSolePenetrationMm = maxSolePen,
                maxBackstepSlideMm = maxSlide,
                backstepSlideFramesOver5Mm = slideFramesOver5,
                armCrossingFrames = armCrossFrames,
                frames = allFrames.ToArray()
            };
            string jsonPath = Path.Combine(outDir, "ava01-telemetry.json");
            File.WriteAllText(jsonPath, JsonUtility.ToJson(report, true));

            Debug.Log($"[AiBA][AVA-01] PASS {allFrames.Count} frames (star30 + nvidia23, 6 phases): maxSolePen={maxSolePen:F2}mm, maxBackstepSlide={maxSlide:F2}mm, armCrossFrames={armCrossFrames}");
        }

        private static void CaptureCamera(Camera cam, int w, int h, string filePath)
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
                File.WriteAllBytes(filePath, tex.EncodeToPNG());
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

        private static void Require(bool predicate, string name)
        {
            if (!predicate)
                throw new InvalidOperationException("[AiBA][AVA-01] " + name);
        }
    }
}
