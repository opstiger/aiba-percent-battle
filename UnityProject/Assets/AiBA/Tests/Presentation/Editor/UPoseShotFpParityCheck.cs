using System;
using AiBA.Gameplay;
using AiBA.Presentation;
using AiBA.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AiBA.Tests.Presentation
{
    /// <summary>
    /// G2 automated EditMode parity gate for U-POSE-01, U-POSE-02, U-SHOT-01, U-FP-01, and
    /// upgraded multi-act U-PREGAME-01 choreography.
    /// Entry: -executeMethod AiBA.Tests.Presentation.UPoseShotFpParityCheck.Run
    /// </summary>
    public static class UPoseShotFpParityCheck
    {
        [MenuItem("AiBA/Verify/U-POSE + U-SHOT + U-FP G2 Parity Check")]
        public static void Run()
        {
            VerifyNvidia23SingleHeldBallAndGrounding();
            VerifyFirstPersonDualForearms();
            VerifyPregameTwoActChoreography();

            Debug.Log("[AiBA][G2][U-POSE/SHOT/FP] PASS: all G2 pose, single-ball, sole, FP forearms & pregame act checks passed");
        }

        private static void VerifyNvidia23SingleHeldBallAndGrounding()
        {
            EditorSceneManager.OpenScene("Assets/AiBA/Content/Scenes/TrainingGym.unity", OpenSceneMode.Single);
            var hud = UnityEngine.Object.FindFirstObjectByType<TrainingGymHudPlaceholder>();
            var roster = UnityEngine.Object.FindFirstObjectByType<PlayerRosterSwitcher>() ??
                         (hud != null ? hud.gameObject.AddComponent<PlayerRosterSwitcher>() : new GameObject("TestRoster").AddComponent<PlayerRosterSwitcher>());
            Require(roster != null, "PlayerRosterSwitcher missing in TrainingGym scene");

            // Baseline star30 heldBall instance ID
            roster.SelectPlayer(0);
            GameObject star30Go = roster.ActiveShooterObject;
            Require(star30Go != null, "star30 active shooter missing");
            var star30Profile = star30Go.GetComponent<AvatarBodyProfile>();
            Require(star30Profile != null && star30Profile.heldBall != null, "star30 scene heldBall missing");
            int sceneHeldBallId = star30Profile.heldBall.GetInstanceID();

            // Switch to nvidia23 (index 1) and verify U-SHOT-01 single heldBall binding
            roster.SelectPlayer(1);
            Require(roster.ActivePlayerId == "nvidia23", $"Expected nvidia23, got {roster.ActivePlayerId}");
            GameObject n23Go = roster.ActiveShooterObject;
            Require(n23Go != null && n23Go.name == "ActiveShooter_nvidia23", "ActiveShooter_nvidia23 not spawned");

            var n23Profile = n23Go.GetComponent<AvatarBodyProfile>();
            Require(n23Profile != null && n23Profile.heldBall != null, "nvidia23 heldBall missing after switch");
            Require(n23Profile.heldBall.GetInstanceID() == sceneHeldBallId,
                $"U-SHOT-01 single-ball violated: expected instanceID {sceneHeldBallId}, got {n23Profile.heldBall.GetInstanceID()}");

            // Verify post-clip hand-ball sync & grounded soles (U-POSE-02 / U-SHOT-01)
            var shotCtrl = n23Go.GetComponent<AvatarShotMotionController>();
            Require(shotCtrl != null, "AvatarShotMotionController missing on nvidia23");
            shotCtrl.EvaluatePhase(AvatarShotPhase.Charge, 0.75f, n23Go.transform.position, n23Go.transform.rotation, false, 1f);
            shotCtrl.EnforceGroundedBindSoles(0f);
            shotCtrl.SyncHeldBallToCurrentHand(AvatarShotPhase.Charge);

            Transform rightWrist = FindChildRecursive(n23Go.transform, "RightHand");
            Require(rightWrist != null, "nvidia23 RightHand bone missing");
            float wristToBall = Vector3.Distance(rightWrist.position, n23Profile.heldBall.position);
            Require(wristToBall >= 0.13f && wristToBall <= 0.21f,
                $"nvidia23 heldBall wrist distance out of Web-calibrated band [0.13, 0.21]m: {wristToBall:F4}m");

            // Check ground sole normal alignment <= 2 degrees (golden standard §7)
            float maxSoleTilt = shotCtrl.MeasureMaxSoleTiltDeg();
            Require(maxSoleTilt <= 2.0f, $"Sole normal tilt exceeded 2 deg after EnforceGroundedBindSoles: {maxSoleTilt:F2} deg");

            // Verify TrainingGymCameraRig tracks spawned nvidia23
            var camRig = UnityEngine.Object.FindFirstObjectByType<TrainingGymCameraRig>();
            Require(camRig != null, "TrainingGymCameraRig missing");
            camRig.SetCameraPreset(GymCameraPreset.FirstPerson);
            Require(camRig.IsFirstPerson, "CameraRig failed to enter FirstPerson");
            var bodyMesh = n23Go.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Require(bodyMesh != null && !bodyMesh.enabled, "nvidia23 body renderer must hide in FirstPerson");
            camRig.SetCameraPreset(GymCameraPreset.Match);
        }

        private static void VerifyFirstPersonDualForearms()
        {
            var go = new GameObject("VerifyFirstPersonArms");
            try
            {
                var arms = go.AddComponent<FirstPersonArmsRigController>();
                arms.SyncForTest(firstPerson: true, inGameplay: true);
                Require(arms.AreForearmsVisible, "FirstPersonArmsRigController forearms must both be visible in FirstPerson gameplay");
                Require(arms.LeftWristAnchor != null && arms.RightWristAnchor != null, "Both wrist anchors must exist");

                arms.SyncForTest(firstPerson: false, inGameplay: true);
                Require(!arms.AreForearmsVisible, "Forearms must hide in ThirdPerson");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void VerifyPregameTwoActChoreography()
        {
            var go = new GameObject("VerifyPregameActs");
            try
            {
                go.AddComponent<WebParityMatchPopsController>();
                var show = go.AddComponent<AiBAPregameShowController>();

                show.BeginForTest(GameModeKind.RackRushSpeed100);
                Require(show.Phase == AiBAPregameShowController.PregamePhase.Show && show.ActiveActIndex == 0,
                    $"Expected Act 0 at start, got Phase={show.Phase} Act={show.ActiveActIndex}");

                show.TickForTest(3.2f);
                Require(show.Phase == AiBAPregameShowController.PregamePhase.Show && show.ActiveActIndex == 1,
                    $"Expected Act 1 at 3.2s, got Phase={show.Phase} Act={show.ActiveActIndex}");

                show.TickForTest(3.0f);
                Require(show.Phase == AiBAPregameShowController.PregamePhase.Countdown,
                    $"Expected Countdown after 6.2s, got Phase={show.Phase}");

                show.SkipShow();
                Require(show.Phase == AiBAPregameShowController.PregamePhase.Idle,
                    $"Expected Idle after SkipShow, got Phase={show.Phase}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null) return null;
            string norm = root.name;
            int idx = norm.IndexOf("mixamorig", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                string tail = norm.Substring(idx + "mixamorig".Length).TrimStart(':', '_', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
                if (!string.IsNullOrEmpty(tail)) norm = tail;
            }
            if (string.Equals(norm, targetName, StringComparison.Ordinal)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var hit = FindChildRecursive(root.GetChild(i), targetName);
                if (hit != null) return hit;
            }
            return null;
        }

        private static void Require(bool cond, string message)
        {
            if (!cond) throw new InvalidOperationException("[AiBA][G2][U-POSE/SHOT/FP] FAIL: " + message);
        }
    }
}
