using System.Collections.Generic;
using AiBA.Bootstrap;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Pack B3 · exclusive overlay polish for the 7 flagship venues.
    /// Does not edit ChristmasWestie / WalkingCastle / Rainforest / ArenaBillboard controllers
    /// (outside this pack's exclusive file domain). Adds sibling detail under a Grk34 root.
    /// Web freeze: 71d3509 / v2.49.16.
    /// </summary>
    public sealed class Grk34FlagshipDetailPolish : MonoBehaviour
    {
        public const string RootName = "GRK34_FlagshipDetailRoot";

        private VenuePresetManager venues;
        private TrainingGymRackRushDriver driver;
        private GameObject overlayRoot;
        private VenuePresetKind builtFor = (VenuePresetKind)(-1);
        private bool built;

        private readonly List<Light> tempoLights = new List<Light>(8);
        private readonly List<float> tempoBaseIntensity = new List<float>(8);
        private readonly List<Transform> tempoSpots = new List<Transform>(8);
        private readonly List<float> tempoBaseYaw = new List<float>(8);
        private float tempoElapsed;

        public bool HasPineSprigs { get; private set; }
        public bool HasWestieFurDetail { get; private set; }
        public bool HasCastlePistons { get; private set; }
        public bool HasCastleBadges { get; private set; }
        public bool HasButterflyVeins { get; private set; }
        public bool HasExtraGodRays { get; private set; }
        public bool HasWebTempoBeams { get; private set; }
        public VenuePresetKind BuiltFor => builtFor;
        public bool IsBuilt => built;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoMount()
        {
            if (FindFirstObjectByType<Grk34FlagshipDetailPolish>() != null) return;
            var host = new GameObject("Grk34FlagshipDetailPolish");
            DontDestroyOnLoad(host);
            host.AddComponent<Grk34FlagshipDetailPolish>();
        }

        private void LateUpdate()
        {
            if (venues == null) venues = FindFirstObjectByType<VenuePresetManager>();
            if (driver == null) driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (venues == null) return;

            var want = venues.ActiveVenue;
            if (!IsFlagship(want))
            {
                if (overlayRoot != null) GrkVenueFxLifecycle.HideRoot(overlayRoot);
                built = false;
                builtFor = (VenuePresetKind)(-1);
                return;
            }

            if (!built || builtFor != want) Rebuild(want);

            bool frozen = GrkVenueFxLifecycle.IsGameplayFrozen(driver);
            if (overlayRoot != null && !overlayRoot.activeSelf) overlayRoot.SetActive(true);
            if (frozen) return;

            tempoElapsed += Time.deltaTime;
            StepWebTempo();
        }

        public static bool IsFlagship(VenuePresetKind kind)
        {
            return kind == VenuePresetKind.Indoor
                || kind == VenuePresetKind.Theater90s
                || kind == VenuePresetKind.LunarCrater
                || kind == VenuePresetKind.FlowerCourt
                || kind == VenuePresetKind.WalkingCastle
                || kind == VenuePresetKind.Rainforest
                || kind == VenuePresetKind.ChristmasEve;
        }

        private void Rebuild(VenuePresetKind kind)
        {
            if (overlayRoot != null) Destroy(overlayRoot);
            tempoLights.Clear();
            tempoBaseIntensity.Clear();
            tempoSpots.Clear();
            tempoBaseYaw.Clear();
            tempoElapsed = 0f;
            HasPineSprigs = HasWestieFurDetail = HasCastlePistons = HasCastleBadges = false;
            HasButterflyVeins = HasExtraGodRays = HasWebTempoBeams = false;

            overlayRoot = new GameObject(RootName);
            overlayRoot.transform.SetParent(transform, false);

            switch (kind)
            {
                case VenuePresetKind.ChristmasEve:
                    BuildChristmasDetails();
                    break;
                case VenuePresetKind.WalkingCastle:
                    BuildCastleDetails();
                    break;
                case VenuePresetKind.Rainforest:
                    BuildRainforestDetails();
                    break;
                case VenuePresetKind.Indoor:
                    BuildArenaWebBeams(false);
                    HookLightShowTempo(false);
                    break;
                case VenuePresetKind.Theater90s:
                    BuildArenaWebBeams(true);
                    HookLightShowTempo(true);
                    break;
            }

            built = true;
            builtFor = kind;
        }

        private void BuildChristmasDetails()
        {
            var tree = FindIncludingInactive("TreePineNeedles_GRK20");
            if (tree != null)
            {
                var sprigs = new GameObject("GRK34_PineNeedleSprigs");
                sprigs.transform.SetParent(overlayRoot.transform, false);
                sprigs.transform.position = tree.transform.position;
                sprigs.transform.rotation = tree.transform.rotation;
                var mf = sprigs.AddComponent<MeshFilter>();
                var mr = sprigs.AddComponent<MeshRenderer>();
                mf.sharedMesh = BuildDenseNeedleMesh();
                var sh = Resources.Load<Shader>("AiBA/Shaders/AiBAChristmasPineNeedle")
                         ?? Shader.Find("AiBA/ChristmasPineNeedle");
                Material mat;
                if (sh != null)
                {
                    mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                    if (mat.HasProperty("_Color"))
                        mat.SetColor("_Color", new Color(0.16f, 0.38f, 0.20f, 1f));
                }
                else
                {
                    mat = new Material(Shader.Find("Standard")) { hideFlags = HideFlags.HideAndDontSave };
                    mat.color = new Color(0.16f, 0.38f, 0.20f, 1f);
                }
                mr.sharedMaterial = mat;
                HasPineSprigs = mf.sharedMesh != null && mf.sharedMesh.vertexCount > 80;
            }

            var westie = FindIncludingInactive("GRK10_ChristmasWestie");
            if (westie == null) return;
            var furRoot = new GameObject("GRK34_WestieFurAndScarf");
            furRoot.transform.SetParent(westie.transform, false);

            var coat = FindMatNamed(westie.transform, "WestieBody_GRK30");
            if (coat == null) coat = NewCoat();
            var oval = Grk30ProceduralSilhouette.OvalBody(1f, 1f, 1f, 10, 7);

            AddMesh(furRoot.transform, "CheekFluffL", oval, new Vector3(-0.10f, 0.25f, 0.28f),
                new Vector3(0.07f, 0.06f, 0.07f), Quaternion.Euler(8f, -18f, 0f), coat);
            AddMesh(furRoot.transform, "CheekFluffR", oval, new Vector3(0.10f, 0.25f, 0.28f),
                new Vector3(0.07f, 0.06f, 0.07f), Quaternion.Euler(8f, 18f, 0f), coat);
            AddMesh(furRoot.transform, "BrowTuft", oval, new Vector3(0f, 0.34f, 0.28f),
                new Vector3(0.10f, 0.04f, 0.06f), Quaternion.identity, coat);
            AddMesh(furRoot.transform, "ChinFluff", oval, new Vector3(0f, 0.20f, 0.30f),
                new Vector3(0.07f, 0.04f, 0.06f), Quaternion.identity, coat);

            var highlight = NewStd(new Color(0.95f, 0.95f, 0.98f), 0.02f, 0.15f);
            var eyeL = westie.transform.Find("WestieHead_GRK30/EyeL")
                       ?? FindDeep(westie.transform, "EyeL");
            var eyeR = westie.transform.Find("WestieHead_GRK30/EyeR")
                       ?? FindDeep(westie.transform, "EyeR");
            if (eyeL != null)
                AddPrimitive(eyeL, "Highlight_GRK34", PrimitiveType.Sphere,
                    new Vector3(-0.2f, 0.25f, 0.35f), Vector3.one * 0.28f, highlight);
            if (eyeR != null)
                AddPrimitive(eyeR, "Highlight_GRK34", PrimitiveType.Sphere,
                    new Vector3(-0.2f, 0.25f, 0.35f), Vector3.one * 0.28f, highlight);

            var nose = FindDeep(westie.transform, "WestieNose");
            if (nose != null)
            {
                var wet = NewStd(new Color(0.18f, 0.14f, 0.14f), 0.85f, 0.12f);
                AddPrimitive(nose, "WetHighlight_GRK34", PrimitiveType.Sphere,
                    new Vector3(0f, 0.15f, 0.35f), Vector3.one * 0.28f, wet);
            }

            var scarf = FindDeep(westie.transform, "WestieScarf");
            var tartan = NewStd(new Color(0.62f, 0.10f, 0.14f), 0.08f, 0.55f);
            var cream = NewStd(new Color(0.85f, 0.78f, 0.62f), 0.08f, 0.6f);
            Transform scarfParent = scarf != null ? scarf.parent : westie.transform;
            AddPrimitive(scarfParent, "ScarfKnot_GRK34", PrimitiveType.Sphere,
                new Vector3(0.07f, 0.20f, 0.22f), new Vector3(0.07f, 0.06f, 0.07f), tartan);
            AddPrimitive(scarfParent, "ScarfTailA_GRK34", PrimitiveType.Cube,
                new Vector3(0.09f, 0.12f, 0.20f), new Vector3(0.035f, 0.14f, 0.02f), tartan);
            AddPrimitive(scarfParent, "ScarfTailB_GRK34", PrimitiveType.Cube,
                new Vector3(0.12f, 0.10f, 0.18f), new Vector3(0.03f, 0.16f, 0.018f), cream);

            HasWestieFurDetail = true;
        }

        private void BuildCastleDetails()
        {
            var pistons = new GameObject("GRK34_CastleLegPistons");
            pistons.transform.SetParent(overlayRoot.transform, false);
            var brass = NewStd(new Color(0.72f, 0.55f, 0.28f), 0.65f, 0.35f);
            var iron = NewStd(new Color(0.28f, 0.28f, 0.30f), 0.25f, 0.55f);
            int pistonCount = 0;
            var all = FindObjectsByType<Transform>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                if (t == null) continue;
                string n = t.name;
                bool knee = n.IndexOf("kneeJoint", System.StringComparison.OrdinalIgnoreCase) >= 0;
                bool foot = n.IndexOf("clawFoot", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (!knee && !foot) continue;
                float scale = foot ? 0.22f : 0.32f;
                for (int s = -1; s <= 1; s += 2)
                {
                    var rod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    rod.name = "HydraulicRod_GRK34";
                    rod.transform.SetParent(t, false);
                    rod.transform.localPosition = new Vector3(s * (foot ? 0.35f : 0.45f), 0f, 0.05f);
                    rod.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    rod.transform.localScale = new Vector3(scale * 0.35f, scale * 1.1f, scale * 0.35f);
                    StripCollider(rod);
                    rod.GetComponent<MeshRenderer>().sharedMaterial = s > 0 ? brass : iron;
                    pistonCount++;
                    var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    ring.name = "RivetRing_GRK34";
                    ring.transform.SetParent(rod.transform, false);
                    ring.transform.localPosition = new Vector3(0f, 0.6f, 0f);
                    ring.transform.localScale = new Vector3(1.35f, 0.12f, 1.35f);
                    StripCollider(ring);
                    ring.GetComponent<MeshRenderer>().sharedMaterial = brass;
                }
            }
            HasCastlePistons = pistonCount >= 2;

            var badges = new GameObject("GRK34_CastleBadges");
            badges.transform.SetParent(overlayRoot.transform, false);
            Vector3 hull = EstimateCastleHull();
            PlaceGearBadge(badges.transform, hull + new Vector3(-6.5f, 8.5f, -2.0f), "Port");
            PlaceGearBadge(badges.transform, hull + new Vector3(6.5f, 8.2f, -1.6f), "Starboard");
            HasCastleBadges = true;
        }

        private void PlaceGearBadge(Transform parent, Vector3 pos, string tag)
        {
            var brass = NewStd(new Color(0.78f, 0.62f, 0.28f), 0.7f, 0.28f);
            var iron = NewStd(new Color(0.22f, 0.20f, 0.18f), 0.2f, 0.6f);
            var copper = NewStd(new Color(0.62f, 0.34f, 0.18f), 0.45f, 0.4f);
            var root = new GameObject("HullBadge_" + tag + "_GRK34");
            root.transform.SetParent(parent, true);
            root.transform.position = pos;
            root.transform.LookAt(new Vector3(0f, pos.y, -8f));

            var plate = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plate.name = "Plate";
            plate.transform.SetParent(root.transform, false);
            plate.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            plate.transform.localScale = new Vector3(2.4f, 0.08f, 2.4f);
            StripCollider(plate);
            plate.GetComponent<MeshRenderer>().sharedMaterial = iron;

            var gear = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            gear.name = "Gear";
            gear.transform.SetParent(root.transform, false);
            gear.transform.localPosition = new Vector3(0f, 0f, 0.08f);
            gear.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            gear.transform.localScale = new Vector3(1.55f, 0.12f, 1.55f);
            StripCollider(gear);
            gear.GetComponent<MeshRenderer>().sharedMaterial = brass;

            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f;
                var tooth = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tooth.name = "Tooth_" + i;
                tooth.transform.SetParent(root.transform, false);
                tooth.transform.localRotation = Quaternion.Euler(0f, a, 0f);
                tooth.transform.localPosition = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 0.85f);
                tooth.transform.localPosition += new Vector3(0f, 0f, 0.08f);
                tooth.transform.localScale = new Vector3(0.28f, 0.16f, 0.38f);
                StripCollider(tooth);
                tooth.GetComponent<MeshRenderer>().sharedMaterial = brass;
            }

            var gem = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            gem.name = "Hub";
            gem.transform.SetParent(root.transform, false);
            gem.transform.localPosition = new Vector3(0f, 0f, 0.18f);
            gem.transform.localScale = Vector3.one * 0.55f;
            StripCollider(gem);
            gem.GetComponent<MeshRenderer>().sharedMaterial = copper;
        }

        private Vector3 EstimateCastleHull()
        {
            var all = FindObjectsByType<Transform>(FindObjectsSortMode.None);
            Vector3 acc = new Vector3(0f, 10f, 4f);
            int n = 0;
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                if (t == null) continue;
                string nme = t.name.ToLowerInvariant();
                if (nme.Contains("walkingcastle") || nme.Contains("forgedshell")
                    || nme.Contains("upperworks") || nme.Contains("castlehull"))
                {
                    acc += t.position;
                    n++;
                }
            }
            return n > 0 ? acc / n : new Vector3(0f, 10f, 6f);
        }

        private void BuildRainforestDetails()
        {
            var wingMesh = BuildVeinedWingMesh();
            var veinMat = new Material(Shader.Find("Standard")) { hideFlags = HideFlags.HideAndDontSave };
            veinMat.color = new Color(0.95f, 0.45f, 0.18f, 0.85f);
            EnableFade(veinMat, new Color(0.95f, 0.45f, 0.18f, 0.85f));
            int wings = 0;
            var all = FindObjectsByType<Transform>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                if (t == null) continue;
                if (t.name != "WingL" && t.name != "WingR") continue;
                if (t.root != null && t.root.name.IndexOf("GRK11", System.StringComparison.Ordinal) < 0
                    && (t.parent == null || t.parent.parent == null
                        || t.parent.parent.name.IndexOf("Butterfly", System.StringComparison.Ordinal) < 0))
                {
                    // still accept GRK11 butterfly wings even if root renamed
                    if (t.parent == null || t.parent.name.IndexOf("Butterfly", System.StringComparison.Ordinal) < 0)
                        continue;
                }
                var go = new GameObject("VeinedWing_GRK34");
                go.transform.SetParent(t, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = new Vector3(1.15f, 1.15f, 1f);
                var mf = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                mf.sharedMesh = wingMesh;
                mr.sharedMaterial = veinMat;
                wings++;
            }
            HasButterflyVeins = wings >= 2;

            var shafts = FindIncludingInactive("GRK11_CanopyGodRays");
            var beamSh = Resources.Load<Shader>("AiBA/Shaders/RainforestCanopyGodRay")
                         ?? Shader.Find("AiBA/RainforestCanopyGodRay");
            if (shafts != null && beamSh != null)
            {
                var mat = new Material(beamSh) { hideFlags = HideFlags.HideAndDontSave };
                if (mat.HasProperty("_Strength")) mat.SetFloat("_Strength", 0.16f);
                Vector3[] extra =
                {
                    new Vector3(-9.5f, 14.5f, 6.5f),
                    new Vector3(8.8f, 13.8f, 4.2f)
                };
                Vector3[] tips =
                {
                    new Vector3(-4.2f, 6.8f, 1.5f),
                    new Vector3(3.6f, 6.6f, 0.8f)
                };
                for (int i = 0; i < extra.Length; i++)
                {
                    var go = new GameObject("GRK34_GodRay_" + i);
                    go.transform.SetParent(overlayRoot.transform, true);
                    Vector3 a = extra[i], b = tips[i];
                    Vector3 mid = (a + b) * 0.5f;
                    float len = Vector3.Distance(a, b);
                    go.transform.position = mid;
                    go.transform.up = (a - b).normalized;
                    go.transform.localScale = new Vector3(1.1f, len * 0.5f, 1.1f);
                    var mf = go.AddComponent<MeshFilter>();
                    var mr = go.AddComponent<MeshRenderer>();
                    mf.sharedMesh = MakeCylinder(16);
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                HasExtraGodRays = true;
            }
        }

        private void BuildArenaWebBeams(bool theater)
        {
            var sh = Resources.Load<Shader>("AiBA/Shaders/ArenaVolumetricBeam")
                     ?? Shader.Find("AiBA/ArenaVolumetricBeam");
            if (sh == null) return;
            var mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            if (mat.HasProperty("_Strength")) mat.SetFloat("_Strength", theater ? 0.105f : 0.068f);

            // Exact from/to specs from src/rendering/environments.js (frozen 71d3509).
            Vector3[] from, to;
            float[] topR, botR;
            if (theater)
            {
                from = new[] { new Vector3(0f, 16.5f, -4.5f), new Vector3(-5.8f, 16.2f, 1.2f), new Vector3(5.8f, 16.2f, 1.2f) };
                to = new[] { new Vector3(0f, 0.5f, -8.0f), new Vector3(-1.8f, 0.5f, -3.6f), new Vector3(1.8f, 0.5f, -3.6f) };
                topR = new[] { 1.4f, 1.3f, 1.3f };
                botR = new[] { 5.4f, 5.2f, 5.2f };
            }
            else
            {
                from = new[] { new Vector3(0f, 17.5f, -4.2f), new Vector3(4.8f, 17.2f, 2.2f) };
                to = new[] { new Vector3(0f, 0.6f, -8.0f), new Vector3(0.6f, 0.6f, -3.2f) };
                topR = new[] { 1.6f, 1.5f };
                botR = new[] { 6.0f, 5.8f };
            }

            var group = new GameObject(theater ? "GRK34_TheaterWebBeams" : "GRK34_IndoorWebBeams");
            group.transform.SetParent(overlayRoot.transform, false);
            for (int i = 0; i < from.Length; i++)
            {
                var go = new GameObject("WebBeam_" + i);
                go.transform.SetParent(group.transform, true);
                Vector3 a = from[i], b = to[i];
                Vector3 mid = (a + b) * 0.5f;
                Vector3 dir = b - a;
                float len = dir.magnitude;
                go.transform.position = mid;
                go.transform.rotation = Quaternion.FromToRotation(Vector3.up, -dir.normalized);
                var mf = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                mf.sharedMesh = MakeTaperedCylinder(18, topR[i], botR[i], len);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            HasWebTempoBeams = true;
        }

        private void HookLightShowTempo(bool theater)
        {
            string rootName = theater ? "GRK06_TheaterLightShow" : "GRK06_IndoorLightShow";
            var show = FindIncludingInactive(rootName);
            if (show == null) return;
            var lights = show.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null || lights[i].type != LightType.Spot) continue;
                tempoLights.Add(lights[i]);
                tempoBaseIntensity.Add(lights[i].intensity);
                tempoSpots.Add(lights[i].transform);
                tempoBaseYaw.Add(lights[i].transform.eulerAngles.y);
            }
        }

        private void StepWebTempo()
        {
            // Web volumetric beams use slow dust wisps at 0.35 / 0.22 Hz (environments.js).
            // GRK-06 sweeping spots are much faster (≈1.6 / 9 / 11). Retarget in LateUpdate.
            for (int i = 0; i < tempoLights.Count; i++)
            {
                var l = tempoLights[i];
                if (l == null) continue;
                float wisp = 0.82f + 0.18f * Mathf.Sin(tempoElapsed * 0.35f + i * 1.1f)
                             * Mathf.Cos(tempoElapsed * 0.22f + i);
                l.intensity = tempoBaseIntensity[i] * Mathf.Clamp(wisp, 0.65f, 1.15f);
                if (i < tempoSpots.Count && tempoSpots[i] != null)
                {
                    float sweep = Mathf.Sin(tempoElapsed * 0.35f + i * 0.9f) * 10f;
                    float pitch = 70f + Mathf.Sin(tempoElapsed * 0.22f + i) * 3f;
                    var e = tempoSpots[i].eulerAngles;
                    tempoSpots[i].rotation = Quaternion.Euler(pitch, tempoBaseYaw[i] + sweep, e.z);
                }
            }
        }

        private static Mesh BuildDenseNeedleMesh()
        {
            var verts = new List<Vector3>(1024);
            var norms = new List<Vector3>(1024);
            var uvs = new List<Vector2>(1024);
            var tris = new List<int>(2048);
            const int layers = 14;
            for (int layer = 0; layer < layers; layer++)
            {
                float y = 0.35f + layer * 0.32f;
                float radius = 1.55f - layer * 0.09f;
                int count = 10 + (layer % 3);
                for (int i = 0; i < count; i++)
                {
                    float a = (i + (layer % 2) * 0.5f) / count * Mathf.PI * 2f;
                    Vector3 dir = new Vector3(Mathf.Cos(a), -0.35f, Mathf.Sin(a)).normalized;
                    Vector3 baseP = new Vector3(Mathf.Cos(a) * radius * 0.15f, y, Mathf.Sin(a) * radius * 0.15f);
                    Vector3 tip = baseP + dir * (0.55f + (layer % 2) * 0.08f);
                    Vector3 side = Vector3.Cross(dir, Vector3.up);
                    if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                    side = side.normalized * 0.045f;
                    int v = verts.Count;
                    verts.Add(baseP - side);
                    verts.Add(baseP + side);
                    verts.Add(tip);
                    Vector3 n = Vector3.Cross(side * 2f, tip - baseP).normalized;
                    norms.Add(n); norms.Add(n); norms.Add(n);
                    uvs.Add(new Vector2(0f, 0f));
                    uvs.Add(new Vector2(1f, 0f));
                    uvs.Add(new Vector2(0.5f, 1f));
                    tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                    tris.Add(v); tris.Add(v + 2); tris.Add(v + 1);
                }
            }
            var mesh = new Mesh { name = "GRK34_DensePineNeedles" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildVeinedWingMesh()
        {
            // Two-lobe wing with midrib, in local XY, facing +Z.
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            void Add(Vector3 p, Vector2 uv)
            {
                verts.Add(p);
                norms.Add(Vector3.forward);
                uvs.Add(uv);
            }
            // lobe 1 (fore)
            int o = 0;
            Add(Vector3.zero, new Vector2(0.5f, 0.5f));
            const int seg = 10;
            for (int i = 0; i <= seg; i++)
            {
                float t = i / (float)seg;
                float ang = Mathf.Lerp(-0.2f, Mathf.PI * 0.95f, t);
                float r = 0.55f * (0.75f + 0.25f * Mathf.Sin(t * Mathf.PI));
                Add(new Vector3(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r * 0.85f, 0f),
                    new Vector2(0.5f + 0.5f * Mathf.Cos(ang), 0.5f + 0.5f * Mathf.Sin(ang)));
            }
            for (int i = 0; i < seg; i++)
            {
                tris.Add(o); tris.Add(o + 1 + i); tris.Add(o + 2 + i);
                tris.Add(o); tris.Add(o + 2 + i); tris.Add(o + 1 + i);
            }
            // midrib quad
            int r0 = verts.Count;
            Add(new Vector3(-0.02f, -0.02f, 0.005f), new Vector2(0f, 0f));
            Add(new Vector3(0.02f, -0.02f, 0.005f), new Vector2(1f, 0f));
            Add(new Vector3(0.02f, 0.55f, 0.005f), new Vector2(1f, 1f));
            Add(new Vector3(-0.02f, 0.55f, 0.005f), new Vector2(0f, 1f));
            tris.Add(r0); tris.Add(r0 + 1); tris.Add(r0 + 2);
            tris.Add(r0); tris.Add(r0 + 2); tris.Add(r0 + 3);
            tris.Add(r0); tris.Add(r0 + 2); tris.Add(r0 + 1);
            tris.Add(r0); tris.Add(r0 + 3); tris.Add(r0 + 2);

            var mesh = new Mesh { name = "GRK34_VeinedWing" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh MakeCylinder(int seg)
        {
            return MakeTaperedCylinder(seg, 0.5f, 0.5f, 2f);
        }

        private static Mesh MakeTaperedCylinder(int seg, float topR, float botR, float height)
        {
            var verts = new List<Vector3>(seg * 2);
            var norms = new List<Vector3>(seg * 2);
            var uvs = new List<Vector2>(seg * 2);
            var tris = new List<int>(seg * 6);
            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg;
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts.Add(new Vector3(c * botR, -height * 0.5f, s * botR));
                verts.Add(new Vector3(c * topR, height * 0.5f, s * topR));
                var n = new Vector3(c, 0f, s).normalized;
                norms.Add(n); norms.Add(n);
                uvs.Add(new Vector2(u, 0f));
                uvs.Add(new Vector2(u, 1f));
                if (i < seg)
                {
                    int v = i * 2;
                    tris.Add(v); tris.Add(v + 1); tris.Add(v + 2);
                    tris.Add(v + 1); tris.Add(v + 3); tris.Add(v + 2);
                }
            }
            var mesh = new Mesh { name = "GRK34_TaperedCylinder" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddMesh(Transform parent, string name, Mesh mesh, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void AddPrimitive(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = localScale;
            StripCollider(go);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void StripCollider(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var f = FindDeep(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        private static Material FindMatNamed(Transform root, string name)
        {
            var t = FindDeep(root, name);
            if (t == null) return null;
            var mr = t.GetComponent<MeshRenderer>();
            return mr != null ? mr.sharedMaterial : null;
        }

        private static Material NewCoat() => NewStd(new Color(0.93f, 0.92f, 0.88f), 0.08f, 0.7f);

        private static Material NewStd(Color c, float metallic, float smooth)
        {
            var mat = new Material(Shader.Find("Standard")) { hideFlags = HideFlags.HideAndDontSave };
            mat.color = c;
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smooth);
            return mat;
        }


        private static GameObject FindIncludingInactive(string name)
        {
            var all = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == name)
                    return all[i].gameObject;
            }
            return null;
        }

        private static void EnableFade(Material mat, Color c)
        {
            mat.SetFloat("_Mode", 3f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000;
            mat.color = c;
        }
    }
}
