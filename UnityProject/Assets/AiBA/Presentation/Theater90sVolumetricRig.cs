using System.Collections.Generic;
using AiBA.Bootstrap;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-07 · Exclusive theater90s volumetric / film-grain / velvet / floor-patina rig.
    /// Auto-mounts after scene load and activates only when
    /// <see cref="VenuePresetManager.ActiveVenue"/> is Theater90s (PIT-04 gap-fill).
    /// Does not edit IndoorArenaAtmosphere / AiBAFilmicGrade core / dirty mat_*.mat.
    /// Volume shafts are Fresnel billboard cylinders (not froxel fog) — honest residual.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Theater90sVolumetricRig : MonoBehaviour
    {
        public const float TheaterGrainAmp = 0.010f /* U-COLOR-01 Web theater grain */;
        public const float DefaultGrainAmp = 0.010f;

        private VenuePresetManager manager;
        private TrainingGymRackRushDriver liveDriver;
        private VenuePresetKind lastVenue = (VenuePresetKind)(-1);
        private bool forceRebuild;
        private bool built;
        private bool grainPatched;
        private float previousGrainAmp = DefaultGrainAmp;

        private GameObject root;
        private GameObject shaftsGroup;
        private GameObject velvetGroup;
        private GameObject patinaGo;
        private ParticleSystem floatingDust;
        private readonly List<Material> runtimeMats = new List<Material>();
        private readonly List<Mesh> runtimeMeshes = new List<Mesh>();
        private readonly List<Texture2D> runtimeTextures = new List<Texture2D>();

        public bool IsBuilt => built;
        public bool IsActiveForTheater => built && root != null && root.activeSelf;
        public int ShaftCount { get; private set; }
        public int VelvetBoxCount { get; private set; }
        public bool HasFloorPatina => patinaGo != null;
        public bool HasFloatingDust => floatingDust != null;
        public bool GrainPatched => grainPatched;
        public float ActiveGrainAmp { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<Theater90sVolumetricRig>() != null) return;
            var host = new GameObject("Theater90sVolumetricRig");
            DontDestroyOnLoad(host);
            host.AddComponent<Theater90sVolumetricRig>();
        }

        private void OnEnable()
        {
            forceRebuild = true;
            ResolveRefs();
        }

        private void OnDisable()
        {
            RestoreGrain();
        }

        private void OnDestroy()
        {
            RestoreGrain();
            TeardownVisuals();
        }

        private void LateUpdate()
        {
            ResolveRefs();
            VenuePresetKind active = manager != null ? manager.ActiveVenue : lastVenue;
            bool wantTheater = active == VenuePresetKind.Theater90s;

            if (forceRebuild || active != lastVenue)
            {
                lastVenue = active;
                forceRebuild = false;
                if (wantTheater)
                    EnsureBuiltAndShow();
                else
                    HideAndRestore();
            }

            if (!wantTheater || !built) return;

            SyncPause();
            // Keep grain asserted (GRK-05 applicator / FilmicGrade ApplyVenuePreset may reset it).
            AssertTheaterGrain();
        }

        /// <summary>Verifier / debug: force theater visuals regardless of VenuePresetManager.</summary>
        public void ForceActivateForVerify(Transform parent = null)
        {
            lastVenue = VenuePresetKind.Theater90s;
            EnsureBuiltAndShow(parent);
            SetPaused(false);
            AssertTheaterGrain();
        }

        /// <summary>GRK-22 verifier: hide volumetric root with particle Stop/Clear.</summary>
        public void ForceDeactivateForVerify()
        {
            HideAndRestore();
        }

        public GameObject FxRoot => root;
        public int ResidualParticleCount => GrkVenueFxLifecycle.CountParticlesUnder(root);

        public void RequestRebuild()
        {
            forceRebuild = true;
            TeardownVisuals();
            built = false;
        }

        public void SetPaused(bool paused)
        {
            if (floatingDust == null) return;
            var emission = floatingDust.emission;
            emission.enabled = !paused;
            if (paused) floatingDust.Pause(true);
            else floatingDust.Play(true);
        }

        private void EnsureBuiltAndShow(Transform parent = null)
        {
            if (!built)
                BuildVisuals(parent);
            else if (parent != null && root != null && root.transform.parent != parent)
                root.transform.SetParent(parent, true);
            if (root != null) root.SetActive(true);
            AssertTheaterGrain();
        }

        private void HideAndRestore()
        {
            // GRK-22: deactivate + Stop/Clear residual dust / lights before leaving theater
            GrkVenueFxLifecycle.HideRoot(root);
            RestoreGrain();
        }

        private void ResolveRefs()
        {
            if (manager == null)
                manager = FindFirstObjectByType<VenuePresetManager>();
            if (liveDriver == null)
                liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
        }

        private void SyncPause()
        {
            // PIT-02: never use timeScale
            bool paused = false;
            if (liveDriver != null)
                paused = liveDriver.IsGameplayPaused || liveDriver.IsInMenu;
            SetPaused(paused);
        }

        private void BuildVisuals(Transform parent)
        {
            TeardownVisuals();

            root = new GameObject("GRK07_Theater90sVolumetricRoot");
            if (parent != null)
                root.transform.SetParent(parent, false);
            else
                DontDestroyOnLoad(root);

            BuildAmberShafts();
            BuildFloatingDust();
            BuildVelvetVipHierarchy();
            BuildFloorPatinaOverlay();
            EnsureAtmosphereParticlesNearby();

            built = true;
            Debug.Log(
                $"[GRK-07] theater90s volumetric rig built: shafts={ShaftCount} velvet={VelvetBoxCount} " +
                $"dust={(HasFloatingDust ? 1 : 0)} patina={(HasFloorPatina ? 1 : 0)} grain={TheaterGrainAmp:F4}");
        }

        private void BuildAmberShafts()
        {
            // U-LIGHTSHOW-01 / R5 / R8: shaft writing moved to IndoorArenaAtmosphere (Web 3 columns @ 0.105).
            // Prior GRK-07 built 6 amber cylinders + warm Spot lights (strength 0.118) and overwrote the official look.
            shaftsGroup = new GameObject("GRK07_AmberDomeShafts_Disabled");
            shaftsGroup.transform.SetParent(root.transform, false);
            ShaftCount = 0;
        }

        private void AddWarmSpot(string name, Vector3 pos, Vector3 lookAt, float intensity, float angle)
        {
            var go = new GameObject(name);
            go.transform.SetParent(shaftsGroup.transform, false);
            go.transform.position = pos;
            go.transform.LookAt(lookAt);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = new Color(1.0f, 0.88f, 0.62f);
            light.intensity = intensity;
            light.range = 42f;
            light.spotAngle = angle;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
        }

        private void BuildFloatingDust()
        {
            var go = new GameObject("GRK07_FloatingDustMotes");
            go.transform.SetParent(root.transform, false);
            go.transform.position = new Vector3(0f, 5.5f, -4f);

            floatingDust = go.AddComponent<ParticleSystem>();
            var main = floatingDust.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = 12f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.11f);
            // PIT-01: Color32 byte path via startColor Color which Unity stores as Color32 internally;
            // also assign Color32 explicitly on particles below for safety.
            main.startColor = new Color(1f, 0.95f, 0.86f, 0.42f);
            main.maxParticles = 220;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.004f;

            var emission = floatingDust.emission;
            emission.rateOverTime = 18f;

            var shape = floatingDust.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(20f, 9f, 18f);

            var colorOverLife = floatingDust.colorOverLifetime;
            colorOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.96f, 0.88f), 0f),
                    new GradientColorKey(new Color(1f, 0.90f, 0.72f), 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.45f, 0.2f),
                    new GradientAlphaKey(0.35f, 0.7f),
                    new GradientAlphaKey(0f, 1f),
                });
            colorOverLife.color = grad;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            var sh = ParticleSoftTextureUtil.ResolveAdditiveParticleShader();
            if (sh != null)
            {
                var mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                // Unbound _MainTex is the white default: hard square plates. Build 42 left
                // those (and the flash cross) as white hollow diamonds after magenta was fixed.
                ParticleSoftTextureUtil.BindSoftAdditive(mat, ParticleSoftTextureUtil.SharedRadial64);
                runtimeMats.Add(mat);
                renderer.sharedMaterial = mat;
            }

            floatingDust.Play(true);

            // Seed a few Color32 particles so PIT-01 is exercised in smoke tests.
            var seed = new ParticleSystem.Particle[24];
            int written = floatingDust.GetParticles(seed);
            for (int i = 0; i < written; i++)
            {
                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.25f + (i % 5) * 0.08f) * 255f);
                seed[i].startColor = new Color32(255, 242, 214, a);
            }
            if (written > 0) floatingDust.SetParticles(seed, written);
        }

        private void BuildVelvetVipHierarchy()
        {
            velvetGroup = new GameObject("GRK07_RedVelvetVipBoxes");
            velvetGroup.transform.SetParent(root.transform, false);

            Shader sh = Shader.Find("Standard")
                        ?? Shader.Find("Universal Render Pipeline/Lit")
                        ?? Shader.Find("Diffuse");
            if (sh == null) return;

            // Darker red-velvet suite wall hierarchy (Web arena.js suite ring ~y=8.4..14.8).
            var velvetMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            Color velvet = new Color(0.22f, 0.045f, 0.06f, 1f);
            velvetMat.color = velvet;
            if (velvetMat.HasProperty("_Color")) velvetMat.SetColor("_Color", velvet);
            if (velvetMat.HasProperty("_BaseColor")) velvetMat.SetColor("_BaseColor", velvet);
            if (velvetMat.HasProperty("_Glossiness")) velvetMat.SetFloat("_Glossiness", 0.18f);
            if (velvetMat.HasProperty("_Metallic")) velvetMat.SetFloat("_Metallic", 0.05f);
            if (velvetMat.HasProperty("_Smoothness")) velvetMat.SetFloat("_Smoothness", 0.22f);
            runtimeMats.Add(velvetMat);

            var trimMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            Color trim = new Color(0.12f, 0.03f, 0.04f, 1f);
            trimMat.color = trim;
            if (trimMat.HasProperty("_Color")) trimMat.SetColor("_Color", trim);
            if (trimMat.HasProperty("_BaseColor")) trimMat.SetColor("_BaseColor", trim);
            runtimeMats.Add(trimMat);

            VelvetBoxCount = 0;
            // Three stacked VIP tiers along back + sides (dimmed red velvet volumes).
            float[] tierY = { 8.6f, 11.0f, 13.6f };
            float[] tierDepth = { 1.15f, 1.05f, 0.95f };
            for (int t = 0; t < tierY.Length; t++)
            {
                // Back wall suite band
                CreateVelvetBox($"VIP_Back_{t}", new Vector3(0f, tierY[t], -19.2f),
                    new Vector3(22f, tierDepth[t], 0.55f), velvetMat);
                // Side suites
                CreateVelvetBox($"VIP_Left_{t}", new Vector3(12.6f, tierY[t], -6f),
                    new Vector3(0.55f, tierDepth[t], 16f), velvetMat);
                CreateVelvetBox($"VIP_Right_{t}", new Vector3(-12.6f, tierY[t], -6f),
                    new Vector3(0.55f, tierDepth[t], 16f), velvetMat);
                // Darker soffit / eave under each tier (presses hierarchy darker)
                CreateVelvetBox($"VIP_Soffit_{t}", new Vector3(0f, tierY[t] - 0.55f, -18.6f),
                    new Vector3(20f, 0.18f, 1.4f), trimMat);
            }

            // Upper void dimmer planes (velvet-black ceiling press)
            CreateVelvetBox("VIP_CeilingPress", new Vector3(0f, 16.8f, -8f),
                new Vector3(28f, 0.35f, 28f), trimMat);
        }

        private void CreateVelvetBox(string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(velvetGroup.transform, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            VelvetBoxCount++;
        }

        private void BuildFloorPatinaOverlay()
        {
            // Approximate aged maple patina WITHOUT rewriting dirty theater90s mat_*.mat (PIT dirty avoid).
            Texture2D tex = BuildPatinaTexture(256, 384);
            runtimeTextures.Add(tex);

            Shader sh = Resources.Load<Shader>("AiBA/Shaders/AiBAAdditiveGlow")
                        ?? Shader.Find("AiBA/AdditiveGlow")
                        ?? Shader.Find("Sprites/Default")
                        ?? Shader.Find("Unlit/Transparent");
            if (sh == null) return;

            var mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            Color tint = new Color(0.78f, 0.52f, 0.28f, 0.22f);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            runtimeMats.Add(mat);

            patinaGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            patinaGo.name = "GRK07_AgedWoodPatinaOverlay";
            patinaGo.transform.SetParent(root.transform, false);
            patinaGo.transform.position = new Vector3(0f, 0.012f, -3.5f);
            patinaGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            patinaGo.transform.localScale = new Vector3(16f, 24f, 1f);
            var col = patinaGo.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            var mr = patinaGo.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static Texture2D BuildPatinaTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "GRK07_WoodPatina",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color32[w * h];
            // PIT-01 Color32
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float plank = Mathf.Abs(((x % 14) / 14f) - 0.5f);
                    float wear = Mathf.PerlinNoise(x * 0.035f, y * 0.02f);
                    float scuff = Mathf.PerlinNoise(x * 0.09f + 8f, y * 0.07f + 3f);
                    byte r = (byte)Mathf.Clamp(Mathf.RoundToInt((0.55f + wear * 0.25f + plank * 0.08f) * 255f), 0, 255);
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt((0.34f + wear * 0.16f) * 255f), 0, 255);
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt((0.16f + wear * 0.08f) * 255f), 0, 255);
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt((0.10f + scuff * 0.22f + (1f - wear) * 0.08f) * 255f), 0, 255);
                    px[y * w + x] = new Color32(r, g, b, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        private void EnsureAtmosphereParticlesNearby()
        {
            // PIT-04: reuse Theater90sAtmosphereParticles if APlus already mounted it; do not duplicate.
            var existing = FindObjectsByType<Theater90sAtmosphereParticles>(FindObjectsSortMode.None);
            if (existing != null && existing.Length > 0)
            {
                foreach (var p in existing)
                    if (p != null) p.BuildIfNeeded();
                return;
            }

            var host = new GameObject("GRK07_TheaterAtmosphereParticlesHost");
            host.transform.SetParent(root.transform, false);
            host.AddComponent<Theater90sAtmosphereParticles>().BuildIfNeeded();
        }

        private void AssertTheaterGrain()
        {
            var grade = EnsureGrade();
            if (grade == null) return;
            if (!grainPatched)
            {
                previousGrainAmp = grade.grainAmp;
                grainPatched = true;
            }
            // U-COLOR-01: do not invent stronger grain; re-assert Web theater grade.
            grade.ApplyVenuePreset("theater90s");
            ActiveGrainAmp = grade.grainAmp;
        }

        private void RestoreGrain()
        {
            if (!grainPatched) return;
            var grade = EnsureGrade();
            if (grade != null)
                grade.grainAmp = previousGrainAmp > 0f ? previousGrainAmp : DefaultGrainAmp;
            grainPatched = false;
            ActiveGrainAmp = 0f;
        }

        private static AiBAFilmicGrade EnsureGrade()
        {
            Camera cam = Camera.main;
            if (cam == null) cam = FindFirstObjectByType<Camera>();
            if (cam == null) return null;
            return cam.GetComponent<AiBAFilmicGrade>() ?? cam.gameObject.AddComponent<AiBAFilmicGrade>();
        }

        private void TeardownVisuals()
        {
            if (root != null)
            {
                if (Application.isPlaying) Object.Destroy(root);
                else Object.DestroyImmediate(root);
                root = null;
            }
            shaftsGroup = null;
            velvetGroup = null;
            patinaGo = null;
            floatingDust = null;
            ShaftCount = 0;
            VelvetBoxCount = 0;

            foreach (var m in runtimeMats)
            {
                if (m == null) continue;
                if (Application.isPlaying) Object.Destroy(m); else Object.DestroyImmediate(m);
            }
            runtimeMats.Clear();
            foreach (var m in runtimeMeshes)
            {
                if (m == null) continue;
                if (Application.isPlaying) Object.Destroy(m); else Object.DestroyImmediate(m);
            }
            runtimeMeshes.Clear();
            foreach (var t in runtimeTextures)
            {
                if (t == null) continue;
                if (Application.isPlaying) Object.Destroy(t); else Object.DestroyImmediate(t);
            }
            runtimeTextures.Clear();
            built = false;
        }

        private static Mesh BuildOpenCylinderMesh(float topR, float botR, float height, int segments)
        {
            segments = Mathf.Max(8, segments);
            int vertCount = (segments + 1) * 2;
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float ang = u * Mathf.PI * 2f;
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);
                int i0 = i * 2;
                int i1 = i0 + 1;
                verts[i0] = new Vector3(c * topR, height * 0.5f, s * topR);
                verts[i1] = new Vector3(c * botR, -height * 0.5f, s * botR);
                var n = new Vector3(c, 0f, s).normalized;
                norms[i0] = n;
                norms[i1] = n;
                uvs[i0] = new Vector2(u, 1f);
                uvs[i1] = new Vector2(u, 0f);
            }

            int t = 0;
            for (int i = 0; i < segments; i++)
            {
                int i0 = i * 2;
                int i1 = i0 + 1;
                int i2 = i0 + 2;
                int i3 = i0 + 3;
                tris[t++] = i0;
                tris[t++] = i2;
                tris[t++] = i1;
                tris[t++] = i1;
                tris[t++] = i2;
                tris[t++] = i3;
            }

            var mesh = new Mesh { name = "GRK07_AmberShaftCylinder" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
