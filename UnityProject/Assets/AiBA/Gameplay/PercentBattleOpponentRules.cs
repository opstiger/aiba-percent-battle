// TT-05 · Percent Battle AI opponent decision math.
// Agent: Muse (tt) / Model: Muse Spark / 2026-12-07.
//
// Pure rules ported 1:1 from frozen web v2.49.16 (71d3509):
//   src/modes/percent-battle/opponent.js  (opponent state machine, spot pick, make chance)
//   src/data/game-config.js              (BATTLE_TARGET, BATTLE_SPOTS, reloads, OPP_SPOT_EMPTY_WAIT)
//   src/config.js                         (DIFFS.*.ai, shotFlightTime, DEFAULT_SHOT_PROFILE)
//   src/presentation/replay.js            (aiProb)
// No UnityEngine dependency, same pattern as ThreePointTournamentBracket.cs (TT-04):
// the visual controller in AiBA.Presentation drives the state machine and calls these
// functions; unit checks live in Tests/Integration/Editor like the TT-03/TT-04 checks.

using System;
using AiBA.Contracts;

namespace AiBA.Gameplay
{
    /// <summary>
    /// Web-faithful opponent decision math for Percent Battle. Every constant cites its web
    /// source in the comment above it; do not retune here, retune the web first.
    /// </summary>
    public static class PercentBattleOpponentRules
    {
        // game-config.js:30
        public const int BattleTarget = 100;

        // Default opponent rating (Durant, the controller's default legendId).
        // aiProb(95) = 0.56 on Normal (replay.js:153). Added 2026-12-07: the
        // visual controller defaulted OpponentRating to this member, which did
        // not exist (CS0117, compile-blocking) — see tracker "DefaultOpponentRating 缺失".
        public const int DefaultOpponentRating = 95;

        // opponent.js: OPP_ARC_GAP — arc-length gap to the player, in meters.
        public const double ArcGapMeters = 1.25;

        // opponent.js: OPP_MIN_SEP — minimum separation from the player, in meters.
        public const double MinSeparationMeters = 1.58;

        // opponent.js walk: duration = clamp(dist / 3.4, 0.35, 1.6).
        public const double WalkSpeedMetersPerSecond = 3.4;

        // opponent.js oppBeginPass: ball arc sin(k*PI)*.65, from y=1.25 to y=1.38.
        public const double PassArcHeightMeters = 0.65;
        public const double PassReleaseHeightMeters = 1.25;
        public const double PassCatchHeightMeters = 1.38;

        // IndoorBallFlight.Gravity (web g = 9.8, oppFireBall vy += 4.9*tf).
        public const double GravityMetersPerSecondSquared = 9.8;

        // game-config.js: OPP_SPOT_EMPTY_WAIT — wait when no spot is ready.
        public const double EmptyWaitSeconds = 0.38;

        // opponent.js land: airDur (flow 0.34 / else 0.26), landDur 0.30.
        public const double AirDurationSeconds = 0.26;
        public const double AirDurationFlowSeconds = 0.34;
        public const double LandDurationSeconds = 0.30;

        /// <summary>config.js DIFFS.*.ai — the difficulty offset inside aiProb.</summary>
        public static double DifficultyAi(ShotDifficulty difficulty) => difficulty switch
        {
            ShotDifficulty.Easy => -0.085,
            ShotDifficulty.Hard => 0.055,
            _ => 0.0
        };

        /// <summary>replay.js aiProb: clamp(0.36 + (r-85)*0.02 + DIFFS[diff].ai, 0.2, 0.78).</summary>
        public static double AiProbability(int rating, double difficultyAi) =>
            Clamp(0.36 + (rating - 85) * 0.02 + difficultyAi, 0.20, 0.78);

        /// <summary>
        /// opponent.js oppFireBall: super clamp(prob*0.22+0.03, 0.08, 0.22),
        /// otherwise clamp(prob*0.58+0.1, 0.28, 0.6).
        /// </summary>
        public static double MakeChance(double aiProbability, bool isSuper) =>
            isSuper
                ? Clamp(aiProbability * 0.22 + 0.03, 0.08, 0.22)
                : Clamp(aiProbability * 0.58 + 0.10, 0.28, 0.60);

