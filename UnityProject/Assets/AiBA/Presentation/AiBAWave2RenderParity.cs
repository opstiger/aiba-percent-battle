using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// Wave 2 render parity helpers (Grok): A+ scoreboard/LED UV flips, hide residual
    /// placeholder hoop stanchions stacked under A+ indoor/theater prefabs, boot fog,
    /// and lightweight contact-shadow blobs under hoop / player feet.
    /// Does not touch UI / skeleton / gameplay scripts.
    /// </summary>
    public static class AiBAWave2RenderParity
    {
        // Web core.js default fog before venue override.
        public static readonly Color WebBootFogColor = new Color(0x0c / 255f, 0x0e / 255f, 0x1a / 255f, 1f);
        public const float WebBootFogStart = 22f;
        public const float WebBootFogEnd = 96f;

        static readonly string[] LegacyStanchionExact =
        {
            "modern",                 // A+ nbaHydraulicBackstop group (duplicates Unity ModernBackstopMesh)
            "detailHoopHardware",     // classic pole + arm placeholder in front of glass
            "BackstopBaseFallback",   // Unity SceneGen box stand
            "LegacyHoopPole",
            "LegacyHoopArm",
            "hoopHardwareFallback"
        };

        /// <summary>
        /// Apply after A+ indoor/theater prefab instantiate.
        /// </summary>
        public static void ApplyAfterAPlusMount(GameObject aPlusRoot)
        {
            if (aPlusRoot == null) return;
            FixScreenUvUnder(aPlusRoot);
            HideLegacyHoopStanchionsUnder(aPlusRoot);
            EnsureContactShadows(aPlusRoot.transform);
        }

        /// <summary>
        /// NearHoopAssembly path: never leave the crude box stand visible.
        /// </summary>
        public static void HideUnityPlaceholderStanchion()
        {
            var hoop = GameObject.Find("NearHoopAssembly");
            if (hoop == null) return;
            var fallback = hoop.transform.Find("BackstopBaseFallback");
            if (fallback != null) fallback.gameObject.SetActive(false);
            // Also sweep deep children in case of renamed duplicates.
            HideLegacyHoopStanchionsUnder(hoop);
        }

        public static void ApplyWebBootFogIfNoVenueFog()
        {
            // Safe baseline when a venue has not yet written its own fog.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = WebBootFogColor;
            RenderSettings.fogStartDistance = WebBootFogStart;
            RenderSettings.fogEndDistance = WebBootFogEnd;
        }

        public static void EnsureFilmicAndFloorOnCamera(Camera cam, string venueId, float floorStrength)
        {
            if (cam == null) return;
            var grade = cam.GetComponent<AiBAFilmicGrade>() ?? cam.gameObject.AddComponent<AiBAFilmicGrade>();
            if (!string.IsNullOrEmpty(venueId))
                grade.ApplyVenuePreset(venueId);
            var floorRefl = cam.GetComponent<AiBAPlanarFloorReflection>() ?? cam.gameObject.AddComponent<AiBAPlanarFloorReflection>();
            floorRefl.courtY = 0.015f;
            floorRefl.reflectionStrength = floorStrength;
            floorRefl.activeForCurrentVenue = true;
        }

        public static void FixScreenUvUnder(GameObject root)
        {
            if (root == null) return;
            // Flip on material INSTANCES only. Writing negative U into sharedMaterials during
            // Editor/capture runs baked m_Scale into venue .mat assets and leaked the flip
            // across faces. Clones keep assets pristine (shot-clock 24 stays on its own bind).
            var cloneBySrc = new Dictionary<int, Material>();
            var renders = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renders.Length; i++)
            {
                var r = renders[i];
                if (r == null) continue;
                bool underScoreboard = HasAncestorName(r.transform, "centerHungScoreboard");
                bool underLedRibbon = LooksLikeLedRibbon(r);
                // Indoor A+ has no centerHungScoreboard node; hanging purple "LAKERS" plates are
                // mesh_*_teamSupporterBanner and still read U-mirrored on the right-wing cam.
                bool supporterBanner = LooksLikeTeamSupporterBanner(r);
                if (!underScoreboard && !underLedRibbon && !supporterBanner) continue;

                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                bool dirty = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    var src = mats[m];
                    if (src == null) continue;
                    int id = src.GetInstanceID();
                    if (!cloneBySrc.TryGetValue(id, out var mat) || mat == null)
                    {
                        mat = new Material(src) { name = src.name + " (UvFix)" };
                        cloneBySrc[id] = mat;
                    }
                    mats[m] = mat;
                    dirty = true;

                    // X-mirrored A+ meshes keep source UVs → horizontal text mirror (AIBA CLUTCH / LAKERS).
                    // Compensate with negative U tiling. Ceiling LED ribbons that read upside-down
                    // also get a V flip when they sit on a roof-facing quad.
                    Vector2 scale = mat.mainTextureScale;
                    Vector2 offset = mat.mainTextureOffset;
                    if (underScoreboard || supporterBanner)
                    {
                        if (scale.x >= 0f) scale.x = -Mathf.Abs(scale.x == 0f ? 1f : scale.x);
                        // keep V; canvas already matches Unity Y-up after import flipY=true
                    }
                    // Indoor LED atlases tex_5 / tex_6 are stored mirrored ("#LES SHOWTIME").
                    // Positive U keeps that mirror (!H2IW2). Negative U reads them upright.
                    // Offset += previous positive scale keeps the same repeated tile (wrapU = Repeat).
                    // Do not apply this to hanging championship banners: those source plates
                    // (tex_36 etc.) already read left-to-right.
                    if (underLedRibbon && !supporterBanner)
                    {
                        float ax = Mathf.Abs(scale.x) < 1e-4f ? 1f : Mathf.Abs(scale.x);
                        if (scale.x >= 0f)
                            offset.x += ax;
                        scale.x = -ax;
                        // Keep V. High fascia is a vertical wall ribbon, not a roof.
                    }
                    mat.mainTextureScale = scale;
                    mat.mainTextureOffset = offset;
                    if (mat.HasProperty("_BaseMap"))
                    {
                        mat.SetTextureScale("_BaseMap", scale);
                        mat.SetTextureOffset("_BaseMap", offset);
                    }
                    if (mat.HasProperty("_MainTex"))
                    {
                        mat.SetTextureScale("_MainTex", scale);
                        mat.SetTextureOffset("_MainTex", offset);
                    }
                }
                if (dirty) r.sharedMaterials = mats;
            }
        }

        public static void HideLegacyHoopStanchionsUnder(GameObject root)
        {
            if (root == null) return;
            var all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                if (t == null) continue;
                string n = t.name;
                for (int k = 0; k < LegacyStanchionExact.Length; k++)
                {
                    if (string.Equals(n, LegacyStanchionExact[k], System.StringComparison.Ordinal))
                    {
                        if (t.gameObject.activeSelf)
                            t.gameObject.SetActive(false);
                        break;
                    }
                }
            }
        }

        public static void EnsureContactShadows(Transform hintParent)
        {
            var existing = Object.FindFirstObjectByType<AiBAContactShadowRig>();
            if (existing == null)
            {
                var go = new GameObject("AiBA_ContactShadowRig");
                if (hintParent != null)
                    go.transform.SetParent(hintParent.root, false);
                existing = go.AddComponent<AiBAContactShadowRig>();
            }
            existing.Rebuild();
        }

        static bool HasAncestorName(Transform t, string name)
        {
            while (t != null)
            {
                if (string.Equals(t.name, name, System.StringComparison.OrdinalIgnoreCase))
                    return true;
                // Prefab children are often mesh_174 under centerHungScoreboard
                if (t.name.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
                t = t.parent;
            }
            return false;
        }

        static bool LooksLikeTeamSupporterBanner(Renderer r)
        {
            if (r == null) return false;
            // A+ indoor/theater name the hanging LAKERS / number plates this way.
            string n = r.gameObject != null ? r.gameObject.name : null;
            if (!string.IsNullOrEmpty(n) &&
                n.IndexOf("teamSupporterBanner", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return HasAncestorName(r.transform, "teamSupporterBanner");
        }

        static bool LooksLikeLedRibbon(Renderer r)
        {
            // Texture identity only. Geometry "wide strip" also matches the hanging
            // championship banners (≈2m wide, y≈13), and applying the LED U change
            // mirrored those banners in the round-2 capture.
            return RendererUsesLedRibbonTexture(r);
        }

        static bool RendererUsesLedRibbonTexture(Renderer r)
        {
            if (r == null) return false;
            var mats = r.sharedMaterials;
            if (mats == null) return false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null) continue;
                Texture tex = m.mainTexture;
                if (tex == null && m.HasProperty("_BaseMap")) tex = m.GetTexture("_BaseMap");
                if (tex == null && m.HasProperty("_MainTex")) tex = m.GetTexture("_MainTex");
                if (tex == null) continue;
                string tn = tex.name ?? string.Empty;
                // Indoor A+ LED ribbon atlases: tex_5 / tex_6 (SHOWTIME LES), plus close variants.
                if (tn == "tex_5" || tn == "tex_6")
                    return true;
            }
            return false;
        }

        static bool IsCeilingFacing(Transform t)
        {
            if (t == null) return false;
            // Upward / roof boards sit high; treat y>10 as ceiling fascia for V flip.
            return t.position.y > 10f;
        }

        /// <summary>
        /// Linear (m_ActiveColorSpace = 1) makes the gamma-era arena ratio collapse:
        /// the foot spot burns white/yellow while stands, rim and player backs fall
        /// into black holes. Web fog 0x0c0e1a / 22 / 96 and the venue fog distances
        /// were authored for Gamma. Exposure stays on the Web×0.94 preset (U-COLOR-01);
        /// this only lifts the toe and opens the bowl.
        /// </summary>
        public static void ApplyLinearGradeNudge(AiBAFilmicGrade grade, bool theater)
        {
            if (grade == null) return;
            if (theater)
            {
                // before: bloom 0.26, vignette 0.30, ao 0.40, contrast 1.0764, lift 0.018, dof 0.36
                grade.bloomStrength = 0.12f;
                grade.vignette = 0.12f;
                grade.aoStrength = 0.14f;
                grade.contrast = 1.02f;
                grade.lift = 0.045f;
                grade.dofStrength = 0.16f;
            }
            else
            {
                // before: bloom 0.36, vignette 0.23, ao 0.48, contrast 1.20124, lift -0.009, dof 0.39
                grade.bloomStrength = 0.12f;
                grade.vignette = 0.11f;
                grade.aoStrength = 0.18f;
                grade.contrast = 1.05f;
                grade.lift = 0.010f;
                grade.dofStrength = 0.14f;
            }
        }

        /// <summary>
        /// Wide cool fills on the upper bowl plus a warm back fill so player backs
        /// and the rim are not Linear umbra. Idempotent; parented under the arena root
        /// so outdoor venues (root disabled) do not keep them.
        /// </summary>
        public static void EnsureLinearStandFill(bool theater)
        {
            // After Filmic Linear-safe path these cool fills washed stands/benches white.
            // Keep a soft rim, not a bowl flood. Indoor values cut hardest.
            // W3-GRK-01: indoor stand spots were the remaining bowl wash (stands ~98 vs target 45–65).
            float standI = theater ? 1.2f : 0.10f;
            float backI = theater ? 0.70f : 0.28f;
            var cool = new Color(0.55f, 0.62f, 0.78f);
            var warm = new Color(1f, 0.94f, 0.86f);
            EnsureSpot("AiBA_LinearStandFill_L", new Vector3(-9.5f, 11.5f, -4f), new Vector3(-2f, 5.5f, -14f), cool, standI, 88f, 42f);
            EnsureSpot("AiBA_LinearStandFill_R", new Vector3(9.5f, 11.5f, -4f), new Vector3(2f, 5.5f, -14f), cool, standI, 88f, 42f);
            EnsureSpot("AiBA_LinearBackFill", new Vector3(0f, 5.2f, 6.5f), new Vector3(0f, 1.5f, -4f), warm, backI, 100f, 34f);
        }

        static void EnsureSpot(string name, Vector3 pos, Vector3 lookAt, Color color, float intensity, float angle, float range)
        {
            var go = GameObject.Find(name);
            if (go == null)
            {
                go = new GameObject(name);
                var created = go.AddComponent<Light>();
                created.type = LightType.Spot;
                created.shadows = LightShadows.None;
            }
            var root = GameObject.Find("IndoorArenaAtmosphereRoot");
            if (root != null && go.transform.parent != root.transform)
                go.transform.SetParent(root.transform, true);
            go.transform.position = pos;
            go.transform.LookAt(lookAt);
            var light = go.GetComponent<Light>();
            if (light == null) return;
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = intensity;
            light.spotAngle = angle;
            light.range = range;
            light.shadows = LightShadows.None;
            light.enabled = true;
        }
    }

    /// <summary>
    /// GRK-05 re-asserts the gamma-era FilmicGrade for a few frames after a venue
    /// switch. Re-apply the Linear toe lift afterwards so bloom / vignette / AO
    /// do not crush the bowl again. Does not touch exposure.
    /// </summary>
    [DefaultExecutionOrder(400)]
    public sealed class AiBALinearArenaGradeLock : MonoBehaviour
    {
        VenuePresetManager manager;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Object.FindFirstObjectByType<AiBALinearArenaGradeLock>() != null) return;
            var host = new GameObject("AiBALinearArenaGradeLock");
            Object.DontDestroyOnLoad(host);
            host.AddComponent<AiBALinearArenaGradeLock>();
        }

        void LateUpdate()
        {
            if (manager == null)
                manager = Object.FindFirstObjectByType<VenuePresetManager>();
            if (manager == null) return;
            bool theater = manager.ActiveVenue == VenuePresetKind.Theater90s;
            bool indoor = manager.ActiveVenue == VenuePresetKind.Indoor;
            if (!theater && !indoor) return;
            var cam = Camera.main;
            if (cam == null) return;
            var grade = cam.GetComponent<AiBAFilmicGrade>();
            if (grade == null) return;
            AiBAWave2RenderParity.ApplyLinearGradeNudge(grade, theater);
        }
    }

    /// <summary>
    /// Soft radial contact blobs under hoop stanchion base and (when present) player feet.
    /// Built-in RP friendly; uses Wave1 soft radial Alpha + Additive.
    /// </summary>
    public sealed class AiBAContactShadowRig : MonoBehaviour
    {
        const float HoopBlobY = 0.018f;
        static readonly Vector3 HoopBlobPos = new Vector3(0f, HoopBlobY, -9.55f);
        static readonly Vector3 HoopBlobScale = new Vector3(2.4f, 2.4f, 1f);

        readonly List<GameObject> owned = new List<GameObject>(8);
        Texture2D softTex;
        Material blobMat;

        public void Rebuild()
        {
            TearDown();
            softTex = BuildSoftDisc(64);
            var sh = Resources.Load<Shader>("AiBA/Shaders/AiBAAdditiveGlow")
                     ?? Shader.Find("AiBA/AdditiveGlow")
                     ?? Shader.Find("Legacy Shaders/Particles/Additive")
                     ?? Shader.Find("Sprites/Default");
            blobMat = new Material(sh) { name = "AiBA_ContactShadowBlob", hideFlags = HideFlags.HideAndDontSave };
            blobMat.mainTexture = softTex;
            Color c = new Color(0.02f, 0.03f, 0.05f, 0.55f);
            if (blobMat.HasProperty("_Color")) blobMat.SetColor("_Color", c);
            blobMat.color = c;

            // Hoop / stand grounding blob (behind glass toward base).
            SpawnBlob("ContactShadow_HoopBase", HoopBlobPos, HoopBlobScale);

            // Best-effort player foot blob under star30 / shooter root if present.
            var player = GameObject.Find("star30")
                         ?? GameObject.Find("ShooterRoot")
                         ?? GameObject.Find("PlayerAvatar");
            if (player != null)
            {
                Vector3 p = player.transform.position;
                SpawnBlob("ContactShadow_Player", new Vector3(p.x, HoopBlobY, p.z), new Vector3(1.1f, 1.1f, 1f));
            }
        }

        void LateUpdate()
        {
            // Keep player blob under feet if it exists.
            Transform playerBlob = transform.Find("ContactShadow_Player");
            if (playerBlob == null) return;
            var player = GameObject.Find("star30")
                         ?? GameObject.Find("ShooterRoot")
                         ?? GameObject.Find("PlayerAvatar");
            if (player == null) return;
            Vector3 p = player.transform.position;
            playerBlob.position = new Vector3(p.x, HoopBlobY, p.z);
        }

        void OnDestroy() => TearDown();

        void SpawnBlob(string name, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = blobMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            owned.Add(go);
        }

        void TearDown()
        {
            for (int i = 0; i < owned.Count; i++)
            {
                if (owned[i] == null) continue;
                if (Application.isPlaying) Destroy(owned[i]);
                else DestroyImmediate(owned[i]);
            }
            owned.Clear();
            if (blobMat != null)
            {
                if (Application.isPlaying) Destroy(blobMat);
                else DestroyImmediate(blobMat);
                blobMat = null;
            }
            if (softTex != null)
            {
                if (Application.isPlaying) Destroy(softTex);
                else DestroyImmediate(softTex);
                softTex = null;
            }
        }

        static Texture2D BuildSoftDisc(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "AiBA_ContactSoftDisc",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - r);
                a = a * a * (0.35f + 0.65f * a);
                byte ab = (byte)Mathf.RoundToInt(a * 255f);
                px[y * size + x] = new Color32(0, 0, 0, ab);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
