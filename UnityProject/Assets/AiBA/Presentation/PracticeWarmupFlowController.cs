using System;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Free Practice 3-ball warmup flow, locked 1:1 to frozen web v2.49.16
    /// src/modes/practice.js (startPractice / endPractice / updatePractice).
    ///
    /// Mount on any active GameObject in the TrainingGym scene. It arms itself when a
    /// FreePractice run starts (no engine flag needed to activate) and needs no HUD
    /// changes: it draws its own guidance line during warmup and its own end panel
    /// (IMGUI, same PhoneMenu style as TrainingGymHudPlaceholder) when the 3rd ball
    /// resolves. "开始比赛 →" reuses the driver's public menu flow
    /// (QuitToMenu → SelectMode → StartInteractiveRun); "再来 3 球" reuses
    /// RetryInteractiveRun, which re-arms a fresh 3-ball warmup.
    ///
    /// Out of scope by design (other owners): arena audio enter/leave
    /// (TrainingGymAudioHaptics / TT-03 V3 engine — hook WarmupEntered / WarmupEnded),
    /// tilt calibration (no Unity calibrator exists yet, TT-16 — hook
    /// TiltCalibrationRequested), intro cinematics (scene venue intros already run),
    /// the contest money-rack roll (TT-08), and HUD score/timer text (exposed as
    /// ScoreDisplayText / TimerDisplayText for the HUD to read).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PracticeWarmupFlowController : MonoBehaviour
    {
        public enum WarmupPhase
        {
            Idle,
            Shooting,
            Ended
        }

        /// <summary>End-panel data shown when the 3rd ball resolves (practice.js endPractice).</summary>
        public readonly struct WarmupPanel
        {
            public readonly int Makes;
            public readonly int Total;
            public readonly bool GoodFeel;
            public readonly string Title;
            public readonly string Note;
            public readonly string StartLabel;
            public readonly string RetryLabel;

            public WarmupPanel(int makes, int total, bool goodFeel, string title, string note, string startLabel, string retryLabel)
            {
                Makes = makes;
                Total = total;
                GoodFeel = goodFeel;
                Title = title;
                Note = note;
                StartLabel = startLabel;
                RetryLabel = retryLabel;
            }
        }

        /// <summary>Raised when a FreePractice run starts and the warmup arms.</summary>
        public event Action WarmupEntered;

        /// <summary>Raised when the 3rd ball resolves and the end panel shows.</summary>
        public event Action<WarmupPanel> WarmupEnded;

        /// <summary>
        /// Web practice.js calls calibrateTilt() on warmup entry. No Unity tilt
        /// calibrator exists yet (TT-16); this event is the hook for it.
        /// </summary>
        public event Action TiltCalibrationRequested;

        /// <summary>
        /// Formal mode opened by "开始比赛 →". Defaults to RackRushClassic; the
        /// controller remembers the last non-practice mode it saw (e.g. a match the
        /// player just quit from) and prefers that. Settable by the menu before
        /// starting warmup.
        /// </summary>
        public GameModeKind FormalMode { get; set; } = GameModeKind.RackRushClassic;

        public WarmupPhase Phase { get; private set; } = WarmupPhase.Idle;
        public int Makes { get; private set; }
        public int Attempts { get; private set; }
        public WarmupPanel? EndPanel { get; private set; }

        /// <summary>Web warmup toast (practice.js startPractice): "热身 · 按住蓄力,顶点出手!".</summary>
        public string GuidanceText => Localize(PracticeWarmupRules.GuidanceKey, PracticeWarmupRules.GuidanceZh);

        /// <summary>Web HUD during warmup shows "热身", no timer (practice.js startPractice).</summary>
        public string TimerDisplayText => PracticeWarmupRules.TimerZh;

        /// <summary>Web HUD during warmup shows "-", no score (practice.js startPractice).</summary>
        public string ScoreDisplayText => "-";

        private TrainingGymRackRushDriver driver;
        private long armedRunId;
        private GameModeKind lastFormalMode = GameModeKind.RackRushClassic;

        private void Awake()
        {
            driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
        }

        private void Update()
        {
            if (driver == null)
                driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (driver == null)
                return;

            var session = driver.Session;
            if (session == null || driver.IsInMenu)
            {
                Disarm();
                return;
            }

            if (session.Mode != GameModeKind.FreePractice)
            {
                // Remember the formal mode so "开始比赛 →" can return to it.
                lastFormalMode = session.Mode;
                FormalMode = lastFormalMode;
                Disarm();
                return;
            }

            long runId = session.Current.runId;
            if (runId == 0)
            {
                Disarm();
                return;
            }

            if (Phase == WarmupPhase.Idle || runId != armedRunId)
                BeginWarmup(runId);
            if (Phase != WarmupPhase.Shooting)
                return;

            Attempts = session.Attempts;
            Makes = session.Makes;
            if (PracticeWarmupRules.IsComplete(session.Attempts, session.BallInFlight, session.Charging, session.ReleasePending))
                EndWarmup(session);
        }

        private void OnGUI()
        {
            if (Phase == WarmupPhase.Idle || driver == null || driver.IsGameplayPaused)
                return;

            Rect safe = Screen.safeArea;
            Rect safeGui = new Rect(
                safe.x,
                Screen.height - (safe.y + safe.height),
                safe.width,
                safe.height
            );
            float scale = PhoneMenu.Scale(safeGui);

            if (Phase == WarmupPhase.Shooting)
            {
                var guidanceStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = Mathf.RoundToInt(15 * scale),
                    alignment = TextAnchor.MiddleCenter,
                    normal = { textColor = PhoneMenu.Gold }
                };
                GUI.Label(
                    new Rect(safeGui.x, safeGui.y + 200f * scale, safeGui.width, 30f * scale),
                    GuidanceText,
                    guidanceStyle
                );
                return;
            }

            if (!EndPanel.HasValue)
                return;
            var panel = EndPanel.Value;

            float pad = 20f * scale;
            float panelW = Mathf.Min(430f * scale, safeGui.width * 0.88f);
            float panelH = 252f * scale;
            Rect rect = new Rect(
                safeGui.center.x - panelW / 2f,
                safeGui.center.y - panelH / 2f,
                panelW,
                panelH
            );
            PhoneMenu.Fill(rect, PhoneMenu.Panel);
            PhoneMenu.Fill(new Rect(rect.x, rect.y, rect.width, 4f * scale), PhoneMenu.Gold);

            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(22 * scale),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };
            var noteStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(15 * scale),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.92f, 0.94f, 0.98f) }
            };
            GUI.Label(new Rect(rect.x + pad, rect.y + 20f * scale, rect.width - 2f * pad, 32f * scale), panel.Title, titleStyle);
            GUI.Label(new Rect(rect.x + pad, rect.y + 62f * scale, rect.width - 2f * pad, 28f * scale), panel.Note, noteStyle);

            var btnStyle = PhoneMenu.ButtonStyle(scale);
            float btnW = rect.width - 2f * pad;
            if (PhoneMenu.Button(new Rect(rect.x + pad, rect.y + 108f * scale, btnW, 52f * scale), panel.StartLabel, btnStyle, primary: true))
                BeginFormalMatch();
            if (PhoneMenu.Button(new Rect(rect.x + pad, rect.y + 172f * scale, btnW, 46f * scale), panel.RetryLabel, btnStyle))
                RetryWarmup();
        }

        /// <summary>Web beginStage() equivalent: quit to menu, pick the formal mode, start it.</summary>
        public void BeginFormalMatch()
        {
            if (driver == null)
                return;
            var target = FormalMode == GameModeKind.FreePractice ? GameModeKind.RackRushClassic : FormalMode;
            driver.QuitToMenu();
            driver.SelectMode(target);
            driver.StartInteractiveRun();
            Disarm();
        }

        /// <summary>Web startPractice() again: a fresh 3-ball warmup (Retry re-arms on next Update).</summary>
        public void RetryWarmup()
        {
            if (driver == null)
                return;
            driver.RetryInteractiveRun();
        }

        private void BeginWarmup(long runId)
        {
            armedRunId = runId;
            Attempts = 0;
            Makes = 0;
            EndPanel = null;
            Phase = WarmupPhase.Shooting;
            WarmupEntered?.Invoke();
            TiltCalibrationRequested?.Invoke();
        }

        private void EndWarmup(RackRushSession session)
        {
            Makes = session.Makes;
            Attempts = session.Attempts;
            EndPanel = BuildPanel(Makes);
            Phase = WarmupPhase.Ended;
            // Freeze the run like Web state="roundend": no more shooting while the panel is up.
            // (Retry / BeginFormalMatch start a fresh runId, which re-arms or disarms.)
            session.Leave();
            WarmupEnded?.Invoke(EndPanel.Value);
        }

        private void Disarm()
        {
            if (Phase == WarmupPhase.Idle && armedRunId == 0)
                return;
            Phase = WarmupPhase.Idle;
            armedRunId = 0;
            Attempts = 0;
            Makes = 0;
            EndPanel = null;
        }

        private WarmupPanel BuildPanel(int makes)
        {
            bool goodFeel = makes >= PracticeWarmupRules.GoodFeelThreshold;
            return new WarmupPanel(
                makes,
                PracticeWarmupRules.TotalBalls,
                goodFeel,
                string.Format(Localize(PracticeWarmupRules.TitleKey, PracticeWarmupRules.TitleFormatZh), makes),
                Localize(goodFeel ? PracticeWarmupRules.NoteGoodKey : PracticeWarmupRules.NoteRhythmKey,
                    goodFeel ? PracticeWarmupRules.NoteGoodZh : PracticeWarmupRules.NoteRhythmZh),
                Localize(PracticeWarmupRules.StartMatchKey, PracticeWarmupRules.StartMatchZh),
                Localize(PracticeWarmupRules.RetryKey, PracticeWarmupRules.RetryZh)
            );
        }

        private static string Localize(string key, string fallback)
        {
            string resolved = AiBALocalization.T(key);
            return resolved == key ? fallback : resolved;
        }
    }
}
