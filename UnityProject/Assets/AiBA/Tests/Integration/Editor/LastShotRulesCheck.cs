using System;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Presentation;
using UnityEngine;

namespace AiBA.Tests.Integration
{
    /// <summary>Headless editor check for the Last Shot rules port; no scene or device is required.</summary>
    public static class LastShotRulesCheck
    {
        public static void RunAvatarBinding()
        {
            foreach (var id in new[] { "star30", "nvidia23" })
            {
                var prefab = Resources.Load<GameObject>("AiBA/Avatars/" + id);
                Require(prefab != null, id + " avatar prefab exists");
                var model = UnityEngine.Object.Instantiate(prefab);
                try
                {
                    var run = MotionPackLibrary.BindRunCycle(model.transform);
                    Require(run != null, id + " binds all run bones");
                    var bones = model.GetComponentsInChildren<Transform>(true);
                    var hips = FindBone(bones, "Hips");
                    var head = FindBone(bones, "Head");
                    var leftFoot = FindBone(bones, "LeftFoot");
                    var rightFoot = FindBone(bones, "RightFoot");
                    model.transform.rotation = Quaternion.Euler(0, 120, 0);

                    for (int i = 0; i < 96; i++)
                    {
                        run(i * 0.04f);
                        Require(head.position.y > hips.position.y + 0.18f &&
                            Mathf.Max(leftFoot.position.y, rightFoot.position.y) < hips.position.y + 0.025f,
                            id + " remains upright with both feet below the hips, sample " + i);
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(model); }
            }
            Debug.Log("[AiBA][MODE-06] PASS run binding for star30 and nvidia23");
        }

        private static Transform FindBone(Transform[] bones, string suffix)
        {
            var bone = Array.Find(bones, item => item.name.EndsWith(suffix, StringComparison.Ordinal));
            Require(bone != null, "avatar has " + suffix);
            return bone;
        }

        public static void Run()
        {
            const string today = "2026-12-04";
            const string yesterday = "2026-12-03";

            VerifyWebPathSampling();
            VerifyActorSpacing();
            VerifyDefenderTracking();
            VerifyOnBallCloseout();
            VerifyContest();

            var dailyToday = LastShotRules.DailyScenarioForUtcDate(today);
            var dailyTomorrow = LastShotRules.DailyScenarioForUtcDate("2026-12-05");
            var dailyFourDaysLater = LastShotRules.DailyScenarioForUtcDate("2026-12-08");
            Require(((int)dailyTomorrow - (int)dailyToday + 4) % 4 == 1 &&
                dailyFourDaysLater == dailyToday, "daily stories rotate globally in UTC order");
            var rotationDate = DateTime.ParseExact(today, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal);
            Require(LastShotSession.GetDailyChallenge(rotationDate).ChallengeId == LastShotSession.AllChallenges[(int)dailyToday].ChallengeId,
                "session and rule-kernel UTC rotation stay aligned");
            Require(LastShotSession.CornerBuried.ScoreHome == 104 && LastShotSession.CornerBuried.ScoreAway == 104 &&
                Math.Abs(LastShotSession.CornerBuried.GameClockSeconds - 5.4) < 0.001 &&
                LastShotSession.CornerBuried.Actors.Length == 9, "Corner Buried matches web score, clock and 5v5 cast");
            foreach (var challenge in LastShotSession.AllChallenges)
                Require(challenge.Actors.Length == 9, challenge.ChallengeId + " has a complete 5v5 actor cast");
            Require(Math.Abs(LastShotSession.TMac35s.ShotOrigin.x - 1.1) < 0.001 &&
                Math.Abs(LastShotSession.TMac35s.ShotOrigin.z + 0.475) < 0.001,
                "T-Mac first shot uses the web custom origin");
            Require(Math.Abs(LastShotTmacCampaign.Stages[1].ShotOrigin.x + 4.9) < 0.001 &&
                Math.Abs(LastShotTmacCampaign.Stages[3].ShotOrigin.x - 5.5) < 0.001,
                "T-Mac later stages use their distinct web shot origins");

            var offBall = new LastShotSession(LastShotSession.OffBall12s);
            offBall.Start();
            offBall.Advance(LastShotSession.OffBall12s.PassAtSeconds + 0.1);
            Require(offBall.Phase == LastShotPhase.LivePlay,
                "off-ball play waits for a body-controlled pass request instead of auto-catching at a timer");
            Require(offBall.ReceiveOffBallPass(intercepted: false) && offBall.Phase == LastShotPhase.PassInFlight,
                "open off-ball pass travels before the catch-and-shoot phase");
            offBall.Advance(0.5);
            Require(offBall.Phase == LastShotPhase.CatchAndShoot,
                "catch-and-shoot control opens when the visible pass reaches the player");
            var stolenPass = new LastShotSession(LastShotSession.OffBall12s);
            stolenPass.Start();
            stolenPass.Advance(1.0);
            Require(stolenPass.ReceiveOffBallPass(intercepted: true) && stolenPass.PassWasIntercepted &&
                stolenPass.Phase == LastShotPhase.MissedShot && stolenPass.Result.Kind == LastShotResultKind.Intercepted,
                "defender reaching the pass lane ends the off-ball possession");
            var idleOffBall = new LastShotSession(LastShotSession.OffBall12s);
            idleOffBall.Start();
            idleOffBall.Advance(12.1);
            Require(idleOffBall.Phase == LastShotPhase.BuzzerExpired,
                "off-ball challenge ends at the buzzer when no pass is requested");

            var record = new LastShotDailyState(streak: 5, streakDate: yesterday,
                bestStreak: 5, totalWins: 8, totalPlayed: 10);
            Require(LastShotRules.CanStartOfficialAttempt(record, today), "daily attempt available");
            var started = LastShotRules.BeginOfficialAttempt(record, today);
            Require(started.Pending && started.LastDate == today && started.TotalPlayed == 11,
                "attempt consumed at start");
            Require(!LastShotRules.CanStartOfficialAttempt(started, today), "refresh cannot retry");
            var reopened = LastShotRules.BeginOfficialAttempt(started, today);
            Require(!reopened.Pending && reopened.LastResult == "abandon" && reopened.TotalPlayed == 11,
                "reopening a pending run settles it without granting a retry");
            var practice = LastShotRules.BeginPractice(started);
            Require(practice.Pending == started.Pending && practice.TotalPlayed == started.TotalPlayed,
                "practice does not change official record");

            var abandoned = LastShotRules.SettleAbandonedAttempt(started);
            Require(!abandoned.Pending && abandoned.LastResult == "abandon" && abandoned.Streak == 0 &&
                abandoned.TotalPlayed == started.TotalPlayed, "abandoned run settles and consumes attempt");

            var made = LastShotRules.RecordOfficialResult(started, today, yesterday, true);
            Require(!made.Pending && made.LastResult == "made" && made.Streak == 6 &&
                made.BestStreak == 6 && made.TotalWins == 9, "win extends yesterday streak");
            var duplicate = LastShotRules.RecordOfficialResult(made, today, yesterday, false);
            Require(duplicate.LastResult == "made" && duplicate.Streak == 6 && duplicate.TotalWins == 9,
                "duplicate settlement is idempotent");
            var miss = LastShotRules.RecordOfficialResult(started, today, yesterday, false);
            Require(miss.LastResult == "miss" && miss.Streak == 0 && miss.StreakDate == "",
                "miss breaks streak");

            var tribute = LastShotRules.Resolve(85, 86, true, false, false, 0);
            Require(tribute.PointsToWin == 2 && tribute.Points == 3 && tribute.Won,
                "one-point deficit is won by a made three");
            var gameSevenTie = LastShotRules.Resolve(98, 100, false, true, false, 2);
            Require(gameSevenTie.PointsToWin == 3 && gameSevenTie.Points == 2 && gameSevenTie.IsOvertime,
                "two made free throws tie Game Seven and force overtime");
            var corner = LastShotRules.Resolve(104, 104, false, true, false, 1);
            Require(corner.PointsToWin == 1 && corner.Won, "one free throw wins tied Corner Buried");
            var andOne = LastShotRules.Resolve(98, 100, true, true, true, 1);
            Require(andOne.Points == 4 && andOne.Won, "and-one awards three plus made free throws");
            var intercepted = LastShotRules.Resolve(85, 86, false, false, false, 0, intercepted: true);
            Require(intercepted.Points == 0 && intercepted.Kind == LastShotResultKind.Intercepted,
                "interception prevents a score");
            var timeout = LastShotRules.Resolve(85, 86, false, false, false, 0, timedOutBeforeRelease: true);
            Require(timeout.Points == 0 && timeout.Kind == LastShotResultKind.Timeout,
                "timeout before release prevents a score");
            var threePointTie = LastShotRules.Resolve(85, 88, true, false, false, 0);
            Require(threePointTie.Points == 3 && threePointTie.IsOvertime,
                "a made three that exactly ties the game is reported as overtime");

            VerifyShootingFoulFlow();

            var overtimeConfig = new LastShotChallengeConfig("test-overtime", "OVERTIME", "", 85, 88,
                6.0, 0.0, 2, LastShotSession.GameSeven.Actors);
            var overtimeSession = new LastShotSession(overtimeConfig);
            overtimeSession.Start();
            overtimeSession.Advance(0.01);
            Require(overtimeSession.Phase == LastShotPhase.CatchAndShoot && overtimeSession.BeginCharge(),
                "overtime scenario opens at the authored pass point");
            overtimeSession.Advance(0.78);
            Require(overtimeSession.ReleaseShot(), "overtime scenario releases its shot");
            overtimeSession.Advance(overtimeSession.ShotFlight.Duration + 0.02);
            Require(overtimeSession.Phase == LastShotPhase.Overtime &&
                overtimeSession.Result.Kind == LastShotResultKind.Overtime && overtimeSession.HomeScore == 88,
                "physical three-point tie settles to the dedicated overtime result");

            VerifyTmacCampaign();
            LastShotDailyProgressStoreCheck.Run();

            Debug.Log("[AiBA][MODE-06] PASS UTC rotation, persistent daily gate, campaign stages, streak idempotence, win/overtime and possession outcomes");
        }

        private static void VerifyWebPathSampling()
        {
            int pathSegments = 0;
            foreach (var challenge in LastShotSession.AllChallenges)
            {
                foreach (var actor in challenge.Actors)
                {
                    Require(actor.Path != null && actor.Path.Length > 0,
                        challenge.ChallengeId + "/" + actor.Id + " has authored path points");
                    for (int i = 0; i < actor.Path.Length; i++)
                    {
                        var point = actor.SamplePosition(actor.Path[i].Time);
                        Require(Math.Abs(point.x - actor.Path[i].X) < 1e-8 &&
                            Math.Abs(point.z - actor.Path[i].Z) < 1e-8,
                            challenge.ChallengeId + "/" + actor.Id + " preserves waypoint " + i);
                    }

                    for (int i = 0; i < actor.Path.Length - 1; i++)
                    {
                        var a = actor.Path[i];
                        var b = actor.Path[i + 1];
                        double quarter = a.Time + (b.Time - a.Time) * 0.25;
                        const double smoothQuarter = 0.15625; // k*k*(3 - 2*k), k=.25
                        var sample = actor.SamplePosition(quarter);
                        var expectedX = a.X + (b.X - a.X) * smoothQuarter;
                        var expectedZ = a.Z + (b.Z - a.Z) * smoothQuarter;
                        Require(Math.Abs(sample.x - expectedX) < 1e-8 &&
                            Math.Abs(sample.z - expectedZ) < 1e-8,
                            challenge.ChallengeId + "/" + actor.Id + " matches web smoothstep on segment " + i);

                        double halfTime = a.Time + (b.Time - a.Time) * 0.5;
                        var middle = actor.SamplePosition(halfTime);
                        Require(Math.Abs(middle.x - (a.X + b.X) * 0.5) < 1e-8 &&
                            Math.Abs(middle.z - (a.Z + b.Z) * 0.5) < 1e-8,
                            challenge.ChallengeId + "/" + actor.Id + " stays bounded at segment midpoint " + i);
                        pathSegments++;
                    }
                }
            }
            Require(pathSegments > 100, "all five Last Shot choreographies exercise dense route sampling");
            Debug.Log("[AiBA][MODE-06] PASS web smoothstep path parity across " + pathSegments + " actor segments");
        }

        private static void VerifyActorSpacing()
        {
            var coincidentActors = new[]
            {
                new LastShotActorTrack("ally0", "handler", true, 1.0, new[] { new LastShotWaypoint(0, 0, 0) }),
                new LastShotActorTrack("foe0", "onBall", false, 1.0, new[] { new LastShotWaypoint(0, 0, 0) })
            };
            var coincident = new System.Collections.Generic.Dictionary<string, CourtPoint>
            {
                ["ally0"] = new CourtPoint { x = 0, z = 0 },
                ["foe0"] = new CourtPoint { x = 0, z = 0 }
            };
            LastShotActorSpacing.Separate(coincidentActors, coincident, new CourtPoint { x = 20, z = 20 });
            double split = HorizontalDistance(coincident["ally0"], coincident["foe0"]);
            Require(Math.Abs(split - LastShotActorSpacing.MinimumActorGapMeters) < 1e-8,
                "exactly overlapping actors separate to the web minimum gap");

            var overlappingPlayer = new System.Collections.Generic.Dictionary<string, CourtPoint>
            {
                ["ally0"] = new CourtPoint { x = 0, z = 0 },
                ["foe0"] = new CourtPoint { x = 12, z = 12 }
            };
            LastShotActorSpacing.Separate(coincidentActors, overlappingPlayer, new CourtPoint { x = 0, z = 0 });
            Require(HorizontalDistance(overlappingPlayer["ally0"], new CourtPoint { x = 0, z = 0 }) >=
                LastShotActorSpacing.MinimumPlayerGapMeters - 1e-8,
                "an actor exactly on the player is moved to the web minimum gap");

            var sampled = new System.Collections.Generic.Dictionary<string, CourtPoint>();
            int frames = 0;
            double worstActorGap = double.PositiveInfinity;
            foreach (var challenge in LastShotSession.AllChallenges)
            {
                double end = challenge.GameClockSeconds;
                for (double time = 0.0; time <= end; time += 1.0 / 60.0)
                {
                    var session = new LastShotSession(challenge);
                    session.SampleAllActorsAt(time, sampled);
                    var player = new CourtPoint { x = challenge.ShotOrigin.x, z = challenge.ShotOrigin.z };
                    LastShotActorSpacing.Separate(challenge.Actors, sampled, player);
                    for (int i = 0; i < challenge.Actors.Length; i++)
                    {
                        var a = sampled[challenge.Actors[i].Id];
                        Require(HorizontalDistance(a, player) >= LastShotActorSpacing.MinimumPlayerGapMeters - 1e-7,
                            challenge.ChallengeId + " actor stays clear of the player at 60 Hz frame " + frames);
                        for (int j = i + 1; j < challenge.Actors.Length; j++)
                        {
                            var b = sampled[challenge.Actors[j].Id];
                            double gap = HorizontalDistance(a, b);
                            worstActorGap = Math.Min(worstActorGap, gap);
                            Require(gap >= 0.68 - 1e-7,
                                challenge.ChallengeId + " prevents body overlap at 60 Hz frame " + frames);
                        }
                    }
                    frames++;
                }
            }
            Debug.Log("[AiBA][MODE-06] PASS web actor spacing at " + frames +
                " frames; minimum actor center gap " + worstActorGap.ToString("F3") + "m");
        }

        private static double HorizontalDistance(CourtPoint a, CourtPoint b)
        {
            double dx = a.x - b.x;
            double dz = a.z - b.z;
            return Math.Sqrt(dx * dx + dz * dz);
        }

        private static void VerifyDefenderTracking()
        {
            int assigned = 0;
            foreach (var challenge in LastShotSession.AllChallenges)
            {
                foreach (var defender in challenge.Actors)
                {
                    if (defender.IsAlly) continue;
                    if (defender.Id == "foe2")
                    {
                        Require(defender.IsHelpDefender && string.IsNullOrEmpty(defender.MarksActorId),
                            challenge.ChallengeId + " preserves authored help-defense choreography");
                        continue;
                    }
                    if (defender.Id == "foe0") continue; // Ball defender is a separate live-play behavior.
                    Require(!string.IsNullOrEmpty(defender.MarksActorId) && defender.MarkGapMeters > 0,
                        challenge.ChallengeId + " declares an off-ball marking assignment for " + defender.Id);
                    assigned++;
                }
            }
            Require(assigned == LastShotSession.AllChallenges.Length * 3,
                "all 5v5 challenges declare three marked defenders");
            Require(Array.Find(LastShotSession.TMac35s.Actors, actor => actor.Id == "foe1").MarksActorId == "ally1" &&
                Array.Find(LastShotSession.TMac35s.Actors, actor => actor.Id == "foe3").MarksActorId == "ally2",
                "T-Mac assignments match the web challenge's shooter and screener matchups");

            var motionDefender = new LastShotActorTrack("foe1", "onHandler", false, 1.0,
                new[] { new LastShotWaypoint(0, 0, -1.15) }, marksActorId: "ally0");
            var marked = new LastShotActorTrack("ally0", "handler", true, 1.0,
                new[] { new LastShotWaypoint(0, 0, 0), new LastShotWaypoint(1, 8, 0) });
            var motion = new LastShotDefenderMotion();
            var hoop = new CourtPoint { x = 0, z = -10 };
            CourtPoint previous = LastShotDefensiveTracking.Update(motionDefender, marked, 0, 0, hoop, motion);
            double previousSpeed = 0;
            for (int frame = 1; frame <= 120; frame++)
            {
                double time = frame / 60.0;
                CourtPoint next = LastShotDefensiveTracking.Update(motionDefender, marked, time, 1.0 / 60.0, hoop, motion);
                double speed = HorizontalDistance(next, previous) * 60.0;
                if (frame <= 13)
                    Require(speed < 1e-8,
                        "off-ball defender holds the initial matchup throughout the 0.22 second reaction delay");
                Require(speed <= LastShotDefensiveTracking.MaximumMarkSpeedMetersPerSecond + 1e-6,
                    "delayed off-ball defender respects web maximum marking speed at frame " + frame);
                Require(Math.Abs(speed - previousSpeed) <= LastShotDefensiveTracking.AccelerationMetersPerSecondSquared / 60.0 + 1e-5,
                    "delayed off-ball defender respects web acceleration at frame " + frame);
                previous = next;
                previousSpeed = speed;
            }
            Require(previous.x > 0.5,
                "off-ball defender follows the marked teammate after a visible reaction delay");
            Debug.Log("[AiBA][MODE-06] PASS web defensive assignments and delayed marking speed/acceleration");
        }

        private static void VerifyContest()
        {
            var jump = new LastShotContestReaction(1.0, 1.25, 0, 0);
            var hands = new LastShotContestReaction(1.0, 3.1, 0, 0);
            Require(jump.ArmLift(1.07) == 0 && jump.Rise(1.30) > .999 && jump.JumpHeight(1.30) > .3 &&
                jump.JumpHeight(2.04) == 0, "contest responds after delay, peaks and lands");
            Require(hands.ArmLift(1.3) > 0 && hands.JumpHeight(1.3) == 0 &&
                LastShotContest.Strength(1.91, 1) == 0 &&
                LastShotContest.Strength(1.25, hands.Rise(1.3)) < .72,
                "out of range is safe and grounded hands cannot block");

            var config = LastShotSession.GameSeven;
            var blocked = new LastShotSession(config);
            blocked.Start();
            blocked.Advance(config.PassAtSeconds + .001);
            Require(blocked.BeginCharge(), "blocked shot can charge after the catch");
            blocked.Advance(.78);
            Require(blocked.ReleaseShot(contestStrength: 1, contestRoll: .2) &&
                blocked.ContestResult == LastShotContestResult.Blocked && !blocked.ShotFlight.Made,
                "a physical block replaces the trajectory and cannot score");
            blocked.Advance(blocked.ShotFlight.Duration + .1);
            Require(!blocked.FieldGoalMade && blocked.HomeScore == config.ScoreHome, "blocked shot settles without points");

            uint foulSeed = 1;
            while (new ShotRandom(foulSeed).Roll() >= .33) foulSeed++;
            var fouled = new LastShotSession(config, foulSeed: foulSeed);
            fouled.Start();
            fouled.Advance(config.PassAtSeconds + .001);
            Require(fouled.BeginCharge(), "fouled shot can charge after the catch");
            fouled.Advance(.78);
            Require(fouled.ReleaseShot(1.25, 1, .2) && fouled.ShootingFoul &&
                fouled.ContestResult == LastShotContestResult.None, "shooting foul takes precedence over a block");
            Debug.Log("[AiBA][MODE-06] PASS contest reaction, clean block trajectory, no score and foul priority");
        }

        private static void VerifyOnBallCloseout()
        {
            Require(!LastShotDefensiveTracking.ReactionComplete(5.219, 5.0,
                    LastShotDefensiveTracking.ReactionDelaySeconds) &&
                LastShotDefensiveTracking.ReactionComplete(5.22, 5.0,
                    LastShotDefensiveTracking.ReactionDelaySeconds),
                "on-ball defender waits exactly the web 0.22 second reaction window");

            var trail = new LastShotPositionTrail();
            var fallback = new CourtPoint { x = 9, z = 9 };
            trail.Record(0, new CourtPoint { x = 0, z = 0 });
            trail.Record(1, new CourtPoint { x = 4, z = 2 });
            var delayed = trail.SampleAt(0.25, fallback);
            Require(Math.Abs(delayed.x - 1.0) < 1e-8 && Math.Abs(delayed.z - 0.5) < 1e-8,
                "player position trail interpolates the web reaction-time sample");

            var defender = new LastShotActorTrack("foe0", "onBall", false, 1.0,
                new[] { new LastShotWaypoint(0, -3, 4) });
            var motion = new LastShotDefenderMotion();
            var start = defender.SamplePosition(0);
            LastShotDefensiveTracking.Hold(defender, start, motion);
            var player = new CourtPoint { x = 4, z = 0 };
            var hoop = new CourtPoint { x = 0, z = -10 };
            double dxHoop = hoop.x - player.x, dzHoop = hoop.z - player.z;
            double hoopDistance = Math.Sqrt(dxHoop * dxHoop + dzHoop * dzHoop);
            var contestTarget = new CourtPoint
            {
                x = player.x + dxHoop / hoopDistance * 1.6,
                z = player.z + dzHoop / hoopDistance * 1.6
            };
            CourtPoint previous = start;
            double previousSpeed = 0;
            CourtPoint current = start;
            for (int frame = 1; frame <= 180; frame++)
            {
                current = LastShotDefensiveTracking.UpdateTowardMark(defender, start, player,
                    1.0 / 60.0, hoop, motion, 1.6, 4.6, 7.5 * 1.35);
                double speed = HorizontalDistance(current, previous) * 60.0;
                Require(speed <= 4.6 + 1e-6,
                    "on-ball closeout respects the web 4.6m/s speed cap at frame " + frame);
                Require(Math.Abs(speed - previousSpeed) <= 7.5 * 1.35 / 60.0 + 1e-5,
                    "on-ball closeout respects the web acceleration cap at frame " + frame);
                previous = current;
                previousSpeed = speed;
            }
            Require(HorizontalDistance(current, contestTarget) < 0.25,
                "on-ball defender settles on the shooter-to-hoop contest line");

            var route = LastShotDefensiveTracking.UpdateTowardPoint(defender, current, start,
                1.0 / 60.0, motion, 2.6, 10.0);
            Require(HorizontalDistance(route, current) <= 2.6 / 60.0 + 1e-6,
                "post-shot defender returns toward the authored route without teleporting");
            Debug.Log("[AiBA][MODE-06] PASS on-ball reaction, closeout line, speed limits and route recovery");
        }

        private static void VerifyShootingFoulFlow()
        {
            var session = new LastShotSession(LastShotSession.GameSeven, foulSeed: 7);
            session.Start();
            session.Advance(LastShotSession.GameSeven.PassAtSeconds + 0.01);
            Require(session.BeginCharge(), "close-out shot can be charged");
            session.Advance(0.78);
            Require(session.ReleaseShot(closestDefenderDistance: 1.0), "close-out shot releases");
            bool fieldGoalMade = session.FieldGoalMade;
            session.Advance(session.ShotFlight.Duration + 0.02);
            Require(session.ShootingFoul && session.Phase == LastShotPhase.FoulCall &&
                session.FreeThrowsRemaining == (fieldGoalMade ? 1 : 3),
                "close defender triggers one-and-one after a make or three free throws after a miss");

            double stoppedClock = session.RemainingClockSeconds;
            session.Advance(session.FoulAndOne ? 2.8 : 4.2);
            session.Advance(1.15);
            while (session.FreeThrowsRemaining > 0)
            {
                Require(session.Phase == LastShotPhase.FreeThrowReady && session.BeginCharge(),
                    "each awarded free throw waits for player input");
                session.Advance(0.78);
                Require(session.ReleaseShot(), "free throw launches a live ball flight");
                session.Advance(session.ShotFlight.Duration + 0.02);
                session.Advance(session.FreeThrowsRemaining > 0 ? 1.15 : 1.65);
            }

            int possessionPoints = (session.FoulAndOne ? 3 : 0) + session.FreeThrowsMade;
            Require(session.FreeThrowsTaken == (fieldGoalMade ? 1 : 3) &&
                session.HomeScore == session.Config.ScoreHome + possessionPoints &&
                session.Result.Points == possessionPoints &&
                session.RemainingClockSeconds == stoppedClock &&
                (session.Phase == LastShotPhase.GameWinner || session.Phase == LastShotPhase.MissedShot ||
                 session.Phase == LastShotPhase.Overtime),
                "free throws stop the game clock and settle the possession exactly once");

            var missedShot = new LastShotSession(LastShotSession.GameSeven, foulSeed: 7);
            missedShot.Start();
            missedShot.Advance(LastShotSession.GameSeven.PassAtSeconds + 0.01);
            Require(missedShot.BeginCharge(), "missed close-out shot charge starts");
            missedShot.Advance(0.1);
            Require(missedShot.ReleaseShot(closestDefenderDistance: 1.0), "missed close-out shot releases");
            missedShot.Advance(missedShot.ShotFlight.Duration + 0.02);
            Require(!missedShot.FieldGoalMade && missedShot.Phase == LastShotPhase.FoulCall &&
                missedShot.FreeThrowsRemaining == 3, "missed close-out shot awards three player free throws");
            missedShot.Advance(4.2);
            missedShot.Advance(1.15);
            for (int i = 0; i < 3; i++)
            {
                Require(missedShot.Phase == LastShotPhase.FreeThrowReady && missedShot.BeginCharge(),
                    "each missed-shot free throw can be taken separately");
                missedShot.Advance(0.1);
                Require(missedShot.ReleaseShot(), "missed free throw follows the real ball flight");
                missedShot.Advance(missedShot.ShotFlight.Duration + 0.02);
                missedShot.Advance(i < 2 ? 1.15 : 1.65);
            }
            Require(missedShot.FreeThrowsTaken == 3 && missedShot.FreeThrowsMade == 0 &&
                missedShot.HomeScore == missedShot.Config.ScoreHome && missedShot.Phase == LastShotPhase.MissedShot,
                "three missed free throws settle without adding points or stalling at the final attempt");

            var distantDefender = new LastShotSession(LastShotSession.GameSeven, foulSeed: 7);
            distantDefender.Start();
            distantDefender.Advance(LastShotSession.GameSeven.PassAtSeconds + 0.01);
            Require(distantDefender.BeginCharge(), "open shot charge starts");
            distantDefender.Advance(0.78);
            Require(distantDefender.ReleaseShot(closestDefenderDistance: 3.41) && !distantDefender.ShootingFoul,
                "a defender outside the 3.4m foul radius cannot trigger a shooting foul");

            var offBallNoFoul = new LastShotSession(LastShotSession.OffBall12s, foulSeed: 7);
            offBallNoFoul.Start();
            Require(offBallNoFoul.ReceiveOffBallPass(intercepted: false), "off-ball pass starts before foul check");
            offBallNoFoul.Advance(0.5);
            Require(offBallNoFoul.BeginCharge(), "off-ball catch opens charge input");
            offBallNoFoul.Advance(0.78);
            Require(offBallNoFoul.ReleaseShot(closestDefenderDistance: 0.0) && !offBallNoFoul.ShootingFoul,
                "the authored no-random-foul off-ball mode remains exempt");
        }

        private static void VerifyTmacCampaign()
        {
            var campaign = new LastShotTmacCampaign();
            campaign.Start();
            Require(campaign.HomeScore == 68 && campaign.AwayScore == 76 && campaign.StageIndex == 0,
                "T-Mac campaign starts at the frozen 68-76 score");
            double[] cutSeconds = { 2.2, 2.8, 2.6, 2.5 };
            for (int i = 0; i < cutSeconds.Length; i++)
            {
                var stage = campaign.CurrentStage;
                Require(campaign.Phase == TmacCampaignPhase.LivePlay && campaign.IsSelfDribbling == (i > 0) &&
                    !campaign.BeginCharge() && !campaign.ReleaseShot(), "T-Mac cuts before the shot window opens");
                var start = campaign.SamplePlayerPosition();
                Require(Math.Abs(start.x - stage.CutStart.x) < 0.001 && Math.Abs(start.z - stage.CutStart.z) < 0.001,
                    "T-Mac begins the cut at the authored start point");
                campaign.Advance(cutSeconds[i] * 0.5);
                var midpoint = campaign.SamplePlayerPosition();
                double dx = midpoint.x - (start.x + stage.ShotOrigin.x) * 0.5;
                double dz = midpoint.z - (start.z + stage.ShotOrigin.z) * 0.5;
                Require(Math.Abs(Math.Sqrt(dx * dx + dz * dz) - 0.32) < 0.001,
                    "T-Mac mid-cut follows the frozen Web route's 0.32m arc");
                campaign.Advance(cutSeconds[i] * 0.5 - 0.01);
                Require(!campaign.BeginCharge(), "T-Mac still cannot charge one hundredth before arrival");
                campaign.Advance(0.02);
                var arrival = campaign.SamplePlayerPosition();
                Require(campaign.Phase == TmacCampaignPhase.CatchAndShoot && !campaign.IsSelfDribbling &&
                    Math.Abs(arrival.x - stage.ShotOrigin.x) < 0.001 && Math.Abs(arrival.z - stage.ShotOrigin.z) < 0.001 &&
                    Math.Abs(campaign.ClockSeconds - (stage.ClockStart - cutSeconds[i] - 0.01)) < 0.001,
                    "arrival plants at the shot point, opens shot input and preserves the running clock");

                Require(campaign.BeginCharge(), "T-Mac stage starts charging");
                campaign.Advance(0.78);
                Require(campaign.ReleaseShot(contestStrength: i == 1 ? 1.0 : 0.0),
                    "T-Mac shot releases before the stage buzzer");
                campaign.Advance(campaign.ShotFlight.Duration + 0.02);
                if (i == 1)
                {
                    var clockAtFoul = campaign.ClockSeconds;
                    Require(campaign.Phase == TmacCampaignPhase.FoulCall && campaign.HomeScore == 74,
                        "T-Mac scripted and-one first credits the three-point field goal");
                    campaign.Advance(2.8);
                    campaign.Advance(1.15);
                    Require(campaign.Phase == TmacCampaignPhase.FreeThrowReady && campaign.ClockSeconds == clockAtFoul,
                        "T-Mac foul call leads to a clock-stopped, player-controlled bonus free throw");
                    Require(campaign.BeginCharge(), "T-Mac bonus free throw accepts the normal charge input");
                    campaign.Advance(0.78);
                    Require(campaign.ReleaseShot(contestStrength: 1) && campaign.ContestResult == LastShotContestResult.None,
                        "T-Mac bonus free throw ignores contested-shot defense");
                    campaign.Advance(campaign.ShotFlight.Duration + 0.02);
                    Require(campaign.FreeThrowsMade == 1 && campaign.HomeScore == 75,
                        "T-Mac made bonus free throw adds exactly one point");
                }
                if (i < 3)
                {
                    Require(campaign.Phase == TmacCampaignPhase.Interlude, "made shot enters its scripted interlude");
                    campaign.Advance(LastShotTmacCampaign.Stages[i].InterludeSeconds);
                    Require(campaign.StageIndex == i + 1 &&
                        Math.Abs(campaign.ClockSeconds - LastShotTmacCampaign.Stages[i].ClockAfterInterlude) < 0.001,
                        "interlude advances to the next shot stage at the authored game clock");
                }
            }
            Require(campaign.Phase == TmacCampaignPhase.Won && campaign.HomeScore == 81 && campaign.AwayScore == 80 &&
                campaign.TotalHomePoints == 13, "T-Mac completes 3+4+3+3 points and wins 81-80");

            var missed = new LastShotTmacCampaign();
            missed.Start();
            missed.Advance(2.2);
            Require(missed.BeginCharge(), "miss path charge starts");
            missed.Advance(0.1);
            Require(missed.ReleaseShot(), "miss path shot releases");
            missed.Advance(missed.ShotFlight.Duration + 0.02);
            Require(missed.Phase == TmacCampaignPhase.Missed && missed.HomeScore == 68,
                "a missed T-Mac attempt ends the story without granting points");

            var missedBonus = new LastShotTmacCampaign();
            missedBonus.Start();
            missedBonus.Advance(2.2);
            ShootTmac(missedBonus, 0.78);
            missedBonus.Advance(LastShotTmacCampaign.Stages[0].InterludeSeconds);
            missedBonus.Advance(2.8);
            ShootTmac(missedBonus, 0.78);
            missedBonus.Advance(2.8);
            missedBonus.Advance(1.15);
            ShootTmac(missedBonus, 0.1);
            Require(missedBonus.Phase == TmacCampaignPhase.Missed && missedBonus.StageIndex == 1 &&
                missedBonus.HomeScore == 74 && missedBonus.AwayScore == 78,
                "missing the required bonus free throw ends the chapter before opponent scoring");
        }

        private static void ShootTmac(LastShotTmacCampaign campaign, double chargeSeconds)
        {
            Require(campaign.BeginCharge(), "T-Mac accepts charge");
            campaign.Advance(chargeSeconds);
            Require(campaign.ReleaseShot(), "T-Mac accepts release");
            campaign.Advance(campaign.ShotFlight.Duration + 0.02);
        }

        private static void Require(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("[AiBA][MODE-06] " + name);
        }
    }
}
