using System.Collections.Generic;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// U-LOOK-01 unique writer for visual rim paint/geometry, cloth diamond net, and outdoor chain nets.
    /// Migrates frozen Web hoop-dynamics.js RIM/NET + hoop.js finishes/usesChain/buildVenueChainBasket.
    /// Does not own exposure/grade (U-COLOR-01) or backboard uniqueness (U-HOOP-01).
    /// </summary>
    public static class HoopLookParity
    {
        public const float VisualRimTubeRadius = TrainingGymConfig.VisualRimTubeRadius; // 0.0135
        public const float DefaultRimOrange = 0xe04819;

        // Web hoop.js hoopFinishes: [color, roughness, metalness, clearcoat]
        private static readonly Dictionary<VenuePresetKind, Vector4> RimFinishes = new Dictionary<VenuePresetKind, Vector4>
        {
            { VenuePresetKind.Indoor, new Vector4(0xb33e22, 0.50f, 0.12f, 0.22f) },
            { VenuePresetKind.Theater90s, new Vector4(0xa83c26, 0.61f, 0.10f, 0.13f) },
            { VenuePresetKind.LunarCrater, new Vector4(0x818c9d, 0.56f, 0.56f, 0.10f) },
            { VenuePresetKind.FlowerCourt, new Vector4(0x4b423c, 0.82f, 0.24f, 0.015f) },
            { VenuePresetKind.Rainforest, new Vector4(0x302824, 0.88f, 0.17f, 0.015f) },
            { VenuePresetKind.WalkingCastle, new Vector4(0x49352c, 0.88f, 0.25f, 0.02f) },
            { VenuePresetKind.ChristmasEve, new Vector4(0x493b38, 0.83f, 0.27f, 0.025f) },
        };

        private static Mesh visualRimMesh;
        private static Material rimMaterial;

        public static bool UsesChainNet(VenuePresetKind venue)
        {
            return venue == VenuePresetKind.WalkingCastle
                || venue == VenuePresetKind.FlowerCourt
                || venue == VenuePresetKind.Rainforest
                || venue == VenuePresetKind.ChristmasEve;
        }

        public static void Apply(VenuePresetKind venue)
        {
            var hoop = GameObject.Find("NearHoopAssembly");
            if (hoop == null) return;
            ApplyRim(hoop.transform, venue);
            ApplyNetAndChain(hoop.transform, venue);
        }

        public static void ApplyRim(Transform hoopRoot, VenuePresetKind venue)
        {
            if (hoopRoot == null) return;
            var rim = hoopRoot.Find("RimTorus");
            if (rim == null)
            {
                var go = new GameObject("RimTorus");
                go.transform.SetParent(hoopRoot, false);
                go.transform.position = TrainingGymConfig.HoopCenter;
                go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>();
                rim = go.transform;
            }

            rim.position = TrainingGymConfig.HoopCenter;
            rim.localRotation = Quaternion.identity;
            rim.localScale = Vector3.one;

            var mf = rim.GetComponent<MeshFilter>();
            if (mf == null) mf = rim.gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = SharedVisualRimMesh();

            var mr = rim.GetComponent<MeshRenderer>();
            if (mr == null) mr = rim.gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = SharedRimMaterial();
            ApplyRimFinish(mr.sharedMaterial, venue);

            // Strip legacy collider on proxy cylinders if present.
            var col = rim.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Object.Destroy(col);
                else Object.DestroyImmediate(col);
            }
        }

        public static void ApplyNetAndChain(Transform hoopRoot, VenuePresetKind venue)
        {
            if (hoopRoot == null) return;
            bool chain = UsesChainNet(venue);

            var net = hoopRoot.Find("HoopNet");
            if (net == null)
            {
                var go = new GameObject("HoopNet");
                go.transform.SetParent(hoopRoot, false);
                net = go.transform;
            }
            net.position = TrainingGymConfig.HoopCenter;
            RebuildDiamondRopeNet(net);

            // Cloth/rope visible unless chain venue (Web setHoopRimTheme).
            SetRendererActive(net, !chain);
            net.gameObject.SetActive(true);

            // Lunar keeps rope net but recolors (#cad2dc).
            Color netColor = venue == VenuePresetKind.LunarCrater
                ? HexColor(0xcad2dc)
                : HexColor(0xecece6);
            ApplyNetColor(net, netColor, metallic: 0.05f, gloss: 0.22f);

            EnsureVenueChainNet(hoopRoot, venue, chain);
            EnsureCastleChainVisibility(hoopRoot, venue, chain);
        }

        public static Mesh SharedVisualRimMesh()
        {
            if (visualRimMesh != null) return visualRimMesh;
            visualRimMesh = BuildTorusMesh(
                TrainingGymConfig.RimCenterlineRadius,
                TrainingGymConfig.VisualRimTubeRadius,
                44, 12);
            visualRimMesh.name = "RimTorus_Visual_R30_T0135";
            return visualRimMesh;
        }

        public static Material SharedRimMaterial()
        {
            if (rimMaterial != null) return rimMaterial;
            var shader = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Diffuse");
            rimMaterial = new Material(shader) { name = "HoopRim_LookParity" };
            ApplyRimFinish(rimMaterial, VenuePresetKind.Indoor);
            return rimMaterial;
        }

        public static void InvalidateCaches()
        {
            if (visualRimMesh != null)
            {
                if (Application.isPlaying) Object.Destroy(visualRimMesh);
                else Object.DestroyImmediate(visualRimMesh);
                visualRimMesh = null;
            }
            if (rimMaterial != null)
            {
                if (Application.isPlaying) Object.Destroy(rimMaterial);
                else Object.DestroyImmediate(rimMaterial);
                rimMaterial = null;
            }
        }

        public static void ApplyRimFinish(Material mat, VenuePresetKind venue)
        {
            if (mat == null) return;
            Vector4 finish;
            if (!RimFinishes.TryGetValue(venue, out finish))
                finish = new Vector4(DefaultRimOrange, 0.28f, 0.32f, 0.72f); // Web build-time powder coat

            Color color = HexColor((int)finish.x);
            float roughness = finish.y;
            float metalness = finish.z;
            // Standard has no clearcoat; map clearcoat hint into a slight gloss lift for arena rims only.
            float gloss = Mathf.Clamp01(1f - roughness);
            if (venue == VenuePresetKind.Indoor || venue == VenuePresetKind.Theater90s)
                gloss = Mathf.Clamp01(gloss + finish.w * 0.15f);

            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metalness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", gloss);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", gloss);
        }

        private static void RebuildDiamondRopeNet(Transform netRoot)
        {
            // Clear prior strands / beams (keep transform).
            for (int i = netRoot.childCount - 1; i >= 0; i--)
            {
                var child = netRoot.GetChild(i).gameObject;
                if (Application.isPlaying) Object.Destroy(child);
                else Object.DestroyImmediate(child);
            }

            int cols = TrainingGymConfig.NetCols;
            int rows = TrainingGymConfig.NetRows;
            float topR = TrainingGymConfig.NetTopRadius;
            float botR = TrainingGymConfig.NetBottomRadius;
            float depth = TrainingGymConfig.NetDepth;
            float rope = TrainingGymConfig.NetRopeRadius;
            float tube = TrainingGymConfig.VisualRimTubeRadius;

            Vector3 Point(int row, int col)
            {
                float t = row / (float)rows;
                float a = (col + (row % 2) * 0.5f) / cols * Mathf.PI * 2f;
                float rad = topR + (botR - topR) * Mathf.Pow(t, 0.85f);
                // Web rest y: -NET.depth*t - RIM.tube - 0.014 (local to rim center).
                float y = -depth * t - tube - 0.014f;
                return new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad);
            }

            var mat = MakeNetMaterial(HexColor(0xecece6), 0.05f, 0.22f);
            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < cols; col++)
                {
                    Vector3 a = Point(row, col);
                    int j0 = col;
                    int j1 = col + (row % 2 == 0 ? -1 : 1);
                    if (j1 < 0) j1 += cols;
                    j1 %= cols;
                    CreateRopeBeam(netRoot, $"NetBeam_{row}_{col}_a", a, Point(row + 1, j0), rope, mat);
                    CreateRopeBeam(netRoot, $"NetBeam_{row}_{col}_b", a, Point(row + 1, j1), rope, mat);
                }
            }
        }

        private static void EnsureVenueChainNet(Transform hoopRoot, VenuePresetKind venue, bool chain)
        {
            // Web syncVenueChainNets: flower / rainforest / christmas only (castle has its own).
            bool wantVenueChain = venue == VenuePresetKind.FlowerCourt
                || venue == VenuePresetKind.Rainforest
                || venue == VenuePresetKind.ChristmasEve;

            var existing = hoopRoot.Find("venueNearChainNet");
            if (!wantVenueChain)
            {
                if (existing != null) existing.gameObject.SetActive(false);
                return;
            }

            if (existing == null)
            {
                var go = new GameObject("venueNearChainNet");
                go.transform.SetParent(hoopRoot, false);
                existing = go.transform;
            }
            existing.position = TrainingGymConfig.HoopCenter;
            existing.gameObject.SetActive(true);

            for (int i = existing.childCount - 1; i >= 0; i--)
            {
                var child = existing.GetChild(i).gameObject;
                if (Application.isPlaying) Object.Destroy(child);
                else Object.DestroyImmediate(child);
            }

            BuildChainLinks(existing, venue);
        }

        private static void EnsureCastleChainVisibility(Transform hoopRoot, VenuePresetKind venue, bool chain)
        {
            // Prefer authored/runtime rustedBasketChain when present (walking castle).
            Transform castleChain = hoopRoot.Find("rustedBasketChain");
            if (castleChain == null)
            {
                var all = hoopRoot.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].name.IndexOf("rustedBasketChain", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        castleChain = all[i];
                        break;
                    }
                }
            }

            if (venue == VenuePresetKind.WalkingCastle)
            {
                if (castleChain == null)
                {
                    var go = new GameObject("rustedBasketChain");
                    go.transform.SetParent(hoopRoot, false);
                    go.transform.position = TrainingGymConfig.HoopCenter;
                    castleChain = go.transform;
                    BuildChainLinks(castleChain, VenuePresetKind.WalkingCastle);
                }
                castleChain.gameObject.SetActive(true);
            }
            else if (castleChain != null)
            {
                castleChain.gameObject.SetActive(false);
            }
        }

        private static void BuildChainLinks(Transform root, VenuePresetKind venue)
        {
            // Approximate Web buildVenueChainBasket: 12 cols × 6 rows spans, two instances per span.
            int cols = TrainingGymConfig.NetCols;
            int rows = TrainingGymConfig.NetRows;
            float topR = TrainingGymConfig.NetTopRadius;
            float botR = TrainingGymConfig.NetBottomRadius;
            float depth = TrainingGymConfig.NetDepth;
            float tube = TrainingGymConfig.VisualRimTubeRadius;

            Color[] palette;
            float roughness;
            float metalness;
            if (venue == VenuePresetKind.FlowerCourt)
            {
                palette = new[] { HexColor(0xaeb5bc), HexColor(0x959ea6), HexColor(0xc4c9ce), HexColor(0x857d75), HexColor(0x7c858e) };
                roughness = 0.46f; metalness = 0.80f;
            }
            else if (venue == VenuePresetKind.ChristmasEve)
            {
                palette = new[] { HexColor(0x868e9b), HexColor(0x9b9e9e), HexColor(0x71777f), HexColor(0xa5a7a7), HexColor(0x616873) };
                roughness = 0.48f; metalness = 0.79f;
            }
            else if (venue == VenuePresetKind.Rainforest)
            {
                palette = new[] { HexColor(0x5c665f), HexColor(0x49524c), HexColor(0x707870), HexColor(0x585348), HexColor(0x3d443f) };
                roughness = 0.62f; metalness = 0.72f;
            }
            else // walking castle rust
            {
                palette = new[] { HexColor(0x6b4a38), HexColor(0x4a3428), HexColor(0x8a6a52), HexColor(0x3a2a22), HexColor(0x7a5a48) };
                roughness = 0.70f; metalness = 0.55f;
            }

            Vector3 Point(int row, int col)
            {
                float t = row / (float)rows;
                float a = (col + (row % 2) * 0.5f) / cols * Mathf.PI * 2f;
                float rad = topR + (botR - topR) * Mathf.Pow(t, 0.85f);
                float y = -depth * t - tube - 0.014f;
                return new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad);
            }

            int linkIndex = 0;
            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < cols; col++)
                {
                    Vector3 a = Point(row, col);
                    int j1 = (col + 1) % cols;
                    Vector3 b = Point(row, j1);
                    Vector3 c = Point(row + 1, col);
                    // Two thick links along each horizontal + diagonal-ish span (Web places 2 instances per span).
                    CreateChainLink(root, $"ChainLink_{linkIndex++}", a, b, palette[linkIndex % palette.Length], roughness, metalness);
                    CreateChainLink(root, $"ChainLink_{linkIndex++}", a, c, palette[linkIndex % palette.Length], roughness, metalness);
                }
            }
        }

        private static void CreateChainLink(Transform parent, string name, Vector3 a, Vector3 b, Color color, float roughness, float metalness)
        {
            Vector3 mid = (a + b) * 0.5f;
            float length = Vector3.Distance(a, b);
            if (length < 1e-4f) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = mid;
            go.transform.up = (b - a).normalized;
            // Web dummy.scale ≈ (.0155, length*.285, .0165) on TorusGeometry unit — capsule approx for EditMode/device read.
            go.transform.localScale = new Vector3(0.0155f * 2f, Mathf.Max(0.01f, length * 0.35f), 0.0165f * 2f);
            DestroyCollider(go);
            var mat = MakeNetMaterial(color, metalness, 1f - roughness);
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void CreateRopeBeam(Transform parent, string name, Vector3 a, Vector3 b, float radius, Material mat)
        {
            Vector3 mid = (a + b) * 0.5f;
            float length = Vector3.Distance(a, b);
            if (length < 1e-4f) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = mid;
            go.transform.up = (b - a).normalized;
            go.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
            DestroyCollider(go);
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void ApplyNetColor(Transform netRoot, Color color, float metallic, float gloss)
        {
            var renderers = netRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var mat = renderers[i].sharedMaterial;
                if (mat == null) continue;
                // Instantiate once so lunar recolor does not leak into shared rope mat of other venues incorrectly.
                mat = Object.Instantiate(mat);
                mat.name = "HoopNet_LookParity";
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
                if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", gloss);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", gloss);
                renderers[i].sharedMaterial = mat;
            }
        }

        private static void SetRendererActive(Transform root, bool visible)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
                renderers[i].enabled = visible;
        }

        private static Material MakeNetMaterial(Color color, float metallic, float gloss)
        {
            var shader = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Diffuse");
            var mat = new Material(shader);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", gloss);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", gloss);
            return mat;
        }

        public static Mesh BuildTorusMesh(float majorR, float minorR, int radialSegs, int tubularSegs)
        {
            var mesh = new Mesh { name = "RimTorusMesh_Visual" };
            int vertCount = (radialSegs + 1) * (tubularSegs + 1);
            var verts = new Vector3[vertCount];
            var norms = new Vector3[vertCount];
            var tris = new int[radialSegs * tubularSegs * 6];
            int v = 0;
            for (int i = 0; i <= radialSegs; i++)
            {
                float u = (i / (float)radialSegs) * Mathf.PI * 2f;
                float cu = Mathf.Cos(u), su = Mathf.Sin(u);
                for (int j = 0; j <= tubularSegs; j++)
                {
                    float w = (j / (float)tubularSegs) * Mathf.PI * 2f;
                    float cw = Mathf.Cos(w), sw = Mathf.Sin(w);
                    float r = majorR + minorR * cw;
                    verts[v] = new Vector3(r * cu, minorR * sw, r * su);
                    norms[v] = new Vector3(cw * cu, sw, cw * su).normalized;
                    v++;
                }
            }
            int t = 0, stride = tubularSegs + 1;
            for (int i = 0; i < radialSegs; i++)
            {
                for (int j = 0; j < tubularSegs; j++)
                {
                    int a = i * stride + j, b = (i + 1) * stride + j, c = (i + 1) * stride + (j + 1), d = i * stride + (j + 1);
                    tris[t++] = a; tris[t++] = b; tris[t++] = d;
                    tris[t++] = b; tris[t++] = c; tris[t++] = d;
                }
            }
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void DestroyCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Object.Destroy(col);
            else Object.DestroyImmediate(col);
        }

        private static Color HexColor(int hex)
        {
            float r = ((hex >> 16) & 0xff) / 255f;
            float g = ((hex >> 8) & 0xff) / 255f;
            float b = (hex & 0xff) / 255f;
            return new Color(r, g, b, 1f);
        }
    }
}
