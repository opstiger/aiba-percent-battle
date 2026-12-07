using AiBA.Bootstrap;
using AiBA.Gameplay;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>Frozen Web environments.js getEnvironmentProgress(), before venue-specific smoothing.</summary>
    public static class VenueRunProgress
    {
        private static readonly float[] ClassicSeconds = { 30, 35, 40, 40, 45, 30 };

        public static float Evaluate(RackRushSession session, VenuePresetKind venue, bool inMenu)
        {
            if (session == null || inMenu || session.Current.runId == 0) return 0;
            var snapshot = session.Current;
            bool timed = venue == VenuePresetKind.Rainforest || venue == VenuePresetKind.LunarCrater ||
                venue == VenuePresetKind.BeachSunset;
            if (session.Mode == GameModeKind.PercentBattle)
                return Mathf.Clamp01(Mathf.Max(snapshot.totalScore, session.OpponentScore) / 100f);
            if (session.Mode == GameModeKind.RackRushClassic || session.Mode == GameModeKind.RackRushSpeed100)
            {
                if (session.Mode == GameModeKind.RackRushSpeed100 && (timed || venue == VenuePresetKind.FlowerCourt))
                    return Mathf.Clamp01(snapshot.totalScore / 100f);
                int level = Mathf.Clamp(snapshot.level - 1, 0, ClassicSeconds.Length - 1);
                return Mathf.Clamp01((level + 1f - snapshot.remainingTicks / (60f * ClassicSeconds[level])) / ClassicSeconds.Length);
            }
            if (session.Mode == GameModeKind.ThreePointContest)
            {
                float score = Mathf.Clamp01(snapshot.totalScore / (timed ? 24f : 40f));
                return timed ? Mathf.Max(score, Mathf.Max(Mathf.Clamp01(session.Attempts / 27f),
                    Mathf.Clamp01(1f - snapshot.remainingTicks / (70f * 60f)))) : score;
            }
            return timed ? Mathf.Clamp01(snapshot.totalScore / 24f) : 0f;
        }
    }
}
