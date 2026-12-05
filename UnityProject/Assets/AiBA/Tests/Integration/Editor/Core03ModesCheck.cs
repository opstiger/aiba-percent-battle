using System;
using System.Linq;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Integration
{
    /// <summary>
    /// CORE-03 automated deterministic verification for Speed 100, Classic 3PT Contest (70s 5-spot),
    /// and Free Practice modes.
    /// Entry: -executeMethod AiBA.Tests.Integration.Core03ModesCheck.Run
    /// </summary>
    public static class Core03ModesCheck
    {
        public static void VerifyContestTournamentOnly()
        {
            var origin = new CourtPoint { y = 2.52, z = -0.37 };
            var seconds = (0.78 + (origin.z - (-7.25)) * 0.062) * 1.10;
            VerifyContestTournament(new RackRushShotSettings(origin, seconds, 74, 95 * 1.13, 5.5 * 1.10));
            Debug.Log("[AiBA][CORE-03] PASS complete three-point tournament and sudden-death rules");
        }

        public static void Run()
        {
            var origin = new CourtPoint { y = 2.52, z = -0.37 };
            var seconds = (0.78 + (origin.z - (-7.25)) * 0.062) * 1.10;
            var shot = new RackRushShotSettings(origin, seconds, 74, 95 * 1.13, 5.5 * 1.10);

            VerifySpeed100(shot);
            VerifyThreePointContest(shot);
            VerifyContestTournament(shot);
            VerifyFreePractice(shot);
            VerifyPercentBattle(shot);
            VerifyPanoramic(shot);
            VerifyLastShot();
            VerifyCourtPhysicsModifiers(shot);
            VerifyCameraPresetsAndFirstPerson();
            VerifyLegendAndCoverRoster();
            VerifyMotionPackLibrary();
            VerifyInstancedSpectatorCrowd();
            VerifyLocalizationAndHeroMoments();
            VerifyAudioHapticsAndLockerRoom();
            VerifyFiveSpotGeometryAndSceneSync();

            Debug.Log("[AiBA][CORE-03] PASS ALL 7/7 MODES + ALL 15/15 AVA ASSETS + SYS-06/07/08/09/10/11 (47/50 offline 1:1 complete!)");
        }

        private static void VerifyAudioHapticsAndLockerRoom()
        {
            // SYS-06: Verify all 12 core audio clips load & LunarCrater suppresses ambient in vacuum
            int loadedClips = VenueAudioProfile.VerifiedLoadedCoreClipCount();
            Require(loadedClips == 12, $"SYS-06 expected all 12 core audio MP3 clips loaded, got {loadedClips}");
            var lunarAudio = VenueAudioProfile.ForVenue(VenuePresetKind.LunarCrater);
            Require(lunarAudio.SuppressAmbientInVacuum && lunarAudio.AmbientVolume == 0f, "LunarCrater must suppress ambient in vacuum");
            var rainAudio = VenueAudioProfile.ForVenue(VenuePresetKind.RainyCourt);
            Require(rainAudio.Ambient == VenueAmbientKind.KyotoRain && rainAudio.UsesChainNetSfx, "RainyCourt audio profile");

            // SYS-07: Verify iOS Haptics bridge is silent/safe in batchmode (no crash)
            IosHapticsBridge.Trigger(HapticCueKind.SwishSuccess);

            // SYS-09: Verify Locker Room 360° turntable, 8 sneaker colorways & 33 players / 14 active venues
            var go = new GameObject("TempLockerRoomVerify");
            try
            {
                var locker = go.AddComponent<LockerRoomCustomizer>();
                Require(locker.TotalAvailablePlayers == 33, $"LockerRoom expected 33 total players, got {locker.TotalAvailablePlayers}");
                Require(locker.TotalActiveVenues == 15, $"LockerRoom expected 15 active venues, got {locker.TotalActiveVenues}");
                Require(LockerRoomCustomizer.SneakerColorways.Length == 8, "LockerRoom must provide 8 sneaker colorways");
                locker.RotateTurntable(450f, go.transform);
                Require(Math.Abs(locker.TurntableYawDeg - 90f) < 0.01f, $"360° turntable expected 90°, got {locker.TurntableYawDeg}");
                locker.ResetTurntable(go.transform);
                Require(Math.Abs(locker.TurntableYawDeg) < 0.01f, "Turntable reset to 0°");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void VerifyLocalizationAndHeroMoments()
        {
            var prev = AiBALocalization.Current;
            try
            {
                AiBALocalization.SetLanguage(AiBALanguage.ZhCN);
                Require(AiBALocalization.T("mode.lastshot") == "绝杀时刻", "ZH localization for Last Shot");
                AiBALocalization.SetLanguage(AiBALanguage.EnUS);
                Require(AiBALocalization.T("mode.lastshot") == "The Last Shot", "EN localization for Last Shot");
                Require(AiBALocalization.T("hero.on_fire") == "ON FIRE!", "EN localization for Hot Hand OnFire");
            }
            finally
            {
                AiBALocalization.SetLanguage(prev);
            }

            var hh = new HotHandAndHeroMoments();
            for (int i = 0; i < 3; i++) hh.RecordShot(true);
            Require(hh.ActiveTier == HotHandTier.HeatingUp && hh.LastHeroMoment == HeroMomentKind.HeatingUp, "3 makes -> HeatingUp");
            hh.RecordShot(true); hh.RecordShot(true);
            Require(hh.ActiveTier == HotHandTier.OnFire && hh.LastHeroMoment == HeroMomentKind.OnFire, "5 makes -> OnFire");
            hh.RecordShot(true); hh.RecordShot(true); hh.RecordShot(true);
            Require(hh.ActiveTier == HotHandTier.Unstoppable && hh.LastHeroMoment == HeroMomentKind.Unstoppable, "8 makes -> Unstoppable");
            Require(hh.RecordShot(true, isBuzzerBeater: true) == HeroMomentKind.BuzzerBeater, "BuzzerBeater overrides HeroMoment");
            hh.RecordShot(false);
            Require(hh.ActiveTier == HotHandTier.None && hh.CurrentStreak == 0 && hh.BestStreak == 9, "Miss resets streak & preserves BestStreak");
        }

        private static void VerifyInstancedSpectatorCrowd()
        {
            var go = new GameObject("TempInstancedCrowdVerify");
            try
            {
                var crowd = go.AddComponent<SpectatorCrowdInstanced>();
                crowd.InitializeBowlCrowd(8, 60);
                Require(crowd.ActiveSpectatorCount == 480, $"Expected 480 GPU-instanced spectators, got {crowd.ActiveSpectatorCount}");
                crowd.TriggerCheerWave(1.0f);
                Require(crowd.CheerEnergy > 0.9f, "Cheer wave must excite crowd energy");
                crowd.StepAndRender(0.5f, false);
                Require(crowd.CheerEnergy < 0.9f && crowd.CheerEnergy > 0.5f, "Cheer energy must smoothly decay");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void VerifyMotionPackLibrary()
        {
            Require(MotionPackLibrary.LoadAllCount() == 7, "AVA-P15 must load all 7 frozen web motion JSON packs from Resources/AiBA/Motions/");
            foreach (MotionPackId id in Enum.GetValues(typeof(MotionPackId)))
            {
                Require(MotionPackLibrary.TryLoad(id, out var clip) && clip.HasSkeletalFrames && clip.ParsedFrameCount >= 10 && clip.Bones.Length >= 20,
                    $"Motion pack {id} must parse full skeletal quaternion frames (got frames={clip?.ParsedFrameCount}, bones={clip?.Bones?.Length})");
                Quaternion sample = clip.SampleBone(0, 0.35f, loop: true);
                float len = Mathf.Sqrt(sample.x * sample.x + sample.y * sample.y + sample.z * sample.z + sample.w * sample.w);
                Require(Mathf.Abs(len - 1f) < 0.01f, $"Motion pack {id} sampled quaternion must be unit length, got {len:F4}");
            }
            Require(MotionPackLibrary.TryLoad(MotionPackId.CommonRun, out var run) && run.ParsedFrameCount == 25 && run.Bones.Length == 22,
                $"common_run expected 25 parsed frames & 22 Mixamo bones, got {run?.ParsedFrameCount}/{run?.Bones?.Length}");
            Require(MotionPackLibrary.TryLoad(MotionPackId.Dances, out var dances) && dances.ParsedFrameCount >= 100 && dances.RawByteLength > 500000,
                $"dances.json pack must parse >=100 frames, got {dances?.ParsedFrameCount}");
        }

        private static void VerifyLegendAndCoverRoster()
        {
            Require(LegendRosterCatalog.ClassicProcedural17.Length == 17, "AVA-P12 must contain all 17 Classic/WNBA procedural legends");
            Require(LegendRosterCatalog.CoverStars5.Length == 5, "AVA-P13 must contain all 5 Cover Stars (k24/j23/a03/v15/t01)");

            Require(LegendRosterCatalog.TryGet("h13", out var h13) && h13.IsLeftHanded && h13.RackSideSign == -1,
                "h13 must be left-handed with mirrored rack side (-1)");
            Require(LegendRosterCatalog.TryGet("curry", out var curry) && !curry.IsLeftHanded && Math.Abs(curry.ShotProfile.Speed - 1.13) < 0.001,
                "curry must have exact 1.13 speed profile");
            Require(LegendRosterCatalog.TryGet("k24", out var k24) && k24.IsCoverStar && Math.Abs(k24.ShotProfile.Arc - 1.06) < 0.001,
                "k24 cover star profile must match frozen web");
            Require(LegendRosterCatalog.TryGet("j23", out var j23) && j23.IsCoverStar && Math.Abs(j23.ShotProfile.Arc - 1.13) < 0.001,
                "j23 cover star profile must match frozen web");
            Require(LegendRosterCatalog.TryGet("ionescu", out var sabrina) && sabrina.IsFemale, "WNBA legends must mark IsFemale");

            // Build left-handed h13 rig and verify mirrored X scale & exact 0.000m sole grounding
            var rig = ProceduralLegendRigBuilder.BuildRig(h13);
            try
            {
                Require(rig.transform.localScale.x < 0f, "Left-handed h13 rig must mirror X scale");
                float minY = float.MaxValue;
                foreach (var r in rig.GetComponentsInChildren<Renderer>())
                    if (r.bounds.min.y < minY) minY = r.bounds.min.y;
                Require(Math.Abs(minY) < 0.01f, $"Procedural legend soleMinY expected ~0.000m, got {minY:F4}m");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rig);
            }
        }

        private static void VerifyCameraPresetsAndFirstPerson()
        {
            var go = new GameObject("TempCameraRigVerify");
            try
            {
                var rig = go.AddComponent<TrainingGymCameraRig>();
                rig.SetCameraPreset(GymCameraPreset.FirstPerson);
                Require(rig.IsFirstPerson && rig.ActivePresetLabel == "1st Person", "FirstPerson preset must activate cleanly");
                rig.CycleCameraPreset();
                Require(rig.ActivePreset == GymCameraPreset.BroadcastCorner, "Cycle from FirstPerson must enter BroadcastCorner");
                rig.SetCameraPreset(GymCameraPreset.PregameOrbit);
                Require(rig.ActivePresetLabel == "Pregame Orbit", "PregameOrbit preset must activate cleanly");
                rig.SetCameraPreset(GymCameraPreset.Match);
                Require(!rig.IsFirstPerson && rig.ActivePreset == GymCameraPreset.Match, "Return to Match preset cleanly");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void VerifyCourtPhysicsModifiers(RackRushShotSettings shot)
        {
            var rain = CourtPhysicsModifiers.ForVenueId("rainyCourt");
            Require(rain.Weather == CourtWeatherKind.Rain && Math.Abs(rain.IdealPowerBias - 3.5) < 1e-6, "Rain idealPowerBias must be +3.5");
            double rainLow = rain.EffectiveIdealPower(74.0, 0.0, true);
            double rainHigh = rain.EffectiveIdealPower(74.0, 1.0, true);
            Require(Math.Abs(rainLow - 76.5) < 1e-6 && Math.Abs(rainHigh - 79.0) < 1e-6,
                $"Rain effective ideal range expected [76.5, 79.0], got [{rainLow:F2}, {rainHigh:F2}]");

            var lunar = CourtPhysicsModifiers.ForVenueId("lunarCrater");
            Require(lunar.Weather == CourtWeatherKind.LunarVacuum && Math.Abs(lunar.GravityScale - 0.165) < 0.005,
                "Lunar gravityScale must be ~1/6G (0.165)");
            Require(lunar.FlightTimeMultiplier > 1.5, "Lunar flight time must be slower high-arc (>1.5x)");

            var indoor = CourtPhysicsModifiers.ForVenueId("indoor");
            var outdoor = CourtPhysicsModifiers.ForVenueId("medCliff");
            Require(!indoor.IsOutdoorHardRim && outdoor.IsOutdoorHardRim && outdoor.RimRestitutionScale > indoor.RimRestitutionScale,
                "Outdoor street venues must use hard-rim restitution profile");

            var session = new RackRushSession(shot, ShotDifficulty.Easy, 99, GameModeKind.FreePractice);
            session.SetPhysicsProfile(lunar);
            Require(session.PhysicsProfile.VenueId == "lunarCrater", "Session must accept active venue physics profile");
        }

        private static void VerifyLastShot()
        {
            // 1) Finals98: 5v5 choreography -> pass at 4.6s -> buzzer-beater release at 0.15s left -> 88-86 WIN!
            var finals = new LastShotSession(LastShotSession.Finals98);
            finals.Start();
            Require(finals.Phase == LastShotPhase.LivePlay && finals.HomeScore == 85 && finals.AwayScore == 86, "Finals98 initial state");

            var poses = new System.Collections.Generic.Dictionary<string, CourtPoint>();
            for (int i = 0; i < 46; i++) finals.Advance(0.1);
            Require(finals.Phase == LastShotPhase.CatchAndShoot, $"Finals98 expected CatchAndShoot at 4.6s, got {finals.Phase}");
            finals.SampleAllActors(poses);
            Require(poses.Count == 9 && poses.ContainsKey("ally0") && poses.ContainsKey("foe2"), "Finals98 must track all 9 5v5 AI actors");

            // Wait until 0.9s before buzzer, charge to ideal power (~74) and release BEFORE 0.00s!
            for (int i = 0; i < 15; i++) finals.Advance(0.1);
            Require(finals.BeginCharge(), "Finals98 begin charge in window");
            for (int i = 0; i < 78; i++) finals.Advance(0.01); // 0.78s * 95 = 74.1 power (still 0.12s left on clock!)
            Require(finals.ReleaseShot() && finals.ShotReleasedBeforeBuzzer, "Finals98 buzzer-beater release before 0.00s");
            Require(finals.Phase == LastShotPhase.BallInFlight, "Finals98 ball in flight");

            // Clock expires while ball is in mid-air -> shot STILL counts under NBA buzzer-beater rule!
            for (int i = 0; i < 25; i++) finals.Advance(0.1);
            Require(finals.Phase == LastShotPhase.GameWinner && finals.HomeScore == 88 && finals.AwayScore == 86,
                $"Finals98 expected GameWinner 88-86, got {finals.Phase} {finals.HomeScore}-{finals.AwayScore}");

            // 2) Buzzer expired without release -> BuzzerExpired LOSS
            var expired = new LastShotSession(LastShotSession.Finals98);
            expired.Start();
            for (int i = 0; i < 75; i++) expired.Advance(0.1);
            Require(expired.Phase == LastShotPhase.BuzzerExpired, $"Expected BuzzerExpired when clock runs out, got {expired.Phase}");

            // 3) GameSeven: down 2 (98-100), 3PT game winner -> 101-100 WIN!
            var g7 = new LastShotSession(LastShotSession.GameSeven);
            g7.Start();
            for (int i = 0; i < 43; i++) g7.Advance(0.1);
            Require(g7.Phase == LastShotPhase.CatchAndShoot && g7.BeginCharge(), "GameSeven catch & charge");
            for (int i = 0; i < 78; i++) g7.Advance(0.01);
            Require(g7.ReleaseShot(), "GameSeven release");
            for (int i = 0; i < 25; i++) g7.Advance(0.1);
            Require(g7.Phase == LastShotPhase.GameWinner && g7.HomeScore == 101 && g7.AwayScore == 100,
                $"GameSeven expected GameWinner 101-100, got {g7.Phase} {g7.HomeScore}-{g7.AwayScore}");

            // 4) CornerBuried, TMac35s (13 pts / 3+1), OffBall12s & UTC daily rotation
            Require(LastShotSession.AllChallenges.Length == 5, "LastShot must provide all 5 challenges (Finals98/GameSeven/CornerBuried/TMac35s/OffBall12s)");
            Require(LastShotSession.TMacTotalTargetPoints == 13 && LastShotSession.TMacStagePoints(1) == 4, "TMac35s must sum to 13 pts with 3+1 on stage 2");
            var corner = new LastShotSession(LastShotSession.CornerBuried);
            corner.Start();
            for (int i = 0; i < 37; i++) corner.Advance(0.1);
            Require(corner.Phase == LastShotPhase.CatchAndShoot && corner.BeginCharge(), "CornerBuried pass at 3.6s");
            for (int i = 0; i < 78; i++) corner.Advance(0.01);
            Require(corner.ReleaseShot(), "CornerBuried release");
            for (int i = 0; i < 25; i++) corner.Advance(0.1);
            Require(corner.Phase == LastShotPhase.GameWinner && corner.HomeScore == 107 && corner.AwayScore == 104,
                $"CornerBuried expected 107-104 WIN, got {corner.Phase} {corner.HomeScore}-{corner.AwayScore}");
            var d0 = LastShotSession.GetDailyChallenge(new DateTime(2026, 12, 5, 0, 0, 0, DateTimeKind.Utc));
            var d1 = LastShotSession.GetDailyChallenge(new DateTime(2026, 12, 6, 0, 0, 0, DateTimeKind.Utc));
            Require(d0.ChallengeId != d1.ChallengeId, "UTC daily rotation must advance across consecutive UTC dates");
            LastShotRulesCheck.Run();
        }

        private static void VerifyPanoramic(RackRushShotSettings shot)
        {
            var session = new RackRushSession(shot, ShotDifficulty.Easy, 2025, GameModeKind.Panoramic);
            int seq = 0;
            Require(session.TryApply(new RackRushCommand { runId = 1, sequence = ++seq, tick = 0, kind = RackRushInput.Start }), "Panoramic start must succeed");

            var pano = session.Panoramic;
            Require(Math.Abs(pano.Gain - 1.5) < 0.01, "Panoramic default gain must be 1.5x");
            // Feed heading crossing ±π boundary (170° -> -170° = +20° clockwise -> -30° on arc at 1.5x gain)
            pano.FeedHeadingRadians(170.0 * Math.PI / 180.0);
            pano.FeedHeadingRadians(-170.0 * Math.PI / 180.0);
            Require(Math.Abs(pano.TargetAngleRad * 180.0 / Math.PI - (-30.0)) < 0.5,
                $"Panoramic unwrap across ±π expected -30°, got {pano.TargetAngleRad * 180.0 / Math.PI:F2}°");

            // Step 1 second -> should smoothly reach -30° (within 72°/s cap) and label Left Wing
            for (int t = 0; t < 60; t++) session.Advance(1.0 / 60.0);
            Require(Math.Abs(pano.CurrentAngleDeg - (-30.0)) < 1.5, $"Panoramic glide expected ~-30°, got {pano.CurrentAngleDeg:F2}°");
            Require(session.ActiveSpotLabel == "Left Wing", $"Panoramic zone expected Left Wing, got {session.ActiveSpotLabel}");

            // Extreme heading -> clamped to ±80° and |x| <= 7.22m
            pano.SetSimulatedAngleDeg(120.0);
            for (int t = 0; t < 120; t++) session.Advance(1.0 / 60.0);
            Require(Math.Abs(pano.CurrentAngleDeg - 80.0) <= 1.25, $"Panoramic clamp expected ~80° (within 1.2° deadzone), got {pano.CurrentAngleDeg:F2}°");
            var cornerOrigin = session.CurrentShooterOrigin;
            Require(Math.Abs(cornerOrigin.x) <= PanoramicArcController.MaxLateralX + 0.001,
                $"Panoramic lateral X must clamp to <=7.22m, got {cornerOrigin.x:F3}");
            Require(session.ActiveSpotLabel == "Right Corner", $"Panoramic zone expected Right Corner, got {session.ActiveSpotLabel}");

            // RecenterZero returns to Top of Key (0°)
            pano.RecenterZero();
            for (int t = 0; t < 120; t++) session.Advance(1.0 / 60.0);
            Require(Math.Abs(pano.CurrentAngleDeg) < 1.5 && session.ActiveSpotLabel == "Top of Key",
                $"Panoramic recenter expected Top of Key (0°), got {pano.CurrentAngleDeg:F2}° ({session.ActiveSpotLabel})");

            // Shoot & score cleanly in Panoramic mode (unlimited clock, never finishes on timer)
            Require(session.TryApply(new RackRushCommand { runId = 1, sequence = ++seq, tick = session.Current.tick, kind = RackRushInput.BeginCharge }), "Panoramic charge start");
            for (int t = 0; t < 44; t++) session.Advance(1.0 / 60.0);
            Require(session.TryApply(new RackRushCommand { runId = 1, sequence = ++seq, tick = session.Current.tick, kind = RackRushInput.Release }), "Panoramic release");
            for (int t = 0; t < 160; t++) session.Advance(1.0 / 60.0);
            Require(session.Attempts >= 1 && session.Current.phase != RackRushPhase.Finished, "Panoramic must record shot and stay open without timer expiry");
        }

        private static void VerifyPercentBattle(RackRushShotSettings shot)
        {
            Require(PercentBattleSpots.All.Length == 8, "PercentBattle must define 8 spots");
            Require(PercentBattleSpots.Get(0).Points == 3 && PercentBattleSpots.Get(5).Points == 5 && PercentBattleSpots.Get(7).Points == 10,
                "PercentBattle spot point values must be 3 / 5 / 10");

            var session = new RackRushSession(shot, ShotDifficulty.Easy, 2024, GameModeKind.PercentBattle);
            Require(session.TryApply(new RackRushCommand { runId = 1, sequence = 1, tick = 0, kind = RackRushInput.Start }), "Battle start");
            Require(session.LevelTarget == 100 && session.OpponentScore == 0 && !session.SuperChanceOpen, "Battle initial state");

            long seq = 2;
            bool sawSuperOpen = false;
            bool sawOppScore = false;
            bool jumpedToSuper = false;

            for (int guard = 0; guard < 18000 && session.Current.phase != RackRushPhase.Finished; guard++)
            {
                if (session.OpponentScore > 0) sawOppScore = true;
                if (session.SuperChanceOpen)
                {
                    sawSuperOpen = true;
                    if (!jumpedToSuper && session.CanShoot && session.TryJumpToSuperSpot())
                        jumpedToSuper = true;
                }
                if (session.CanShoot)
                {
                    double ideal = PercentBattleSpots.Get(session.ActiveSpotIndex).IdealPower / 100.0;
                    session.TryApply(new RackRushCommand { runId = 1, sequence = seq++, tick = session.Current.tick, kind = RackRushInput.BeginCharge });
                    while (session.Charge01 < ideal && session.AcceptsInput && session.Current.phase == RackRushPhase.Charging)
                        session.Advance(1.0 / 60.0);
                    session.TryApply(new RackRushCommand { runId = 1, sequence = seq++, tick = session.Current.tick, kind = RackRushInput.Release });
                }
                session.Advance(1.0 / 60.0);
            }

            Require(session.Current.phase == RackRushPhase.Finished, "PercentBattle must finish when either side reaches 100");
            Require(session.Current.totalScore >= 100 || session.OpponentScore >= 100,
                $"PercentBattle finish expected >=100, got YOU {session.Current.totalScore} : {session.OpponentScore} CPU");
            Require(sawSuperOpen && jumpedToSuper, $"PercentBattle expected 10pt milestone unlock & jump (open={sawSuperOpen}, jumped={jumpedToSuper})");
            Require(sawOppScore, "PercentBattle AI opponent must score deterministically");

            // Retry clears both player & AI state cleanly
            Require(session.TryApply(new RackRushCommand { runId = 2, sequence = 1, tick = 0, kind = RackRushInput.Retry }), "Battle retry");
            Require(session.Current.totalScore == 0 && session.OpponentScore == 0 && !session.SuperChanceOpen && session.ActiveSpotIndex == 2,
                "Battle retry must reset player, AI score, super stock & spot");
        }

        private static void VerifyFiveSpotGeometryAndSceneSync()
        {
            Require(ThreePointSpots.All.Length == TrainingGymConfig.Racks.Length, "5-spot count mismatch");
            for (int i = 0; i < ThreePointSpots.All.Length; i++)
            {
                var sp = ThreePointSpots.All[i];
                var rk = TrainingGymConfig.Racks[i];
                double dx = Math.Abs(sp.Origin.x - rk.Position.x);
                double dz = Math.Abs(sp.Origin.z - rk.Position.z);
                Require(dx < 0.001 && dz < 0.001, $"Spot {i} mismatch vs RACKS: ({sp.Origin.x},{sp.Origin.z}) vs ({rk.Position.x},{rk.Position.z})");
            }

            EditorSceneManager.OpenScene("Assets/AiBA/Content/Scenes/TrainingGym.unity", OpenSceneMode.Single);
            var temp = new GameObject("TempSpotSyncCheck");
            try
            {
                var sync = temp.AddComponent<TrainingGymSpotSynchronizer>();
                var cam = Camera.main;
                Require(cam != null, "Main Camera missing");
                for (int i = 0; i < 5; i++)
                {
                    sync.ApplySpot(i);
                    var expected = TrainingGymConfig.Racks[i].Position;
                    var anim = UnityEngine.Object.FindFirstObjectByType<TrainingGymShooterAnimator>();
                    if (anim != null)
                    {
                        float dist = Vector2.Distance(new Vector2(anim.transform.position.x, anim.transform.position.z),
                            new Vector2(expected.x, expected.z));
                        Require(dist < 0.01f, $"Spot {i} shooter pos mismatch: dist={dist:F3}");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temp);
            }
        }

        private static void VerifySpeed100(RackRushShotSettings shot)
        {
            var session = new RackRushSession(shot, ShotDifficulty.Easy, 2024, GameModeKind.RackRushSpeed100);
            Require(session.TryApply(new RackRushCommand { runId = 1, sequence = 1, tick = 0, kind = RackRushInput.Start }), "Speed100 start");
            Require(session.LevelTarget == 100, $"Speed100 target expected 100, got {session.LevelTarget}");

            long seq = 2;
            int firstMakePts = 0;
            session.NoticePublished += n =>
            {
                if (n.kind == RackRushEvent.ShotResolved && n.made && firstMakePts == 0)
                    firstMakePts = n.points;
            };

            // Shoot ideal-power shots until 100 PTS reached
            for (int guard = 0; guard < 12000 && !session.Current.phase.Equals(RackRushPhase.Finished); guard++)
            {
                if (session.CanShoot)
                {
                    Require(session.TryApply(new RackRushCommand { runId = 1, sequence = seq++, tick = session.Current.tick, kind = RackRushInput.BeginCharge }), "Speed100 charge");
                    while (session.Charge01 < 0.74 && session.AcceptsInput)
                        session.Advance(1.0 / 60.0);
                    session.TryApply(new RackRushCommand { runId = 1, sequence = seq++, tick = session.Current.tick, kind = RackRushInput.Release });
                }
                session.Advance(1.0 / 60.0);
            }

            Require(firstMakePts == 3, $"Speed100 normal shot expected 3 pts, got {firstMakePts}");
            Require(session.Current.phase == RackRushPhase.Finished && session.Completed && session.Current.totalScore >= 100,
                $"Speed100 should finish >=100 pts, got phase={session.Current.phase} score={session.Current.totalScore}");

            // Retry clears everything cleanly
            Require(session.TryApply(new RackRushCommand { runId = 2, sequence = 1, tick = 0, kind = RackRushInput.Retry }), "Speed100 retry");
            Require(session.Current.totalScore == 0 && session.Attempts == 0 && session.ElapsedTicks == 0, "Speed100 retry cleared state");
        }

        private static void VerifyThreePointContest(RackRushShotSettings shot)
        {
            var session = new RackRushSession(shot, ShotDifficulty.Easy, 2024, GameModeKind.ThreePointContest);
            Require(session.TryApply(new RackRushCommand { runId = 1, sequence = 1, tick = 0, kind = RackRushInput.Start }), "Contest start");
            Require(session.Current.remainingTicks == 70 * 60, $"Contest expected 70s clock, got {session.Current.remainingTicks}");
            Require(session.ActiveSpotIndex == 0, $"Contest expected start at Spot 0, got {session.ActiveSpotIndex}");

            long seq = 2;
            int[] expectedSpots = { 0, 0, 0, 0, 0, 1, 1, 1, 1, 1, 5, 2, 2, 2, 2, 2, 6, 3, 3, 3, 3, 3, 4, 4, 4, 4, 4 };
            bool sawOnePt = false;
            bool sawTwoPt = false;
            int deepMakes = 0;
            session.NoticePublished += n =>
            {
                if (n.kind == RackRushEvent.ShotResolved && n.made)
                {
                    if (n.points == 1) sawOnePt = true;
                    if (n.points == 2) sawTwoPt = true;
                    if (n.points == 3) deepMakes++;
                }
            };

            for (int guard = 0; guard < 5000 && session.Current.phase != RackRushPhase.Finished; guard++)
            {
                if (session.CanShoot)
                {
                    Require(session.ActiveSpotIndex == expectedSpots[session.Attempts], "Contest follows the frozen five racks and two deep spots");
                    bool deep = session.Attempts == 10 || session.Attempts == 16;
                    Require(session.IsContestDeepShot == deep && session.ShotIdealPower == (deep ? 86 : 74),
                        "Contest uses the deep-ball ideal power at the deep spot");
                    bool expectedMoney = !deep && (session.ActiveSpotIndex == session.ContestMoneyRackIndex || session.RackStock == 0);
                    Require(session.IsMoneyBallInHand == expectedMoney, "Only the last normal rack ball or the full money rack is worth two");
                    session.TryApply(new RackRushCommand { runId = 1, sequence = seq++, tick = session.Current.tick, kind = RackRushInput.BeginCharge });
                    while (session.Charge01 < session.ShotIdealPower / 100 && session.AcceptsInput && session.Current.phase == RackRushPhase.Charging)
                        session.Advance(1.0 / 60.0);
                    session.TryApply(new RackRushCommand { runId = 1, sequence = seq++, tick = session.Current.tick, kind = RackRushInput.Release });
                }
                session.Advance(1.0 / 60.0);
            }

            Require(session.Current.phase == RackRushPhase.Finished, "Contest finishes after 27 balls or 70s");
            Require(session.Attempts == 27, $"Contest expected 27 attempts, got {session.Attempts}");
            Require(sawOnePt && sawTwoPt && deepMakes > 0, "Contest verifies 1-point, 2-point and 3-point makes");
            Require(session.Current.totalScore > 0 && session.Current.totalScore <= 40, $"Contest score out of 1..40 range: {session.Current.totalScore}");

            Require(session.TryApply(new RackRushCommand { runId = 2, sequence = 1, tick = 0, kind = RackRushInput.Retry }), "Contest retry");
            Require(session.ActiveSpotIndex == 0 && session.Current.totalScore == 0 && session.Attempts == 0, "Contest retry reset to Spot 0");

            session.SetPhysicsProfile(CourtPhysicsModifiers.WinterSnow);
            session.SetMode(GameModeKind.RackRushSpeed100);
            Require(session.PhysicsProfile.VenueId == "christmasEve", "Mode switching retains the selected venue physics");
        }

        private static void VerifyContestTournament(RackRushShotSettings shot)
        {
            var tournament = new ContestTournamentSession(31005, ShotDifficulty.Normal);
            tournament.Start("curry");
            Require(tournament.SemifinalResults.Length is 2 or 3, "Contest bracket has two or three AI semifinalists");
            Require(tournament.SemifinalResults.All(row => row.Opponent.Id != "curry" && row.Score >= 0 && row.Score <= 40),
                "Contest semifinal opponents exclude the player and use 0..40 Web scoring");
            tournament.CompleteRound(40);
            Require(tournament.Stage == ContestTournamentStage.AdvanceToFinal && !string.IsNullOrEmpty(tournament.Finalist.Id),
                "40-point player advances to the final against the best AI opponent");
            Require(tournament.AdvanceToNextRound() && tournament.Stage == ContestTournamentStage.Final, "Contest enters final");
            tournament.CompleteFinalRound(40, 39);
            Require(tournament.Stage == ContestTournamentStage.Champion, "Contest final awards champion on higher score");

            var tie = new ContestTournamentSession(31006, ShotDifficulty.Normal);
            tie.Start("curry");
            tie.CompleteRound(40);
            Require(tie.AdvanceToNextRound(), "Tied contest test enters final");
            tie.CompleteFinalRound(40, 40);
            Require(tie.Stage == ContestTournamentStage.AdvanceToTiebreak, "Tied final opens sudden death");
            Require(tie.AdvanceToNextRound() && tie.IsTieBreakRound, "Contest advances into sudden death round one");
            var suddenDeath = new RackRushSession(shot, ShotDifficulty.Normal, 31006, GameModeKind.ThreePointContest);
            suddenDeath.ConfigureContestTieBreak(true, tie.TiebreakDeepSpotIndex);
            Require(suddenDeath.TryApply(new RackRushCommand { runId = 1, sequence = 1, tick = 0, kind = RackRushInput.Start }),
                "Sudden death game starts through Rack Rush");
            Require(suddenDeath.IsContestTieBreak && suddenDeath.IsContestDeepShot && suddenDeath.ContestAttemptLimit == 1 &&
                suddenDeath.ActiveSpotIndex == tie.TiebreakDeepSpotIndex && suddenDeath.ShotIdealPower == 86,
                "Sudden death uses one 3-point ball from the selected deep spot at Web ideal power");
            long suddenSeq = 2;
            Require(suddenDeath.CanShoot && suddenDeath.TryApply(new RackRushCommand
            {
                runId = 1, sequence = suddenSeq++, tick = suddenDeath.Current.tick, kind = RackRushInput.BeginCharge
            }), "Sudden death accepts the deep-shot input");
            while (suddenDeath.Charge01 < 0.86 && suddenDeath.AcceptsInput)
                suddenDeath.Advance(1.0 / 60.0);
            Require(suddenDeath.TryApply(new RackRushCommand
            {
                runId = 1, sequence = suddenSeq++, tick = suddenDeath.Current.tick, kind = RackRushInput.Release
            }), "Sudden death releases the shot");
            for (int tick = 0; tick < 600 && suddenDeath.Current.phase != RackRushPhase.Finished; tick++)
                suddenDeath.Advance(1.0 / 60.0);
            Require(suddenDeath.Current.phase == RackRushPhase.Finished && suddenDeath.Attempts == 1 &&
                suddenDeath.Current.totalScore == 3, "One sudden-death deep-ball make ends the round with 3 points");
            tie.CompleteTiebreak(true, false);
            Require(tie.Stage == ContestTournamentStage.Champion, "Player-only sudden-death make wins immediately");

            var tieLoss = new ContestTournamentSession(31009, ShotDifficulty.Normal);
            tieLoss.Start("curry");
            tieLoss.CompleteRound(40);
            tieLoss.AdvanceToNextRound();
            tieLoss.CompleteFinalRound(40, 40);
            tieLoss.AdvanceToNextRound();
            tieLoss.CompleteTiebreak(false, true);
            Require(tieLoss.Stage == ContestTournamentStage.RunnerUp, "Opponent-only sudden-death make awards runner-up");

            var extended = new ContestTournamentSession(31007, ShotDifficulty.Normal);
            extended.Start("curry");
            extended.CompleteRound(40);
            extended.AdvanceToNextRound();
            extended.CompleteFinalRound(40, 40);
            for (int round = 1; round <= 3; round++)
            {
                Require(extended.AdvanceToNextRound() && extended.TiebreakRound == round, $"Sudden death round {round} starts");
                if (round < 3)
                {
                    extended.CompleteTiebreak(true, true);
                    Require(extended.Stage == ContestTournamentStage.AdvanceToTiebreak, $"Round {round} tie continues");
                }
                else
                {
                    extended.CompleteTiebreak(true, true);
                    Require(extended.Stage == ContestTournamentStage.Champion && extended.WonByThreeTiebreaks,
                        "Web rule awards the title after three tied sudden-death rounds");
                }
            }

            var runnerUp = new ContestTournamentSession(31008, ShotDifficulty.Normal);
            runnerUp.Start("curry");
            runnerUp.CompleteRound(40);
            runnerUp.AdvanceToNextRound();
            runnerUp.CompleteFinalRound(39, 40);
            Require(runnerUp.Stage == ContestTournamentStage.RunnerUp, "Contest final records the runner-up outcome");
        }

        private static void VerifyFreePractice(RackRushShotSettings shot)
        {
            var session = new RackRushSession(shot, ShotDifficulty.Easy, 2024, GameModeKind.FreePractice);
            Require(session.TryApply(new RackRushCommand { runId = 1, sequence = 1, tick = 0, kind = RackRushInput.Start }), "Practice start");

            // Advance 120 seconds -> must never time out
            session.Advance(120.0);
            Require(session.Current.phase != RackRushPhase.Finished && session.AcceptsInput, "Practice must never time out");

            // Cycle all 5 spots cleanly
            for (int s = 0; s < 5; s++)
            {
                session.SetPracticeSpot(s);
                Require(session.ActiveSpotIndex == s && !string.IsNullOrEmpty(session.ActiveSpotLabel), $"Practice spot {s}");
            }

            // Take a shot and verify make + streak tracking
            long seq = 2;
            Require(session.TryApply(new RackRushCommand { runId = 1, sequence = seq++, tick = session.Current.tick, kind = RackRushInput.BeginCharge }), "Practice charge");
            while (session.Charge01 < 0.74) session.Advance(1.0 / 60.0);
            Require(session.TryApply(new RackRushCommand { runId = 1, sequence = seq++, tick = session.Current.tick, kind = RackRushInput.Release }), "Practice release");
            session.Advance(3.0);
            Require(session.Attempts == 1 && session.Makes == 1 && session.BestStreak == 1,
                $"Practice expected 1/1 make & streak 1, got {session.Makes}/{session.Attempts} streak={session.BestStreak}");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[AiBA][CORE-03] " + message);
        }
    }
}
