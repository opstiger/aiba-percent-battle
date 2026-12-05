using System;
using System.Globalization;

namespace AiBA.Gameplay
{
    public enum LastShotResultKind
    {
        None,
        MadeAndWon,
        Overtime,
        Missed,
        Intercepted,
        Timeout
    }

    /// <summary>Order matches the frozen Web DAILY array in src/modes/last-shot/config.js.</summary>
    public enum LastShotDailyScenario
    {
        TheLastShot = 0,
        GameSeven = 1,
        CornerBuried = 2,
        Tmac35Seconds = 3
    }

    /// <summary>Local, deterministic daily-challenge record. Platform code owns persistence and UTC date keys.</summary>
    public readonly struct LastShotDailyState
    {
        public readonly string LastDate;
        public readonly bool Pending;
        public readonly string LastResult;
        public readonly int Streak;
        public readonly string StreakDate;
        public readonly int BestStreak;
        public readonly int TotalWins;
        public readonly int TotalPlayed;

        public LastShotDailyState(string lastDate = "", bool pending = false, string lastResult = "",
            int streak = 0, string streakDate = "", int bestStreak = 0, int totalWins = 0, int totalPlayed = 0)
        {
            LastDate = lastDate ?? "";
            Pending = pending;
            LastResult = lastResult ?? "";
            Streak = Math.Max(0, streak);
            StreakDate = streakDate ?? "";
            BestStreak = Math.Max(0, bestStreak);
            TotalWins = Math.Max(0, totalWins);
            TotalPlayed = Math.Max(0, totalPlayed);
        }
    }

    public readonly struct LastShotPossessionResult
    {
        public readonly int PointsToWin;
        public readonly int Points;
        public readonly LastShotResultKind Kind;

        internal LastShotPossessionResult(int pointsToWin, int points, LastShotResultKind kind)
        {
            PointsToWin = pointsToWin;
            Points = points;
            Kind = kind;
        }

        public bool Won => Kind == LastShotResultKind.MadeAndWon;
        public bool IsOvertime => Kind == LastShotResultKind.Overtime;
    }

    /// <summary>
    /// Last Shot rule kernel ported from src/modes/last-shot/index.js and sequence.js.
    /// It is intentionally free of Unity APIs; the scene/session owns choreography and shot execution.
    /// </summary>
    public static class LastShotRules
    {
        private const int ThreePointShot = 3;
        private const int DailyScenarioCount = 4;
        private static readonly DateTime UnixEpochUtc = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>Global daily rotation; local timezone and locale do not affect the selected story.</summary>
        public static LastShotDailyScenario DailyScenarioForUtcDate(string utcDateKey)
        {
            RequireDateKey(utcDateKey, nameof(utcDateKey));
            if (!DateTime.TryParseExact(utcDateKey, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date) ||
                date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) != utcDateKey)
                throw new ArgumentException("The daily challenge key must be a UTC YYYY-MM-DD date.", nameof(utcDateKey));

            var daysSinceEpoch = (int)(date - UnixEpochUtc).TotalDays;
            var index = ((daysSinceEpoch % DailyScenarioCount) + DailyScenarioCount) % DailyScenarioCount;
            return (LastShotDailyScenario)index;
        }

        public static bool CanStartOfficialAttempt(LastShotDailyState state, string utcDateKey)
        {
            RequireDateKey(utcDateKey, nameof(utcDateKey));
            return state.LastDate != utcDateKey;
        }

        /// <summary>Consuming the official attempt at start prevents refresh-based retries.</summary>
        public static LastShotDailyState BeginOfficialAttempt(LastShotDailyState state, string utcDateKey)
        {
            RequireDateKey(utcDateKey, nameof(utcDateKey));
            // Web openLastShot() settles any previous pending run before checking today's gate.
            var settled = SettleAbandonedAttempt(state);
            if (!CanStartOfficialAttempt(settled, utcDateKey)) return settled;
            return new LastShotDailyState(utcDateKey, true, "", settled.Streak, settled.StreakDate,
                settled.BestStreak, settled.TotalWins, settled.TotalPlayed + 1);
        }

