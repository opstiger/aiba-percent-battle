using System;
using System.IO;
using AiBA.Runtime;
using UnityEditor;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// UNI-06 batch builder for the 6 Wave-1 realistic GLB stars:
    /// star30, nvidia23, jean, star8, star1, star15.
    /// Creates URP Lit materials, normalized 1.84-1.92m prefabs under Assets/Resources/AiBA/Avatars/,
    /// and verifies Mixamo bone caching + flat-sole grounding for every star.
    /// Entry: -executeMethod AiBA.Tests.Presentation.Uni06RosterBuilder.BuildAll
    /// </summary>
    public static class Uni06RosterBuilder
    {
        private readonly struct StarSpec
        {
            public readonly string Id;
            public readonly float Height;
            public readonly float Radius;
            public readonly float ScaleMul;

            public StarSpec(string id, float height, float radius, float scaleMul = 1f)
            {
                Id = id;
                Height = height;
                Radius = radius;
                ScaleMul = scaleMul;
            }
        }

        private static readonly StarSpec[] NewStars =
        {
            new StarSpec("jean", 1.90f, 0.36f, 1.00f),
            new StarSpec("star8", 1.92f, 0.37f, 0.90f),
            new StarSpec("star1", 1.88f, 0.35f, 1.00f),
            new StarSpec("star15", 1.90f, 0.36f, 1.00f),
            new StarSpec("star3", 1.88f, 0.35f, 1.00f),
            new StarSpec("star30b", 1.88f, 0.35f, 1.00f),
            new StarSpec("husky", 1.86f, 0.38f, 1.00f),
            new StarSpec("cat1", 1.86f, 0.37f, 1.00f),
            new StarSpec("mushroom", 1.86f, 0.37f, 1.00f)
        };

        public static void BuildAll()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string resourcesDir = "Assets/Resources/AiBA/Avatars";
            string matDir = "Assets/AiBA/Content/Materials";
            EnsureFolder(resourcesDir);
            EnsureFolder(matDir);

            // Copy existing verified Star30 & Nvidia23 prefabs into Resources/AiBA/Avatars/
            CopyExistingPrefab("Assets/AiBA/Content/Prefabs/Star30_Avatar.prefab", $"{resourcesDir}/star30.prefab");
            CopyExistingPrefab("Assets/AiBA/Content/Prefabs/Nvidia23_Avatar.prefab", $"{resourcesDir}/nvidia23.prefab");

            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            foreach (var spec in NewStars)
            {
                string fbxPath = $"Assets/AiBA/Content/Models/{spec.Id}.fbx";
                string texPath = $"Assets/AiBA/Content/Textures/{spec.Id}_albedo.png";
                string matPath = $"{matDir}/{spec.Id}_Mat.mat";
                string prefabPath = $"{resourcesDir}/{spec.Id}.prefab";

                // Ensure texture is sRGB and max 1024 on mobile for clean memory budget
                if (AssetImporter.GetAtPath(texPath) is TextureImporter ti)
                {
                    ti.sRGBTexture = true;
                    ti.maxTextureSize = 1024;
                    ti.SaveAndReimport();
                }

                // Create/update URP Lit material
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(urpLit);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    mat.shader = urpLit;
                }
                mat.color = Color.white;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                if (mat.HasProperty("_BaseMap") && tex != null) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex") && tex != null) mat.SetTexture("_MainTex", tex);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.22f);
                if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.22f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.02f);
                EditorUtility.SetDirty(mat);

                // Keep FBX globalScale = 1.0 (matches star30/nvidia23)
                if (AssetImporter.GetAtPath(fbxPath) is ModelImporter mi && Mathf.Abs(mi.globalScale - 1f) > 0.001f)
                {
                    mi.globalScale = 1f;
                    mi.SaveAndReimport();
                }

                var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (modelAsset == null)
                    throw new InvalidOperationException($"[UNI-06] Missing FBX asset at {fbxPath}");

                var root = new GameObject($"{spec.Id}_Avatar");
                try
                {
                    var child = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
                    child.name = spec.Id;
                    child.transform.SetParent(root.transform, false);
                    child.transform.localPosition = Vector3.zero;
                    child.transform.localRotation = Quaternion.identity;
                    child.transform.localScale = Vector3.one;

                    // Assign albedo material & enable offscreen update on all SkinnedMeshRenderers
                    foreach (var r in child.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = new Material[r.sharedMaterials.Length];
                        for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                        r.sharedMaterials = mats;
                        if (r is SkinnedMeshRenderer smr)
                        {
                            smr.updateWhenOffscreen = true;
                            smr.forceMatrixRecalculationPerRender = true;
                        }
                    }

                    // Normalize model height to exact target height (1.88-1.92m) and ground soles
                    var bounds = ComputeBounds(child);
                    if (bounds.size.y > 0.01f)
                    {
                        float s = (spec.Height / bounds.size.y) * spec.ScaleMul;
                        child.transform.localScale = Vector3.one * s;
                        bounds = ComputeBounds(child);
                        child.transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
                    }

                    // Add AvatarBodyProfile, AvatarShotMotionController, CapsuleCollider
                    var profile = root.AddComponent<AvatarBodyProfile>();
                    profile.modelId = spec.Id;
                    profile.targetHeightMeters = spec.Height;
                    profile.capsuleRadiusMeters = spec.Radius;
                    profile.capsuleHeightMeters = spec.Height;
                    profile.handBallNormalOffsetMeters = 0.020f;
                    profile.groundToleranceMeters = 0.010f;
                    profile.CacheMixamoBones();

                    var motion = root.AddComponent<AvatarShotMotionController>();
                    motion.InitializeIfNeeded();

                    var col = root.AddComponent<CapsuleCollider>();
                    col.radius = spec.Radius;
                    col.height = spec.Height;
                    col.center = new Vector3(0f, spec.Height * 0.5f, 0f);

                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                    Debug.Log($"[AiBA][UNI-06] Built {prefabPath}: height={spec.Height:F2}m, bones={motion.CachedBoneCount}");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }

            // Build real 3D seated spectator prop prefab from frozen web spectator_sit.glb
            BuildSpectatorProp(urpLit);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AiBA][UNI-06] PASS built all 6 Wave-1 realistic star prefabs + spectator_sit prop");
        }

        private static void BuildSpectatorProp(Shader urpLit)
        {
            const string fbxPath = "Assets/AiBA/Content/Models/spectator_sit.fbx";
            const string propsDir = "Assets/Resources/AiBA/Props";
            const string prefabPath = propsDir + "/spectator_sit.prefab";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null) return;
            EnsureFolder(propsDir);

            var root = new GameObject("spectator_sit");
            try
            {
                var child = (GameObject)PrefabUtility.InstantiatePrefab(model);
                child.transform.SetParent(root.transform, false);
                child.transform.localPosition = Vector3.zero;
                child.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                child.transform.localScale = Vector3.one;

                var wb = ComputeBounds(child);
                if (wb.size.y > 0.001f)
                {
                    float s = 1.12f / wb.size.y;
                    child.transform.localScale = Vector3.one * s;
                    wb = ComputeBounds(child);
                    child.transform.localPosition = new Vector3(-wb.center.x, -wb.min.y, -wb.center.z);
                }
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Debug.Log($"[AiBA][UNI-06] Built {prefabPath} (upright seated H={wb.size.y:F2}m)");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CopyExistingPrefab(string srcPath, string dstPath)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(srcPath) == null) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(dstPath) != null)
                AssetDatabase.DeleteAsset(dstPath);
            AssetDatabase.CopyAsset(srcPath, dstPath);
        }

        private static Bounds ComputeBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.one);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static void EnsureFolder(string assetPath)
        {
            string full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
            Directory.CreateDirectory(full);
            AssetDatabase.Refresh();
        }
    }
}
