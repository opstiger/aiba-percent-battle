using System;
using System.Collections.Generic;
using System.IO;
using AiBA.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// AVA-02 automated dual-character movement, capsule separation, hard-stop, and
    /// court/backstop boundary verification.
    /// Entry: -executeMethod AiBA.Tests.Presentation.CharacterContactVerificationCheck.Run
    /// </summary>
    public static class CharacterContactVerificationCheck
    {
        private const string LabScenePath = "Assets/AiBA/Content/Scenes/CharacterLab.unity";

        [Serializable]
        private sealed class Report
        {
            public string baselineWebSha = "71d350909d13859c5ad2626d4e6cedce5ad33c3c";
            public float star30RadiusM;
            public float nvidia23RadiusM;
            public float minAllowedCenterDistM;
            public float maxPostResolveOverlapMm;
            public float maxSolePenetrationMm;
            public int totalSteps;
            public bool crossOverContactObserved;
            public bool closeGuardContactObserved;
            public bool hardStopZeroSpeedObserved;
            public bool courtEdgeClampObserved;
            public CharacterContactSample[] keySamples = Array.Empty<CharacterContactSample>();
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(LabScenePath, OpenSceneMode.Single);

            var ctrl = UnityEngine.Object.FindFirstObjectByType<CharacterLabController>();
            Require(ctrl != null, "CharacterLabController missing in CharacterLab.unity");
            ctrl.InitializeIfNeeded();
            Require(ctrl.AvatarA != null && ctrl.AvatarB != null, "Both AvatarA (star30) and AvatarB (nvidia23) must be bound");

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../artifacts/ava-02"));
            Directory.CreateDirectory(outDir);

            var drills = new[]
            {
                CharacterContactDrill.ParallelRun,
                CharacterContactDrill.CrossOver,
                CharacterContactDrill.CloseGuard,
                CharacterContactDrill.HardStop,
                CharacterContactDrill.CourtEdgeAndBackstop
            };

            const float dt = 1f / 30f;
            const int stepsPerDrill = 45; // 1.5s per drill
            var keySamples = new List<CharacterContactSample>();
            float maxOverlap = 0f;
            float maxSolePen = 0f;
            int totalSteps = 0;

            bool crossContact = false;
            bool closeContact = false;
            bool hardStopStopped = false;
            bool edgeClamped = false;

            foreach (var drill in drills)
            {
                ctrl.SetDrill(drill);
                for (int i = 1; i <= stepsPerDrill; i++)
                {
                    var s = ctrl.StepDrill(dt);
                    totalSteps++;
                    maxOverlap = Mathf.Max(maxOverlap, s.postResolveOverlapMm);
                    maxSolePen = Mathf.Max(maxSolePen, s.maxSolePenetrationMm);

                    Require(s.postResolveOverlapMm <= 0.5f,
                        $"{drill} step {i}: unresolved capsule overlap {s.postResolveOverlapMm:F2}mm > 0.5mm");
                    Require(s.maxSolePenetrationMm <= 10.0f,
                        $"{drill} step {i}: sole penetration {s.maxSolePenetrationMm:F2}mm > 10mm");

                    // Verify both capsules remain strictly inside court boundaries
                    Require(Mathf.Abs(s.posA.x) <= TrainingGymConfig.HalfWidth - ctrl.AvatarA.capsuleRadiusMeters + 0.002f,
                        $"{drill} step {i}: star30 exceeded sideline X={s.posA.x:F3}");
                    Require(s.posB.z >= TrainingGymConfig.NearBaselineZ + ctrl.AvatarB.capsuleRadiusMeters - 0.002f,
                        $"{drill} step {i}: nvidia23 exceeded near baseline Z={s.posB.z:F3}");

                    if (drill == CharacterContactDrill.CrossOver && s.bodyContactActive) crossContact = true;
                    if (drill == CharacterContactDrill.CloseGuard && s.bodyContactActive) closeContact = true;
                    if (drill == CharacterContactDrill.HardStop && s.timeSec >= 1.15f && s.speedA < 0.05f && s.speedB < 0.05f) hardStopStopped = true;
                    if (drill == CharacterContactDrill.CourtEdgeAndBackstop && s.boundaryClampActive) edgeClamped = true;

                    // Capture key visual frames at mid/peak moment of each drill
                    int captureStep = drill == CharacterContactDrill.CrossOver ? 23
                        : drill == CharacterContactDrill.HardStop ? 36
                        : drill == CharacterContactDrill.CourtEdgeAndBackstop ? 40
                        : 20;

                    if (i == captureStep)
                    {
                        keySamples.Add(s);
                        var cam = Camera.main;
                        if (cam != null)
                        {
                            Vector3 mid = (s.posA + s.posB) * 0.5f;
                            Vector3 look = mid + Vector3.up * 0.98f;
                            float camDist = drill == CharacterContactDrill.CourtEdgeAndBackstop ? 8.5f : 3.9f;

                            cam.fieldOfView = 46f;
                            cam.transform.position = mid + new Vector3(0f, 1.55f, camDist);
                            cam.transform.LookAt(look, Vector3.up);
                            CaptureCamera(cam, 1152, 704, Path.Combine(outDir, $"ava02_{drill.ToString().ToLower()}_match.png"));

                            cam.fieldOfView = 42f;
                            cam.transform.position = mid + new Vector3(camDist, 1.15f, 0f);
                            cam.transform.LookAt(look, Vector3.up);
                            CaptureCamera(cam, 1152, 704, Path.Combine(outDir, $"ava02_{drill.ToString().ToLower()}_side.png"));
                        }
                    }
                }
            }

            Require(crossContact, "CrossOver must trigger real capsule contact & separation");
            Require(closeContact, "CloseGuard must trigger real capsule contact & separation");
            Require(hardStopStopped, "HardStop must decelerate both avatars to < 0.05 m/s");
            Require(edgeClamped, "CourtEdgeAndBackstop must clamp avatars inside court/backstop bounds");

            var report = new Report
            {
                star30RadiusM = ctrl.AvatarA.capsuleRadiusMeters,
                nvidia23RadiusM = ctrl.AvatarB.capsuleRadiusMeters,
                minAllowedCenterDistM = ctrl.AvatarA.capsuleRadiusMeters + ctrl.AvatarB.capsuleRadiusMeters,
                maxPostResolveOverlapMm = maxOverlap,
                maxSolePenetrationMm = maxSolePen,
                totalSteps = totalSteps,
                crossOverContactObserved = crossContact,
                closeGuardContactObserved = closeContact,
                hardStopZeroSpeedObserved = hardStopStopped,
                courtEdgeClampObserved = edgeClamped,
                keySamples = keySamples.ToArray()
            };
            File.WriteAllText(Path.Combine(outDir, "ava02-contact-telemetry.json"), JsonUtility.ToJson(report, true));

            Debug.Log($"[AiBA][AVA-02] PASS {totalSteps} steps (5 drills): maxOverlap={maxOverlap:F2}mm, maxSolePen={maxSolePen:F2}mm, cross={crossContact}, close={closeContact}, stop={hardStopStopped}, clamp={edgeClamped}");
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
                throw new InvalidOperationException("[AiBA][AVA-02] " + name);
        }
    }
}
