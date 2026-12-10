using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>
    /// Code-level 1:1 NBA Arena &amp; Theater 90s Broadcast Venue Controller:
    /// - VEN-01 (Indoor Classic): 180-deg curved 9-tier stadium bowl, VIP concourse suites,
    ///   420+ GPU-instanced seated spectators, Lakers retired jersey banners, red 24 shot clock.
    /// - VEN-02 (Theater 90s): Exact code-level 1:1 port of frozen web v2.49.16
    ///   src/rendering/court.js + src/rendering/environments.js + src/rendering/floor-reflect.js:
    ///   * Northern Hard Maple #c89c5e court + Bulls Burgundy key + regulation markings
    ///   * Real-time planar floor reflection (y = 0 mirrored camera + Fresnel wood-grain blur)
    ///   * Exact #233142 (2.5m..26.5m) theater fog + #141b27 dark void + warm stage spotlight
    ///   * Cylindrical 3-octave FBM haze veil + 3 Fresnel volumetric spotlight shafts
    ///   * 6 fog-exempt floating retro lightboxes (CLASSIC, 90s, FINALS, SHOWTIME, LIVE, ARENA)
    ///   * 3 PBR "aiBA CLASSIC" perimeter boards + 130 floating dust motes
    /// </summary>
    public sealed class IndoorArenaAtmosphere : MonoBehaviour
    {
        private sealed class CrowdBatch
        {
            public Material material;
            public readonly List<Matrix4x4> baseMatrices = new List<Matrix4x4>(128);
            public readonly List<float> phases = new List<float>(128);
            public Matrix4x4[] runtimeMatrices;
        }

        private readonly List<CrowdBatch> crowdBatches = new List<CrowdBatch>(8);
        private readonly List<Material> runtimeMaterials = new List<Material>(48);
        private readonly List<Texture2D> runtimeTextures = new List<Texture2D>(24);
        private readonly List<Mesh> runtimeMeshes = new List<Mesh>(8);
        private readonly List<GameObject> hiddenDemoWalls = new List<GameObject>(8);

        private Transform arenaRoot;
        private GameObject indoorApronGroup;
        private GameObject indoorBannersGroup;
        private GameObject indoorGoldApronGroup;
        private GameObject indoorVolumetricBeamsGroup;
        private GameObject theaterVolumetricBeamsGroup;
        private GameObject concourseGroup;
        private GameObject theaterAtmosphereGroup;
        private GameObject theaterCrimsonBorderGroup;
        private GameObject theaterVipAndPropsGroup;
        private GameObject theaterUpperCrowdGroup;
        private GameObject sharedCameraFlashesGroup;
        private GameObject theaterAPlusInstance;
        private GameObject indoorAPlusInstance;

        private Light stageSpotlight;
        private Light stageSideFillLeft;
        private Light stageSideFillRight;
        private Light sceneKeyLight;
        private Light sceneFillLight;
        private PlanarFloorReflection planarReflection;

        private Texture2D indoorCourtTex;
        private Texture2D theaterCourtTex;
        private Material courtFloorMat;
        private Material indoorAPlusCourtFloorMat;
        private Material theaterAPlusCeilingMat;
        private Material apronFloorMat;
        private Material theaterHazeMat;
        private Material indoorBeamMat;
        private Material theaterBeamMat;
        private float atmosphereClock;

        /// <summary>U-LIGHTSHOW-01 Web indoor uStrength.</summary>
        public const float IndoorBeamStrength = 0.068f;
        /// <summary>U-LIGHTSHOW-01 Web theater90s uStrength.</summary>
        public const float TheaterBeamStrength = 0.105f;

        public int IndoorVolumetricBeamCount { get; private set; }
        public int TheaterVolumetricBeamCount { get; private set; }
        public float AtmosphereClock => atmosphereClock;
        public bool IndoorBeamsActive => indoorVolumetricBeamsGroup != null && indoorVolumetricBeamsGroup.activeSelf;
        public bool TheaterBeamsActive => theaterVolumetricBeamsGroup != null && theaterVolumetricBeamsGroup.activeSelf;
        public float IndoorBeamMaterialStrength => indoorBeamMat != null && indoorBeamMat.HasProperty("_Strength") ? indoorBeamMat.GetFloat("_Strength") : -1f;
        public float TheaterBeamMaterialStrength => theaterBeamMat != null && theaterBeamMat.HasProperty("_Strength") ? theaterBeamMat.GetFloat("_Strength") : -1f;

        private Mesh spectatorMesh;
        private Quaternion spectatorMeshRotOffset = Quaternion.Euler(-90f, 0f, 0f);
        private float spectatorMeshScale = 1f;
        private Vector3 spectatorMeshPivotOffset;

        private TrainingGymRackRushDriver liveDriver;
        private VenueCrowdReactionController crowdReaction;
        private ArenaShowFeedbackController arenaShow;
        private ShotStreakVfxController streakVfx;
        private VictoryCinematicController victoryCinematic;
        private Texture2D shotClockTex;
        private int lastClockSec = -1;
        private int makeStreak;
        private bool built;
        private bool arenaVisible = true;
        private bool subscribed;
        private bool isTheaterMode;
        private float cheerTimer;

        private void Awake()
        {
            BuildIfNeeded();
        }

        private void Start()
        {
            liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            TrySubscribe();
        }

        private void OnEnable() => TrySubscribe();

        private void OnDisable()
        {
            if (subscribed && liveDriver != null && liveDriver.Session != null)
            {
                liveDriver.Session.NoticePublished -= HandleNotice;
                subscribed = false;
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < runtimeMaterials.Count; i++)
                if (runtimeMaterials[i] != null) DestroySafe(runtimeMaterials[i]);
            runtimeMaterials.Clear();
            for (int i = 0; i < runtimeTextures.Count; i++)
                if (runtimeTextures[i] != null) DestroySafe(runtimeTextures[i]);
            runtimeTextures.Clear();
            for (int i = 0; i < runtimeMeshes.Count; i++)
                if (runtimeMeshes[i] != null) DestroySafe(runtimeMeshes[i]);
            runtimeMeshes.Clear();
        }

        private void TrySubscribe()
        {
            if (subscribed || liveDriver == null || liveDriver.Session == null) return;
            liveDriver.Session.NoticePublished += HandleNotice;
            subscribed = true;
        }

        private VenueCrowdReactionController EnsureCrowdReaction()
        {
            if (crowdReaction == null)
                crowdReaction = GetComponent<VenueCrowdReactionController>() ?? gameObject.AddComponent<VenueCrowdReactionController>();
            return crowdReaction;
        }

        private ArenaShowFeedbackController EnsureArenaShow()
        {
            if (arenaShow == null)
                arenaShow = GetComponent<ArenaShowFeedbackController>() ?? gameObject.AddComponent<ArenaShowFeedbackController>();
            return arenaShow;
        }

        private ShotStreakVfxController EnsureStreakVfx()
        {
            if (streakVfx == null)
                streakVfx = GetComponent<ShotStreakVfxController>() ?? gameObject.AddComponent<ShotStreakVfxController>();
            return streakVfx;
        }

        private VictoryCinematicController EnsureVictoryCinematic()
        {
            if (victoryCinematic == null)
                victoryCinematic = GetComponent<VictoryCinematicController>() ?? gameObject.AddComponent<VictoryCinematicController>();
            return victoryCinematic;
        }

        private void HandleNotice(RackRushNotice notice)
        {
            if (notice.kind == RackRushEvent.LevelEnded)
            {
                Vector3 focus = new Vector3(0f, 0f, -0.05f);
                if (liveDriver != null && liveDriver.Session != null)
                {
                    var o = liveDriver.Session.CurrentShooterOrigin;
                    focus = new Vector3((float)o.x, 0f, (float)o.z);
                }
                EnsureVictoryCinematic().TriggerVictory(focus, true);
            }
            else if (notice.kind == RackRushEvent.ShotResolved)
            {
                if (notice.made)
                {
                    makeStreak++;
                    cheerTimer = 1.75f;
                    crowdReaction?.TriggerMake(makeStreak, makeStreak >= 3);
                    Vector3 spotPos = new Vector3(0f, 0f, -0.05f);
                    if (liveDriver != null && liveDriver.Session != null)
                    {
                        var o = liveDriver.Session.CurrentShooterOrigin;
                        spotPos = new Vector3((float)o.x, 0f, (float)o.z);
                    }
                    arenaShow?.TriggerMake(makeStreak, spotPos);
                    EnsureStreakVfx().TriggerMakeBurst(TrainingGymConfig.HoopCenter, makeStreak, true);
                }
                else
                {
                    makeStreak = 0;
                    crowdReaction?.TriggerMiss();
                    arenaShow?.TriggerMiss();
                }
            }
        }

        private void Update()
        {
            if (!built) return;
            float dt = Time.deltaTime;
            if (cheerTimer > 0f) cheerTimer = Mathf.Max(0f, cheerTimer - dt);

            // PIT-02: pause from IsGameplayPaused / menu — never Time.timeScale alone for FX clocks
            bool paused = liveDriver != null
                ? (liveDriver.IsInMenu || liveDriver.IsGameplayPaused)
                : Time.timeScale <= 0.001f;
            crowdReaction?.SetPaused(paused);
            arenaShow?.SetPaused(paused);
            streakVfx?.SetPaused(paused);
            victoryCinematic?.SetPaused(paused);
            AdvanceAtmosphereClock(paused ? 0f : dt);

            if (shotClockTex != null && liveDriver != null && liveDriver.Session != null)
            {
                int sec = liveDriver.IsInMenu ? 24 : Mathf.Clamp(Mathf.CeilToInt(liveDriver.Session.Current.remainingTicks / 60f), 0, 99);
                if (sec != lastClockSec)
                {
                    lastClockSec = sec;
                    RedrawShotClock(sec);
                }
            }

            bool hasAPlusActive = (theaterAPlusInstance != null && theaterAPlusInstance.activeSelf) ||
                                  (indoorAPlusInstance != null && indoorAPlusInstance.activeSelf);
            if (arenaVisible && !hasAPlusActive)
                RenderInstancedCrowd();
        }

        /// <summary>
        /// Web <c>updateTheater90s</c> / <c>arenaBeams.uTime</c> clock. Pass dt=0 when paused (PIT-02).
        /// </summary>
        public void AdvanceAtmosphereClock(float dt)
        {
            if (dt > 0f) atmosphereClock += dt;
            if (indoorBeamMat != null && indoorBeamMat.HasProperty("_BeamTime"))
                indoorBeamMat.SetFloat("_BeamTime", atmosphereClock);
            if (theaterBeamMat != null && theaterBeamMat.HasProperty("_BeamTime"))
                theaterBeamMat.SetFloat("_BeamTime", atmosphereClock);
            if (theaterHazeMat != null && theaterHazeMat.HasProperty("_HazeTime"))
                theaterHazeMat.SetFloat("_HazeTime", atmosphereClock);
        }

        /// <summary>
        /// Toggles all indoor arena geometry, A+ indoor/theater world-origin prefabs, and GPU-instanced indoor crowd.
        /// Must be called with false whenever switching to any outdoor venue so zero indoor stands/spectators leak outdoors.
        /// </summary>
        public void SetArenaVisible(bool visible)
        {
            arenaVisible = visible;
            var arenaRoot = transform.Find("IndoorArenaAtmosphereRoot");
            if (arenaRoot != null) arenaRoot.gameObject.SetActive(visible);
            if (!visible)
            {
                makeStreak = 0;
                crowdReaction?.ResetOnSwitch();
                arenaShow?.ResetOnSwitch();
                streakVfx?.ResetOnSwitch();
                victoryCinematic?.StopAndReset();
                if (theaterAPlusInstance != null) theaterAPlusInstance.SetActive(false);
                if (indoorAPlusInstance != null) indoorAPlusInstance.SetActive(false);
                Shader.SetGlobalFloat("_AiBAIndoorStandDarken", 0f);
                Shader.SetGlobalFloat("_AiBAIndoorFloorLift", 0f);
                var mainCam = Camera.main;
                if (mainCam != null)
                {
                    var floorRefl = mainCam.GetComponent<AiBAPlanarFloorReflection>();
                    if (floorRefl != null) floorRefl.activeForCurrentVenue = false;
                }
            }
        }

        public void SetTheaterMode(bool theater)
        {
            isTheaterMode = theater;
            if (!built) BuildIfNeeded();

            if (indoorBannersGroup != null) indoorBannersGroup.SetActive(!theater);
            if (indoorApronGroup != null) indoorApronGroup.SetActive(!theater);
            if (indoorGoldApronGroup != null) indoorGoldApronGroup.SetActive(!theater);
            // U-LIGHTSHOW-01 unique writer: Web buildArenaVolumetricBeams stays on even when A+ geometry loads
            if (indoorVolumetricBeamsGroup != null) indoorVolumetricBeamsGroup.SetActive(!theater);
            if (theaterVolumetricBeamsGroup != null) theaterVolumetricBeamsGroup.SetActive(theater);
            if (concourseGroup != null) concourseGroup.SetActive(!theater);
            if (theaterAtmosphereGroup != null) theaterAtmosphereGroup.SetActive(theater);
            if (theaterCrimsonBorderGroup != null) theaterCrimsonBorderGroup.SetActive(theater);
            // Both Indoor Lakers Arena and Theater 90s share packed courtside VIP rows, baseline mascots/photographers, and camera flashes!
            if (theaterVipAndPropsGroup != null) theaterVipAndPropsGroup.SetActive(true);
            if (theaterUpperCrowdGroup != null) theaterUpperCrowdGroup.SetActive(theater);
            if (sharedCameraFlashesGroup != null) sharedCameraFlashesGroup.SetActive(true);
            if (stageSideFillLeft != null)
            {
                stageSideFillLeft.enabled = true;
                // W3-GRK-01: indoor courtside warm fills were washing the left/right stands.
                // Keep the Theater 90s courtside value; cut indoor only.
                stageSideFillLeft.intensity = theater ? 3.8f : 0.85f;
            }
            if (stageSideFillRight != null)
            {
                stageSideFillRight.enabled = true;
                stageSideFillRight.intensity = theater ? 3.8f : 0.85f;
            }

            if (theater)
            {
                if (indoorAPlusInstance != null) indoorAPlusInstance.SetActive(false);
                if (theaterAPlusInstance == null)
                {
                    var aPlusPrefab = Resources.Load<GameObject>("AiBA/Venues/theater90s/theater90s_APlus");
                    if (aPlusPrefab != null)
                    {
                        // Mount at world origin (matching Codex b64019d iPhone fix) to avoid duplicate legacy shell overlap
                        theaterAPlusInstance = Instantiate(aPlusPrefab, Vector3.zero, Quaternion.identity);
                        theaterAPlusInstance.name = "Theater90s_APlus_Lossless";
                    }
                }
                if (theaterAPlusInstance != null)
                {
                    theaterAPlusInstance.SetActive(true);
                    AiBAWave2RenderParity.ApplyAfterAPlusMount(theaterAPlusInstance);
                    AiBAWave2RenderParity.HideUnityPlaceholderStanchion();
                    EnsureCrowdReaction().AttachToVenueRoot(theaterAPlusInstance);
                    EnsureArenaShow().AttachToVenueRoot(theaterAPlusInstance, true);
                    if (theaterAtmosphereGroup != null) theaterAtmosphereGroup.SetActive(false);
                    // U-LIGHTSHOW-01: 3 Web Fresnel columns stay unique writer under A+
                    if (theaterVolumetricBeamsGroup != null) theaterVolumetricBeamsGroup.SetActive(true);
                    if (theaterVipAndPropsGroup != null) theaterVipAndPropsGroup.SetActive(false);
                    if (theaterUpperCrowdGroup != null) theaterUpperCrowdGroup.SetActive(false);
                    if (theaterCrimsonBorderGroup != null) theaterCrimsonBorderGroup.SetActive(false);
                    var mainCam = Camera.main;
                    if (mainCam != null)
                    {
                        var grade = mainCam.GetComponent<AiBAFilmicGrade>() ?? mainCam.gameObject.AddComponent<AiBAFilmicGrade>();
                        grade.ApplyVenuePreset("theater90s");
                        var floorRefl = mainCam.GetComponent<AiBAPlanarFloorReflection>() ?? mainCam.gameObject.AddComponent<AiBAPlanarFloorReflection>();
                        floorRefl.courtY = 0.015f;
                        // Linear: 0.45 planar painted hot spots and black stands into the maple.
                        floorRefl.reflectionStrength = 0.18f;
                        floorRefl.activeForCurrentVenue = true;
                    }
                }
            }
            else
            {
                if (theaterAPlusInstance != null) theaterAPlusInstance.SetActive(false);
                if (indoorAPlusInstance == null)
                {
                    var aPlusPrefab = Resources.Load<GameObject>("AiBA/Venues/indoor/indoor_APlus");
                    if (aPlusPrefab != null)
                    {
                        indoorAPlusInstance = Instantiate(aPlusPrefab, Vector3.zero, Quaternion.identity);
                        indoorAPlusInstance.name = "Indoor_APlus_Lossless";
                    }
                }
                if (indoorAPlusInstance != null)
                {
                    indoorAPlusInstance.SetActive(true);
                    AiBAWave2RenderParity.ApplyAfterAPlusMount(indoorAPlusInstance);
                    AiBAWave2RenderParity.HideUnityPlaceholderStanchion();
                    EnsureCrowdReaction().AttachToVenueRoot(indoorAPlusInstance);
                    EnsureArenaShow().AttachToVenueRoot(indoorAPlusInstance, false);
                    if (indoorBannersGroup != null) indoorBannersGroup.SetActive(false);
                    if (indoorApronGroup != null) indoorApronGroup.SetActive(false);
                    if (indoorGoldApronGroup != null) indoorGoldApronGroup.SetActive(false);
                    // U-LIGHTSHOW-01: keep IndoorVolumetricBeams (2 Web columns) — do not subordinate to A+
                    if (indoorVolumetricBeamsGroup != null) indoorVolumetricBeamsGroup.SetActive(true);
                    if (concourseGroup != null) concourseGroup.SetActive(false);
                    if (theaterVipAndPropsGroup != null) theaterVipAndPropsGroup.SetActive(false);
                    var mainCam = Camera.main;
                    if (mainCam != null)
                    {
                        var grade = mainCam.GetComponent<AiBAFilmicGrade>() ?? mainCam.gameObject.AddComponent<AiBAFilmicGrade>();
                        grade.ApplyVenuePreset("indoor");
                        var floorRefl = mainCam.GetComponent<AiBAPlanarFloorReflection>() ?? mainCam.gameObject.AddComponent<AiBAPlanarFloorReflection>();
                        floorRefl.courtY = 0.015f;
                        // Brighter maple + readable sheen after stand wash dial-down.
                        floorRefl.reflectionStrength = 0.28f;
                        floorRefl.activeForCurrentVenue = true;
                    }
                }
            }

            ApplyCourtAndApronMaterial(theater);
            if (planarReflection != null)
                // Filmic double-gamma removed; lift planar a notch toward Web maple sheen.
                planarReflection.SetEnabled(true, theater ? 0.18f : 0.12f);

            if (theater)
            {
                // Gamma-era Web fog was #233142 near=2.5 far=26.5. In Linear that start
                // sits on the camera and the dark fog color holes the upper bowl.
                // Retune: lifted slate, start 8.5, end 48 (U-LIGHTSHOW gate follows this).
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                // Web left panel: cold-blue bowl air. Slightly cooler/lighter than 0x46586e.
                RenderSettings.fogColor = HexColor(0x4a6280);
                RenderSettings.fogStartDistance = 8.5f;
                RenderSettings.fogEndDistance = 52f;

                RenderSettings.ambientMode = AmbientMode.Trilight;
                // before: sky *0.28, equator *0.24, ground *0.34
                RenderSettings.ambientSkyColor = HexColor(0x36475f) * 1.15f;
                RenderSettings.ambientEquatorColor = HexColor(0x4a5f7c) * 0.98f;
                RenderSettings.ambientGroundColor = HexColor(0x7c5428) * 0.95f;

                if (Camera.main != null)
                {
                    Camera.main.clearFlags = CameraClearFlags.SolidColor;
                    Camera.main.backgroundColor = HexColor(0x141b27);
                }

                if (sceneKeyLight != null)
                {
                    sceneKeyLight.color = HexColor(0xffdfa8);
                    sceneKeyLight.intensity = 0.58f; // was 0.42 — lift rim / player backs
                }
                if (sceneFillLight != null)
                {
                    sceneFillLight.color = HexColor(0x465c78);
                    sceneFillLight.intensity = 0.62f; // was 0.12
                }
                if (stageSpotlight != null)
                {
                    stageSpotlight.transform.position = new Vector3(-3.8f, 16.5f, 3.0f);
                    stageSpotlight.transform.LookAt(new Vector3(0f, 0.7f, -4.2f));
                    stageSpotlight.color = HexColor(0xffe8ba);
                    // was 5.4 / 56° / inner 18 — Linear foot pool burned white-yellow
                    stageSpotlight.intensity = 1.30f;
                    stageSpotlight.range = 48f;
                    stageSpotlight.spotAngle = 72f;
                    stageSpotlight.innerSpotAngle = 32f;
                }
            }
            else
            {
                // Post-Filmic: Build-43 stand-fill / lifted fog washed the bowl white while maple stayed muddy.
                // Target Web left panel ratio — dark stands + bright light maple (not 1:1 claim).
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                // Darker cool fog; start pushed past the near bowl so stands keep depth.
                RenderSettings.fogColor = HexColor(0x0c121c);
                RenderSettings.fogStartDistance = 36f;
                RenderSettings.fogEndDistance = 95f;

                RenderSettings.ambientMode = AmbientMode.Trilight;
                // Cut sky/equator wash harder; warm ground bounce still feeds maple.
                // W3-GRK-01: Build 44 stands ~98 vs Web stands ~34–56. Cut cool sky/equator wash.
                RenderSettings.ambientSkyColor = HexColor(0x1e2a3c) * 0.14f;
                RenderSettings.ambientEquatorColor = HexColor(0x2a3648) * 0.12f;
                RenderSettings.ambientGroundColor = HexColor(0x6a4824) * 1.10f;

                if (Camera.main != null)
                {
                    Camera.main.clearFlags = CameraClearFlags.SolidColor;
                    Camera.main.backgroundColor = HexColor(0x05070e);
                }
                if (sceneKeyLight != null)
                {
                    sceneKeyLight.color = HexColor(0xffe6c0);
                    sceneKeyLight.intensity = 0.92f; // brighten court key after stand wash dial-down
                }
                if (sceneFillLight != null)
                {
                    sceneFillLight.color = HexColor(0x5a6a88);
                    sceneFillLight.intensity = 0.08f; // W3-GRK-01: directional cool fill still lit the bowl
                }
                if (stageSpotlight != null)
                {
                    stageSpotlight.transform.position = new Vector3(-5.2f, 16.5f, 3.8f);
                    stageSpotlight.transform.LookAt(new Vector3(0f, 0.8f, -4.0f));
                    stageSpotlight.color = HexColor(0xfff0d2);
                    // was 4.9 / 68° / inner 22 — Linear foot pool burned white-yellow
                    // W3-GRK-01: narrower court pool so maple brightens without flooding the bowl.
                    stageSpotlight.intensity = 1.55f;
                    stageSpotlight.range = 46f;
                    stageSpotlight.spotAngle = 52f;
                    stageSpotlight.innerSpotAngle = 26f;
                }
            }

            AiBAWave2RenderParity.EnsureLinearStandFill(theater);
            // W3-GRK-01: bowl geometry is mostly unlit / base-lit, so light cuts barely moved
            // stands (~103). Upper-frame darken + lower-frame maple lift are applied in FilmicGrade.
            // W3-GRK-03: theater upper bowl stayed ~110–140 vs frozen Web ~8–25.
            // Fog/ambient cuts did not move it. Reuse the existing portrait upper-frame
            // darken (saturates at 0.52) and a small lower-frame floor lift. Outdoor
            // venues clear both globals in SetArenaVisible(false).
            Shader.SetGlobalFloat("_AiBAIndoorStandDarken", 1f);
            Shader.SetGlobalFloat("_AiBAIndoorFloorLift", theater ? 0.10f : 0.22f);
            if (theater)
                DarkenTheaterAPlusCeiling();
            if (!theater)
                BrightenIndoorAPlusCourtFloor();
            var nudgeCam = Camera.main;
            if (nudgeCam != null)
            {
                var nudgeGrade = nudgeCam.GetComponent<AiBAFilmicGrade>();
                if (nudgeGrade != null)
                    AiBAWave2RenderParity.ApplyLinearGradeNudge(nudgeGrade, theater);
            }
        }

        public void RenderCrowdForEditModeCapture()
        {
            if (!built) return;
            bool hasAPlusActive = (theaterAPlusInstance != null && theaterAPlusInstance.activeSelf) ||
                                  (indoorAPlusInstance != null && indoorAPlusInstance.activeSelf);
            if (arenaVisible && !hasAPlusActive)
                RenderInstancedCrowd();
        }

        public void RenderForEditModeCapture(Camera cam)
        {
            if (!built) return;
            bool hasAPlusActive = (theaterAPlusInstance != null && theaterAPlusInstance.activeSelf) ||
                                  (indoorAPlusInstance != null && indoorAPlusInstance.activeSelf);
            if (arenaVisible && !hasAPlusActive)
                RenderInstancedCrowd();
            if (planarReflection != null && cam != null && arenaVisible)
                planarReflection.RenderReflectionForCamera(cam);
        }

        public void BuildIfNeeded()
        {
            if (built) return;
            built = true;

            var existing = transform.Find("IndoorArenaAtmosphereRoot");
            if (existing != null) DestroySafe(existing.gameObject);

            var rootGo = new GameObject("IndoorArenaAtmosphereRoot");
            rootGo.transform.SetParent(transform, false);
            arenaRoot = rootGo.transform;

            HideSmallDemoWalls();
            CacheSceneLights();
            CacheSpectatorMesh();
            ConfigureBaseLighting();

            planarReflection = GetComponent<PlanarFloorReflection>() ?? gameObject.AddComponent<PlanarFloorReflection>();

            Material bowlConcreteMat = MakeMat(new Color(0.10f, 0.11f, 0.15f), 0.10f, 0.18f);
            Material bowlStepMat = MakeMat(new Color(0.14f, 0.15f, 0.20f), 0.12f, 0.22f);
            Material apronMat = MakeMat(new Color(0.08f, 0.10f, 0.14f), 0.15f, 0.30f);
            Material columnMat = MakeMat(new Color(0.22f, 0.24f, 0.28f), 0.45f, 0.35f);
            Material suiteGlowMat = MakeEmissiveMat(new Color(0.68f, 0.60f, 0.46f), new Color(0.48f, 0.39f, 0.25f) * 0.38f);
            Material ribbonBlueMat = MakeEmissiveMat(new Color(0.14f, 0.30f, 0.52f), new Color(0.10f, 0.24f, 0.44f) * 0.38f);
            Material goldMat = MakeEmissiveMat(new Color(0.95f, 0.74f, 0.22f), new Color(0.88f, 0.64f, 0.16f) * 0.45f);

            // 1. Curved 180-deg Lower Bowl (9 tiers) + Indoor Apron + VIP Concourse Suites
            BuildCurvedStadiumBowl(bowlConcreteMat, bowlStepMat, apronMat, columnMat, suiteGlowMat, ribbonBlueMat, goldMat);

            // 2. 420+ Real 3D Seated Spectators across curved lower bowl & courtside
            PopulateCurvedCrowd();

            // 3. Glowing Red 24-Second Shot Clock mounted atop the glass backboard
            BuildBackboardShotClock(apronMat);

            // 4. 8 Classic Retired Jersey Banners + Championship Amber-Gold Apron + Indoor Volumetric Beams
            BuildIndoorRetiredBanners(goldMat);
            BuildIndoorGoldApron1To1();
            BuildIndoorVolumetricBeams1To1();

            // 5. Code-level 1:1 Theater 90s Atmosphere (FBM Haze Veil, 3 Volumetric Beams, 6 Lightboxes, 3 PBR Boards, 130 Dust Motes, Crimson Border)
            BuildTheater90sAtmosphere1To1();

            SetTheaterMode(isTheaterMode);
        }

        private void CacheSceneLights()
        {
            var keyGo = GameObject.Find("OverheadKeyLight");
            if (keyGo != null) sceneKeyLight = keyGo.GetComponent<Light>();
            var fillGo = GameObject.Find("ArenaCoolFillLight");
            if (fillGo != null) sceneFillLight = fillGo.GetComponent<Light>();
        }

        private void HideSmallDemoWalls()
        {
            hiddenDemoWalls.Clear();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                string n = r.gameObject.name.ToLowerInvariant();
                if (n.Contains("wall") || n.Contains("ceiling") || n.Contains("beam") || n.Contains("lamp") || n.Contains("rafter") || n.Contains("light") || n.Contains("fixture") || n.Contains("truss"))
                {
                    r.gameObject.SetActive(false);
                    hiddenDemoWalls.Add(r.gameObject);
                }
            }
        }

        private void CacheSpectatorMesh()
        {
            var prefab = Resources.Load<GameObject>("AiBA/Props/spectator_sit");
            if (prefab == null) return;
            var mf = prefab.GetComponentInChildren<MeshFilter>(true);
            if (mf != null && mf.sharedMesh != null)
            {
                spectatorMesh = mf.sharedMesh;
                spectatorMeshRotOffset = mf.transform.rotation;
                spectatorMeshScale = mf.transform.lossyScale.x;
                spectatorMeshPivotOffset = mf.transform.localPosition;
                return;
            }
            var smr = prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null && smr.sharedMesh != null)
            {
                spectatorMesh = smr.sharedMesh;
                spectatorMeshRotOffset = smr.transform.rotation;
                spectatorMeshScale = smr.transform.lossyScale.x;
                spectatorMeshPivotOffset = smr.transform.localPosition;
            }
        }

        private void ConfigureBaseLighting()
        {
            var spotGo = new GameObject("ArenaStageSpot");
            spotGo.transform.SetParent(arenaRoot, false);
            spotGo.transform.position = new Vector3(-4.5f, 16.8f, 3.2f);
            spotGo.transform.LookAt(new Vector3(0f, 0.8f, -3.8f));
            stageSpotlight = spotGo.AddComponent<Light>();
            stageSpotlight.type = LightType.Spot;
            stageSpotlight.range = 46f;
            stageSpotlight.shadows = LightShadows.None;

            // Warm sideline spillover spots illuminating the courtside VIP rows in Theater 90s
            var leftSpotGo = new GameObject("TheaterCourtsideWarmFillL");
            leftSpotGo.transform.SetParent(arenaRoot, false);
            leftSpotGo.transform.position = new Vector3(-6.2f, 8.8f, -1.5f);
            leftSpotGo.transform.LookAt(new Vector3(-9.2f, 0.9f, -2.5f));
            stageSideFillLeft = leftSpotGo.AddComponent<Light>();
            stageSideFillLeft.type = LightType.Spot;
            stageSideFillLeft.color = HexColor(0xffe0a8);
            stageSideFillLeft.intensity = 3.8f; // was 2.1 — Linear courtside rows fell off
            stageSideFillLeft.range = 28f;
            stageSideFillLeft.spotAngle = 96f;
            stageSideFillLeft.shadows = LightShadows.None;

            var rightSpotGo = new GameObject("TheaterCourtsideWarmFillR");
            rightSpotGo.transform.SetParent(arenaRoot, false);
            rightSpotGo.transform.position = new Vector3(6.2f, 8.8f, -1.5f);
            rightSpotGo.transform.LookAt(new Vector3(9.2f, 0.9f, -2.5f));
            stageSideFillRight = rightSpotGo.AddComponent<Light>();
            stageSideFillRight.type = LightType.Spot;
            stageSideFillRight.color = HexColor(0xffe0a8);
            stageSideFillRight.intensity = 3.8f; // was 2.1
            stageSideFillRight.range = 28f;
            stageSideFillRight.spotAngle = 96f;
            stageSideFillRight.shadows = LightShadows.None;
        }

        private void DarkenTheaterAPlusCeiling()
        {
            if (theaterAPlusInstance == null) return;
            var renderers = theaterAPlusInstance.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (r.gameObject.name.IndexOf("arenaCeiling", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (r.gameObject.name.IndexOf("Lamps", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (theaterAPlusCeilingMat == null)
                {
                    var src = r.sharedMaterial;
                    if (src == null) continue;
                    theaterAPlusCeilingMat = new Material(src) { name = src.name + " (W3-GRK-03)" };
                    runtimeMaterials.Add(theaterAPlusCeilingMat);
                }
                // Vertex-color ceiling is a flat gray wash. Instance tint only.
                Color tint = new Color(0.38f, 0.42f, 0.50f, 1f);
                if (theaterAPlusCeilingMat.HasProperty("_Tint"))
                    theaterAPlusCeilingMat.SetColor("_Tint", tint);
                if (theaterAPlusCeilingMat.HasProperty("_Color"))
                    theaterAPlusCeilingMat.SetColor("_Color", tint);
                r.sharedMaterial = theaterAPlusCeilingMat;
            }
        }

        private void BrightenIndoorAPlusCourtFloor()
        {
            if (indoorAPlusInstance == null) return;
            var renderers = indoorAPlusInstance.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (r.gameObject.name.IndexOf("courtFloor", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (indoorAPlusCourtFloorMat == null)
                {
                    var src = r.sharedMaterial;
                    if (src == null) continue;
                    indoorAPlusCourtFloorMat = new Material(src) { name = src.name + " (W3-GRK-01)" };
                    runtimeMaterials.Add(indoorAPlusCourtFloorMat);
                }
                // A+ courtFloor is CourtReflective, not the legacy MapleCourtFloor object.
                // Lift maple albedo toward the 135–155 display band; keep warm.
                Color tint = new Color(0.70f, 0.62f, 0.48f, 1f); // slight lift over asset 0.58/0.52/0.42
                indoorAPlusCourtFloorMat.color = tint;
                if (indoorAPlusCourtFloorMat.HasProperty("_Color")) indoorAPlusCourtFloorMat.SetColor("_Color", tint);
                if (indoorAPlusCourtFloorMat.HasProperty("_BaseColor")) indoorAPlusCourtFloorMat.SetColor("_BaseColor", tint);
                r.sharedMaterial = indoorAPlusCourtFloorMat;
            }
        }

        private void ApplyCourtAndApronMaterial(bool theater)
        {
            var floor = GameObject.Find("MapleCourtFloor");
            if (floor != null)
            {
                var r = floor.GetComponent<Renderer>();
                if (r != null)
                {
                    if (courtFloorMat == null)
                    {
                        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                        courtFloorMat = new Material(shader);
                        runtimeMaterials.Add(courtFloorMat);
                    }
                    if (theater && theaterCourtTex == null)
                    {
                        theaterCourtTex = CourtTextureGenerator.GenerateCourtTexture(true);
                        runtimeTextures.Add(theaterCourtTex);
                    }
                    else if (!theater && indoorCourtTex == null)
                    {
                        indoorCourtTex = CourtTextureGenerator.GenerateCourtTexture(false);
                        runtimeTextures.Add(indoorCourtTex);
                    }

                    Texture2D tex = theater ? theaterCourtTex : indoorCourtTex;
                    // Light maple base toward Web #c89c5e family — brighter than post-Filmic muddy brown.
                    // W3-GRK-01: push indoor maple toward the light end (Build 44 floor ~123, target 135–155).
                    Color tint = theater ? HexColor(0xe8d6b4) : HexColor(0xfff3dc);
                    courtFloorMat.color = tint;
                    if (courtFloorMat.HasProperty("_BaseColor")) courtFloorMat.SetColor("_BaseColor", tint);
                    if (courtFloorMat.HasProperty("_BaseMap")) courtFloorMat.SetTexture("_BaseMap", tex);
                    if (courtFloorMat.HasProperty("_MainTex")) courtFloorMat.SetTexture("_MainTex", tex);
                    if (courtFloorMat.HasProperty("_Metallic")) courtFloorMat.SetFloat("_Metallic", 0f);
                    // A bit more varnish so key light shows on maple without black-mirror paint.
                    if (courtFloorMat.HasProperty("_Smoothness")) courtFloorMat.SetFloat("_Smoothness", theater ? 0.32f : 0.34f);
                    if (courtFloorMat.HasProperty("_Glossiness")) courtFloorMat.SetFloat("_Glossiness", theater ? 0.32f : 0.34f);
                    r.sharedMaterial = courtFloorMat;
                }
            }

            var apron = GameObject.Find("GymApronFloor");
            if (apron != null)
            {
                var r = apron.GetComponent<Renderer>();
                if (r != null)
                {
                    if (apronFloorMat == null)
                    {
                        apronFloorMat = MakeMat(HexColor(0x121720), 0.04f, 0.25f);
                    }
                    Color apronCol = theater ? HexColor(0x121720) : new Color(0.06f, 0.07f, 0.11f);
                    apronFloorMat.color = apronCol;
                    if (apronFloorMat.HasProperty("_BaseColor")) apronFloorMat.SetColor("_BaseColor", apronCol);
                    r.sharedMaterial = apronFloorMat;
                }
            }
        }

        private void BuildTheater90sAtmosphere1To1()
        {
            theaterAtmosphereGroup = new GameObject("Theater90sAtmosphere1To1");
            theaterAtmosphereGroup.transform.SetParent(arenaRoot, false);

            // 1. Cylindrical FBM Haze Veil (environments.js lines 737-741)
            Shader veilShader = Resources.Load<Shader>("AiBA/Shaders/TheaterHazeVeil") ?? Shader.Find("AiBA/TheaterHazeVeil");
            if (veilShader != null)
            {
                theaterHazeMat = new Material(veilShader);
                theaterHazeMat.SetFloat("_Opacity", 0.58f);
                runtimeMaterials.Add(theaterHazeMat);

                var veilGo = new GameObject("TheaterFbmHazeVeil");
                veilGo.transform.SetParent(theaterAtmosphereGroup.transform, false);
                veilGo.transform.position = new Vector3(0f, 7.2f, -1.5f);
                Mesh veilMesh = BuildOpenCylinderMesh(20.5f, 23.0f, 15.5f, 48);
                runtimeMeshes.Add(veilMesh);
                veilGo.AddComponent<MeshFilter>().sharedMesh = veilMesh;
                var mr = veilGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = theaterHazeMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // 2. U-LIGHTSHOW-01 unique writer: 3 Fresnel shafts (Web buildArenaVolumetricBeams theater specs, uStrength=0.105)
            // Own group so A+ can hide Theater90sAtmosphere1To1 without killing official beams (R5).
            theaterVolumetricBeamsGroup = new GameObject("TheaterVolumetricBeams");
            theaterVolumetricBeamsGroup.transform.SetParent(arenaRoot, false);
            TheaterVolumetricBeamCount = 0;
            Shader beamShader = Resources.Load<Shader>("AiBA/Shaders/ArenaVolumetricBeam") ?? Shader.Find("AiBA/ArenaVolumetricBeam");
            if (beamShader != null)
            {
                theaterBeamMat = new Material(beamShader);
                theaterBeamMat.SetFloat("_Strength", TheaterBeamStrength);
                if (theaterBeamMat.HasProperty("_BeamTime")) theaterBeamMat.SetFloat("_BeamTime", atmosphereClock);
                runtimeMaterials.Add(theaterBeamMat);

                var beamSpecs = new (Vector3 from, Vector3 to, float topR, float botR)[]
                {
                    (new Vector3(0f, 16.5f, -4.5f), new Vector3(0f, 0.5f, -8.0f), 1.4f, 5.4f),
                    (new Vector3(5.8f, 16.2f, 1.2f), new Vector3(1.8f, 0.5f, -3.6f), 1.3f, 5.2f),
                    (new Vector3(-5.8f, 16.2f, 1.2f), new Vector3(-1.8f, 0.5f, -3.6f), 1.3f, 5.2f)
                };
                for (int i = 0; i < beamSpecs.Length; i++)
                {
                    var sp = beamSpecs[i];
                    Vector3 dir = sp.to - sp.from;
                    float len = dir.magnitude;
                    Mesh m = BuildOpenCylinderMesh(sp.topR, sp.botR, len, 32);
                    runtimeMeshes.Add(m);
                    var bGo = new GameObject($"TheaterVolumetricBeam_{i}");
                    bGo.transform.SetParent(theaterVolumetricBeamsGroup.transform, false);
                    bGo.transform.position = (sp.from + sp.to) * 0.5f;
                    bGo.transform.rotation = Quaternion.FromToRotation(Vector3.up, -dir.normalized);
                    bGo.AddComponent<MeshFilter>().sharedMesh = m;
                    var mr = bGo.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = theaterBeamMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    TheaterVolumetricBeamCount++;
                }
            }

            // 3. 6 Fog-Exempt Floating Retro Lightboxes (environments.js lines 798-816; X negated for Unity -Z camera)
            var badges = new (string txt, float x, float y, float z, float w, float h, Color32 bg, Color32 fg)[]
            {
                ("CLASSIC", 10.6f, 9.5f, -16.8f, 3.0f, 0.56f, Hex32(0xeef3f8), Hex32(0x182230)),
                ("90S", 6.5f, 9.5f, -16.8f, 2.6f, 0.56f, Hex32(0xe6edf5), Hex32(0x161e2b)),
                ("FINALS", 2.8f, 9.5f, -16.8f, 2.4f, 0.56f, Hex32(0xd92b3a), Hex32(0xffffff)),
                ("SHOWTIME", -3.1f, 9.5f, -16.8f, 2.5f, 0.56f, Hex32(0xeef3f8), Hex32(0x162030)),
                ("LIVE", -6.9f, 9.5f, -16.8f, 2.7f, 0.56f, Hex32(0x1d78b8), Hex32(0xffffff)),
                ("ARENA", -10.6f, 9.5f, -16.8f, 2.8f, 0.56f, Hex32(0xedf2f7), Hex32(0x1a2230))
            };
            Shader unlitShader = Resources.Load<Shader>("AiBA/Shaders/FogExemptUnlit") ?? Shader.Find("AiBA/FogExemptUnlit") ?? Shader.Find("Unlit/Texture");
            foreach (var b in badges)
            {
                Texture2D bt = CourtTextureGenerator.GenerateRetroLightboxTexture(b.txt, b.bg, b.fg);
                runtimeTextures.Add(bt);
                var mat = new Material(unlitShader);
                Color softGlow = new Color(0.58f, 0.62f, 0.68f, 1f);
                mat.color = softGlow;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", softGlow);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", softGlow);
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", bt);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", bt);
                // Disable fog on lightboxes so they glow cleanly through the cool blue haze
                mat.DisableKeyword("FOG_LINEAR");
                mat.DisableKeyword("FOG_EXP");
                mat.DisableKeyword("FOG_EXP2");
                runtimeMaterials.Add(mat);

                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = $"TheaterLightbox_{b.txt}";
                q.transform.SetParent(theaterAtmosphereGroup.transform, false);
                q.transform.position = new Vector3(b.x, b.y, b.z);
                q.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                q.transform.localScale = new Vector3(b.w, b.h, 1f);
                var col = q.GetComponent<Collider>();
                if (col != null) DestroySafe(col);
                var mr = q.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // 3b. Dark Silhouette Retired Championship Banners hanging in the velvet-black upper ceiling (matches web_theater90s.png)
            Material darkBannerMat = MakeMat(HexColor(0x05070c), 0.02f, 0.05f);
            float[] bannerXs = { -11.4f, -8.5f, -5.8f, -3.1f, -0.4f, 2.3f, 5.1f, 7.9f, 10.8f };
            for (int i = 0; i < bannerXs.Length; i++)
            {
                float bw = (i % 3 == 0) ? 1.35f : 1.08f;
                float bh = (i % 2 == 0) ? 1.85f : 1.55f;
                CreateBox(theaterAtmosphereGroup.transform, $"TheaterDarkBanner_{i}",
                    new Vector3(bannerXs[i], 12.2f, -17.3f), new Vector3(bw, bh, 0.05f), Quaternion.identity, darkBannerMat);
            }

            // 4. 3 PBR Perimeter Retro Boards ("aiBA CLASSIC", environments.js lines 819-831)
            Texture2D boardTex = CourtTextureGenerator.GenerateTheaterPerimeterBoardTexture();
            runtimeTextures.Add(boardTex);
            Material boardMat = MakeMat(Color.white, 0.05f, 0.28f); // roughness 0.72 => smoothness 0.28
            if (boardMat.HasProperty("_BaseMap")) boardMat.SetTexture("_BaseMap", boardTex);
            if (boardMat.HasProperty("_MainTex")) boardMat.SetTexture("_MainTex", boardTex);

            CreateBoardQuad(theaterAtmosphereGroup.transform, "TheaterBoard_Back", new Vector3(0f, 0.51f, -10.85f), Quaternion.Euler(0f, 180f, 0f), new Vector3(19.3f, 1.02f, 1f), boardMat);
            CreateBoardQuad(theaterAtmosphereGroup.transform, "TheaterBoard_Left", new Vector3(9.65f, 0.51f, 1.15f), Quaternion.Euler(0f, 90f, 0f), new Vector3(24.0f, 1.02f, 1f), boardMat);
            CreateBoardQuad(theaterAtmosphereGroup.transform, "TheaterBoard_Right", new Vector3(-9.65f, 0.51f, 1.15f), Quaternion.Euler(0f, -90f, 0f), new Vector3(24.0f, 1.02f, 1f), boardMat);

            // 5. Crimson Court Border Frame around apron (court.js lines 191-192: rgba(160,40,52,0.88))
            theaterCrimsonBorderGroup = new GameObject("TheaterCrimsonCourtBorder");
            theaterCrimsonBorderGroup.transform.SetParent(arenaRoot, false);
            Material crimsonMat = MakeMat(new Color(160f / 255f, 40f / 255f, 52f / 255f), 0.02f, 0.40f);
            float hw = TrainingGymConfig.HalfWidth + 0.08f;
            float nz = TrainingGymConfig.NearBaselineZ - 0.08f;
            float fz = TrainingGymConfig.FarBaselineZ + 0.08f;
            float cz = TrainingGymConfig.CourtCenterZ;
            CreateBox(theaterCrimsonBorderGroup.transform, "CrimsonBorder_Near", new Vector3(0f, 0.002f, nz), new Vector3(hw * 2f + 0.14f, 0.004f, 0.14f), Quaternion.identity, crimsonMat);
            CreateBox(theaterCrimsonBorderGroup.transform, "CrimsonBorder_Far", new Vector3(0f, 0.002f, fz), new Vector3(hw * 2f + 0.14f, 0.004f, 0.14f), Quaternion.identity, crimsonMat);
            CreateBox(theaterCrimsonBorderGroup.transform, "CrimsonBorder_Left", new Vector3(hw, 0.002f, cz), new Vector3(0.14f, 0.004f, TrainingGymConfig.CourtLength + 0.16f), Quaternion.identity, crimsonMat);
            CreateBox(theaterCrimsonBorderGroup.transform, "CrimsonBorder_Right", new Vector3(-hw, 0.002f, cz), new Vector3(0.14f, 0.004f, TrainingGymConfig.CourtLength + 0.16f), Quaternion.identity, crimsonMat);

            // 6. 130 Floating Air Dust Motes (environments.js lines 834-857)
            BuildTheaterDustMotes(theaterAtmosphereGroup.transform);

            // 7. Iconic Upper-Stand Camera Flashbulb Pops (shared across both Indoor Lakers Arena & Theater 90s)
            sharedCameraFlashesGroup = new GameObject("SharedArenaCameraFlashes");
            sharedCameraFlashesGroup.transform.SetParent(arenaRoot, false);
            BuildTheaterCameraFlashes(sharedCameraFlashesGroup.transform);

            // 8. Courtside VIP Front Row Spectators (both sidelines) + Baseline Plush Mascots & Photographers
            BuildTheaterCourtsideVipAndProps();

            // 9. Dense Upper Stadium Bowl Extensions (tiers 9..13) so the packed crowd rises high into the dark haze
            BuildTheaterDenseUpperCrowd();
        }

        private void BuildTheaterCameraFlashes(Transform parent)
        {
            var go = new GameObject("Theater90sCameraFlashes");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, 4.6f, -15.5f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.92f, 0.96f, 1f, 0.95f),
                new Color(0.75f, 0.88f, 1f, 0.85f));
            main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 22f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 6.2f, 7.5f);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.7f, 0.88f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = grad;

            // Build 42 residual: the old cross/star flash alpha read as white hollow diamonds
            // near the hoop once the magenta error shader was gone. Soft radial only.
            Texture2D flashTex = ParticleSoftTextureUtil.SharedRadial64;

            // Build 41: URP / built-in particle / Unlit-Transparent shaders are not shipped in the iOS player (magenta squares).
            Shader pShader = ParticleSoftTextureUtil.ResolveAdditiveParticleShader();
            var pMat = new Material(pShader);
            ParticleSoftTextureUtil.BindSoftAdditive(pMat, flashTex);
            if (pMat.HasProperty("_Surface")) pMat.SetFloat("_Surface", 1f);
            if (pMat.HasProperty("_Blend")) pMat.SetFloat("_Blend", 2f);
            pMat.DisableKeyword("FOG_LINEAR");
            runtimeMaterials.Add(pMat);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = pMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;

            // Local build-42 frame check: axis-aligned soft-radial quads still read as white
            // hollow diamonds against the dark bowl (especially left of the backboard). Drop the
            // static accent plates; keep only the soft-radial particle flashes.
        }

        private void BuildTheaterCourtsideVipAndProps()
        {
            theaterVipAndPropsGroup = new GameObject("TheaterCourtsideVipAndProps");
            theaterVipAndPropsGroup.transform.SetParent(arenaRoot, false);

            Material chairMat = MakeMat(HexColor(0x161c26), 0.22f, 0.32f);
            Material skinLight = MakeMat(new Color(0.84f, 0.66f, 0.54f), 0.02f, 0.25f);
            Material skinMid = MakeMat(new Color(0.64f, 0.45f, 0.34f), 0.02f, 0.25f);
            Material skinDark = MakeMat(new Color(0.36f, 0.24f, 0.18f), 0.02f, 0.25f);
            Material pantsMat = MakeMat(new Color(0.14f, 0.16f, 0.22f), 0.04f, 0.18f);
            Material[] vipJackets =
            {
                MakeMat(new Color(0.76f, 0.18f, 0.20f), 0.05f, 0.26f), // Bulls crimson
                MakeMat(new Color(0.84f, 0.62f, 0.18f), 0.05f, 0.28f), // Gold
                MakeMat(new Color(0.20f, 0.34f, 0.62f), 0.05f, 0.26f), // Royal blue
                MakeMat(new Color(0.82f, 0.82f, 0.80f), 0.04f, 0.24f), // Cream sweater
                MakeMat(new Color(0.18f, 0.48f, 0.34f), 0.05f, 0.24f), // Forest green
                MakeMat(new Color(0.46f, 0.22f, 0.56f), 0.05f, 0.26f), // Purple
                MakeMat(new Color(0.26f, 0.26f, 0.30f), 0.06f, 0.22f)  // Charcoal blazer
            };
            Material[] skins = { skinLight, skinMid, skinDark };

            // 1. Packed Courtside VIP Rows along BOTH sidelines (matches web_theater90s.png warm-lit front rows)
            int seed = 9096;
            for (int side = -1; side <= 1; side += 2)
            {
                float yaw = side < 0 ? 90f : -90f;
                for (int row = 0; row < 2; row++)
                {
                    float x = side * (8.52f + row * 0.72f);
                    float yBase = row * 0.22f;
                    for (int i = 0; i < 19; i++)
                    {
                        seed = (seed * 1103515245 + 12345) & 0x7fffffff;
                        float z = -9.6f + i * 0.92f + ((seed % 7) - 3) * 0.02f;
                        Quaternion rot = Quaternion.Euler(0f, yaw + ((seed % 14) - 7), 0f);

                        // Folding VIP chair
                        CreateBox(theaterVipAndPropsGroup.transform, $"VipChair_{side}_{row}_{i}",
                            new Vector3(x, yBase + 0.24f, z), new Vector3(0.48f, 0.48f, 0.48f), rot, chairMat);

                        if (spectatorMesh != null && (seed % 3 != 0))
                        {
                            var g = new GameObject($"VipSpec_{side}_{row}_{i}");
                            g.transform.SetParent(theaterVipAndPropsGroup.transform, false);
                            float sc = spectatorMeshScale * (0.94f + (seed % 12) * 0.01f);
                            g.transform.SetPositionAndRotation(new Vector3(x, yBase + 0.02f, z) + rot * (spectatorMeshPivotOffset * (sc / Mathf.Max(0.01f, spectatorMeshScale))),
                                rot * spectatorMeshRotOffset);
                            g.transform.localScale = Vector3.one * sc;
                            g.AddComponent<MeshFilter>().sharedMesh = spectatorMesh;
                            var mr = g.AddComponent<MeshRenderer>();
                            mr.sharedMaterial = vipJackets[seed % vipJackets.Length];
                            mr.shadowCastingMode = ShadowCastingMode.Off;
                        }
                        else
                        {
                            // Articulated seated VIP silhouette (legs + torso + head) for vibrant color variety
                            Material topMat = vipJackets[seed % vipJackets.Length];
                            Material skMat = skins[(seed >> 3) % skins.Length];
                            CreateBox(theaterVipAndPropsGroup.transform, $"VipLegs_{side}_{row}_{i}",
                                new Vector3(x - side * 0.14f, yBase + 0.36f, z), new Vector3(0.36f, 0.34f, 0.36f), rot, pantsMat);
                            CreateBox(theaterVipAndPropsGroup.transform, $"VipTorso_{side}_{row}_{i}",
                                new Vector3(x, yBase + 0.78f, z), new Vector3(0.38f, 0.56f, 0.28f), rot, topMat);
                            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                            head.name = $"VipHead_{side}_{row}_{i}";
                            head.transform.SetParent(theaterVipAndPropsGroup.transform, false);
                            head.transform.position = new Vector3(x, yBase + 1.18f, z);
                            head.transform.localScale = new Vector3(0.24f, 0.26f, 0.24f);
                            var hc = head.GetComponent<Collider>();
                            if (hc != null) DestroySafe(hc);
                            var hmr = head.GetComponent<MeshRenderer>();
                            hmr.sharedMaterial = skMat;
                            hmr.shadowCastingMode = ShadowCastingMode.Off;
                        }
                    }
                }
            }

            // 2. Baseline Courtside Plush Mascots (Giant Teddy Bear on screen-left (+X), White Bunny on screen-right (-X), matches web_theater90s.png)
            Material teddyBrown = MakeMat(new Color(0.68f, 0.52f, 0.34f), 0.02f, 0.18f);
            Material teddyBelly = MakeMat(new Color(0.84f, 0.72f, 0.54f), 0.02f, 0.18f);
            Material teddyVest = MakeMat(new Color(0.26f, 0.20f, 0.44f), 0.04f, 0.22f);
            BuildCourtsidePlushMascot(theaterVipAndPropsGroup.transform, "CourtsideTeddyMascot", new Vector3(5.85f, 0f, -10.35f), teddyBrown, teddyBelly, teddyVest, false);

            Material bunnyWhite = MakeMat(new Color(0.86f, 0.85f, 0.80f), 0.02f, 0.20f);
            Material bunnyBelly = MakeMat(new Color(0.95f, 0.92f, 0.86f), 0.02f, 0.20f);
            Material bunnyAccent = MakeMat(new Color(0.32f, 0.42f, 0.56f), 0.04f, 0.22f);
            BuildCourtsidePlushMascot(theaterVipAndPropsGroup.transform, "CourtsideBunnyMascot", new Vector3(-5.85f, 0f, -10.35f), bunnyWhite, bunnyBelly, bunnyAccent, true);

            // 3. Baseline Courtside Photographers & VIP bench sitting along the baseline (matches web_indoor.png & web_theater90s.png)
            Material camMat = MakeMat(HexColor(0x111318), 0.45f, 0.50f);
            Material lensMat = MakeMat(HexColor(0x28384a), 0.70f, 0.80f);
            float[] photoXs = { -4.4f, -3.3f, -2.2f, -1.2f, 1.3f, 2.3f, 3.4f, 4.4f };
            for (int i = 0; i < photoXs.Length; i++)
            {
                float px = photoXs[i];
                var pRoot = new GameObject($"CourtsidePhotographer_{i}");
                pRoot.transform.SetParent(theaterVipAndPropsGroup.transform, false);
                pRoot.transform.position = new Vector3(px, 0f, -10.42f);
                CreateBox(pRoot.transform, "Seat", new Vector3(0f, 0.22f, 0f), new Vector3(0.38f, 0.44f, 0.36f), Quaternion.identity, pantsMat);
                CreateBox(pRoot.transform, "Torso", new Vector3(0f, 0.62f, 0f), new Vector3(0.36f, 0.48f, 0.26f), Quaternion.identity, vipJackets[(i + 2) % vipJackets.Length]);
                CreateBox(pRoot.transform, "Head", new Vector3(0f, 0.98f, 0.03f), new Vector3(0.22f, 0.24f, 0.22f), Quaternion.identity, skins[i % skins.Length]);
                if (i % 2 == 0)
                {
                    CreateBox(pRoot.transform, "CameraBody", new Vector3(0.10f, 0.86f, 0.22f), new Vector3(0.16f, 0.14f, 0.16f), Quaternion.identity, camMat);
                    CreateBox(pRoot.transform, "TeleLens", new Vector3(0.10f, 0.86f, 0.38f), new Vector3(0.09f, 0.09f, 0.26f), Quaternion.identity, lensMat);
                }
            }
        }

        private static void BuildCourtsidePlushMascot(Transform parent, string name, Vector3 pos, Material bodyMat, Material bellyMat, Material vestMat, bool longEars)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            void AddSphere(string n, Vector3 p, Vector3 s, Material m)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                g.name = n;
                g.transform.SetParent(root.transform, false);
                g.transform.localPosition = p;
                g.transform.localScale = s;
                var c = g.GetComponent<Collider>();
                if (c != null) DestroySafe(c);
                var r = g.GetComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }

            AddSphere("Body", new Vector3(0f, 0.48f, 0f), new Vector3(0.68f, 0.72f, 0.58f), bodyMat);
            AddSphere("Belly", new Vector3(0f, 0.46f, 0.20f), new Vector3(0.46f, 0.48f, 0.28f), bellyMat);
            AddSphere("Vest", new Vector3(0f, 0.62f, 0.02f), new Vector3(0.66f, 0.34f, 0.56f), vestMat);
            AddSphere("Head", new Vector3(0f, 1.02f, 0.02f), new Vector3(0.56f, 0.52f, 0.52f), bodyMat);
            AddSphere("Snout", new Vector3(0f, 0.96f, 0.24f), new Vector3(0.24f, 0.18f, 0.18f), bellyMat);
            AddSphere("LegL", new Vector3(-0.26f, 0.18f, 0.34f), new Vector3(0.26f, 0.24f, 0.46f), bodyMat);
            AddSphere("LegR", new Vector3(0.26f, 0.18f, 0.34f), new Vector3(0.26f, 0.24f, 0.46f), bodyMat);
            AddSphere("ArmL", new Vector3(-0.38f, 0.56f, 0.12f), new Vector3(0.22f, 0.36f, 0.24f), bodyMat);
            AddSphere("ArmR", new Vector3(0.38f, 0.56f, 0.12f), new Vector3(0.22f, 0.36f, 0.24f), bodyMat);

            if (longEars)
            {
                AddSphere("EarL", new Vector3(-0.18f, 1.38f, 0f), new Vector3(0.14f, 0.38f, 0.12f), bodyMat);
                AddSphere("EarR", new Vector3(0.18f, 1.38f, 0f), new Vector3(0.14f, 0.38f, 0.12f), bodyMat);
            }
            else
            {
                AddSphere("EarL", new Vector3(-0.22f, 1.24f, 0f), new Vector3(0.18f, 0.18f, 0.12f), bodyMat);
                AddSphere("EarR", new Vector3(0.22f, 1.24f, 0f), new Vector3(0.18f, 0.18f, 0.12f), bodyMat);
            }
        }

        private void BuildTheaterDenseUpperCrowd()
        {
            theaterUpperCrowdGroup = new GameObject("TheaterDenseUpperBowl");
            theaterUpperCrowdGroup.transform.SetParent(arenaRoot, false);

            Material upperConcrete = MakeMat(new Color(0.08f, 0.10f, 0.14f), 0.08f, 0.16f);
            Vector3 bowlCenter = new Vector3(0f, 0f, -1.8f);
            int segs = 18;
            float startDeg = -104f;
            float endDeg = 104f;

            // Extend stadium bowl from tier 9..13 so the packed crowd fills the upper dark haze cleanly (matches web_theater90s.png)
            for (int tier = 9; tier < 14; tier++)
            {
                float r = 13.4f + tier * 0.96f;
                float h = 0.85f + tier * 0.58f;
                for (int s = 0; s < segs; s++)
                {
                    float a0 = Mathf.Lerp(startDeg, endDeg, s / (float)segs);
                    float a1 = Mathf.Lerp(startDeg, endDeg, (s + 1) / (float)segs);
                    float aMid = (a0 + a1) * 0.5f;
                    float segW = 2f * r * Mathf.Sin((a1 - a0) * 0.5f * Mathf.Deg2Rad) + 0.26f;
                    CreateBox(theaterUpperCrowdGroup.transform, $"UpperBowl_T{tier}_{s}", BowlPoint(bowlCenter, r, aMid, h * 0.5f),
                        new Vector3(segW, h, 1.06f), Quaternion.Euler(0f, -aMid, 0f), upperConcrete);
                }
            }

            if (crowdBatches.Count == 0 || spectatorMesh == null) return;
            bool useEditFallback = !Application.isPlaying;
            int seed = 1996;
            for (int tier = 8; tier < 13; tier++)
            {
                float r = 13.25f + tier * 0.96f;
                float y = 0.85f + tier * 0.58f;
                int seatsInTier = 58 + tier * 4;
                for (int s = 0; s < seatsInTier; s++)
                {
                    seed = (seed * 1103515245 + 12345) & 0x7fffffff;
                    if ((seed % 14) == 0) continue;
                    float deg = Mathf.Lerp(-100f, 100f, s / (float)(seatsInTier - 1));
                    Vector3 seatPos = BowlPoint(bowlCenter, r, deg, y);
                    Quaternion faceCourt = Quaternion.Euler(0f, -deg + ((seed % 10) - 5), 0f);
                    float scaleJitter = 0.92f + (seed % 16) * 0.01f;
                    int colorIdx = seed % crowdBatches.Count;
                    Quaternion finalRot = faceCourt * spectatorMeshRotOffset;
                    Vector3 finalPos = seatPos + faceCourt * (spectatorMeshPivotOffset * scaleJitter);

                    crowdBatches[colorIdx].baseMatrices.Add(Matrix4x4.TRS(finalPos, finalRot, Vector3.one * (spectatorMeshScale * scaleJitter)));
                    crowdBatches[colorIdx].phases.Add((seed % 1000) * 0.01f);

                    if (useEditFallback)
                    {
                        var g = new GameObject("UpperSpec");
                        g.transform.SetParent(theaterUpperCrowdGroup.transform, false);
                        g.transform.SetPositionAndRotation(finalPos, finalRot);
                        g.transform.localScale = Vector3.one * (spectatorMeshScale * scaleJitter);
                        g.AddComponent<MeshFilter>().sharedMesh = spectatorMesh;
                        var mr = g.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = crowdBatches[colorIdx].material;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
            }

            for (int b = 0; b < crowdBatches.Count; b++)
                crowdBatches[b].runtimeMatrices = crowdBatches[b].baseMatrices.ToArray();
        }

        private void BuildTheaterDustMotes(Transform parent)
        {
            var go = new GameObject("TheaterDustMotes");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, 5.8f, -2.0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 14f;
            main.startSpeed = 0.06f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.15f);
            main.startColor = new Color(1f, 0.96f, 0.88f, 0.26f);
            main.maxParticles = 130;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 10f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(22f, 9.2f, 19f);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            // Shared soft radial — do not keep a hard-edged mote disc that aliases to a diamond.
            Texture2D moteTex = ParticleSoftTextureUtil.SharedRadial64;
            // Build 41: URP / built-in particle shaders are not shipped in the iOS player (magenta squares).
            Shader pShader = ParticleSoftTextureUtil.ResolveAdditiveParticleShader();
            var pMat = new Material(pShader);
            ParticleSoftTextureUtil.BindSoftAdditive(pMat, moteTex);
            if (pMat.HasProperty("_Surface")) pMat.SetFloat("_Surface", 1f);
            if (pMat.HasProperty("_Blend")) pMat.SetFloat("_Blend", 2f); // Additive
            runtimeMaterials.Add(pMat);
            psr.sharedMaterial = pMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }

        private static Mesh BuildOpenCylinderMesh(float topRadius, float bottomRadius, float height, int radialSegments)
        {
            int cols = radialSegments + 1;
            var verts = new Vector3[cols * 2];
            var normals = new Vector3[cols * 2];
            var uvs = new Vector2[cols * 2];
            var tris = new int[radialSegments * 6];
            float halfH = height * 0.5f;

            for (int i = 0; i <= radialSegments; i++)
            {
                float u = i / (float)radialSegments;
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                Vector3 n = new Vector3(c, 0f, s).normalized;

                verts[i] = new Vector3(c * bottomRadius, -halfH, s * bottomRadius);
                normals[i] = n;
                uvs[i] = new Vector2(u, 0f);

                verts[cols + i] = new Vector3(c * topRadius, halfH, s * topRadius);
                normals[cols + i] = n;
                uvs[cols + i] = new Vector2(u, 1f);
            }

            int ti = 0;
            for (int i = 0; i < radialSegments; i++)
            {
                int b0 = i;
                int b1 = i + 1;
                int t0 = cols + i;
                int t1 = cols + i + 1;
                tris[ti++] = b0; tris[ti++] = t0; tris[ti++] = b1;
                tris[ti++] = b1; tris[ti++] = t0; tris[ti++] = t1;
            }

            var mesh = new Mesh { name = "OpenCylinder" };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void CreateBoardQuad(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            q.transform.SetParent(parent, false);
            q.transform.SetLocalPositionAndRotation(pos, rot);
            q.transform.localScale = scale;
            var col = q.GetComponent<Collider>();
            if (col != null) DestroySafe(col);
            var mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void BuildCurvedStadiumBowl(
            Material concreteMat,
            Material stepMat,
            Material apronMat,
            Material columnMat,
            Material suiteGlowMat,
            Material ribbonBlueMat,
            Material goldMat)
        {
            Vector3 bowlCenter = new Vector3(0f, 0f, -1.8f);
            int segs = 18;
            float startDeg = -102f;
            float endDeg = 102f;

            // Courtside dark branded baseline/sideline apron ring (Indoor Classic only; Theater 90s uses 3 PBR aiBA CLASSIC boards)
            indoorApronGroup = new GameObject("IndoorCurvedApronRing");
            indoorApronGroup.transform.SetParent(arenaRoot, false);
            for (int s = 0; s < segs; s++)
            {
                float a0 = Mathf.Lerp(startDeg, endDeg, s / (float)segs);
                float a1 = Mathf.Lerp(startDeg, endDeg, (s + 1) / (float)segs);
                float aMid = (a0 + a1) * 0.5f;
                float rApron = 11.4f;
                Vector3 pos = BowlPoint(bowlCenter, rApron, aMid, 0.44f);
                Quaternion rot = Quaternion.Euler(0f, -aMid, 0f);
                float segW = 2f * rApron * Mathf.Sin((a1 - a0) * 0.5f * Mathf.Deg2Rad) + 0.14f;
                CreateBox(indoorApronGroup.transform, $"Apron_{s}", pos, new Vector3(segW, 0.88f, 0.30f), rot, apronMat);
                CreateBox(indoorApronGroup.transform, $"ApronTrim_{s}", BowlPoint(bowlCenter, rApron - 0.16f, aMid, 0.82f), new Vector3(segW, 0.06f, 0.04f), rot, goldMat);
            }

            // 9 stepped lower-bowl tiers rising from r=13.4m to r=21.4m (matches web arena.js rx0=13.5m so perimeter boards never clip)
            for (int tier = 0; tier < 9; tier++)
            {
                float r = 13.4f + tier * 0.96f;
                float h = 0.85f + tier * 0.58f;
                Material m = tier % 2 == 0 ? concreteMat : stepMat;
                for (int s = 0; s < segs; s++)
                {
                    float a0 = Mathf.Lerp(startDeg, endDeg, s / (float)segs);
                    float a1 = Mathf.Lerp(startDeg, endDeg, (s + 1) / (float)segs);
                    float aMid = (a0 + a1) * 0.5f;
                    float segW = 2f * r * Mathf.Sin((a1 - a0) * 0.5f * Mathf.Deg2Rad) + 0.22f;
                    CreateBox(arenaRoot, $"Bowl_T{tier}_{s}", BowlPoint(bowlCenter, r, aMid, h * 0.5f),
                        new Vector3(segW, h, 1.04f), Quaternion.Euler(0f, -aMid, 0f), m);
                }
            }

            // Glowing VIP Concourse Suite Ring + Structural Columns + Upper Deck (hidden in dark Theater 90s)
            concourseGroup = new GameObject("ConcourseSuitesAndUpperDeck");
            concourseGroup.transform.SetParent(arenaRoot, false);
            for (int s = 0; s < segs; s++)
            {
                float a0 = Mathf.Lerp(startDeg, endDeg, s / (float)segs);
                float a1 = Mathf.Lerp(startDeg, endDeg, (s + 1) / (float)segs);
                float aMid = (a0 + a1) * 0.5f;
                Quaternion rot = Quaternion.Euler(0f, -aMid, 0f);
                float rSuite = 22.8f;
                float segW = 2f * rSuite * Mathf.Sin((a1 - a0) * 0.5f * Mathf.Deg2Rad) + 0.25f;

                CreateBox(concourseGroup.transform, $"RibbonL_{s}", BowlPoint(bowlCenter, rSuite - 0.2f, aMid, 6.2f), new Vector3(segW, 0.55f, 0.22f), rot, ribbonBlueMat);
                CreateBox(concourseGroup.transform, $"Suite1_{s}", BowlPoint(bowlCenter, rSuite, aMid, 7.25f), new Vector3(segW, 1.15f, 0.25f), rot, suiteGlowMat);
                CreateBox(concourseGroup.transform, $"SuiteDiv_{s}", BowlPoint(bowlCenter, rSuite - 0.15f, aMid, 8.15f), new Vector3(segW, 0.45f, 0.28f), rot, concreteMat);
                CreateBox(concourseGroup.transform, $"Suite2_{s}", BowlPoint(bowlCenter, rSuite, aMid, 9.05f), new Vector3(segW, 1.05f, 0.25f), rot, suiteGlowMat);
                CreateBox(concourseGroup.transform, $"RibbonU_{s}", BowlPoint(bowlCenter, rSuite - 0.2f, aMid, 9.85f), new Vector3(segW, 0.55f, 0.22f), rot, ribbonBlueMat);
                CreateBox(concourseGroup.transform, $"UpperDeck_{s}", BowlPoint(bowlCenter, rSuite + 1.4f, aMid, 12.2f), new Vector3(segW * 1.1f, 4.2f, 2.2f), rot, concreteMat);
                // Upper-deck dark shadowed spectator rows rising above the VIP suites (matches web_indoor.png)
                for (int ur = 0; ur < 3; ur++)
                {
                    float uRad = rSuite + 0.55f + ur * 0.85f;
                    float uY = 10.65f + ur * 0.65f;
                    CreateBox(concourseGroup.transform, $"UpperDeckRow_{s}_{ur}", BowlPoint(bowlCenter, uRad, aMid, uY), new Vector3(segW * 0.96f, 0.42f, 0.65f), rot, stepMat);
                }

                if (s % 2 == 0)
                    CreateBox(concourseGroup.transform, $"SuiteCol_{s}", BowlPoint(bowlCenter, rSuite - 0.25f, aMid, 8.2f), new Vector3(0.32f, 4.4f, 0.32f), rot, columnMat);
            }
        }

        private void PopulateCurvedCrowd()
        {
            crowdBatches.Clear();
            Color[] palette =
            {
                new Color(0.28f, 0.16f, 0.50f),
                new Color(0.84f, 0.64f, 0.18f),
                new Color(0.16f, 0.25f, 0.44f),
                new Color(0.76f, 0.75f, 0.72f),
                new Color(0.46f, 0.15f, 0.18f),
                new Color(0.22f, 0.25f, 0.30f)
            };
            for (int i = 0; i < palette.Length; i++)
            {
                var mat = MakeMat(palette[i], 0.04f, 0.22f);
                mat.enableInstancing = true;
                crowdBatches.Add(new CrowdBatch { material = mat });
            }

            Vector3 bowlCenter = new Vector3(0f, 0f, -1.8f);
            int seed = 2026;
            bool useEditFallback = !Application.isPlaying;
            GameObject crowdContainer = useEditFallback ? new GameObject("EditModeCrowdPreview") : null;
            if (crowdContainer != null) crowdContainer.transform.SetParent(arenaRoot, false);

            for (int tier = 0; tier < 8; tier++)
            {
                float r = 13.25f + tier * 0.96f;
                float y = 0.85f + tier * 0.58f;
                int seatsInTier = 52 + tier * 5;
                for (int s = 0; s < seatsInTier; s++)
                {
                    seed = (seed * 1103515245 + 12345) & 0x7fffffff;
                    if ((seed % 14) == 0) continue;
                    float deg = Mathf.Lerp(-100f, 100f, s / (float)(seatsInTier - 1));
                    if (tier <= 1 && Mathf.Abs(deg) < 5.0f) continue;

                    Vector3 seatPos = BowlPoint(bowlCenter, r, deg, y);
                    Quaternion faceCourt = Quaternion.Euler(0f, -deg + ((seed % 12) - 6), 0f);
                    float scaleJitter = 0.92f + (seed % 16) * 0.01f;
                    int colorIdx = seed % crowdBatches.Count;
                    float phase = (seed % 1000) * 0.01f;

                    if (spectatorMesh != null)
                    {
                        Quaternion finalRot = faceCourt * spectatorMeshRotOffset;
                        Vector3 finalPos = seatPos + faceCourt * (spectatorMeshPivotOffset * scaleJitter);
                        Matrix4x4 m = Matrix4x4.TRS(finalPos, finalRot, Vector3.one * (spectatorMeshScale * scaleJitter));
                        crowdBatches[colorIdx].baseMatrices.Add(m);
                        crowdBatches[colorIdx].phases.Add(phase);

                        if (useEditFallback)
                        {
                            var g = new GameObject("Spec");
                            g.transform.SetParent(crowdContainer.transform, false);
                            g.transform.SetPositionAndRotation(finalPos, finalRot);
                            g.transform.localScale = Vector3.one * (spectatorMeshScale * scaleJitter);
                            g.AddComponent<MeshFilter>().sharedMesh = spectatorMesh;
                            var mr = g.AddComponent<MeshRenderer>();
                            mr.sharedMaterial = crowdBatches[colorIdx].material;
                            mr.shadowCastingMode = ShadowCastingMode.Off;
                        }
                    }
                }
            }

            for (int b = 0; b < crowdBatches.Count; b++)
                crowdBatches[b].runtimeMatrices = crowdBatches[b].baseMatrices.ToArray();
        }

        private void RenderInstancedCrowd()
        {
            if (spectatorMesh == null || !Application.isPlaying) return;
            float t = Time.time;
            float cheerBoost = cheerTimer > 0f ? Mathf.Clamp01(cheerTimer / 0.6f) : 0f;

            for (int b = 0; b < crowdBatches.Count; b++)
            {
                var batch = crowdBatches[b];
                int count = batch.baseMatrices.Count;
                if (count == 0) continue;
                for (int i = 0; i < count; i++)
                {
                    Matrix4x4 m = batch.baseMatrices[i];
                    float ph = batch.phases[i];
                    float dy = Mathf.Sin(t * 1.5f + ph) * 0.012f;
                    if (cheerBoost > 0f)
                        dy += Mathf.Abs(Mathf.Sin(t * 9.0f + ph * 1.8f)) * 0.16f * cheerBoost;
                    m.m13 += dy;
                    batch.runtimeMatrices[i] = m;
                }
                Graphics.DrawMeshInstanced(spectatorMesh, 0, batch.material, batch.runtimeMatrices, count, null,
                    ShadowCastingMode.Off, false);
            }
        }

        private void BuildBackboardShotClock(Material frameMat)
        {
            shotClockTex = new Texture2D(64, 48, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            runtimeTextures.Add(shotClockTex);
            RedrawShotClock(24);

            Material screenMat = MakeEmissiveMat(Color.white, Color.white * 1.25f);
            if (screenMat.HasProperty("_BaseMap")) screenMat.SetTexture("_BaseMap", shotClockTex);
            if (screenMat.HasProperty("_MainTex")) screenMat.SetTexture("_MainTex", shotClockTex);
            if (screenMat.HasProperty("_EmissionMap")) screenMat.SetTexture("_EmissionMap", shotClockTex);
            // Local live frame: center backboard 24 still read U-mirrored from court cam.
            var clockScale = new Vector2(-1f, 1f);
            var clockOffset = new Vector2(1f, 0f);
            screenMat.mainTextureScale = clockScale;
            screenMat.mainTextureOffset = clockOffset;
            if (screenMat.HasProperty("_BaseMap")) { screenMat.SetTextureScale("_BaseMap", clockScale); screenMat.SetTextureOffset("_BaseMap", clockOffset); }
            if (screenMat.HasProperty("_MainTex")) { screenMat.SetTextureScale("_MainTex", clockScale); screenMat.SetTextureOffset("_MainTex", clockOffset); }
            if (screenMat.HasProperty("_EmissionMap")) { screenMat.SetTextureScale("_EmissionMap", clockScale); screenMat.SetTextureOffset("_EmissionMap", clockOffset); }

            CreateBox(arenaRoot, "ShotClockHousing", new Vector3(0f, 4.46f, -8.45f), new Vector3(0.68f, 0.48f, 0.24f), Quaternion.identity, frameMat);
            CreateBox(arenaRoot, "ShotClockDisplay", new Vector3(0f, 4.46f, -8.32f), new Vector3(0.58f, 0.38f, 0.02f), Quaternion.identity, screenMat);
        }

        private void RedrawShotClock(int seconds)
        {
            if (shotClockTex == null) return;
            var bg = new Color32(12, 10, 12, 255);
            var pixels = new Color32[shotClockTex.width * shotClockTex.height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = bg;
            shotClockTex.SetPixels32(pixels);
            DrawLedText(shotClockTex, 10, 10, $"{seconds:D2}", 4, new Color32(255, 58, 42, 255));
            shotClockTex.Apply(false);
        }

        private void BuildIndoorRetiredBanners(Material goldMat)
        {
            indoorBannersGroup = new GameObject("IndoorRetiredBanners");
            indoorBannersGroup.transform.SetParent(arenaRoot, false);

            string[] numbers = { "8", "24", "32", "33", "34", "42", "44", "22" };
            for (int i = 0; i < numbers.Length; i++)
            {
                float x = (3.5f - i) * 1.48f;
                var tex = CreateBannerTexture(numbers[i]);
                runtimeTextures.Add(tex);
                var mat = MakeEmissiveMat(Color.white, new Color(0.55f, 0.44f, 0.16f) * 0.42f);
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                CreateBox(indoorBannersGroup.transform, $"RetiredBanner_{numbers[i]}",
                    new Vector3(x, 7.65f, -15.5f), new Vector3(1.22f, 1.85f, 0.06f), Quaternion.identity, mat);
                CreateBox(indoorBannersGroup.transform, $"RetiredBar_{numbers[i]}",
                    new Vector3(x, 8.60f, -15.48f), new Vector3(1.30f, 0.08f, 0.08f), Quaternion.identity, goldMat);
                // Thin vertical suspension cables up to the dark arena rafters (matches web_indoor.png)
                Material cableMat = MakeMat(new Color(0.18f, 0.20f, 0.25f), 0.5f, 0.3f);
                CreateBox(indoorBannersGroup.transform, $"BannerCableL_{numbers[i]}",
                    new Vector3(x - 0.45f, 11.6f, -15.48f), new Vector3(0.025f, 6.0f, 0.025f), Quaternion.identity, cableMat);
                CreateBox(indoorBannersGroup.transform, $"BannerCableR_{numbers[i]}",
                    new Vector3(x + 0.45f, 11.6f, -15.48f), new Vector3(0.025f, 6.0f, 0.025f), Quaternion.identity, cableMat);
            }
        }

        private void BuildIndoorGoldApron1To1()
        {
            // Exact 1:1 port of src/rendering/court.js lines 200-239:
            // Championship Amber-Gold (#e09a1e) apron with royal purple trim & "LAKERS SHOWTIME" baseline panel
            indoorGoldApronGroup = new GameObject("IndoorChampionshipGoldApron");
            indoorGoldApronGroup.transform.SetParent(arenaRoot, false);

            Material goldApronMat = MakeMat(HexColor(0xe09a1e), 0.02f, 0.42f);
            Material purpleTrimMat = MakeMat(HexColor(0x2c144d), 0.02f, 0.35f);

            float hw = TrainingGymConfig.HalfWidth;        // 7.62f
            float nz = TrainingGymConfig.NearBaselineZ;    // -9.58f
            float fz = TrainingGymConfig.FarBaselineZ;     // +19.07f
            float cz = TrainingGymConfig.CourtCenterZ;     // +4.745f
            float apronW = 1.78f;                          // extends out to ±9.4m
            float apronD = 1.85f;                          // extends out to -11.43m / +20.92m

            // Side gold aprons
            CreateBox(indoorGoldApronGroup.transform, "GoldApron_Left", new Vector3(hw + apronW * 0.5f, -0.004f, cz), new Vector3(apronW, 0.006f, TrainingGymConfig.CourtLength + apronD * 2f), Quaternion.identity, goldApronMat);
            CreateBox(indoorGoldApronGroup.transform, "GoldApron_Right", new Vector3(-(hw + apronW * 0.5f), -0.004f, cz), new Vector3(apronW, 0.006f, TrainingGymConfig.CourtLength + apronD * 2f), Quaternion.identity, goldApronMat);

            // Near & Far baseline gold aprons with royal purple inscription
            Texture2D nearTex = CourtTextureGenerator.GenerateIndoorGoldApronTexture("LAKERS  SHOWTIME");
            runtimeTextures.Add(nearTex);
            Material nearMat = MakeMat(Color.white, 0.02f, 0.42f);
            if (nearMat.HasProperty("_BaseMap")) nearMat.SetTexture("_BaseMap", nearTex);
            if (nearMat.HasProperty("_MainTex")) nearMat.SetTexture("_MainTex", nearTex);
            CreateBoardQuad(indoorGoldApronGroup.transform, "GoldApron_NearBaseline",
                new Vector3(0f, -0.001f, nz - apronD * 0.5f), Quaternion.Euler(90f, 180f, 0f), new Vector3(hw * 2f, apronD, 1f), nearMat);

            Texture2D farTex = CourtTextureGenerator.GenerateIndoorGoldApronTexture("CRYPTO  AIBA ARENA");
            runtimeTextures.Add(farTex);
            Material farMat = MakeMat(Color.white, 0.02f, 0.42f);
            if (farMat.HasProperty("_BaseMap")) farMat.SetTexture("_BaseMap", farTex);
            if (farMat.HasProperty("_MainTex")) farMat.SetTexture("_MainTex", farTex);
            CreateBoardQuad(indoorGoldApronGroup.transform, "GoldApron_FarBaseline",
                new Vector3(0f, -0.001f, fz + apronD * 0.5f), Quaternion.Euler(90f, 0f, 0f), new Vector3(hw * 2f, apronD, 1f), farMat);

            // Inner purple court border trim
            CreateBox(indoorGoldApronGroup.transform, "PurpleTrim_Near", new Vector3(0f, 0.001f, nz - 0.05f), new Vector3(hw * 2f + 0.16f, 0.004f, 0.10f), Quaternion.identity, purpleTrimMat);
            CreateBox(indoorGoldApronGroup.transform, "PurpleTrim_Left", new Vector3(hw + 0.05f, 0.001f, cz), new Vector3(0.10f, 0.004f, TrainingGymConfig.CourtLength + 0.16f), Quaternion.identity, purpleTrimMat);
            CreateBox(indoorGoldApronGroup.transform, "PurpleTrim_Right", new Vector3(-(hw + 0.05f), 0.001f, cz), new Vector3(0.10f, 0.004f, TrainingGymConfig.CourtLength + 0.16f), Quaternion.identity, purpleTrimMat);
        }

        private void BuildIndoorVolumetricBeams1To1()
        {
            // U-LIGHTSHOW-01 unique writer: Web buildArenaVolumetricBeams indoor (uStrength=0.068, 2 columns)
            // X sign on wing beam matches Unity LH port used by theater specs.
            indoorVolumetricBeamsGroup = new GameObject("IndoorVolumetricBeams");
            indoorVolumetricBeamsGroup.transform.SetParent(arenaRoot, false);
            IndoorVolumetricBeamCount = 0;

            Shader beamShader = Resources.Load<Shader>("AiBA/Shaders/ArenaVolumetricBeam") ?? Shader.Find("AiBA/ArenaVolumetricBeam");
            if (beamShader == null) return;
            indoorBeamMat = new Material(beamShader);
            indoorBeamMat.SetFloat("_Strength", IndoorBeamStrength);
            if (indoorBeamMat.HasProperty("_BeamTime")) indoorBeamMat.SetFloat("_BeamTime", atmosphereClock);
            runtimeMaterials.Add(indoorBeamMat);

            var specs = new (Vector3 from, Vector3 to, float topR, float botR)[]
            {
                (new Vector3(0f, 17.5f, -4.2f), new Vector3(0f, 0.6f, -8.0f), 1.6f, 6.0f),
                (new Vector3(-4.8f, 17.2f, 2.2f), new Vector3(-0.6f, 0.6f, -3.2f), 1.5f, 5.8f)
            };
            for (int i = 0; i < specs.Length; i++)
            {
                var sp = specs[i];
                Vector3 dir = sp.to - sp.from;
                Mesh m = BuildOpenCylinderMesh(sp.topR, sp.botR, dir.magnitude, 32);
                runtimeMeshes.Add(m);
                var go = new GameObject($"IndoorBeam_{i}");
                go.transform.SetParent(indoorVolumetricBeamsGroup.transform, false);
                go.transform.position = (sp.from + sp.to) * 0.5f;
                go.transform.rotation = Quaternion.FromToRotation(Vector3.up, -dir.normalized);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = indoorBeamMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                IndoorVolumetricBeamCount++;
            }
        }

        private static Texture2D CreateBannerTexture(string number)
        {
            var tex = new Texture2D(64, 96, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var gold = new Color32(216, 168, 42, 255);
            var purple = new Color32(52, 28, 92, 255);
            var px = new Color32[64 * 96];
            for (int y = 0; y < 96; y++)
                for (int x = 0; x < 64; x++)
                {
                    bool border = x < 4 || x >= 60 || y < 4 || y >= 92;
                    bool innerBand = x >= 8 && x < 56 && y >= 14 && y < 78;
                    px[y * 64 + x] = border ? gold : (innerBand ? purple : gold);
                }
            tex.SetPixels32(px);
            int scale = number.Length == 1 ? 5 : 4;
            int w = (number.Length * 6 - 1) * scale;
            DrawLedText(tex, (64 - w) / 2, 32, number, scale, gold);
            tex.Apply(false);
            return tex;
        }

        private static Vector3 BowlPoint(Vector3 center, float radius, float angleDeg, float y)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            return new Vector3(center.x + Mathf.Sin(rad) * radius, y, center.z - Mathf.Cos(rad) * radius);
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) DestroySafe(col);
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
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
            runtimeMaterials.Add(mat);
            return mat;
        }

        private Material MakeEmissiveMat(Color albedo, Color emission)
        {
            var mat = MakeMat(albedo, 0.08f, 0.35f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
            return mat;
        }

        private static Color HexColor(int hex) => new Color(
            ((hex >> 16) & 0xFF) / 255f,
            ((hex >> 8) & 0xFF) / 255f,
            (hex & 0xFF) / 255f,
            1f);

        private static Color32 Hex32(int hex) => new Color32(
            (byte)((hex >> 16) & 0xFF),
            (byte)((hex >> 8) & 0xFF),
            (byte)(hex & 0xFF),
            255);

        private static void DrawLedText(Texture2D tex, int x, int y, string text, int scale, Color32 color)
        {
            int cursor = x;
            for (int i = 0; i < text.Length; i++)
            {
                byte[] rows = LedGlyph(char.ToUpperInvariant(text[i]));
                for (int r = 0; r < 7; r++)
                {
                    byte bits = rows[r];
                    int py = y + (6 - r) * scale;
                    for (int c = 0; c < 5; c++)
                    {
                        if ((bits & (1 << (4 - c))) == 0) continue;
                        for (int dy = 0; dy < scale; dy++)
                            for (int dx = 0; dx < scale; dx++)
                            {
                                int px = cursor + c * scale + dx;
                                int qy = py + dy;
                                if (px >= 0 && px < tex.width && qy >= 0 && qy < tex.height)
                                    tex.SetPixel(px, qy, color);
                            }
                    }
                }
                cursor += 6 * scale;
            }
        }

        private static byte[] LedGlyph(char ch) => ch switch
        {
            '0' => new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E },
            '1' => new byte[] { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E },
            '2' => new byte[] { 0x0E, 0x11, 0x01, 0x02, 0x04, 0x08, 0x1F },
            '3' => new byte[] { 0x1E, 0x01, 0x01, 0x0E, 0x01, 0x01, 0x1E },
            '4' => new byte[] { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 },
            '5' => new byte[] { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E },
            '6' => new byte[] { 0x06, 0x08, 0x10, 0x1E, 0x11, 0x11, 0x0E },
            '7' => new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 },
            '8' => new byte[] { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E },
            '9' => new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C },
            _ => new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 }
        };

        private static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