        /// <summary>
        /// opponent.js oppBeginLoad: clamp((0.9 - DIFFS[diff].ai*0.5) / shotProfileFor(star).speed, 0.5, 1.08).
        /// Web reads the profile of G.myStar || OPP.o; Unity uses the opponent's own roster
        /// profile (see the controller), which is the same number for the default opponent.
        /// </summary>
        public static double ShootDurationSeconds(double difficultyAi, double shotSpeed) =>
            Clamp((0.9 - difficultyAi * 0.5) / shotSpeed, 0.5, 1.08);

        /// <summary>
        /// config.js shotFlightTime: baseTf * clamp(1 + (arc-1) * (deep ? 0.72 : 1), 0.9, 1.16),
        /// with baseTf = 0.78 + distance * 0.062. NOTE: Unity's player ball uses the same
        /// base times an extra 1.10 (ThreePointSpots.FlightSecondsFor); the opponent ball
        /// follows the web formula exactly, so it flies 10% faster than the player's ball
        /// until Codex/AGY reconciles the two.
        /// </summary>
        public static double FlightSeconds(double distanceMeters, double arc, bool isDeep)
        {
            double scaled = 1.0 + (arc - 1.0) * (isDeep ? 0.72 : 1.0);
            return (0.78 + distanceMeters * 0.062) * Clamp(scaled, 0.9, 1.16);
        }

        /// <summary>
        /// opponent.js oppFireBall: v = (target - start) / tf, vy += 4.9 * tf (g = 9.8).
        /// The ball then flies the analytic arc p0 + v0*t - 0.5*g*t^2, exactly like the web's
        /// simple (non-physics) opponent ball path.
        /// </summary>
        public static CourtPoint BallisticVelocity(CourtPoint start, CourtPoint target, double flightSeconds) => new CourtPoint
        {
            x = (target.x - start.x) / flightSeconds,
            y = (target.y - start.y) / flightSeconds + 0.5 * GravityMetersPerSecondSquared * flightSeconds,
            z = (target.z - start.z) / flightSeconds
        };

        /// <summary>
        /// opponent.js oppFireBall aim: made — depth ±0.03, lateral ±0.04 around the rim
        /// centre; missed — depth ±0.27 one way, lateral ±0.14. Target y stays at rim height.
        /// </summary>
        public static CourtPoint AimTarget(CourtPoint hoop, CourtPoint start, bool made, ShotRandom random)
        {
            double dx = hoop.x - start.x, dz = hoop.z - start.z;
            double len = Math.Sqrt(dx * dx + dz * dz);
            if (len < 1e-6) { dx = 0; dz = -1; len = 1; }
            dx /= len; dz /= len;
            double px = dz, pz = -dx;
            double depth, lateral;
            if (made)
            {
                depth = -0.03 + random.Roll() * 0.06;
                lateral = -0.04 + random.Roll() * 0.08;
            }
            else
            {
                depth = 0.27 * (random.Roll() < 0.5 ? 1.0 : -1.0);
                lateral = -0.14 + random.Roll() * 0.28;
            }
            return new CourtPoint
            {
                x = hoop.x + dx * depth + px * lateral,
                y = hoop.y,
                z = hoop.z + dz * depth + pz * lateral
            };
        }

        /// <summary>opponent.js oppSpotQuota: super 1, deep 1, otherwise 5 shots per spot.</summary>
        public static int SpotQuota(int spotIndex)
        {
            var spec = PercentBattleSpots.Get(spotIndex);
            return spec.IsSuper ? 1 : spec.IsDeep ? 1 : 5;
        }

        /// <summary>opponent.js oppSpotCooldown: super 7.2s, deep BATTLE_DEEP_RELOAD (10s), else 2.1s.</summary>
        public static double SpotCooldownSeconds(int spotIndex)
        {
            var spec = PercentBattleSpots.Get(spotIndex);
            return spec.IsSuper ? 7.2 : spec.IsDeep ? 10.0 : 2.1;
        }

