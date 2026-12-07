using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// U-FP-01 · First-person dual-forearm rig (D-03 active decision: both forearms visible
    /// in lower viewport with skin/jersey colors synced from the active player spec).
    /// Runs at DefaultExecutionOrder(1650) strictly after TrainingGymCameraRig (1600).
    /// Ports Web src/shot-motion.js:158-192, 214-262, 410-417.
    /// </summary>
    [DefaultExecutionOrder(1650)]
    public sealed class FirstPersonArmsRigController : MonoBehaviour
    {
        private TrainingGymRackRushDriver driver;
        private TrainingGymCameraRig cameraRig;
        private AiBAPregameShowController pregameShow;
        private AiBAFormalMenuController formalMenu;
        private PlayerRosterSwitcher roster;

        private GameObject armsRoot;
        private Transform leftArmRoot;
        private Transform rightArmRoot;
        private Transform leftForearm;
        private Transform rightForearm;
        private Renderer[] skinRenderers;
        private Renderer[] sleeveRenderers;
        private Material skinMat;
        private Material sleeveMat;
        private string appliedPlayerId;
        private bool built;

        public bool AreForearmsVisible =>
            armsRoot != null &&
            armsRoot.activeInHierarchy &&
            leftForearm != null && leftForearm.gameObject.activeInHierarchy &&
            rightForearm != null && rightForearm.gameObject.activeInHierarchy;

        public Transform RightWristAnchor => rightForearm;
        public Transform LeftWristAnchor => leftForearm;

        private void Awake()
        {
            ResolveDependencies();
        }

        private void OnDestroy()
        {
            if (armsRoot != null)
            {
                if (Application.isPlaying) Destroy(armsRoot);
                else DestroyImmediate(armsRoot);
            }
            if (skinMat != null) DestroyImmediate(skinMat);
            if (sleeveMat != null) DestroyImmediate(sleeveMat);
        }

        private void LateUpdate()
        {
            ResolveDependencies();
            SyncState(Application.isPlaying ? Time.deltaTime : 0f);
        }

        public void SyncForTest(bool firstPerson, bool inGameplay)
        {
            EnsureBuilt();
            if (armsRoot == null) return;
            armsRoot.SetActive(firstPerson && inGameplay);
            if (firstPerson && inGameplay)
            {
                armsRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                PoseArms(0f, RackRushPhase.Ready, false);
            }
        }

        private void SyncState(float dt)
        {
            if (cameraRig == null || driver == null)
            {
                if (armsRoot != null) armsRoot.SetActive(false);
                return;
            }

            bool pregameActive = pregameShow != null && pregameShow.Phase != AiBAPregameShowController.PregamePhase.Idle;
            bool shouldShow = cameraRig.IsFirstPerson && !driver.IsInMenu && !driver.IsResultVisible && !pregameActive;

            if (!shouldShow)
            {
                if (armsRoot != null) armsRoot.SetActive(false);
                return;
            }

            EnsureBuilt();
            SyncPlayerAppearance();

            Camera cam = Camera.main;
            if (cam != null)
                armsRoot.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);

            if (!armsRoot.activeSelf) armsRoot.SetActive(true);

            var session = driver.Session;
            float charge01 = session != null ? Mathf.Clamp01((float)session.Charge01) : 0f;
            RackRushPhase phase = session != null ? session.Current.phase : RackRushPhase.Ready;
            bool pending = session != null && session.ReleasePending;
            PoseArms(charge01, phase, pending);
        }

        private void PoseArms(float charge01, RackRushPhase phase, bool releasePending)
        {
            if (leftArmRoot == null || rightArmRoot == null) return;

            float liftY = -0.34f;
            float fwdZ = 0.44f;
            float rightPitch = -36f;
            float leftPitch = -32f;

            if (releasePending)
            {
                liftY = -0.18f;
                fwdZ = 0.50f;
                rightPitch = -14f;
                leftPitch = -22f;
            }
            else if (phase == RackRushPhase.Charging)
            {
                liftY = Mathf.Lerp(-0.34f, -0.22f, charge01);
                fwdZ = Mathf.Lerp(0.44f, 0.48f, charge01);
                rightPitch = Mathf.Lerp(-36f, -20f, charge01);
                leftPitch = Mathf.Lerp(-32f, -24f, charge01);
            }

            leftArmRoot.localPosition = new Vector3(-0.20f, liftY - 0.02f, fwdZ);
            leftArmRoot.localRotation = Quaternion.Euler(leftPitch, 22f, -14f);

            rightArmRoot.localPosition = new Vector3(0.18f, liftY, fwdZ);
            rightArmRoot.localRotation = Quaternion.Euler(rightPitch, -16f, 12f);
        }

        private void SyncPlayerAppearance()
        {
            string pid = roster != null ? roster.ActivePlayerId : "star30";
            if (pid == appliedPlayerId) return;
            appliedPlayerId = pid;

            Color skinColor = new Color(0.66f, 0.46f, 0.31f, 1f);
            Color sleeveColor = new Color(0.11f, 0.14f, 0.22f, 1f);
            if (formalMenu != null)
            {
                var spec = formalMenu.ActivePlayerSpec;
                skinColor = HexToColor(spec.SkinHex, skinColor);
                sleeveColor = HexToColor(spec.PrimaryHex, sleeveColor);
            }
            if (skinMat != null) skinMat.color = skinColor;
            if (sleeveMat != null) sleeveMat.color = sleeveColor;
        }

        private void EnsureBuilt()
        {
            if (built && armsRoot != null) return;
            built = true;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            skinMat = new Material(shader) { color = new Color(0.66f, 0.46f, 0.31f, 1f) };
            sleeveMat = new Material(shader) { color = new Color(0.12f, 0.22f, 0.48f, 1f) };

            armsRoot = new GameObject("FirstPersonArmsRig");
            if (Application.isPlaying) DontDestroyOnLoad(armsRoot);

            leftArmRoot = BuildSingleForearm(armsRoot.transform, "Left", out leftForearm, out var lSkin, out var lSleeve);
            rightArmRoot = BuildSingleForearm(armsRoot.transform, "Right", out rightForearm, out var rSkin, out var rSleeve);
            skinRenderers = new[] { lSkin[0], lSkin[1], rSkin[0], rSkin[1] };
            sleeveRenderers = new[] { lSleeve, rSleeve };

            armsRoot.SetActive(false);
        }

        private Transform BuildSingleForearm(
            Transform parent,
            string side,
            out Transform wristAnchor,
            out Renderer[] outSkin,
            out Renderer outSleeve)
        {
            var root = new GameObject(side + "ForearmRoot").transform;
            root.SetParent(parent, false);

            var sleeve = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            sleeve.name = side + "Sleeve";
            sleeve.transform.SetParent(root, false);
            sleeve.transform.localPosition = new Vector3(0f, -0.14f, -0.10f);
            sleeve.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            sleeve.transform.localScale = new Vector3(0.088f, 0.11f, 0.088f);
            RemoveCollider(sleeve);
            outSleeve = sleeve.GetComponent<Renderer>();
            if (outSleeve != null) outSleeve.sharedMaterial = sleeveMat;

            var forearm = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            forearm.name = side + "Forearm";
            forearm.transform.SetParent(root, false);
            forearm.transform.localPosition = new Vector3(0f, -0.04f, -0.02f);
            forearm.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            forearm.transform.localScale = new Vector3(0.072f, 0.14f, 0.072f);
            RemoveCollider(forearm);
            var forearmRend = forearm.GetComponent<Renderer>();
            if (forearmRend != null) forearmRend.sharedMaterial = skinMat;

            var hand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hand.name = side + "Hand";
            hand.transform.SetParent(root, false);
            hand.transform.localPosition = new Vector3(0f, 0.01f, 0.11f);
            hand.transform.localScale = new Vector3(0.078f, 0.032f, 0.11f);
            RemoveCollider(hand);
            var handRend = hand.GetComponent<Renderer>();
            if (handRend != null) handRend.sharedMaterial = skinMat;

            wristAnchor = hand.transform;
            outSkin = new[] { forearmRend, handRend };
            return root;
        }

        private static void RemoveCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
        }

        private static Color HexToColor(uint hex, Color fallback)
        {
            if (hex == 0u) return fallback;
            float r = ((hex >> 16) & 0xffu) / 255f;
            float g = ((hex >> 8) & 0xffu) / 255f;
            float b = (hex & 0xffu) / 255f;
            return new Color(r, g, b, 1f);
        }

        private void ResolveDependencies()
        {
            if (driver == null) driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (cameraRig == null) cameraRig = FindFirstObjectByType<TrainingGymCameraRig>();
            if (pregameShow == null) pregameShow = FindFirstObjectByType<AiBAPregameShowController>();
            if (formalMenu == null) formalMenu = FindFirstObjectByType<AiBAFormalMenuController>();
            if (roster == null) roster = FindFirstObjectByType<PlayerRosterSwitcher>();
        }
    }
}
