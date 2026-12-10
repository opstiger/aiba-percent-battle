using System.Collections.Generic;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    public enum VenuePresetKind
    {
        Indoor = 0,
        Theater90s = 1,
        MedCliff = 2,
        TokyoRooftop = 3,
        ShonanCoast = 4,
        BeachSunset = 5,
        LunarCrater = 6,
        RainyCourt = 7,
        ArcticSnow = 8,
        SpanishQuarter = 9,
        ViceStreet = 10,
        FlowerCourt = 11,
        WalkingCastle = 12,
        Rainforest = 13,
        ChristmasEve = 14
    }

    /// <summary>
    /// UNI-06 Wave-1 venue preset manager supporting Indoor, Theater 90s, LA Coastal Cliff,
    /// and Tokyo Rooftop Night in TrainingGym, strictly following docs/AESTHETICS_AND_CRAFT_GUIDE.md
    /// (continuous atmospheric fog, multi-tier silhouettes, clean backboard negative space, clean disposal).
    /// </summary>
    public sealed class VenuePresetManager : MonoBehaviour, AiBA.Bootstrap.ITrainingGymVenueProgress
    {
        private readonly List<GameObject> indoorShellObjects = new List<GameObject>();
        private readonly List<Material> venueMaterials = new List<Material>();
        private readonly List<Texture2D> venueTextures = new List<Texture2D>();
        private readonly List<Mesh> venueMeshes = new List<Mesh>();
        private GameObject customVenueRoot;
        private IndoorArenaAtmosphere indoorArena;
        private Camera mainCam;
        private bool shellCached;
        private Light progressionSun;
        private long progressionRunId;

        public VenuePresetKind ActiveVenue { get; private set; } = VenuePresetKind.Indoor;

        public string ActiveVenueLabel => ActiveVenue switch
        {
            VenuePresetKind.Theater90s => "Theater 90s",
            VenuePresetKind.MedCliff => "LA Coastal Cliff",
            VenuePresetKind.TokyoRooftop => "Tokyo Night",
            VenuePresetKind.ShonanCoast => "Shonan Coast",
            VenuePresetKind.BeachSunset => "Vice Beach Sunset",
            VenuePresetKind.LunarCrater => "Lunar Crater",
            VenuePresetKind.RainyCourt => "Kyoto Rain Alley",
            VenuePresetKind.ArcticSnow => "Arctic Aurora",
            VenuePresetKind.SpanishQuarter => "Spanish Old Quarter",
            VenuePresetKind.ViceStreet => "Vice City Street",
            VenuePresetKind.FlowerCourt => "Tianshan Meadow",
            VenuePresetKind.WalkingCastle => "Walking Castle",
            VenuePresetKind.Rainforest => "Tropical Rainforest",
            VenuePresetKind.ChristmasEve => "Christmas Eve",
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
            // Cycle all 6 code-level 1:1 venues (skipping TokyoRooftop blockout)
            VenuePresetKind next = ActiveVenue switch
            {
                VenuePresetKind.Indoor => VenuePresetKind.Theater90s,
                VenuePresetKind.Theater90s => VenuePresetKind.MedCliff,
                VenuePresetKind.MedCliff => VenuePresetKind.TokyoRooftop,
                VenuePresetKind.TokyoRooftop => VenuePresetKind.ShonanCoast,
                VenuePresetKind.ShonanCoast => VenuePresetKind.BeachSunset,
                VenuePresetKind.BeachSunset => VenuePresetKind.LunarCrater,
                VenuePresetKind.LunarCrater => VenuePresetKind.RainyCourt,
                VenuePresetKind.RainyCourt => VenuePresetKind.ArcticSnow,
                VenuePresetKind.ArcticSnow => VenuePresetKind.SpanishQuarter,
                VenuePresetKind.SpanishQuarter => VenuePresetKind.ViceStreet,
                VenuePresetKind.ViceStreet => VenuePresetKind.FlowerCourt,
                VenuePresetKind.FlowerCourt => VenuePresetKind.WalkingCastle,
                VenuePresetKind.WalkingCastle => VenuePresetKind.Rainforest,
                VenuePresetKind.Rainforest => VenuePresetKind.ChristmasEve,
                _ => VenuePresetKind.Indoor
            };
            ApplyVenue(next);
        }

        public void ApplyVenue(VenuePresetKind preset)
        {
            CacheIndoorShell();
            ActiveVenue = preset;
            var progressionKey = GameObject.Find("OverheadKeyLight");
            progressionSun = progressionKey != null ? progressionKey.GetComponent<Light>() : null;
            ClearCustomVenue();

            bool isIndoor = preset == VenuePresetKind.Indoor || preset == VenuePresetKind.Theater90s;
            SetIndoorShellActive(false); // 1:1 curved stadium bowl & outdoor venues replace the small demo walls

            if (indoorArena == null) indoorArena = FindFirstObjectByType<IndoorArenaAtmosphere>();
            if (indoorArena != null)
            {
                indoorArena.BuildIfNeeded();
                indoorArena.SetArenaVisible(isIndoor);
                var refl = indoorArena.GetComponent<PlanarFloorReflection>();
                if (refl != null && !isIndoor) refl.SetEnabled(false, 0f);
            }
            if (!isIndoor)
            {
                // Restore default floor renderers before outdoor venue decides whether to hide them (A+ venues hide them)
                var fl = GameObject.Find("MapleCourtFloor");
                if (fl != null && fl.TryGetComponent<Renderer>(out var fr)) fr.enabled = true;
                var ap = GameObject.Find("GymApronFloor");
                if (ap != null && ap.TryGetComponent<Renderer>(out var ar)) ar.enabled = true;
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
                case VenuePresetKind.ShonanCoast:
                    BuildShonanCoastVenue();
                    break;
                case VenuePresetKind.BeachSunset:
                    BuildBeachSunsetVenue();
                    break;
                case VenuePresetKind.LunarCrater:
                    BuildLunarCraterVenue();
                    break;
                case VenuePresetKind.RainyCourt:
                    BuildRainyCourtVenue();
                    break;
                case VenuePresetKind.ArcticSnow:
                    BuildArcticSnowVenue();
                    break;
                case VenuePresetKind.SpanishQuarter:
                    BuildSpanishQuarterVenue();
                    break;
                case VenuePresetKind.ViceStreet:
                    BuildViceStreetVenue();
                    break;
                case VenuePresetKind.FlowerCourt:
                    BuildFlowerCourtVenue();
                    break;
                case VenuePresetKind.WalkingCastle:
                    BuildWalkingCastleVenue();
                    break;
                case VenuePresetKind.Rainforest:
                    BuildRainforestVenue();
                    break;
                case VenuePresetKind.ChristmasEve:
                    BuildChristmasEveVenue();
                    break;
            }
            ApplyVenueBackboardStyle(preset);
            // U-LOOK-01: unique rim/net/chain visual writer (after backboard/stand pose).
            HoopLookParity.Apply(preset);
            BasketballFactory.UpgradeSceneBalls();
        }

        public VenuePhysicsProfile GetActivePhysicsProfile()
        {
            string vid = ActiveVenue switch
            {
                VenuePresetKind.Indoor => "indoor",
                VenuePresetKind.Theater90s => "theater90s",
                VenuePresetKind.RainyCourt => "rainyCourt",
                VenuePresetKind.ChristmasEve => "christmasEve",
                VenuePresetKind.ArcticSnow => "arcticSnow",
                VenuePresetKind.LunarCrater => "lunarCrater",
                _ => "outdoorSunny"
            };
            return CourtPhysicsModifiers.ForVenueId(vid);
        }

        /// <summary>
        /// Score-driven dynamic venue evolution (0..1):
        /// - FlowerCourt: clears alpine mist into golden alpenglow ("拨开云雾见日照金山")
        /// - BeachSunset: sunset pink/gold -> deep Miami neon purple night
        /// - Rainforest: golden afternoon sunbeams -> twilight firefly canopy
        /// - ChristmasEve: twilight -> glowing starry Christmas night
        /// - LunarCrater: subtle solar eclipse deepening
        /// </summary>
        public void SyncRunProgress(AiBA.Bootstrap.RackRushSession session, bool inMenu)
        {
            long runId = session != null && !inMenu ? session.Current.runId : 0;
            if (runId != progressionRunId)
            {
                if (customVenueRoot != null)
                {
                    if (customVenueRoot.TryGetComponent<ProgressiveVenuesEvolutionController>(out var evolution)) evolution.ResetOnSwitch();
                    if (customVenueRoot.TryGetComponent<WalkingCastleAtmosphereController>(out var castle)) castle.ResetOnSwitch();
                }
                progressionRunId = runId;
            }
            float progress = VenueRunProgress.Evaluate(session, ActiveVenue, inMenu);
            ApplyScoreProgression(progress);
            if (customVenueRoot != null && customVenueRoot.TryGetComponent<ProgressiveVenuesEvolutionController>(out var progressive))
                progressive.SetShotProgress(progress, runId == 0 ? 0 : session.Makes);
        }

        public void ApplyScoreProgression(float progress01)
        {
            float t = Mathf.Clamp01(progress01);
            switch (ActiveVenue)
            {
                case VenuePresetKind.FlowerCourt:
                    SetMeadowProgress(t);
                    if (customVenueRoot != null)
                    {
                        if (customVenueRoot.TryGetComponent<TianshanWeatherController>(out var weather))
                            weather.SetShotProgress(t, Mathf.RoundToInt(t * 12f));
                        if (customVenueRoot.TryGetComponent<TianshanBloomAndDandelionController>(out var bloom))
                            bloom.SetShotProgress(t);
                    }
                    break;
                case VenuePresetKind.BeachSunset:
                    RenderSettings.fogColor = Color.Lerp(new Color(0.76f, 0.56f, 0.62f), new Color(0.18f, 0.10f, 0.28f), t);
                    RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.74f, 0.48f, 0.62f), new Color(0.24f, 0.14f, 0.40f), t) * 0.45f;
                    if (customVenueRoot != null && customVenueRoot.TryGetComponent<ProgressiveVenuesEvolutionController>(out var beachEvo))
                        beachEvo.SetShotProgress(t);
                    break;
                case VenuePresetKind.Rainforest:
                    RenderSettings.fogColor = Color.Lerp(HexColor(0x998c64), HexColor(0x18261e), t);
                    RenderSettings.ambientSkyColor = Color.Lerp(HexColor(0xc6dca0), HexColor(0x284836), t) * 0.42f;
                    if (customVenueRoot != null && customVenueRoot.TryGetComponent<ProgressiveVenuesEvolutionController>(out var rainEvo))
                        rainEvo.SetShotProgress(t);
                    break;
                case VenuePresetKind.ChristmasEve:
                    RenderSettings.fogColor = Color.Lerp(HexColor(0x8897b4), HexColor(0x182438), t);
                    if (customVenueRoot != null && customVenueRoot.TryGetComponent<ProgressiveVenuesEvolutionController>(out var xmasEvo))
                        xmasEvo.SetShotProgress(t);
                    break;
                case VenuePresetKind.LunarCrater:
                    if (progressionSun != null) progressionSun.intensity = Mathf.Lerp(1.95f, 0.95f, t);
                    if (customVenueRoot != null && customVenueRoot.TryGetComponent<ProgressiveVenuesEvolutionController>(out var lunarEvo))
                        lunarEvo.SetShotProgress(t);
                    break;
            }
        }

        // Web BOARD_Z=-8.62; glass board + stand origin. U-HOOP-01 migrate-only.
        private const float WebBoardZ = TrainingGymConfig.BoardZ;

        private static void SetModernBackstopVisible(bool visible)
        {
            var hoop = GameObject.Find("NearHoopAssembly");
            if (hoop == null) return;
            // Include Square* — G1: hide list previously omitted shooter's square leftovers (pseudo double-board).
            string[] parts =
            {
                "ModernBackstopMesh", "VintageBackstopMesh",
                "BackboardGlass", "FrameTop", "FrameBottom", "FrameLeft", "FrameRight",
                "SquareTop", "SquareBottom", "SquareLeft", "SquareRight"
            };
            for (int i = 0; i < parts.Length; i++)
            {
                var t = hoop.transform.Find(parts[i]);
                if (t != null) t.gameObject.SetActive(visible);
            }
            // Wave2: BackstopBaseFallback is never a production stand.
            var legacy = hoop.transform.Find("BackstopBaseFallback");
            if (legacy != null) legacy.gameObject.SetActive(false);
        }

        private static bool UsesCustomBackstop(VenuePresetKind preset)
        {
            // G1 / card: ChristmasEve builds rustic timber but was missing from this list → modern+wood stack.
            return preset == VenuePresetKind.LunarCrater
                || preset == VenuePresetKind.FlowerCourt
                || preset == VenuePresetKind.WalkingCastle
                || preset == VenuePresetKind.Rainforest
                || preset == VenuePresetKind.ChristmasEve;
        }

        private void AlignNearHoopAssemblyToWebBoardZ()
        {
            var hoop = GameObject.Find("NearHoopAssembly");
            if (hoop == null) return;
            float bbZ = WebBoardZ;
            float boardY = TrainingGymConfig.BoardCenter.y; // Web glass center y=3.5
            // Glass + frame (Web BoxGeometry 1.9x1.1 @ y=3.5, z=BOARD_Z). Keep existing Unity sizes; fix pose to Web.
            SetChildPosIfPresent(hoop.transform, "BackboardGlass", new Vector3(0f, boardY, bbZ));
            SetChildPosIfPresent(hoop.transform, "FrameTop", new Vector3(0f, boardY + 0.54f, bbZ));
            SetChildPosIfPresent(hoop.transform, "FrameBottom", new Vector3(0f, boardY - 0.54f, bbZ));
            SetChildPosIfPresent(hoop.transform, "FrameLeft", new Vector3(-0.92f, boardY, bbZ));
            SetChildPosIfPresent(hoop.transform, "FrameRight", new Vector3(0.92f, boardY, bbZ));
            float sqZ = bbZ + 0.025f;
            // Shooter's square: keep prior local offsets relative to glass center (legacy Unity proportions).
            SetChildPosIfPresent(hoop.transform, "SquareTop", new Vector3(0f, boardY + 0.10f, sqZ));
            SetChildPosIfPresent(hoop.transform, "SquareBottom", new Vector3(0f, boardY - 0.36f, sqZ));
            SetChildPosIfPresent(hoop.transform, "SquareLeft", new Vector3(-0.29f, boardY - 0.13f, sqZ));
            SetChildPosIfPresent(hoop.transform, "SquareRight", new Vector3(0.29f, boardY - 0.13f, sqZ));
            // Stand assets: glTF origin under board face, structure extends -Z (SOURCES.md).
            SetChildPosIfPresent(hoop.transform, "ModernBackstopMesh", new Vector3(0f, 0f, bbZ));
            SetChildPosIfPresent(hoop.transform, "VintageBackstopMesh", new Vector3(0f, 0f, bbZ));
            SetChildPosIfPresent(hoop.transform, "BackstopBaseFallback", new Vector3(0f, 0.75f, bbZ - 1.90f));
        }

        private static void SetChildPosIfPresent(Transform parent, string name, Vector3 worldOrLocal)
        {
            var t = parent.Find(name);
            if (t == null) return;
            t.position = worldOrLocal;
        }

        private void EnsureVintageBackstopMesh()
        {
            var hoop = GameObject.Find("NearHoopAssembly");
            if (hoop == null) return;
            if (hoop.transform.Find("VintageBackstopMesh") != null) return;
            var prefab = Resources.Load<GameObject>("AiBA/Models/vintage_backstop");
            if (prefab == null) return;
            var vs = Instantiate(prefab);
            vs.name = "VintageBackstopMesh";
            vs.transform.SetParent(hoop.transform, false);
            vs.transform.position = new Vector3(0f, 0f, WebBoardZ);
            vs.transform.rotation = Quaternion.identity;
            vs.SetActive(false);
        }

        private void ApplyArenaStandStyle(VenuePresetKind preset)
        {
            EnsureVintageBackstopMesh();
            AlignNearHoopAssemblyToWebBoardZ();
            var hoop = GameObject.Find("NearHoopAssembly");
            if (hoop == null) return;
            bool custom = UsesCustomBackstop(preset);
            bool theater = preset == VenuePresetKind.Theater90s;
            var modern = hoop.transform.Find("ModernBackstopMesh");
            var vintage = hoop.transform.Find("VintageBackstopMesh");
            var fallback = hoop.transform.Find("BackstopBaseFallback");
            if (custom)
            {
                if (modern != null) modern.gameObject.SetActive(false);
                if (vintage != null) vintage.gameObject.SetActive(false);
                if (fallback != null) fallback.gameObject.SetActive(false);
                return;
            }
            // Indoor → modern.glb/fbx; Theater90s → vintage.glb/fbx (Web setArenaHoopStyle).
            if (modern != null) modern.gameObject.SetActive(!theater);
            if (vintage != null) vintage.gameObject.SetActive(theater);
            // Wave2: never keep the crude SceneGen box stand — it reads as a residual
            // pillar in front of the glass even when modern/vintage FBX is present.
            if (fallback != null) fallback.gameObject.SetActive(false);
            AiBAWave2RenderParity.HideUnityPlaceholderStanchion();
            if (customVenueRoot != null)
                AiBAWave2RenderParity.HideLegacyHoopStanchionsUnder(customVenueRoot);
        }

        private void ApplyVenueBackboardStyle(VenuePresetKind preset)
        {
            bool customBackstop = UsesCustomBackstop(preset);
            SetModernBackstopVisible(!customBackstop);
            ApplyArenaStandStyle(preset);
            if (customVenueRoot == null) return;
            Vector3 boardCenter = TrainingGymConfig.BoardCenter;

            if (preset == VenuePresetKind.LunarCrater)
            {
                // Web world-places.js lunarBasaltBackboard: rough circular basalt slab (not octagon alloy).
                Material basaltMat = MakeMat(HexColor(0x5a5d63), 0.05f, 0.12f);
                Material trussMat = MakeMat(HexColor(0x88929c), 0.65f, 0.42f);
                Material hazardYellow = MakeMat(HexColor(0xe6b422), 0.15f, 0.35f);
                Material alloyMat = MakeMat(HexColor(0x525860), 0.55f, 0.35f);
                Material lampGlow = MakeEmissiveMat(Color.white, new Color(0.92f, 0.96f, 1f) * 1.6f);

                var slab = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                slab.name = "LunarBasaltBackboard";
                slab.transform.SetParent(customVenueRoot.transform, false);
                // Cylinder Y-up → rotate so face lies in XY (court looks down -Z toward board).
                slab.transform.position = new Vector3(0f, boardCenter.y, boardCenter.z);
                slab.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                // Web outline ~ cos*1.04 / sin*0.72; thickness ~ face(-8.56)-back(-8.79).
                slab.transform.localScale = new Vector3(2.08f, 0.115f, 1.44f);
                DestroyCollider(slab);
                slab.GetComponent<Renderer>().sharedMaterial = basaltMat;

                float[] angs = { 28f, 90f, 152f, 208f, 270f, 332f };
                foreach (float deg in angs)
                {
                    float rad = deg * Mathf.Deg2Rad;
                    Vector3 lp = new Vector3(Mathf.Cos(rad) * 1.02f, boardCenter.y + Mathf.Sin(rad) * 0.78f, boardCenter.z + 0.03f);
                    CreateBox(customVenueRoot.transform, $"LunarLamp_{deg}", lp, new Vector3(0.16f, 0.12f, 0.10f), lampGlow);
                }

                float tz = boardCenter.z - 0.42f;
                CreateBox(customVenueRoot.transform, "LunarTrussPostL", new Vector3(-0.34f, 1.85f, tz), new Vector3(0.08f, 3.6f, 0.08f), trussMat);
                CreateBox(customVenueRoot.transform, "LunarTrussPostR", new Vector3(0.34f, 1.85f, tz), new Vector3(0.08f, 3.6f, 0.08f), trussMat);
                for (int k = 0; k < 5; k++)
                {
                    float cy = 0.65f + k * 0.56f;
                    CreateBox(customVenueRoot.transform, $"LunarTrussCrossA_{k}", new Vector3(0f, cy, tz), new Vector3(0.84f, 0.05f, 0.06f), trussMat).transform.localRotation = Quaternion.Euler(0f, 0f, 38f);
                    CreateBox(customVenueRoot.transform, $"LunarTrussCrossB_{k}", new Vector3(0f, cy, tz), new Vector3(0.84f, 0.05f, 0.06f), trussMat).transform.localRotation = Quaternion.Euler(0f, 0f, -38f);
                }
                CreateBox(customVenueRoot.transform, "LunarHazardBase", new Vector3(0f, 0.36f, tz), new Vector3(1.16f, 0.18f, 0.86f), hazardYellow);
                CreateBox(customVenueRoot.transform, "LunarPedestal", new Vector3(0f, 0.14f, tz), new Vector3(1.24f, 0.28f, 0.94f), alloyMat);
                return;
            }

            bool rusticWood = preset == VenuePresetKind.FlowerCourt || preset == VenuePresetKind.WalkingCastle ||
                              preset == VenuePresetKind.Rainforest || preset == VenuePresetKind.ChristmasEve;
            if (!rusticWood) return;

            Material plankMat = MakeMat(preset == VenuePresetKind.ChristmasEve ? HexColor(0x6d6c68) : HexColor(0x7c766c), 0f, 0.10f);
            Material plankAlt = MakeMat(HexColor(0x6b655c), 0f, 0.10f);
            Material darkSeam = MakeMat(HexColor(0x342e28), 0f, 0.08f);
            Material timberMat = MakeMat(HexColor(0x5a4430), 0f, 0.10f);

            if (preset == VenuePresetKind.Rainforest)
            {
                float[] heights = { 0.88f, 1.06f, 1.22f, 1.32f, 1.22f, 1.06f, 0.88f };
                for (int c = 0; c < heights.Length; c++)
                {
                    float px = (c - 3f) * 0.26f;
                    CreateBox(customVenueRoot.transform, $"RainforestPlank_{c}", new Vector3(px, boardCenter.y + 0.05f, boardCenter.z - 0.02f),
                        new Vector3(0.24f, heights[c], 0.07f), c % 2 == 0 ? plankMat : plankAlt);
                }
                CreateBox(customVenueRoot.transform, "RainforestPost", new Vector3(0f, 1.70f, boardCenter.z - 0.36f), new Vector3(0.24f, 3.4f, 0.24f), timberMat);
            }
            else
            {
                float[] widths = { 1.88f, 2.02f, 1.94f, 2.06f, 1.82f };
                for (int row = 0; row < 5; row++)
                {
                    float y = boardCenter.y - 0.44f + row * 0.22f;
                    CreateBox(customVenueRoot.transform, $"RusticBoardPlank_{row}", new Vector3((row % 2 == 0 ? 0.03f : -0.03f), y, boardCenter.z - 0.02f),
                        new Vector3(widths[row], 0.20f, 0.07f), row % 2 == 0 ? plankMat : plankAlt);
                    CreateBox(customVenueRoot.transform, $"RusticBoardSeam_{row}", new Vector3(0f, y - 0.10f, boardCenter.z + 0.01f),
                        new Vector3(widths[row], 0.02f, 0.06f), darkSeam);
                }

                if (preset == VenuePresetKind.FlowerCourt)
                {
                    float pz = boardCenter.z - 0.34f;
                    var legL = CreateBox(customVenueRoot.transform, "AFrameLegL", new Vector3(-0.46f, 1.68f, pz), new Vector3(0.14f, 3.45f, 0.14f), timberMat);
                    legL.transform.localRotation = Quaternion.Euler(0f, 0f, -9f);
                    var legR = CreateBox(customVenueRoot.transform, "AFrameLegR", new Vector3(0.46f, 1.68f, pz), new Vector3(0.14f, 3.45f, 0.14f), timberMat);
                    legR.transform.localRotation = Quaternion.Euler(0f, 0f, 9f);
                    CreateBox(customVenueRoot.transform, "AFrameBarLow", new Vector3(0f, 0.72f, pz), new Vector3(1.24f, 0.10f, 0.10f), timberMat);
                    CreateBox(customVenueRoot.transform, "AFrameBarMid", new Vector3(0f, 1.65f, pz), new Vector3(0.96f, 0.10f, 0.10f), timberMat);
                    Material baseRockMat = MakeMat(HexColor(0x5c6466), 0f, 0.10f);
                    Mesh rockM = BuildJaggedRockMesh(91);
                    venueMeshes.Add(rockM);
                    for (int s = 0; s < 5; s++)
                    {
                        var st = new GameObject($"BaseStone_{s}");
                        st.transform.SetParent(customVenueRoot.transform, false);
                        st.transform.position = new Vector3(-0.65f + s * 0.32f, 0.14f, pz + (s % 2 == 0 ? 0.18f : -0.14f));
                        st.transform.localScale = new Vector3(0.42f, 0.24f, 0.36f);
                        st.AddComponent<MeshFilter>().sharedMesh = rockM;
                        st.AddComponent<MeshRenderer>().sharedMaterial = baseRockMat;
                    }
                }
                else if (preset == VenuePresetKind.WalkingCastle)
                {
                    float pz = boardCenter.z - 0.34f;
                    CreateBox(customVenueRoot.transform, "CastleHoopPost", new Vector3(0.28f, 1.72f, pz), new Vector3(0.22f, 3.45f, 0.22f), timberMat);
                    var brace = CreateBox(customVenueRoot.transform, "CastleHoopBrace", new Vector3(-0.08f, 1.48f, pz), new Vector3(0.14f, 1.35f, 0.14f), timberMat);
                    brace.transform.localRotation = Quaternion.Euler(0f, 0f, -32f);
                    Material vineMat = MakeMat(HexColor(0x4a7a42), 0f, 0.12f);
                    for (int v = 0; v < 7; v++)
                    {
                        float vy = 0.35f + v * 0.44f;
                        float vx = -0.34f + Mathf.Sin(v * 0.9f) * 0.16f;
                        CreateBox(customVenueRoot.transform, $"CastleVine_{v}", new Vector3(vx, vy, pz + 0.12f), new Vector3(0.10f, 0.48f, 0.08f), vineMat)
                            .transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Cos(v * 0.9f) * 22f);
                    }
                }
                else if (preset == VenuePresetKind.ChristmasEve)
                {
                    // Web christmas-court.js christmasSteelStanchion tube points (local to stand @ BOARD_Z).
                    Material iron = MakeMat(HexColor(0x353d46), 0.72f, 0.44f);
                    Material woodFoot = MakeMat(HexColor(0x604743), 0f, 0.10f);
                    var stand = new GameObject("ChristmasSteelStanchion");
                    stand.transform.SetParent(customVenueRoot.transform, false);
                    stand.transform.position = new Vector3(0f, 0f, boardCenter.z);
                    Vector3[] mainTube =
                    {
                        new Vector3(0.14f, 0.11f, -1.46f),
                        new Vector3(0.13f, 1.15f, -1.38f),
                        new Vector3(0.09f, 2.42f, -1.19f),
                        new Vector3(0f, 3.29f, -0.35f),
                        new Vector3(0f, 3.53f, -0.056f)
                    };
                    Vector3[] braceTube =
                    {
                        new Vector3(0.14f, 0.68f, -1.45f),
                        new Vector3(0.08f, 1.69f, -1.48f),
                        new Vector3(0.01f, 2.68f, -0.67f)
                    };
                    CreatePolylineTube(stand.transform, "ChristmasSteelMain", mainTube, 0.097f, iron);
                    CreatePolylineTube(stand.transform, "ChristmasSteelBrace", braceTube, 0.041f, iron);
                    float footZ = -1.47f; // Web: foot = z - dir*1.47 with dir=1, local to root; stand already at BOARD_Z
                    CreateBox(stand.transform, "ChristmasSteelFoot", new Vector3(0.14f, 0.12f, footZ), new Vector3(0.60f, 0.24f, 0.52f), woodFoot);

                    Material snowCap = MakeMat(HexColor(0xe6eef4), 0f, 0.18f);
                    CreateBox(customVenueRoot.transform, "BackboardSnowCap", new Vector3(0f, boardCenter.y + 0.56f, boardCenter.z), new Vector3(1.92f, 0.14f, 0.18f), snowCap);
                }
            }
        }

        private void CreatePolylineTube(Transform parent, string name, Vector3[] points, float radius, Material mat)
        {
            if (points == null || points.Length < 2) return;
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 a = points[i - 1];
                Vector3 b = points[i];
                Vector3 mid = (a + b) * 0.5f;
                Vector3 delta = b - a;
                float len = delta.magnitude;
                if (len < 1e-4f) continue;
                var seg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                seg.name = name + "_Seg" + (i - 1);
                seg.transform.SetParent(root.transform, false);
                seg.transform.localPosition = mid;
                seg.transform.localRotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
                seg.transform.localScale = new Vector3(radius * 2f, len * 0.5f, radius * 2f);
                DestroyCollider(seg);
                var r = seg.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = mat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }

        private static Mesh BuildJaggedRockMesh(int seed)
        {
            // Sculpted angular low-poly boulder mesh (eliminates smooth sphere rocks!)
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh src = tmp.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] verts = src.vertices;
            int[] tris = src.triangles;
            if (Application.isPlaying) Destroy(tmp);
            else DestroyImmediate(tmp);

            var outVerts = new Vector3[tris.Length];
            var outTris = new int[tris.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 v = verts[i];
                float n1 = Mathf.Sin(v.x * 5.7f + seed) * Mathf.Cos(v.y * 6.3f - seed * 0.5f);
                float n2 = Mathf.Sin(v.z * 7.1f + v.x * 4.3f + seed * 1.3f);
                float d = 0.80f + n1 * 0.18f + n2 * 0.14f;
                verts[i] = new Vector3(v.x * d, v.y * d * (v.y < 0f ? 0.55f : 1.0f), v.z * d);
            }
            for (int i = 0; i < tris.Length; i++)
            {
                outVerts[i] = verts[tris[i]];
                outTris[i] = i;
            }
            var mesh = new Mesh { name = $"JaggedRock_{seed}" };
            mesh.vertices = outVerts;
            mesh.triangles = outTris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildPalmFrondClusterMesh(int frondCount, float radius, float droop)
        {
            // Organic radial tropical frond/leaf blade mesh (replaces smooth sphere canopy blobs in Rainforest!)
            const int segsPerFrond = 5;
            var verts = new List<Vector3>(frondCount * (segsPerFrond + 1) * 2);
            var tris = new List<int>(frondCount * segsPerFrond * 12);

            for (int f = 0; f < frondCount; f++)
            {
                float yaw = (f / (float)frondCount) * Mathf.PI * 2f + (f % 2) * 0.28f;
                float pitch = 0.25f + (f % 3) * 0.14f;
                float len = radius * (0.78f + (f % 3) * 0.12f);
                Vector3 dir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                Vector3 side = new Vector3(-dir.z, 0f, dir.x);

                int baseIdx = verts.Count;
                for (int s = 0; s <= segsPerFrond; s++)
                {
                    float t = s / (float)segsPerFrond;
                    float archY = Mathf.Sin(t * Mathf.PI * 0.72f) * len * pitch - t * t * droop * len;
                    float halfW = Mathf.Sin(t * Mathf.PI) * len * 0.24f + 0.04f;
                    Vector3 center = dir * (t * len) + new Vector3(0f, archY, 0f);
                    verts.Add(center - side * halfW);
                    verts.Add(center + side * halfW);
                }

                for (int s = 0; s < segsPerFrond; s++)
                {
                    int i0 = baseIdx + s * 2;
                    int i1 = i0 + 1;
                    int i2 = i0 + 2;
                    int i3 = i0 + 3;
                    // Double-sided leaf blades
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                    tris.Add(i0); tris.Add(i1); tris.Add(i2);
                    tris.Add(i1); tris.Add(i3); tris.Add(i2);
                }
            }

            var mesh = new Mesh { name = "TropicalFrondCluster" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void ApplyIndoorAtmosphere()
        {
            // U-COLOR-01: Web environments.js indoor fog/bg/ambient hex
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HexColor(0x080a14);
            RenderSettings.fogStartDistance = 4.5f;
            RenderSettings.fogEndDistance = 86f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = HexColor(0x647ab8) * 0.40f;
            RenderSettings.ambientEquatorColor = HexColor(0x7d8eb4) * 0.30f;
            RenderSettings.ambientGroundColor = HexColor(0x4c351d) * 0.40f;
            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = HexColor(0x05070e);
                var grade = mainCam.GetComponent<AiBAFilmicGrade>() ?? mainCam.gameObject.AddComponent<AiBAFilmicGrade>();
                grade.ApplyVenuePreset("indoor");
            }
            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null)
            {
                var sun = keyGo.GetComponent<Light>();
                if (sun != null)
                {
                    sun.color = HexColor(0xffe0b2);
                    sun.intensity = 0.26f; // Web indoor sun.I
                }
            }
            var fillGo = GameObject.Find("ArenaCoolFillLight");
            if (fillGo != null)
            {
                var fill = fillGo.GetComponent<Light>();
                if (fill != null)
                {
                    fill.color = HexColor(0xffe0b8);
                    fill.intensity = 0.25f; // Web camFill
                }
            }
        }

        private void ApplyTheater90sAtmosphere()
        {
            // U-COLOR-01: Web environments.js theater90s fog/bg/ambient
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HexColor(0x233142);
            RenderSettings.fogStartDistance = 2.5f;
            RenderSettings.fogEndDistance = 26.5f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = HexColor(0x3f5472) * 0.24f;
            RenderSettings.ambientEquatorColor = HexColor(0x4a5e78) * 0.15f;
            RenderSettings.ambientGroundColor = HexColor(0x6e4a24) * 0.24f;
            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = HexColor(0x141b27);
                var grade = mainCam.GetComponent<AiBAFilmicGrade>() ?? mainCam.gameObject.AddComponent<AiBAFilmicGrade>();
                grade.ApplyVenuePreset("theater90s");
            }
            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null)
            {
                var sun = keyGo.GetComponent<Light>();
                if (sun != null)
                {
                    sun.color = HexColor(0xffe0b0);
                    sun.intensity = 0.38f; // Web theater sun.I
                }
            }
            var fillGo = GameObject.Find("ArenaCoolFillLight");
            if (fillGo != null)
            {
                var fill = fillGo.GetComponent<Light>();
                if (fill != null)
                {
                    fill.color = HexColor(0xffebc2);
                    fill.intensity = 0.22f; // Web camFill
                }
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
            // Exact code-level 1:1 port of frozen web v2.49.16:
            // src/rendering/environments.js:1086-1102 + src/rendering/world-wonders.js tokyo(s, b)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HexColor(0x13223d);
            RenderSettings.fogStartDistance = 18f;
            RenderSettings.fogEndDistance = 420f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = HexColor(0x6d89bd) * 0.50f;
            RenderSettings.ambientEquatorColor = HexColor(0x8498bd) * 0.38f;
            RenderSettings.ambientGroundColor = HexColor(0x23293a) * 0.48f;

            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = HexColor(0x040916);
                mainCam.farClipPlane = 640f;
            }

            // Crisp warm rooftop floodlight sun (environments.js:1091, X negated)
            Vector3 sunPos = new Vector3(14f, 21f, 8f);
            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null)
            {
                var sun = keyGo.GetComponent<Light>();
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.LookRotation(-sunPos.normalized, Vector3.up);
                    sun.color = HexColor(0xffe8c8);
                    sun.intensity = 1.15f;
                    sun.shadows = LightShadows.Soft;
                    sun.shadowStrength = 0.46f;
                }
            }
            var fillGo = GameObject.Find("ArenaCoolFillLight");
            if (fillGo != null)
            {
                var fill = fillGo.GetComponent<Light>();
                if (fill != null)
                {
                    fill.color = HexColor(0x6d89bd);
                    fill.intensity = 0.22f;
                }
            }

            // Dark slate-navy rooftop court (#252c38) + Tokyo crimson key (#b8382c)
            Texture2D courtTex = CourtTextureGenerator.GenerateTokyoRooftopCourtTexture();
            venueTextures.Add(courtTex);
            Material courtMat = MakeMat(Color.white, 0.08f, 0.46f);
            if (courtMat.HasProperty("_BaseMap")) courtMat.SetTexture("_BaseMap", courtTex);
            if (courtMat.HasProperty("_MainTex")) courtMat.SetTexture("_MainTex", courtTex);
            var floor = GameObject.Find("MapleCourtFloor");
            if (floor != null)
            {
                var r = floor.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = courtMat; r.receiveShadows = true; }
            }
            var apron = GameObject.Find("GymApronFloor");
            if (apron != null)
            {
                Material apronMat = MakeMat(HexColor(0x1d222b), 0.06f, 0.36f);
                var r = apron.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = apronMat; r.receiveShadows = true; }
            }

            customVenueRoot = new GameObject("Venue_TokyoRooftop_1To1");
            customVenueRoot.transform.SetParent(transform, false);

            // 1) Deep Tokyo Night Sky Dome with subtle urban horizon glow
            Shader skyShader = Resources.Load<Shader>("AiBA/Shaders/RainySky") ?? Shader.Find("AiBA/RainySky");
            if (skyShader != null)
            {
                var skyMat = new Material(skyShader);
                skyMat.SetColor("_ZenithColor", HexColor(0x02060e));
                skyMat.SetColor("_MidColor", HexColor(0x0a172b));
                skyMat.SetColor("_HorizonColor", HexColor(0x1b3052));
                venueMaterials.Add(skyMat);
                var skyGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                skyGo.name = "TokyoNightSky";
                skyGo.transform.SetParent(customVenueRoot.transform, false);
                skyGo.transform.position = Vector3.zero;
                skyGo.transform.localScale = Vector3.one * 540f;
                DestroyCollider(skyGo);
                var mr = skyGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = skyMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // 2) Rooftop Concrete Coping, Frameless Tempered Glass Parapet (railH=1.18m) & Red Corner Aviation Beacons
            const float px = 15.6f, zMin = -12.8f, zMax = 24.8f, zMid = 6.0f, zLen = 37.6f, railH = 1.18f;
            Material copingMat = MakeMat(HexColor(0x28303d), 0.25f, 0.30f);
            Material postMat = MakeMat(HexColor(0x3a4454), 0.45f, 0.40f);
            Material railMat = MakeMat(HexColor(0x4c586b), 0.55f, 0.50f);
            Material floodPoleMat = MakeMat(HexColor(0x242b38), 0.40f, 0.35f);
            Material floodGlowMat = MakeEmissiveMat(HexColor(0xfff6e5), HexColor(0xfff2d6) * 1.25f);
            Material redBeaconMat = MakeEmissiveMat(HexColor(0xff2820), HexColor(0xff241a) * 1.6f);

            CreateBox(customVenueRoot.transform, "RooftopAbyssTower", new Vector3(0f, -34.25f, 6f), new Vector3(31.6f, 68.1f, 38.0f), MakeMat(HexColor(0x161b24), 0.2f, 0.2f));
            CreateBox(customVenueRoot.transform, "CopingBack", new Vector3(0f, 0.11f, zMin), new Vector3(px * 2f + 0.4f, 0.24f, 0.38f), copingMat);
            CreateBox(customVenueRoot.transform, "CopingLeft", new Vector3(px, 0.11f, zMid), new Vector3(0.38f, 0.24f, zLen + 0.4f), copingMat);
            CreateBox(customVenueRoot.transform, "CopingRight", new Vector3(-px, 0.11f, zMid), new Vector3(0.38f, 0.24f, zLen + 0.4f), copingMat);

            for (float x = -px; x <= px + 0.05f; x += 3.9f)
                CreateBox(customVenueRoot.transform, $"GlassPostB_{x:F1}", new Vector3(x, 0.68f, zMin), new Vector3(0.07f, 0.96f, 0.07f), postMat);
            for (float z = zMin + 3.8f; z < zMax - 0.5f; z += 3.8f)
            {
                CreateBox(customVenueRoot.transform, $"GlassPostL_{z:F1}", new Vector3(px, 0.68f, z), new Vector3(0.07f, 0.96f, 0.07f), postMat);
                CreateBox(customVenueRoot.transform, $"GlassPostR_{z:F1}", new Vector3(-px, 0.68f, z), new Vector3(0.07f, 0.96f, 0.07f), postMat);
            }
            CreateBox(customVenueRoot.transform, "HandrailBack", new Vector3(0f, railH, zMin), new Vector3(px * 2f + 0.16f, 0.055f, 0.09f), railMat);
            CreateBox(customVenueRoot.transform, "HandrailLeft", new Vector3(px, railH, zMid), new Vector3(0.09f, 0.055f, zLen + 0.16f), railMat);
            CreateBox(customVenueRoot.transform, "HandrailRight", new Vector3(-px, railH, zMid), new Vector3(0.09f, 0.055f, zLen + 0.16f), railMat);

            // Translucent blue-tinted frameless tempered glass parapet
            Material glassMat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Standard"));
            glassMat.color = new Color(0.49f, 0.72f, 0.94f, 0.16f);
            venueMaterials.Add(glassMat);
            CreateBox(customVenueRoot.transform, "GlassPaneBack", new Vector3(0f, 0.68f, zMin), new Vector3(px * 2f - 0.1f, 0.90f, 0.03f), glassMat);
            CreateBox(customVenueRoot.transform, "GlassPaneLeft", new Vector3(px, 0.68f, zMid), new Vector3(0.03f, 0.90f, zLen - 0.1f), glassMat);
            CreateBox(customVenueRoot.transform, "GlassPaneRight", new Vector3(-px, 0.68f, zMid), new Vector3(0.03f, 0.90f, zLen - 0.1f), glassMat);

            // 4 Stadium LED Floodlight Poles (x = ±13.6, z = -11.2 / 22.8, h = 7.6m) + Red Corner Aviation Beacons
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    float lx = sx * 13.6f, lz = sz < 0 ? -11.2f : 22.8f;
                    CreateBox(customVenueRoot.transform, $"FloodPole_{sx}_{sz}", new Vector3(lx, 3.8f, lz), new Vector3(0.22f, 7.6f, 0.22f), floodPoleMat);
                    CreateBox(customVenueRoot.transform, $"FloodHead_{sx}_{sz}", new Vector3(lx - sx * 0.22f, 7.55f, lz), new Vector3(0.55f, 0.26f, 0.78f), floodPoleMat);
                    CreateBox(customVenueRoot.transform, $"FloodLED_{sx}_{sz}", new Vector3(lx - sx * 0.28f, 7.42f, lz), new Vector3(0.42f, 0.14f, 0.66f), floodGlowMat);
                    CreateBox(customVenueRoot.transform, $"AviationBeacon_{sx}_{sz}", new Vector3(sx * (px - 0.1f), 1.38f, sz < 0 ? zMin : zMax), Vector3.one * 0.28f, redBeaconMat);
                }
            }

            // 3) Procedural Illuminated Tokyo Skyscraper Skyline (office ice-cyan + residential amber + mixed neon)
            Material[] facadeMats =
            {
                MakeTokyoFacadeMaterial(0, 101), // Office: ice-cyan / white horizontal bands
                MakeTokyoFacadeMaterial(1, 202), // Residential/Hotel: warm amber / gold scattered lights
                MakeTokyoFacadeMaterial(2, 303)  // Mixed Shibuya/Roppongi neon accents
            };

            var skylineSpecs = new (float x, float z, float w, float h, float d, int style)[]
            {
                // Left dense Roppongi/Shinjuku skyscraper cluster (matching web_tokyorooftop.png!)
                (82f, -110f, 18f, 52f, 16f, 0), (62f, -95f, 16f, 44f, 16f, 1), (46f, -118f, 20f, 68f, 18f, 0),
                (30f, -108f, 17f, 62f, 16f, 0), (16f, -124f, 18f, 48f, 16f, 1), (56f, -145f, 22f, 76f, 20f, 0),
                (38f, -142f, 18f, 72f, 18f, 2), (22f, -86f, 14f, 32f, 14f, 1), (72f, -72f, 16f, 38f, 16f, 2),
                // Center-left & center-right mid-distance towers (leaving crisp gap for glowing Tokyo Tower!)
                (6f, -135f, 14f, 42f, 14f, 0), (-26f, -118f, 16f, 50f, 16f, 1), (-42f, -105f, 18f, 56f, 18f, 0),
                (-58f, -120f, 20f, 62f, 18f, 2), (-74f, -102f, 18f, 48f, 16f, 0), (-36f, -148f, 22f, 68f, 20f, 1),
                (-52f, -144f, 18f, 58f, 18f, 0), (-18f, -92f, 13f, 30f, 13f, 2), (-86f, -82f, 18f, 42f, 16f, 1),
                // Foreground lower skyline tiers below rooftop edge
                (44f, -68f, 14f, 24f, 14f, 1), (28f, -62f, 12f, 20f, 12f, 0), (-28f, -64f, 14f, 22f, 14f, 2), (-46f, -70f, 15f, 26f, 15f, 1)
            };
            for (int i = 0; i < skylineSpecs.Length; i++)
            {
                var sk = skylineSpecs[i];
                var bldg = CreateBox(customVenueRoot.transform, $"TokyoSkyscraper_{i}", new Vector3(sk.x, sk.h * 0.5f - 28f, sk.z), new Vector3(sk.w, sk.h, sk.d), facadeMats[sk.style % facadeMats.Length]);
                bldg.transform.rotation = Quaternion.Euler(0f, (i % 3 - 1) * 12f, 0f);
                // Rooftop aviation beacon on tall skyscrapers
                if (sk.h >= 56f)
                    CreateBox(customVenueRoot.transform, $"SkyBeacon_{i}", new Vector3(sk.x, sk.h - 27.5f, sk.z), Vector3.one * 0.65f, redBeaconMat);
            }

            // 4) Iconic Illuminated Red-and-White Tokyo Tower just right of the backboard (-11.5, -24, -152)
            BuildIconicTokyoTower(customVenueRoot.transform, new Vector3(-11.5f, -26f, -152f));
        }

        private void BuildIconicTokyoTower(Transform parent, Vector3 basePos)
        {
            Material towerOrange = MakeEmissiveMat(HexColor(0xff5a2c), HexColor(0xff4c1e) * 1.15f);
            Material towerWhite = MakeEmissiveMat(HexColor(0xf8f8ff), HexColor(0xdce8ff) * 1.05f);
            Material deckGlow = MakeEmissiveMat(HexColor(0xfff4d6), HexColor(0xffdf99) * 1.2f);
            Material beaconRed = MakeEmissiveMat(HexColor(0xff2820), HexColor(0xff2018) * 1.6f);

            // 7 alternating tapered red-orange & white sections (matching web_tokyorooftop.png!)
            var tiers = new (float y, float h, float w, bool isOrange)[]
            {
                (8f, 16f, 10.5f, true),
                (22f, 12f, 8.0f, false),
                (33f, 11f, 6.2f, true),
                (43f, 10f, 4.6f, false),
                (52f, 9f, 3.2f, true),
                (60f, 8f, 2.0f, false),
                (69f, 12f, 0.85f, true) // Spire antenna
            };
            for (int i = 0; i < tiers.Length; i++)
            {
                var tr = tiers[i];
                CreateBox(parent, $"TokyoTowerTier_{i}", basePos + Vector3.up * tr.y, new Vector3(tr.w, tr.h, tr.w), tr.isOrange ? towerOrange : towerWhite);
            }
            // Main & Top Observation Decks + Peak Red Beacon
            CreateBox(parent, "TokyoTowerMainDeck", basePos + Vector3.up * 29.5f, new Vector3(8.6f, 2.6f, 8.6f), deckGlow);
            CreateBox(parent, "TokyoTowerTopDeck", basePos + Vector3.up * 55.5f, new Vector3(3.6f, 2.0f, 3.6f), deckGlow);
            CreateBox(parent, "TokyoTowerBeacon", basePos + Vector3.up * 75.8f, Vector3.one * 0.9f, beaconRed);
        }

        private Material MakeTokyoFacadeMaterial(int style, int seed)
        {
            const int w = 256, h = 512;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat
            };
            var px = new Color32[w * h];
            var rng = new System.Random(seed);

            // Steel-blue / slate-navy glass curtain base
            Color32 bgTop = style == 0 ? new Color32(28, 45, 71, 255) : (style == 1 ? new Color32(28, 35, 51, 255) : new Color32(21, 34, 54, 255));
            Color32 bgBot = style == 0 ? new Color32(32, 43, 61, 255) : (style == 1 ? new Color32(38, 36, 42, 255) : new Color32(29, 42, 61, 255));
            for (int y = 0; y < h; y++)
            {
                float t = y / (float)h;
                Color32 rowC = Color32.Lerp(bgBot, bgTop, t);
                for (int x = 0; x < w; x++) px[y * w + x] = rowC;
            }

            // Illuminated office horizontal light bands / amber residential windows
            for (int y = 8; y < h - 8; y += 9)
            {
                if (style == 0)
                {
                    if (rng.NextDouble() < 0.48) continue;
                    int x0 = rng.NextDouble() > 0.72 ? 6 : rng.Next(6, 90);
                    int x1 = rng.NextDouble() > 0.72 ? w - 6 : Mathf.Min(w - 6, x0 + rng.Next(60, 140));
                    double tr = rng.NextDouble();
                    Color32 winC = tr > 0.42 ? new Color32(226, 245, 255, 255) : (tr > 0.20 ? new Color32(255, 226, 153, 255) : new Color32(147, 229, 255, 255));
                    for (int x = x0; x < x1; x += 8)
                    {
                        if (rng.NextDouble() < 0.14) continue;
                        for (int dy = 0; dy < 4 && y + dy < h; dy++)
                            for (int dx = 0; dx < 5 && x + dx < w; dx++)
                                px[(y + dy) * w + (x + dx)] = winC;
                    }
                }
                else
                {
                    for (int x = 8; x < w - 8; x += 10)
                    {
                        if (rng.NextDouble() > 0.36) continue;
                        double tr = rng.NextDouble();
                        Color32 winC = style == 1
                            ? (tr > 0.45 ? new Color32(255, 216, 117, 255) : new Color32(255, 175, 94, 255))
                            : (tr > 0.65 ? new Color32(150, 232, 255, 255) : (tr > 0.30 ? new Color32(255, 228, 168, 255) : new Color32(244, 114, 182, 255)));
                        for (int dy = 0; dy < 4 && y + dy < h; dy++)
                            for (int dx = 0; dx < 6 && x + dx < w; dx++)
                                px[(y + dy) * w + (x + dx)] = winC;
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply(true);
            venueTextures.Add(tex);

            Shader sh = Shader.Find("Unlit/Texture") ?? Shader.Find("Standard");
            var mat = new Material(sh) { mainTexture = tex };
            venueMaterials.Add(mat);
            return mat;
        }

        private void BuildShonanCoastVenue()
        {
            // Exact code-level 1:1 port of frozen web v2.49.16:
            // src/rendering/environments.js lines 1127-1138 + src/rendering/world-places.js shonan(s, b)
            const float WalkZ = -14.4f, RoadZ = -18.0f, PoleZ = -21.0f, RailZ = -23.4f, GuardZ = -26.4f, SeaY = -0.45f, ShoreZ = -40.0f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HexColor(0xd6cfb6);
            RenderSettings.fogStartDistance = 24f;
            RenderSettings.fogEndDistance = 185f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = HexColor(0xbcd6e4) * 0.52f;
            RenderSettings.ambientEquatorColor = HexColor(0xf2e6cf) * 0.42f;
            RenderSettings.ambientGroundColor = HexColor(0x6b6a5c) * 0.48f;

            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = HexColor(0x8fb6cd);
                mainCam.farClipPlane = 320f;
            }

            // Late-summer golden after-school sun from sea side (+X in Unity)
            Vector3 sunPos = new Vector3(34f, 9f, -16f);
            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null)
            {
                var sun = keyGo.GetComponent<Light>();
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.LookRotation(-sunPos.normalized, Vector3.up);
                    sun.color = HexColor(0xffcf8a);
                    sun.intensity = 1.05f;
                    sun.shadows = LightShadows.Soft;
                    sun.shadowStrength = 0.45f;
                }
            }
            var fillGo = GameObject.Find("ArenaCoolFillLight");
            if (fillGo != null)
            {
                var fill = fillGo.GetComponent<Light>();
                if (fill != null)
                {
                    fill.color = HexColor(0xbcd6e4);
                    fill.intensity = 0.22f;
                }
            }

            // Sea-sage schoolyard concrete court (#6d8686) & concrete apron (#9a9e97)
            Texture2D courtTex = CourtTextureGenerator.GenerateShonanCoastCourtTexture();
            venueTextures.Add(courtTex);
            Material courtMat = MakeMat(Color.white, 0f, 0.08f);
            if (courtMat.HasProperty("_BaseMap")) courtMat.SetTexture("_BaseMap", courtTex);
            if (courtMat.HasProperty("_MainTex")) courtMat.SetTexture("_MainTex", courtTex);
            var floor = GameObject.Find("MapleCourtFloor");
            if (floor != null)
            {
                var r = floor.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = courtMat; r.receiveShadows = true; }
            }
            var apron = GameObject.Find("GymApronFloor");
            if (apron != null)
            {
                Material apronMat = MakeMat(HexColor(0x9a9e97), 0f, 0.06f);
                var r = apron.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = apronMat; r.receiveShadows = true; }
            }

            customVenueRoot = new GameObject("Venue_ShonanCoast_1To1");
            customVenueRoot.transform.SetParent(transform, false);

            // Materials
            Material concreteMat = MakeMat(HexColor(0x9a9e97), 0f, 0.08f);
            Material walkMat = MakeMat(HexColor(0x8f938c), 0f, 0.08f);
            Material curbMat = MakeMat(HexColor(0x7c8079), 0f, 0.08f);
            Material railMetal = MakeMat(HexColor(0x9aa39c), 0.35f, 0.30f);
            Material roadMat = MakeMat(HexColor(0x4a4f52), 0f, 0.12f);
            Material roadLineMat = MakeMat(HexColor(0xd8d3bc), 0f, 0.10f);
            Material ballastMat = MakeMat(HexColor(0x6b6459), 0f, 0.06f);
            Material tieMat = MakeMat(HexColor(0x554a3d), 0f, 0.06f);
            Material steelRailMat = MakeMat(HexColor(0x8e9297), 0.55f, 0.45f);
            Material poleMat = MakeMat(HexColor(0x8d8577), 0f, 0.10f);
            Material armMat = MakeMat(HexColor(0x6f675c), 0.1f, 0.15f);
            Material insulatorMat = MakeMat(HexColor(0x51595c), 0.2f, 0.25f);
            Material cableMat = MakeMat(HexColor(0x2f3438), 0.1f, 0.15f);
            Material seaMat = MakeMat(HexColor(0x2f6c8c), 0.05f, 0.35f);
            Material foamMat = MakeMat(HexColor(0xbcd8dc), 0f, 0.15f);
            Material sandDry1 = MakeMat(HexColor(0xdcd3ba), 0f, 0.06f);
            Material sandDry2 = MakeMat(HexColor(0xd5cbb1), 0f, 0.06f);
            Material sandWet = MakeMat(HexColor(0xbcae92), 0f, 0.14f);

            // 1) Sagami Bay Ocean + Tiered Beach + White Foam Lines (world-places.js:1589-1605)
            CreateBox(customVenueRoot.transform, "SchoolyardGround", new Vector3(0f, -0.14f, 4f), new Vector3(170f, 0.12f, 42f), concreteMat);
            CreateBox(customVenueRoot.transform, "SagamiBayOcean", new Vector3(0f, SeaY, ShoreZ - 120f), new Vector3(460f, 0.10f, 240f), seaMat);
            for (int i = 0; i < 5; i++)
            {
                float z0 = GuardZ - 1.4f - i * 2.4f;
                CreateBox(customVenueRoot.transform, $"BeachStrip_{i}", new Vector3(0f, -0.05f - (i / 4f) * 0.05f, z0), new Vector3(180f, 0.12f, 2.5f), i % 2 == 0 ? sandDry2 : sandDry1);
            }
            CreateBox(customVenueRoot.transform, "BeachWetSand", new Vector3(0f, -0.22f, ShoreZ + 1.2f), new Vector3(180f, 0.12f, 5.5f), sandWet);
            for (int i = 0; i < 12; i++)
                for (int j = 0; j < 3; j++)
                    CreateBox(customVenueRoot.transform, $"Foam_{i}_{j}", new Vector3(-66f + i * 13f + (j % 2) * 5f, SeaY + 0.07f, ShoreZ - 4f - j * 12f), new Vector3(11f, 0.03f, 0.16f), foamMat);

            // 2) Sidewalk + Low Guardrail + Coastal Road + Enoden Railroad (world-places.js:1615-1670)
            CreateBox(customVenueRoot.transform, "Sidewalk", new Vector3(0f, 0.06f, WalkZ), new Vector3(170f, 0.26f, 1.9f), walkMat);
            CreateBox(customVenueRoot.transform, "SidewalkCurb", new Vector3(0f, 0.05f, WalkZ - 1.05f), new Vector3(170f, 0.24f, 0.24f), curbMat);
            for (float x = -48f; x <= 48f; x += 2.4f)
                CreateBox(customVenueRoot.transform, $"WalkPost_{x:F0}", new Vector3(x, 0.62f, WalkZ - 1.2f), new Vector3(0.09f, 0.86f, 0.09f), railMetal);
            CreateBox(customVenueRoot.transform, "WalkRailTop", new Vector3(0f, 1.02f, WalkZ - 1.2f), new Vector3(140f, 0.07f, 0.07f), railMetal);
            CreateBox(customVenueRoot.transform, "WalkRailMid", new Vector3(0f, 0.62f, WalkZ - 1.2f), new Vector3(140f, 0.07f, 0.07f), railMetal);

            CreateBox(customVenueRoot.transform, "CoastalRoad", new Vector3(0f, -0.04f, RoadZ), new Vector3(180f, 0.08f, 5.2f), roadMat);
            for (float x = -60f; x <= 60f; x += 5f)
                CreateBox(customVenueRoot.transform, $"RoadDash_{x:F0}", new Vector3(x, 0.012f, RoadZ), new Vector3(2.1f, 0.012f, 0.10f), roadLineMat);
            CreateBox(customVenueRoot.transform, "RoadEdgeN", new Vector3(0f, 0.012f, RoadZ - 2.5f), new Vector3(180f, 0.012f, 0.12f), roadLineMat);
            CreateBox(customVenueRoot.transform, "RoadEdgeS", new Vector3(0f, 0.012f, RoadZ + 2.5f), new Vector3(180f, 0.012f, 0.12f), roadLineMat);

            CreateBox(customVenueRoot.transform, "RailBallast", new Vector3(0f, 0.10f, RailZ), new Vector3(180f, 0.20f, 4.0f), ballastMat);
            for (float x = -56f; x <= 56f; x += 1.2f)
                CreateBox(customVenueRoot.transform, $"RailTie_{x:F0}", new Vector3(x, 0.21f, RailZ), new Vector3(0.26f, 0.09f, 2.9f), tieMat);
            CreateBox(customVenueRoot.transform, "SteelRail1", new Vector3(0f, 0.29f, RailZ - 0.72f), new Vector3(180f, 0.10f, 0.11f), steelRailMat);
            CreateBox(customVenueRoot.transform, "SteelRail2", new Vector3(0f, 0.29f, RailZ + 0.72f), new Vector3(180f, 0.10f, 0.11f), steelRailMat);
            CreateBox(customVenueRoot.transform, "SeaGuardTop", new Vector3(0f, 0.56f, GuardZ), new Vector3(160f, 0.06f, 0.06f), railMetal);
            CreateBox(customVenueRoot.transform, "SeaGuardMid", new Vector3(0f, 0.30f, GuardZ), new Vector3(160f, 0.06f, 0.06f), railMetal);

            // 3) Signature Utility Poles + 3 Sagging Catenary Overhead Cables (world-places.js:1633-1664)
            var polePositions = new List<(float x, float h)>();
            for (int i = 0; i < 9; i++)
            {
                float px = -60f + i * 15f;
                float ph = 9.7f + ((i * 37) % 10) * 0.12f;
                CreateBox(customVenueRoot.transform, $"UtilityPole_{i}", new Vector3(px, ph * 0.5f, PoleZ), new Vector3(0.30f, ph, 0.30f), poleMat);
                CreateBox(customVenueRoot.transform, $"CrossArm1_{i}", new Vector3(px, ph - 0.5f, PoleZ), new Vector3(0.13f, 0.11f, 2.6f), armMat);
                CreateBox(customVenueRoot.transform, $"CrossArm2_{i}", new Vector3(px, ph - 1.5f, PoleZ), new Vector3(0.13f, 0.11f, 2.0f), armMat);
                CreateBox(customVenueRoot.transform, $"InsA_{i}", new Vector3(px, ph - 0.34f, PoleZ - 1.1f), new Vector3(0.13f, 0.28f, 0.13f), insulatorMat);
                CreateBox(customVenueRoot.transform, $"InsB_{i}", new Vector3(px, ph - 0.34f, PoleZ + 1.1f), new Vector3(0.13f, 0.28f, 0.13f), insulatorMat);
                CreateBox(customVenueRoot.transform, $"InsC_{i}", new Vector3(px, ph - 1.34f, PoleZ), new Vector3(0.13f, 0.28f, 0.13f), insulatorMat);
                polePositions.Add((px, ph));
            }
            var cableOffsets = new (float dz, float ly)[] { (-1.1f, 0.34f), (1.1f, 0.34f), (0f, 1.34f) };
            for (int i = 0; i + 1 < polePositions.Count; i++)
            {
                var a = polePositions[i];
                var c = polePositions[i + 1];
                foreach (var co in cableOffsets)
                {
                    BuildCatenaryCable(customVenueRoot.transform, $"Cable_{i}_{co.dz:F1}",
                        new Vector3(a.x, a.h - co.ly, PoleZ + co.dz),
                        new Vector3(c.x, c.h - co.ly, PoleZ + co.dz), 0.65f, 0.045f, cableMat);
                }
            }

            // 4) Right Side (-X in Unity = screen RIGHT): 3-Story Japanese Schoolhouse + Chain-Link Fence + Palm Tree
            Material wallCream = MakeMat(HexColor(0xcfcabb), 0f, 0.10f);
            Material roofCap = MakeMat(HexColor(0xb6b1a2), 0f, 0.12f);
            Material balconyMat = MakeMat(HexColor(0xdad5c6), 0f, 0.10f);
            Material winGlass = MakeMat(HexColor(0x5b7480), 0.2f, 0.55f);
            Material winLintel = MakeMat(HexColor(0xe6e2d4), 0f, 0.12f);
            float schX = -20f;
            float[] segs = { -5f, 10f };
            for (int seg = 0; seg < segs.Length; seg++)
            {
                float sz = segs[seg];
                CreateBox(customVenueRoot.transform, $"SchoolBody_{seg}", new Vector3(schX, 5.75f, sz), new Vector3(13f, 11.5f, 15f), wallCream);
                CreateBox(customVenueRoot.transform, $"SchoolRoof_{seg}", new Vector3(schX, 11.85f, sz), new Vector3(13.5f, 0.7f, 15.5f), roofCap);
                for (int f = 0; f < 3; f++)
                {
                    float fy = 1.9f + f * 3.4f;
                    CreateBox(customVenueRoot.transform, $"Balcony_{seg}_{f}", new Vector3(schX + 7.1f, fy - 1.5f, sz), new Vector3(1.3f, 0.18f, 15f), balconyMat);
                    CreateBox(customVenueRoot.transform, $"BalRail_{seg}_{f}", new Vector3(schX + 6.55f, fy - 0.95f, sz), new Vector3(0.12f, 0.18f, 15f), railMetal);
                    for (float dz = -6.2f; dz <= 6.2f; dz += 1.55f)
                    {
                        CreateBox(customVenueRoot.transform, $"Win_{seg}_{f}_{dz:F0}", new Vector3(schX + 6.48f, fy, sz + dz), new Vector3(0.08f, 1.5f, 1.32f), winGlass);
                        CreateBox(customVenueRoot.transform, $"Lintel_{seg}_{f}_{dz:F0}", new Vector3(schX + 6.49f, fy + 0.86f, sz + dz), new Vector3(0.09f, 0.16f, 1.4f), winLintel);
                    }
                }
            }

            // 4m Chain-Link Fence along schoolyard side (FX = -10.6f)
            const float fenceX = -10.6f, fz0 = -13.2f, fz1 = 22f, fh = 4.0f;
            Material fencePostMat = MakeMat(HexColor(0x6c7169), 0.35f, 0.30f);
            for (float z = fz0; z <= fz1; z += 2.6f)
                CreateBox(customVenueRoot.transform, $"FencePost_{z:F0}", new Vector3(fenceX, fh * 0.5f, z), new Vector3(0.10f, fh, 0.10f), fencePostMat);
            foreach (float ry in new[] { fh, fh * 0.52f, 0.16f })
                CreateBox(customVenueRoot.transform, $"FenceRail_{ry:F1}", new Vector3(fenceX, ry, (fz0 + fz1) * 0.5f), new Vector3(0.07f, 0.07f, fz1 - fz0), railMetal);

            Texture2D wireTex = CourtTextureGenerator.GenerateChainLinkFenceTexture();
            venueTextures.Add(wireTex);
            Shader fadeShader = Shader.Find("Standard");
            if (fadeShader != null)
            {
                var wireMat = new Material(fadeShader) { mainTexture = wireTex, color = Color.white };
                wireMat.SetFloat("_Mode", 1f); // Cutout
                wireMat.SetFloat("_Cutoff", 0.35f);
                wireMat.EnableKeyword("_ALPHATEST_ON");
                wireMat.SetTextureScale("_MainTex", new Vector2(44f, 5f));
                venueMaterials.Add(wireMat);
                var fq = GameObject.CreatePrimitive(PrimitiveType.Quad);
                fq.name = "ChainLinkWirePanel";
                fq.transform.SetParent(customVenueRoot.transform, false);
                fq.transform.position = new Vector3(fenceX + 0.04f, fh * 0.5f, (fz0 + fz1) * 0.5f);
                fq.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                fq.transform.localScale = new Vector3(fz1 - fz0, fh, 1f);
                DestroyCollider(fq);
                fq.GetComponent<Renderer>().sharedMaterial = wireMat;
            }

            // Coastal Palm Tree flanking the schoolhouse corner (matches web_shonancoast.png right edge)
            Material trunkMat = MakeMat(HexColor(0x6e543a), 0f, 0.10f);
            Material frondMat = MakeMat(HexColor(0x3b6334), 0f, 0.12f);
            CreateBox(customVenueRoot.transform, "ShonanPalmTrunk", new Vector3(-11.2f, 3.1f, -8.5f), new Vector3(0.42f, 6.2f, 0.42f), trunkMat);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                var frond = CreateBox(customVenueRoot.transform, $"PalmFrond_{i}",
                    new Vector3(-11.2f + Mathf.Cos(a) * 1.4f, 6.1f, -8.5f + Mathf.Sin(a) * 1.4f),
                    new Vector3(2.4f, 0.12f, 0.52f), frondMat);
                frond.transform.rotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, -14f);
            }

            // 5) Left Side (+X in Unity = screen LEFT): School Wall + Open Gate + Warm Glowing Vending Machine
            const float gx = 13.4f;
            Material wallBeige = MakeMat(HexColor(0xc7c2b2), 0f, 0.10f);
            Material wallCoping = MakeMat(HexColor(0x9c9789), 0f, 0.12f);
            CreateBox(customVenueRoot.transform, "SchoolWallNorth", new Vector3(gx, 1.1f, -7.9f), new Vector3(0.4f, 2.2f, 10.6f), wallBeige);
            CreateBox(customVenueRoot.transform, "SchoolWallCapN", new Vector3(gx, 2.28f, -7.9f), new Vector3(0.62f, 0.16f, 10.6f), wallCoping);
            CreateBox(customVenueRoot.transform, "SchoolWallSouth", new Vector3(gx, 1.1f, 9.2f), new Vector3(0.4f, 2.2f, 11.6f), wallBeige);
            CreateBox(customVenueRoot.transform, "GatePillar1", new Vector3(gx, 1.55f, -2.6f), new Vector3(0.72f, 3.1f, 0.72f), wallCream);
            CreateBox(customVenueRoot.transform, "GatePillar2", new Vector3(gx, 1.55f, 3.4f), new Vector3(0.72f, 3.1f, 0.72f), wallCream);

            // Glowing Japanese roadside vending machine facing court
            Material vendBody = MakeMat(HexColor(0x2b3138), 0.2f, 0.25f);
            Material vendGlow = MakeEmissiveMat(HexColor(0xdda765), HexColor(0xdda765) * 0.75f);
            CreateBox(customVenueRoot.transform, "ShonanVendingBody", new Vector3(8.4f, 0.95f, WalkZ + 0.2f), new Vector3(0.74f, 1.9f, 0.66f), vendBody);
            CreateBox(customVenueRoot.transform, "ShonanVendingFront", new Vector3(8.4f, 1.1f, WalkZ + 0.55f), new Vector3(0.54f, 1.3f, 0.06f), vendGlow);
        }

        private void BuildChristmasEveVenue()
        {
            // Exact code-level 1:1 port of frozen web v2.49.16:
            // src/rendering/environments.js:1056-1060 + src/rendering/christmas-court.js
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HexColor(0x8897b4);
            RenderSettings.fogStartDistance = 9.5f;
            RenderSettings.fogEndDistance = 118f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = HexColor(0xb6d5fa) * 0.62f;
            RenderSettings.ambientEquatorColor = HexColor(0xb0bed9) * 0.44f;
            RenderSettings.ambientGroundColor = HexColor(0x64738c) * 0.60f;

            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = HexColor(0x354960);
                mainCam.farClipPlane = 260f;
            }

            // Crisp pale winter moonlight (environments.js:1060, X negated)
            Vector3 sunPos = new Vector3(13f, 19f, 7f);
            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null)
            {
                var sun = keyGo.GetComponent<Light>();
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.LookRotation(-sunPos.normalized, Vector3.up);
                    sun.color = HexColor(0xb7cbe3);
                    sun.intensity = 1.35f; // U-COLOR-01 Web
                    sun.shadows = LightShadows.Soft;
                    sun.shadowStrength = 0.42f;
                }
            }
            var fillGo = GameObject.Find("ArenaCoolFillLight");
            if (fillGo != null)
            {
                var fill = fillGo.GetComponent<Light>();
                if (fill != null)
                {
                    fill.color = HexColor(0xffd288);
                    fill.intensity = 0.19f; // U-COLOR-01 Web
                }
            }

            // A+ Pipeline (AGY-S3): Prefer lossless Web-extracted Prefab (snow-dusted redwoods, cabin, sleigh, gifts, warm streetlamps)
            var aPlusPrefab = Resources.Load<GameObject>("AiBA/Venues/christmasEve/christmasEve_APlus");
            if (aPlusPrefab != null)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = HexColor(0x9196a9);
                RenderSettings.fogStartDistance = 16f;
                RenderSettings.fogEndDistance = 119f;
                RenderSettings.ambientSkyColor = HexColor(0xbacde7) * 0.75f;
                RenderSettings.ambientEquatorColor = HexColor(0xb0bed9) * 0.62f;
                RenderSettings.ambientGroundColor = HexColor(0x64738c) * 0.68f;
                RenderSettings.reflectionIntensity = 0.22f;
                if (mainCam != null)
                {
                    mainCam.clearFlags = CameraClearFlags.SolidColor;
                    mainCam.backgroundColor = HexColor(0x354960);
                    mainCam.farClipPlane = 800f;
                    var grade = mainCam.GetComponent<AiBAFilmicGrade>() ?? mainCam.gameObject.AddComponent<AiBAFilmicGrade>();
                    grade.ApplyVenuePreset("christmasEve");
                }
                var floorHide = GameObject.Find("MapleCourtFloor");
                if (floorHide != null && floorHide.TryGetComponent<Renderer>(out var fr)) fr.enabled = false;
                var apronHide = GameObject.Find("GymApronFloor");
                if (apronHide != null && apronHide.TryGetComponent<Renderer>(out var ar)) ar.enabled = false;

                customVenueRoot = new GameObject("Venue_ChristmasEve_APlus");
                customVenueRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var inst = Instantiate(aPlusPrefab, customVenueRoot.transform, false);
                inst.name = "ChristmasEve_APlus_Lossless";
                // GRK-03 exclusive progressive night evolution (not FlowerCourt/Tianshan)
                AttachProgressiveEvolution(VenuePresetKind.ChristmasEve);
                return;
            }

            // Frost-dusted winter slate court
            Texture2D courtTex = CourtTextureGenerator.GenerateChristmasEveCourtTexture();
            venueTextures.Add(courtTex);
            Material courtMat = MakeMat(Color.white, 0.05f, 0.34f);
            if (courtMat.HasProperty("_BaseMap")) courtMat.SetTexture("_BaseMap", courtTex);
            if (courtMat.HasProperty("_MainTex")) courtMat.SetTexture("_MainTex", courtTex);
            var floor = GameObject.Find("MapleCourtFloor");
            if (floor != null)
            {
                var r = floor.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = courtMat; r.receiveShadows = true; }
            }
            var apron = GameObject.Find("GymApronFloor");
            if (apron != null)
            {
                Material apronMat = MakeMat(HexColor(0xc8d4de), 0f, 0.16f);
                var r = apron.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = apronMat; r.receiveShadows = true; }
            }

            customVenueRoot = new GameObject("Venue_ChristmasEve_1To1");
            customVenueRoot.transform.SetParent(transform, false);

            // 1) Winter Silver-Blue Twilight Sky Dome
            Shader skyShader = Resources.Load<Shader>("AiBA/Shaders/RainySky") ?? Shader.Find("AiBA/RainySky");
            if (skyShader != null)
            {
                var skyMat = new Material(skyShader);
                skyMat.SetColor("_ZenithColor", HexColor(0x0c1622));
                skyMat.SetColor("_MidColor", HexColor(0x354960));
                skyMat.SetColor("_HorizonColor", HexColor(0x98a6be));
                venueMaterials.Add(skyMat);
                var skyGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                skyGo.name = "ChristmasSky";
                skyGo.transform.SetParent(customVenueRoot.transform, false);
                skyGo.transform.position = Vector3.zero;
                skyGo.transform.localScale = Vector3.one * 220f;
                DestroyCollider(skyGo);
                var mr = skyGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = skyMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // 2) Continuous Snow Ground + Colossal Giant Redwood / Sequoia Trunks (matching web_christmaseve.png!)
            Material snowGround = MakeMat(HexColor(0xd2dde6), 0f, 0.14f);
            CreateBox(customVenueRoot.transform, "ChristmasSnowFloor", new Vector3(0f, -0.18f, -6f), new Vector3(160f, 0.2f, 160f), snowGround);

            Material[] redwoodMats =
            {
                MakeMat(HexColor(0x7c4a28), 0f, 0.08f),
                MakeMat(HexColor(0x693d20), 0f, 0.08f),
                MakeMat(HexColor(0x8c5530), 0f, 0.08f)
            };
            Material spruceDark = MakeMat(HexColor(0x1b382a), 0f, 0.12f);
            Material spruceSnow = MakeMat(HexColor(0xdce6ee), 0f, 0.16f);
            Mesh coneMesh = BuildConeMesh(8);
            venueMeshes.Add(coneMesh);

            var redwoodSpecs = new (float x, float z, float r, float h)[]
            {
                (14.8f, -11f, 3.2f, 34f), (18.5f, -3f, 2.8f, 32f), (11.5f, -22f, 2.4f, 36f),
                (4.2f, -26f, 2.2f, 36f), (-3.8f, -27f, 2.3f, 36f), (-10.8f, -23f, 2.5f, 35f),
                (-14.6f, -11f, 3.1f, 34f), (-18.2f, -2f, 2.9f, 32f), (8.2f, -34f, 2.6f, 38f), (-8.4f, -35f, 2.6f, 38f)
            };
            for (int i = 0; i < redwoodSpecs.Length; i++)
            {
                var rw = redwoodSpecs[i];
                var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                trunk.name = $"GiantRedwood_{i}";
                trunk.transform.SetParent(customVenueRoot.transform, false);
                trunk.transform.position = new Vector3(rw.x, rw.h * 0.5f, rw.z);
                trunk.transform.localScale = new Vector3(rw.r, rw.h * 0.5f, rw.r);
                DestroyCollider(trunk);
                trunk.GetComponent<Renderer>().sharedMaterial = redwoodMats[i % redwoodMats.Length];

                // Flared redwood root buttress at base
                var root = new GameObject($"RedwoodRoot_{i}");
                root.transform.SetParent(customVenueRoot.transform, false);
                root.transform.position = new Vector3(rw.x, 0f, rw.z);
                root.transform.localScale = new Vector3(rw.r * 1.9f, 3.6f, rw.r * 1.9f);
                root.AddComponent<MeshFilter>().sharedMesh = coneMesh;
                root.AddComponent<MeshRenderer>().sharedMaterial = redwoodMats[i % redwoodMats.Length];
            }

            // 3) Snow-Laden Christmas Spruces with Twinkling Warm Holiday Lights, Golden Star & Wrapped Gift Boxes
            Material starGold = MakeEmissiveMat(HexColor(0xffe066), HexColor(0xffc83b) * 1.15f);
            Material bulbRed = MakeEmissiveMat(HexColor(0xff4455), HexColor(0xff3344) * 1.1f);
            Material bulbWarm = MakeEmissiveMat(HexColor(0xffe49a), HexColor(0xffcc66) * 1.1f);
            Material giftRed = MakeMat(HexColor(0xb82e38), 0.1f, 0.25f);
            Material giftGreen = MakeMat(HexColor(0x286b44), 0.1f, 0.25f);
            Material giftGold = MakeMat(HexColor(0xd8a83e), 0.2f, 0.35f);

            void PlaceChristmasSpruce(string name, float x, float z, float h, bool heroDecorated)
            {
                var p = new GameObject(name);
                p.transform.SetParent(customVenueRoot.transform, false);
                p.transform.position = new Vector3(x, 0f, z);
                for (int k = 0; k < 5; k++)
                {
                    float r = h * (0.28f - k * 0.044f);
                    float y = h * (0.06f + k * 0.17f);
                    var tier = new GameObject($"TreeTier_{k}");
                    tier.transform.SetParent(p.transform, false);
                    tier.transform.localPosition = new Vector3(0f, y, 0f);
                    tier.transform.localScale = new Vector3(r * 2f, h * 0.34f, r * 2f);
                    tier.AddComponent<MeshFilter>().sharedMesh = coneMesh;
                    tier.AddComponent<MeshRenderer>().sharedMaterial = spruceDark;

                    var snowTier = new GameObject($"SnowTier_{k}");
                    snowTier.transform.SetParent(p.transform, false);
                    snowTier.transform.localPosition = new Vector3(0f, y + h * 0.10f, 0f);
                    snowTier.transform.localScale = new Vector3(r * 1.75f, h * 0.22f, r * 1.75f);
                    snowTier.AddComponent<MeshFilter>().sharedMesh = coneMesh;
                    snowTier.AddComponent<MeshRenderer>().sharedMaterial = spruceSnow;

                    if (heroDecorated && k < 4)
                    {
                        for (int b = 0; b < 4; b++)
                        {
                            float a = b * 1.57f + k * 0.8f;
                            CreateBox(p.transform, $"Bulb_{k}_{b}", new Vector3(Mathf.Cos(a) * r * 0.82f, y + 0.35f, Mathf.Sin(a) * r * 0.82f),
                                Vector3.one * 0.16f, (b + k) % 2 == 0 ? bulbWarm : bulbRed);
                        }
                    }
                }
                if (heroDecorated)
                {
                    CreateBox(p.transform, "TreeStar", new Vector3(0f, h * 0.94f, 0f), Vector3.one * 0.42f, starGold);
                    CreateBox(p.transform, "Gift1", new Vector3(0.9f, 0.26f, 1.1f), new Vector3(0.55f, 0.52f, 0.55f), giftRed);
                    CreateBox(p.transform, "Gift2", new Vector3(0.2f, 0.22f, 1.35f), new Vector3(0.48f, 0.44f, 0.48f), giftGreen);
                    CreateBox(p.transform, "Gift3", new Vector3(-0.6f, 0.24f, 1.2f), new Vector3(0.50f, 0.48f, 0.50f), giftGold);
                }
            }

            PlaceChristmasSpruce("HeroXmasTreeL", 9.6f, -15.2f, 8.8f, true);
            PlaceChristmasSpruce("HeroXmasTreeR", -9.4f, -14.8f, 8.2f, true);
            var bgTrees = new (float x, float z, float h)[]
            {
                (14.5f, -18f, 7.2f), (5.8f, -19.5f, 6.8f), (-5.5f, -19.2f, 7.0f), (-14.2f, -17.5f, 7.4f),
                (16.5f, -7f, 6.5f), (-16.2f, -6.5f, 6.8f), (0.8f, -23.5f, 6.4f)
            };
            for (int i = 0; i < bgTrees.Length; i++)
                PlaceChristmasSpruce($"BgSpruce_{i}", bgTrees[i].x, bgTrees[i].z, bgTrees[i].h, false);

            // 4) Vintage Curved Iron Park Streetlamps flanking the court (matching web_christmaseve.png!)
            Material ironPole = MakeMat(HexColor(0x2d343a), 0.45f, 0.35f);
            foreach (float lx in new[] { 9.8f, -9.8f })
            {
                CreateBox(customVenueRoot.transform, $"XmasLampPole_{lx}", new Vector3(lx, 3.1f, -11.4f), new Vector3(0.16f, 6.2f, 0.16f), ironPole);
                CreateBox(customVenueRoot.transform, $"XmasLampArm_{lx}", new Vector3(lx - Mathf.Sign(lx) * 0.65f, 6.1f, -11.4f), new Vector3(1.35f, 0.12f, 0.12f), ironPole);
                CreateBox(customVenueRoot.transform, $"XmasLampGlobe_{lx}", new Vector3(lx - Mathf.Sign(lx) * 1.22f, 5.82f, -11.4f), new Vector3(0.40f, 0.34f, 0.40f), bulbWarm);
            }

            // 5) Gentle Christmas Eve Snowfall
            BuildSnowfallParticleSystem(customVenueRoot.transform);
            AttachProgressiveEvolution(VenuePresetKind.ChristmasEve);
        }

        private void BuildRainforestVenue()
        {
            // Exact code-level 1:1 port of frozen web v2.49.16:
            // src/rendering/environments.js:1010-1025 + src/rendering/rainforest.js
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HexColor(0x998c64);
            RenderSettings.fogStartDistance = 4f;
            RenderSettings.fogEndDistance = 76f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = HexColor(0xc6dca0) * 0.44f;
            RenderSettings.ambientEquatorColor = HexColor(0xc4cc9e) * 0.28f;
            RenderSettings.ambientGroundColor = HexColor(0x283416) * 0.48f;

            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = HexColor(0x737353);
                mainCam.farClipPlane = 240f;
            }

            // Golden sun slicing through dense tropical jungle canopy
            Vector3 sunPos = new Vector3(14f, 24f, -18f);
            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null)
            {
                var sun = keyGo.GetComponent<Light>();
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.LookRotation(-sunPos.normalized, Vector3.up);
                    sun.color = HexColor(0xffc668);
                    sun.intensity = 1.78f; // U-COLOR-01 Web
                    sun.shadows = LightShadows.Soft;
                    sun.shadowStrength = 0.50f;
                }
            }
            var fillGo = GameObject.Find("ArenaCoolFillLight");
            if (fillGo != null)
            {
                var fill = fillGo.GetComponent<Light>();
                if (fill != null)
                {
                    fill.color = HexColor(0x8aa856);
                    fill.intensity = 0.12f; // U-COLOR-01 Web
                }
            }

            // A+ Pipeline: Prefer lossless Web-extracted Prefab (230 meshes, 9,968 instances, 6,607,680 verts, 100% Gate 1+2 parity)
            var aPlusPrefab = Resources.Load<GameObject>("AiBA/Venues/rainforest/rainforest_APlus");
            if (aPlusPrefab != null)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = HexColor(0x968a5c);
                RenderSettings.fogStartDistance = 14f;
                RenderSettings.fogEndDistance = 84f;
                RenderSettings.ambientSkyColor = HexColor(0xb8d4c8) * 0.85f;
                RenderSettings.ambientEquatorColor = HexColor(0x9fb8a8) * 0.72f;
                RenderSettings.ambientGroundColor = HexColor(0x35442b) * 0.68f;
                RenderSettings.reflectionIntensity = 0.15f;
                if (mainCam != null)
                {
                    mainCam.clearFlags = CameraClearFlags.SolidColor;
                    mainCam.backgroundColor = HexColor(0x4b6356);
                    mainCam.farClipPlane = 800f;
                    var grade = mainCam.GetComponent<AiBAFilmicGrade>() ?? mainCam.gameObject.AddComponent<AiBAFilmicGrade>();
                    grade.ApplyVenuePreset("rainforest");
                }
                var floorHide = GameObject.Find("MapleCourtFloor");
                if (floorHide != null && floorHide.TryGetComponent<Renderer>(out var fr)) fr.enabled = false;
                var apronHide = GameObject.Find("GymApronFloor");
                if (apronHide != null && apronHide.TryGetComponent<Renderer>(out var ar)) ar.enabled = false;

                customVenueRoot = new GameObject("Venue_Rainforest_APlus");
                customVenueRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var inst = Instantiate(aPlusPrefab, customVenueRoot.transform, false);
                inst.name = "Rainforest_APlus_Lossless";
                // GRK-03 exclusive progressive night evolution (not FlowerCourt/Tianshan)
                AttachProgressiveEvolution(VenuePresetKind.Rainforest);
                return;
            }

            // Mossy olive-green forest floor court
            Texture2D courtTex = CourtTextureGenerator.GenerateRainforestCourtTexture();
            venueTextures.Add(courtTex);
            Material courtMat = MakeMat(Color.white, 0.03f, 0.22f);
            if (courtMat.HasProperty("_BaseMap")) courtMat.SetTexture("_BaseMap", courtTex);
            if (courtMat.HasProperty("_MainTex")) courtMat.SetTexture("_MainTex", courtTex);
            var floor = GameObject.Find("MapleCourtFloor");
            if (floor != null)
            {
                var r = floor.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = courtMat; r.receiveShadows = true; }
            }
            var apron = GameObject.Find("GymApronFloor");
            if (apron != null)
            {
                Material apronMat = MakeMat(HexColor(0x3a4837), 0f, 0.16f);
                var r = apron.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = apronMat; r.receiveShadows = true; }
            }

            customVenueRoot = new GameObject("Venue_Rainforest_1To1");
            customVenueRoot.transform.SetParent(transform, false);

            // 1) Warm Humid Jungle Canopy Mist Sky Dome
            Shader skyShader = Resources.Load<Shader>("AiBA/Shaders/RainySky") ?? Shader.Find("AiBA/RainySky");
            if (skyShader != null)
            {
                var skyMat = new Material(skyShader);
                skyMat.SetColor("_ZenithColor", HexColor(0x162210));
                skyMat.SetColor("_MidColor", HexColor(0x525d36));
                skyMat.SetColor("_HorizonColor", HexColor(0xb8a670));
                venueMaterials.Add(skyMat);
                var skyGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                skyGo.name = "RainforestSky";
                skyGo.transform.SetParent(customVenueRoot.transform, false);
                skyGo.transform.position = Vector3.zero;
                skyGo.transform.localScale = Vector3.one * 200f;
                DestroyCollider(skyGo);
                var mr = skyGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = skyMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // 2) Continuous Mossy Forest Floor + Colossal Buttressed Jungle Trunks + Lush Multi-Tier Canopy
            CreateBox(customVenueRoot.transform, "JungleFloor", new Vector3(0f, -0.18f, -6f), new Vector3(140f, 0.2f, 140f), MakeMat(HexColor(0x2e3b24), 0f, 0.14f));
            Material[] barkMats =
            {
                MakeMat(HexColor(0x4a3b28), 0f, 0.08f),
                MakeMat(HexColor(0x3b2f20), 0f, 0.08f),
                MakeMat(HexColor(0x564630), 0f, 0.08f)
            };
            Material[] leafMats =
            {
                MakeMat(HexColor(0x1e3c1b), 0f, 0.14f),
                MakeMat(HexColor(0x2f5424), 0f, 0.14f),
                MakeMat(HexColor(0x486e2c), 0f, 0.16f),
                MakeMat(HexColor(0x667f34), 0f, 0.16f)
            };

            var treeSpecs = new (float x, float z, float r, float h)[]
            {
                // Left canyon wall trunks
                (14.5f, -6f, 2.2f, 28f), (16.5f, -15f, 2.6f, 32f), (12.8f, -23f, 2.0f, 30f),
                (18.0f, 4f, 2.4f, 28f), (9.2f, -26f, 1.7f, 27f), (5.5f, -31f, 1.5f, 26f),
                // Right canyon wall trunks (leaving glowing sunlit clearing at x = -2..+2 behind hoop!)
                (-14.2f, -5f, 2.3f, 29f), (-16.2f, -14f, 2.8f, 34f), (-12.5f, -22f, 2.1f, 30f),
                (-18.5f, 5f, 2.4f, 28f), (-8.8f, -25f, 1.8f, 28f), (-5.2f, -30f, 1.6f, 26f)
            };
            Mesh canopyFrondMesh = BuildPalmFrondClusterMesh(10, 4.4f, 0.32f);
            Mesh fernFrondMesh = BuildPalmFrondClusterMesh(8, 2.2f, 0.28f);
            Mesh bushFrondMesh = BuildPalmFrondClusterMesh(7, 1.5f, 0.22f);
            venueMeshes.Add(canopyFrondMesh);
            venueMeshes.Add(fernFrondMesh);
            venueMeshes.Add(bushFrondMesh);

            for (int i = 0; i < treeSpecs.Length; i++)
            {
                var ts = treeSpecs[i];
                var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                trunk.name = $"JungleTrunk_{i}";
                trunk.transform.SetParent(customVenueRoot.transform, false);
                trunk.transform.position = new Vector3(ts.x, ts.h * 0.5f, ts.z);
                trunk.transform.localScale = new Vector3(ts.r, ts.h * 0.5f, ts.r);
                DestroyCollider(trunk);
                trunk.GetComponent<Renderer>().sharedMaterial = barkMats[i % barkMats.Length];

                // Flared buttress roots gripping the mossy floor
                for (int br = 0; br < 3; br++)
                {
                    float ba = br * 2.1f + i * 0.6f;
                    var root = CreateBox(customVenueRoot.transform, $"Buttress_{i}_{br}",
                        new Vector3(ts.x + Mathf.Cos(ba) * (ts.r * 0.72f), 1.4f, ts.z + Mathf.Sin(ba) * (ts.r * 0.72f)),
                        new Vector3(0.45f, 3.2f, 1.4f), barkMats[i % barkMats.Length]);
                    root.transform.rotation = Quaternion.Euler(18f, -ba * Mathf.Rad2Deg, 0f);
                }

                // Multi-layered radial tropical frond canopies overarching the clearing (zero smooth spheres!)
                for (int b = 0; b < 6; b++)
                {
                    float a = b * 1.05f + i * 0.7f;
                    var cluster = new GameObject($"CanopyFrond_{i}_{b}");
                    cluster.transform.SetParent(customVenueRoot.transform, false);
                    cluster.transform.position = new Vector3(ts.x + Mathf.Cos(a) * 2.8f, 6.8f + b * 1.9f, ts.z + Mathf.Sin(a) * 2.8f);
                    cluster.transform.rotation = Quaternion.Euler((b % 2 == 0 ? 8f : -6f), a * Mathf.Rad2Deg, 0f);
                    float sc = 1.05f + (b % 3) * 0.25f;
                    cluster.transform.localScale = new Vector3(sc, sc, sc);
                    cluster.AddComponent<MeshFilter>().sharedMesh = canopyFrondMesh;
                    var cmr = cluster.AddComponent<MeshRenderer>();
                    cmr.sharedMaterial = leafMats[(i + b) % leafMats.Length];
                    cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            // Enveloping overhead frond canopy & hanging jungle lianas (matches web_rainforest.png!)
            Material vineMat = MakeMat(HexColor(0x3a4c26), 0f, 0.10f);
            for (int i = 0; i < 16; i++)
            {
                float x = -22f + i * 3.0f;
                var roofLeaf = new GameObject($"OverheadFrond_{i}");
                roofLeaf.transform.SetParent(customVenueRoot.transform, false);
                roofLeaf.transform.position = new Vector3(x, 12.8f + (i % 3) * 1.4f, -14f - (i % 4) * 3.5f);
                roofLeaf.transform.rotation = Quaternion.Euler(12f, i * 47f, 0f);
                roofLeaf.transform.localScale = Vector3.one * 1.45f;
                roofLeaf.AddComponent<MeshFilter>().sharedMesh = canopyFrondMesh;
                var rmr = roofLeaf.AddComponent<MeshRenderer>();
                rmr.sharedMaterial = leafMats[i % leafMats.Length];
                rmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                if (i % 3 == 0 && Mathf.Abs(x) > 4.5f)
                {
                    CreateBox(customVenueRoot.transform, $"JungleLiana_{i}", new Vector3(x, 8.2f, -13f - (i % 3) * 2.5f),
                        new Vector3(0.08f, 9.5f, 0.08f), vineMat);
                }
            }

            // Dense mid-layer tropical tree ferns, broad-leaf understory & red-orange forest mushrooms
            Material shroomCap = MakeMat(HexColor(0xd68452), 0f, 0.22f);
            Material fallenLeafMat = MakeMat(HexColor(0x6e542c), 0f, 0.14f);
            var rng = new System.Random(11092026);
            for (int i = 0; i < 52; i++)
            {
                float ang = (i / 52f) * Mathf.PI * 1.45f - Mathf.PI * 0.22f;
                float rad = 10.6f + (float)rng.NextDouble() * 7.2f;
                float fx = Mathf.Cos(ang) * rad;
                float fz = -5.5f - Mathf.Abs(Mathf.Sin(ang)) * (rad * 0.92f) + (i % 3) * 2.0f;
                if (Mathf.Abs(fx) < 8.4f && fz > -12.4f) continue;

                // Understory fern/palm bush cluster
                var bush = new GameObject($"JungleFernBush_{i}");
                bush.transform.SetParent(customVenueRoot.transform, false);
                float bs = 0.85f + (float)rng.NextDouble() * 0.75f;
                bush.transform.position = new Vector3(fx, 0.18f, fz);
                bush.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                bush.transform.localScale = Vector3.one * bs;
                bush.AddComponent<MeshFilter>().sharedMesh = bushFrondMesh;
                var bmr = bush.AddComponent<MeshRenderer>();
                bmr.sharedMaterial = leafMats[i % leafMats.Length];
                bmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                // Mid-layer tree fern crown on outer ring
                if (i % 2 == 0 && (Mathf.Abs(fx) > 3.2f || fz < -17f))
                {
                    float stemH = 2.4f + (i % 3) * 0.9f;
                    CreateBox(customVenueRoot.transform, $"FernStem_{i}", new Vector3(fx, stemH * 0.5f, fz), new Vector3(0.22f, stemH, 0.22f), barkMats[i % barkMats.Length]);
                    var midCrown = new GameObject($"TreeFernCrown_{i}");
                    midCrown.transform.SetParent(customVenueRoot.transform, false);
                    midCrown.transform.position = new Vector3(fx, stemH + 0.15f, fz);
                    midCrown.transform.rotation = Quaternion.Euler(0f, i * 63f, 0f);
                    midCrown.transform.localScale = Vector3.one * (1.1f + (i % 2) * 0.35f);
                    midCrown.AddComponent<MeshFilter>().sharedMesh = fernFrondMesh;
                    var tmr = midCrown.AddComponent<MeshRenderer>();
                    tmr.sharedMaterial = leafMats[(i + 2) % leafMats.Length];
                    tmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }

                if (i % 4 == 0)
                {
                    for (int m = 0; m < 3; m++)
                    {
                        CreateBox(customVenueRoot.transform, $"Shroom_{i}_{m}",
                            new Vector3(fx * 0.88f + m * 0.24f, 0.14f + (m % 2) * 0.04f, fz * 0.88f + (m % 2) * 0.18f),
                            new Vector3(0.22f, 0.10f, 0.22f), shroomCap);
                    }
                }
            }

            // Scattered fallen amber leaves on the mossy court (matches web_rainforest.png!)
            for (int l = 0; l < 24; l++)
            {
                float lx = ((float)rng.NextDouble() - 0.5f) * 16f;
                float lz = -9.5f + (float)rng.NextDouble() * 14f;
                var leaf = CreateBox(customVenueRoot.transform, $"FallenLeaf_{l}", new Vector3(lx, 0.015f, lz), new Vector3(0.26f, 0.015f, 0.14f), fallenLeafMat);
                leaf.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            }

            // 4) Three Golden Tyndall Volumetric Sunbeams slicing through the canopy clearing!
            Shader beamShader = Resources.Load<Shader>("AiBA/Shaders/ArenaVolumetricBeam") ?? Shader.Find("AiBA/ArenaVolumetricBeam");
            if (beamShader != null)
            {
                foreach (var bp in new[] { new Vector3(2.2f, 9.5f, -20f), new Vector3(-0.5f, 10.0f, -22f), new Vector3(-3.4f, 9.8f, -23f) })
                {
                    var beamMat = new Material(beamShader);
                    beamMat.SetColor("_Color", new Color(1.0f, 0.86f, 0.48f, 0.22f));
                    venueMaterials.Add(beamMat);
                    var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    beam.name = "JungleSunbeam";
                    beam.transform.SetParent(customVenueRoot.transform, false);
                    beam.transform.position = bp;
                    beam.transform.rotation = Quaternion.Euler(10f, 0f, -22f);
                    beam.transform.localScale = new Vector3(4.6f, 12.5f, 4.6f);
                    DestroyCollider(beam);
                    var mr = beam.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = beamMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }
            AttachProgressiveEvolution(VenuePresetKind.Rainforest);
        }

        private void BuildWalkingCastleVenue()
        {
            // Exact code-level 1:1 port of frozen web v2.49.16:
            // src/rendering/environments.js:1026-1039 + src/rendering/walking-castle.js
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HexColor(0xa8b5b6);
            RenderSettings.fogStartDistance = 13f;
            RenderSettings.fogEndDistance = 420f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = HexColor(0xa3bde3) * 0.45f;
            RenderSettings.ambientEquatorColor = HexColor(0xc1d4eb) * 0.30f;
            RenderSettings.ambientGroundColor = HexColor(0x687155) * 0.42f;

            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = HexColor(0x90bed0);
                mainCam.farClipPlane = 520f;
            }

            // Warm sunlit high-altitude afternoon sun (environments.js:1031, X negated)
            Vector3 sunPos = new Vector3(58f, 37f, 19f);
            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null)
            {
                var sun = keyGo.GetComponent<Light>();
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.LookRotation(-sunPos.normalized, Vector3.up);
                    sun.color = HexColor(0xffdeb7);
                    sun.intensity = 1.27f; // U-COLOR-01 Web
                    sun.shadows = LightShadows.Soft;
                    sun.shadowStrength = 0.46f;
                }
            }
            var fillGo = GameObject.Find("ArenaCoolFillLight");
            if (fillGo != null)
            {
                var fill = fillGo.GetComponent<Light>();
                if (fill != null)
                {
                    fill.color = HexColor(0xa3bde3);
                    fill.intensity = 0.057f; // U-COLOR-01 Web camFill
                }
            }

            // A+ Pipeline: Prefer lossless Web-extracted Prefab (528 meshes, 15,064 instances, 3,291,429 verts, 100% Gate 1+2 parity)
            var aPlusPrefab = Resources.Load<GameObject>("AiBA/Venues/walkingCastle/walkingCastle_APlus");
            if (aPlusPrefab != null)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = HexColor(0xbdb09e);
                RenderSettings.fogStartDistance = 13f;
                RenderSettings.fogEndDistance = 495f;
                RenderSettings.ambientSkyColor = HexColor(0xa3bde3) * 0.56f;
                RenderSettings.ambientEquatorColor = HexColor(0xc1d4eb) * 0.48f;
                RenderSettings.ambientGroundColor = HexColor(0x687155) * 0.45f;
                RenderSettings.reflectionIntensity = 0.18f;
                if (mainCam != null)
                {
                    mainCam.clearFlags = CameraClearFlags.SolidColor;
                    mainCam.backgroundColor = HexColor(0xbdb09e);
                    mainCam.farClipPlane = 800f;
                    var grade = mainCam.GetComponent<AiBAFilmicGrade>() ?? mainCam.gameObject.AddComponent<AiBAFilmicGrade>();
                    grade.ApplyVenuePreset("walkingCastle");
                }
                var floorHide = GameObject.Find("MapleCourtFloor");
                if (floorHide != null && floorHide.TryGetComponent<Renderer>(out var fr)) fr.enabled = false;
                var apronHide = GameObject.Find("GymApronFloor");
                if (apronHide != null && apronHide.TryGetComponent<Renderer>(out var ar)) ar.enabled = false;

                customVenueRoot = new GameObject("Venue_WalkingCastle_APlus");
                customVenueRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var inst = Instantiate(aPlusPrefab, customVenueRoot.transform, false);
                inst.name = "WalkingCastle_APlus_Lossless";
                var atmosphere = customVenueRoot.AddComponent<WalkingCastleAtmosphereController>();
                atmosphere.AttachToVenueRoot(customVenueRoot);
                atmosphere.StartAtmosphere();
                return;
            }

            // Weathered wooden sky-ship plank deck with chalk lines
            Texture2D courtTex = CourtTextureGenerator.GenerateWalkingCastleDeckTexture();
            venueTextures.Add(courtTex);
            Material courtMat = MakeMat(Color.white, 0f, 0.12f);
            if (courtMat.HasProperty("_BaseMap")) courtMat.SetTexture("_BaseMap", courtTex);
            if (courtMat.HasProperty("_MainTex")) courtMat.SetTexture("_MainTex", courtTex);
            var floor = GameObject.Find("MapleCourtFloor");
            if (floor != null)
            {
                var r = floor.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = courtMat; r.receiveShadows = true; }
            }
            var apron = GameObject.Find("GymApronFloor");
            if (apron != null)
            {
                Material apronMat = MakeMat(HexColor(0x7c654a), 0f, 0.12f);
                var r = apron.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = apronMat; r.receiveShadows = true; }
            }

            customVenueRoot = new GameObject("Venue_WalkingCastle_1To1");
            customVenueRoot.transform.SetParent(transform, false);

            // 1) Ghibli High-Altitude Cumulus Cloud Sky Dome
            Shader skyShader = Resources.Load<Shader>("AiBA/Shaders/WalkingCastleSky") ?? Shader.Find("AiBA/WalkingCastleSky");
            if (skyShader != null)
            {
                var skyMat = new Material(skyShader);
                venueMaterials.Add(skyMat);
                var skyGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                skyGo.name = "WalkingCastleSky";
                skyGo.transform.SetParent(customVenueRoot.transform, false);
                skyGo.transform.position = Vector3.zero;
                skyGo.transform.localScale = Vector3.one * 440f;
                DestroyCollider(skyGo);
                var mr = skyGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = skyMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // 2) Vast Cloud-Sea Alpine Mountain Panorama far below the floating castle deck
            BuildCloudSeaPanorama(customVenueRoot.transform);

            // 3) Handcrafted Timber Deck Edge Railings, Sagging Ropes, Laundry & Bunting Flags
            Material timberMat = MakeMat(HexColor(0x6e563e), 0f, 0.12f);
            Material ropeMat = MakeMat(HexColor(0x9a886c), 0f, 0.08f);
            Material ironMat = MakeMat(HexColor(0x4b4642), 0.55f, 0.30f);
            Material rustMat = MakeMat(HexColor(0x7c4a32), 0.40f, 0.22f);
            Material warmLantern = MakeEmissiveMat(HexColor(0xffd27a), HexColor(0xffb84d) * 0.90f);
            Material[] flagMats =
            {
                MakeMat(HexColor(0xb84a39), 0f, 0.10f),
                MakeMat(HexColor(0xd8c8a8), 0f, 0.10f),
                MakeMat(HexColor(0x4f788a), 0f, 0.10f),
                MakeMat(HexColor(0xc89a4a), 0f, 0.10f)
            };

            // Back & side wooden posts + catenary ropes + fluttering cloths
            Vector3[] deckPosts =
            {
                new Vector3(11.2f, 0f, 4f), new Vector3(11.2f, 0f, -3f), new Vector3(11.2f, 0f, -10f),
                new Vector3(10.6f, 0f, -14.2f), new Vector3(5.2f, 0f, -14.2f), new Vector3(0f, 0f, -14.2f),
                new Vector3(-5.2f, 0f, -14.2f), new Vector3(-10.6f, 0f, -14.2f),
                new Vector3(-11.2f, 0f, -10f), new Vector3(-11.2f, 0f, -3f), new Vector3(-11.2f, 0f, 4f)
            };
            for (int i = 0; i < deckPosts.Length; i++)
            {
                Vector3 p = deckPosts[i];
                float ph = (i == 2 || i == 8) ? 2.5f : 1.35f;
                CreateBox(customVenueRoot.transform, $"DeckPost_{i}", p + Vector3.up * (ph * 0.5f), new Vector3(0.18f, ph, 0.18f), timberMat);
                if (i + 1 < deckPosts.Length)
                {
                    Vector3 a = p + Vector3.up * 1.15f;
                    Vector3 b = deckPosts[i + 1] + Vector3.up * 1.15f;
                    BuildCatenaryCable(customVenueRoot.transform, $"DeckRope_{i}", a, b, 0.22f, 0.035f, ropeMat);
                    for (int k = 1; k <= 3; k++)
                    {
                        float t = k / 4f;
                        Vector3 fp = Vector3.Lerp(a, b, t) - Vector3.up * (0.22f * 4f * t * (1f - t) + 0.28f);
                        CreateBox(customVenueRoot.transform, $"Bunting_{i}_{k}", fp, new Vector3(0.42f, 0.52f, 0.05f), flagMats[(i + k) % flagMats.Length]);
                    }
                }
            }

            // 4) Warm Deck Lanterns, Potted Round Cacti & Riveted Iron Castle Smokestack on Right
            Material potMat = MakeMat(HexColor(0xa65c3e), 0f, 0.12f);
            Material cactusMat = MakeMat(HexColor(0x4c7c48), 0f, 0.16f);
            foreach (float sx in new[] { 9.6f, -9.6f })
            {
                CreateBox(customVenueRoot.transform, $"CastleLampPost_{sx}", new Vector3(sx, 0.95f, -13.4f), new Vector3(0.12f, 1.9f, 0.12f), timberMat);
                CreateBox(customVenueRoot.transform, $"CastleLampGlow_{sx}", new Vector3(sx, 2.02f, -13.4f), new Vector3(0.32f, 0.42f, 0.32f), warmLantern);
                CreateBox(customVenueRoot.transform, $"CactusPot_{sx}", new Vector3(sx - Mathf.Sign(sx) * 1.1f, 0.28f, -13.1f), new Vector3(0.95f, 0.48f, 0.85f), potMat);
                var cac = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                cac.name = $"Cactus_{sx}";
                cac.transform.SetParent(customVenueRoot.transform, false);
                cac.transform.position = new Vector3(sx - Mathf.Sign(sx) * 1.1f, 0.78f, -13.1f);
                cac.transform.localScale = new Vector3(0.75f, 0.82f, 0.75f);
                DestroyCollider(cac);
                cac.GetComponent<Renderer>().sharedMaterial = cactusMat;
            }

            // Tilted riveted iron castle smokestack on far right edge (-12.8, 0, -11.2)
            var stack = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stack.name = "CastleSmokestack";
            stack.transform.SetParent(customVenueRoot.transform, false);
            stack.transform.position = new Vector3(-12.6f, 1.2f, -11.2f);
            stack.transform.rotation = Quaternion.Euler(0f, 0f, -12f);
            stack.transform.localScale = new Vector3(1.5f, 2.6f, 1.5f);
            DestroyCollider(stack);
            stack.GetComponent<Renderer>().sharedMaterial = ironMat;
            var stackBand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stackBand.name = "CastleSmokestackBand";
            stackBand.transform.SetParent(customVenueRoot.transform, false);
            stackBand.transform.position = new Vector3(-12.85f, 2.2f, -11.2f);
            stackBand.transform.rotation = Quaternion.Euler(0f, 0f, -12f);
            stackBand.transform.localScale = new Vector3(1.65f, 0.35f, 1.65f);
            DestroyCollider(stackBand);
            stackBand.GetComponent<Renderer>().sharedMaterial = rustMat;
        }

        private void BuildCloudSeaPanorama(Transform parent)
        {
            const int segs = 96;
            const int rows = 10;
            var verts = new List<Vector3>((segs + 1) * (rows + 1));
            var cols = new List<Color>((segs + 1) * (rows + 1));
            var tris = new List<int>(segs * rows * 6);

            for (int r = 0; r <= rows; r++)
            {
                float rt = r / (float)rows;
                float z = Mathf.Lerp(-55f, -240f, rt);
                for (int s = 0; s <= segs; s++)
                {
                    float st = s / (float)segs;
                    float x = Mathf.Lerp(-240f, 240f, st);
                    // Crisp jagged Alpine peaks instead of rounded mounds (matches web_walkingcastle.png!)
                    float p1 = Mathf.Pow(Mathf.Abs(Mathf.Sin(st * 17f + rt * 3.2f)), 1.55f) * 21f;
                    float p2 = Mathf.Pow(Mathf.Abs(Mathf.Cos(st * 37f - rt * 5.1f)), 1.4f) * 10.5f;
                    float p3 = Mathf.Abs(Mathf.Sin(st * 73f + rt * 2.1f)) * 3.8f;
                    float h = -19f + (p1 + p2 + p3) * (0.35f + 0.65f * rt);
                    verts.Add(new Vector3(x, h, z));
                    float snowT = Mathf.InverseLerp(-3.5f, 3.8f, h);
                    Color valley = new Color(0.20f, 0.34f, 0.48f, 1f);
                    Color snow = new Color(0.90f, 0.94f, 0.98f, 1f);
                    cols.Add(Color.Lerp(valley, snow, snowT));
                }
            }

            int stride = segs + 1;
            for (int r = 0; r < rows; r++)
                for (int s = 0; s < segs; s++)
                {
                    int i0 = r * stride + s;
                    int i1 = i0 + 1;
                    int i2 = (r + 1) * stride + s;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i1); tris.Add(i2);
                    tris.Add(i1); tris.Add(i3); tris.Add(i2);
                }

            var mesh = new Mesh { name = "WalkingCastleMountainsMesh" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            venueMeshes.Add(mesh);

            var go = new GameObject("WalkingCastleMountainSea");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            Shader terrainShader = Resources.Load<Shader>("AiBA/Shaders/VertexColorTerrain") ?? Shader.Find("Standard");
            var mat = new Material(terrainShader);
            venueMaterials.Add(mat);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        /// <summary>
        /// Updates Tianshan Meadow progression ("拨开云雾见日照金山" — clearing alpine mist into golden alpenglow).
        /// </summary>
        public void SetMeadowProgress(float progress01)
        {
            if (ActiveVenue != VenuePresetKind.FlowerCourt) return;
            float t = Mathf.Clamp01(progress01);
            RenderSettings.fogColor = Color.Lerp(HexColor(0x8a98a2), HexColor(0xdcc29e), t);
            RenderSettings.fogEndDistance = Mathf.Lerp(145f, 340f, t);
        }

        private void BuildFlowerCourtVenue()
        {
            // Exact code-level 1:1 port of frozen web v2.49.16:
            // src/rendering/meadow-court.js + meadow-weather.js (Tianshan Alpine Meadow)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HexColor(0x8a98a2);
            RenderSettings.fogStartDistance = 16f;
            RenderSettings.fogEndDistance = 175f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = HexColor(0xa8bcc8) * 0.56f;
            RenderSettings.ambientEquatorColor = HexColor(0xd4dce0) * 0.42f;
            RenderSettings.ambientGroundColor = HexColor(0x4b6830) * 0.52f;

            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = HexColor(0x526270);
                mainCam.farClipPlane = 420f;
            }

            Vector3 sunPos = new Vector3(18f, 22f, 10f);
            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null)
            {
                var sun = keyGo.GetComponent<Light>();
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.LookRotation(-sunPos.normalized, Vector3.up);
                    sun.color = HexColor(0xf4f0e0);
                    sun.intensity = 1.42f; // U-COLOR-01 Web
                    sun.shadows = LightShadows.Soft;
                    sun.shadowStrength = 0.40f;
                }
            }
            var fillGo = GameObject.Find("ArenaCoolFillLight");
            if (fillGo != null)
            {
                var fill = fillGo.GetComponent<Light>();
                if (fill != null)
                {
                    fill.color = HexColor(0x9ab8cc);
                    fill.intensity = 0.14f; // U-COLOR-01 Web camFill
                }
            }

            // A+ Pipeline: Prefer lossless Web-extracted Prefab (431 meshes, 16,458 instances, 1,120,923 verts, 100% Gate 1+2 parity)
            var aPlusPrefab = Resources.Load<GameObject>("AiBA/Venues/flowerCourt/flowerCourt_APlus");
            if (aPlusPrefab != null)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                // W3-GRK-03: A+ path returned before the dark Tianshan dome, and camera
                // clear #8cbacb plus ambient *1.15 left the portrait sky flat ~165 and
                // meadow ~190 vs frozen Web sky top ~15–35 and meadow ~70–110.
                RenderSettings.fogColor = HexColor(0x5d6e7a);
                RenderSettings.fogStartDistance = 28f;
                RenderSettings.fogEndDistance = 210f;
                RenderSettings.ambientSkyColor = HexColor(0xb8ddf5) * 0.48f;
                RenderSettings.ambientEquatorColor = HexColor(0x9ab0a8) * 0.46f;
                RenderSettings.ambientGroundColor = HexColor(0x5c7838) * 0.62f;
                RenderSettings.reflectionIntensity = 0.25f;
                if (mainCam != null)
                {
                    mainCam.clearFlags = CameraClearFlags.SolidColor;
                    mainCam.backgroundColor = HexColor(0x243240);
                    mainCam.farClipPlane = 800f;
                    var grade = mainCam.GetComponent<AiBAFilmicGrade>() ?? mainCam.gameObject.AddComponent<AiBAFilmicGrade>();
                    grade.ApplyVenuePreset("flowerCourt");
                }
                var floorHide = GameObject.Find("MapleCourtFloor");
                if (floorHide != null && floorHide.TryGetComponent<Renderer>(out var fr)) fr.enabled = false;
                var apronHide = GameObject.Find("GymApronFloor");
                if (apronHide != null && apronHide.TryGetComponent<Renderer>(out var ar)) ar.enabled = false;

                customVenueRoot = new GameObject("Venue_FlowerCourt_APlus");
                customVenueRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var inst = Instantiate(aPlusPrefab, customVenueRoot.transform, false);
                inst.name = "FlowerCourt_APlus_Lossless";
                // W3-GRK-03: A+ alpineCloudSky is fog-off. Zenith instance tint darkened
                // the portrait top (~159 -> ~46) but mesh_1_alpineOrographicClouds is a
                // near-opaque pale shell (weather alpha ~= 0.95) and stayed ~178, with a
                // hard arc against the dark zenith. Darken that cloud instance RGB only.
                // Weather rewrites alpha each frame but multiplies existing RGB by shade
                // (1 when Blackout is 0), so the darker RGB sticks. Instance materials only.
                foreach (var skyRenderer in inst.GetComponentsInChildren<Renderer>(true))
                {
                    if (skyRenderer == null) continue;
                    string n = skyRenderer.name;
                    bool isSky = n.IndexOf("alpineCloudSky", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    bool isOrographic = n.IndexOf("alpineOrographicClouds", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    bool isMeadow = n.IndexOf("alpineMeadowGround", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("alpineSwayingGrass", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("alpineMidGrass", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("alpineFarGrass", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("meadowTurfFurShells", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!isSky && !isOrographic && !isMeadow) continue;
                    foreach (var skyMat in skyRenderer.materials)
                    {
                        if (skyMat == null) continue;
                        if (isSky)
                        {
                            if (skyMat.HasProperty("_ZenithColor"))
                                skyMat.SetColor("_ZenithColor", HexColor(0x0c141c));
                            if (skyMat.HasProperty("_MidColor"))
                                skyMat.SetColor("_MidColor", HexColor(0x243240));
                            if (skyMat.HasProperty("_HorizonColor"))
                                skyMat.SetColor("_HorizonColor", HexColor(0x4a5c68));
                            if (skyMat.HasProperty("_CloudColor"))
                                skyMat.SetColor("_CloudColor", HexColor(0x3a4a56));
                        }
                        if (isOrographic && skyMat.HasProperty("_Color"))
                        {
                            Color cloud = skyMat.GetColor("_Color");
                            Color darkCloud = HexColor(0x3d4c58);
                            darkCloud.a = cloud.a;
                            skyMat.SetColor("_Color", darkCloud);
                        }
                        if (isMeadow && skyMat.HasProperty("_Tint"))
                        {
                            // Meadow formal live ~170 vs frozen Web meadow ~105.
                            skyMat.SetColor("_Tint", new Color(0.62f, 0.66f, 0.55f, 1f));
                        }
                    }
                }
                // Sole Tianshan runtime system: Grok GRK-01 (TianshanWeatherController + TianshanBloomAndDandelionController)
                var weatherCtrl = customVenueRoot.AddComponent<TianshanWeatherController>();
                weatherCtrl.AttachToVenueRoot(inst);
                var bloomCtrl = customVenueRoot.AddComponent<TianshanBloomAndDandelionController>();
                bloomCtrl.AttachToVenueRoot(inst);
                return;
            }

            // Lush alpine grass court with chalk markings
            Texture2D courtTex = CourtTextureGenerator.GenerateFlowerCourtTexture();
            venueTextures.Add(courtTex);
            Material courtMat = MakeMat(Color.white, 0f, 0.08f);
            if (courtMat.HasProperty("_BaseMap")) courtMat.SetTexture("_BaseMap", courtTex);
            if (courtMat.HasProperty("_MainTex")) courtMat.SetTexture("_MainTex", courtTex);
            var floor = GameObject.Find("MapleCourtFloor");
            if (floor != null)
            {
                var r = floor.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = courtMat; r.receiveShadows = true; }
            }
            var apron = GameObject.Find("GymApronFloor");
            if (apron != null)
            {
                Material apronMat = MakeMat(HexColor(0x587638), 0f, 0.08f);
                var r = apron.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = apronMat; r.receiveShadows = true; }
            }

            customVenueRoot = new GameObject("Venue_FlowerCourt_1To1");
            customVenueRoot.transform.SetParent(transform, false);

            // 1) Misty Tianshan Alpine Sky Dome
            Shader skyShader = Resources.Load<Shader>("AiBA/Shaders/RainySky") ?? Shader.Find("AiBA/RainySky");
            if (skyShader != null)
            {
                var skyMat = new Material(skyShader);
                skyMat.SetColor("_ZenithColor", HexColor(0x16222c));
                skyMat.SetColor("_MidColor", HexColor(0x4b5d6a));
                skyMat.SetColor("_HorizonColor", HexColor(0x8e9da6));
                venueMaterials.Add(skyMat);
                var skyGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                skyGo.name = "TianshanSky";
                skyGo.transform.SetParent(customVenueRoot.transform, false);
                skyGo.transform.position = Vector3.zero;
                skyGo.transform.localScale = Vector3.one * 360f;
                DestroyCollider(skyGo);
                var mr = skyGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = skyMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // 2) Seamless Rolling Green Alpine Meadow Hills (VertexColorTerrain)
            CreateBox(customVenueRoot.transform, "MeadowPlain", new Vector3(0f, -0.18f, -10f), new Vector3(180f, 0.20f, 180f), MakeMat(HexColor(0x567436), 0f, 0.08f));
            BuildTianshanMeadowTerrain(customVenueRoot.transform);

            // 3) Continuous Jagged Snow-Capped Tianshan Mountain Range rising behind the valley
            Mesh coneMesh = BuildConeMesh(6);
            venueMeshes.Add(coneMesh);
            BuildTianshanMountainRange(customVenueRoot.transform);

            // 4) Tall Dark Tianshan Spruces framing the meadow (leaving a clean alpine view behind hoop)
            Material trunkMat = MakeMat(HexColor(0x46392c), 0f, 0.08f);
            Material spruceDark = MakeMat(HexColor(0x1b3f24), 0f, 0.10f);
            Material spruceMid = MakeMat(HexColor(0x275430), 0f, 0.10f);
            void PlaceSpruce(string name, float x, float z, float h)
            {
                var p = new GameObject(name);
                p.transform.SetParent(customVenueRoot.transform, false);
                p.transform.position = new Vector3(x, 0f, z);
                CreateBox(p.transform, "Trunk", new Vector3(0f, h * 0.30f, 0f), new Vector3(0.28f, h * 0.6f, 0.28f), trunkMat);
                for (int k = 0; k < 5; k++)
                {
                    float r = h * (0.24f - k * 0.036f);
                    float y = h * (0.18f + k * 0.16f);
                    var tier = new GameObject($"Tier_{k}");
                    tier.transform.SetParent(p.transform, false);
                    tier.transform.localPosition = new Vector3(0f, y, 0f);
                    tier.transform.localScale = new Vector3(r * 2f, h * 0.34f, r * 2f);
                    tier.AddComponent<MeshFilter>().sharedMesh = coneMesh;
                    var mr = tier.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = (k % 2 == 0) ? spruceDark : spruceMid;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            var spruceSpots = new (float x, float z, float h)[]
            {
                (22f, -22f, 12.5f), (17.5f, -26f, 14.0f), (13.8f, -30f, 10.2f), (9.5f, -34f, 9.5f), (5.2f, -37f, 10.6f),
                (-6.5f, -35f, 9.2f), (-10.8f, -30f, 11.4f), (-14.8f, -26f, 13.4f), (-19.2f, -22f, 12.2f), (-23.5f, -18f, 11.5f),
                (25f, -14f, 11.5f), (21f, -6f, 10.2f), (-24f, -13f, 11.8f), (-20f, -5f, 9.8f),
                (15.2f, -19f, 8.6f), (-12.4f, -22f, 9.4f), (11.5f, -25f, 7.8f), (-8.8f, -26f, 8.4f),
                (26.5f, -29f, 13.5f), (-26.5f, -28f, 13.8f)
            };
            for (int i = 0; i < spruceSpots.Length; i++)
            {
                var sp = spruceSpots[i];
                PlaceSpruce($"TianshanSpruce_{i}", sp.x, sp.z, sp.h);
            }

            // 5) Sculpted Jagged Alpine Boulders, Lush Shrubs, 200+ Wildflowers & Straw-Hat Meadow Spectators (matches web_flowercourt.png!)
            Material boulderMat = MakeMat(HexColor(0x525c5e), 0f, 0.10f);
            Material shrubMat = MakeMat(HexColor(0x2d4e24), 0f, 0.10f);
            Material pathDirtMat = MakeMat(HexColor(0x7c745c), 0f, 0.08f);
            Mesh rockMeshA = BuildJaggedRockMesh(42);
            Mesh rockMeshB = BuildJaggedRockMesh(77);
            venueMeshes.Add(rockMeshA);
            venueMeshes.Add(rockMeshB);

            // Winding alpine dirt trail leading from behind the hoop toward the snowy peaks
            for (int p = 0; p < 10; p++)
            {
                float pz = -11.5f - p * 3.2f;
                float px = Mathf.Sin(p * 0.45f) * 3.2f + 1.8f;
                CreateBox(customVenueRoot.transform, $"MeadowTrail_{p}", new Vector3(px, 0.01f, pz), new Vector3(2.4f, 0.04f, 3.4f), pathDirtMat)
                    .transform.localRotation = Quaternion.Euler(0f, Mathf.Cos(p * 0.45f) * 22f, 0f);
            }

            Material[] flowerMats =
            {
                MakeMat(HexColor(0xb46fd0), 0f, 0.15f),
                MakeMat(HexColor(0xf4d03f), 0f, 0.15f),
                MakeMat(HexColor(0xe87ea1), 0f, 0.15f),
                MakeMat(HexColor(0xf4f6f0), 0f, 0.15f)
            };
            var rng = new System.Random(5102026);
            for (int i = 0; i < 20; i++)
            {
                float side = (i % 2 == 0) ? 1f : -1f;
                float bx = side * (10.2f + (float)rng.NextDouble() * 9.5f);
                float bz = -17f + (float)rng.NextDouble() * 26f;
                var rock = new GameObject($"AlpineBoulder_{i}");
                rock.transform.SetParent(customVenueRoot.transform, false);
                rock.transform.position = new Vector3(bx, 0.22f, bz);
                rock.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                rock.transform.localScale = new Vector3(1.5f + (float)rng.NextDouble() * 1.6f, 0.55f + (float)rng.NextDouble() * 0.45f, 1.2f + (float)rng.NextDouble() * 1.1f);
                rock.AddComponent<MeshFilter>().sharedMesh = (i % 2 == 0) ? rockMeshA : rockMeshB;
                rock.AddComponent<MeshRenderer>().sharedMaterial = boulderMat;
            }
            // Low meadow shrubs behind baseline (matches web_flowercourt.png dark green bushes)
            float[] shrubXs = { -11.5f, -7.8f, -3.6f, 3.8f, 8.2f, 11.8f };
            for (int i = 0; i < shrubXs.Length; i++)
            {
                var sh = new GameObject($"MeadowShrub_{i}");
                sh.transform.SetParent(customVenueRoot.transform, false);
                sh.transform.position = new Vector3(shrubXs[i], 0.42f, -12.6f - (i % 2) * 1.6f);
                sh.transform.localScale = new Vector3(1.6f, 0.95f, 1.2f);
                sh.AddComponent<MeshFilter>().sharedMesh = rockMeshB;
                sh.AddComponent<MeshRenderer>().sharedMaterial = shrubMat;
            }
            // 200+ wildflower clusters framing the grass court
            for (int i = 0; i < 210; i++)
            {
                float side = (i % 2 == 0) ? 1f : -1f;
                float fx = side * (8.2f + (float)rng.NextDouble() * 12.5f);
                float fz = -19f + (float)rng.NextDouble() * 30f;
                CreateBox(customVenueRoot.transform, $"Wildflower_{i}", new Vector3(fx, 0.10f, fz), new Vector3(0.14f, 0.16f, 0.14f), flowerMats[i % flowerMats.Length]);
            }

            // 5 Straw-hat alpine meadow spectators watching behind baseline (exact match to web_flowercourt.png!)
            Material hatMat = MakeMat(HexColor(0xdcc89a), 0f, 0.12f);
            Material skinMat = MakeMat(HexColor(0xd8b294), 0f, 0.18f);
            Material jeansMat = MakeMat(HexColor(0x3a5278), 0f, 0.15f);
            Material[] shirtMats =
            {
                MakeMat(HexColor(0xd8d4c4), 0f, 0.15f),
                MakeMat(HexColor(0x8aa89c), 0f, 0.15f),
                MakeMat(HexColor(0x526ea0), 0f, 0.15f),
                MakeMat(HexColor(0x6ea0b8), 0f, 0.15f),
                MakeMat(HexColor(0xe4d4b4), 0f, 0.15f)
            };
            var specSpots = new (float x, float z, bool hat)[]
            {
                (7.6f, -11.4f, true), (6.1f, -11.6f, false), (3.8f, -11.8f, false),
                (-4.8f, -11.5f, true), (-6.6f, -11.6f, false)
            };
            for (int i = 0; i < specSpots.Length; i++)
            {
                var sp = specSpots[i];
                var sRoot = new GameObject($"MeadowSpectator_{i}");
                sRoot.transform.SetParent(customVenueRoot.transform, false);
                sRoot.transform.position = new Vector3(sp.x, 0f, sp.z);
                CreateBox(sRoot.transform, "Legs", new Vector3(0f, 0.42f, 0f), new Vector3(0.32f, 0.84f, 0.20f), jeansMat);
                CreateBox(sRoot.transform, "Torso", new Vector3(0f, 1.12f, 0f), new Vector3(0.42f, 0.62f, 0.24f), shirtMats[i % shirtMats.Length]);
                CreateBox(sRoot.transform, "Head", new Vector3(0f, 1.58f, 0f), new Vector3(0.24f, 0.26f, 0.24f), skinMat);
                if (sp.hat)
                {
                    CreateBox(sRoot.transform, "HatBrim", new Vector3(0f, 1.72f, 0f), new Vector3(0.56f, 0.05f, 0.56f), hatMat);
                    CreateBox(sRoot.transform, "HatCrown", new Vector3(0f, 1.80f, 0f), new Vector3(0.30f, 0.14f, 0.30f), hatMat);
                }
            }

            // Two wooden alpine wind/prayer flag poles flanking the court
            Material flagCream = MakeMat(HexColor(0xeae6d8), 0f, 0.12f);
            Material flagCoral = MakeMat(HexColor(0xd27a56), 0f, 0.12f);
            foreach (float fx in new[] { 10.6f, -10.6f })
            {
                CreateBox(customVenueRoot.transform, $"FlagPole_{fx}", new Vector3(fx, 1.85f, -13.5f), new Vector3(0.10f, 3.7f, 0.10f), trunkMat);
                CreateBox(customVenueRoot.transform, $"FlagTop_{fx}", new Vector3(fx - Mathf.Sign(fx) * 0.55f, 3.35f, -13.5f), new Vector3(1.1f, 0.26f, 0.05f), flagCream);
                CreateBox(customVenueRoot.transform, $"FlagBot_{fx}", new Vector3(fx - Mathf.Sign(fx) * 0.55f, 3.04f, -13.5f), new Vector3(1.1f, 0.24f, 0.05f), fx > 0 ? flagCoral : spruceMid);
            }
        }

        private void BuildTianshanMountainRange(Transform parent)
        {
            const int segs = 96;
            const int rows = 8;
            var verts = new List<Vector3>((segs + 1) * (rows + 1));
            var cols = new List<Color>((segs + 1) * (rows + 1));
            var tris = new List<int>(segs * rows * 6);

            for (int r = 0; r <= rows; r++)
            {
                float rt = r / (float)rows;
                float z = Mathf.Lerp(-82f, -155f, rt);
                float env = Mathf.Sin(rt * Mathf.PI);
                for (int s = 0; s <= segs; s++)
                {
                    float st = s / (float)segs;
                    float x = Mathf.Lerp(-165f, 165f, st);
                    float ridge = Mathf.Abs(Mathf.Sin(st * 19f + 0.4f)) * 18f
                                + Mathf.Abs(Mathf.Cos(st * 37f - 1.1f)) * 9.5f
                                + Mathf.Sin(st * 7f) * 6.0f;
                    float h = Mathf.Max(0f, (8f + ridge) * env) - 2f;
                    verts.Add(new Vector3(x, h, z));
                    float snowT = Mathf.InverseLerp(13f, 22f, h);
                    Color rock = new Color(0.36f, 0.43f, 0.49f, 1f);
                    Color snow = new Color(0.86f, 0.90f, 0.94f, 1f);
                    cols.Add(Color.Lerp(rock, snow, snowT));
                }
            }

            int stride = segs + 1;
            for (int r = 0; r < rows; r++)
                for (int s = 0; s < segs; s++)
                {
                    int i0 = r * stride + s;
                    int i1 = i0 + 1;
                    int i2 = (r + 1) * stride + s;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i1); tris.Add(i2);
                    tris.Add(i1); tris.Add(i3); tris.Add(i2);
                }

            var mesh = new Mesh { name = "TianshanMountainsMesh" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            venueMeshes.Add(mesh);

            var go = new GameObject("TianshanMountainRange");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            Shader terrainShader = Resources.Load<Shader>("AiBA/Shaders/VertexColorTerrain") ?? Shader.Find("Standard");
            var mat = new Material(terrainShader);
            venueMaterials.Add(mat);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void BuildTianshanMeadowTerrain(Transform parent)
        {
            const int segs = 64;
            const int rings = 12;
            float rMin = 20f;
            float rMax = 135f;

            var verts = new List<Vector3>((segs + 1) * (rings + 1));
            var cols = new List<Color>((segs + 1) * (rings + 1));
            var tris = new List<int>(segs * rings * 6);

            for (int r = 0; r <= rings; r++)
            {
                float rt = r / (float)rings;
                float rad = Mathf.Lerp(rMin, rMax, rt * rt * 0.6f + rt * 0.4f);
                float env = Mathf.Pow(rt, 1.15f);
                for (int s = 0; s <= segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    float x = Mathf.Cos(a) * rad;
                    float z = Mathf.Sin(a) * rad - 8f;
                    // Keep valley lower directly behind backboard (sin(a) ~ -1) so snow peaks show clearly
                    float valleyMask = 1.0f - 0.55f * Mathf.Pow(Mathf.Max(0f, -Mathf.Sin(a)), 3f);
                    float h = Mathf.Max(0f, (7.5f + 4.2f * Mathf.Sin(a * 3f + 0.4f) + 2.4f * Mathf.Cos(a * 7f)) * env * valleyMask) - 0.15f;
                    verts.Add(new Vector3(x, h, z));
                    float g = Mathf.Clamp01(0.42f + (h / 18f) * 0.16f + 0.05f * Mathf.Sin(a * 9f));
                    cols.Add(new Color(g * 0.72f, g, g * 0.46f, 1f));
                }
            }

            int stride = segs + 1;
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < segs; s++)
                {
                    int i0 = r * stride + s;
                    int i1 = i0 + 1;
                    int i2 = (r + 1) * stride + s;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }

            var mesh = new Mesh { name = "TianshanMeadowMesh" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            venueMeshes.Add(mesh);

            var go = new GameObject("TianshanMeadowHills");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            Shader terrainShader = Resources.Load<Shader>("AiBA/Shaders/VertexColorTerrain") ?? Shader.Find("Standard");
            var mat = new Material(terrainShader);
            venueMaterials.Add(mat);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private void BuildViceStreetVenue()
        {
            // Exact code-level 1:1 port of frozen web v2.49.16:
            // src/rendering/world-places.js city(s, b) (outdoorSunny / Vice City Street)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HexColor(0x283848);
            RenderSettings.fogStartDistance = 42f;
            RenderSettings.fogEndDistance = 145f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = HexColor(0x64d8cb) * 0.36f;
            RenderSettings.ambientEquatorColor = HexColor(0xf48fb1) * 0.28f;
            RenderSettings.ambientGroundColor = HexColor(0x252938) * 0.45f;

            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = HexColor(0x0c1824);
                mainCam.farClipPlane = 300f;
            }

            Vector3 sunPos = new Vector3(16f, 22f, 12f);
            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null)
            {
                var sun = keyGo.GetComponent<Light>();
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.LookRotation(-sunPos.normalized, Vector3.up);
                    sun.color = HexColor(0xeef6ff);
                    sun.intensity = 0.95f;
                    sun.shadows = LightShadows.Soft;
                    sun.shadowStrength = 0.42f;
                }
            }
            var fillGo = GameObject.Find("ArenaCoolFillLight");
            if (fillGo != null)
            {
                var fill = fillGo.GetComponent<Light>();
                if (fill != null)
                {
                    fill.color = HexColor(0xf48fb1);
                    fill.intensity = 0.24f;
                }
            }

            // Dark charcoal-navy asphalt court (#252938) + hot pink key (#d43b73)
            Texture2D courtTex = CourtTextureGenerator.GenerateViceStreetCourtTexture();
            venueTextures.Add(courtTex);
            Material courtMat = MakeMat(Color.white, 0.04f, 0.20f);
            if (courtMat.HasProperty("_BaseMap")) courtMat.SetTexture("_BaseMap", courtTex);
            if (courtMat.HasProperty("_MainTex")) courtMat.SetTexture("_MainTex", courtTex);
            var floor = GameObject.Find("MapleCourtFloor");
            if (floor != null)
            {
                var r = floor.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = courtMat; r.receiveShadows = true; }
            }
            var apron = GameObject.Find("GymApronFloor");
            if (apron != null)
            {
                Material apronMat = MakeMat(HexColor(0x2b5864), 0.04f, 0.18f);
                var r = apron.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = apronMat; r.receiveShadows = true; }
            }

            customVenueRoot = new GameObject("Venue_ViceStreet_1To1");
            customVenueRoot.transform.SetParent(transform, false);

            // 1) Twilight Miami Sky Dome
            Shader skyShader = Resources.Load<Shader>("AiBA/Shaders/RainySky") ?? Shader.Find("AiBA/RainySky");
            if (skyShader != null)
            {
                var skyMat = new Material(skyShader);
                skyMat.SetColor("_ZenithColor", HexColor(0x09131d));
                skyMat.SetColor("_MidColor", HexColor(0x1a3344));
                skyMat.SetColor("_HorizonColor", HexColor(0x365868));
                venueMaterials.Add(skyMat);
                var skyGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                skyGo.name = "ViceTwilightSky";
                skyGo.transform.SetParent(customVenueRoot.transform, false);
                skyGo.transform.position = Vector3.zero;
                skyGo.transform.localScale = Vector3.one * 260f;
                DestroyCollider(skyGo);
                var mr = skyGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = skyMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // 2) City Street Ground, Sidewalks & Neon Curbs
            CreateBox(customVenueRoot.transform, "CityGround", new Vector3(0f, -0.14f, 4f), new Vector3(120f, 0.14f, 120f), MakeMat(HexColor(0x2d323a), 0f, 0.14f));
            Material cyanNeon = MakeEmissiveMat(HexColor(0x18f0ff), HexColor(0x18f0ff) * 1.15f);
            Material pinkNeon = MakeEmissiveMat(HexColor(0xff2e88), HexColor(0xff2e88) * 1.15f);
            Material goldNeon = MakeEmissiveMat(HexColor(0xffc83b), HexColor(0xffc83b) * 1.0f);
            Material darkPost = MakeMat(HexColor(0x26323c), 0.35f, 0.30f);

            // 3) Full 3-Sided Chain-Link Cage Fence (FX=10.5, FZ0=-15.5, FH=3.6) with Cyan/Pink Top Rails
            Texture2D fenceTex = CourtTextureGenerator.GenerateChainLinkFenceTexture();
            venueTextures.Add(fenceTex);
            Material fenceMat = new Material(Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default"));
            fenceMat.mainTexture = fenceTex;
            venueMaterials.Add(fenceMat);

            void BuildCageWall(string name, Vector3 pos, Vector3 scale, float yawDeg, Vector2 tile, Material railMat)
            {
                var panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
                panel.name = name;
                panel.transform.SetParent(customVenueRoot.transform, false);
                panel.transform.position = pos;
                panel.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
                panel.transform.localScale = scale;
                DestroyCollider(panel);
                var mat = new Material(fenceMat);
                mat.mainTextureScale = tile;
                venueMaterials.Add(mat);
                panel.GetComponent<Renderer>().sharedMaterial = mat;

                bool alongZ = Mathf.Abs(Mathf.Abs(yawDeg) - 90f) < 10f;
                Vector3 railScale = alongZ ? new Vector3(0.10f, 0.12f, scale.x) : new Vector3(scale.x, 0.12f, 0.10f);
                CreateBox(customVenueRoot.transform, $"{name}_TopRail", pos + Vector3.up * (scale.y * 0.5f), railScale, railMat);
            }
            BuildCageWall("BackCage", new Vector3(0f, 1.8f, -15.5f), new Vector3(21f, 3.6f, 1f), 180f, new Vector2(24f, 4.2f), cyanNeon);
            BuildCageWall("LeftCage", new Vector3(10.5f, 1.8f, -2.5f), new Vector3(26f, 3.6f, 1f), 90f, new Vector2(30f, 4.2f), cyanNeon);
            BuildCageWall("RightCage", new Vector3(-10.5f, 1.8f, -2.5f), new Vector3(26f, 3.6f, 1f), -90f, new Vector2(30f, 4.2f), pinkNeon);
            for (int i = 0; i <= 6; i++)
                CreateBox(customVenueRoot.transform, $"BackPost_{i}", new Vector3(-10.5f + i * 3.5f, 1.8f, -15.5f), new Vector3(0.10f, 3.65f, 0.10f), darkPost);
            for (int i = 0; i <= 7; i++)
            {
                CreateBox(customVenueRoot.transform, $"LeftPost_{i}", new Vector3(10.5f, 1.8f, -15.5f + i * 3.7f), new Vector3(0.10f, 3.65f, 0.10f), darkPost);
                CreateBox(customVenueRoot.transform, $"RightPost_{i}", new Vector3(-10.5f, 1.8f, -15.5f + i * 3.7f), new Vector3(0.10f, 3.65f, 0.10f), darkPost);
            }

            // 4) Towering Vice City Pastel High-Rise Canyon (world-places.js:1107-1160)
            Material[] viceWalls =
            {
                MakeMat(HexColor(0xd992a8), 0f, 0.14f), // pastel pink
                MakeMat(HexColor(0x5da8a8), 0f, 0.14f), // mint teal
                MakeMat(HexColor(0xd2a87a), 0f, 0.14f), // warm peach-gold
                MakeMat(HexColor(0x283a4e), 0.10f, 0.25f), // deep navy tower (behind hoop!)
                MakeMat(HexColor(0x9b8bb4), 0f, 0.14f), // pastel lavender
                MakeMat(HexColor(0x456b7d), 0f, 0.14f)  // ocean slate
            };
            Material darkWin = MakeMat(HexColor(0x1b2d3c), 0.20f, 0.65f);
            Material pinkAwning = MakeMat(HexColor(0xd43b73), 0f, 0.18f);
            Material whiteTrim = MakeMat(HexColor(0xf5eedc), 0f, 0.14f);

            void BuildViceTower(string name, Vector3 basePos, float w, float h, float d, int colorIdx, bool faceZ)
            {
                Material wall = viceWalls[colorIdx % viceWalls.Length];
                CreateBox(customVenueRoot.transform, name, basePos + Vector3.up * (h * 0.5f), new Vector3(w, h, d), wall);
                CreateBox(customVenueRoot.transform, $"{name}_Crown", basePos + Vector3.up * (h + 0.25f), new Vector3(w + 0.35f, 0.45f, d + 0.35f), whiteTrim);
                Material neon = (colorIdx % 3 == 0) ? pinkNeon : (colorIdx % 3 == 1 ? cyanNeon : goldNeon);
                if (faceZ)
                {
                    CreateBox(customVenueRoot.transform, $"{name}_NeonTop", basePos + new Vector3(0f, h + 0.35f, d * 0.52f), new Vector3(w + 0.1f, 0.20f, 0.18f), neon);
                    CreateBox(customVenueRoot.transform, $"{name}_Awning", basePos + new Vector3(0f, 2.8f, d * 0.54f), new Vector3(w - 0.3f, 0.40f, 0.85f), pinkAwning);
                    int cols = Mathf.Max(2, Mathf.FloorToInt(w / 1.9f));
                    int rows = Mathf.FloorToInt((h - 4f) / 2.6f);
                    for (int r = 0; r < rows; r++)
                        for (int c = 0; c < cols; c++)
                        {
                            float wx = -(w * 0.36f) + (cols > 1 ? c * (w * 0.72f / (cols - 1)) : 0f);
                            CreateBox(customVenueRoot.transform, $"{name}_W_{r}_{c}", basePos + new Vector3(wx, 4.5f + r * 2.6f, d * 0.51f), new Vector3(1.05f, 1.45f, 0.08f), darkWin);
                        }
                }
                else
                {
                    float sideSign = basePos.x > 0f ? -1f : 1f;
                    CreateBox(customVenueRoot.transform, $"{name}_NeonTop", basePos + new Vector3(sideSign * (w * 0.52f), h + 0.35f, 0f), new Vector3(0.18f, 0.20f, d + 0.1f), neon);
                    int rows = Mathf.FloorToInt((h - 4f) / 2.8f);
                    for (int r = 0; r < rows; r++)
                        for (int c = -1; c <= 1; c++)
                            CreateBox(customVenueRoot.transform, $"{name}_SW_{r}_{c}", basePos + new Vector3(sideSign * (w * 0.51f), 4.5f + r * 2.8f, c * 2.4f), new Vector3(0.08f, 1.45f, 1.35f), darkWin);
                }
            }

            // Back Vice City skyline directly behind court (matching web_outdoorsunny.png!)
            var backTowers = new (float x, float z, float w, float h, int col)[]
            {
                (21.5f, -31f, 7.6f, 24f, 0),
                (13.5f, -32f, 7.2f, 29f, 0),
                (6.8f, -31f, 6.2f, 27f, 1),
                (0.2f, -33f, 6.8f, 15.5f, 3), // Deep navy mid-rise centered behind backboard leaving twilight sky!
                (-6.8f, -31f, 6.4f, 28f, 2),
                (-13.8f, -32f, 7.2f, 26f, 4),
                (-21.5f, -31f, 7.6f, 23f, 5)
            };
            for (int i = 0; i < backTowers.Length; i++)
            {
                var bt = backTowers[i];
                BuildViceTower($"ViceBackTower_{i}", new Vector3(bt.x, 0f, bt.z), bt.w, bt.h, 8.5f, bt.col, true);
            }

            // Left & Right flanking Vice City avenues
            for (int i = 0; i < 4; i++)
            {
                float tz = -14f + i * 11f;
                BuildViceTower($"ViceLeftTower_{i}", new Vector3(22.5f, 0f, tz), 8.5f, 22f + (i % 2) * 8f, 9.2f, i + 1, false);
                BuildViceTower($"ViceRightTower_{i}", new Vector3(-22.5f, 0f, tz), 8.5f, 24f + (i % 2) * 6f, 9.2f, i + 4, false);
            }

            // 5) Vice City Billboard + Retro White/Pink City Bus on Left + Streetball Spectators
            CreateBox(customVenueRoot.transform, "ViceBusBody", new Vector3(13.8f, 1.55f, -10.5f), new Vector3(2.4f, 2.6f, 7.2f), whiteTrim);
            CreateBox(customVenueRoot.transform, "ViceBusStripe", new Vector3(12.56f, 1.25f, -10.5f), new Vector3(0.08f, 0.35f, 7.25f), pinkNeon);
            CreateBox(customVenueRoot.transform, "ViceBillboard", new Vector3(13.8f, 4.4f, -10.5f), new Vector3(0.35f, 2.4f, 6.4f), MakeEmissiveMat(HexColor(0x6b2c68), HexColor(0x9a348e) * 0.55f));
            CreateBox(customVenueRoot.transform, "ViceBillboardRim", new Vector3(13.6f, 5.6f, -10.5f), new Vector3(0.40f, 0.14f, 6.5f), goldNeon);

            int[] shirtHexes = { 0xf472b6, 0x38bdf8, 0xa855f7, 0x2dd4bf, 0xfacc15 };
            float[] specXs = { 7.8f, 6.4f, 4.2f, -4.6f, -6.8f };
            for (int i = 0; i < specXs.Length; i++)
            {
                CreateBox(customVenueRoot.transform, $"ViceSpecBody_{i}", new Vector3(specXs[i], 1.05f, -14.8f), new Vector3(0.46f, 0.85f, 0.28f), MakeMat(HexColor(shirtHexes[i % shirtHexes.Length]), 0f, 0.15f));
                CreateBox(customVenueRoot.transform, $"ViceSpecLegs_{i}", new Vector3(specXs[i], 0.35f, -14.8f), new Vector3(0.38f, 0.70f, 0.26f), darkPost);
                CreateBox(customVenueRoot.transform, $"ViceSpecHead_{i}", new Vector3(specXs[i], 1.65f, -14.8f), new Vector3(0.28f, 0.28f, 0.28f), MakeMat(HexColor(0xd8b498), 0f, 0.10f));
            }
        }

        private void BuildSpanishQuarterVenue()
        {
            // Exact code-level 1:1 port of frozen web v2.49.16:
            // src/rendering/environments.js:1103-1108 + src/rendering/world-wonders.js spanish(s, b)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HexColor(0xcdbb9e);
            RenderSettings.fogStartDistance = 8f;
            RenderSettings.fogEndDistance = 125f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = HexColor(0xb8ced8) * 0.52f;
            RenderSettings.ambientEquatorColor = HexColor(0xd5dce0) * 0.36f;
            RenderSettings.ambientGroundColor = HexColor(0x886e51) * 0.50f;

            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = HexColor(0x6093af);
                mainCam.farClipPlane = 300f;
            }

            // Warm golden Spanish afternoon sun (environments.js:1107, X negated)
            Vector3 sunPos = new Vector3(22f, 24f, 9f);
            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null)
            {
                var sun = keyGo.GetComponent<Light>();
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.LookRotation(-sunPos.normalized, Vector3.up);
                    sun.color = HexColor(0xffe0aa);
                    sun.intensity = 1.35f;
                    sun.shadows = LightShadows.Soft;
                    sun.shadowStrength = 0.44f;
                }
            }
            var fillGo = GameObject.Find("ArenaCoolFillLight");
            if (fillGo != null)
            {
                var fill = fillGo.GetComponent<Light>();
                if (fill != null)
                {
                    fill.color = HexColor(0xb8ced8);
                    fill.intensity = 0.22f;
                }
            }

            // Terracotta red-clay court (#ad6248) + warm limestone apron (#a6947b)
            Texture2D courtTex = CourtTextureGenerator.GenerateSpanishQuarterCourtTexture();
            venueTextures.Add(courtTex);
            Material courtMat = MakeMat(Color.white, 0f, 0.10f);
            if (courtMat.HasProperty("_BaseMap")) courtMat.SetTexture("_BaseMap", courtTex);
            if (courtMat.HasProperty("_MainTex")) courtMat.SetTexture("_MainTex", courtTex);
            var floor = GameObject.Find("MapleCourtFloor");
            if (floor != null)
            {
                var r = floor.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = courtMat; r.receiveShadows = true; }
            }
            var apron = GameObject.Find("GymApronFloor");
            if (apron != null)
            {
                Material apronMat = MakeMat(HexColor(0xa6947b), 0f, 0.10f);
                var r = apron.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = apronMat; r.receiveShadows = true; }
            }

            customVenueRoot = new GameObject("Venue_SpanishQuarter_1To1");
            customVenueRoot.transform.SetParent(transform, false);

            // 1) Mediterranean Blue-to-Warm-Sand Sky Dome
            Shader skyShader = Resources.Load<Shader>("AiBA/Shaders/RainySky") ?? Shader.Find("AiBA/RainySky");
            if (skyShader != null)
            {
                var skyMat = new Material(skyShader);
                skyMat.SetColor("_ZenithColor", HexColor(0x1f4968));
                skyMat.SetColor("_MidColor", HexColor(0x6093af));
                skyMat.SetColor("_HorizonColor", HexColor(0xcdbb9e));
                venueMaterials.Add(skyMat);
                var skyGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                skyGo.name = "SpanishSky";
                skyGo.transform.SetParent(customVenueRoot.transform, false);
                skyGo.transform.position = Vector3.zero;
                skyGo.transform.localScale = Vector3.one * 260f;
                DestroyCollider(skyGo);
                var mr = skyGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = skyMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // ES Palette (world-wonders.js:76-83)
            Material[] esWall =
            {
                MakeMat(HexColor(0xcbb083), 0f, 0.08f),
                MakeMat(HexColor(0xd9cbaf), 0f, 0.08f),
                MakeMat(HexColor(0xb28362), 0f, 0.08f),
                MakeMat(HexColor(0xe2d7bb), 0f, 0.08f),
                MakeMat(HexColor(0xbe9a70), 0f, 0.08f),
                MakeMat(HexColor(0xc7a878), 0f, 0.08f)
            };
            Material[] esTile =
            {
                MakeMat(HexColor(0xb0563a), 0f, 0.16f),
                MakeMat(HexColor(0x9c4a34), 0f, 0.16f),
                MakeMat(HexColor(0xc06a45), 0f, 0.16f)
            };
            Material[] esShut =
            {
                MakeMat(HexColor(0x4d6659), 0f, 0.14f),
                MakeMat(HexColor(0x6b5236), 0f, 0.14f),
                MakeMat(HexColor(0x59493a), 0f, 0.14f),
                MakeMat(HexColor(0x4a5b66), 0f, 0.14f)
            };
            Material esIron = MakeMat(HexColor(0x39403c), 0.45f, 0.30f);
            Material esPlinth = MakeMat(HexColor(0x9b8b72), 0f, 0.10f);
            Material esDark = MakeMat(HexColor(0x2f2b26), 0f, 0.14f);
            Material flowerGreen = MakeMat(HexColor(0x537154), 0f, 0.12f);
            Material flowerPink = MakeMat(HexColor(0xc4667a), 0f, 0.12f);
            Material flowerTerracotta = MakeMat(HexColor(0xa5613f), 0f, 0.12f);
            Material warmGlow = MakeEmissiveMat(HexColor(0xc99a5e), HexColor(0xc99a5e) * 0.65f);

            // 2) Warm Limestone Ground, Side Curbs & Raised Sidewalks
            CreateBox(customVenueRoot.transform, "EarthBase", new Vector3(0f, -0.35f, 2f), new Vector3(130f, 0.15f, 138f), MakeMat(HexColor(0x8d7d66), 0f, 0.08f));
            foreach (float side in new[] { -1f, 1f })
            {
                CreateBox(customVenueRoot.transform, $"EsCurb_{side}", new Vector3(side * 11.05f, 0.03f, 5.4f), new Vector3(0.5f, 0.24f, 44f), MakeMat(HexColor(0x8f8067), 0f, 0.10f));
                CreateBox(customVenueRoot.transform, $"EsWalk_{side}", new Vector3(side * 12.3f, 0.06f, 5.4f), new Vector3(2.0f, 0.26f, 44f), MakeMat(HexColor(0xb5a58a), 0f, 0.10f));
            }

            // Helper to build a Spanish Casa townhouse unit (world-wonders.js:86-129)
            void BuildCasa(Vector3 origin, float yawDeg, float lx, float w, int idx, int floors)
            {
                var unit = new GameObject($"Casa_{idx}");
                unit.transform.SetParent(customVenueRoot.transform, false);
                unit.transform.position = origin;
                unit.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

                const float D = 7.4f, g = 3.25f, f = 2.6f;
                float wallH = g + floors * f;
                Material wall = esWall[idx % esWall.Length];
                Material tile = esTile[idx % esTile.Length];
                Material shut = esShut[idx % esShut.Length];

                CreateBox(unit.transform, "Wall", new Vector3(lx, wallH * 0.5f, -D * 0.5f), new Vector3(w, wallH, D), wall);
                CreateBox(unit.transform, "Plinth", new Vector3(lx, 0.42f, 0.09f), new Vector3(w, 0.84f, 0.20f), esPlinth);
                CreateBox(unit.transform, "Door", new Vector3(lx - w * 0.18f, 1.28f, 0.08f), new Vector3(1.18f, 2.52f, 0.14f), esDark);
                CreateBox(unit.transform, "DoorLeaf", new Vector3(lx - w * 0.18f, 1.20f, 0.14f), new Vector3(1.02f, 2.38f, 0.07f), esShut[(idx + 1) % esShut.Length]);
                if (w > 3.5f)
                {
                    CreateBox(unit.transform, "GroundWin", new Vector3(lx + w * 0.24f, 1.72f, 0.08f), new Vector3(1.14f, 1.30f, 0.12f), esDark);
                    for (int k = 0; k < 4; k++)
                        CreateBox(unit.transform, $"Grille_{k}", new Vector3(lx + w * 0.24f - 0.45f + k * 0.30f, 1.72f, 0.15f), new Vector3(0.045f, 1.26f, 0.05f), esIron);
                }
                CreateBox(unit.transform, "CorniceG", new Vector3(lx, g - 0.08f, 0.10f), new Vector3(w, 0.18f, 0.24f), esPlinth);

                for (int fl = 0; fl < floors; fl++)
                {
                    float y = g + fl * f + f * 0.5f;
                    CreateBox(unit.transform, $"Win_{fl}", new Vector3(lx, y, 0.08f), new Vector3(w * 0.42f, 1.62f, 0.12f), esDark);
                    foreach (float sd in new[] { -1f, 1f })
                        CreateBox(unit.transform, $"Shutter_{fl}_{sd}", new Vector3(lx + sd * w * 0.26f, y, 0.16f), new Vector3(w * 0.14f, 1.58f, 0.10f), shut);
                    // Wrought-iron balcony + terracotta planter
                    if (fl == 0 || ((idx + fl) % 2 == 0))
                    {
                        CreateBox(unit.transform, $"BalcSlab_{fl}", new Vector3(lx, y - 0.86f, 0.48f), new Vector3(w * 0.66f, 0.16f, 1.0f), esPlinth);
                        CreateBox(unit.transform, $"BalcRail_{fl}", new Vector3(lx, y - 0.05f, 0.94f), new Vector3(w * 0.56f, 0.06f, 0.06f), esIron);
                        for (int k = 0; k < 6; k++)
                            CreateBox(unit.transform, $"BalcBar_{fl}_{k}", new Vector3(lx - w * 0.24f + k * (w * 0.48f / 5f), y - 0.44f, 0.94f), new Vector3(0.045f, 0.78f, 0.05f), esIron);
                        CreateBox(unit.transform, $"Pot_{fl}", new Vector3(lx + w * 0.15f, y - 0.62f, 0.62f), new Vector3(0.28f, 0.26f, 0.28f), flowerTerracotta);
                        CreateBox(unit.transform, $"Bush_{fl}", new Vector3(lx + w * 0.15f, y - 0.40f, 0.62f), new Vector3(0.38f, 0.24f, 0.30f), flowerGreen);
                        CreateBox(unit.transform, $"Bloom_{fl}", new Vector3(lx + w * 0.15f, y - 0.26f, 0.62f), new Vector3(0.22f, 0.14f, 0.20f), flowerPink);
                    }
                }
                // Terracotta roof eaves
                CreateBox(unit.transform, "TopCornice", new Vector3(lx, wallH + 0.10f, 0.16f), new Vector3(w + 0.16f, 0.20f, 0.38f), esPlinth);
                var roof = CreateBox(unit.transform, "TerracottaRoof", new Vector3(lx, wallH + 0.44f, -D * 0.28f), new Vector3(w + 0.34f, 0.22f, D * 0.60f + 1.2f), tile);
                roof.transform.localRotation = Quaternion.Euler(11f, 0f, 0f);
            }

            // 3) Back Spanish Quarter Street (z = -16.6) + Corner Café + Stepped Stone Alleyway
            float[] backPos = { 17.5f, 13.0f, 8.6f, 4.4f };
            for (int i = 0; i < backPos.Length; i++) BuildCasa(new Vector3(0f, 0f, -16.6f), 0f, backPos[i], 4.4f, i, (i % 2 == 0) ? 1 : 2);
            float[] backRight = { -7.8f, -12.4f, -17.0f };
            for (int i = 0; i < backRight.Length; i++) BuildCasa(new Vector3(0f, 0f, -16.6f), 0f, backRight[i], 4.5f, i + 11, 1);

            // Corner Café right behind hoop (cx = -1.05, z = -16.6)
            const float cafeX = 0.8f, cafeZ = -16.6f, cafeW = 3.2f;
            CreateBox(customVenueRoot.transform, "CafeBody", new Vector3(cafeX, 2.9f, cafeZ - 3.7f), new Vector3(cafeW, 5.85f, 7.4f), esWall[1]);
            CreateBox(customVenueRoot.transform, "CafeOpen", new Vector3(cafeX, 1.5f, cafeZ + 0.08f), new Vector3(cafeW - 0.55f, 3.0f, 0.14f), esDark);
            CreateBox(customVenueRoot.transform, "CafeWarm", new Vector3(cafeX, 2.1f, cafeZ + 0.16f), new Vector3(cafeW - 0.80f, 1.5f, 0.06f), warmGlow);
            var awning = CreateBox(customVenueRoot.transform, "CafeAwning", new Vector3(cafeX, 3.36f, cafeZ + 1.15f), new Vector3(cafeW + 0.3f, 0.16f, 2.5f), esTile[0]);
            awning.transform.rotation = Quaternion.Euler(12f, 0f, 0f);
            // Outdoor bistro tables & green chairs
            foreach (float tx in new[] { 2.0f, -0.8f })
            {
                CreateBox(customVenueRoot.transform, $"TableTop_{tx}", new Vector3(tx, 0.72f, -13.6f), new Vector3(0.86f, 0.08f, 0.86f), esShut[1]);
                CreateBox(customVenueRoot.transform, $"TableLeg_{tx}", new Vector3(tx, 0.36f, -13.6f), new Vector3(0.12f, 0.72f, 0.12f), esShut[1]);
                CreateBox(customVenueRoot.transform, $"ChairL_{tx}", new Vector3(tx + 0.72f, 0.55f, -13.6f), new Vector3(0.42f, 0.65f, 0.42f), esShut[0]);
                CreateBox(customVenueRoot.transform, $"ChairR_{tx}", new Vector3(tx - 0.72f, 0.55f, -13.6f), new Vector3(0.42f, 0.65f, 0.42f), esShut[0]);
            }

            // Stepped Stone Alleyway rising behind hoop (x = -3.8, z = -17.4..-27.4)
            for (int k = 0; k < 10; k++)
                CreateBox(customVenueRoot.transform, $"AlleyStep_{k}", new Vector3(-3.8f, 0.05f + k * 0.16f, -17.4f - k * 1.0f), new Vector3(2.8f, 0.32f + k * 0.32f, 1.04f), (k % 2 == 0) ? esPlinth : MakeMat(HexColor(0x8b7f69), 0f, 0.10f));
            foreach (float wx in new[] { -2.2f, -5.4f })
            {
                CreateBox(customVenueRoot.transform, $"AlleyWall_{wx}", new Vector3(wx, 4.6f, -22f), new Vector3(0.5f, 9.2f, 11.4f), esWall[0]);
                CreateBox(customVenueRoot.transform, $"AlleyTile_{wx}", new Vector3(wx, 9.35f, -22f), new Vector3(1.3f, 0.22f, 11.6f), esTile[1]);
            }
            CreateBox(customVenueRoot.transform, "AlleyEndArch", new Vector3(-3.8f, 4.5f, -27.4f), new Vector3(2.4f, 4.4f, 1.2f), esDark);
            CreateBox(customVenueRoot.transform, "AlleyEndWarm", new Vector3(-3.8f, 3.6f, -26.7f), new Vector3(1.1f, 2.0f, 0.08f), warmGlow);

            // 4) Left & Right Courtyard Spanish Casas (x = ±13.2)
            float[] sideZs = { -13.2f, -8.8f, -4.4f, 0.0f, 4.4f, 8.8f };
            for (int i = 0; i < sideZs.Length; i++)
            {
                BuildCasa(new Vector3(13.2f, 0f, 0f), -90f, -sideZs[i], 4.4f, i + 17, 1);
                BuildCasa(new Vector3(-13.2f, 0f, 0f), 90f, sideZs[i], 4.4f, i + 35, 1);
            }

            // 5) Second-Tier Taller Spanish Townhouse Silhouettes rising behind courtyard
            var midSpecs = new (float cx, float w, float h)[]
            {
                (16f, 8.2f, 11.4f), (8.2f, 7.8f, 13.4f), (1.2f, 7.2f, 10.6f), (-9.6f, 7.6f, 12.6f), (-16.8f, 7.4f, 10.8f)
            };
            for (int i = 0; i < midSpecs.Length; i++)
            {
                var ms = midSpecs[i];
                CreateBox(customVenueRoot.transform, $"EsMid_{i}", new Vector3(ms.cx, ms.h * 0.5f, -29.5f), new Vector3(ms.w, ms.h, 9.2f), esWall[i % esWall.Length]);
                CreateBox(customVenueRoot.transform, $"EsMidTile_{i}", new Vector3(ms.cx, ms.h + 0.35f, -29.5f), new Vector3(ms.w + 0.4f, 0.30f, 9.6f), esTile[i % esTile.Length]);
            }

            // 6) Signature Colorful Mosaic Rainbow Arch on Right Plaza (-8.2, 0, -14.8, matching web_spanishquarter.png!)
            Material[] mosaicMats =
            {
                MakeMat(HexColor(0xd9534f), 0f, 0.20f),
                MakeMat(HexColor(0xe69f38), 0f, 0.20f),
                MakeMat(HexColor(0xe8d58b), 0f, 0.20f),
                MakeMat(HexColor(0x3f888f), 0f, 0.20f),
                MakeMat(HexColor(0x2f5a75), 0f, 0.20f)
            };
            Vector3 archCenter = new Vector3(-7.6f, 0.1f, -13.6f);
            for (int k = 0; k < 11; k++)
            {
                float a = (k / 10f) * Mathf.PI;
                Vector3 p = archCenter + new Vector3(Mathf.Cos(a) * 1.75f, Mathf.Sin(a) * 1.75f + 0.15f, 0f);
                var seg = CreateBox(customVenueRoot.transform, $"MosaicArch_{k}", p, new Vector3(0.58f, 0.42f, 0.32f), mosaicMats[k % mosaicMats.Length]);
                seg.transform.rotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg + 90f);
            }
        }

        private void BuildArcticSnowVenue()
        {
            // Exact code-level 1:1 port of frozen web v2.49.16:
            // src/rendering/environments.js:1062-1067 + src/rendering/world-wonders.js arctic(s, b)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HexColor(0x536c7c);
            RenderSettings.fogStartDistance = 8f;
            RenderSettings.fogEndDistance = 155f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = HexColor(0x9fbcd5) * 0.58f;
            RenderSettings.ambientEquatorColor = HexColor(0xb8d1e5) * 0.44f;
            RenderSettings.ambientGroundColor = HexColor(0xc3d5da) * 0.58f;

            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = HexColor(0x081524);
                mainCam.farClipPlane = 380f;
            }

            // Cool arctic moon/aurora key light (environments.js:1066, X negated)
            Vector3 sunPos = new Vector3(14f, 20f, -4f);
            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null)
            {
                var sun = keyGo.GetComponent<Light>();
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.LookRotation(-sunPos.normalized, Vector3.up);
                    sun.color = HexColor(0xb9cfe5);
                    sun.intensity = 0.72f;
                    sun.shadows = LightShadows.Soft;
                    sun.shadowStrength = 0.36f;
                }
            }
            var fillGo = GameObject.Find("ArenaCoolFillLight");
            if (fillGo != null)
            {
                var fill = fillGo.GetComponent<Light>();
                if (fill != null)
                {
                    fill.color = HexColor(0x64d9a0);
                    fill.intensity = 0.16f;
                }
            }

            // Swept dark arctic slate court (#35464f) in deep snow
            Texture2D courtTex = CourtTextureGenerator.GenerateArcticSnowCourtTexture();
            venueTextures.Add(courtTex);
            Material courtMat = MakeMat(Color.white, 0.04f, 0.24f);
            if (courtMat.HasProperty("_BaseMap")) courtMat.SetTexture("_BaseMap", courtTex);
            if (courtMat.HasProperty("_MainTex")) courtMat.SetTexture("_MainTex", courtTex);
            var floor = GameObject.Find("MapleCourtFloor");
            if (floor != null)
            {
                var r = floor.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = courtMat; r.receiveShadows = true; }
            }
            var apron = GameObject.Find("GymApronFloor");
            if (apron != null)
            {
                Material apronMat = MakeMat(HexColor(0xbecbd0), 0f, 0.14f);
                var r = apron.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = apronMat; r.receiveShadows = true; }
            }

            customVenueRoot = new GameObject("Venue_ArcticSnow_1To1");
            customVenueRoot.transform.SetParent(transform, false);

            // 1) Deep Arctic Night Sky Dome
            Shader skyShader = Resources.Load<Shader>("AiBA/Shaders/ArcticSky") ?? Shader.Find("AiBA/ArcticSky");
            if (skyShader != null)
            {
                var skyMat = new Material(skyShader);
                venueMaterials.Add(skyMat);
                var skyGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                skyGo.name = "ArcticNightSky";
                skyGo.transform.SetParent(customVenueRoot.transform, false);
                skyGo.transform.position = Vector3.zero;
                skyGo.transform.localScale = Vector3.one * 320f;
                DestroyCollider(skyGo);
                var mr = skyGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = skyMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // 2) Dual Undulating Aurora Borealis Curtains (exact port of world-wonders.js:43-63)
            Shader auroraShader = Resources.Load<Shader>("AiBA/Shaders/AuroraCurtain") ?? Shader.Find("AiBA/AuroraCurtain");
            if (auroraShader != null)
            {
                Mesh ribbonMesh = BuildSubdividedRibbonMesh(123f, 22f, 64, 10);
                venueMeshes.Add(ribbonMesh);
                var auroraSpecs = new (Vector3 pos, float phase, Color tint)[]
                {
                    (new Vector3(7f, 20f, -61f), 0f, HexColor(0x64d9a0)),
                    (new Vector3(-12f, 28f, -73f), 2.3f, HexColor(0x5689a0))
                };
                for (int i = 0; i < auroraSpecs.Length; i++)
                {
                    var sp = auroraSpecs[i];
                    var go = new GameObject($"AuroraCurtain_{i}");
                    go.transform.SetParent(customVenueRoot.transform, false);
                    go.transform.position = sp.pos;
                    go.AddComponent<MeshFilter>().sharedMesh = ribbonMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    var mat = new Material(auroraShader);
                    mat.SetColor("_Tint", sp.tint);
                    mat.SetFloat("_Phase", sp.phase);
                    venueMaterials.Add(mat);
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }

            // 3) Deep Snow Plain + Sculpted Snowbanks edging court + Frozen Ice Lake behind hoop
            Material snowSheetMat = MakeMat(HexColor(0xbbcbd3), 0f, 0.14f);
            Material snowLightMat = MakeMat(HexColor(0xc6d7df), 0f, 0.16f);
            Material snowShadeMat = MakeMat(HexColor(0xa3bbc9), 0f, 0.14f);
            Material iceLakeMat = MakeMat(HexColor(0x728f9d), 0.15f, 0.68f);
            Material iceCrackMat = MakeMat(HexColor(0x8ba8b4), 0.10f, 0.72f);

            CreateBox(customVenueRoot.transform, "ArcticSnowPlain", new Vector3(0f, -0.35f, 0f), new Vector3(220f, 0.25f, 210f), snowSheetMat);
            CreateBox(customVenueRoot.transform, "FrozenLake", new Vector3(0f, -0.05f, -43f), new Vector3(110f, 0.08f, 46f), iceLakeMat);
            var rng = new System.Random(202604);
            for (int i = 0; i < 18; i++)
            {
                float ix = -36f + (float)rng.NextDouble() * 72f;
                float iz = -24f - (float)rng.NextDouble() * 38f;
                float iw = 4f + (float)rng.NextDouble() * 12f;
                var streak = CreateBox(customVenueRoot.transform, $"IceStreak_{i}", new Vector3(ix, -0.005f, iz), new Vector3(iw, 0.015f, 0.12f), iceCrackMat);
                streak.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 180f, 0f);
            }

            // Sculpted snowbanks framing left, right & baseline of court (world-wonders.js:15-18)
            void PlaceSnowbank(string name, Vector3 pos, Vector3 scale, Material mat)
            {
                var bank = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bank.name = name;
                bank.transform.SetParent(customVenueRoot.transform, false);
                bank.transform.position = pos;
                bank.transform.localScale = scale;
                DestroyCollider(bank);
                bank.GetComponent<Renderer>().sharedMaterial = mat;
            }
            foreach (float side in new[] { -1f, 1f })
            {
                for (int i = 0; i < 16; i++)
                {
                    float z = -15.5f + i * 2.5f;
                    float x = side * (9.5f + (float)rng.NextDouble() * 2.2f);
                    float w = 3.2f + (float)rng.NextDouble() * 2.2f;
                    float h = 0.65f + (float)rng.NextDouble() * 0.75f;
                    float d = 3.0f + (float)rng.NextDouble() * 1.8f;
                    PlaceSnowbank($"SnowBank_{side}_{i}", new Vector3(x, h * 0.25f, z), new Vector3(w, h, d), (i % 2 == 0) ? snowLightMat : snowShadeMat);
                }
            }
            for (int i = 0; i < 15; i++)
            {
                float x = -18f + i * 2.6f;
                float z = -14.2f - (float)rng.NextDouble() * 2.6f;
                float h = 0.75f + (float)rng.NextDouble() * 0.65f;
                PlaceSnowbank($"BackSnowBank_{i}", new Vector3(x, h * 0.25f, z), new Vector3(4.2f, h, 3.2f), (i % 2 == 0) ? snowLightMat : snowShadeMat);
            }

            // 4) Snow-Capped Arctic Pine Treeline across Frozen Lake + Side Pines (world-wonders.js:22-36)
            Material trunkMat = MakeMat(HexColor(0x494d4a), 0f, 0.08f);
            Material pineDark = MakeMat(HexColor(0x293d3e), 0f, 0.12f);
            Material pineMid = MakeMat(HexColor(0x354e4d), 0f, 0.12f);
            Material snowCap = MakeMat(HexColor(0xb0c8d1), 0f, 0.16f);
            Mesh coneMesh = BuildConeMesh(8);
            venueMeshes.Add(coneMesh);

            void PlaceArcticPine(string name, float x, float z, float h)
            {
                var p = new GameObject(name);
                p.transform.SetParent(customVenueRoot.transform, false);
                p.transform.position = new Vector3(x, 0f, z);
                CreateBox(p.transform, "Trunk", new Vector3(0f, h * 0.35f, 0f), new Vector3(0.24f, h * 0.7f, 0.24f), trunkMat);
                for (int k = 0; k < 4; k++)
                {
                    float r = h * (0.22f - k * 0.034f);
                    float y = h * (0.24f + k * 0.17f);
                    var tier = new GameObject($"Tier_{k}");
                    tier.transform.SetParent(p.transform, false);
                    tier.transform.localPosition = new Vector3(0f, y, 0f);
                    tier.transform.localScale = new Vector3(r * 2f, h * 0.38f, r * 2f);
                    tier.AddComponent<MeshFilter>().sharedMesh = coneMesh;
                    var mr = tier.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = (k % 2 == 0) ? pineDark : pineMid;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                    if (k == 3)
                    {
                        var cap = new GameObject("SnowCap");
                        cap.transform.SetParent(p.transform, false);
                        cap.transform.localPosition = new Vector3(0f, y + h * 0.14f, 0f);
                        cap.transform.localScale = new Vector3(r * 1.55f, h * 0.22f, r * 1.55f);
                        cap.AddComponent<MeshFilter>().sharedMesh = coneMesh;
                        var cmr = cap.AddComponent<MeshRenderer>();
                        cmr.sharedMaterial = snowCap;
                        cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
            }

            for (int i = 0; i < 42; i++)
            {
                float px = -68f + i * 3.3f + (float)(rng.NextDouble() - 0.5) * 1.4f;
                float pz = -66f - (float)rng.NextDouble() * 14f;
                float ph = 3.8f + (float)rng.NextDouble() * 5.8f;
                PlaceArcticPine($"FarPine_{i}", px, pz, ph);
            }
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < 4; i++)
                    PlaceArcticPine($"SidePine_{side}_{i}", side * (17f + (float)rng.NextDouble() * 6f), -12f + i * 11f, 4.5f + (float)rng.NextDouble() * 3.0f);

            // 5) Warm Wooden Arctic Shelter on the side (-17, 0, 11) + Two Snow Spectators + Subtle Night Clouds
            Material cabinWood = MakeMat(HexColor(0x67564b), 0f, 0.12f);
            Material roofSlate = MakeMat(HexColor(0x58616a), 0.08f, 0.22f);
            Material warmWin = MakeEmissiveMat(HexColor(0xe0b77b), HexColor(0xe0b77b) * 0.75f);
            CreateBox(customVenueRoot.transform, "ArcticShelter", new Vector3(-17f, 1.5f, 11f), new Vector3(5f, 3f, 4f), cabinWood);
            CreateBox(customVenueRoot.transform, "ShelterRoof", new Vector3(-17f, 3.25f, 11f), new Vector3(5.6f, 0.28f, 4.8f), roofSlate);
            CreateBox(customVenueRoot.transform, "ShelterSnowRoof", new Vector3(-17f, 3.45f, 11f), new Vector3(5.7f, 0.22f, 4.9f), snowLightMat);
            CreateBox(customVenueRoot.transform, "ShelterWarmWin", new Vector3(-14.45f, 1.85f, 12.2f), new Vector3(0.08f, 0.72f, 0.78f), warmWin);

            // Two subtle dark arctic night clouds (world-places.js:1090)
            Material cloudMat = MakeMat(HexColor(0x556a7a), 0f, 0.05f);
            foreach (var cp in new[] { new Vector3(26f, 22f, -56f), new Vector3(-34f, 25f, -58f) })
            {
                var cl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                cl.name = "ArcticCloud";
                cl.transform.SetParent(customVenueRoot.transform, false);
                cl.transform.position = cp;
                cl.transform.localScale = new Vector3(7.5f, 2.2f, 2.4f);
                DestroyCollider(cl);
                cl.GetComponent<Renderer>().sharedMaterial = cloudMat;
            }

            // 6) Gentle Drifting Snowfall Particle System
            BuildSnowfallParticleSystem(customVenueRoot.transform);
        }

        private static Mesh BuildSubdividedRibbonMesh(float width, float height, int segsX, int segsY)
        {
            int cols = segsX + 1;
            int rows = segsY + 1;
            var verts = new Vector3[cols * rows];
            var uvs = new Vector2[cols * rows];
            var tris = new int[segsX * segsY * 6];
            for (int y = 0; y < rows; y++)
            {
                float v = y / (float)segsY;
                for (int x = 0; x < cols; x++)
                {
                    float u = x / (float)segsX;
                    int idx = y * cols + x;
                    verts[idx] = new Vector3((u - 0.5f) * width, (v - 0.5f) * height, 0f);
                    uvs[idx] = new Vector2(u, v);
                }
            }
            int t = 0;
            for (int y = 0; y < segsY; y++)
            {
                for (int x = 0; x < segsX; x++)
                {
                    int i0 = y * cols + x;
                    int i1 = i0 + 1;
                    int i2 = (y + 1) * cols + x;
                    int i3 = i2 + 1;
                    tris[t++] = i0; tris[t++] = i2; tris[t++] = i1;
                    tris[t++] = i1; tris[t++] = i2; tris[t++] = i3;
                }
            }
            var mesh = new Mesh { name = "AuroraRibbonMesh" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildConeMesh(int sides)
        {
            var verts = new Vector3[sides + 2];
            var tris = new int[sides * 6];
            verts[0] = new Vector3(0f, 1f, 0f);
            verts[sides + 1] = Vector3.zero;
            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f);
            }
            int t = 0;
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                tris[t++] = 0; tris[t++] = next + 1; tris[t++] = i + 1;
                tris[t++] = sides + 1; tris[t++] = i + 1; tris[t++] = next + 1;
            }
            var mesh = new Mesh { name = "ArcticPineCone" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        private void BuildSnowfallParticleSystem(Transform parent)
        {
            var go = new GameObject("ArcticSnowParticles");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, 12f, -4f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 6.5f;
            main.startSpeed = 0f;
            main.startSize = 0.065f;
            main.startColor = new Color(0.84f, 0.91f, 0.95f, 0.48f);
            main.maxParticles = 240;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 36f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(30f, 2f, 30f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = 0.35f;
            vel.y = -1.65f;
            vel.z = 0.15f;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            Shader pShader = ParticleSoftTextureUtil.ResolveAdditiveParticleShader()
                             ?? Shader.Find("Sprites/Default")
                             ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            var pMat = new Material(pShader);
            ParticleSoftTextureUtil.BindSoftAdditive(pMat);
            pMat.color = new Color(0.86f, 0.92f, 0.96f, 0.52f);
            venueMaterials.Add(pMat);
            pr.sharedMaterial = pMat;

            ps.Simulate(5.0f, true, true);
            ps.Play();
        }

        private void BuildRainyCourtVenue()
        {
            // Exact code-level 1:1 port of frozen web v2.49.16:
            // src/rendering/environments.js:1139-1144 + src/rendering/world-places.js rainTown(s, b)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HexColor(0x758690);
            RenderSettings.fogStartDistance = 5f;
            RenderSettings.fogEndDistance = 64f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = HexColor(0x9db6c4) * 0.56f;
            RenderSettings.ambientEquatorColor = HexColor(0xdce8ee) * 0.42f;
            RenderSettings.ambientGroundColor = HexColor(0x405347) * 0.48f;

            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = HexColor(0x657987);
                mainCam.farClipPlane = 240f;
            }

            // Soft diffused overcast rain light (environments.js:1143, X negated for Unity)
            Vector3 sunPos = new Vector3(10f, 18f, 10f);
            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null)
            {
                var sun = keyGo.GetComponent<Light>();
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.LookRotation(-sunPos.normalized, Vector3.up);
                    sun.color = HexColor(0xc5d5dc);
                    sun.intensity = 0.68f;
                    sun.shadows = LightShadows.Soft;
                    sun.shadowStrength = 0.34f;
                }
            }
            var fillGo = GameObject.Find("ArenaCoolFillLight");
            if (fillGo != null)
            {
                var fill = fillGo.GetComponent<Light>();
                if (fill != null)
                {
                    fill.color = HexColor(0x9db6c4);
                    fill.intensity = 0.25f;
                }
            }

            // Wet Kyoto teal-slate court (#35565b) with wet clearcoat sheen (roughness 0.62 -> smoothness 0.42)
            Texture2D courtTex = CourtTextureGenerator.GenerateRainyCourtTexture();
            venueTextures.Add(courtTex);
            Material courtMat = MakeMat(Color.white, 0.06f, 0.42f);
            if (courtMat.HasProperty("_BaseMap")) courtMat.SetTexture("_BaseMap", courtTex);
            if (courtMat.HasProperty("_MainTex")) courtMat.SetTexture("_MainTex", courtTex);
            var floor = GameObject.Find("MapleCourtFloor");
            if (floor != null)
            {
                var r = floor.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = courtMat; r.receiveShadows = true; }
            }
            var apron = GameObject.Find("GymApronFloor");
            if (apron != null)
            {
                Material apronMat = MakeMat(HexColor(0x545d60), 0.04f, 0.36f);
                var r = apron.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = apronMat; r.receiveShadows = true; }
            }

            customVenueRoot = new GameObject("Venue_RainyCourt_1To1");
            customVenueRoot.transform.SetParent(transform, false);

            // 1) Overcast Kyoto Rain Sky Dome
            Shader skyShader = Resources.Load<Shader>("AiBA/Shaders/RainySky") ?? Shader.Find("AiBA/RainySky");
            if (skyShader != null)
            {
                var skyMat = new Material(skyShader);
                venueMaterials.Add(skyMat);
                var skyGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                skyGo.name = "KyotoRainSky";
                skyGo.transform.SetParent(customVenueRoot.transform, false);
                skyGo.transform.position = Vector3.zero;
                skyGo.transform.localScale = Vector3.one * 200f;
                DestroyCollider(skyGo);
                var mr = skyGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = skyMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // KY Palette (world-places.js:1384-1389)
            Material[] kyWall =
            {
                MakeMat(HexColor(0xb0a894), 0f, 0.08f),
                MakeMat(HexColor(0xa2997f), 0f, 0.08f),
                MakeMat(HexColor(0xbdb49e), 0f, 0.08f),
                MakeMat(HexColor(0x968d7a), 0f, 0.08f),
                MakeMat(HexColor(0xb5a993), 0f, 0.08f)
            };
            Material[] kyWood =
            {
                MakeMat(HexColor(0x4a382a), 0f, 0.14f),
                MakeMat(HexColor(0x553f2d), 0f, 0.14f),
                MakeMat(HexColor(0x3d2e23), 0f, 0.14f),
                MakeMat(HexColor(0x5e4632), 0f, 0.14f)
            };
            Material[] kyTile =
            {
                MakeMat(HexColor(0x38444a), 0.08f, 0.34f),
                MakeMat(HexColor(0x313c42), 0.08f, 0.34f),
                MakeMat(HexColor(0x414d52), 0.08f, 0.34f)
            };
            Material kyBase = MakeMat(HexColor(0x4b4943), 0f, 0.14f);
            Material darkWin = MakeMat(HexColor(0x24211d), 0.05f, 0.20f);
            Material warmGlow = MakeEmissiveMat(HexColor(0xd79a55), HexColor(0xc59457) * 0.72f);
            Material warmPuddle = MakeEmissiveMat(HexColor(0x6d5230), HexColor(0x6d5230) * 0.30f);
            Material norenRed = MakeMat(HexColor(0x8a3f34), 0f, 0.10f);

            // 2) Wet Asphalt Base, Rain Gutters, Curbs & Raised Eave Sidewalks (world-places.js:1462-1472)
            CreateBox(customVenueRoot.transform, "WetAsphaltBase", new Vector3(0f, -0.14f, 2f), new Vector3(132f, 0.12f, 140f), MakeMat(HexColor(0x4a514d), 0.04f, 0.32f));
            Material gutterMat = MakeMat(HexColor(0x2c3639), 0.08f, 0.55f);
            Material curbMat = MakeMat(HexColor(0x7c7d74), 0f, 0.18f);
            Material wetWalkMat = MakeMat(HexColor(0x62675f), 0.03f, 0.36f);
            Material dryWalkMat = MakeMat(HexColor(0x77766a), 0f, 0.12f);
            foreach (float side in new[] { -1f, 1f })
            {
                CreateBox(customVenueRoot.transform, $"RainGutter_{side}", new Vector3(side * 11.32f, -0.02f, 5.6f), new Vector3(0.62f, 0.10f, 44f), gutterMat);
                CreateBox(customVenueRoot.transform, $"Curb_{side}", new Vector3(side * 11.75f, 0.05f, 5.6f), new Vector3(0.26f, 0.24f, 44f), curbMat);
                CreateBox(customVenueRoot.transform, $"WetWalk_{side}", new Vector3(side * 12.15f, 0.06f, 5.6f), new Vector3(0.62f, 0.26f, 44f), wetWalkMat);
                CreateBox(customVenueRoot.transform, $"DryWalk_{side}", new Vector3(side * 12.86f, 0.06f, 5.6f), new Vector3(0.86f, 0.26f, 44f), dryWalkMat);
            }

            // Helper to place a continuous Kyoto Machiya row
            void BuildMachiya(Vector3 origin, float yawDeg, float lx, float w, int idx)
            {
                var unit = new GameObject($"Machiya_{idx}");
                unit.transform.SetParent(customVenueRoot.transform, false);
                unit.transform.position = origin;
                unit.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

                bool two = idx % 3 != 1;
                const float D = 6.8f;
                float eave = 2.82f + (idx % 2) * 0.12f;
                float wallH = two ? eave + 1.96f : eave + 0.5f;
                float ridge = wallH + (two ? 1.0f : 0.72f);
                Material wall = kyWall[idx % kyWall.Length];
                Material wood = kyWood[idx % kyWood.Length];
                Material tile = kyTile[idx % kyTile.Length];

                CreateBox(unit.transform, "Wall", new Vector3(lx, wallH * 0.5f, -D * 0.5f), new Vector3(w, wallH, D), wall);
                CreateBox(unit.transform, "BaseStone", new Vector3(lx, 0.17f, 0.10f), new Vector3(w, 0.34f, 0.46f), kyBase);
                CreateBox(unit.transform, "Wainscot", new Vector3(lx, 0.82f, 0.05f), new Vector3(w, 1.30f, 0.12f), wood);
                CreateBox(unit.transform, "Lintel", new Vector3(lx, eave - 0.22f, 0.04f), new Vector3(w, 0.20f, 0.14f), wood);
                int bays = Mathf.Max(2, Mathf.RoundToInt(w / 1.5f));
                for (int k = 0; k <= bays; k++)
                    CreateBox(unit.transform, $"Post_{k}", new Vector3(lx - w * 0.5f + k * w / bays, 1.95f, 0.08f), new Vector3(0.13f, 1.96f, 0.17f), wood);
                for (int k = 0; k < 3; k++)
                    CreateBox(unit.transform, $"Rail_{k}", new Vector3(lx, 1.42f + k * 0.52f, 0.10f), new Vector3(w - 0.08f, 0.055f, 0.13f), wood);

                if (two)
                {
                    var deepEave = CreateBox(unit.transform, "DeepEave", new Vector3(lx, eave + 0.30f, 1.04f), new Vector3(w + 0.10f, 0.16f, 2.2f), tile);
                    deepEave.transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
                    CreateBox(unit.transform, "EaveFascia", new Vector3(lx, eave + 0.04f, 2.08f), new Vector3(w + 0.10f, 0.22f, 0.15f), wood);
                    // Mushiko-mado upper slatted windows
                    for (int k = 0; k < 2; k++)
                    {
                        float bx = lx - w * 0.2f + k * w * 0.4f;
                        CreateBox(unit.transform, $"Mushiko_{k}", new Vector3(bx, wallH - 1.02f, 0.05f), new Vector3(w * 0.28f, 0.82f, 0.10f), darkWin);
                        for (int j = 0; j < 4; j++)
                            CreateBox(unit.transform, $"Slat_{k}_{j}", new Vector3(bx - w * 0.10f + j * w * 0.066f, wallH - 1.02f, 0.10f), new Vector3(0.045f, 0.82f, 0.07f), wall);
                    }
                    if (idx % 4 == 0)
                        CreateBox(unit.transform, "WarmWin", new Vector3(lx, wallH - 1.02f, 0.13f), new Vector3(w * 0.24f, 0.70f, 0.05f), warmGlow);
                }
                float fd = 3.4f + (two ? 0f : 1.9f);
                var roofF = CreateBox(unit.transform, "RoofFront", new Vector3(lx, ridge - fd * 0.167f, -3.4f + fd * 0.5f), new Vector3(w + 0.22f, 0.19f, fd), tile);
                roofF.transform.localRotation = Quaternion.Euler(19f, 0f, 0f);
                var roofB = CreateBox(unit.transform, "RoofBack", new Vector3(lx, ridge - 0.57f, -5.1f), new Vector3(w + 0.22f, 0.19f, 3.5f), tile);
                roofB.transform.localRotation = Quaternion.Euler(-19f, 0f, 0f);
                CreateBox(unit.transform, "Ridge", new Vector3(lx, ridge + 0.02f, -3.4f), new Vector3(w + 0.28f, 0.20f, 0.55f), tile);
            }

            // 3) Back Machiya Street (z = -16.4) + Corner Crimson Noren Shop right behind hoop + Narrow Alley
            float[] backLeft = { -20.5f, -16.4f, -12.4f, -8.5f, -4.6f, -1.2f };
            for (int i = 0; i < backLeft.Length; i++) BuildMachiya(new Vector3(0f, 0f, -16.4f), 0f, backLeft[i], 3.9f, i);
            float[] backRight = { 7.4f, 11.4f, 15.6f };
            for (int i = 0; i < backRight.Length; i++) BuildMachiya(new Vector3(0f, 0f, -16.4f), 0f, backRight[i], 4.1f, i + 9);

            // Corner Noren Shop right behind the hoop (X negated from web cx = +1.65 -> -1.65, so it sits right-of-hoop like web_rainycourt.png!)
            const float shopX = -1.65f, shopZ = -16.4f, shopW = 2.95f;
            CreateBox(customVenueRoot.transform, "ShopBody", new Vector3(shopX, 2.9f, shopZ - 3.4f), new Vector3(shopW, 5.8f, 6.8f), kyWall[1]);
            CreateBox(customVenueRoot.transform, "ShopOpen", new Vector3(shopX, 1.6f, shopZ + 0.07f), new Vector3(shopW - 0.42f, 3.2f, 0.10f), darkWin);
            CreateBox(customVenueRoot.transform, "ShopWarm", new Vector3(shopX, 2.24f, shopZ + 0.16f), new Vector3(shopW - 0.66f, 1.5f, 0.06f), warmGlow);
            CreateBox(customVenueRoot.transform, "ShopCounter", new Vector3(shopX, 0.90f, shopZ + 0.34f), new Vector3(shopW - 0.90f, 0.50f, 0.50f), warmGlow);
            CreateBox(customVenueRoot.transform, "ShopPuddleGlow", new Vector3(shopX, 0.02f, shopZ + 1.50f), new Vector3(shopW - 0.30f, 0.05f, 2.6f), warmPuddle);
            CreateBox(customVenueRoot.transform, "ShopNoren", new Vector3(shopX, 2.86f, shopZ + 0.50f), new Vector3(shopW - 0.24f, 0.66f, 1.2f), norenRed);
            var shopAwning = CreateBox(customVenueRoot.transform, "ShopAwning", new Vector3(shopX, 3.42f, shopZ + 1.05f), new Vector3(shopW + 0.22f, 0.16f, 2.3f), kyTile[0]);
            shopAwning.transform.rotation = Quaternion.Euler(12f, 0f, 0f);
            CreateBox(customVenueRoot.transform, "ShopSign", new Vector3(shopX, 4.55f, shopZ + 0.06f), new Vector3(shopW, 0.86f, 0.18f), darkWin);
            CreateBox(customVenueRoot.transform, "ShopLantern", new Vector3(shopX - 1.15f, 3.12f, shopZ + 0.42f), new Vector3(0.30f, 0.52f, 0.30f), warmGlow);

            // 4) Left & Right Courtyard Machiya Rows (x = ±13.4)
            float[] sideZs = { -13.5f, -9.5f, -5.5f, -1.5f, 2.5f, 6.5f, 10.5f };
            for (int i = 0; i < sideZs.Length; i++)
            {
                BuildMachiya(new Vector3(13.4f, 0f, 0f), -90f, -sideZs[i], 4.0f, i + 17);
                BuildMachiya(new Vector3(-13.4f, 0f, 0f), 90f, sideZs[i], 4.0f, i + 29);
            }

            // 5) Second & Third Tier Taller Kyoto Town Roofs behind court (fading into rain fog!)
            var midBlocks = new (float x0, float x1, float h)[]
            {
                (-27f, -19.4f, 9.2f), (-19.4f, -12.3f, 11.0f), (-12.3f, -5.6f, 8.2f),
                (-5.6f, 1.3f, 11.4f), (1.3f, 8.6f, 8.8f), (8.6f, 18f, 10.2f)
            };
            for (int i = 0; i < midBlocks.Length; i++)
            {
                var mb = midBlocks[i];
                float cx = -(mb.x0 + mb.x1) * 0.5f;
                float w = mb.x1 - mb.x0;
                CreateBox(customVenueRoot.transform, $"KyMid_{i}", new Vector3(cx, mb.h * 0.5f, -29.8f), new Vector3(w, mb.h, 8.5f), kyWall[i % kyWall.Length]);
                CreateBox(customVenueRoot.transform, $"KyMidRoof_{i}", new Vector3(cx, mb.h + 0.55f, -29.8f), new Vector3(w + 0.4f, 0.30f, 9.0f), kyTile[i % kyTile.Length]);
            }

            // 6) Warm Kyoto Street Lanterns + Rain-Sheltered Spectators with Umbrellas (matching web_rainycourt.png!)
            Material ironPost = MakeMat(HexColor(0x282d30), 0.35f, 0.28f);
            Material umbrellaCream = MakeMat(HexColor(0xd8d4c8), 0f, 0.14f);
            Material umbrellaBlue = MakeMat(HexColor(0x88a4b2), 0f, 0.14f);
            foreach (float lx in new[] { 10.6f, -10.6f })
            {
                CreateBox(customVenueRoot.transform, $"KyLampPost_{lx}", new Vector3(lx, 1.55f, -12.2f), new Vector3(0.18f, 3.1f, 0.18f), ironPost);
                CreateBox(customVenueRoot.transform, $"KyLampGlow_{lx}", new Vector3(lx, 3.22f, -12.2f), new Vector3(0.42f, 0.56f, 0.42f), warmGlow);
                CreateBox(customVenueRoot.transform, $"KyLampCap_{lx}", new Vector3(lx, 3.56f, -12.2f), new Vector3(0.56f, 0.10f, 0.56f), ironPost);
            }

            // Rain spectators under umbrellas on left & right sidewalks
            var umbrellaSpecs = new (float x, float z, int coatHex, bool blueUmb)[]
            {
                (11.8f, -8.5f, 0x9a6857, false), (11.5f, -9.8f, 0xb6b9a4, false),
                (-11.8f, -7.8f, 0x687b80, true), (-11.6f, -11.2f, 0x384c52, true)
            };
            for (int i = 0; i < umbrellaSpecs.Length; i++)
            {
                var us = umbrellaSpecs[i];
                Material coat = MakeMat(HexColor(us.coatHex), 0f, 0.12f);
                CreateBox(customVenueRoot.transform, $"RainSpecBody_{i}", new Vector3(us.x, 0.92f, us.z), new Vector3(0.44f, 1.05f, 0.28f), coat);
                CreateBox(customVenueRoot.transform, $"RainSpecHead_{i}", new Vector3(us.x, 1.62f, us.z), new Vector3(0.28f, 0.28f, 0.28f), MakeMat(HexColor(0xd8b498), 0f, 0.10f));
                var umb = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                umb.name = $"RainUmbrella_{i}";
                umb.transform.SetParent(customVenueRoot.transform, false);
                umb.transform.position = new Vector3(us.x, 2.18f, us.z);
                umb.transform.localScale = new Vector3(1.45f, 0.08f, 1.45f);
                DestroyCollider(umb);
                umb.GetComponent<Renderer>().sharedMaterial = us.blueUmb ? umbrellaBlue : umbrellaCream;
            }

            // 7) Falling Rain Particle System (slanted silver-blue rain streaks)
            BuildRainParticleSystem(customVenueRoot.transform);
        }

        private void BuildRainParticleSystem(Transform parent)
        {
            var go = new GameObject("KyotoRainParticles");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, 14f, -4f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 1.15f;
            main.startSpeed = 0f;
            main.startSize = 0.014f;
            main.startColor = new Color(0.82f, 0.88f, 0.92f, 0.24f);
            main.maxParticles = 650;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 360f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 2f, 26f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = 0.9f;
            vel.y = -15.0f;
            vel.z = 0f;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.lengthScale = 18.0f;
            pr.velocityScale = 0.025f;
            Shader pShader = ParticleSoftTextureUtil.ResolveAdditiveParticleShader()
                             ?? Shader.Find("Sprites/Default")
                             ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            var pMat = new Material(pShader);
            ParticleSoftTextureUtil.BindSoftAdditive(pMat);
            pMat.color = new Color(0.86f, 0.92f, 0.96f, 0.26f);
            venueMaterials.Add(pMat);
            pr.sharedMaterial = pMat;

            ps.Simulate(1.5f, true, true);
            ps.Play();
        }

        private void BuildLunarCraterVenue()
        {
            // Exact code-level 1:1 port of frozen web v2.49.16:
            // src/rendering/environments.js:1068-1085 + src/rendering/world-wonders.js lunarCrater
            RenderSettings.fog = false; // Vacuum of space — zero atmospheric haze!
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = HexColor(0x6890d2) * 0.16f;
            RenderSettings.ambientEquatorColor = HexColor(0x6b7c9c) * 0.10f;
            RenderSettings.ambientGroundColor = HexColor(0x1e222a) * 0.14f;

            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = HexColor(0x010103);
                mainCam.farClipPlane = 520f;
            }

            // Crisp low-angle Apollo white sunlight casting razor-sharp lunar shadows
            Vector3 sunPos = new Vector3(22f, 10f, -4f); // X negated for Unity left-handed
            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null)
            {
                var sun = keyGo.GetComponent<Light>();
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.LookRotation(-sunPos.normalized, Vector3.up);
                    sun.color = HexColor(0xfffef8);
                    sun.intensity = 2.02f; // U-COLOR-01 Web
                    sun.shadows = LightShadows.Hard;
                    sun.shadowStrength = 0.78f;
                }
            }
            var fillGo = GameObject.Find("ArenaCoolFillLight");
            if (fillGo != null)
            {
                var fill = fillGo.GetComponent<Light>();
                if (fill != null)
                {
                    fill.color = HexColor(0x6890d2);
                    fill.intensity = 0.08f; // U-COLOR-01 Web camFill
                }
            }

            // Dusty Apollo lunar regolith court (#717479)
            Texture2D courtTex = CourtTextureGenerator.GenerateLunarRegolithCourtTexture();
            venueTextures.Add(courtTex);
            Material courtMat = MakeMat(Color.white, 0f, 0.04f);
            if (courtMat.HasProperty("_BaseMap")) courtMat.SetTexture("_BaseMap", courtTex);
            if (courtMat.HasProperty("_MainTex")) courtMat.SetTexture("_MainTex", courtTex);
            var floor = GameObject.Find("MapleCourtFloor");
            if (floor != null)
            {
                var r = floor.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = courtMat; r.receiveShadows = true; }
            }
            var apron = GameObject.Find("GymApronFloor");
            if (apron != null)
            {
                Material apronMat = MakeMat(HexColor(0x717479), 0f, 0.04f);
                var r = apron.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = apronMat; r.receiveShadows = true; }
            }

            customVenueRoot = new GameObject("Venue_LunarCrater_1To1");
            customVenueRoot.transform.SetParent(transform, false);

            // A+ Pipeline: Prefer lossless Web-extracted Prefab (168 meshes, 85,388 verts, 44,940 tris, 100% Gate 1+2 parity)
            var aPlusPrefab = Resources.Load<GameObject>("AiBA/Venues/lunarCrater/lunarCrater_APlus");
            if (aPlusPrefab != null)
            {
                if (mainCam != null)
                {
                    var grade = mainCam.GetComponent<AiBAFilmicGrade>() ?? mainCam.gameObject.AddComponent<AiBAFilmicGrade>();
                    grade.ApplyVenuePreset("lunarCrater");
                }
                var inst = Instantiate(aPlusPrefab, customVenueRoot.transform, false);
                inst.name = "LunarCrater_APlus_Lossless";
                // GRK-03 exclusive progressive eclipse evolution (not FlowerCourt/Tianshan)
                AttachProgressiveEvolution(VenuePresetKind.LunarCrater);
                return;
            }

            // 1) Vacuum Starfield & Low-Angle Sun Corona Sky Dome
            Shader starShader = Resources.Load<Shader>("AiBA/Shaders/LunarStarfield") ?? Shader.Find("AiBA/LunarStarfield");
            if (starShader != null)
            {
                var starMat = new Material(starShader);
                starMat.SetVector("_SunDir", new Vector4(0.24f, 0.13f, -0.96f, 0f));
                venueMaterials.Add(starMat);
                var skyGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                skyGo.name = "LunarVacuumStarfield";
                skyGo.transform.SetParent(customVenueRoot.transform, false);
                skyGo.transform.position = Vector3.zero;
                skyGo.transform.localScale = Vector3.one * 420f;
                DestroyCollider(skyGo);
                var mr = skyGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = starMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // 2) Half-Lit Blue Earthrise in Upper-Right Sky (world-wonders.js:665-667, X negated)
            Shader earthShader = Resources.Load<Shader>("AiBA/Shaders/LunarEarth") ?? Shader.Find("AiBA/LunarEarth");
            if (earthShader != null)
            {
                var earthMat = new Material(earthShader);
                venueMaterials.Add(earthMat);
                var earthGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                earthGo.name = "LunarEarthrise";
                earthGo.transform.SetParent(customVenueRoot.transform, false);
                earthGo.transform.position = new Vector3(-9.5f, 13.8f, -72f);
                earthGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                earthGo.transform.localScale = new Vector3(14.5f, 14.5f, 1f);
                DestroyCollider(earthGo);
                var mr = earthGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = earthMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // 3) Seamless Lunar Regolith Plain + Procedural Displaced Crater Rim Terrain Ring
            Material regolithPlainMat = MakeMat(HexColor(0x696c72), 0f, 0.04f);
            CreateBox(customVenueRoot.transform, "LunarRegolithPlain", new Vector3(0f, -0.14f, -15f), new Vector3(180f, 0.2f, 180f), regolithPlainMat);
            BuildLunarCraterRimTerrain(customVenueRoot.transform);

            Material rockDarkMat = MakeMat(HexColor(0x464a52), 0.04f, 0.08f);
            Material rockLightMat = MakeMat(HexColor(0x7c8088), 0.02f, 0.06f);

            // 4) Apollo Gold-Foil Lunar Module (left, +13.2, 0, -17.5) + White Lattice Gantry Tower (+7.8, 0, -19.2)
            Material goldFoil = MakeMat(HexColor(0xb68816), 0.65f, 0.52f);
            Material cabinWhite = MakeMat(HexColor(0xc8ccd2), 0.15f, 0.26f);
            Material cabinSilver = MakeMat(HexColor(0x9ea4ae), 0.35f, 0.32f);
            Material darkMetal = MakeMat(HexColor(0x232730), 0.55f, 0.40f);
            Material glassDark = MakeMat(HexColor(0x0b1018), 0.45f, 0.85f);
            Vector3 lp = new Vector3(13.2f, 0f, -17.5f);
            // Octagonal descent stage (two crossed rotated boxes)
            var d1 = CreateBox(customVenueRoot.transform, "LanderDescentA", lp + Vector3.up * 2.15f, new Vector3(3.3f, 2.1f, 3.3f), goldFoil);
            var d2 = CreateBox(customVenueRoot.transform, "LanderDescentB", lp + Vector3.up * 2.15f, new Vector3(3.3f, 2.1f, 3.3f), goldFoil);
            d2.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            // Engine nozzle bell
            var bell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bell.name = "LanderEngineBell";
            bell.transform.SetParent(customVenueRoot.transform, false);
            bell.transform.position = lp + Vector3.up * 0.75f;
            bell.transform.localScale = new Vector3(1.55f, 0.65f, 1.55f);
            DestroyCollider(bell);
            bell.GetComponent<Renderer>().sharedMaterial = darkMetal;
            // Ascent cabin + angled front visor + triangular dark windows + top radar dishes
            CreateBox(customVenueRoot.transform, "LanderAscentMain", lp + Vector3.up * 4.05f, new Vector3(2.8f, 1.55f, 2.6f), cabinWhite);
            CreateBox(customVenueRoot.transform, "LanderAscentCrown", lp + Vector3.up * 4.95f, new Vector3(2.1f, 0.48f, 2.0f), cabinSilver);
            CreateBox(customVenueRoot.transform, "LanderWinL", lp + new Vector3(0.58f, 4.25f, 1.32f), new Vector3(0.52f, 0.44f, 0.08f), glassDark);
            CreateBox(customVenueRoot.transform, "LanderWinR", lp + new Vector3(-0.58f, 4.25f, 1.32f), new Vector3(0.52f, 0.44f, 0.08f), glassDark);
            CreateBox(customVenueRoot.transform, "LanderDishMast1", lp + new Vector3(0.55f, 5.55f, 0.2f), new Vector3(0.10f, 0.85f, 0.10f), darkMetal);
            var dish1 = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            dish1.name = "LanderDish1";
            dish1.transform.SetParent(customVenueRoot.transform, false);
            dish1.transform.position = lp + new Vector3(0.55f, 6.0f, 0.2f);
            dish1.transform.rotation = Quaternion.Euler(35f, 0f, -20f);
            dish1.transform.localScale = new Vector3(0.85f, 0.08f, 0.85f);
            DestroyCollider(dish1);
            dish1.GetComponent<Renderer>().sharedMaterial = cabinSilver;
            CreateBox(customVenueRoot.transform, "LanderDishMast2", lp + new Vector3(-0.65f, 5.50f, -0.1f), new Vector3(0.10f, 0.75f, 0.10f), darkMetal);
            // 4 splayed landing legs + circular footpads + front ladder
            foreach (var leg in new[] { new Vector3(-2.35f, 1.05f, -2.05f), new Vector3(2.35f, 1.05f, -2.05f), new Vector3(-2.35f, 1.05f, 2.05f), new Vector3(2.35f, 1.05f, 2.05f) })
            {
                Vector3 foot = lp + new Vector3(leg.x * 1.15f, 0.06f, leg.z * 1.15f);
                Vector3 hip = lp + new Vector3(leg.x * 0.55f, 2.45f, leg.z * 0.55f);
                Vector3 mid = (foot + hip) * 0.5f;
                Vector3 dir = hip - foot;
                var strut = CreateBox(customVenueRoot.transform, "LanderLeg", mid, new Vector3(0.14f, 0.14f, dir.magnitude), darkMetal);
                strut.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pad.name = "LanderPad";
                pad.transform.SetParent(customVenueRoot.transform, false);
                pad.transform.position = foot;
                pad.transform.localScale = new Vector3(0.95f, 0.08f, 0.95f);
                DestroyCollider(pad);
                pad.GetComponent<Renderer>().sharedMaterial = goldFoil;
            }

            // White Lattice Gantry Tower beside Lander (+7.8, 0, -19.2)
            Vector3 gp = new Vector3(7.8f, 0f, -19.2f);
            CreateBox(customVenueRoot.transform, "GantryBase", gp + Vector3.up * 0.18f, new Vector3(1.5f, 0.36f, 1.5f), cabinSilver);
            foreach (float gx in new[] { -0.52f, 0.52f })
                foreach (float gz in new[] { -0.45f, 0.45f })
                    CreateBox(customVenueRoot.transform, $"GantryCol_{gx}_{gz}", gp + new Vector3(gx, 3.3f, gz), new Vector3(0.10f, 6.4f, 0.10f), cabinWhite);
            for (int r = 0; r < 5; r++)
                CreateBox(customVenueRoot.transform, $"GantryRung_{r}", gp + new Vector3(0f, 1.1f + r * 1.2f, 0f), new Vector3(1.12f, 0.09f, 0.96f), cabinSilver);
            CreateBox(customVenueRoot.transform, "GantryArm", gp + new Vector3(-1.35f, 6.15f, 0f), new Vector3(3.1f, 0.24f, 0.36f), cabinWhite);

            // 5) Floating Orbital Space Station Scoreboard in Upper-Right Sky (-14.5, 10.6, -34)
            Material solarBlue = MakeMat(HexColor(0x1f497d), 0.45f, 0.60f);
            Vector3 sp = new Vector3(-14.5f, 10.6f, -34f);
            var hull = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hull.name = "OrbitalHull";
            hull.transform.SetParent(customVenueRoot.transform, false);
            hull.transform.position = sp + Vector3.up * 1.95f;
            hull.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            hull.transform.localScale = new Vector3(1.15f, 3.0f, 1.15f);
            DestroyCollider(hull);
            hull.GetComponent<Renderer>().sharedMaterial = cabinSilver;
            var node = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            node.name = "OrbitalDockNode";
            node.transform.SetParent(customVenueRoot.transform, false);
            node.transform.position = sp + new Vector3(0.2f, 2.55f, 0f);
            node.transform.localScale = new Vector3(0.85f, 0.75f, 0.85f);
            DestroyCollider(node);
            node.GetComponent<Renderer>().sharedMaterial = cabinWhite;
            CreateBox(customVenueRoot.transform, "OrbitalSolarL", sp + new Vector3(4.6f, 2.0f, 0f), new Vector3(3.1f, 1.85f, 0.08f), solarBlue);
            CreateBox(customVenueRoot.transform, "OrbitalSolarR", sp + new Vector3(-4.6f, 2.0f, 0f), new Vector3(3.1f, 1.85f, 0.08f), solarBlue);
            CreateBox(customVenueRoot.transform, "OrbitalBoardFrame", sp, new Vector3(7.4f, 2.75f, 0.28f), darkMetal);
            Texture2D ledTex = GenerateOrbitalScoreboardTexture();
            venueTextures.Add(ledTex);
            Shader unlitShader = Shader.Find("Unlit/Texture") ?? Shader.Find("Standard");
            Material ledMat = new Material(unlitShader);
            ledMat.mainTexture = ledTex;
            venueMaterials.Add(ledMat);
            var ledQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ledQuad.name = "OrbitalBoardLED";
            ledQuad.transform.SetParent(customVenueRoot.transform, false);
            ledQuad.transform.position = sp + new Vector3(0f, 0f, 0.16f);
            ledQuad.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            ledQuad.transform.localScale = new Vector3(7.0f, 2.4f, 1f);
            DestroyCollider(ledQuad);
            ledQuad.GetComponent<Renderer>().sharedMaterial = ledMat;

            // 6) Solar Comms Dish on Right (-11.2, 0, -18.5) + Lunar Rover (-4.2, 0, -15.2)
            CreateBox(customVenueRoot.transform, "CommsBase", new Vector3(-11.2f, 0.42f, -18.5f), new Vector3(1.6f, 0.84f, 1.6f), cabinWhite);
            CreateBox(customVenueRoot.transform, "CommsPanel", new Vector3(-11.2f, 1.02f, -18.5f), new Vector3(3.2f, 0.08f, 1.6f), solarBlue);
            CreateBox(customVenueRoot.transform, "CommsMast", new Vector3(-11.2f, 1.55f, -18.5f), new Vector3(0.14f, 1.15f, 0.14f), cabinSilver);
            var commsDish = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            commsDish.name = "CommsDish";
            commsDish.transform.SetParent(customVenueRoot.transform, false);
            commsDish.transform.position = new Vector3(-11.2f, 2.15f, -18.5f);
            commsDish.transform.rotation = Quaternion.Euler(32f, 15f, -25f);
            commsDish.transform.localScale = new Vector3(1.4f, 0.10f, 1.4f);
            DestroyCollider(commsDish);
            commsDish.GetComponent<Renderer>().sharedMaterial = cabinWhite;

            // Lunar Rover behind hoop right (with twin seats & helical high-gain antenna)
            Vector3 rp = new Vector3(-4.2f, 0f, -15.2f);
            CreateBox(customVenueRoot.transform, "RoverChassis", rp + Vector3.up * 0.55f, new Vector3(1.65f, 0.24f, 0.98f), goldFoil);
            CreateBox(customVenueRoot.transform, "RoverSeatL", rp + new Vector3(-0.22f, 0.88f, -0.18f), new Vector3(0.42f, 0.48f, 0.14f), cabinSilver);
            CreateBox(customVenueRoot.transform, "RoverSeatR", rp + new Vector3(0.22f, 0.88f, -0.18f), new Vector3(0.42f, 0.48f, 0.14f), cabinSilver);
            CreateBox(customVenueRoot.transform, "RoverAntennaMast", rp + new Vector3(0.62f, 1.05f, 0.28f), new Vector3(0.06f, 0.95f, 0.06f), cabinWhite);
            foreach (float wx in new[] { -0.62f, 0.62f })
                foreach (float wz in new[] { -0.52f, 0.52f })
                    CreateBox(customVenueRoot.transform, $"RoverWheel_{wx}_{wz}", rp + new Vector3(wx, 0.28f, wz), new Vector3(0.42f, 0.42f, 0.22f), darkMetal);

            // 7) Sculpted Faceted Basalt Boulders (angular polyhedra, zero smooth spheres!) & Lunar Crystal Shards
            Mesh lunarRockA = BuildJaggedRockMesh(1969);
            Mesh lunarRockB = BuildJaggedRockMesh(2026);
            venueMeshes.Add(lunarRockA);
            venueMeshes.Add(lunarRockB);
            Material[] crystalMats =
            {
                MakeEmissiveMat(HexColor(0x96eeff), HexColor(0x2da6dc) * 0.45f),
                MakeEmissiveMat(HexColor(0xffe4aa), HexColor(0xd48e28) * 0.35f),
                MakeEmissiveMat(HexColor(0xdff8f0), HexColor(0x4cc4a6) * 0.42f)
            };
            var boulderSpots = new (float x, float z, float s, bool hasCrystal)[]
            {
                (11.2f, -9.8f, 1.35f, true), (-11.0f, -9.2f, 1.25f, true),
                (12.8f, -3.4f, 1.15f, false), (-12.4f, -2.8f, 1.10f, false),
                (10.8f, 4.4f, 1.20f, true), (-11.6f, 4.8f, 1.30f, true),
                (6.4f, -14.8f, 0.95f, false), (-6.8f, -14.0f, 1.05f, false),
                (16.0f, -13.2f, 1.45f, true), (-15.5f, -12.4f, 1.35f, false),
                (8.6f, -12.0f, 0.85f, true), (-8.8f, -11.5f, 0.95f, true)
            };
            for (int i = 0; i < boulderSpots.Length; i++)
            {
                var bs = boulderSpots[i];
                var rock = new GameObject($"BasaltBoulder_{i}");
                rock.transform.SetParent(customVenueRoot.transform, false);
                rock.transform.position = new Vector3(bs.x, bs.s * 0.22f, bs.z);
                rock.transform.rotation = Quaternion.Euler(14f * i, 37f * i, 11f * i);
                rock.transform.localScale = new Vector3(bs.s * 1.15f, bs.s * 0.65f, bs.s * 0.92f);
                rock.AddComponent<MeshFilter>().sharedMesh = (i % 2 == 0) ? lunarRockA : lunarRockB;
                rock.AddComponent<MeshRenderer>().sharedMaterial = (i % 2 == 0) ? rockDarkMat : rockLightMat;

                if (bs.hasCrystal)
                {
                    Material cm = crystalMats[i % crystalMats.Length];
                    for (int k = 0; k < 2; k++)
                    {
                        float a = k * 2.4f + i;
                        var shard = CreateBox(customVenueRoot.transform, $"LunarCrystal_{i}_{k}",
                            new Vector3(bs.x + Mathf.Cos(a) * 0.35f, 0.42f + k * 0.14f, bs.z + Mathf.Sin(a) * 0.35f),
                            new Vector3(0.16f, 0.72f + k * 0.28f, 0.16f), cm);
                        shard.transform.rotation = Quaternion.Euler((k - 0.5f) * 18f, a * 57f, (k - 0.5f) * 14f);
                    }
                }
            }
            AttachProgressiveEvolution(VenuePresetKind.LunarCrater);
        }

        private void BuildLunarCraterRimTerrain(Transform parent)
        {
            const int segs = 72;
            const int rings = 14;
            float rMin = 24f;
            float rMax = 155f;

            var verts = new List<Vector3>((segs + 1) * (rings + 1));
            var cols = new List<Color>((segs + 1) * (rings + 1));
            var tris = new List<int>(segs * rings * 6);

            for (int r = 0; r <= rings; r++)
            {
                float rt = r / (float)rings;
                float rad = Mathf.Lerp(rMin, rMax, rt * rt * 0.65f + rt * 0.35f);
                // Smoothly rise from 0 at court plain up to rugged crater rim at mid-far distance
                float rimEnv = Mathf.Sin(rt * Mathf.PI) * Mathf.Pow(rt, 0.75f);
                for (int s = 0; s <= segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    float x = Mathf.Cos(a) * rad;
                    float z = Mathf.Sin(a) * rad - 10f;
                    float n1 = Mathf.Sin(a * 3f + 0.6f) * 0.45f + Mathf.Cos(a * 5f - 1.2f) * 0.30f;
                    float n2 = Mathf.Sin(a * 11f + rt * 4.5f) * 0.18f + Mathf.Cos(a * 17f - rt * 6.0f) * 0.12f;
                    float h = Mathf.Max(0f, (8.5f + 5.2f * n1 + 2.8f * n2) * rimEnv) - 0.15f;
                    verts.Add(new Vector3(x, h, z));

                    // Apollo sunlit ridge contrast (bright regolith on sunlit slopes, deep charcoal in shadowed folds)
                    float shade = Mathf.Clamp01(0.46f + 0.18f * n1 + 0.14f * n2 + (h / 16f) * 0.18f);
                    cols.Add(new Color(shade, shade * 1.01f, shade * 1.04f, 1f));
                }
            }

            int stride = segs + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int i0 = r * stride + s;
                    int i1 = i0 + 1;
                    int i2 = (r + 1) * stride + s;
                    int i3 = i2 + 1;
                    tris.Add(i0); tris.Add(i2); tris.Add(i1);
                    tris.Add(i1); tris.Add(i2); tris.Add(i3);
                }
            }

            var mesh = new Mesh { name = "LunarCraterRimMesh" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            venueMeshes.Add(mesh);

            var go = new GameObject("LunarCraterRimTerrain");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            Shader terrainShader = Resources.Load<Shader>("AiBA/Shaders/VertexColorTerrain") ?? Shader.Find("Standard");
            var mat = new Material(terrainShader);
            venueMaterials.Add(mat);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static Texture2D GenerateOrbitalScoreboardTexture()
        {
            const int w = 512, h = 192;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color bg = new Color(0.05f, 0.08f, 0.12f, 1f);
            Color cyan = new Color(0.40f, 0.78f, 0.92f, 1f);
            Color amber = new Color(0.95f, 0.68f, 0.24f, 1f);
            Color darkBox = new Color(0.09f, 0.13f, 0.19f, 1f);

            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = bg;
                    // Hazard stripes on top and bottom border
                    if (y < 14 || y >= h - 14)
                    {
                        bool stripe = ((x + y) / 14) % 2 == 0;
                        c = stripe ? amber * 0.82f : new Color(0.10f, 0.11f, 0.14f, 1f);
                    }
                    else if (x < 6 || x >= w - 6)
                    {
                        c = cyan * 0.75f;
                    }
                    else if (y > h - 42 && y < h - 22 && x > 18 && x < w - 18)
                    {
                        c = darkBox;
                    }
                    else if (y > 22 && y < h - 50)
                    {
                        // 3 telemetry panels: YOU | SHOT CLOCK | STREAK
                        bool inLeft = x > 18 && x < 162;
                        bool inMid = x > 176 && x < 336;
                        bool inRight = x > 350 && x < w - 18;
                        if (inLeft || inMid || inRight)
                        {
                            c = darkBox;
                            // Bright cyan panel frame
                            bool border = (y <= 25 || y >= h - 53) ||
                                (inLeft && (x <= 21 || x >= 159)) ||
                                (inMid && (x <= 179 || x >= 333)) ||
                                (inRight && (x <= 353 || x >= w - 21));
                            if (border) c = cyan;
                            // Simulated crisp LED 7-segment digits inside each box
                            if (y > 42 && y < 104)
                            {
                                int lx = inLeft ? (x - 42) : (inMid ? (x - 196) : (x - 374));
                                int ly = y - 42;
                                if (lx >= 0 && lx < 110)
                                {
                                    int digitIdx = lx / 36;
                                    int dx = lx % 36;
                                    if (dx < 26 && (inMid ? digitIdx < 3 : digitIdx < 2))
                                    {
                                        bool seg = (ly < 8 || ly > 54 || (dx < 7) || (dx > 18));
                                        if (seg) c = inMid ? amber : new Color(0.75f, 0.92f, 1.0f, 1f);
                                    }
                                }
                            }
                        }
                    }
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, false);
            return tex;
        }

        private void BuildBeachSunsetVenue()
        {
            // Exact code-level 1:1 port of frozen web v2.49.16:
            // src/rendering/world-places.js coast(s, b) + beachSunset dusk palette
            Vector3 sunDir = new Vector3(24f, 7.5f, -92f).normalized; // X negated for Unity left-handed -Z

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.76f, 0.56f, 0.62f);
            RenderSettings.fogStartDistance = 26f;
            RenderSettings.fogEndDistance = 195f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.74f, 0.48f, 0.62f) * 0.45f;
            RenderSettings.ambientEquatorColor = new Color(0.86f, 0.58f, 0.52f) * 0.36f;
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.32f, 0.36f) * 0.42f;

            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = new Color(0.74f, 0.52f, 0.60f);
                mainCam.farClipPlane = 450f;
            }

            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null)
            {
                var sun = keyGo.GetComponent<Light>();
                if (sun != null)
                {
                    sun.transform.rotation = Quaternion.LookRotation(-sunDir, Vector3.up);
                    sun.color = HexColor(0xffb88c);
                    sun.intensity = 1.15f;
                    sun.shadows = LightShadows.Soft;
                    sun.shadowStrength = 0.48f;
                }
            }
            var fillGo = GameObject.Find("ArenaCoolFillLight");
            if (fillGo != null)
            {
                var fill = fillGo.GetComponent<Light>();
                if (fill != null)
                {
                    fill.color = HexColor(0xd088b8);
                    fill.intensity = 0.20f;
                }
            }

            // Vice Beach teal-slate & flamingo-coral court texture
            Texture2D courtTex = CourtTextureGenerator.GenerateBeachSunsetCourtTexture();
            venueTextures.Add(courtTex);
            Material courtMat = MakeMat(Color.white, 0f, 0.10f);
            if (courtMat.HasProperty("_BaseMap")) courtMat.SetTexture("_BaseMap", courtTex);
            if (courtMat.HasProperty("_MainTex")) courtMat.SetTexture("_MainTex", courtTex);
            var floor = GameObject.Find("MapleCourtFloor");
            if (floor != null)
            {
                var r = floor.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = courtMat; r.receiveShadows = true; }
            }
            var apron = GameObject.Find("GymApronFloor");
            if (apron != null)
            {
                Material apronMat = MakeMat(HexColor(0x454c59), 0f, 0.08f);
                var r = apron.GetComponent<Renderer>();
                if (r != null) { r.sharedMaterial = apronMat; r.receiveShadows = true; }
            }

            customVenueRoot = new GameObject("Venue_BeachSunset_1To1");
            customVenueRoot.transform.SetParent(transform, false);

            // 1) Vice Beach Sunset Sky Dome (BeachSunsetSky.shader)
            Shader skyShader = Resources.Load<Shader>("AiBA/Shaders/BeachSunsetSky") ?? Shader.Find("AiBA/BeachSunsetSky");
            if (skyShader != null)
            {
                var skyMat = new Material(skyShader);
                skyMat.SetVector("_SunDir", new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
                venueMaterials.Add(skyMat);
                var skyGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                skyGo.name = "BeachSunsetSkyDome";
                skyGo.transform.SetParent(customVenueRoot.transform, false);
                skyGo.transform.position = Vector3.zero;
                skyGo.transform.localScale = Vector3.one * 380f;
                DestroyCollider(skyGo);
                var mr = skyGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = skyMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // 2) Shimmering Sunset Ocean (BeachSunsetOcean.shader)
            Shader oceanShader = Resources.Load<Shader>("AiBA/Shaders/BeachSunsetOcean") ?? Shader.Find("AiBA/BeachSunsetOcean");
            if (oceanShader != null)
            {
                var oceanMat = new Material(oceanShader);
                oceanMat.SetVector("_SunPos", new Vector4(24f, 7.5f, -92f, 0f));
                venueMaterials.Add(oceanMat);
                var oceanGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                oceanGo.name = "ViceBeachOcean";
                oceanGo.transform.SetParent(customVenueRoot.transform, false);
                oceanGo.transform.position = new Vector3(0f, -1.25f, -110f);
                oceanGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                oceanGo.transform.localScale = new Vector3(420f, 190f, 1f);
                DestroyCollider(oceanGo);
                var mr = oceanGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = oceanMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // 3) Low Tropical Grass Bluff + Golden Sand Cliff + Distant Purple Catalina Island
            CreateBox(customVenueRoot.transform, "TropicalGrassBluff", new Vector3(0f, -0.06f, -13.2f), new Vector3(120f, 0.14f, 5.4f), MakeMat(HexColor(0x4f7442), 0f, 0.08f));
            CreateBox(customVenueRoot.transform, "BluffEdge", new Vector3(0f, -0.32f, -16.2f), new Vector3(120f, 0.45f, 2.2f), MakeMat(HexColor(0x3a5a32), 0f, 0.08f));
            CreateBox(customVenueRoot.transform, "GoldenSandCliff", new Vector3(0f, -0.95f, -18.0f), new Vector3(130f, 1.0f, 2.8f), MakeMat(HexColor(0xd9c7a3), 0f, 0.06f));

            // Distant purple island silhouette (#5e4c72)
            Material islandMat = MakeMat(HexColor(0x5e4c72), 0f, 0.05f);
            var isl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            isl.name = "CatalinaIsland";
            isl.transform.SetParent(customVenueRoot.transform, false);
            isl.transform.position = new Vector3(18f, -1.6f, -118f);
            isl.transform.localScale = new Vector3(68f, 6.2f, 12f);
            DestroyCollider(isl);
            isl.GetComponent<Renderer>().sharedMaterial = islandMat;

            // 4) Ocean Drive Pastel Art Deco Hotels flanking Left (+X) & Right (-X)
            int[] hotelHex = { 0xf48fb1, 0x5eead4, 0xfde047, 0xc4b5fd };
            Material whiteTrim = MakeMat(Color.white, 0f, 0.16f);
            Material creamFin = MakeMat(HexColor(0xf5eedc), 0f, 0.12f);
            Material darkWin = MakeMat(HexColor(0x203846), 0.25f, 0.55f);
            Material pinkNeon = MakeEmissiveMat(HexColor(0xff2e88), HexColor(0xff2e88) * 1.15f);
            Material cyanNeon = MakeEmissiveMat(HexColor(0x18f0ff), HexColor(0x18f0ff) * 1.15f);
            Material promMat = MakeMat(HexColor(0x8c877c), 0f, 0.10f);

            foreach (int side in new[] { -1, 1 })
            {
                CreateBox(customVenueRoot.transform, $"OceanDriveWalk_{side}", new Vector3(side * 21f, -0.08f, 4f), new Vector3(5.6f, 0.10f, 48f), promMat);
                CreateBox(customVenueRoot.transform, $"OceanDriveCurb_{side}", new Vector3(side * 18.6f, 0.03f, 4f), new Vector3(0.14f, 0.14f, 48f), side > 0 ? cyanNeon : pinkNeon);
                for (int k = 0; k < 3; k++)
                {
                    float hz = -12f + k * 14f, hx = side * 24.5f, w = 7.2f, d = 10.5f, h = 11.0f + (k % 2) * 3.8f;
                    Material hMat = MakeMat(HexColor(hotelHex[(k + (side < 0 ? 2 : 0)) % 4]), 0f, 0.14f);
                    float faceX = hx - side * (w * 0.5f + 0.04f);
                    CreateBox(customVenueRoot.transform, $"DecoHotel_{side}_{k}", new Vector3(hx, h * 0.5f, hz), new Vector3(w, h, d), hMat);
                    CreateBox(customVenueRoot.transform, $"DecoCrown_{side}_{k}", new Vector3(hx, h + 0.24f, hz), new Vector3(w + 0.4f, 0.42f, d + 0.4f), whiteTrim);
                    CreateBox(customVenueRoot.transform, $"DecoFin_{side}_{k}", new Vector3(faceX - side * 0.26f, h * 0.55f, hz), new Vector3(0.42f, h * 0.85f, 1.2f), creamFin);
                    CreateBox(customVenueRoot.transform, $"DecoNeonVert_{side}_{k}", new Vector3(faceX - side * 0.50f, h * 0.56f, hz), new Vector3(0.14f, h * 0.76f, 0.34f), k % 2 == 0 ? cyanNeon : pinkNeon);
                    CreateBox(customVenueRoot.transform, $"DecoNeonRoof_{side}_{k}", new Vector3(faceX - side * 0.14f, h + 0.30f, hz), new Vector3(0.18f, 0.20f, d + 0.25f), k % 2 == 0 ? pinkNeon : cyanNeon);
                    for (float y = 2.6f; y < h - 1.2f; y += 2.8f)
                    {
                        CreateBox(customVenueRoot.transform, $"Visor_{side}_{k}_{y:F0}", new Vector3(faceX - side * 0.20f, y + 1.0f, hz), new Vector3(0.38f, 0.15f, d + 0.15f), creamFin);
                        for (float dz = -3.4f; dz <= 3.4f; dz += 2.2f)
                            CreateBox(customVenueRoot.transform, $"Win_{side}_{k}_{y:F0}_{dz:F0}", new Vector3(faceX, y, hz + dz), new Vector3(0.08f, 1.3f, 1.2f), darkWin);
                    }
                }
            }

            // 5) Pink & Mint Art Deco Lifeguard Tower on Left Bluff (+16.8, -12.5) + Yellow Surfboard
            const float tx = 16.8f, tz = -12.5f;
            Material pinkHotel = MakeMat(HexColor(0xf48fb1), 0f, 0.14f);
            Material mintDeck = MakeMat(HexColor(0x5eead4), 0f, 0.16f);
            Material surfYellow = MakeMat(HexColor(0xfacc15), 0.05f, 0.35f);
            foreach (float dx in new[] { -0.95f, 0.95f })
                foreach (float dz in new[] { -0.95f, 0.95f })
                    CreateBox(customVenueRoot.transform, $"LGPost_{dx}_{dz}", new Vector3(tx + dx, 0.72f, tz + dz), new Vector3(0.16f, 1.44f, 0.16f), creamFin);
            CreateBox(customVenueRoot.transform, "LGDeck", new Vector3(tx, 1.45f, tz), new Vector3(3.1f, 0.16f, 3.1f), mintDeck);
            CreateBox(customVenueRoot.transform, "LGCabin", new Vector3(tx, 2.45f, tz), new Vector3(2.35f, 1.8f, 2.35f), pinkHotel);
            CreateBox(customVenueRoot.transform, "LGWin", new Vector3(tx - 1.19f, 2.6f, tz), new Vector3(0.06f, 0.75f, 1.4f), darkWin);
            CreateBox(customVenueRoot.transform, "LGRoof", new Vector3(tx, 3.45f, tz), new Vector3(3.2f, 0.18f, 3.2f), whiteTrim);
            CreateBox(customVenueRoot.transform, "LGNeon", new Vector3(tx, 3.50f, tz), new Vector3(3.26f, 0.11f, 3.26f), pinkNeon);
            var board = CreateBox(customVenueRoot.transform, "Surfboard", new Vector3(tx - 1.65f, 0.78f, tz + 0.6f), new Vector3(0.12f, 1.65f, 0.42f), surfYellow);
            board.transform.rotation = Quaternion.Euler(0f, 0f, 14f);

            // 6) Coastal Palm Trees framing both sides of the court
            Material trunkMat = MakeMat(HexColor(0x6e543a), 0f, 0.10f);
            Material frondMat = MakeMat(HexColor(0x2f5e34), 0f, 0.12f);
            foreach (var pPos in new[] { new Vector3(13.2f, 0f, -9.2f), new Vector3(-13.2f, 0f, -9.2f), new Vector3(14.5f, 0f, 3.0f), new Vector3(-14.5f, 0f, 3.0f) })
            {
                CreateBox(customVenueRoot.transform, "PalmTrunk", pPos + Vector3.up * 3.0f, new Vector3(0.42f, 6.0f, 0.42f), trunkMat);
                for (int f = 0; f < 6; f++)
                {
                    float a = f * Mathf.PI / 3f;
                    var fr = CreateBox(customVenueRoot.transform, $"Frond_{f}", pPos + new Vector3(Mathf.Cos(a) * 1.4f, 6.0f, Mathf.Sin(a) * 1.4f), new Vector3(2.4f, 0.12f, 0.52f), frondMat);
                    fr.transform.rotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, -14f);
                }
            }

            // 7) Signature Pink Flamingos wading on bluff + Distant Coral Sunset Blimp + Speedboats
            Material flamMat = MakeMat(HexColor(0xff4d88), 0f, 0.18f);
            foreach (float fx in new[] { 9.2f, 7.6f, 6.1f, -7.8f, -9.5f })
            {
                CreateBox(customVenueRoot.transform, $"FlamLeg_{fx:F1}", new Vector3(fx, 0.32f, -14.2f), new Vector3(0.05f, 0.64f, 0.05f), flamMat);
                CreateBox(customVenueRoot.transform, $"FlamBody_{fx:F1}", new Vector3(fx, 0.68f, -14.2f), new Vector3(0.42f, 0.24f, 0.26f), flamMat);
                CreateBox(customVenueRoot.transform, $"FlamNeck_{fx:F1}", new Vector3(fx - 0.16f, 0.94f, -14.2f), new Vector3(0.08f, 0.36f, 0.08f), flamMat);
            }

            // Distant cruising sunset blimp (matching web_beachsunset.png upper-left sky!)
            Material blimpBody = MakeMat(HexColor(0xe6957c), 0.1f, 0.25f);
            Material blimpGondola = MakeMat(HexColor(0x4a2a28), 0.1f, 0.20f);
            var blimp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            blimp.name = "ViceSunsetBlimp";
            blimp.transform.SetParent(customVenueRoot.transform, false);
            blimp.transform.position = new Vector3(8.5f, 13.5f, -68f);
            blimp.transform.localScale = new Vector3(11.5f, 3.8f, 3.8f);
            DestroyCollider(blimp);
            blimp.GetComponent<Renderer>().sharedMaterial = blimpBody;
            CreateBox(customVenueRoot.transform, "BlimpGondola", new Vector3(8.5f, 11.4f, -68f), new Vector3(3.2f, 0.75f, 1.1f), blimpGondola);
            CreateBox(customVenueRoot.transform, "BlimpTailFin", new Vector3(13.8f, 14.5f, -68f), new Vector3(1.8f, 2.2f, 0.15f), flamMat);

            // Speedboats on horizon
            Material boatWhite = MakeMat(Color.white, 0.1f, 0.35f);
            CreateBox(customVenueRoot.transform, "Speedboat1", new Vector3(9.5f, -0.95f, -38f), new Vector3(3.2f, 0.45f, 0.95f), boatWhite);
            CreateBox(customVenueRoot.transform, "Speedboat2", new Vector3(-11.2f, -0.95f, -44f), new Vector3(3.0f, 0.42f, 0.90f), boatWhite);
            AttachProgressiveEvolution(VenuePresetKind.BeachSunset);
        }

        private void BuildCatenaryCable(Transform parent, string name, Vector3 a, Vector3 b, float sag, float radius, Material mat)
        {
            const int segs = 16;
            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs;
                float t1 = (i + 1) / (float)segs;
                Vector3 p0 = Vector3.Lerp(a, b, t0) - Vector3.up * (4f * sag * t0 * (1f - t0));
                Vector3 p1 = Vector3.Lerp(a, b, t1) - Vector3.up * (4f * sag * t1 * (1f - t1));
                Vector3 mid = (p0 + p1) * 0.5f;
                Vector3 dir = p1 - p0;
                var seg = CreateBox(parent, $"{name}_{i}", mid, new Vector3(radius * 2f, radius * 2f, dir.magnitude + 0.04f), mat);
                if (dir.sqrMagnitude > 1e-6f) seg.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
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


        /// <summary>
        /// GRK-03 · Wire progressive evolution onto Rainforest / ChristmasEve / LunarCrater / BeachSunset only.
        /// FlowerCourt (Tianshan) stays on GRK-01 weather/bloom controllers — never attach here (PIT-04).
        /// Controllers live on customVenueRoot and are destroyed with ClearCustomVenue on switch.
        /// </summary>
        private void AttachProgressiveEvolution(VenuePresetKind kind)
        {
            if (customVenueRoot == null) return;
            if (kind != VenuePresetKind.Rainforest
                && kind != VenuePresetKind.ChristmasEve
                && kind != VenuePresetKind.LunarCrater
                && kind != VenuePresetKind.BeachSunset)
            {
                return;
            }

            var ctrl = customVenueRoot.GetComponent<ProgressiveVenuesEvolutionController>()
                       ?? customVenueRoot.AddComponent<ProgressiveVenuesEvolutionController>();
            ctrl.AttachToVenue(kind, customVenueRoot);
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
