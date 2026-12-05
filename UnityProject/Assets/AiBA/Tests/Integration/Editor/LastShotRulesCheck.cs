using System;
using AiBA.Gameplay;
using UnityEngine;

namespace AiBA.Tests.Integration
{
    /// <summary>Headless editor check for the Last Shot rules port; no scene or device is required.</summary>
    public static class LastShotRulesCheck
    {
        public static void Run()
        {
            const string today = "2026-12-04";
            const string yesterday = "2026-12-03";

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

            VerifyTmacCampaign();
            LastShotDailyProgressStoreCheck.Run();

            Debug.Log("[AiBA][MODE-06] PASS UTC rotation, persistent daily gate, campaign stages, streak idempotence, win/overtime and possession outcomes");
        }

        private static void VerifyTmacCampaign()
        {
            var campaign = new LastShotTmacCampaign();
            campaign.Start();
            Require(campaign.HomeScore == 68 && campaign.AwayScore == 76 && campaign.StageIndex == 0,
                "T-Mac campaign starts at the frozen 68-76 score");
            for (int i = 0; i < 4; i++)
            {
                if (i == 0)
                {
                    campaign.Advance(2.2);
                    Require(campaign.Phase == TmacCampaignPhase.CatchAndShoot, "stage 1 pass opens the catch-and-shoot window");
                }
                else
                    Require(campaign.Phase == TmacCampaignPhase.CatchAndShoot, "self-dribble stages start with player shot control");

                Require(campaign.BeginCharge(), "T-Mac stage starts charging");
                campaign.Advance(0.78);
                Require(campaign.ReleaseShot(), "T-Mac shot releases before the stage buzzer");
                campaign.Advance(ThreePointSpots.FlightSecondsFor(campaign.ShotOrigin));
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
            missed.Advance(ThreePointSpots.FlightSecondsFor(missed.ShotOrigin));
            Require(missed.Phase == TmacCampaignPhase.Missed && missed.HomeScore == 68,
                "a missed T-Mac attempt ends the story without granting points");
        }

        private static void Require(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("[AiBA][MODE-06] " + name);
        }
    }
}