        /// <summary>Practice has no effect on the official daily gate or player record.</summary>
        public static LastShotDailyState BeginPractice(LastShotDailyState state) => state;

        /// <summary>An unfinished pending run consumes the attempt and breaks the current streak.</summary>
        public static LastShotDailyState SettleAbandonedAttempt(LastShotDailyState state)
        {
            if (!state.Pending) return state;
            return new LastShotDailyState(state.LastDate, false, "abandon", 0, state.StreakDate,
                state.BestStreak, state.TotalWins, state.TotalPlayed);
        }

        /// <summary>
        /// Records one official result. Repeated settlement for the same UTC day is idempotent,
        /// matching the Web implementation; practice results must not call this method.
        /// </summary>
        public static LastShotDailyState RecordOfficialResult(LastShotDailyState state, string utcDateKey,
            string previousUtcDateKey, bool madeAndWon)
        {
            RequireDateKey(utcDateKey, nameof(utcDateKey));
            RequireDateKey(previousUtcDateKey, nameof(previousUtcDateKey));

            if (state.LastDate == utcDateKey && (state.LastResult == "made" || state.LastResult == "miss"))
                return new LastShotDailyState(state.LastDate, false, state.LastResult, state.Streak,
                    state.StreakDate, state.BestStreak, state.TotalWins, state.TotalPlayed);

            if (!madeAndWon)
                return new LastShotDailyState(state.LastDate, false, "miss", 0, "",
                    state.BestStreak, state.TotalWins, state.TotalPlayed);

            var streak = state.StreakDate == previousUtcDateKey ? state.Streak + 1 : 1;
            return new LastShotDailyState(state.LastDate, false, "made", streak, utcDateKey,
                Math.Max(state.BestStreak, streak), state.TotalWins + 1, state.TotalPlayed);
        }

        public static int PointsToWin(int scoreHome, int scoreAway)
        {
            var points = scoreAway - scoreHome + 1;
            if (points <= 0) throw new ArgumentOutOfRangeException(nameof(scoreAway), "Last Shot requires the home team to be tied or trailing.");
            return points;
        }

        /// <summary>All regular attempts in the current Last Shot stories are beyond the arc.</summary>
        public static int CalculatePossessionPoints(bool fieldGoalMade, bool shootingFoul,
            bool andOne, int madeFreeThrows)
        {
            if (madeFreeThrows < 0) throw new ArgumentOutOfRangeException(nameof(madeFreeThrows));
            if (!shootingFoul) return fieldGoalMade ? ThreePointShot : 0;
            return (andOne ? ThreePointShot : 0) + madeFreeThrows;
        }

        public static LastShotPossessionResult Resolve(int scoreHome, int scoreAway,
            bool fieldGoalMade, bool shootingFoul, bool andOne, int madeFreeThrows,
            bool intercepted = false, bool timedOutBeforeRelease = false)
        {
            var target = PointsToWin(scoreHome, scoreAway);
            var points = intercepted || timedOutBeforeRelease
                ? 0
                : CalculatePossessionPoints(fieldGoalMade, shootingFoul, andOne, madeFreeThrows);

            var kind = points >= target ? LastShotResultKind.MadeAndWon
                : points > 0 && points == target - 1 ? LastShotResultKind.Overtime
                : intercepted ? LastShotResultKind.Intercepted
                : timedOutBeforeRelease ? LastShotResultKind.Timeout
                : LastShotResultKind.Missed;
            return new LastShotPossessionResult(target, points, kind);
        }

        private static void RequireDateKey(string value, string name)
        {
            if (string.IsNullOrWhiteSpace(value)) throw new ArgumentException("A UTC YYYY-MM-DD date key is required.", name);
        }
    }
}
