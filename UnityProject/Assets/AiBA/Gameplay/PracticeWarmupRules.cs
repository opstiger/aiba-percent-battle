using System;

namespace AiBA.Gameplay
{
    /// <summary>
    /// Warmup flow rules for Free Practice, locked 1:1 to frozen web v2.49.16
    /// src/modes/practice.js (startPractice / endPractice / updatePractice).
    /// Pure rules: no engine references, no input, no audio, no UI. The Presentation
    /// controller polls the live session and feeds plain values into these
    /// predicates; the panel copy builders below are the single source for the
    /// warmup end panel (the controller resolves the matching practice.* keys
    /// from AiBALocalization first and falls back to the Chinese text here).
    /// </summary>
    public static class PracticeWarmupRules
    {
        /// <summary>Warmup is exactly 3 balls (practice.js: G.seq = [0,1,2].map(...)).</summary>
        public const int TotalBalls = 3;

        /// <summary>
        /// All 3 warmup balls come from rack 2 (practice.js: rack: 2), i.e. Top of Key.
        /// Unity's ClassicRackRush.Reset already defaults ActiveSpotIndex to 2 for every
        /// non-contest mode, so no spot change is needed on warmup entry.
        /// </summary>
        public const int WarmupSpotIndex = 2;

        /// <summary>Web end panel: made &gt;= 2 reads "hand feels good, get in the game".</summary>
        public const int GoodFeelThreshold = 2;

        /// <summary>
        /// Warmup balls are worth 1 point each, never money, never deep
        /// (practice.js: val: 1, money: false, deep: null). Matches
        /// ClassicRackRush FreePractice scoring (1 point per make, never money).
        /// </summary>
        public const int PointsPerMake = 1;

        // Panel copy, verbatim from practice.js endPractice / startPractice (Chinese).
        public const string TitleFormatZh = "热身结束 · {0}/3";
        public const string NoteGoodZh = "手感不错,上场吧!";
        public const string NoteRhythmZh = "找到节奏了吗?顶点出手是关键";
        public const string StartMatchZh = "开始比赛 →";
        public const string RetryZh = "再来 3 球";
        public const string GuidanceZh = "热身 · 按住蓄力,顶点出手!";
        public const string TimerZh = "热身";

        // Matching AiBALocalization keys (added by TT-06; English is new, needs review).
        public const string TitleKey = "practice.title";
        public const string NoteGoodKey = "practice.note_good";
        public const string NoteRhythmKey = "practice.note_rhythm";
        public const string StartMatchKey = "practice.start_match";
        public const string RetryKey = "practice.retry";
        public const string GuidanceKey = "practice.guidance";

        /// <summary>
        /// Web updatePractice end gate, 1:1: all 3 balls shot, no ball in flight,
        /// not charging, not passing (G.shotIdx &gt;= G.seq.length &amp;&amp; balls.length === 0
        /// &amp;&amp; !G.charging &amp;&amp; !getPassing()). Unity Free Practice has no passing
        /// step, so that leg is always true here and is not a parameter.
        /// </summary>
        public static bool IsComplete(int attempts, bool ballInFlight, bool charging, bool releasePending)
        {
            return attempts >= TotalBalls && !ballInFlight && !charging && !releasePending;
        }

        public static string PanelTitle(int makes) => string.Format(TitleFormatZh, makes);

        public static string PanelNote(int makes) =>
            makes >= GoodFeelThreshold ? NoteGoodZh : NoteRhythmZh;
    }
}
