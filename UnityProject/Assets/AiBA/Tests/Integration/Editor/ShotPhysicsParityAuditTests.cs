// TT-10 EditMode check: shot-physics sweet-zone 1000-ball Monte Carlo 1:1 audit.
// Agent: Muse (tt) / Model: Muse Spark / 2026-12-07.
//
// Headless editor check; no scene or device is required. Follows the repo's
// existing check convention (static Run() + Require + Debug.Log PASS, same as
// ClassicRackRushCheck / PanoramicCallForBallCheck): this project has no NUnit
// tests, so these checks are plain static entry points run from the editor,
// not [Test] methods. The file/class name ShotPhysicsParityAuditTests comes
// from the TT-10 task book (not the usual *Check suffix); Run() is the entry.
//
// Locked against frozen web v2.49.16: src/gameplay/shots.js (releaseShot
// legacy outcome table, shots.js:395-437), src/core/rng.js (aibaRoll mulberry32
// + aibaGauss Box-Muller), src/config.js (DIFFS zones/underSave, SHOT_PROFILES
// windows, WEATHER_SHOT_MODIFIERS), src/gameplay/environments.js
// (weatherAdjustedIdeal). The web physics path (ball-physics.js) is NOT the
// default reference: physicsShotsOn() needs ?physics=real, so ordinary shots
// use the legacy table; physics only takes over for extreme/cosmic shots.
// Unity side: IndoorShotLauncher + IndoorBallFlight (AiBA.Gameplay),
// ClassicRackRush CurrentIdealPower/CurrentSweetZone, CourtPhysicsModifiers,
// TrainingGymRackRushDriver.Awake (Curry/Normal top-of-key sample settings).
//
// What this checks (1000 physics sims, Normal/Curry, indoor top of key):
//   sweet band |u|<=0.5    -> 100% made, >=85% clean swish (Web: 100% swish)
//   near  band 0.5<|u|<=1  -> Unity rate within 0.08 of Web 0.625 (paired too)
//   far   band 1<|u|<=1.8  -> Unity rate within 0.08 of Web 0.275 (paired too)
//   out   band 1.8<|u|<=2.5 -> Unity <=0.08 (Web 0.000; Unity luck rescue ~0.04)
//   lateral downgrade: lat 0 -> Swish; 0.15/0.25 -> not Swish; 0.45 -> miss
//   7 venues: EffectiveIdealPower == 74.0 for all 7 (rainyCourt control 77.5)
//   driver settings: CurrentIdealPower 74, CurrentSweetZone 6.05, tf 1.378366s
//
// Deliberately NOT covered: the ShotMeter over/under-charge shaping
// (IndoorShotLauncher.Launch meter branch) and gear/clutch multipliers
// (defaults are 1.0 here); RimRestitutionScale is profile data only —
// IndoorShotLauncher/IndoorBallFlight never read it (see TT-10 report §4).
// Compile + run + green log is Codex/AGY's job on the Mac; tt cannot run
// Unity here, so this file must NOT be claimed as compiled or run until then.
using System;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Tests.Integration
{
    public static class ShotPhysicsParityAuditTests
    {
        // ---- Locked audit geometry: driver Awake sample (Curry, Normal, top of key) ----
        private const double IdealPower = 74.0;
        private const double SweetZone = 5.5 * 1.10; // DIFFS normal zone 5.5 x Curry window 1.1 = 6.05
        private const double UnderSaveNormal = 0.10; // DIFFS normal underSave
        private const int BallsPerBand = 250;
        private const double Tolerance = 0.08; // > 95% CI half-width at n=250 (near 0.060, far 0.055)

        // Web legacy-table band rates, Normal (Python-reverified, see TT-10 report §2):
        //   sweet 1.000, near 0.625, far 0.275, out 0.000.
        private const double WebNearRate = 0.625;
        private const double WebFarRate = 0.275;

        public static void Run()
        {
            VerifyDriverSettings();
            VerifyVenueIdeals();
            var launcher = new IndoorShotLauncher();
            var origin = new CourtPoint { x = 0, y = 2.52, z = -0.37 };
            double seconds = FlightSeconds(origin);
            var rng = new ShotRandom(20261207);
            VerifySweetBand(launcher, origin, seconds, rng);
            VerifyNearBand(launcher, origin, seconds, rng);
            VerifyFarBand(launcher, origin, seconds, rng);
            VerifyOutBand(launcher, origin, seconds, rng);
            VerifyLateralDowngrade(launcher, origin, seconds);
            VerifyDifficultyOracle();
            Debug.Log("[AiBA][TT-10] PASS ShotPhysicsParityAuditTests: 1000-ball Monte Carlo (250/band) + lateral + 7 venues + driver settings, all within tolerance of the frozen web legacy table");
        }

        // Driver flight seconds: (0.78 + dist*0.062) * Curry arc 1.1, dist from release to hoop.
        private static double FlightSeconds(CourtPoint origin)
            => (0.78 + (origin.z - TrainingGymConfig.HoopCenter.z) * 0.062) * 1.10;

        // ---- Driver settings (TrainingGymRackRushDriver.Awake) ----

        private static void VerifyDriverSettings()
        {
            var origin = new CourtPoint { x = 0, y = 2.52, z = -0.37 };
            double seconds = FlightSeconds(origin);
            Require(Math.Abs(TrainingGymConfig.HoopCenter.z - (-8.0)) < 1e-6, "hoop is at z=-8 (TrainingGymConfig.HoopCenter)");
            Require(Math.Abs(seconds - 1.378366) < 1e-6, "driver flight seconds are (0.78 + 7.63*0.062)*1.10 = 1.378366s (Curry arc 1.1)");
            var settings = new RackRushShotSettings(origin, seconds, 74, 95 * 1.13, 5.5 * 1.10);
            var driver = new ClassicRackRush(settings, ShotDifficulty.Normal, 2024);
            Require(Math.Abs(driver.CurrentIdealPower - 74.0) < 1e-9, "CurrentIdealPower is 74 (IndoorStandard, bias 0, no noise)");
            Require(Math.Abs(driver.CurrentSweetZone - 6.05) < 1e-9, "CurrentSweetZone is 5.5*1.10 = 6.05 (DIFFS normal zone x Curry window)");
            Debug.Log("[AiBA][TT-10] driver settings: ideal 74, zone 6.05, flight 1.378366s, origin (0, 2.52, -0.37)");
        }

        // ---- 7 venues: ideal power must not move (only rain shifts it) ----

        private static void VerifyVenueIdeals()
        {
            string[] venues = { "indoor", "theater90s", "lunarCrater", "flowerCourt", "walkingCastle", "rainforest", "christmasEve" };
            foreach (var id in venues)
            {
                var profile = CourtPhysicsModifiers.ForVenueId(id);
                double ideal = profile.EffectiveIdealPower(IdealPower, 0.5, false);
                double idealNoisy = profile.EffectiveIdealPower(IdealPower, 0.5, true);
                Require(Math.Abs(ideal - 74.0) < 1e-9, "venue " + id + ": EffectiveIdealPower is 74.0 (bias 0)");
                Require(Math.Abs(idealNoisy - 74.0) < 1e-9, "venue " + id + ": ideal stays 74.0 even withNoise (noise range is 0)");
            }
            var rain = CourtPhysicsModifiers.ForVenueId("rainyCourt");
            Require(Math.Abs(rain.EffectiveIdealPower(IdealPower, 0.5, false) - 77.5) < 1e-9, "rainyCourt control: ideal is 74+3.5 = 77.5 (the only venue that shifts ideal)");
            Require(Math.Abs(rain.EffectiveIdealPower(IdealPower, 0.0, true) - 76.5) < 1e-9, "rainyCourt noise floor: 74+3.5-1.0 = 76.5");
            Require(Math.Abs(rain.EffectiveIdealPower(IdealPower, 1.0, true) - 79.0) < 1e-9, "rainyCourt noise ceiling: 74+3.5+1.5 = 79.0");
            Require(CourtPhysicsModifiers.ForVenueId("indoor").Weather == CourtWeatherKind.None, "indoor weather is None");
            Require(CourtPhysicsModifiers.ForVenueId("flowerCourt").Weather == CourtWeatherKind.Sunny, "flowerCourt falls through to Sunny (default profile)");
            Require(CourtPhysicsModifiers.ForVenueId("lunarCrater").Weather == CourtWeatherKind.LunarVacuum, "lunarCrater weather is LunarVacuum (Unity-only kind; Web lunar weather is none)");
            Require(Math.Abs(CourtPhysicsModifiers.ForVenueId("indoor").FlightTimeMultiplier - 1.0) < 1e-9, "indoor flight multiplier is 1.0");
            Require(Math.Abs(rain.FlightTimeMultiplier - 1.03) < 1e-9, "rain flight multiplier is 1.03");
            Debug.Log("[AiBA][TT-10] venues: all 7 main venues ideal 74.0 (bias 0, noise 0); rainyCourt control 77.5; RimRestitutionScale is profile data only (launcher/sim do not read it)");
        }

        // ---- Monte Carlo bands (250 balls each; one shared seeded stream) ----

        private static void VerifySweetBand(IndoorShotLauncher launcher, CourtPoint origin, double seconds, ShotRandom rng)
        {
            RunBand(launcher, origin, seconds, rng, 0.0, 0.5, out int made, out int swish, out int oracle);
            double madeRate = (double)made / BallsPerBand;
            double swishRate = (double)swish / BallsPerBand;
            Debug.Log("[AiBA][TT-10] sweet |u|<=0.5: Unity made " + made + "/250 (" + madeRate.ToString("F3") + "), swish " + swish + "/250 (" + swishRate.ToString("F3") + "), Web oracle made " + oracle + "/250");
            Require(made == BallsPerBand, "sweet zone is 100% made (Web: 100% swish)");
            Require(swishRate >= 0.85, "sweet zone is >=85% clean swish (Assist .12 compresses small errors; noise jitter is ~6mm)");
            Require(oracle == BallsPerBand, "oracle sweet zone is 100% made");
        }

        private static void VerifyNearBand(IndoorShotLauncher launcher, CourtPoint origin, double seconds, ShotRandom rng)
        {
            RunBand(launcher, origin, seconds, rng, 0.5, 1.0, out int made, out int swish, out int oracle);
            double unityRate = (double)made / BallsPerBand;
            double oracleRate = (double)oracle / BallsPerBand;
            Debug.Log("[AiBA][TT-10] near 0.5<|u|<=1.0: Unity made " + made + "/250 (" + unityRate.ToString("F3") + "), swish " + swish + "/250, Web oracle made " + oracle + "/250 (" + oracleRate.ToString("F3") + "), Web table 0.625");
            Require(Math.Abs(unityRate - WebNearRate) <= Tolerance, "near-band Unity rate within 0.08 of Web 0.625");
            Require(Math.Abs(unityRate - oracleRate) <= Tolerance, "near-band Unity rate within 0.08 of paired Web oracle");
        }

        private static void VerifyFarBand(IndoorShotLauncher launcher, CourtPoint origin, double seconds, ShotRandom rng)
        {
            RunBand(launcher, origin, seconds, rng, 1.0, 1.8, out int made, out int swish, out int oracle);
            double unityRate = (double)made / BallsPerBand;
            double oracleRate = (double)oracle / BallsPerBand;
            Debug.Log("[AiBA][TT-10] far 1.0<|u|<=1.8: Unity made " + made + "/250 (" + unityRate.ToString("F3") + "), swish " + swish + "/250, Web oracle made " + oracle + "/250 (" + oracleRate.ToString("F3") + "), Web table 0.275");
            Require(Math.Abs(unityRate - WebFarRate) <= Tolerance, "far-band Unity rate within 0.08 of Web 0.275");
            Require(Math.Abs(unityRate - oracleRate) <= Tolerance, "far-band Unity rate within 0.08 of paired Web oracle");
        }

        private static void VerifyOutBand(IndoorShotLauncher launcher, CourtPoint origin, double seconds, ShotRandom rng)
        {
            RunBand(launcher, origin, seconds, rng, 1.8, 2.5, out int made, out int swish, out int oracle);
            double unityRate = (double)made / BallsPerBand;
            Debug.Log("[AiBA][TT-10] out 1.8<|u|<=2.5: Unity made " + made + "/250 (" + unityRate.ToString("F3") + "), swish " + swish + "/250, Web oracle made " + oracle + "/250 (Web table 0.000; Unity luck rescue expects ~0.04)");
            Require(unityRate <= Tolerance, "out-band Unity rate <= 0.08 (Web 0.000; Unity luck rescue ~0.04)");
            Require(oracle == 0, "oracle out band is 0% made");
        }

        // One stratified band: u uniform in [lo, hi] with random sign; draws follow
        // ClassicRackRush.Launch order (r, lateral, Gaussian noise, luck) so the
        // paired Web oracle sees the same r and lateral as the Unity shot.
        private static void RunBand(IndoorShotLauncher launcher, CourtPoint origin, double seconds,
            ShotRandom rng, double lo, double hi, out int unityMade, out int unitySwish, out int oracleMade)
        {
            unityMade = 0;
            unitySwish = 0;
            oracleMade = 0;
            for (int i = 0; i < BallsPerBand; i++)
            {
                double sign = rng.Roll() < 0.5 ? -1.0 : 1.0;
                double u = sign * (lo + rng.Roll() * (hi - lo));
                double r = rng.Roll();
                double lateral = -0.035 + rng.Roll() * 0.07;
                double noise = rng.Gaussian();
                double? luck = rng.Roll();
                var launch = launcher.Launch(origin, seconds, u, lateral, noise, luck, ShotDifficulty.Normal);
                var flight = IndoorBallFlight.Simulate(origin, launch.Velocity, launch.Spin);
                if (flight.Made) unityMade++;
                if (flight.Outcome == ShotOutcome.Swish) unitySwish++;
                if (WebMade(WebOutcome(u, r, lateral, UnderSaveNormal))) oracleMade++;
            }
        }

        // ---- Lateral downgrade: physics is continuous, Web table is discrete ----

        private static void VerifyLateralDowngrade(IndoorShotLauncher launcher, CourtPoint origin, double seconds)
        {
            // Deterministic: perfect power, no noise, no luck.
            var zero = launcher.Launch(origin, seconds, 0.0, 0.0, 0.0, null, ShotDifficulty.Normal);
            var zeroFlight = IndoorBallFlight.Simulate(origin, zero.Velocity, zero.Spin);
            Require(zeroFlight.Outcome == ShotOutcome.Swish, "lateral 0 + perfect power is a clean swish");
            var lat15 = launcher.Launch(origin, seconds, 0.0, 0.15, 0.0, null, ShotDifficulty.Normal);
            var lat15Flight = IndoorBallFlight.Simulate(origin, lat15.Velocity, lat15.Spin);
            Require(lat15Flight.Outcome != ShotOutcome.Swish, "lateral 0.15m clips the rim (entry offset ~0.135m > 0.105m clearance); got " + lat15Flight.Outcome);
            var lat25 = launcher.Launch(origin, seconds, 0.0, 0.25, 0.0, null, ShotDifficulty.Normal);
            var lat25Flight = IndoorBallFlight.Simulate(origin, lat25.Velocity, lat25.Spin);
            Require(lat25Flight.Outcome != ShotOutcome.Swish, "lateral 0.25m clips the rim (entry offset ~0.225m); got " + lat25Flight.Outcome);
            var lat35 = launcher.Launch(origin, seconds, 0.0, 0.35, 0.0, null, ShotDifficulty.Normal);
            var lat35Flight = IndoorBallFlight.Simulate(origin, lat35.Velocity, lat35.Spin);
            var lat45 = launcher.Launch(origin, seconds, 0.0, 0.45, 0.0, null, ShotDifficulty.Normal);
            var lat45Flight = IndoorBallFlight.Simulate(origin, lat45.Velocity, lat45.Spin);
            Require(!lat45Flight.Made, "lateral 0.45m (entry offset ~0.405m) cannot reach the hoop; got " + lat45Flight.Outcome);
            Debug.Log("[AiBA][TT-10] lateral (perfect power): 0.00 Swish, 0.15 " + lat15Flight.Outcome + ", 0.25 " + lat25Flight.Outcome + ", 0.35 " + lat35Flight.Outcome + " (log only; Web says miss), 0.45 " + lat45Flight.Outcome);
            // Oracle downgrade table (shots.js:425-433), exact:
            Require(WebOutcome(0, 0.3, 0.0, UnderSaveNormal) == "swish", "oracle: lat 0 is swish");
            Require(WebOutcome(0, 0.3, 0.15, UnderSaveNormal) == "rattle", "oracle: lat 0.15 downgrades swish to rattle (r<0.5)");
            Require(WebOutcome(0, 0.7, 0.15, UnderSaveNormal) == "rattleout", "oracle: lat 0.15 downgrades swish to rattleout (r>=0.5)");
            Require(WebOutcome(0, 0.3, 0.25, UnderSaveNormal) == "rimout", "oracle: lat 0.25 downgrades to rimout");
            Require(WebOutcome(0, 0.3, 0.35, UnderSaveNormal) == "miss", "oracle: lat 0.35 downgrades to miss");
        }

        // ---- Difficulty oracle spot-checks (no sims; pure Web-table unit checks) ----

        private static void VerifyDifficultyOracle()
        {
            Require(WebOutcome(0.5, 0.99, 0.0, UnderSaveNormal) == "swish", "oracle boundary: |u|=0.5 is swish (inclusive)");
            Require(WebOutcome(1.8, 0.0, 0.0, UnderSaveNormal) == "rattle", "oracle boundary: |u|=1.8 is still far band (r=0 < pRattle 0.15)");
            Require(WebOutcome(1.8001, 0.0, 0.0, UnderSaveNormal) == "miss", "oracle boundary: |u|>1.8 is miss");
            Require(WebOutcome(-0.75, 0.75, 0.0, 0.16) == "rattle", "easy under-save: near, under, r=0.75 in [0.7, 0.86) -> rattle (made)");
            Require(WebOutcome(-0.75, 0.75, 0.0, 0.0) == "rimout", "hard under-save 0: near, under, r=0.75 -> rimout (miss)");
            Require(WebOutcome(0.75, 0.75, 0.0, UnderSaveNormal) == "bank", "normal over-save: near, over, r=0.75 in [0.7, 0.85) -> bank (made)");
            Require(WebOutcome(1.4, 0.1, 0.0, UnderSaveNormal) == "rattle", "far band: r=0.1 < pRattle 0.15 -> rattle");
            Require(WebOutcome(1.4, 0.2, 0.0, UnderSaveNormal) == "rattleout", "far band: r=0.2 in [0.15, 0.4) -> rattleout");
            Require(WebOutcome(1.4, 0.45, 0.0, UnderSaveNormal) == "bank", "far band over: r=0.45 in [0.4, 0.55) -> bank (made)");
            Require(WebOutcome(-1.4, 0.45, 0.0, UnderSaveNormal) == "rattle", "far band under: r=0.45 in [0.4, 0.5) -> rattle (made)");
            Require(WebOutcome(-1.4, 0.55, 0.0, UnderSaveNormal) == "rimout", "far band under: r=0.55 >= pSave 0.5 -> rimout");
            Debug.Log("[AiBA][TT-10] difficulty oracle: boundaries + Easy/Hard under-save spot-checks pass");
        }

        // ---- Web legacy outcome table, verbatim mirror (shots.js:395-437) ----
        // u = (power - ideal) / zone; r = aibaRoll(); latErr in metres;
        // underSave = DIFFS[diff].underSave (easy .16, normal .10, hard 0).

        private static string WebOutcome(double u, double r, double latErr, double underSave)
        {
            double a = Math.Abs(u);
            string outcome;
            if (a <= 0.5) outcome = "swish";
            else if (a > 1.8) outcome = "miss";
            else
            {
                bool near = a <= 1.0;
                double pRattle = near ? 0.5 : 0.15;
                double pRattleOut = near ? 0.7 : 0.4;
                double saveChance = u > 0 ? 0.15 : underSave;
                double pSave = pRattleOut + saveChance;
                if (r < pRattle) outcome = "rattle";
                else if (r < pRattleOut) outcome = "rattleout";
                else if (r < pSave) outcome = u > 0 ? "bank" : "rattle";
                else outcome = "rimout";
            }
            if (outcome != "miss")
            {
                double al = Math.Abs(latErr);
                if (al > 0.3) outcome = "miss";
                else if (al > 0.2) { if (outcome != "rimout") outcome = "rimout"; }
                else if (al > 0.12)
                {
                    if (outcome == "swish") outcome = r < 0.5 ? "rattle" : "rattleout";
                    else if (outcome == "bank") outcome = "rattleout";
                }
            }
            return outcome;
        }

        private static bool WebMade(string outcome)
            => outcome == "swish" || outcome == "rattle" || outcome == "bank";

        private static void Require(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("[AiBA][TT-10] " + name);
        }
    }
}