        /// <summary>
        /// opponent.js land end: clamp(0.5 - (r-85)*0.01, 0.25, 0.55) + rnd(0, 0.2);
        /// when forced to move, max(0.2, base * 0.55).
        /// </summary>
        public static double CoolDurationSeconds(int rating, bool forceMove, ShotRandom random)
        {
            double baseCool = Clamp(0.5 - (rating - 85) * 0.01, 0.25, 0.55) + random.Roll() * 0.2;
            return forceMove ? Math.Max(0.2, baseCool * 0.55) : baseCool;
        }

        /// <summary>opponent.js walk: clamp(distance / 3.4, 0.35, 1.6) seconds.</summary>
        public static double WalkDurationSeconds(double distanceMeters) =>
            Clamp(distanceMeters / WalkSpeedMetersPerSecond, 0.35, 1.6);

        /// <summary>opponent.js oppBeginPass: clamp(0.3 + distance * 0.045, 0.42, 0.78) seconds.</summary>
        public static double PassDurationSeconds(double distanceMeters) =>
            Clamp(0.3 + distanceMeters * 0.045, 0.42, 0.78);

        /// <summary>
        /// opponent.js oppSpotPos: the opponent must stand on the same shooting spot's arc as
        /// the player, at the same radius from the hoop — only the angle changes by
        /// OPP_ARC_GAP / R, preferring the centre-line side (spot.x &gt;= -0.01 goes -1).
        /// Both sides are tried; if both are out of bounds the point is clamped back in
        /// while keeping the radius as close as possible.
        /// </summary>
        public static CourtPoint ArcSpotPosition(BattleSpotSpec spot, CourtPoint hoopGround,
            double halfWidthMeters, double nearBaselineZ, double playMaxZ)
        {
            double ox = spot.Origin.x - hoopGround.x, oz = spot.Origin.z - hoopGround.z;
            double radius = Math.Sqrt(ox * ox + oz * oz);
            if (radius < 0.05) return Ground(spot.Origin);
            double baseAngle = Math.Atan2(ox, oz);
            double dTheta = ArcGapMeters / radius;
            double side = spot.Origin.x >= -0.01 ? -1.0 : 1.0;
            foreach (double sign in new[] { side, -side })
            {
                var pos = AtAngle(hoopGround, baseAngle + sign * dTheta, radius);
                if (InBounds(pos, halfWidthMeters, nearBaselineZ, playMaxZ)) return pos;
            }
            return ClampToCourt(AtAngle(hoopGround, baseAngle + side * dTheta, radius),
                halfWidthMeters, nearBaselineZ, playMaxZ);
        }

        /// <summary>
        /// opponent.js avoidPlayerOverlap: keep at least OPP_MIN_SEP (1.58 m) from the player.
        /// Tries away / side / -side / towards-hoop / away-from-hoop, each 1.58 + 0.34 m out,
        /// clamped to the court; safe candidates first, then nearest to the original spot
        /// (or farthest from the player when none is safe).
        /// </summary>
        public static CourtPoint SeparateFromPlayer(CourtPoint pos, CourtPoint playerPos, CourtPoint hoopGround,
            double halfWidthMeters, double nearBaselineZ, double playMaxZ)
        {
            pos = ClampToCourt(pos, halfWidthMeters, nearBaselineZ, playMaxZ);
            double dx = pos.x - playerPos.x, dz = pos.z - playerPos.z;
            double d = Math.Sqrt(dx * dx + dz * dz);
            if (d >= MinSeparationMeters) return pos;

            double tx = hoopGround.x - pos.x, tz = hoopGround.z - pos.z;
            double tl = Math.Sqrt(tx * tx + tz * tz);
            if (tl < 1e-4) { tx = 0; tz = -1; tl = 1; }
            tx /= tl; tz /= tl;
            double sx = tz, sz = -tx;
            double ax, az;
            if (d < 1e-4)
            {
                double s = pos.x >= 0 ? 1.0 : -1.0;
                ax = sx * s; az = sz * s;
            }
            else
            {
                ax = dx / d; az = dz / d;
            }

            double step = MinSeparationMeters + 0.34;
            var candidates = new[]
            {
                ClampToCourt(Offset(pos, ax, az, step), halfWidthMeters, nearBaselineZ, playMaxZ),
                ClampToCourt(Offset(pos, sx, sz, step), halfWidthMeters, nearBaselineZ, playMaxZ),
                ClampToCourt(Offset(pos, -sx, -sz, step), halfWidthMeters, nearBaselineZ, playMaxZ),
                ClampToCourt(Offset(pos, tx, tz, step), halfWidthMeters, nearBaselineZ, playMaxZ),
                ClampToCourt(Offset(pos, -tx, -tz, step), halfWidthMeters, nearBaselineZ, playMaxZ)
            };
            Array.Sort(candidates, (a, b) => CompareCandidates(a, b, pos, playerPos));
            return candidates[0];
        }

