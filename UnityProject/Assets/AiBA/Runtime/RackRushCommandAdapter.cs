using System;
using AiBA.Contracts;
using UnityEngine;

namespace AiBA.Runtime
{
    /// <summary>
    /// Translates touch, keyboard, HUD button, and iOS lifecycle events into strictly
    /// sequenced CTR-01 RackRushCommand messages (Start, BeginCharge, Release, CancelCharge,
    /// Pause, Resume, Retry). Ready to wire directly into Bootstrap / Gameplay core in INT-01.
    /// </summary>
    public sealed class RackRushCommandAdapter : MonoBehaviour
    {
        public event Action<RackRushCommand> CommandEmitted;

        public long CurrentRunId { get; private set; }
        public long LastCommandSequence { get; private set; }
        public bool IsHoldingCharge { get; private set; }
        public bool IsSessionPaused { get; private set; }
        public bool IsSessionActive { get; private set; }
        public int CurrentTick { get; private set; }
        public bool CurrentRunUsedMotion { get; set; }

        private int activeFingerId = -1;
        private Vector2 touchDownPos;
        private bool keyboardHolding;

        public Func<Vector2, bool> CapturesTouch { get; set; }

        public void SyncClockTick(int tick, bool sessionActive, bool sessionPaused)
        {
            CurrentTick = Mathf.Max(0, tick);
            IsSessionActive = sessionActive;
            IsSessionPaused = sessionPaused;
            if (!sessionActive || sessionPaused)
            {
                IsHoldingCharge = false;
                activeFingerId = -1;
                keyboardHolding = false;
            }
        }

        private void Update()
        {
            if (!IsSessionActive || IsSessionPaused) return;

            // Keyboard Spacebar (Editor / Desktop testing)
            if (Input.GetKeyDown(KeyCode.Space) && !IsHoldingCharge)
            {
                keyboardHolding = RequestBeginCharge().sequence != 0 && IsHoldingCharge;
            }
            else if (Input.GetKeyDown(KeyCode.Escape) && IsHoldingCharge)
            {
                RequestCancelCharge();
            }
            else if (Input.GetKeyUp(KeyCode.Space) && keyboardHolding)
            {
                keyboardHolding = false;
                RequestRelease();
            }

            // Touch input with cancel-on-drag-out and TouchPhase.Canceled safety
            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    if (activeFingerId == -1 && !IsHoldingCharge && t.phase == TouchPhase.Began)
                    {
                        // Ignore top HUD button strip
                        if (t.position.y < Screen.height * 0.78f && CapturesTouch?.Invoke(t.position) != true)
                        {
                            if (RequestBeginCharge().sequence != 0 && IsHoldingCharge)
                            {
                                activeFingerId = t.fingerId;
                                touchDownPos = t.position;
                            }
                        }
                    }
                    else if (t.fingerId == activeFingerId)
                    {
                        if (t.phase == TouchPhase.Canceled)
                        {
                            activeFingerId = -1;
                            RequestCancelCharge();
                        }
                        else if (t.phase == TouchPhase.Moved && Vector2.Distance(t.position, touchDownPos) > Screen.width * 0.28f)
                        {
                            // Dragging far away cancels charge safely
                            activeFingerId = -1;
                            RequestCancelCharge();
                        }
                        else if (t.phase == TouchPhase.Ended)
                        {
                            activeFingerId = -1;
                            RequestRelease();
                        }
                    }
                }
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) HandleAppBackgrounded();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) HandleAppBackgrounded();
        }

        public void HandleAppBackgrounded()
        {
            if (!IsSessionActive) return;
            if (IsHoldingCharge)
            {
                RequestCancelCharge();
            }
            if (!IsSessionPaused)
            {
                RequestPause();
            }
        }

        public RackRushCommand RequestStart(long nextRunId)
        {
            CurrentRunId = Math.Max(CurrentRunId + 1, nextRunId);
            LastCommandSequence = 0;
            CurrentTick = 0;
            CurrentRunUsedMotion = false;
            IsHoldingCharge = false;
            IsSessionPaused = false;
            IsSessionActive = true;
            activeFingerId = -1;
            keyboardHolding = false;
            return Emit(RackRushInput.Start);
        }

        public RackRushCommand RequestRetry(long nextRunId)
        {
            CurrentRunId = Math.Max(CurrentRunId + 1, nextRunId);
            LastCommandSequence = 0;
            CurrentTick = 0;
            CurrentRunUsedMotion = false;
            IsHoldingCharge = false;
            IsSessionPaused = false;
            IsSessionActive = true;
            activeFingerId = -1;
            keyboardHolding = false;
            return Emit(RackRushInput.Retry);
        }

        public RackRushCommand RequestBeginCharge()
        {
            if (!IsSessionActive || IsSessionPaused || IsHoldingCharge) return default;
            IsHoldingCharge = true;
            return Emit(RackRushInput.BeginCharge);
        }

        public RackRushCommand RequestRelease()
        {
            if (!IsSessionActive || IsSessionPaused || !IsHoldingCharge) return default;
            IsHoldingCharge = false;
            return Emit(RackRushInput.Release);
        }

        public RackRushCommand RequestCancelCharge()
        {
            if (!IsSessionActive || !IsHoldingCharge) return default;
            IsHoldingCharge = false;
            activeFingerId = -1;
            keyboardHolding = false;
            return Emit(RackRushInput.CancelCharge);
        }

        public RackRushCommand RequestPause()
        {
            if (!IsSessionActive || IsSessionPaused) return default;
            if (IsHoldingCharge) RequestCancelCharge();
            IsSessionPaused = true;
            return Emit(RackRushInput.Pause);
        }

        public RackRushCommand RequestResume()
        {
            if (!IsSessionActive || !IsSessionPaused) return default;
            IsSessionPaused = false;
            return Emit(RackRushInput.Resume);
        }

        private RackRushCommand Emit(RackRushInput kind)
        {
            LastCommandSequence++;
            var cmd = new RackRushCommand
            {
                runId = CurrentRunId,
                sequence = LastCommandSequence,
                tick = CurrentTick,
                kind = kind
            };
            CommandEmitted?.Invoke(cmd);
            return cmd;
        }
    }
}
