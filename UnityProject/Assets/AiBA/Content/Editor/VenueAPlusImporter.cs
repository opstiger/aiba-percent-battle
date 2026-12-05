using System;
using System.Collections.Generic;
using System.IO;
using AiBA.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Content.Editor
{
    /// <summary>
    /// AiBA A+ Cross-Engine Venue Asset Importer (Three.js r187 -> Unity Editor Prefab Pipeline).
    /// Imports lossless geometry.bin + textures/*.png + manifest.json produced by scripts/aiba-venue-extractor.mjs
    /// directly into native Unity Mesh/Material/Prefab assets with zero simplification, plus 5-camera automated verification capture.
    /// </summary>
    public static class VenueAPlusImporter
    {
        #region Manifest Schema (matches aiba-aplus-v1)
        [Serializable] private sealed class BinSlice { public int offset; public int length; }
        [Serializable] private sealed class SubGroup { public int start; public int count; public int materialIndex; }

        [Serializable]
        private sealed class TexRec
        {
            public int id;
            public string name;
            public int width;
            public int height;
            public float[] repeat;
            public float[] offset;
            public bool flipY;
            public string colorSpace;
            public string file;
        }

        [Serializable]
        private sealed class MatRec
        {
            public int id;
            public string type;
            public string name;
            public float[] color;
            public float[] emissive;
            public float emissiveIntensity;
            public float roughness;
            public float metalness;
            public float opacity;
            public bool transparent;
            public float alphaTest;
            public int side;
            public bool fog;
            public bool depthWrite;
            public int blending;
            public bool vertexColors;
            public bool flatShading;
            public bool wireframe;
            public int map;
            public int normalMap;
            public int roughnessMap;
            public int metalnessMap;
            public int alphaMap;
            public int emissiveMap;
            public int bumpMap;
            public float bumpScale;
            public int overlayMap;
            public float[] overlayBounds;
            public bool isShaderMaterial;
            public string shaderOwner;
        }

        [Serializable]
        private sealed class MeshRec
        {
            public string id;
            public string name;
            public string parentName;
            public bool isInstanced;
            public int instanceCount;
            public float[] worldMatrix;
            public int[] materialIds;
            public SubGroup[] groups;
            public bool castShadow;
            public bool receiveShadow;
            public int renderOrder;
            public int vertexCount;
            public int indexCount;
            public BinSlice pos;
            public BinSlice norm;
            public BinSlice uv;
            public BinSlice col;
            public BinSlice idx;
            public BinSlice instM;
            public BinSlice instC;
        }

        [Serializable]
        private sealed class LightRec
        {
            public string name;
            public string type;
            public string color;
            public string groundColor;
            public float intensity;
            public float[] position;
            public float[] target;
            public float distance;
            public float angle;
            public bool castShadow;
        }

        [Serializable]
        private sealed class FogRec
        {
            public string type;
            public string color;
            public float near;
            public float far;
            public float density;
        }

        [Serializable]
        private sealed class AuditRec
        {
            public string venue;
            public string threeRevision;
            public int meshCount;
            public int instancedMeshCount;
            public int totalInstanceCount;
            public int totalVertices;
            public int totalTriangles;
            public LightRec[] lights;
            public FogRec fog;
            public string background;
        }

        [Serializable]
        private sealed class CamRec
        {
            public string id;
            public float[] pos;
            public float[] lookAt;
            public float fov;
        }

        [Serializable]
        private sealed class ManifestRoot
        {
            public string schemaVersion;
            public string venue;
            public AuditRec audit;
            public CamRec[] cameras;
            public TexRec[] textures;
            public MatRec[] materials;
            public MeshRec[] meshes;
            public int geometryBinBytes;
        }

        [Serializable]
        private sealed class UnityImportReport
        {
            public string venue;
            public int importedMeshes;
            public int importedInstances;
            public int importedVertices;
            public int importedTriangles;
            public int importedTextures;
            public int importedMaterials;
            public int shaderMaterialsMapped;
            public string prefabAssetPath;
        }
        #endregion

        [MenuItem("AiBA/A+ Pipeline/Import & Capture LunarCrater")]
        public static void ImportAndCaptureLunarCrater() => ImportAndCaptureVenue("lunarCrater");

        [MenuItem("AiBA/A+ Pipeline/Import & Capture Theater90s")]
        public static void ImportAndCaptureTheater90s() => ImportAndCaptureVenue("theater90s");

        [MenuItem("AiBA/A+ Pipeline/Import & Capture Indoor")]
        public static void ImportAndCaptureIndoor() => ImportAndCaptureVenue("indoor");

        [MenuItem("AiBA/A+ Pipeline/Import & Capture FlowerCourt")]
        public static void ImportAndCaptureFlowerCourt() => ImportAndCaptureVenue("flowerCourt");

        [MenuItem("AiBA/A+ Pipeline/Import & Capture WalkingCastle")]
        public static void ImportAndCaptureWalkingCastle() => ImportAndCaptureVenue("walkingCastle");

        [MenuItem("AiBA/A+ Pipeline/Import & Capture Rainforest")]
        public static void ImportAndCaptureRainforest() => ImportAndCaptureVenue("rainforest");

        public static void ImportAndCaptureVenue(string venue)
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            string extractDir = Path.Combine(projectRoot, "artifacts", "aplus-extract", venue);
            string manifestPath = Path.Combine(extractDir, "manifest.json");
            string binPath = Path.Combine(extractDir, "geometry.bin");

            if (!File.Exists(manifestPath) || !File.Exists(binPath))
                throw new FileNotFoundException($"Missing A+ extraction artifacts in {extractDir}");

            var manifest = JsonUtility.FromJson<ManifestRoot>(File.ReadAllText(manifestPath));
            byte[] bin = File.ReadAllBytes(binPath);

            string assetBase = $"Assets/AiBA/Resources/AiBA/Venues/{venue}";
            string texAssetDir = $"{assetBase}/Textures";
            string matAssetDir = $"{assetBase}/Materials";
            string meshAssetDir = $"{assetBase}/Meshes";
            EnsureAssetFolder(assetBase);
            EnsureAssetFolder(texAssetDir);
            EnsureAssetFolder(matAssetDir);
            EnsureAssetFolder(meshAssetDir);

            // 1. Copy & import lossless PNG textures
            var importedTextures = new Dictionary<int, Texture2D>();
            if (manifest.textures != null)
            {
                foreach (var t in manifest.textures)
                {
                    if (string.IsNullOrEmpty(t.file)) continue;
                    string srcPng = Path.Combine(extractDir, t.file);
                    if (!File.Exists(srcPng)) continue;
                    string dstAsset = $"{texAssetDir}/tex_{t.id}.png";
                    string dstFull = Path.Combine(Application.dataPath, dstAsset.Substring("Assets/".Length));
                    File.Copy(srcPng, dstFull, true);
                }
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                foreach (var t in manifest.textures)
                {
                    if (string.IsNullOrEmpty(t.file)) continue;
                    string dstAsset = $"{texAssetDir}/tex_{t.id}.png";
                    var importer = AssetImporter.GetAtPath(dstAsset) as TextureImporter;
                    if (importer != null)
                    {
                        importer.textureCompression = TextureImporterCompression.Uncompressed;
                        importer.wrapMode = TextureWrapMode.Repeat;
                        importer.mipmapEnabled = true;
                        importer.alphaIsTransparency = true;
                        importer.npotScale = TextureImporterNPOTScale.None;
                        importer.SaveAndReimport();
                    }
                    var loaded = AssetDatabase.LoadAssetAtPath<Texture2D>(dstAsset);
                    if (loaded != null) importedTextures[t.id] = loaded;
                }
            }

            // 2. Build Unity Materials (including ShaderMaterial specialized mappings)
            var importedMaterials = new Dictionary<int, Material>();
            int shaderMappedCount = 0;
            Texture2D radialGlowTex = CreateRadialGlowTexture(assetBase);

            if (manifest.materials != null)
            {
                foreach (var m in manifest.materials)
                {
                    Material mat = CreateUnityMaterial(m, manifest.textures, importedTextures, radialGlowTex, ref shaderMappedCount);
                    string matPath = $"{matAssetDir}/mat_{m.id}.mat";
                    if (AssetDatabase.LoadAssetAtPath<Material>(matPath) != null)
                        AssetDatabase.DeleteAsset(matPath);
                    AssetDatabase.CreateAsset(mat, matPath);
                    importedMaterials[m.id] = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                }
            }

            // 3. Reconstruct exact meshes & hierarchy into a root GameObject -> Prefab
            var rootGo = new GameObject($"VenueAPlus_{venue}");
            int totalVerts = 0;
            int totalTris = 0;
            int meshCount = 0;
            int instCountTotal = 0;

            if (manifest.meshes != null)
            {
                for (int mi = 0; mi < manifest.meshes.Length; mi++)
                {
                    var mr = manifest.meshes[mi];
                    if (mr.vertexCount <= 0 || mr.pos == null || mr.pos.offset < 0) continue;

                    // Resolve world matrix (Three.js column-major -> Unity Matrix4x4)
                    Matrix4x4 threeWorld = ParseThreeMatrix(mr.worldMatrix);
                    int copies = mr.isInstanced ? Math.Max(0, mr.instanceCount) : 1;
                    if (copies == 0) continue;

                    // Bake world-space RH -> LH vertex coordinates per mesh (or bake all InstancedMesh copies into 1 UInt32 mesh with instanceColor!)
                    Mesh unityMesh;
                    int vCnt, tCnt;
                    if (!mr.isInstanced)
                    {
                        unityMesh = BuildUnityMesh(mr, bin, threeWorld, out vCnt, out tCnt);
                    }
                    else
                    {
                        unityMesh = BuildBakedInstancedMesh(mr, bin, threeWorld, copies, out vCnt, out tCnt);
                    }

                    string meshPath = $"{meshAssetDir}/{mr.id}.asset";
                    if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null)
                        AssetDatabase.DeleteAsset(meshPath);
                    AssetDatabase.CreateAsset(unityMesh, meshPath);
                    var savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);

                    Material[] mats = ResolveMaterialArray(mr.materialIds, importedMaterials);
                    // If an InstancedMesh carries per-instance colors, ensure its material multiplies vertex colors
                    if (mr.isInstanced && mr.instC != null && mr.instC.length > 0 && mats.Length > 0 && mats[0] != null)
                    {
                        Shader vcSh = Resources.Load<Shader>("AiBA/Shaders/VertexColorTerrain") ?? Shader.Find("AiBA/VertexColorTerrain");
                        if (vcSh != null && mats[0].shader != vcSh)
                        {
                            var vcMat = new Material(vcSh);
                            if (mats[0].HasProperty("_MainTex") && mats[0].mainTexture != null)
                                vcMat.SetTexture("_MainTex", mats[0].mainTexture);
                            Color tint = mats[0].HasProperty("_Color") ? mats[0].color : Color.white;
                            vcMat.SetColor("_Tint", tint);
                            string vcMatPath = $"{matAssetDir}/mat_inst_{mr.id}.mat";
                            if (AssetDatabase.LoadAssetAtPath<Material>(vcMatPath) != null)
                                AssetDatabase.DeleteAsset(vcMatPath);
                            AssetDatabase.CreateAsset(vcMat, vcMatPath);
                            mats[0] = AssetDatabase.LoadAssetAtPath<Material>(vcMatPath);
                        }
                    }

                    // Skip solid fill for pure wireframe helper shells (rendered via edges/truss in Web)
                    bool isWireframeOnly = mr.materialIds != null && mr.materialIds.Length == 1 &&
                        manifest.materials != null && mr.materialIds[0] >= 0 && mr.materialIds[0] < manifest.materials.Length &&
                        manifest.materials[mr.materialIds[0]].wireframe;

                    var child = new GameObject($"{mr.id}_{SanitizeName(mr.name)}{(mr.isInstanced ? $"_Baked{copies}" : "")}");
                    child.transform.SetParent(rootGo.transform, false);
                    if (string.Equals(mr.name, "courtFloor", StringComparison.OrdinalIgnoreCase))
                        child.transform.localPosition = new Vector3(0f, 0.015f, 0f);
                    child.AddComponent<MeshFilter>().sharedMesh = savedMesh;
                    var rend = child.AddComponent<MeshRenderer>();
                    rend.sharedMaterials = mats;
                    rend.enabled = !isWireframeOnly;
                    rend.shadowCastingMode = mr.castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    rend.receiveShadows = mr.receiveShadow;

                    if (mr.isInstanced) instCountTotal += copies;
                    else meshCount++;
                    totalVerts += vCnt;
                    totalTris += tCnt;
                }
            }

            string prefabPath = $"{assetBase}/{venue}_APlus.prefab";
            PrefabUtility.SaveAsPrefabAsset(rootGo, prefabPath);
            UnityEngine.Object.DestroyImmediate(rootGo);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var report = new UnityImportReport
            {
                venue = venue,
                importedMeshes = meshCount,
                importedInstances = instCountTotal,
                importedVertices = totalVerts,
                importedTriangles = totalTris,
                importedTextures = importedTextures.Count,
                importedMaterials = importedMaterials.Count,
                shaderMaterialsMapped = shaderMappedCount,
                prefabAssetPath = prefabPath
            };
            File.WriteAllText(Path.Combine(extractDir, "unity_import_report.json"), JsonUtility.ToJson(report, true));
            Debug.Log($"[AiBA][A+] Imported {venue}: meshes={meshCount}, inst={instCountTotal}, verts={totalVerts}, tris={totalTris}, mats={importedMaterials.Count}, tex={importedTextures.Count}, shaders={shaderMappedCount} -> {prefabPath}");

            // 4. Capture 5 canonical fixed cameras in Unity for Gate 3 automated visual parity diff!
            CaptureFiveCanonicalCameras(manifest, prefabPath, Path.Combine(extractDir, "renders"));
        }

        private static void CaptureFiveCanonicalCameras(ManifestRoot manifest, string prefabPath, string rendersDir)
        {
            Directory.CreateDirectory(rendersDir);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) throw new Exception($"Failed to load prefab {prefabPath}");

            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
                UnityEditor.SceneManagement.NewSceneMode.Single);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);

            // Ensure high-resolution real-time shadows cover the entire venue (rocks, hoop, lander, court)
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            QualitySettings.shadowDistance = 120f;
            QualitySettings.shadowCascades = 4;

            // Apply exact Web background, fog, ambient & lights
            Color bg = ParseHex(manifest.audit?.background, Color.black);
            if (manifest.audit?.fog != null && !string.IsNullOrEmpty(manifest.audit.fog.type))
            {
                RenderSettings.fog = true;
                RenderSettings.fogColor = ParseHex(manifest.audit.fog.color, bg);
                if (manifest.audit.fog.type == "FogExp2")
                {
                    RenderSettings.fogMode = FogMode.ExponentialSquared;
                    RenderSettings.fogDensity = manifest.audit.fog.density;
                }
                else
                {
                    RenderSettings.fogMode = FogMode.Linear;
                    RenderSettings.fogStartDistance = manifest.audit.fog.near;
                    RenderSettings.fogEndDistance = manifest.audit.fog.far;
                }
            }
            else
            {
                RenderSettings.fog = false;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            Color ambSky = Color.black, ambEq = Color.black, ambGnd = Color.black;

            if (manifest.audit?.lights != null)
            {
                foreach (var l in manifest.audit.lights)
                {
                    Color lc = ParseHex(l.color, Color.white);
                    if (l.type == "AmbientLight")
                    {
                        ambSky += lc * Mathf.Clamp(l.intensity * 1.15f, 0.05f, 1.5f);
                        ambEq += lc * Mathf.Clamp(l.intensity * 1.05f, 0.05f, 1.5f);
                        ambGnd += lc * Mathf.Clamp(l.intensity * 0.90f, 0.05f, 1.5f);
                        continue;
                    }
                    if (l.type == "HemisphereLight")
                    {
                        Color gc = ParseHex(l.groundColor, lc * 0.55f);
                        ambSky += lc * Mathf.Clamp(l.intensity * 0.95f, 0.05f, 1.5f);
                        ambEq += Color.Lerp(lc, gc, 0.5f) * Mathf.Clamp(l.intensity * 0.80f, 0.05f, 1.5f);
                        ambGnd += gc * Mathf.Clamp(l.intensity * 0.85f, 0.05f, 1.5f);
                        continue;
                    }

                    var lgo = new GameObject($"Light_{l.name}");
                    var ul = lgo.AddComponent<Light>();
                    ul.color = lc;
                    ul.intensity = Mathf.Clamp(l.intensity * 1.15f, 0.05f, 4.5f);
                    ul.shadows = l.castShadow ? (manifest.venue == "lunarCrater" ? LightShadows.Hard : LightShadows.Soft) : LightShadows.None;
                    ul.shadowStrength = manifest.venue == "lunarCrater" ? 0.85f : 0.72f;
                    ul.shadowBias = 0.03f;
                    ul.shadowNormalBias = 0.25f;

                    Vector3 lpos = l.position != null && l.position.Length == 3
                        ? new Vector3(-l.position[0], l.position[1], l.position[2])
                        : new Vector3(0f, 12f, 0f);
                    lgo.transform.position = lpos;

                    if (l.type == "DirectionalLight")
                    {
                        ul.type = LightType.Directional;
                        Vector3 ltgt = l.target != null && l.target.Length == 3
                            ? new Vector3(-l.target[0], l.target[1], l.target[2])
                            : Vector3.zero;
                        lgo.transform.LookAt(ltgt);
                    }
                    else if (l.type == "SpotLight")
                    {
                        ul.type = LightType.Spot;
                        ul.intensity = Mathf.Clamp(l.intensity * 4.5f, 0.5f, 8.0f);
                        ul.range = l.distance > 0 ? l.distance : 50f;
                        ul.spotAngle = Mathf.Clamp(l.angle * Mathf.Rad2Deg * 2f, 20f, 120f);
                        Vector3 ltgt = l.target != null && l.target.Length == 3
                            ? new Vector3(-l.target[0], l.target[1], l.target[2])
                            : Vector3.zero;
                        lgo.transform.LookAt(ltgt);
                    }
                    else
                    {
                        ul.type = LightType.Point;
                        ul.range = l.distance > 0 ? l.distance : 18f;
                    }
                }
            }
            RenderSettings.ambientSkyColor = ambSky.maxColorComponent > 0.01f ? ambSky : new Color(0.28f, 0.30f, 0.34f);
            RenderSettings.ambientEquatorColor = ambEq.maxColorComponent > 0.01f ? ambEq : new Color(0.22f, 0.24f, 0.28f);
            RenderSettings.ambientGroundColor = ambGnd.maxColorComponent > 0.01f ? ambGnd : new Color(0.16f, 0.18f, 0.22f);

            if (manifest.venue == "theater90s" || manifest.venue == "indoor")
            {
                // Soft localized courtside warm spillover point lights for VIP front rows & baseline mascots (without overexposing the maple floor!)
                Vector3[] vipLightPos =
                {
                    new Vector3(-10.2f, 2.6f, -4.5f), new Vector3(10.2f, 2.6f, -4.5f),
                    new Vector3(-5.8f, 2.2f, -10.0f), new Vector3(5.8f, 2.2f, -10.0f)
                };
                for (int vi = 0; vi < vipLightPos.Length; vi++)
                {
                    var vlGo = new GameObject($"Light_CourtsideVipWarm_{vi}");
                    var vl = vlGo.AddComponent<Light>();
                    vl.type = LightType.Point;
                    vl.color = new Color(1.0f, 0.88f, 0.70f);
                    vl.intensity = 1.45f;
                    vl.range = 10.5f;
                    vl.shadows = LightShadows.None;
                    vlGo.transform.position = vipLightPos[vi];
                }
            }

            var camGo = new GameObject("APlusVerifyCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bg;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 800f;
            cam.allowHDR = true;
            var grade = camGo.AddComponent<AiBAFilmicGrade>();
            grade.exposure = 0.68f;
            grade.saturation = 0.92f;
            grade.vignette = 0.08f;

            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            cam.targetTexture = rt;

            if (manifest.cameras != null)
            {
                foreach (var c in manifest.cameras)
                {
                    cam.fieldOfView = c.fov;
                    // Mirror X to match Unity left-handed scene mirror
                    Vector3 pos = new Vector3(-c.pos[0], c.pos[1], c.pos[2]);
                    Vector3 look = new Vector3(-c.lookAt[0], c.lookAt[1], c.lookAt[2]);
                    cam.transform.position = pos;
                    cam.transform.LookAt(look, Vector3.up);
                    cam.Render();

                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    tex.Apply();
                    RenderTexture.active = null;

                    string outPng = Path.Combine(rendersDir, $"unity_{c.id}.png");
                    File.WriteAllBytes(outPng, tex.EncodeToPNG());
                    Debug.Log($"[AiBA][A+] Captured Unity verification render: {outPng}");
                }
            }

            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(instance);
            UnityEngine.Object.DestroyImmediate(camGo);
        }

        private static Color ThreeLinearToUnityColor(float r, float g, float b, float a)
        {
            // Three.js r187 stores Material.color & vertex colors in Linear space; convert to sRGB when Unity uses Gamma color space
            if (QualitySettings.activeColorSpace == ColorSpace.Gamma)
                return new Color(Mathf.LinearToGammaSpace(r), Mathf.LinearToGammaSpace(g), Mathf.LinearToGammaSpace(b), a);
            return new Color(r, g, b, a);
        }

        private static Material CreateUnityMaterial(
            MatRec m,
            TexRec[] allTexRecs,
            Dictionary<int, Texture2D> textures,
            Texture2D radialGlowTex,
            ref int shaderMappedCount)
        {
            Color albedo = m.color != null && m.color.Length == 3
                ? ThreeLinearToUnityColor(m.color[0], m.color[1], m.color[2], Mathf.Clamp01(m.opacity))
                : new Color(1f, 1f, 1f, Mathf.Clamp01(m.opacity));

            // Specialized ShaderMaterial mapping (no silent drop!)
            if (m.isShaderMaterial)
            {
                shaderMappedCount++;
                string owner = (m.shaderOwner ?? string.Empty).ToLowerInvariant();
                if (owner.Contains("lunarearth"))
                {
                    Shader earthSh = Resources.Load<Shader>("AiBA/Shaders/LunarEarth") ?? Shader.Find("AiBA/LunarEarth") ?? Shader.Find("Unlit/Texture");
                    var em = new Material(earthSh);
                    if (m.map >= 0 && textures.TryGetValue(m.map, out var et))
                    {
                        if (em.HasProperty("_MainTex")) em.SetTexture("_MainTex", et);
                    }
                    return em;
                }
                if (owner.Contains("haze") || owner.Contains("veil") || owner.Contains("smoke") || (m.side == 1 && m.blending == 1))
                {
                    Shader hazeSh = Resources.Load<Shader>("AiBA/Shaders/TheaterHazeVeil") ?? Shader.Find("AiBA/TheaterHazeVeil");
                    if (hazeSh != null)
                    {
                        var hm = new Material(hazeSh);
                        if (hm.HasProperty("_Opacity")) hm.SetFloat("_Opacity", 0.52f);
                        return hm;
                    }
                }
                if (owner.Contains("beam") || owner.Contains("cone") || owner.Contains("spot") || (m.side == 0 && m.blending == 2 && !owner.Contains("corona")))
                {
                    Shader beamSh = Resources.Load<Shader>("AiBA/Shaders/ArenaVolumetricBeam") ?? Shader.Find("AiBA/ArenaVolumetricBeam");
                    if (beamSh != null)
                    {
                        var bm = new Material(beamSh);
                        if (bm.HasProperty("_Strength")) bm.SetFloat("_Strength", 0.085f);
                        return bm;
                    }
                }
                if (owner.Contains("corona") || owner.Contains("glow") || m.blending == 2)
                {
                    Shader addSh = Resources.Load<Shader>("AiBA/Shaders/AiBAAdditiveGlow") ?? Shader.Find("AiBA/AdditiveGlow");
                    var am = new Material(addSh);
                    if (am.HasProperty("_MainTex")) am.SetTexture("_MainTex", radialGlowTex);
                    // Tight crisp solar corona vs ultra-subtle translucent dust shafts (never wash out gantry/derrick!)
                    Color gc = owner.Contains("corona")
                        ? new Color(1.0f, 0.96f, 0.90f, 0.92f)
                        : (owner.Contains("horizon") ? new Color(0.16f, 0.30f, 0.56f, 0.12f) : new Color(0.32f, 0.48f, 0.78f, 0.06f));
                    am.color = gc;
                    if (am.HasProperty("_Color")) am.SetColor("_Color", gc);
                    return am;
                }
            }

            bool isBasic = m.type == "MeshBasicMaterial";
            Shader sh;
            if (m.vertexColors)
            {
                sh = Resources.Load<Shader>("AiBA/Shaders/VertexColorTerrain") ?? Shader.Find("Standard");
            }
            else if (isBasic)
            {
                if (m.blending == 2)
                    sh = Resources.Load<Shader>("AiBA/Shaders/AiBAAdditiveGlow") ?? Shader.Find("AiBA/AdditiveGlow");
                else if (m.transparent || m.opacity < 0.99f)
                    sh = Resources.Load<Shader>("AiBA/Shaders/AiBAUnlitColorTransparent") ?? Shader.Find("AiBA/UnlitColorTransparent");
                else if (!m.fog && m.map >= 0)
                    sh = Resources.Load<Shader>("AiBA/Shaders/FogExemptUnlit") ?? Shader.Find("AiBA/FogExemptUnlit") ?? Shader.Find("Unlit/Texture");
                else if (m.map >= 0)
                    sh = Shader.Find("Unlit/Texture") ?? Shader.Find("Standard");
                else
                    sh = Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            }
            else
            {
                sh = Shader.Find("Standard");
            }

            var mat = new Material(sh);
            if (sh.name == "AiBA/FogExemptUnlit")
                albedo = new Color(albedo.r * 0.78f, albedo.g * 0.78f, albedo.b * 0.78f, albedo.a);
            mat.color = albedo;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", albedo);

            if (m.map >= 0 && textures.TryGetValue(m.map, out var mainTex))
            {
                mat.mainTexture = mainTex;
                if (allTexRecs != null && m.map < allTexRecs.Length && allTexRecs[m.map].repeat != null && allTexRecs[m.map].repeat.Length == 2)
                    mat.mainTextureScale = new Vector2(allTexRecs[m.map].repeat[0], allTexRecs[m.map].repeat[1]);
            }
            if (m.bumpMap >= 0 && textures.TryGetValue(m.bumpMap, out var bumpTex) && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", bumpTex);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", Mathf.Clamp(m.bumpScale, 0.15f, 1.5f));
            }
            if (m.overlayMap >= 0 && textures.TryGetValue(m.overlayMap, out var ovTex) && mat.HasProperty("_OverlayTex") && m.overlayBounds != null && m.overlayBounds.Length == 4)
            {
                ovTex.wrapMode = TextureWrapMode.Clamp;
                mat.SetTexture("_OverlayTex", ovTex);
                mat.SetVector("_OverlayBounds", new Vector4(m.overlayBounds[0], m.overlayBounds[1], m.overlayBounds[2], m.overlayBounds[3]));
                mat.SetFloat("_HasOverlay", 1f);
            }

            if (sh.name == "Standard")
            {
                mat.SetFloat("_Metallic", Mathf.Clamp01(m.metalness));
                mat.SetFloat("_Glossiness", Mathf.Clamp01(1f - m.roughness));

                if (m.emissive != null && m.emissive.Length == 3 && (m.emissive[0] > 0.001f || m.emissive[1] > 0.001f || m.emissive[2] > 0.001f || m.emissiveMap >= 0))
                {
                    mat.EnableKeyword("_EMISSION");
                    Color emCol = new Color(m.emissive[0], m.emissive[1], m.emissive[2]) * Mathf.Max(0.1f, m.emissiveIntensity);
                    mat.SetColor("_EmissionColor", emCol);
                    if (m.emissiveMap >= 0 && textures.TryGetValue(m.emissiveMap, out var emTex))
                        mat.SetTexture("_EmissionMap", emTex);
                }

                if (m.alphaTest > 0.01f)
                {
                    mat.SetFloat("_Mode", 1f);
                    mat.SetFloat("_Cutoff", m.alphaTest);
                    mat.EnableKeyword("_ALPHATEST_ON");
                    mat.renderQueue = 2450;
                }
                else if (m.transparent || m.opacity < 0.99f)
                {
                    mat.SetFloat("_Mode", 2f);
                    mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite", m.depthWrite ? 1 : 0);
                    mat.DisableKeyword("_ALPHATEST_ON");
                    mat.EnableKeyword("_ALPHABLEND_ON");
                    mat.renderQueue = 3000;
                }
            }

            return mat;
        }

        private static Mesh BuildUnityMesh(MeshRec mr, byte[] bin, Matrix4x4 threeWorld, out int outVerts, out int outTris)
        {
            float[] posF = ReadFloatArray(bin, mr.pos);
            float[] normF = ReadFloatArray(bin, mr.norm);
            float[] uvF = ReadFloatArray(bin, mr.uv);
            float[] colF = ReadFloatArray(bin, mr.col);
            int[] idxI = ReadUInt32AsIntArray(bin, mr.idx);

            int vCount = mr.vertexCount;
            var verts = new Vector3[vCount];
            var norms = normF != null ? new Vector3[vCount] : null;
            var uvs = uvF != null ? new Vector2[vCount] : null;
            var cols = colF != null ? new Color[vCount] : null;

            bool bakeWorld = threeWorld != Matrix4x4.identity;
            Matrix4x4 normMat = bakeWorld ? threeWorld.inverse.transpose : Matrix4x4.identity;

            for (int i = 0; i < vCount; i++)
            {
                Vector3 p = new Vector3(posF[i * 3], posF[i * 3 + 1], posF[i * 3 + 2]);
                if (bakeWorld) p = threeWorld.MultiplyPoint3x4(p);
                // Three.js RH -> Unity LH: mirror X axis
                verts[i] = new Vector3(-p.x, p.y, p.z);

                if (norms != null)
                {
                    Vector3 n = new Vector3(normF[i * 3], normF[i * 3 + 1], normF[i * 3 + 2]);
                    if (bakeWorld) n = normMat.MultiplyVector(n);
                    n = new Vector3(-n.x, n.y, n.z);
                    norms[i] = n.sqrMagnitude > 1e-6f ? n.normalized : Vector3.up;
                }
                if (uvs != null) uvs[i] = new Vector2(uvF[i * 2], uvF[i * 2 + 1]);
                if (cols != null) cols[i] = ThreeLinearToUnityColor(colF[i * 3], colF[i * 3 + 1], colF[i * 3 + 2], 1f);
            }

            int[] tris;
            if (idxI != null && idxI.Length >= 3)
            {
                int tc = (idxI.Length / 3) * 3;
                tris = new int[tc];
                for (int i = 0; i < tc; i += 3)
                {
                    // Reverse triangle winding because X was mirrored
                    tris[i] = idxI[i];
                    tris[i + 1] = idxI[i + 2];
                    tris[i + 2] = idxI[i + 1];
                }
            }
            else
            {
                int tc = (vCount / 3) * 3;
                tris = new int[tc];
                for (int i = 0; i < tc; i += 3)
                {
                    tris[i] = i;
                    tris[i + 1] = i + 2;
                    tris[i + 2] = i + 1;
                }
            }

            var mesh = new Mesh
            {
                name = mr.id,
                indexFormat = vCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.vertices = verts;
            if (norms != null) mesh.normals = norms;
            if (uvs != null) mesh.uv = uvs;
            if (cols != null) mesh.colors = cols;

            if (mr.groups != null && mr.groups.Length > 1 && mr.materialIds != null && mr.materialIds.Length > 1)
            {
                mesh.subMeshCount = mr.groups.Length;
                for (int g = 0; g < mr.groups.Length; g++)
                {
                    int start = Math.Clamp(mr.groups[g].start, 0, tris.Length);
                    int count = Math.Clamp(mr.groups[g].count, 0, tris.Length - start);
                    count = (count / 3) * 3;
                    var sub = new int[count];
                    Array.Copy(tris, start, sub, 0, count);
                    mesh.SetTriangles(sub, g);
                }
            }
            else
            {
                mesh.triangles = tris;
            }

            if (norms == null) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            outVerts = vCount;
            outTris = tris.Length / 3;
            return mesh;
        }

        private static Mesh BuildBakedInstancedMesh(MeshRec mr, byte[] bin, Matrix4x4 threeWorld, int copies, out int outVerts, out int outTris)
        {
            float[] posF = ReadFloatArray(bin, mr.pos);
            float[] normF = ReadFloatArray(bin, mr.norm);
            float[] uvF = ReadFloatArray(bin, mr.uv);
            float[] colF = ReadFloatArray(bin, mr.col);
            int[] idxI = ReadUInt32AsIntArray(bin, mr.idx);
            float[] instFloats = ReadFloatArray(bin, mr.instM);
            float[] instColors = ReadFloatArray(bin, mr.instC);

            int baseV = mr.vertexCount;
            int totalV = baseV * copies;
            int baseIdxLen = (idxI != null && idxI.Length >= 3) ? (idxI.Length / 3) * 3 : (baseV / 3) * 3;
            int totalIdxLen = baseIdxLen * copies;

            var verts = new Vector3[totalV];
            var norms = normF != null ? new Vector3[totalV] : null;
            var uvs = uvF != null ? new Vector2[totalV] : null;
            bool hasColors = colF != null || instColors != null;
            var cols = hasColors ? new Color[totalV] : null;
            var tris = new int[totalIdxLen];

            for (int k = 0; k < copies; k++)
            {
                var instM = new Matrix4x4();
                int mo = k * 16;
                for (int e = 0; e < 16; e++) instM[e] = instFloats[mo + e];
                Matrix4x4 combined = threeWorld * instM;
                Matrix4x4 normMat = combined.inverse.transpose;

                Color instCol = Color.white;
                if (instColors != null && k * 3 + 2 < instColors.Length)
                    instCol = ThreeLinearToUnityColor(instColors[k * 3], instColors[k * 3 + 1], instColors[k * 3 + 2], 1f);

                int vOff = k * baseV;
                for (int i = 0; i < baseV; i++)
                {
                    Vector3 p = combined.MultiplyPoint3x4(new Vector3(posF[i * 3], posF[i * 3 + 1], posF[i * 3 + 2]));
                    verts[vOff + i] = new Vector3(-p.x, p.y, p.z);
                    if (norms != null)
                    {
                        Vector3 n = normMat.MultiplyVector(new Vector3(normF[i * 3], normF[i * 3 + 1], normF[i * 3 + 2]));
                        n = new Vector3(-n.x, n.y, n.z);
                        norms[vOff + i] = n.sqrMagnitude > 1e-6f ? n.normalized : Vector3.up;
                    }
                    if (uvs != null) uvs[vOff + i] = new Vector2(uvF[i * 2], uvF[i * 2 + 1]);
                    if (cols != null)
                    {
                        Color vc = colF != null ? ThreeLinearToUnityColor(colF[i * 3], colF[i * 3 + 1], colF[i * 3 + 2], 1f) : Color.white;
                        cols[vOff + i] = vc * instCol;
                    }
                }

                int tOff = k * baseIdxLen;
                if (idxI != null && idxI.Length >= 3)
                {
                    for (int i = 0; i < baseIdxLen; i += 3)
                    {
                        tris[tOff + i] = vOff + idxI[i];
                        tris[tOff + i + 1] = vOff + idxI[i + 2];
                        tris[tOff + i + 2] = vOff + idxI[i + 1];
                    }
                }
                else
                {
                    for (int i = 0; i < baseIdxLen; i += 3)
                    {
                        tris[tOff + i] = vOff + i;
                        tris[tOff + i + 1] = vOff + i + 2;
                        tris[tOff + i + 2] = vOff + i + 1;
                    }
                }
            }

            var mesh = new Mesh
            {
                name = mr.id,
                indexFormat = totalV > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.vertices = verts;
            if (norms != null) mesh.normals = norms;
            if (uvs != null) mesh.uv = uvs;
            if (cols != null) mesh.colors = cols;
            mesh.triangles = tris;
            if (norms == null) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            outVerts = totalV;
            outTris = totalIdxLen / 3;
            return mesh;
        }

        private static Texture2D CreateRadialGlowTexture(string assetBase)
        {
            string path = $"{assetBase}/Textures/aplus_radial_glow.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            float c = (S - 1) * 0.5f;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    // Tight bright solar core + subtle soft outer corona (matches Web lunarSolarCorona)
                    float core = Mathf.Pow(Mathf.Clamp01(1f - r * 2.2f), 3.6f);
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - r), 5.5f) * 0.28f;
                    float a = Mathf.Clamp01(core + halo);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            tex.Apply();
            string full = Path.Combine(Application.dataPath, path.Substring("Assets/".Length));
            File.WriteAllBytes(full, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material[] ResolveMaterialArray(int[] ids, Dictionary<int, Material> map)
        {
            if (ids == null || ids.Length == 0) return Array.Empty<Material>();
            var arr = new Material[ids.Length];
            for (int i = 0; i < ids.Length; i++)
                map.TryGetValue(ids[i], out arr[i]);
            return arr;
        }

        private static float[] ReadFloatArray(byte[] bin, BinSlice slice)
        {
            if (slice == null || slice.offset < 0 || slice.length <= 0) return null;
            int count = slice.length / 4;
            var arr = new float[count];
            Buffer.BlockCopy(bin, slice.offset, arr, 0, count * 4);
            return arr;
        }

        private static int[] ReadUInt32AsIntArray(byte[] bin, BinSlice slice)
        {
            if (slice == null || slice.offset < 0 || slice.length <= 0) return null;
            int count = slice.length / 4;
            var arr = new int[count];
            Buffer.BlockCopy(bin, slice.offset, arr, 0, count * 4);
            return arr;
        }

        private static Matrix4x4 ParseThreeMatrix(float[] e)
        {
            if (e == null || e.Length != 16) return Matrix4x4.identity;
            var m = new Matrix4x4();
            for (int i = 0; i < 16; i++) m[i] = e[i];
            return m;
        }

        private static Matrix4x4 ConvertThreeMatrixToUnityLH(Matrix4x4 threeM)
        {
            Matrix4x4 flipX = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));
            return flipX * threeM * flipX;
        }

        private static void DecomposeMatrix(Matrix4x4 m, out Vector3 pos, out Quaternion rot, out Vector3 scale)
        {
            pos = m.GetColumn(3);
            Vector3 sx = m.GetColumn(0);
            Vector3 sy = m.GetColumn(1);
            Vector3 sz = m.GetColumn(2);
            scale = new Vector3(sx.magnitude, sy.magnitude, sz.magnitude);
            if (scale.x > 1e-5f) sx /= scale.x;
            if (scale.y > 1e-5f) sy /= scale.y;
            if (scale.z > 1e-5f) sz /= scale.z;
            rot = Quaternion.LookRotation(sz, sy);
        }

        private static Color ParseHex(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : fallback;
        }

        private static string SanitizeName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "Mesh";
            return raw.Replace('/', '_').Replace('\\', '_').Replace(':', '_');
        }

        private static void EnsureAssetFolder(string assetPath)
        {
            string[] parts = assetPath.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{cur}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
