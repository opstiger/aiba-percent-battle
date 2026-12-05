using System;
using AiBA.Bootstrap;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>Moves the training assistant and spare ball using the same clock as the rack.</summary>
    public sealed class RackRushAssistantVisual : MonoBehaviour
    {
        [SerializeField] private TrainingGymRackRushDriver driver;
        [SerializeField] private Transform assistant;
        [SerializeField] private Transform[] rackSlots;
        [SerializeField] private Transform spareBall;

        private Arm leftArm;
        private Arm rightArm;
        private Transform spine;
        private Quaternion spineRest;
        private float releaseBlend;
        private Vector3 releasePosition;

        public void Bind(TrainingGymRackRushDriver liveDriver, Transform character, Transform[] slots, Transform ball)
        {
            driver = liveDriver;
            assistant = character;
            rackSlots = slots;
            spareBall = ball;
        }

        private void Awake()
        {
            var bones = assistant.GetComponentsInChildren<Transform>(true);
            leftArm = new Arm(bones, "Left", -1);
            rightArm = new Arm(bones, "Right", 1);
            spine = FindBone(bones, "Spine");
            spineRest = spine.localRotation;
        }

        private void LateUpdate() => UpdatePose(Time.deltaTime);

        public void UpdatePose(float elapsedSeconds)
        {
            var session = driver != null ? driver.Session : null;
            if (session == null) return;

            var handRest = assistant.TransformPoint(new Vector3(0f, 0.99f, 0.21f));
            var pickup = assistant.TransformPoint(new Vector3(-0.23f, 0.84f, 0.31f));
            var ballCenter = pickup;
            var handBallCenter = pickup;
            var grip = 0f;

            var hasRefill = session.TryGetRefill(out var refill);
            var refilling = !driver.IsInMenu && hasRefill;
            if (refilling)
            {
                var slot = rackSlots[refill.SlotIndex].position;
                // Put the ball down at the reachable end of the rack. When several
                // slots are open, continue along the empty rail into the target slot.
                var feedSlot = rackSlots[rackSlots.Length - 2].position;
                var rollsAlongRack = refill.SlotIndex < rackSlots.Length - 2;
                var releaseAt = rollsAlongRack ? 0.80f : 1f;
                var reach = Smooth(refill.Progress / 0.26f);
                var raise = Smooth((refill.Progress - 0.26f) / 0.32f);
                var place = Smooth((refill.Progress - 0.58f) / (releaseAt - 0.58f));
                var carrying = Vector3.Lerp(pickup, assistant.TransformPoint(new Vector3(0.02f, 1.16f, 0.43f)), raise);
                var placement = rollsAlongRack ? feedSlot : slot;
                handBallCenter = Vector3.Lerp(carrying, placement, place);
                var roll = rollsAlongRack ? Smooth((refill.Progress - releaseAt) / (1f - releaseAt)) : 0f;
                ballCenter = Vector3.Lerp(handBallCenter, slot, roll);
                spine.localRotation = spineRest * Quaternion.Euler(6f + 14f * Mathf.Sin(reach * Mathf.PI - place * 0.5f), 0f, 0f);
                grip = reach * (1f - roll);
                releasePosition = placement;
                releaseBlend = 1f;
            }
            else
            {
                if (driver.IsInMenu || driver.IsResultVisible) releaseBlend = 0f;
                else if (!session.Current.paused) releaseBlend = Mathf.MoveTowards(releaseBlend, 0f, elapsedSeconds * 5f);
                spine.localRotation = Quaternion.Slerp(spineRest, spineRest * Quaternion.Euler(6f, 0f, 0f), releaseBlend);
                handBallCenter = releasePosition;
            }

            spareBall.gameObject.SetActive(refilling && refill.Progress >= 0.22f);
            spareBall.position = ballCenter;
            var handCenter = Vector3.Lerp(handRest, handBallCenter, refilling ? grip : releaseBlend);
            leftArm.Reach(assistant, handCenter, Mathf.Lerp(0.22f, TrainingGymConfig.BallRadius * 0.86f, grip));
            rightArm.Reach(assistant, handCenter, Mathf.Lerp(0.22f, TrainingGymConfig.BallRadius * 0.86f, grip));
        }

        private static float Smooth(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

        private static Transform FindBone(Transform[] bones, string suffix)
        {
            foreach (var bone in bones)
                if (bone.name.EndsWith(suffix, StringComparison.Ordinal)) return bone;
            throw new InvalidOperationException($"Rack Rush assistant is missing bone {suffix}.");
        }

        private sealed class Arm
        {
            private readonly Transform shoulder;
            private readonly Transform elbow;
            private readonly Transform wrist;
            private readonly Quaternion shoulderRest;
            private readonly Quaternion elbowRest;
            private readonly Quaternion wristRest;
            private readonly float sign;

            public Arm(Transform[] bones, string side, float sign)
            {
                shoulder = FindBone(bones, side + "Arm");
                elbow = FindBone(bones, side + "ForeArm");
                wrist = FindBone(bones, side + "Hand");
                shoulderRest = shoulder.localRotation;
                elbowRest = elbow.localRotation;
                wristRest = wrist.localRotation;
                this.sign = sign;
            }

            public void Reach(Transform body, Vector3 center, float halfWidth)
            {
                shoulder.localRotation = shoulderRest;
                elbow.localRotation = elbowRest;
                wrist.localRotation = wristRest;
                var root = shoulder.position;
                var target = center + body.right * (sign * halfWidth) - body.forward * 0.045f;
                var upper = Vector3.Distance(root, elbow.position);
                var lower = Vector3.Distance(elbow.position, wrist.position);
                var aim = (target - root).normalized;
                var reach = Mathf.Clamp(Vector3.Distance(root, target), Mathf.Abs(upper - lower) + 0.001f, upper + lower - 0.001f);
                var along = (upper * upper + reach * reach - lower * lower) / (2f * reach);
                var pole = Vector3.ProjectOnPlane(body.right * (sign * 0.6f) - body.up, aim).normalized;
                var bend = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
                var elbowGoal = root + aim * along + pole * bend;
                var wristGoal = root + aim * reach;
                shoulder.rotation = Quaternion.FromToRotation(elbow.position - root, elbowGoal - root) * shoulder.rotation;
                elbow.rotation = Quaternion.FromToRotation(wrist.position - elbow.position, wristGoal - elbow.position) * elbow.rotation;
            }
        }
    }
}
