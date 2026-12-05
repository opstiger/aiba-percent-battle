using System;
using AiBA.Runtime;

namespace AiBA.Tests.Integration
{
    /// <summary>Storage restart/idempotence check using an in-memory preference adapter.</summary>
    public static class LastShotDailyProgressStoreCheck
    {
        public static void Run()
        {
            var prefs = new MemoryPreferences();
            var today = new DateTime(2026, 12, 5, 0, 30, 0, DateTimeKind.Utc);
            var store = new LastShotDailyProgressStore(prefs);
            Require(store.TryBeginOfficialAttempt(today, out var opened) && opened.Pending && opened.TotalPlayed == 1,
                "first official attempt is consumed and saved before play");

            var relaunched = new LastShotDailyProgressStore(prefs);
            Require(!relaunched.TryBeginOfficialAttempt(today, out var reopened) && !reopened.Pending &&
                reopened.LastResult == "abandon" && reopened.TotalPlayed == 1,
                "relaunch settles the unfinished attempt and cannot retry that UTC day");

            Require(relaunched.TryBeginOfficialAttempt(today.AddDays(1), out var nextDay) && nextDay.Pending &&
                nextDay.TotalPlayed == 2, "next UTC day opens the next official attempt");
            var win = relaunched.RecordOfficialResult(today.AddDays(1), true);
            Require(!win.Pending && win.LastResult == "made" && win.Streak == 1 && win.TotalWins == 1,
                "official win settles and persists streak and win totals");
            var duplicate = relaunched.RecordOfficialResult(today.AddDays(1), false);
            Require(duplicate.LastResult == "made" && duplicate.TotalWins == 1 && duplicate.Streak == 1,
                "repeated result submission is idempotent");

            var corrupted = new MemoryPreferences { Value = "not-a-record" };
            Require(new LastShotDailyProgressStore(corrupted).Load().TotalPlayed == 0,
                "corrupt local record falls back to a clean state");
            var untouched = relaunched.RecordOfficialResult(today.AddDays(2), true);
            Require(untouched.LastDate == win.LastDate && untouched.TotalWins == win.TotalWins,
                "a result cannot be recorded without a pending attempt for that UTC day");
            Require(LastShotDailyProgressStore.DateKey(new DateTime(2026, 12, 4, 16, 30, 0, DateTimeKind.Utc)) == "2026-12-04",
                "day boundary is keyed by UTC rather than device locale");
        }

        private static void Require(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("[AiBA][MODE-06-STORE] " + name);
        }

        private sealed class MemoryPreferences : ILastShotDailyPreferenceStore
        {
            public string Value;
            public int SaveCount;
            public string GetString(string key, string defaultValue) => Value ?? defaultValue;
            public void SetString(string key, string value) => Value = value;
            public void Save() => SaveCount++;
        }
    }
}
