using System;
using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// G2 automated EditMode parity gate for U-MENU-01 and U-MODE-01.
    /// Entry: -executeMethod AiBA.Tests.Presentation.UMenu01UMode01ParityCheck.Run
    /// </summary>
    public static class UMenu01UMode01ParityCheck
    {
        [MenuItem("AiBA/Verify/U-MENU-01 + U-MODE-01 G2 Parity Check")]
        public static void Run()
        {
            VerifyStaticCoversLoad();
            VerifyCoverCropMath();
            VerifyTopFitVideoRect();
            VerifySpeed100SpotAndScoring();
            VerifySubModePageEntry();
            VerifyBuildVersionSync();

            Debug.Log("[AiBA][G2][U-MENU-01/U-MODE-01] PASS: all G2 automated parity checks passed");
        }

        private static void VerifyStaticCoversLoad()
        {
            for (int i = 0; i < MenuCoverVideoPlayer.CoverIds.Length; i++)
            {
                string id = MenuCoverVideoPlayer.CoverIds[i];
                var tex = Resources.Load<Texture2D>("AiBA/Covers/" + id);
                Require(tex != null, $"Static cover PNG missing at Resources/AiBA/Covers/{id}");
                Require(tex.width > 0 && tex.height > 0, $"Static cover {id} has invalid dimensions");
            }
        }

        private static void VerifyCoverCropMath()
        {
            // Web styles.css:518 mobile: 16:9 cover (960x540) mapped into 1170x2532 screen at 62% center
            Rect uv = WebExactMainMenuDrawer.ComputeCoverUvRect(960f, 540f, 1170f, 2532f, 0.62f, 0.5f);
            float expectedW = (1170f / 2532f) / (960f / 540f);
            float expectedX = (1f - expectedW) * 0.62f;

            Require(Mathf.Abs(uv.width - expectedW) < 1e-4f, $"Expected uv.width {expectedW:F6}, got {uv.width:F6}");
            Require(Mathf.Abs(uv.x - expectedX) < 1e-4f, $"Expected uv.x {expectedX:F6}, got {uv.x:F6}");
            Require(Mathf.Abs(uv.height - 1f) < 1e-4f, $"Expected uv.height 1.0, got {uv.height:F6}");
            Require(Mathf.Abs(uv.y) < 1e-4f, $"Expected uv.y 0.0, got {uv.y:F6}");
        }

        private static void VerifyTopFitVideoRect()
        {
            // D-04: 960x540 cover fits 1170x2532 screen width cleanly at top (y=0)
            Rect topRect = WebExactMainMenuDrawer.ComputeTopFitVideoRect(960f, 540f, 1170f, 2532f);
            float expectedH = 1170f * (540f / 960f);
            Require(Mathf.Abs(topRect.x) < 1e-3f && Mathf.Abs(topRect.y) < 1e-3f,
                $"Expected topRect origin (0,0), got ({topRect.x},{topRect.y})");
            Require(Mathf.Abs(topRect.width - 1170f) < 1e-2f,
                $"Expected topRect.width 1170, got {topRect.width}");
            Require(Mathf.Abs(topRect.height - expectedH) < 1e-2f,
                $"Expected topRect.height {expectedH}, got {topRect.height}");
        }

        private static void VerifySpeed100SpotAndScoring()
        {
            var origin = new CourtPoint { y = 2.52, z = -0.37 };
            var seconds = (0.78 + (origin.z - (-7.25)) * 0.062) * 1.10;
            var shot = new RackRushShotSettings(origin, seconds, 74, 95 * 1.13, 5.5 * 1.10);

            var session = new RackRushSession(shot, ShotDifficulty.Easy, 2024, GameModeKind.RackRushSpeed100);
            session.SetRackRushSpot(1);
            Require(session.ActiveSpotIndex == 1, $"Expected ActiveSpotIndex == 1, got {session.ActiveSpotIndex}");
            Require(session.TryApply(new RackRushCommand { runId = 1, sequence = 1, tick = 0, kind = RackRushInput.Start }), "Speed100 start");
            Require(session.ActiveSpotIndex == 1, $"Expected ActiveSpotIndex == 1 after Start, got {session.ActiveSpotIndex}");

            long seq = 2;
            var makePoints = new List<int>();
            session.NoticePublished += n =>
            {
                if (n.kind == RackRushEvent.ShotResolved && n.made)
                    makePoints.Add(n.points);
            };

            for (int guard = 0; guard < 12000 && session.Current.phase != RackRushPhase.Finished; guard++)
            {
                if (session.CanShoot)
                {
                    Require(session.TryApply(new RackRushCommand { runId = 1, sequence = seq++, tick = session.Current.tick, kind = RackRushInput.BeginCharge }), "Speed100 charge");
                    while (session.Charge01 < 0.74 && session.AcceptsInput)
                        session.Advance(1.0 / 60.0);
                    session.TryApply(new RackRushCommand { runId = 1, sequence = seq++, tick = session.Current.tick, kind = RackRushInput.Release });
                }
                session.Advance(1.0 / 60.0);
            }

            Require(makePoints.Count >= 5, $"Expected >= 5 made shots, got {makePoints.Count}");
            Require(makePoints[0] == 3, $"Expected shot 1 points == 3, got {makePoints[0]}");
            Require(makePoints[4] == 4, $"Expected 5th shot (money ball) points == 4, got {makePoints[4]}");
            Require(session.Current.phase == RackRushPhase.Finished && session.Completed, "Speed100 did not finish cleanly");
            Require(session.Current.totalScore >= 100, $"Expected score >= 100, got {session.Current.totalScore}");
            Require(session.OpponentScore == 0, $"Expected OpponentScore == 0 in Speed100, got {session.OpponentScore}");
        }

        private static void VerifySubModePageEntry()
        {
            var go = new GameObject("VerifySubModeMenu");
            try
            {
                var menu = go.AddComponent<AiBAFormalMenuController>();
                menu.OpenPageForVerify(AiBAFormalMenuController.Page.RackRushSubMode);
                Require(menu.CurrentPage == AiBAFormalMenuController.Page.RackRushSubMode,
                    $"Expected RackRushSubMode page, got {menu.CurrentPage}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void VerifyBuildVersionSync()
        {
            string expectedFull = $"{Application.version} ({PlayerSettings.iOS.buildNumber})";
            Require(AiBABuildVersion.FullVersion == expectedFull,
                $"Expected FullVersion '{expectedFull}', got '{AiBABuildVersion.FullVersion}'");
            Require(AiBABuildVersion.DisplayTag.StartsWith("v", StringComparison.Ordinal) &&
                    AiBABuildVersion.DisplayTag == "v" + expectedFull,
                $"Expected DisplayTag 'v{expectedFull}', got '{AiBABuildVersion.DisplayTag}'");
        }

        private static void Require(bool cond, string message)
        {
            if (!cond) throw new InvalidOperationException("[AiBA][G2][U-MENU-01/U-MODE-01] FAIL: " + message);
        }
    }
}
