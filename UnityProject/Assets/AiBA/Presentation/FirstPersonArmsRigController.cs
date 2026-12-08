using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiBA.Presentation
{
    /// <summary>Displays the current shooter's original forearm and hand triangles in first person.</summary>
    [DefaultExecutionOrder(1650)]
    public sealed class FirstPersonArmsRigController : MonoBehaviour
    {
        private readonly List<(SkinnedMeshRenderer Renderer, Mesh Mesh)> forearms = new();
        private TrainingGymRackRushDriver driver;
        private TrainingGymCameraRig cameraRig;
        private AiBAPregameShowController pregameShow;
        private PlayerRosterSwitcher roster;
        private GameObject boundShooter;

        public Transform RightWristAnchor { get; private set; }
        public Transform LeftWristAnchor { get; private set; }
        public bool AreForearmsVisible => forearms.Exists(arm => arm.Renderer != null && arm.Renderer.enabled);

        private void LateUpdate()
        {
            if (driver == null) driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
            if (cameraRig == null) cameraRig = FindFirstObjectByType<TrainingGymCameraRig>();
            if (pregameShow == null) pregameShow = FindFirstObjectByType<AiBAPregameShowController>();
            bool inPregame = pregameShow != null && pregameShow.Phase != AiBAPregameShowController.PregamePhase.Idle;
            SyncForTest(cameraRig != null && cameraRig.IsFirstPerson,
                driver != null && !driver.IsInMenu && !driver.IsResultVisible && !inPregame);
        }

        public void SyncForTest(bool firstPerson, bool inGameplay)
        {
            bool show = firstPerson && inGameplay;
            if (show)
            {
                if (roster == null) roster = FindFirstObjectByType<PlayerRosterSwitcher>();
                var shooter = roster != null ? roster.ActiveShooterObject : null;
                if (shooter == null)
                    shooter = FindFirstObjectByType<TrainingGymShooterAnimator>()?.gameObject;
                if (shooter != boundShooter) BindShooter(shooter);
            }
            foreach (var arm in forearms)
                if (arm.Renderer != null) arm.Renderer.enabled = show;
        }

        private void BindShooter(GameObject shooter)
        {
            ClearForearms();
            boundShooter = shooter;
            if (shooter == null) return;

            foreach (var source in shooter.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (source.sharedMesh == null || !source.sharedMesh.isReadable) continue;
                var bones = source.bones;
                var mesh = ExtractForearms(source.sharedMesh, bones);
                if (mesh == null) continue;
                foreach (var bone in bones)
                {
                    if (bone == null) continue;
                    if (bone.name.EndsWith("LeftHand")) LeftWristAnchor = bone;
                    if (bone.name.EndsWith("RightHand")) RightWristAnchor = bone;
                }
                var display = new GameObject("FirstPersonForearms").AddComponent<SkinnedMeshRenderer>();
                display.gameObject.layer = source.gameObject.layer;
                display.transform.SetParent(source.transform, false);
                display.sharedMesh = mesh;
                display.sharedMaterials = source.sharedMaterials;
                display.bones = bones;
                display.rootBone = source.rootBone;
                display.localBounds = source.localBounds;
                display.updateWhenOffscreen = true;
                display.shadowCastingMode = ShadowCastingMode.Off;
                forearms.Add((display, mesh));
            }
        }

        private static Mesh ExtractForearms(Mesh source, Transform[] bones)
        {
            // Web tripo-avatar.js keeps a triangle only if all three vertices
            // are primarily weighted to one of the ForeArm or Hand bones.
            var weights = source.GetAllBoneWeights();
            var counts = source.GetBonesPerVertex();
            var keep = new bool[source.vertexCount];
            int cursor = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] == 0) continue;
                var strongest = weights[cursor++];
                for (int j = 1; j < counts[i]; j++)
                {
                    var candidate = weights[cursor++];
                    if (candidate.weight > strongest.weight) strongest = candidate;
                }
                int index = strongest.boneIndex;
                if (index >= bones.Length || bones[index] == null) continue;
                string name = bones[index].name;
                keep[i] = name.Contains("ForeArm") || name.Contains("Hand");
            }

            var filtered = new List<int>[source.subMeshCount];
            bool hasTriangles = false;
            for (int submesh = 0; submesh < filtered.Length; submesh++)
            {
                var output = filtered[submesh] = new List<int>();
                if (source.GetTopology(submesh) != MeshTopology.Triangles) continue;
                int[] triangles = source.GetTriangles(submesh);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    if (!keep[a] || !keep[b] || !keep[c]) continue;
                    output.Add(a);
                    output.Add(b);
                    output.Add(c);
                }
                hasTriangles |= output.Count > 0;
            }
            if (!hasTriangles) return null;
            var mesh = Instantiate(source);
            mesh.name = source.name + "_FirstPersonForearms";
            for (int submesh = 0; submesh < filtered.Length; submesh++)
                mesh.SetTriangles(filtered[submesh], submesh, calculateBounds: false);
            return mesh;
        }

        private void ClearForearms()
        {
            foreach (var arm in forearms)
            {
                if (arm.Renderer != null)
                {
                    arm.Renderer.enabled = false;
                    Dispose(arm.Renderer.gameObject);
                }
                Dispose(arm.Mesh);
            }
            forearms.Clear();
            LeftWristAnchor = null;
            RightWristAnchor = null;
        }

        private void OnDestroy() => ClearForearms();

        private static void Dispose(Object value)
        {
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }
    }
}
