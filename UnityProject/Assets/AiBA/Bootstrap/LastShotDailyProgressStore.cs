using System;
using System.Globalization;
using AiBA.Gameplay;
using UnityEngine;

namespace AiBA.Runtime
{
    public interface ILastShotDailyPreferenceStore
    {
        string GetString(string key, string defaultValue);
        void SetString(string key, string value);
        void Save();
    }

    public sealed class PlayerPrefsLastShotDailyPreferenceStore : ILastShotDailyPreferenceStore
    {
        public string GetString(string key, string defaultValue) => PlayerPrefs.GetString(key, defaultValue);
        public void SetString(string key, string value) => PlayerPrefs.SetString(key, value);
        public void Save() => PlayerPrefs.Save();
    }

    /// <summary>
    /// Persists the one-attempt-per-UTC-day Last Shot record locally. Attempt consumption is saved
    /// before gameplay starts so relaunching the app cannot grant a second official attempt.
    /// Practice remains outside this store and never changes the official record.
    /// </summary>
    public sealed class LastShotDailyProgressStore
    {
        public const string PreferenceKey = "aiba.lastshot.daily.v1";
        private const string EmptyRecord = "1||||0||0|0|0";
        private readonly ILastShotDailyPreferenceStore preferences;

        public LastShotDailyProgressStore(ILastShotDailyPreferenceStore preferenceStore = null)
        {
            preferences = preferenceStore ?? new PlayerPrefsLastShotDailyPreferenceStore();
        }

        public LastShotDailyState Load()
        {
            var value = preferences.GetString(PreferenceKey, EmptyRecord);
            if (!TryDecode(value, out var state)) return new LastShotDailyState();
            return state;
        }

        public bool TryBeginOfficialAttempt(DateTime utcNow, out LastShotDailyState state)
        {
            var dateKey = DateKey(utcNow);
            var before = Load();
            var settled = LastShotRules.SettleAbandonedAttempt(before);
            bool canStart = LastShotRules.CanStartOfficialAttempt(settled, dateKey);
            state = LastShotRules.BeginOfficialAttempt(before, dateKey);
            if (canStart || before.Pending != state.Pending || before.LastResult != state.LastResult)
                Save(state);
            return canStart;
        }

        public LastShotDailyState RecordOfficialResult(DateTime utcNow, bool madeAndWon)
        {
            var dateKey = DateKey(utcNow);
            var previousDateKey = DateKey(utcNow.AddDays(-1));
            var current = Load();
            if (!current.Pending || current.LastDate != dateKey) return current;
            var next = LastShotRules.RecordOfficialResult(current, dateKey, previousDateKey, madeAndWon);
            Save(next);
            return next;
        }

        public LastShotDailyState SettleAbandonedAttempt()
        {
            var next = LastShotRules.SettleAbandonedAttempt(Load());
            Save(next);
            return next;
        }

        public static string DateKey(DateTime utcNow)
        {
            var date = utcNow.Kind == DateTimeKind.Utc ? utcNow : utcNow.ToUniversalTime();
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        private void Save(LastShotDailyState state)
        {
            preferences.SetString(PreferenceKey, Encode(state));
            preferences.Save();
        }

        private static string Encode(LastShotDailyState state) => string.Join("|",
            "1", state.LastDate, state.Pending ? "1" : "0", state.LastResult,
            state.Streak.ToString(CultureInfo.InvariantCulture), state.StreakDate,
            state.BestStreak.ToString(CultureInfo.InvariantCulture),
            state.TotalWins.ToString(CultureInfo.InvariantCulture),
            state.TotalPlayed.ToString(CultureInfo.InvariantCulture));

        private static bool TryDecode(string value, out LastShotDailyState state)
        {
            state = new LastShotDailyState();
            if (string.IsNullOrEmpty(value)) return false;
            var fields = value.Split('|');
            if (fields.Length != 9 || fields[0] != "1" || (fields[2] != "0" && fields[2] != "1")) return false;
            if (!ValidDateKey(fields[1]) || !ValidDateKey(fields[5])) return false;
            if (fields[3] != "" && fields[3] != "made" && fields[3] != "miss" && fields[3] != "abandon") return false;
            if (!TryNonNegativeInt(fields[4], out var streak) ||
                !TryNonNegativeInt(fields[6], out var bestStreak) ||
                !TryNonNegativeInt(fields[7], out var wins) ||
                !TryNonNegativeInt(fields[8], out var played)) return false;

            state = new LastShotDailyState(fields[1], fields[2] == "1", fields[3], streak,
                fields[5], bestStreak, wins, played);
            return true;
        }

        private static bool ValidDateKey(string value)
        {
            if (string.IsNullOrEmpty(value)) return true;
            return DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out _);
        }

        private static bool TryNonNegativeInt(string value, out int result) =>
            int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out result) && result >= 0;
    }
}
