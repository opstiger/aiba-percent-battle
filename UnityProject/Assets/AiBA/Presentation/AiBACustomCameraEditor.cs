using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Web「自定义视角调镜」的 iOS 等价实现
    /// （真源 src/rendering/camera.js：<c>mountCameraEditor</c> / <c>customCameraEditorSurface</c> / <c>pointermove</c> / <c>wheel</c> / <c>finishCustomCameraEdit</c>）。
    ///
    /// 交互对齐关系：
    /// <list type="bullet">
    /// <item>水平拖动：<c>yaw += dx * 0.012</c>，可 360° 环绕（Web <c>draft.yaw = cameraAngle(draft.yaw + dx*.012)</c>）。</item>
    /// <item>垂直拖动：<c>pitch -= dy * 0.009</c>，钳制 -0.28~1.12（Web <c>clamp(draft.pitch - dy*.009, -.28, 1.12)</c>）。</item>
    /// <item>缩放：Web 用滚轮（<c>deltaY * .006</c>，钳制 2~12）；触屏没有滚轮，改为双指捏合按比例改 distance，并保留底部距离滑块。</item>
    /// <item>保存落 LocalStorage 同名键 <c>aiba_custom_camera_views_v1</c>（iOS 侧为 PlayerPrefs），取消则回滚到进入前的值。</item>
    /// </list>
    /// 暂停契约 PIT-02：本编辑器不改 Time.timeScale，暂停期间相机 LateUpdate 照常求解，因此拖动可实时预览。
    /// </summary>
    public sealed class AiBACustomCameraEditor : MonoBehaviour
    {
        // Web: pointermove 里 yaw += dx*.012 / pitch -= dy*.009，单位为 CSS px；iOS 换算成点（pt），量级一致（iPhone 逻辑分辨率即 pt）。
        private const float YawPerPoint = 0.012f;
        private const float PitchPerPoint = 0.009f;

        private TrainingGymCameraRig rig;
        private int slot;
        private bool isOpen;
        private bool dragging;
        private float lastPinch = -1f;
        private Vector2 lastPoint;
        private bool hintDismissed;

        // 草稿（Web cameraEditor.draft）
        private float yaw;
        private float pitch;
        private float distance;
        private float targetY;

        // 进入前的快照，用于取消回滚
        private float restoreYaw;
        private float restorePitch;
        private float restoreDistance;
        private float restoreTargetY;
        private GymCameraPreset restorePreset;

        private static readonly Color Scrim = new Color(0f, 0f, 0f, 0.62f);
        private static readonly Color Panel = new Color(0.09f, 0.09f, 0.14f, 0.96f);
        private static readonly Color Edge = new Color(1f, 1f, 1f, 0.16f);
        private static readonly Color Gold = new Color(1f, 0.82f, 0.25f, 1f);
        private static readonly Color Soft = new Color(0.72f, 0.77f, 0.86f, 1f);
        private static readonly Color BtnIdle = new Color(0.24f, 0.24f, 0.31f, 1f);
        private static readonly Color BtnHot = new Color(0.34f, 0.34f, 0.44f, 1f);
        private static readonly Color TrackBg = new Color(1f, 1f, 1f, 0.14f);

        public bool IsOpen => isOpen;
        public int Slot => slot;

        public static AiBACustomCameraEditor Ensure(GameObject host)
        {
            if (host == null) return null;
            var editor = host.GetComponent<AiBACustomCameraEditor>();
            if (editor == null) editor = host.AddComponent<AiBACustomCameraEditor>();
            return editor;
        }

        /// <summary>进入调镜（等价 Web <c>beginCustomCameraEdit</c>：先切到该槽机位，再用槽值/默认值作草稿）。</summary>
        public void Open(TrainingGymCameraRig cameraRig, int slotIndex)
        {
            if (cameraRig == null) return;
            rig = cameraRig;
            slot = Mathf.Clamp(slotIndex, 0, TrainingGymCameraRig.CustomCameraSlotCount - 1);
            rig.GetCustomCameraView(slot, out restoreYaw, out restorePitch, out restoreDistance, out restoreTargetY);
            restorePreset = rig.ActivePreset;
            yaw = restoreYaw;
            pitch = restorePitch;
            distance = restoreDistance;
            targetY = restoreTargetY;
            dragging = false;
            lastPinch = -1f;
            hintDismissed = false;
            isOpen = true;
            rig.FocusCustomCameraSlot(slot);
        }

        /// <summary>保存并退出（等价 Web <c>saveEditing → finishCustomCameraEdit(true)</c>）。</summary>
        public void SaveAndClose()
        {
            if (!isOpen) return;
            // Web: saveEditing 把 draft 写进 customCameraSlots[slot] 并持久化，随后 setCameraMode(3+slot)。
            rig.SetCustomCameraView(slot, yaw, pitch, distance, targetY);
            rig.FocusCustomCameraSlot(slot);
            isOpen = false;
        }

        /// <summary>取消并回滚（等价 Web <c>cancelEditing → finishCustomCameraEdit(false)</c>）。</summary>
        public void CancelAndClose()
        {
            if (!isOpen) return;
            rig.PreviewCustomCameraView(slot, restoreYaw, restorePitch, restoreDistance, restoreTargetY);
            rig.SetCameraPreset(restorePreset);
            isOpen = false;
        }

        /// <summary>清除该槽（等价 Web <c>clearCustomCameraSlot</c>：槽值回默认，机位回到球员跟随）。</summary>
        public void ClearSlot()
        {
            if (!isOpen) return;
            rig.ResetCustomCameraView(slot);
            rig.GetCustomCameraView(slot, out yaw, out pitch, out distance, out targetY);
            rig.SetCameraPreset(GymCameraPreset.Match);
            isOpen = false;
        }

        private void ApplyDraft()
        {
            if (rig == null) return;
            rig.PreviewCustomCameraView(slot, yaw, pitch, distance, targetY);
        }

        private static float WrapAngle(float radians)
        {
            // 对齐 Web cameraAngle：把 yaw 归一到 (-π, π]，保证 360° 环绕连续。
            const float twoPi = Mathf.PI * 2f;
            radians = Mathf.Repeat(radians + Mathf.PI, twoPi) - Mathf.PI;
            return radians;
        }

        private void PollInput(Rect dragRect)
        {
            float minD = TrainingGymCameraRig.CustomCameraMinDistance;
            float maxD = TrainingGymCameraRig.CustomCameraMaxDistance;

            if (Input.touchCount >= 2)
            {
                Touch t0 = Input.GetTouch(0);
                Touch t1 = Input.GetTouch(1);
                float spread = Mathf.Max(1f, Vector2.Distance(t0.position, t1.position));
                if (lastPinch <= 0f) lastPinch = spread;
                else if (Mathf.Abs(spread - lastPinch) > 0.5f)
                {
                    // 手指张开（spread 变大）→ distance 变小 = 拉近；与 Web 滚轮 deltaY 的方向语义一致。
                    distance = Mathf.Clamp(distance * (lastPinch / spread), minD, maxD);
                    lastPinch = spread;
                    hintDismissed = true;
                    ApplyDraft();
                }
                dragging = false;
                return;
            }
            lastPinch = -1f;

            if (Input.touchCount == 1)
            {
                Touch t = Input.GetTouch(0);
                Vector2 p = new Vector2(t.position.x, Screen.height - t.position.y);
                switch (t.phase)
                {
                    case TouchPhase.Began:
                        dragging = dragRect.Contains(p);
                        lastPoint = p;
                        break;
                    case TouchPhase.Moved:
                    case TouchPhase.Stationary:
                        if (dragging)
                        {
                            ApplyDrag(p - lastPoint);
                            lastPoint = p;
                        }
                        break;
                    case TouchPhase.Ended:
                    case TouchPhase.Canceled:
                        dragging = false;
                        break;
                }
                return;
            }

            // 编辑器内用鼠标/模拟器点按验证时走同一套拖动逻辑。
            if (Input.GetMouseButton(0))
            {
                Vector2 p = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                if (Input.GetMouseButtonDown(0))
                {
                    dragging = dragRect.Contains(p);
                    lastPoint = p;
                }
                else if (dragging)
                {
                    ApplyDrag(p - lastPoint);
                    lastPoint = p;
                }
            }
            else
            {
                dragging = false;
            }
        }

        private void ApplyDrag(Vector2 delta)
        {
            if (delta.sqrMagnitude < 0.0001f) return;
            yaw = WrapAngle(yaw + delta.x * YawPerPoint);
            pitch = Mathf.Clamp(pitch - delta.y * PitchPerPoint,
                TrainingGymCameraRig.CustomCameraMinPitch, TrainingGymCameraRig.CustomCameraMaxPitch);
            hintDismissed = true;
            ApplyDraft();
        }

        /// <summary>绘制调镜界面（由 HUD 的 OnGUI 在编辑器打开时独占绘制）。</summary>
        public void Draw(Rect safe, float scale)
        {
            if (!isOpen) return;
            int fontSize = Mathf.Max(10, Mathf.RoundToInt(12f * scale));
            int titleSize = Mathf.Max(13, Mathf.RoundToInt(17f * scale));
            Font cjk = WebParityHudRenderer.GetCjkFont();

            Fill(safe, Scrim);

            float pad = 14f * scale;
            float barH = 46f * scale;
            float barY = safe.y + safe.height * 0.06f;
            var bar = new Rect(safe.x + pad, barY, safe.width - pad * 2f, barH);
            Fill(new Rect(bar.x - 1.5f * scale, bar.y - 1.5f * scale, bar.width + 3f * scale, bar.height + 3f * scale), Color.black);
            Fill(bar, Panel);
            Fill(new Rect(bar.x, bar.y, bar.width, Mathf.Max(1f, 1.2f * scale)), Edge);

            bool zh = AiBALocalization.Current == AiBALanguage.ZhCN;
            var titleStyle = Style(cjk, titleSize, Color.white, FontStyle.Bold, TextAnchor.MiddleLeft);
            GUI.Label(new Rect(bar.x + 10f * scale, bar.y, bar.width * 0.5f, barH),
                zh ? $"调镜 · 自定义视角 {slot + 1}" : $"CUSTOM CAMERA {slot + 1}", titleStyle);

            float btnW = 62f * scale;
            float btnH = barH - 14f * scale;
            float btnY = bar.y + (barH - btnH) * 0.5f;
            var cancelRect = new Rect(bar.x + bar.width - btnW * 2f - 18f * scale, btnY, btnW, btnH);
            var saveRect = new Rect(bar.x + bar.width - btnW - 10f * scale, btnY, btnW, btnH);
            if (Button(cancelRect, zh ? "取消" : "CANCEL", scale, fontSize, cjk)) CancelAndClose();
            if (Button(saveRect, zh ? "保存" : "SAVE", scale, fontSize, cjk, true)) SaveAndClose();
            if (!isOpen) return;

            // 槽位切换 + 清除
            float slotY = bar.y + barH + 8f * scale;
            float slotW = 84f * scale;
            for (int i = 0; i < TrainingGymCameraRig.CustomCameraSlotCount; i++)
            {
                var r = new Rect(bar.x, slotY, slotW, 30f * scale);
                if (Button(r, zh ? $"视角 {i + 1}" : $"VIEW {i + 1}", scale, fontSize, cjk, false, i == slot) && i != slot)
                {
                    rig.GetCustomCameraView(i, out yaw, out pitch, out distance, out targetY);
                    slot = i;
                    rig.FocusCustomCameraSlot(slot);
                }
            }
            var clearRect = new Rect(bar.x + slotW + 8f * scale, slotY, slotW * 1.1f, 30f * scale);
            if (Button(clearRect, zh ? "清除本槽" : "CLEAR", scale, fontSize, cjk)) ClearSlot();
            if (!isOpen) return;

            // 距离滑块（Web 移动端同款：range 0..1 映射到 min..max）
            float sliderH = 30f * scale;
            float sliderY = safe.y + safe.height - safe.height * 0.16f;
            var sliderRect = new Rect(bar.x + 74f * scale, sliderY,
                Mathf.Max(80f, bar.width - 74f * scale - 10f * scale), sliderH);
            var sliderLabel = Style(cjk, fontSize, Gold, FontStyle.Bold, TextAnchor.MiddleLeft);
            GUI.Label(new Rect(bar.x, sliderY, 70f * scale, sliderH), zh ? "距离" : "DIST", sliderLabel);
            float newDistance = GUI.HorizontalSlider(sliderRect, distance,
                TrainingGymCameraRig.CustomCameraMinDistance, TrainingGymCameraRig.CustomCameraMaxDistance);
            if (!Mathf.Approximately(newDistance, distance))
            {
                distance = newDistance;
                hintDismissed = true;
                ApplyDraft();
            }

            var readout = Style(cjk, Mathf.Max(9, Mathf.RoundToInt(10f * scale)), Soft, FontStyle.Normal, TextAnchor.MiddleCenter);
            GUI.Label(new Rect(bar.x, sliderY + sliderH + 2f * scale, bar.width, 18f * scale),
                string.Format(zh ? "距离 {0:F1} · 俯仰 {1:F2} · 环绕 {2:F0}°" : "DIST {0:F1} · PITCH {1:F2} · YAW {2:F0}°",
                    distance, pitch, yaw * Mathf.Rad2Deg), readout);

            // 拖拽区：顶部栏以下到滑块以上的整片画面
            float dragTop = slotY + 34f * scale;
            var dragRect = new Rect(safe.x, dragTop, safe.width, Mathf.Max(40f, sliderY - dragTop - 4f * scale));
            DrawFrame(dragRect, scale);
            if (!hintDismissed)
            {
                var hint = Style(cjk, fontSize, new Color(1f, 1f, 1f, 0.86f), FontStyle.Normal, TextAnchor.MiddleCenter);
                GUI.Label(new Rect(dragRect.x, dragRect.center.y - 26f * scale, dragRect.width, 24f * scale),
                    zh ? "拖动画面旋转视角" : "DRAG TO ORBIT", hint);
                var sub = Style(cjk, Mathf.Max(9, Mathf.RoundToInt(10f * scale)), new Color(1f, 1f, 1f, 0.62f), FontStyle.Normal, TextAnchor.MiddleCenter);
                GUI.Label(new Rect(dragRect.x, dragRect.center.y + 2f * scale, dragRect.width, 22f * scale),
                    zh ? "水平拖动可 360° 环绕；上下拖动调整俯仰，双指捏合调整距离"
                       : "Drag horizontally for 360°; vertically for pitch; pinch to zoom.",
                    sub);
            }

            PollInput(dragRect);
        }

        private void DrawFrame(Rect rect, float scale)
        {
            float t = Mathf.Max(1f, 1.2f * scale);
            float len = 18f * scale;
            Color c = new Color(1f, 1f, 1f, 0.34f);
            Fill(new Rect(rect.x, rect.y, len, t), c);
            Fill(new Rect(rect.x, rect.y, t, len), c);
            Fill(new Rect(rect.xMax - len, rect.y, len, t), c);
            Fill(new Rect(rect.xMax - t, rect.y, t, len), c);
            Fill(new Rect(rect.x, rect.yMax - t, len, t), c);
            Fill(new Rect(rect.x, rect.yMax - len, t, len), c);
            Fill(new Rect(rect.xMax - len, rect.yMax - t, len, t), c);
            Fill(new Rect(rect.xMax - t, rect.yMax - len, t, len), c);
        }

        private static GUIStyle Style(Font cjk, int fontSize, Color color, FontStyle fontStyle, TextAnchor anchor)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                fontStyle = fontStyle,
                alignment = anchor,
                richText = false,
                wordWrap = false
            };
            if (cjk != null) style.font = cjk;
            style.normal.textColor = color;
            return style;
        }

        private static bool Button(Rect rect, string text, float scale, int fontSize, Font cjk,
            bool gold = false, bool active = false)
        {
            bool hot = rect.Contains(new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y));
            Fill(new Rect(rect.x - 1f * scale, rect.y - 1f * scale, rect.width + 2f * scale, rect.height + 2f * scale), Color.black);
            Fill(rect, gold ? (hot ? new Color(1f, 0.89f, 0.45f) : Gold)
                            : (active ? new Color(0.42f, 0.40f, 0.24f) : (hot ? BtnHot : BtnIdle)));
            var style = Style(cjk, fontSize, gold ? Color.black : Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
            GUI.Label(rect, text, style);
            // 触屏点按统一走 Input.Touch，避免 IMGUI 触摸事件与自绘矩形坐标不一致导致的空点击。
            return TapHit(rect);
        }

        private static bool TapHit(Rect rect)
        {
            if (Input.touchCount == 1 && Input.GetTouch(0).phase == TouchPhase.Ended)
            {
                Vector2 p = new Vector2(Input.GetTouch(0).position.x, Screen.height - Input.GetTouch(0).position.y);
                return rect.Contains(p);
            }
            if (Input.GetMouseButtonUp(0))
            {
                Vector2 p = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                return rect.Contains(p);
            }
            return false;
        }

        private static void Fill(Rect rect, Color color)
        {
            Color original = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = original;
        }
    }
}
