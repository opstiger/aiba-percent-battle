using System.Collections.Generic;
using UnityEngine;

namespace AiBA.Presentation
{
    public enum VenuePresetKind
    {
        Indoor = 0,
        Theater90s = 1,
        MedCliff = 2,
        TokyoRooftop = 3
    }

    /// <summary>
    /// UNI-06 Wave-1 venue preset manager supporting Indoor, Theater 90s, LA Coastal Cliff,
    /// and Tokyo Rooftop Night in TrainingGym, strictly following docs/AESTHETICS_AND_CRAFT_GUIDE.md
    /// (continuous atmospheric fog, multi-tier silhouettes, clean backboard negative space, clean disposal).
    /// </summary>
    public sealed class VenuePresetManager : MonoBehaviour
    {
        private readonly List<GameObject> indoorShellObjects = new List<GameObject>();
        private readonly List<Material> venueMaterials = new List<Material>();
        private readonly List<Texture2D> venueTextures = new List<Texture2D>();
        private readonly List<Mesh> venueMeshes = new List<Mesh>();
        private GameObject customVenueRoot;
        private IndoorArenaAtmosphere indoorArena;
        private Camera mainCam;
        private bool shellCached;

        public VenuePresetKind ActiveVenue { get; private set; } = VenuePresetKind.Indoor;

        public string ActiveVenueLabel => ActiveVenue switch
        {
            VenuePresetKind.Theater90s => "Theater 90s",
            VenuePresetKind.MedCliff => "LA Coastal Cliff",
            VenuePresetKind.TokyoRooftop => "Tokyo Night",
            _ => "Indoor Arena"
        };

        private void Awake()
        {
            CacheIndoorShell();
        }

        private void OnDestroy()
        {
            ClearCustomVenue();
        }

        public void CycleVenue()
        {
            ApplyVenue((VenuePresetKind)(((int)ActiveVenue + 1) % 4));
        }

        public void ApplyVenue(VenuePresetKind preset)
        {
            CacheIndoorShell();
            ActiveVenue = preset;
            ClearCustomVenue();

            bool isIndoor = preset == VenuePresetKind.Indoor || preset == VenuePresetKind.Theater90s;
            SetIndoorShellActive(false); // 1:1 curved stadium bowl & outdoor venues replace the small demo walls

            if (indoorArena == null) indoorArena = FindFirstObjectByType<IndoorArenaAtmosphere>();
            if (indoorArena != null)
            {
                indoorArena.BuildIfNeeded();
                var arenaRoot = indoorArena.transform.Find("IndoorArenaAtmosphereRoot");
                if (arenaRoot != null) arenaRoot.gameObject.SetActive(isIndoor);
                var refl = indoorArena.GetComponent<PlanarFloorReflection>();
                if (refl != null && !isIndoor) refl.SetEnabled(false, 0f);
            }

            if (mainCam == null) mainCam = Camera.main;
            if (mainCam != null) mainCam.farClipPlane = isIndoor ? 160f : 520f;

            // Restore default key light orientation & shadows before applying preset
            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null)
            {
                var kl = keyGo.GetComponent<Light>();
                if (kl != null)
                {
                    kl.transform.rotation = Quaternion.Euler(52f, -22f, 0f);
                    kl.shadows = LightShadows.None;
                }
            }

            switch (preset)
            {
                case VenuePresetKind.Indoor:
                    indoorArena?.SetTheaterMode(false);
                    break;
                case VenuePresetKind.Theater90s:
                    indoorArena?.SetTheaterMode(true);
                    break;
                case VenuePresetKind.MedCliff:
                    BuildMedCliffVenue();
                    break;
                case VenuePresetKind.TokyoRooftop:
                    BuildTokyoRooftopVenue();
                    break;
            }
        }

