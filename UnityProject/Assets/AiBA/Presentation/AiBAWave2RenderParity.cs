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
            var touched = new HashSet<int>();
            var renders = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renders.Length; i++)
            {
                var r = renders[i];
                if (r == null) continue;
                bool underScoreboard = HasAncestorName(r.transform, "centerHungScoreboard");
                bool underLedRibbon = LooksLikeLedRibbon(r);
                if (!underScoreboard && !underLedRibbon) continue;

                var mats = r.sharedMaterials;
                if (mats == null) continue;
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null) continue;
                    int id = mat.GetInstanceID();
                    if (!touched.Add(id)) continue;

                    // X-mirrored A+ meshes keep source UVs → horizontal text mirror (AIBA CLUTCH).
                    // Compensate with negative U tiling. Ceiling LED ribbons that read upside-down
                    // also get a V flip when they sit on a roof-facing quad.
                    Vector2 scale = mat.mainTextureScale;
                    Vector2 offset = mat.mainTextureOffset;
                    if (underScoreboard)
                    {
                        if (scale.x >= 0f) scale.x = -Mathf.Abs(scale.x == 0f ? 1f : scale.x);
                        // keep V; scoreboard canvas already matches Unity Y-up after import flipY=true
                    }
                    if (underLedRibbon)
                    {
                        if (scale.x >= 0f) scale.x = -Mathf.Abs(scale.x == 0f ? 1f : scale.x);
                        // Roof / fascia boards: force upright text (ON FIRE! was V-inverted).
                        if (IsCeilingFacing(r.transform))
                        {
                            if (scale.y >= 0f) scale.y = -Mathf.Abs(scale.y == 0f ? 1f : scale.y);
                        }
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

        static bool LooksLikeLedRibbon(Renderer r)
        {
            if (r == null) return false;
            var b = r.bounds;
            // Wide shallow boards (fascia / LED ribbons), not floor / walls.
            float sx = b.size.x, sy = b.size.y, sz = b.size.z;
            float maxH = Mathf.Max(sx, sz);
            float minH = Mathf.Min(sx, sz);
            bool wideStrip = maxH > 4f && sy > 0.25f && sy < 2.8f && minH < 3.5f;
            bool highEnough = b.center.y > 8f;
            return wideStrip && highEnough;
        }

        static bool IsCeilingFacing(Transform t)
        {
            if (t == null) return false;
            // Upward / roof boards sit high; treat y>10 as ceiling fascia for V flip.
            return t.position.y > 10f;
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
