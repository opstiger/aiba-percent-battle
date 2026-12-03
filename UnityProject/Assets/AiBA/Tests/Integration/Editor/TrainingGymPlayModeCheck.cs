using System;
using AiBA.Contracts;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Integration
{
    [InitializeOnLoad]
    public static class TrainingGymPlayModeCheck
    {
        private const string Armed = "AiBA.TrainingGymCheck.Armed";
        private const ulong TimeoutSeconds = 30;
        private static double deadline;

        static TrainingGymPlayModeCheck()
        {
            if (SessionState.GetBool(Armed, false))
                Watch();
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/AiBA/Content/Scenes/TrainingGym.unity");
            SessionState.SetBool(Armed, true);
            Watch();
            EditorApplication.EnterPlaymode();
        }

        private static void Watch()
        {
            deadline = EditorApplication.timeSinceStartup + TimeoutSeconds;
            EditorApplication.update -= Check;
            EditorApplication.update += Check;
        }

        private static void Check()
        {
            if (EditorApplication.timeSinceStartup > deadline)
            {
                Finish(false, "TrainingGym timed out while playing the sample");
                return;
            }
            if (!EditorApplication.isPlaying) return;

            var presenter = UnityEngine.Object.FindFirstObjectByType<RackRushScenePresenter>();
            var replayer = UnityEngine.Object.FindFirstObjectByType<RackRushSampleReplayer>();
            if (presenter == null || replayer == null || presenter.ShotResolvedTriggerCount == 0) return;

            var sample = replayer.LoadedSample;
            var duplicateAccepted = presenter.TryApplyNotice(sample.events[1]);
            if (duplicateAccepted || presenter.ShotResolvedTriggerCount != 1 || presenter.BallReleasedTriggerCount != 1 ||
                presenter.TotalScore != 2 || presenter.Level != 1 || presenter.Phase != RackRushPhase.WaitingForBall)
            {
                Finish(false, "Automatic sample playback did not preserve one release and one scored shot");
                return;
            }
            Finish(true, "TrainingGym Play Mode automatically released and scored +2 once");
        }

        private static void Finish(bool passed, string result)
        {
            SessionState.EraseBool(Armed);
            EditorApplication.update -= Check;
            if (passed) Debug.Log("[AiBA][UNI-02] PASS " + result);
            else Debug.LogError("[AiBA][UNI-02] " + result);
            EditorApplication.Exit(passed ? 0 : 1);
        }
    }
}