        internal static double Clamp(double value, double min, double max) =>
            value < min ? min : value > max ? max : value;

        internal static CourtPoint Ground(CourtPoint p) => new CourtPoint { x = p.x, y = 0, z = p.z };

        private static CourtPoint AtAngle(CourtPoint hoopGround, double angle, double radius) => new CourtPoint
        {
            x = hoopGround.x + Math.Sin(angle) * radius,
            y = 0,
            z = hoopGround.z + Math.Cos(angle) * radius
        };

        private static bool InBounds(CourtPoint p, double halfWidthMeters, double nearBaselineZ, double playMaxZ) =>
            p.x >= -halfWidthMeters + 0.55 && p.x <= halfWidthMeters - 0.55 &&
            p.z >= nearBaselineZ + 0.55 && p.z <= playMaxZ;

        private static CourtPoint ClampToCourt(CourtPoint p, double halfWidthMeters, double nearBaselineZ, double playMaxZ) => new CourtPoint
        {
            x = Clamp(p.x, -halfWidthMeters + 0.55, halfWidthMeters - 0.55),
            y = 0,
            z = Clamp(p.z, nearBaselineZ + 0.55, playMaxZ)
        };

        private static CourtPoint Offset(CourtPoint p, double dx, double dz, double scale) => new CourtPoint
        {
            x = p.x + dx * scale,
            y = 0,
            z = p.z + dz * scale
        };

        private static int CompareCandidates(CourtPoint a, CourtPoint b, CourtPoint original, CourtPoint playerPos)
        {
            double ad = Distance(a, playerPos), bd = Distance(b, playerPos);
            bool aSafe = ad >= MinSeparationMeters, bSafe = bd >= MinSeparationMeters;
            if (aSafe != bSafe) return aSafe ? -1 : 1;
            if (aSafe) return Distance(a, original).CompareTo(Distance(b, original));
            return bd.CompareTo(ad);
        }

