using AiBA.Bootstrap;
using AiBA.Gameplay;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Pack B3 / GRK-31 closeout: start the existing match-pops 3-2-1 countdown on a
    /// formal Percent Battle run, matching frozen Web startBattle → countdownBattle(3).
    /// Does not edit WebParityMatchPopsController or session/driver files.
    /// Never uses ForceShow / SetShotProgress / ApplyScoreProgression.
    /// </summary>
    public sealed class Grk34MatchCountdownHook : MonoBehaviour
    {
        private TrainingGymRackRushDriver driver;
        private WebParityMatchPopsController pops;
        private long lastRunId = -1;
        private long armedRunId = -1;
        private float fireAt = -1f;
        private bool firedForRun;

        public bool FiredThisRun => firedForRun;
        public long ArmedRunId => armedRunId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoMount()
        {
            if (FindFirstObjectByType<Grk34MatchCountdownHook>() != null) return;
            var host = new GameObject("Grk34MatchCountdownHook");
            DontDestroyOnLoad(host);
            host.AddComponent<Grk34MatchCountdownHook>();
        }

        private void Update()
        {
            if (FindFirstObjectByType<AiBAPregameShowController>() != null) return;
            if (driver == null) driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (pops == null) pops = FindFirstObjectByType<WebParityMatchPopsController>();
            if (driver == null || driver.Session == null || pops == null) return;

            var session = driver.Session;
            long runId = session.Current.runId;
            if (runId != lastRunId)
            {
                lastRunId = runId;
                firedForRun = false;
                armedRunId = -1;
                fireAt = -1f;
                if ((session.Mode == GameModeKind.PercentBattle ||
                     session.Mode == GameModeKind.RackRushClassic ||
                     session.Mode == GameModeKind.RackRushSpeed100) &&
                    !driver.IsInMenu && runId >= 0)
                {
                    // Web: camera glide / pregame, then countdown.
                    armedRunId = runId;
                    fireAt = Time.unscaledTime + 1.35f;
                }
            }

            if (firedForRun || armedRunId < 0) return;
            if ((session.Mode != GameModeKind.PercentBattle &&
                 session.Mode != GameModeKind.RackRushClassic &&
                 session.Mode != GameModeKind.RackRushSpeed100) || driver.IsInMenu) return;
            if (GrkVenueFxLifecycle.IsGameplayFrozen(driver) && driver.IsGameplayPaused) return;
            if (Time.unscaledTime < fireAt) return;
            if (pops.IsCountdownActive) { firedForRun = true; return; }

            pops.StartMatchCountdown(3);
            firedForRun = true;
        }
    }
}
