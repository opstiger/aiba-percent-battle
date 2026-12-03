using System;
using System.Collections.Generic;
using AiBA.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Integration
{
    public static class AvatarSoleContactCheck
    {
        private const int SampleIntervals = 60;

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/AiBA/Content/Scenes/CharacterLab.unity", OpenSceneMode.Single);
            var floor = GameObject.Find("MapleCourtFloor").GetComponent<Renderer>().bounds.max.y;
            var controllers = UnityEngine.Object.FindObjectsByType<AvatarShotMotionController>(FindObjectsSortMode.None);
            var phases = new[] { AvatarShotPhase.Catch, AvatarShotPhase.Charge, AvatarShotPhase.Land, AvatarShotPhase.Backstep };
            var tested = new HashSet<string>();
            var failures = new List<string>();
            var baked = new Mesh();
            var positions = new List<Vector3>();

            try
            {
                foreach (var controller in controllers)
                {
                    var profile = controller.GetComponent<AvatarBodyProfile>();
                    var skins = controller.GetComponentsInChildren<SkinnedMeshRenderer>();
                    if (profile == null || skins.Length == 0)
                        throw new InvalidOperationException("CharacterLab avatar is missing its profile or skinned mesh.");
                    tested.Add(profile.modelId);

                    foreach (var phase in phases)
                    {
                        var minHeight = float.PositiveInfinity;
                        var maxHeight = float.NegativeInfinity;
                        var lowestMesh = "";
                        var lowestStep = 0;
                        controller.ResetBackstepTracker();

                        for (var step = 0; step <= SampleIntervals; step++)
                        {
                            var progress = step / (float)SampleIntervals;
                            controller.EvaluatePhase(phase, progress, new Vector3(0, 0, -.8f), Quaternion.identity);
                            var lowest = float.PositiveInfinity;
                            foreach (var skin in skins)
                            {
                                skin.BakeMesh(baked);
                                baked.GetVertices(positions);
                                foreach (var position in positions)
                                {
                                    var height = skin.transform.TransformPoint(position).y - floor;
                                    if (height < lowest) lowest = height;
                                    if (height >= minHeight) continue;
                                    minHeight = height;
                                    lowestStep = step;
                                    lowestMesh = skin.name;
                                }
                            }
                            maxHeight = Mathf.Max(maxHeight, lowest);
                        }

                        var tolerance = profile.groundToleranceMeters;
                        var summary = $"{profile.modelId} {phase}: {minHeight * 1000:F1} to {maxHeight * 1000:F1} mm from floor";
                        Debug.Log($"[AiBA][AVA-01] {summary}; minimum at {lowestStep}/{SampleIntervals} on {lowestMesh}");
                        if (minHeight < -tolerance || maxHeight > tolerance) failures.Add(summary);
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baked);
            }

            if (!tested.Contains("star30") || !tested.Contains("nvidia23"))
                failures.Add("Both migration avatars must be sampled.");
            if (failures.Count > 0)
                throw new InvalidOperationException("[AiBA][AVA-01] Skinned sole contact outside tolerance: " +
                    string.Join(" | ", failures));
            Debug.Log("[AiBA][AVA-01] PASS skinned shoe contact for both avatars");
        }
    }
}