        private static double Distance(CourtPoint a, CourtPoint b)
        {
            double dx = a.x - b.x, dz = a.z - b.z;
            return Math.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <summary>
    /// Opponent-side spot ledger and spot picking, mirroring web OPP.spotShots / coolUntil
    /// plus oppPickSpot. This ledger is the OPPONENT's own: it never touches the player's
    /// battleSpotStock — the web keeps the two stocks separate as well.
    /// </summary>
    public sealed class PercentBattleOpponentPlanner
    {
        private readonly int[] spotShots = new int[8];
        private readonly double[] coolUntil = new double[8];
        private readonly CourtPoint hoopGround;
        private readonly double halfWidthMeters;
        private readonly double nearBaselineZ;
        private readonly double playMaxZ;

        /// <summary>Current opponent spot index (web OPP.spotIdx, starts at 4 / Right Corner).</summary>
        public int SpotIndex { get; private set; } = 4;

        /// <summary>Web OPP.forceMove — the current spot is exhausted, the next cool must move.</summary>
        public bool ForceMove { get; private set; }

        public PercentBattleOpponentPlanner(CourtPoint hoopGround, double halfWidthMeters, double nearBaselineZ, double playMaxZ)
        {
            this.hoopGround = hoopGround;
            this.halfWidthMeters = halfWidthMeters;
            this.nearBaselineZ = nearBaselineZ;
            this.playMaxZ = playMaxZ;
        }

        public int SpotShots(int spotIndex) => spotShots[ClampIndex(spotIndex)];

        public bool IsSpotReady(int spotIndex, double nowSeconds) => nowSeconds >= coolUntil[ClampIndex(spotIndex)];

        public void SetSpot(int spotIndex)
        {
            SpotIndex = ClampIndex(spotIndex);
            spotShots[SpotIndex] = 0;
            ForceMove = false;
        }

        /// <summary>opponent.js oppMarkSpotUse: count the shot; on quota, cool the spot down and force a move.</summary>
        public void MarkSpotUse(int spotIndex, double nowSeconds)
        {
            int idx = ClampIndex(spotIndex);
            spotShots[idx]++;
            ForceMove = false;
            if (spotShots[idx] >= PercentBattleOpponentRules.SpotQuota(idx))
            {
                coolUntil[idx] = nowSeconds + PercentBattleOpponentRules.SpotCooldownSeconds(idx);
                ForceMove = true;
            }
        }

        public void ForceReposition() => ForceMove = true;

        /// <summary>Arc position of a spot (same radius from the hoop as the spot itself).</summary>
        public CourtPoint ArcPosition(int spotIndex) =>
            PercentBattleOpponentRules.ArcSpotPosition(
                PercentBattleSpots.Get(spotIndex), hoopGround, halfWidthMeters, nearBaselineZ, playMaxZ);

        /// <summary>
        /// opponent.js oppPickSpot. Returns the next spot index, or -1 when nothing is ready
        /// (caller waits OPP_SPOT_EMPTY_WAIT and retries). RNG rolls happen in web order:
        /// one jitter roll per spot (8, index order), then the 36% super roll, then the 16%
        /// second-nearest roll — so a seeded ShotRandom replays the web's picks exactly.
        /// </summary>
        public int PickSpot(double nowSeconds, int playerScore, int opponentScore, bool superStockOpen, ShotRandom random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            bool needsBig = opponentScore + 10 >= PercentBattleOpponentRules.BattleTarget ||
                            opponentScore + 15 < playerScore;
            var current = ArcPosition(SpotIndex);

            var scored = new (int index, double dist)[8];
            for (int i = 0; i < 8; i++)
            {
                var spec = PercentBattleSpots.Get(i);
                double dist = Distance(current, ArcPosition(i))
                    - (spec.IsDeep ? 0.1 : 0.0)
                    - (spec.IsSuper ? 0.18 : 0.0)
                    + random.Roll() * 0.18;
                scored[i] = (i, dist);
            }

            var candidates = new System.Collections.Generic.List<(int index, double dist)>();
            foreach (var entry in scored)
            {
                if (entry.index == SpotIndex) continue;
                if (!IsSpotReady(entry.index, nowSeconds)) continue;
                if (entry.index == 7 && !superStockOpen) continue;
                candidates.Add(entry);
            }
            if (candidates.Count == 0) { ForceMove = true; return -1; }

            candidates.Sort((a, b) => a.dist.CompareTo(b.dist));
            bool superOpen = false;
            foreach (var entry in candidates)
                if (entry.index == 7) { superOpen = true; break; }

            int index = needsBig && superOpen && random.Roll() < 0.36 ? 7 : candidates[0].index;
            if (index != 7 && candidates.Count > 1 && random.Roll() < 0.16) index = candidates[1].index;
            return index;
        }

        private static int ClampIndex(int spotIndex) => ((spotIndex % 8) + 8) % 8;

        private static double Distance(CourtPoint a, CourtPoint b)
        {
            double dx = a.x - b.x, dz = a.z - b.z;
            return Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
