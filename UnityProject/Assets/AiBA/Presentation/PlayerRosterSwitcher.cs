using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// SYS-09 runtime player roster switcher for the 6 Wave-1 realistic GLB stars.
    /// Swaps the active TrainingGym shooter cleanly while preserving court anchor,
    /// facing direction, and TrainingGymShooterAnimator wiring.
    /// </summary>
    public sealed class PlayerRosterSwitcher : MonoBehaviour
    {
        public readonly struct RosterEntry
        {
            public readonly string Id;
            public readonly string DisplayName;

            public RosterEntry(string id, string displayName)
            {
                Id = id;
                DisplayName = displayName;
            }
        }

        public static readonly RosterEntry[] Wave1Roster =
        {
            new RosterEntry("star30", "Star #30 (Warriors)"),
            new RosterEntry("nvidia23", "Nvidia #23 (Jensen)"),
            new RosterEntry("jean", "Jean #8 (T-Mac)"),
            new RosterEntry("star8", "Star #8 (All-Star)"),
            new RosterEntry("star1", "Star #1 (Suns)"),
            new RosterEntry("star15", "Star #15 (Raptors)"),
            new RosterEntry("star3", "Star #3 (Thunder)"),
            new RosterEntry("star30b", "Star #30b (Pink Hair)"),
            new RosterEntry("husky", "Husky #5 (Celtics)"),
            new RosterEntry("cat1", "Cat #1 (Mascot)"),
            new RosterEntry("mushroom", "Mushroom #77 (Dancer)")
        };

        private int activeIndex;
        private GameObject defaultSceneShooter;
        private GameObject spawnedShooter;
        private Transform sceneHeldBall;
        private Vector3 shooterAnchorPos;
        private Quaternion shooterAnchorRot;
        private bool capturedAnchor;

        public int ActiveIndex => activeIndex;
        public string ActivePlayerId => Wave1Roster[activeIndex].Id;
        public string ActivePlayerName => Wave1Roster[activeIndex].DisplayName;
        public GameObject ActiveShooterObject => spawnedShooter != null ? spawnedShooter : defaultSceneShooter;
        public Transform SceneHeldBall => sceneHeldBall;

        private void Awake()
        {
            CaptureDefaultShooter();
        }

        private void CaptureDefaultShooter()
        {
            if (capturedAnchor) return;
            var anim = FindFirstObjectByType<TrainingGymShooterAnimator>();
            if (anim != null)
            {
                defaultSceneShooter = anim.gameObject;
                var defaultProfile = defaultSceneShooter.GetComponent<AvatarBodyProfile>();
                if (defaultProfile != null) sceneHeldBall = defaultProfile.heldBall;
                shooterAnchorPos = new Vector3(defaultSceneShooter.transform.position.x, 0f, defaultSceneShooter.transform.position.z);
                shooterAnchorRot = defaultSceneShooter.transform.rotation;
                capturedAnchor = true;
            }
        }

        public void CycleNextPlayer()
        {
            SelectPlayer((activeIndex + 1) % Wave1Roster.Length);
        }

        public void SelectPlayer(int index)
        {
            CaptureDefaultShooter();
            activeIndex = ((index % Wave1Roster.Length) + Wave1Roster.Length) % Wave1Roster.Length;
            string id = Wave1Roster[activeIndex].Id;

            if (spawnedShooter != null)
            {
                if (Application.isPlaying) Destroy(spawnedShooter);
                else DestroyImmediate(spawnedShooter);
                spawnedShooter = null;
            }

            // Index 0 (star30) uses the scene's original wired shooter directly
            var camRig = FindFirstObjectByType<TrainingGymCameraRig>();
            if (activeIndex == 0 && defaultSceneShooter != null)
            {
                defaultSceneShooter.SetActive(true);
                var defaultProfile = defaultSceneShooter.GetComponent<AvatarBodyProfile>();
                if (defaultProfile != null && sceneHeldBall != null)
                    defaultProfile.heldBall = sceneHeldBall;
                camRig?.SetShooterAnchor(defaultSceneShooter.transform);
                return;
            }

            var prefab = Resources.Load<GameObject>("AiBA/Avatars/" + id);
            if (prefab == null)
            {
                if (defaultSceneShooter != null)
                {
                    defaultSceneShooter.SetActive(true);
                    camRig?.SetShooterAnchor(defaultSceneShooter.transform);
                }
                return;
            }

            if (defaultSceneShooter != null) defaultSceneShooter.SetActive(false);

            spawnedShooter = Instantiate(prefab, shooterAnchorPos, shooterAnchorRot);
            spawnedShooter.name = $"ActiveShooter_{id}";

            // Hide embedded prefab ReferenceBasketball and bind the SINGLE active scene heldBall onto the active shooter
            var profile = spawnedShooter.GetComponent<AvatarBodyProfile>();
            if (profile != null)
            {
                if (profile.heldBall != null && profile.heldBall != sceneHeldBall)
                    profile.heldBall.gameObject.SetActive(false);
                if (sceneHeldBall != null)
                    profile.heldBall = sceneHeldBall;
            }

            var motion = spawnedShooter.GetComponent<AvatarShotMotionController>();
            if (motion != null)
            {
                motion.InitializeIfNeeded();
                motion.EvaluatePhase(AvatarShotPhase.Catch, 0.5f, shooterAnchorPos, shooterAnchorRot, false, 1f);
            }

            if (spawnedShooter.GetComponent<TrainingGymShooterAnimator>() == null)
                spawnedShooter.AddComponent<TrainingGymShooterAnimator>();

            camRig?.SetShooterAnchor(spawnedShooter.transform);
        }
    }
}
