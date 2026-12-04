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
            }

            if (mainCam == null) mainCam = Camera.main;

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
            // Craft Guide §1.3 & §4.1: Southern California marine layer (#bacad6), Pacific Ocean horizon behind hoop
            Color marineLayer = new Color(0.68f, 0.76f, 0.83f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = marineLayer;
            RenderSettings.fogStartDistance = 9.0f;
            RenderSettings.fogEndDistance = 76.0f;
            RenderSettings.ambientLight = new Color(0.38f, 0.43f, 0.48f);
            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = new Color(0.64f, 0.74f, 0.83f);
            }

            customVenueRoot = new GameObject("Venue_MedCliff");
            customVenueRoot.transform.SetParent(transform, false);

            // Soft afternoon Pacific fill (kept low so it never blows out the maple court with scene key light)
            var sunGo = new GameObject("MedCliffSun");
            sunGo.transform.SetParent(customVenueRoot.transform, false);
            sunGo.transform.rotation = Quaternion.Euler(34f, -38f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.93f, 0.82f);
            sun.intensity = 0.28f;
            sun.shadows = LightShadows.None;

            Material oceanMat = MakeMat(new Color(0.24f, 0.41f, 0.54f), 0.15f, 0.58f);
            Material bluffGrassMat = MakeMat(new Color(0.32f, 0.43f, 0.26f), 0.02f, 0.12f);
            Material cliffRockMat = MakeMat(new Color(0.45f, 0.40f, 0.34f), 0.05f, 0.15f);
            Material curbMat = MakeMat(new Color(0.68f, 0.66f, 0.62f), 0.04f, 0.20f);
            Material railMat = MakeMat(new Color(0.35f, 0.39f, 0.42f), 0.65f, 0.50f);
            Material stuccoMat = MakeMat(new Color(0.84f, 0.79f, 0.71f), 0.02f, 0.18f);
            Material terracottaMat = MakeMat(new Color(0.68f, 0.34f, 0.22f), 0.05f, 0.25f);
            Material windowRecessMat = MakeMat(new Color(0.18f, 0.24f, 0.32f), 0.25f, 0.65f);

            // Vast Pacific Ocean plane far below cliff, fading naturally into marine layer fog
            CreateBox(customVenueRoot.transform, "PacificOcean", new Vector3(0f, -6.5f, -52f), new Vector3(240f, 0.4f, 120f), oceanMat);

            // Coastal grassy bluff & cliff rim surrounding court apron
            CreateBox(customVenueRoot.transform, "CoastalBluffDeck", new Vector3(0f, -0.35f, -2.5f), new Vector3(28f, 0.5f, 22f), bluffGrassMat);
            CreateBox(customVenueRoot.transform, "CliffEdgeRock", new Vector3(0f, -3.4f, -13.6f), new Vector3(34f, 6.2f, 3.2f), cliffRockMat);
            CreateBox(customVenueRoot.transform, "CourtCurbRear", new Vector3(0f, 0.06f, -9.8f), new Vector3(18.5f, 0.16f, 0.45f), curbMat);

            // Low coastal cliffside guardrail behind baseline (preserves open ocean vista behind backboard!)
            CreateBox(customVenueRoot.transform, "CoastalRailTop", new Vector3(0f, 1.02f, -11.4f), new Vector3(22f, 0.06f, 0.06f), railMat);
            CreateBox(customVenueRoot.transform, "CoastalRailMid", new Vector3(0f, 0.58f, -11.4f), new Vector3(22f, 0.05f, 0.05f), railMat);
            for (int i = -5; i <= 5; i++)
                CreateBox(customVenueRoot.transform, $"CoastalPost_{i}", new Vector3(i * 2.1f, 0.52f, -11.4f), new Vector3(0.07f, 1.05f, 0.07f), railMat);

            // Multi-tier Mediterranean coastal pavilion on left bluff flank (3-part silhouette: base + recessed facade + terracotta roof)
            BuildCoastalPavilion(customVenueRoot.transform, new Vector3(-13.8f, -0.1f, -8.5f), 22f, curbMat, stuccoMat, windowRecessMat, terracottaMat);
            // Distant hillside villas on far right flank
            BuildCoastalPavilion(customVenueRoot.transform, new Vector3(15.2f, 0.8f, -12.5f), -18f, curbMat, stuccoMat, windowRecessMat, terracottaMat);
        }

        private void BuildCoastalPavilion(Transform parent, Vector3 pos, float yaw, Material baseMat, Material wallMat, Material winMat, Material roofMat)
        {
            var g = new GameObject("CoastalPavilion");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            // Tier 1: Stone plinth base
            CreateBox(g.transform, "Plinth", new Vector3(0f, 0.35f, 0f), new Vector3(5.6f, 0.70f, 4.2f), baseMat);
            // Tier 2: Stucco facade + recessed window openings
            CreateBox(g.transform, "Wall", new Vector3(0f, 2.05f, 0f), new Vector3(5.0f, 2.70f, 3.6f), wallMat);
            for (int i = -1; i <= 1; i++)
                CreateBox(g.transform, $"Win_{i}", new Vector3(i * 1.45f, 2.15f, 1.82f), new Vector3(0.75f, 1.15f, 0.08f), winMat);
            // Tier 3: Overhanging terracotta cornice & sloped roof silhouette
            CreateBox(g.transform, "Eave", new Vector3(0f, 3.52f, 0f), new Vector3(5.7f, 0.24f, 4.3f), roofMat);
            CreateBox(g.transform, "RoofCrown", new Vector3(0f, 4.02f, 0f), new Vector3(4.2f, 0.78f, 2.9f), roofMat);
        }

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
                if (n.Contains("wall") || n.Contains("ceiling") || n.Contains("beam") || n.Contains("lamp") || n.Contains("rafter") || n.Contains("light") || n.Contains("fixture"))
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