        private void ApplyIndoorAtmosphere()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.11f, 0.14f, 0.20f);
            RenderSettings.fogStartDistance = 5.5f;
            RenderSettings.fogEndDistance = 38f;
            RenderSettings.ambientLight = new Color(0.32f, 0.35f, 0.42f);
            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = new Color(0.10f, 0.13f, 0.19f);
            }
        }

        private void ApplyTheater90sAtmosphere()
        {
            // Craft Guide §5.1: dark theater stands + stage spotlight + continuous cool blue-gray smoke
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.08f, 0.11f, 0.16f);
            RenderSettings.fogStartDistance = 4.2f;
            RenderSettings.fogEndDistance = 27f;
            RenderSettings.ambientLight = new Color(0.20f, 0.22f, 0.28f);
            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = new Color(0.06f, 0.08f, 0.13f);
            }

            customVenueRoot = new GameObject("Venue_Theater90s");
            customVenueRoot.transform.SetParent(transform, false);

            // Warm broadcast hero spotlight overhead (no shadows for 60fps mobile budget)
            var spotGo = new GameObject("TheaterWarmStageSpot");
            spotGo.transform.SetParent(customVenueRoot.transform, false);
            spotGo.transform.position = new Vector3(0f, 8.6f, -3.2f);
            spotGo.transform.rotation = Quaternion.Euler(80f, 0f, 0f);
            var spot = spotGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = new Color(1.0f, 0.86f, 0.64f);
            spot.intensity = 4.8f;
            spot.range = 24f;
            spot.spotAngle = 68f;
            spot.shadows = LightShadows.None;

            // Suspended retro warm tungsten lightboxes flanking upper stage
            Material tungstenMat = MakeEmissiveMat(new Color(1.0f, 0.88f, 0.66f), new Color(1.0f, 0.80f, 0.48f) * 1.6f);
            Material darkFrame = MakeMat(new Color(0.10f, 0.11f, 0.14f), 0.6f, 0.4f);
            for (int i = -2; i <= 2; i++)
            {
                if (i == 0) continue;
                float x = i * 3.2f;
                CreateBox(customVenueRoot.transform, $"RetroLampFrame_{i}", new Vector3(x, 6.7f, -6.5f), new Vector3(1.15f, 0.22f, 0.42f), darkFrame);
                CreateBox(customVenueRoot.transform, $"RetroLampGlow_{i}", new Vector3(x, 6.57f, -6.5f), new Vector3(0.95f, 0.06f, 0.30f), tungstenMat);
            }
        }

        private void BuildMedCliffVenue()
        {
            // Exact code-level 1:1 port of frozen web v2.49.16:
            // src/rendering/environments.js lines 1109-1126 + src/rendering/world-places.js med(s, b)
            const float CliffZ = -14.2f;
            Vector3 sunDir = new Vector3(-8f, 19f, -40f).normalized; // X negated for Unity left-handed -Z camera

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HexColor(0xb8cad7);
            RenderSettings.fogStartDistance = 12f;
            RenderSettings.fogEndDistance = 440f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = HexColor(0x8bc0e0) * 0.44f;
            RenderSettings.ambientEquatorColor = HexColor(0xdce8f2) * 0.30f;
            RenderSettings.ambientGroundColor = HexColor(0x565c60) * 0.44f;

            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = HexColor(0x266cad);
                mainCam.farClipPlane = 520f;
            }

            // Backlit afternoon sun over Pacific (+right in web -> -X in Unity) casting diagonal court shadows
            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null)
            {
                var sun = keyGo.GetComponent<Light>();
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.LookRotation(-sunDir, Vector3.up);
                    sun.color = HexColor(0xfff4e2);
                    sun.intensity = 1.42f;
                    sun.shadows = LightShadows.Soft;
                    sun.shadowStrength = 0.52f;
                }
            }
            var fillGo = GameObject.Find("ArenaCoolFillLight");
            if (fillGo != null)
            {
                var fill = fillGo.GetComponent<Light>();
                if (fill != null)
                {
                    fill.color = HexColor(0x8bc0e0);
                    fill.intensity = 0.16f;
                }
            }

            // Apply weathered Angels Gate Park LA asphalt court texture to MapleCourtFloor & GymApronFloor
            Texture2D asphaltTex = CourtTextureGenerator.GenerateMedCliffAsphaltTexture();
            venueTextures.Add(asphaltTex);
            Material asphaltMat = MakeMat(Color.white, 0f, 0.08f);
            if (asphaltMat.HasProperty("_BaseMap")) asphaltMat.SetTexture("_BaseMap", asphaltTex);
            if (asphaltMat.HasProperty("_MainTex")) asphaltMat.SetTexture("_MainTex", asphaltTex);
            var floor = GameObject.Find("MapleCourtFloor");
            if (floor != null)
            {
                var r = floor.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = asphaltMat; r.receiveShadows = true; }
            }
            var apron = GameObject.Find("GymApronFloor");
            if (apron != null)
            {
                Material apronAsphalt = MakeMat(HexColor(0x57585b), 0f, 0.06f);
                var r = apron.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = apronAsphalt; r.receiveShadows = true; }
            }

            customVenueRoot = new GameObject("Venue_MedCliff_1To1");
            customVenueRoot.transform.SetParent(transform, false);

            // 1) California Cobalt Sky Dome + high-altitude cirrus veil (MedCliffSky.shader)
            Shader skyShader = Resources.Load<Shader>("AiBA/Shaders/MedCliffSky") ?? Shader.Find("AiBA/MedCliffSky");
            if (skyShader != null)
            {
                var skyMat = new Material(skyShader);
                skyMat.SetVector("_SunDir", new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
                venueMaterials.Add(skyMat);
                var skyGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                skyGo.name = "MedCliffSkyDome";
                skyGo.transform.SetParent(customVenueRoot.transform, false);
                skyGo.transform.position = Vector3.zero;
                skyGo.transform.localScale = Vector3.one * 420f;
                DestroyCollider(skyGo);
                var mr = skyGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = skyMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // 2) Silk-Swell Pacific Ocean with seamless Marine Layer fusion (MedCliffOcean.shader)
            Shader seaShader = Resources.Load<Shader>("AiBA/Shaders/MedCliffOcean") ?? Shader.Find("AiBA/MedCliffOcean");
            if (seaShader != null)
            {
                var seaMat = new Material(seaShader);
                seaMat.SetVector("_SunDir", new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
                venueMaterials.Add(seaMat);
                var seaGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                seaGo.name = "PacificOcean1To1";
                seaGo.transform.SetParent(customVenueRoot.transform, false);
                seaGo.transform.position = new Vector3(0f, -4.4f, CliffZ - 225f);
                seaGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                seaGo.transform.localScale = new Vector3(960f, 460f, 1f);
                DestroyCollider(seaGo);
                var mr = seaGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = seaMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // 3) Undulating California Coastal Grass Berm (exact bermHeight math) + Weathered Concrete Curb
            Texture2D grassTex = CourtTextureGenerator.GenerateCoastalGrassTexture();
            venueTextures.Add(grassTex);
            Shader terrainShader = Resources.Load<Shader>("AiBA/Shaders/VertexColorTerrain") ?? Shader.Find("AiBA/VertexColorTerrain");
            Material bermMat = terrainShader != null ? new Material(terrainShader) : MakeMat(new Color(0.32f, 0.43f, 0.16f), 0f, 0.08f);
            if (terrainShader != null)
            {
                bermMat.SetTexture("_MainTex", grassTex);
                bermMat.SetTextureScale("_MainTex", new Vector2(22f, 5f));
                venueMaterials.Add(bermMat);
            }

            Mesh bermMesh = BuildMedCliffBermMesh();
            venueMeshes.Add(bermMesh);
            var bermGo = new GameObject("LaCoastalGrassBerm");
            bermGo.transform.SetParent(customVenueRoot.transform, false);
            bermGo.transform.position = new Vector3(0f, 0.02f, CliffZ + 1.6f);
            bermGo.AddComponent<MeshFilter>().sharedMesh = bermMesh;
            var bermMr = bermGo.AddComponent<MeshRenderer>();
            bermMr.sharedMaterial = bermMat;
            bermMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Weathered concrete court curb (#8a8f95)
            Material curbMat = MakeMat(HexColor(0x8a8f95), 0.02f, 0.16f);
            CreateBox(customVenueRoot.transform, "CourtConcreteCurb", new Vector3(0f, 0.02f, CliffZ + 1.75f), new Vector3(38f, 0.08f, 0.28f), curbMat);

            // 4) Low coastal grass tufts along berm edge (matching web_medcliff.png)
            Material bladeMat = MakeMat(HexColor(0x445e22), 0f, 0.08f);
            int seed = 1996;
            for (int i = 0; i < 160; i++)
            {
                seed = (seed * 1103515245 + 12345) & 0x7fffffff;
                float r1 = (seed % 10000) / 10000f;
                seed = (seed * 1103515245 + 12345) & 0x7fffffff;
                float r2 = (seed % 10000) / 10000f;
                float gx = (r1 - 0.5f) * 44f;
                float gz = -0.35f - Mathf.Pow(r2, 1.35f) * 4.8f;
                float gy = MedBermHeight(gx, gz) + 0.08f;
                CreateBox(customVenueRoot.transform, $"Tuft_{i}", new Vector3(gx, gy - 0.02f, CliffZ + 1.6f + gz),
                    new Vector3(0.025f, 0.11f + (i % 4) * 0.03f, 0.025f), bladeMat);
            }

            // 5) 2 Backlit Ocean-Gazing Silhouettes on the grass berm (world-places.js:2127-2134, X negated)
            var sitters = new (float x, float z, int hex)[] { (-4.2f, CliffZ - 0.2f, 0x181e25), (-5.4f, CliffZ - 0.3f, 0x1f262e) };
            for (int i = 0; i < sitters.Length; i++)
            {
                var st = sitters[i];
                Material sMat = MakeMat(HexColor(st.hex), 0f, 0.10f);
                CreateBox(customVenueRoot.transform, $"SitterTorso_{i}", new Vector3(st.x, 0.36f, st.z), new Vector3(0.36f, 0.48f, 0.24f), sMat);
                var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                head.name = $"SitterHead_{i}";
                head.transform.SetParent(customVenueRoot.transform, false);
                head.transform.position = new Vector3(st.x, 0.72f, st.z);
                head.transform.localScale = new Vector3(0.28f, 0.30f, 0.28f);
                DestroyCollider(head);
                head.GetComponent<Renderer>().sharedMaterial = sMat;
            }

            // 6) Scattered low coastal shrubs (zero obstruction behind backboard!)
            Material shrubDark = MakeMat(HexColor(0x3a5220), 0f, 0.08f);
            Material shrubMid = MakeMat(HexColor(0x4b6629), 0f, 0.08f);
            var shrubs = new (float x, float z, float s)[]
            {
                (12.5f, CliffZ - 1.4f, 0.95f), (-8.8f, CliffZ - 1.2f, 0.82f),
                (-13.5f, CliffZ - 1.8f, 1.05f), (20.5f, CliffZ - 2.4f, 1.2f)
            };
            for (int i = 0; i < shrubs.Length; i++)
            {
                var sh = shrubs[i];
                for (int k = 0; k < 3; k++)
                {
                    var bush = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    bush.name = $"CoastalShrub_{i}_{k}";
                    bush.transform.SetParent(customVenueRoot.transform, false);
                    bush.transform.position = new Vector3(sh.x + (k - 1) * 0.42f * sh.s, 0.32f * sh.s, sh.z + (k % 2) * 0.25f);
                    bush.transform.localScale = new Vector3(1.1f * sh.s, 0.78f * sh.s, 0.95f * sh.s);
                    DestroyCollider(bush);
                    var mr = bush.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = k % 2 == 0 ? shrubDark : shrubMid;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            // 7) San Pedro Flanking Hills + Korean Friendship Bell Pavilion on left hill (world-places.js:2176-2214)
            BuildSanPedroHill("SanPedroLeftHill", 36f, 6f, 48f, 54f, 1f, 6.8f, bermMat);
            BuildSanPedroHill("SanPedroRightHill", -36f, 8f, 48f, 58f, -1f, 7.8f, bermMat);
            BuildKoreanFriendshipBell(new Vector3(33f, 4.2f, -8f));
        }

        private static float MedBermHeight(float x, float lz)
        {
            float d = Mathf.Max(0f, -lz);
            float slope = d < 5.2f ? (Mathf.Sin(d / 5.2f * Mathf.PI) * 0.26f - d * 0.03f) : (-0.15f - (d - 5.2f) * 0.34f);
            float hill = Mathf.Sin(x * 0.065f + 1.1f) * 0.28f + Mathf.Cos(x * 0.13f) * 0.14f;
            float leftRise = x > 18f ? Mathf.Pow((x - 18f) / 36f, 1.6f) * 2.4f : 0f;
            return slope + (d > 1.2f ? hill * Mathf.Min(1f, (d - 1.2f) / 4f) + leftRise * Mathf.Min(1f, d / 6f) : 0f);
        }

        private static Mesh BuildMedCliffBermMesh()
        {
            const int segX = 72, segZ = 16;
            const float w = 176f, d = 30f;
            int cols = segX + 1, rows = segZ + 1;
            var verts = new Vector3[cols * rows];
            var uvs = new Vector2[cols * rows];
            var colors = new Color[cols * rows];
            var tris = new int[segX * segZ * 6];

            for (int iz = 0; iz <= segZ; iz++)
            {
                float vz = iz / (float)segZ;
                float lz = -vz * d; // 0 at court edge -> -30 toward ocean cliff
                for (int ix = 0; ix <= segX; ix++)
                {
                    float vx = ix / (float)segX;
                    float x = (vx - 0.5f) * w;
                    float y = MedBermHeight(x, lz);
                    int idx = iz * cols + ix;
                    verts[idx] = new Vector3(x, y, lz);
                    uvs[idx] = new Vector2(vx, vz);
                    float sunK = Mathf.Clamp(0.48f + y * 0.24f + Mathf.Sin(x * 0.23f + lz * 0.31f) * 0.06f, 0.20f, 1.0f);
                    colors[idx] = new Color(0.28f + 0.14f * sunK, 0.31f + 0.14f * sunK, 0.13f + 0.06f * sunK, 1f);
                }
            }

            int ti = 0;
            for (int iz = 0; iz < segZ; iz++)
            {
                for (int ix = 0; ix < segX; ix++)
                {
                    int a = iz * cols + ix;
                    int b = a + 1;
                    int c = a + cols;
                    int dd = c + 1;
                    tris[ti++] = a; tris[ti++] = b; tris[ti++] = c;
                    tris[ti++] = b; tris[ti++] = dd; tris[ti++] = c;
                }
            }

            var mesh = new Mesh { name = "MedCliffGrassBerm" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildSanPedroHill(string name, float cx, float cz, float w, float d, float peakDir, float peakH, Material mat)
        {
            const int segX = 24, segZ = 18;
            int cols = segX + 1, rows = segZ + 1;
            var verts = new Vector3[cols * rows];
            var uvs = new Vector2[cols * rows];
            var colors = new Color[cols * rows];
            var tris = new int[segX * segZ * 6];

            for (int iz = 0; iz <= segZ; iz++)
            {
                float vz = iz / (float)segZ;
                float lz = (vz - 0.5f) * d;
                for (int ix = 0; ix <= segX; ix++)
                {
                    float vx = ix / (float)segX;
                    float lx = (vx - 0.5f) * w;
                    float t = Mathf.Clamp01((lx * peakDir + w * 0.42f) / (w * 0.84f));
                    float ridge = Mathf.Pow(t, 1.55f) * peakH * (0.72f + 0.28f * Mathf.Cos(lz / d * Mathf.PI));
                    float undul = Mathf.Sin((cx + lx) * 0.09f) * Mathf.Cos((cz + lz) * 0.08f) * 0.55f * t;
                    float y = Mathf.Max(-0.12f, ridge + undul);
                    int idx = iz * cols + ix;
                    verts[idx] = new Vector3(lx, y, lz);
                    uvs[idx] = new Vector2(vx, vz);
                    float k = Mathf.Clamp(0.48f + y / Mathf.Max(peakH, 1f) * 0.42f + Mathf.Sin(lx * 0.2f + lz * 0.2f) * 0.07f, 0.25f, 1f);
                    colors[idx] = new Color(0.36f + 0.18f * k, 0.39f + 0.15f * k, 0.18f + 0.08f * k, 1f);
                }
            }

            int ti = 0;
            for (int iz = 0; iz < segZ; iz++)
                for (int ix = 0; ix < segX; ix++)
                {
                    int a = iz * cols + ix, b = a + 1, c = a + cols, dd = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = dd;
                }

            var mesh = new Mesh { name = name };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            venueMeshes.Add(mesh);

            var go = new GameObject(name);
            go.transform.SetParent(customVenueRoot.transform, false);
            go.transform.position = new Vector3(cx, 0f, cz);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void BuildKoreanFriendshipBell(Vector3 pos)
        {
            var g = new GameObject("KoreanFriendshipBell");
            g.transform.SetParent(customVenueRoot.transform, false);
            g.transform.position = pos;
            Material stone1 = MakeMat(HexColor(0xd4cbb8), 0.02f, 0.14f);
            Material stone2 = MakeMat(HexColor(0xc2b8a3), 0.02f, 0.14f);
            Material pillar = MakeMat(HexColor(0x9a2c22), 0.05f, 0.20f);
            Material bellMat = MakeMat(HexColor(0x4a5b4e), 0.45f, 0.35f);
            Material roof1 = MakeMat(HexColor(0x2c4b47), 0.05f, 0.22f);
            Material roof2 = MakeMat(HexColor(0x233d3a), 0.05f, 0.22f);
            Material finial = MakeMat(HexColor(0xc7a354), 0.6f, 0.55f);

            CreateBox(g.transform, "Base1", new Vector3(0f, 0.45f, 0f), new Vector3(6.8f, 0.9f, 6.8f), stone1);
            CreateBox(g.transform, "Base2", new Vector3(0f, 0.98f, 0f), new Vector3(6.0f, 0.24f, 6.0f), stone2);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                CreateBox(g.transform, $"Pillar_{i}", new Vector3(Mathf.Cos(a) * 2.45f, 2.65f, Mathf.Sin(a) * 2.45f), new Vector3(0.28f, 3.2f, 0.28f), pillar);
            }
            var bell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bell.name = "BronzeBell";
            bell.transform.SetParent(g.transform, false);
            bell.transform.localPosition = new Vector3(0f, 2.25f, 0f);
            bell.transform.localScale = new Vector3(1.56f, 2.1f, 1.56f);
            DestroyCollider(bell);
            bell.GetComponent<Renderer>().sharedMaterial = bellMat;
            CreateBox(g.transform, "Roof1", new Vector3(0f, 4.45f, 0f), new Vector3(7.6f, 0.48f, 7.6f), roof1);
            CreateBox(g.transform, "Roof2", new Vector3(0f, 5.05f, 0f), new Vector3(5.4f, 0.56f, 5.4f), roof2);
            CreateBox(g.transform, "Roof3", new Vector3(0f, 5.65f, 0f), new Vector3(3.2f, 0.52f, 3.2f), roof2);
            CreateBox(g.transform, "Finial", new Vector3(0f, 6.12f, 0f), new Vector3(0.35f, 0.55f, 0.35f), finial);
        }

        private static void DestroyCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }

        private static Color HexColor(int hex) => new Color(
            ((hex >> 16) & 0xFF) / 255f,
            ((hex >> 8) & 0xFF) / 255f,
            (hex & 0xFF) / 255f,
            1f);

        private void BuildTokyoRooftopVenue()
        {
            Color nightFog = new Color(0.05f, 0.08f, 0.16f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = nightFog;
            RenderSettings.fogStartDistance = 7.0f;
            RenderSettings.fogEndDistance = 58.0f;
            RenderSettings.ambientLight = new Color(0.24f, 0.28f, 0.38f);
            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = new Color(0.04f, 0.06f, 0.13f);
            }

            customVenueRoot = new GameObject("Venue_TokyoRooftop");
            customVenueRoot.transform.SetParent(transform, false);

            // Crisp rooftop floodlight
            var floodGo = new GameObject("TokyoRooftopFlood");
            floodGo.transform.SetParent(customVenueRoot.transform, false);
            floodGo.transform.position = new Vector3(0f, 9.2f, -1.5f);
            floodGo.transform.rotation = Quaternion.Euler(72f, 0f, 0f);
            var flood = floodGo.AddComponent<Light>();
            flood.type = LightType.Spot;
            flood.color = new Color(0.88f, 0.94f, 1.0f);
            flood.intensity = 4.2f;
            flood.range = 28f;
            flood.spotAngle = 86f;
            flood.shadows = LightShadows.None;

            Material parapetMat = MakeMat(new Color(0.18f, 0.20f, 0.25f), 0.2f, 0.25f);
            Material towerDarkMat = MakeMat(new Color(0.09f, 0.12f, 0.19f), 0.35f, 0.45f);
            Material towerMidMat = MakeMat(new Color(0.13f, 0.16f, 0.24f), 0.30f, 0.40f);
            Material cyanNeon = MakeEmissiveMat(new Color(0.20f, 0.86f, 1.0f), new Color(0.18f, 0.82f, 1.0f) * 1.4f);
            Material magentaNeon = MakeEmissiveMat(new Color(0.96f, 0.26f, 0.62f), new Color(0.92f, 0.22f, 0.56f) * 1.25f);
            Material warmWindow = MakeEmissiveMat(new Color(1.0f, 0.88f, 0.62f), new Color(1.0f, 0.82f, 0.48f) * 1.1f);
            Material redBeacon = MakeEmissiveMat(new Color(1.0f, 0.20f, 0.20f), new Color(1.0f, 0.15f, 0.15f) * 1.8f);

            // Rooftop perimeter concrete parapet & neon courtside accent rails
            CreateBox(customVenueRoot.transform, "ParapetRear", new Vector3(0f, 0.55f, -10.4f), new Vector3(20.4f, 1.10f, 0.45f), parapetMat);
            CreateBox(customVenueRoot.transform, "ParapetLeft", new Vector3(-9.9f, 0.55f, -2.5f), new Vector3(0.45f, 1.10f, 16.2f), parapetMat);
            CreateBox(customVenueRoot.transform, "ParapetRight", new Vector3(9.9f, 0.55f, -2.5f), new Vector3(0.45f, 1.10f, 16.2f), parapetMat);
            CreateBox(customVenueRoot.transform, "NeonStripLeft", new Vector3(-9.65f, 0.96f, -2.5f), new Vector3(0.06f, 0.08f, 15.6f), cyanNeon);
            CreateBox(customVenueRoot.transform, "NeonStripRight", new Vector3(9.65f, 0.96f, -2.5f), new Vector3(0.06f, 0.08f, 15.6f), magentaNeon);

            // Multi-tier Tokyo skyscraper skyline flanking left & right (leaving clear night-sky negative space behind hoop!)
            BuildTokyoTower(customVenueRoot.transform, new Vector3(-16.5f, -4f, -24f), 6.2f, 22f, towerDarkMat, cyanNeon, warmWindow, redBeacon);
            BuildTokyoTower(customVenueRoot.transform, new Vector3(-9.8f, -5f, -31f), 5.4f, 26f, towerMidMat, magentaNeon, warmWindow, redBeacon);
            BuildTokyoTower(customVenueRoot.transform, new Vector3(10.2f, -5f, -30f), 5.8f, 25f, towerDarkMat, cyanNeon, warmWindow, redBeacon);
            BuildTokyoTower(customVenueRoot.transform, new Vector3(17.2f, -4f, -23f), 6.4f, 23f, towerMidMat, magentaNeon, warmWindow, redBeacon);
            BuildTokyoTower(customVenueRoot.transform, new Vector3(-20.0f, -4f, -12f), 5.2f, 18f, towerMidMat, cyanNeon, warmWindow, redBeacon);
            BuildTokyoTower(customVenueRoot.transform, new Vector3(20.0f, -4f, -12f), 5.2f, 19f, towerDarkMat, magentaNeon, warmWindow, redBeacon);
        }

        private void BuildTokyoTower(Transform parent, Vector3 pos, float w, float h, Material bodyMat, Material accentMat, Material winMat, Material beaconMat)
        {
            var t = new GameObject("TokyoSkyscraper");
            t.transform.SetParent(parent, false);
            t.transform.localPosition = pos;
            // Stepped 3-tier architectural skyscraper silhouette + window bands + antenna beacon
            CreateBox(t.transform, "BaseBody", new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, w), bodyMat);
            CreateBox(t.transform, "UpperSetback", new Vector3(0f, h + 1.8f, 0f), new Vector3(w * 0.72f, 3.6f, w * 0.72f), bodyMat);
            CreateBox(t.transform, "CrownNeon", new Vector3(0f, h + 3.55f, 0f), new Vector3(w * 0.74f, 0.22f, w * 0.74f), accentMat);
            CreateBox(t.transform, "Spire", new Vector3(0f, h + 5.2f, 0f), new Vector3(0.16f, 3.2f, 0.16f), bodyMat);
            CreateBox(t.transform, "Beacon", new Vector3(0f, h + 6.9f, 0f), new Vector3(0.32f, 0.32f, 0.32f), beaconMat);
            for (int r = 0; r < 5; r++)
            {
                float wy = h * 0.35f + r * 2.4f;
                CreateBox(t.transform, $"WinBand_{r}", new Vector3(0f, wy, w * 0.51f), new Vector3(w * 0.78f, 0.38f, 0.08f), winMat);
            }
        }

        private void CacheIndoorShell()
        {
            if (shellCached) return;
            shellCached = true;
            indoorShellObjects.Clear();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                string n = r.gameObject.name.ToLowerInvariant();
                if (n.Contains("wall") || n.Contains("ceiling") || n.Contains("beam") || n.Contains("lamp") || n.Contains("rafter") || n.Contains("light") || n.Contains("fixture") || n.Contains("truss"))
                {
                    indoorShellObjects.Add(r.gameObject);
                }
            }
        }

        private void SetIndoorShellActive(bool active)
        {
            for (int i = 0; i < indoorShellObjects.Count; i++)
            {
                if (indoorShellObjects[i] != null)
                    indoorShellObjects[i].SetActive(active);
            }
        }

        private void ClearCustomVenue()
        {
            if (customVenueRoot != null)
            {
                if (Application.isPlaying) Destroy(customVenueRoot);
                else DestroyImmediate(customVenueRoot);
                customVenueRoot = null;
            }
            for (int i = 0; i < venueMaterials.Count; i++)
            {
                if (venueMaterials[i] != null)
                {
                    if (Application.isPlaying) Destroy(venueMaterials[i]);
                    else DestroyImmediate(venueMaterials[i]);
                }
            }
            venueMaterials.Clear();
            for (int i = 0; i < venueTextures.Count; i++)
                if (venueTextures[i] != null)
                {
                    if (Application.isPlaying) Destroy(venueTextures[i]);
                    else DestroyImmediate(venueTextures[i]);
                }
            venueTextures.Clear();
            for (int i = 0; i < venueMeshes.Count; i++)
                if (venueMeshes[i] != null)
                {
                    if (Application.isPlaying) Destroy(venueMeshes[i]);
                    else DestroyImmediate(venueMeshes[i]);
                }
            venueMeshes.Clear();
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        private Material MakeMat(Color albedo, float metallic, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            mat.color = albedo;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", albedo);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            venueMaterials.Add(mat);
            return mat;
        }

        private Material MakeEmissiveMat(Color albedo, Color emission)
        {
            var mat = MakeMat(albedo, 0.1f, 0.35f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
            return mat;
        }
    }
}
