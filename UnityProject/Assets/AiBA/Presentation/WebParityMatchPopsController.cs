using System;
using System.Collections.Generic;
using AiBA.Bootstrap;
using AiBA.Contracts;
using AiBA.Gameplay;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// GRK-31 · In-match score pops (#pops), toast (#toast), giant gold 3-2-1 (#countN),
    /// and FINAL RUN cinematic bar (#finalRun). Web: index.html:92-95 + styles.css:174-191
    /// + src/ui/panels.js (toast/popScore) + src/presentation/battle.js (triggerFinalRun)
    /// + countdown* in rack-rush / contest / percent-battle.
    /// Exclusive overlay — does NOT edit WebParityHudRenderer / TrainingGymHudPlaceholder /
    /// dirty RackRushSession / TrainingGymRackRushDriver (PIT-04).
    /// Runtime draws via OnGUI (F1 CSS geometry). Capture path redraws the same state onto a
    /// camera-facing full-screen texture so Editor Camera.Render shots work without PlayMode.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WebParityMatchPopsController : MonoBehaviour
    {
        public const float ToastHoldSeconds = 0.90f;
        public const float ToastFadeSeconds = 0.15f;
        public const float PopAnimSeconds = 1.10f;
        public const float PopPoolSeconds = 1.20f;
        public const float CountdownStepSeconds = 0.75f;
        public const float GoHoldSeconds = 0.50f;
        public const float FinalRunAnimSeconds = 2.35f;
        public const float FinalRunHideSeconds = 2.40f;
        public const int FinalRunScoreMark = 90;
        public const int PopPoolCapacity = 8;

        public static readonly Color Gold = new Color(1f, 0.824f, 0.247f, 1f);       // #ffd23f
        public static readonly Color NeonGreen = new Color(0.486f, 0.988f, 0.420f, 1f); // #7CFC6B
        public static readonly Color BonusRed = new Color(1f, 0.365f, 0.302f, 1f);      // #ff5d4d
        public static readonly Color DeepGreen = new Color(0.329f, 0.878f, 0.353f, 1f); // #54e05a
        public static readonly Color SoftBlue = new Color(0.624f, 0.820f, 1f, 1f);      // #9fd1ff
        public static readonly Color FinalRed = new Color(1f, 0.208f, 0.255f, 1f);      // #ff3541
        public static readonly Color FinalCyan = new Color(0.290f, 0.875f, 1f, 1f);     // #4adfff
        public static readonly Color FinalSmall = new Color(0.604f, 0.698f, 0.773f, 1f); // #9ab2c5

        private TrainingGymRackRushDriver liveDriver;
        private RackRushSession subscribedSession;
        private bool noticeSubscribed;
        private bool snapshotSubscribed;
        private long lastRunId = -1;
        private bool lastPaused;
        private bool verifyForced;
        private bool built;

        private string toastText = "";
        private Color toastColor = Color.white;
        private float toastAge = -1f;
        private bool toastActive;

        private readonly List<PopSlot> pops = new List<PopSlot>(PopPoolCapacity);
        private readonly Stack<PopSlot> popPool = new Stack<PopSlot>(PopPoolCapacity);

        private bool countdownActive;
        private int countdownValue; // 3..1, 0 = GO!
        private float countdownAge;
        private bool countdownIsGo;

        private bool finalRunActive;
        private bool finalRunLatched;
        private float finalRunAge;
        private int finalRunMe;
        private int finalRunOp;
        private int lastMeScore;
        private int lastOpScore;

        private Transform overlayRoot;
        private MeshRenderer overlayMr;
        private Material overlayMat;
        private Texture2D overlayTex;
        private Camera boundCam;
        private bool overlayDirty = true;

        private struct PopSlot
        {
            public bool active;
            public string text;
            public Color color;
            public float age;
            public float x01; // 0..1 screen x (Web left%)
            public float y01; // 0..1 screen y (Web top%)
        }

        public bool IsBuilt => built;
        public bool IsToastActive => toastActive;
        public bool IsCountdownActive => countdownActive;
        public bool IsFinalRunActive => finalRunActive;
        public bool IsPaused => lastPaused;
        public int ActivePopCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < pops.Count; i++) if (pops[i].active) n++;
                return n;
            }
        }
        public int CountdownValue => countdownValue;
        public bool CountdownIsGo => countdownIsGo;
        public float FinalRunAge => finalRunAge;
        public string ToastText => toastText;
        public bool VerifyForced => verifyForced;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoMount()
        {
            try
            {
                if (FindFirstObjectByType<WebParityMatchPopsController>() != null) return;
                var host = new GameObject("WebParityMatchPopsController");
                DontDestroyOnLoad(host);
                host.AddComponent<WebParityMatchPopsController>();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[GRK-31] AutoMount skipped: " + ex.Message);
            }
        }

        private void Awake()
        {
            EnsureBuilt();
            ResolveRefs();
            TrySubscribe();
        }

        private void OnEnable()
        {
            ResolveRefs();
            TrySubscribe();
        }

        private void OnDisable() => Unsubscribe();

        private void OnDestroy()
        {
            Unsubscribe();
            TearDownOwned();
        }

        private void LateUpdate()
        {
            if (verifyForced) return;
            ResolveRefs();
            TrySubscribe();
            SyncPauseFromDriver();
            if (lastPaused) return;
            StepTime(Time.unscaledDeltaTime);
            SyncOverlayQuad();
        }

        public void ForceActivateForVerify(Camera cam)
        {
            verifyForced = true;
            EnsureBuilt();
            SetPaused(false);
            boundCam = cam != null ? cam : Camera.main;
            BindOverlayToCamera(boundCam);
            if (overlayRoot != null) overlayRoot.gameObject.SetActive(true);
            overlayDirty = true;
            RedrawOverlayTexture(720, 1280);
        }

        public void SetPaused(bool paused)
        {
            lastPaused = paused;
        }

        public void ResetOnSwitch()
        {
            ClearToast();
            ClearPops();
            StopCountdown();
            ResetFinalRunVisualOnly();
            finalRunLatched = false;
            lastMeScore = 0;
            lastOpScore = 0;
            lastRunId = -1;
            overlayDirty = true;
            if (verifyForced) RedrawOverlayTexture(720, 1280);
        }

        public void StepTime(float dt)
        {
            if (dt <= 0f) return;
            if (lastPaused) return;

            if (toastActive)
            {
                toastAge += dt;
                if (toastAge >= ToastHoldSeconds + ToastFadeSeconds)
                    ClearToast();
                else
                    overlayDirty = true;
            }

            for (int i = 0; i < pops.Count; i++)
            {
                var p = pops[i];
                if (!p.active) continue;
                p.age += dt;
                if (p.age >= PopPoolSeconds)
                {
                    p.active = false;
                    pops[i] = p;
                    popPool.Push(p);
                }
                else
                {
                    pops[i] = p;
                    overlayDirty = true;
                }
            }

            if (countdownActive)
            {
                countdownAge += dt;
                float hold = countdownIsGo ? GoHoldSeconds : CountdownStepSeconds;
                if (countdownAge >= hold)
                {
                    if (countdownIsGo || countdownValue <= 0)
                    {
                        StopCountdown();
                    }
                    else
                    {
                        countdownValue -= 1;
                        countdownAge = 0f;
                        if (countdownValue <= 0)
                        {
                            countdownIsGo = true;
                            countdownValue = 0;
                        }
                        overlayDirty = true;
                    }
                }
                else overlayDirty = true;
            }

            if (finalRunActive)
            {
                finalRunAge += dt;
                if (finalRunAge >= FinalRunHideSeconds)
                    ResetFinalRunVisualOnly();
                else
                    overlayDirty = true;
            }

            if (overlayDirty && verifyForced)
                RedrawOverlayTexture(720, 1280);
        }

        public void ShowToast(string text, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;
            toastText = text;
            toastColor = color.a <= 0.01f ? Color.white : color;
            toastAge = 0f;
            toastActive = true;
            overlayDirty = true;
            if (verifyForced) RedrawOverlayTexture(720, 1280);
        }

        public void PopScore(string text, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;
            PopSlot slot;
            if (popPool.Count > 0) slot = popPool.Pop();
            else slot = new PopSlot();
            slot.active = true;
            slot.text = text;
            slot.color = color.a <= 0.01f ? NeonGreen : color;
            slot.age = 0f;
            // Web panels.js: left=(45+rnd(0,10))+"%"; top="32%"
            slot.x01 = 0.45f + UnityEngine.Random.Range(0f, 0.10f);
            slot.y01 = 0.32f;
            bool replaced = false;
            for (int i = 0; i < pops.Count; i++)
            {
                if (!pops[i].active)
                {
                    pops[i] = slot;
                    replaced = true;
                    break;
                }
            }
            if (!replaced)
            {
                if (pops.Count >= PopPoolCapacity)
                {
                    // Drop oldest
                    pops[0] = slot;
                }
                else pops.Add(slot);
            }
            overlayDirty = true;
            if (verifyForced) RedrawOverlayTexture(720, 1280);
        }

        public void StartMatchCountdown(int from = 3)
        {
            countdownActive = true;
            countdownValue = Mathf.Clamp(from, 1, 3);
            countdownIsGo = false;
            countdownAge = 0f;
            overlayDirty = true;
            if (verifyForced) RedrawOverlayTexture(720, 1280);
        }

        public void StopCountdown()
        {
            countdownActive = false;
            countdownIsGo = false;
            countdownValue = 0;
            countdownAge = 0f;
            overlayDirty = true;
        }

        /// <summary>
        /// Web triggerFinalRun: Percent Battle when max(me,op) crosses 90.
        /// Visual bar + toast; does not mutate gameplay state.
        /// </summary>
        public void TriggerFinalRun(int me, int op)
        {
            if (finalRunLatched && !verifyForced) return;
            finalRunLatched = true;
            finalRunActive = true;
            finalRunAge = 0f;
            finalRunMe = me;
            finalRunOp = op;
            ShowToast($"FINAL RUN · {me} : {op}", Gold);
            overlayDirty = true;
            if (verifyForced) RedrawOverlayTexture(720, 1280);
        }

        public void ResetFinalRunVisualOnly()
        {
            finalRunActive = false;
            finalRunAge = 0f;
            overlayDirty = true;
        }

        public void ForceShowToastForVerify(string text, Color color)
        {
            ShowToast(text, color);
            toastAge = 0.20f; // mid-hold, fully opaque
        }

        public void ForceShowPopForVerify(string text, Color color, float age = 0.20f)
        {
            ClearPops();
            PopScore(text, color);
            if (pops.Count > 0)
            {
                var p = pops[0];
                p.age = Mathf.Clamp(age, 0f, PopAnimSeconds);
                p.x01 = 0.50f;
                p.y01 = 0.32f;
                pops[0] = p;
            }
            overlayDirty = true;
            RedrawOverlayTexture(720, 1280);
        }

        public void ForceShowCountdownForVerify(int n, bool go = false)
        {
            countdownActive = true;
            countdownIsGo = go;
            countdownValue = go ? 0 : Mathf.Clamp(n, 1, 3);
            countdownAge = 0.10f;
            overlayDirty = true;
            RedrawOverlayTexture(720, 1280);
        }

        public void ForceShowFinalRunForVerify(int me, int op, float age = 0.40f)
        {
            finalRunLatched = false; // allow re-trigger in verify
            TriggerFinalRun(me, op);
            finalRunAge = Mathf.Clamp(age, 0.12f, 0.72f * FinalRunAnimSeconds); // peak opacity window
            ClearToast(); // keep frame focused on bar; toast is separate shot
            overlayDirty = true;
            RedrawOverlayTexture(720, 1280);
        }

        /// <summary>
        /// Bake current overlay state onto an RGB screenshot (Editor capture path).
        /// Avoids depending on transparent quad / URP blending under batchmode.
        /// </summary>
        public void CompositeOntoRgb(Texture2D rgb)
        {
            if (rgb == null) return;
            RedrawOverlayTexture(rgb.width, rgb.height);
            if (overlayTex == null) return;
            var over = overlayTex.GetPixels32();
            var under = rgb.GetPixels32();
            int n = Math.Min(under.Length, over.Length);
            for (int i = 0; i < n; i++)
            {
                var o = over[i];
                if (o.a < 8) continue;
                under[i] = Blend(under[i], o);
            }
            rgb.SetPixels32(under);
            rgb.Apply(false);
        }

        public void EditorCapturePump(float dt)
        {
            bool was = lastPaused;
            lastPaused = false;
            StepTime(dt);
            lastPaused = was;
            SyncOverlayQuad();
            RedrawOverlayTexture(720, 1280);
        }

        private void OnGUI()
        {
            if (verifyForced) return; // capture path uses camera quad
            if (Application.isBatchMode) return;
            if (!toastActive && ActivePopCount == 0 && !countdownActive && !finalRunActive) return;

            Rect safe = Screen.safeArea;
            Rect safeGui = new Rect(safe.x, Screen.height - (safe.y + safe.height), safe.width, safe.height);
            float scale = Mathf.Min(safeGui.width / 390f, safeGui.height / 844f);
            DrawOverlayGui(safeGui, scale, Screen.width, Screen.height);
        }

        private void DrawOverlayGui(Rect safeGui, float scale, float screenW, float screenH)
        {
            // FINAL RUN bar — Web #finalRun top:42%
            if (finalRunActive)
            {
                float t = FinalRunOpacity01(finalRunAge);
                if (t > 0.01f)
                {
                    float barH = 96f * scale;
                    float y = screenH * 0.42f - barH * 0.35f;
                    var bar = new Rect(0f, y, screenW, barH);
                    Color bg = new Color(3f / 255f, 5f / 255f, 10f / 255f, 0.88f * t);
                    WebParityHudRenderer.FillRect(bar, bg);
                    WebParityHudRenderer.FillRect(new Rect(0f, bar.y, screenW, 3f * scale), new Color(FinalRed.r, FinalRed.g, FinalRed.b, t));
                    WebParityHudRenderer.FillRect(new Rect(0f, bar.yMax - 3f * scale, screenW, 3f * scale), new Color(FinalCyan.r, FinalCyan.g, FinalCyan.b, t));
                    DrawDashedHLine(bar.y + 10f * scale, screenW * 0.28f, FinalRed, t, scale);
                    DrawDashedHLine(bar.yMax - 14f * scale, screenW * 0.28f, FinalCyan, t, scale);

                    var small = new GUIStyle(GUI.skin.label)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        fontSize = Mathf.RoundToInt(9f * scale),
                        fontStyle = FontStyle.Bold,
                        normal = { textColor = new Color(FinalSmall.r, FinalSmall.g, FinalSmall.b, t) }
                    };
                    var big = new GUIStyle(GUI.skin.label)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        fontSize = Mathf.RoundToInt(38f * scale),
                        fontStyle = FontStyle.Bold,
                        normal = { textColor = new Color(1f, 1f, 1f, t) }
                    };
                    var zh = new GUIStyle(GUI.skin.label)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        fontSize = Mathf.RoundToInt(12f * scale),
                        fontStyle = FontStyle.Bold,
                        normal = { textColor = new Color(Gold.r, Gold.g, Gold.b, t) }
                    };
                    float cx = screenW * 0.5f;
                    WebParityHudRenderer.DrawShadowLabel(new Rect(cx - 180f * scale, bar.y + 8f * scale, 360f * scale, 16f * scale), "MATCH POINT PHASE", small, 2f * scale);
                    WebParityHudRenderer.DrawShadowLabel(new Rect(cx - 200f * scale, bar.y + 22f * scale, 400f * scale, 44f * scale), "FINAL RUN", big, 3f * scale);
                    WebParityHudRenderer.DrawShadowLabel(new Rect(cx - 160f * scale, bar.y + 66f * scale, 320f * scale, 20f * scale), "最后冲刺", zh, 2f * scale);
                }
            }

            // Toast — Web #toast top:24%
            if (toastActive)
            {
                float op = ToastOpacity01(toastAge);
                if (op > 0.01f)
                {
                    var style = new GUIStyle(GUI.skin.label)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        fontSize = Mathf.RoundToInt(24f * scale),
                        fontStyle = FontStyle.Bold,
                        normal = { textColor = new Color(toastColor.r, toastColor.g, toastColor.b, op) }
                    };
                    float y = screenH * 0.24f;
                    WebParityHudRenderer.DrawShadowLabel(new Rect(0f, y - 20f * scale, screenW, 48f * scale), toastText, style, 3f * scale);
                }
            }

            // Pops — Web .pop @ top 32%, left 45-55%
            for (int i = 0; i < pops.Count; i++)
            {
                var p = pops[i];
                if (!p.active) continue;
                EvalPopTransform(p.age, out float dyPx, out float sc, out float op);
                if (op <= 0.01f) continue;
                var style = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = Mathf.RoundToInt(30f * scale * sc),
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = new Color(p.color.r, p.color.g, p.color.b, op) }
                };
                float x = screenW * p.x01;
                float y = screenH * p.y01 + dyPx * scale;
                WebParityHudRenderer.DrawShadowLabel(new Rect(x - 120f * scale, y - 24f * scale, 240f * scale, 48f * scale), p.text, style, 3f * scale);
            }

            // Countdown — Web #countN full-screen gold
            if (countdownActive)
            {
                string label = countdownIsGo ? "GO!" : countdownValue.ToString();
                var style = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = Mathf.RoundToInt(110f * scale),
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = Gold }
                };
                WebParityHudRenderer.DrawShadowLabel(new Rect(0f, screenH * 0.5f - 80f * scale, screenW, 160f * scale), label, style, 6f * scale);
            }
        }

        private static void DrawDashedHLine(float y, float halfWidth, Color color, float alpha, float scale)
        {
            float x0 = Screen.width * 0.5f - halfWidth;
            float dash = 22f * scale;
            float gap = 12f * scale;
            float x = x0;
            float xEnd = Screen.width * 0.5f + halfWidth;
            var c = new Color(color.r, color.g, color.b, alpha);
            while (x < xEnd)
            {
                float w = Mathf.Min(dash, xEnd - x);
                WebParityHudRenderer.FillRect(new Rect(x, y, w, 2f * scale), c);
                x += dash + gap;
            }
        }

        private static float ToastOpacity01(float age)
        {
            if (age < 0f) return 0f;
            if (age <= ToastHoldSeconds) return 1f;
            float u = (age - ToastHoldSeconds) / ToastFadeSeconds;
            return 1f - Mathf.Clamp01(u);
        }

        private static void EvalPopTransform(float age, out float dyPx, out float scale, out float opacity)
        {
            // @keyframes popUp 1.1s: 0% scale.6 op0; 15% scale1.15 op1 dy-14; 100% scale1 op0 dy-90
            float t = Mathf.Clamp01(age / PopAnimSeconds);
            if (t <= 0.15f)
            {
                float u = t / 0.15f;
                scale = Mathf.Lerp(0.6f, 1.15f, u);
                dyPx = Mathf.Lerp(0f, -14f, u);
                opacity = u;
            }
            else
            {
                float u = (t - 0.15f) / 0.85f;
                scale = Mathf.Lerp(1.15f, 1f, u);
                dyPx = Mathf.Lerp(-14f, -90f, u);
                opacity = 1f - u;
            }
        }

        private static float FinalRunOpacity01(float age)
        {
            // 0% op0; 12%-72% op1; 100% op0 over 2.35s
            float t = Mathf.Clamp01(age / FinalRunAnimSeconds);
            if (t < 0.12f) return t / 0.12f;
            if (t <= 0.72f) return 1f;
            return 1f - (t - 0.72f) / 0.28f;
        }

        private void EnsureBuilt()
        {
            if (built) return;
            overlayRoot = new GameObject("GRK31_MatchPopsOverlay").transform;
            overlayRoot.SetParent(transform, false);

            overlayTex = new Texture2D(720, 1280, TextureFormat.RGBA32, false)
            {
                name = "GRK31_OverlayTex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            ClearTex(overlayTex, new Color32(0, 0, 0, 0));

            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Transparent") ?? Shader.Find("Universal Render Pipeline/Unlit");
            overlayMat = new Material(shader) { name = "GRK31_OverlayMat" };
            overlayMat.mainTexture = overlayTex;
            if (overlayMat.HasProperty("_Color")) overlayMat.SetColor("_Color", Color.white);
            if (overlayMat.HasProperty("_BaseColor")) overlayMat.SetColor("_BaseColor", Color.white);
            overlayMat.renderQueue = 5000;

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "OverlayQuad";
            quad.transform.SetParent(overlayRoot, false);
            DestroyCollider(quad);
            overlayMr = quad.GetComponent<MeshRenderer>();
            overlayMr.sharedMaterial = overlayMat;
            overlayMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            overlayMr.receiveShadows = false;
            // Hidden until verify / optional bind — runtime uses OnGUI.
            overlayRoot.gameObject.SetActive(false);
            built = true;
        }

        private void SyncOverlayQuad()
        {
            if (!verifyForced) return;
            if (boundCam == null) boundCam = Camera.main;
            BindOverlayToCamera(boundCam);
        }

        private void BindOverlayToCamera(Camera cam)
        {
            if (cam == null || overlayRoot == null || overlayMr == null) return;
            var q = overlayMr.transform;
            q.SetParent(cam.transform, false);
            float dist = Mathf.Max(0.35f, cam.nearClipPlane + 0.12f);
            q.localPosition = new Vector3(0f, 0f, dist);
            q.localRotation = Quaternion.identity;
            float h = 2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float w = h * cam.aspect;
            q.localScale = new Vector3(w, h, 1f);
            overlayRoot.gameObject.SetActive(true);
        }

        private void RedrawOverlayTexture(int w, int h)
        {
            if (overlayTex == null) return;
            if (overlayTex.width != w || overlayTex.height != h)
            {
                overlayTex.Reinitialize(w, h);
            }
            var pixels = new Color32[w * h];
            // transparent clear
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0);

            if (finalRunActive)
            {
                float op = FinalRunOpacity01(finalRunAge);
                if (op > 0.01f)
                {
                    int barH = Mathf.RoundToInt(h * 0.075f);
                    int y0 = Mathf.RoundToInt(h * 0.58f) - barH / 2; // texture y up; visual top~42% from top => from bottom ~58%
                    // Convert CSS top% to texture Y (bottom-up): topFrac from top → ty = h*(1-topFrac) - barH/2
                    y0 = Mathf.RoundToInt(h * (1f - 0.42f)) - barH / 2;
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(0.88f * op * 255f), 0, 255);
                    FillRect(pixels, w, h, 0, y0, w, barH, new Color32(3, 5, 10, a));
                    byte ar = (byte)Mathf.Clamp(Mathf.RoundToInt(op * 255f), 0, 255);
                    FillRect(pixels, w, h, 0, y0 + barH - Mathf.Max(2, barH / 32), w, Mathf.Max(2, barH / 32), new Color32(255, 53, 65, ar));
                    FillRect(pixels, w, h, 0, y0, w, Mathf.Max(2, barH / 32), new Color32(74, 223, 255, ar));
                    DrawDashed(pixels, w, h, y0 + barH / 6, w / 2 - w / 4, w / 2 + w / 4, new Color32(255, 53, 65, ar));
                    DrawDashed(pixels, w, h, y0 + barH - barH / 5, w / 2 - w / 4, w / 2 + w / 4, new Color32(74, 223, 255, ar));
                    DrawLedText(pixels, w, h, w / 2 - 18 * 6, y0 + barH - 18, "MATCH POINT PHASE", 2, new Color32(154, 178, 197, ar));
                    DrawLedText(pixels, w, h, w / 2 - 9 * 14, y0 + barH / 2 - 10, "FINAL RUN", 4, new Color32(255, 255, 255, ar));
                    // CJK title as Latin fallback on LED atlas + marker (runtime OnGUI shows 最后冲刺)
                    DrawLedText(pixels, w, h, w / 2 - 12 * 6, y0 + 10, "ZUIHOU CHONGCI", 2, new Color32(255, 210, 63, ar));
                }
            }

            if (toastActive)
            {
                float op = ToastOpacity01(toastAge);
                if (op > 0.01f)
                {
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(op * 255f), 0, 255);
                    int y = Mathf.RoundToInt(h * (1f - 0.24f)) - 20;
                    var col = (Color32)toastColor;
                    col.a = a;
                    string ascii = ToLedSafe(toastText);
                    int scale = 3;
                    int tw = ascii.Length * 6 * scale;
                    DrawLedText(pixels, w, h, (w - tw) / 2, y, ascii, scale, col);
                }
            }

            for (int i = 0; i < pops.Count; i++)
            {
                var p = pops[i];
                if (!p.active) continue;
                EvalPopTransform(p.age, out float dyPx, out float sc, out float op);
                if (op <= 0.01f) continue;
                byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(op * 255f), 0, 255);
                var col = (Color32)p.color; col.a = a;
                int scale = Mathf.Max(2, Mathf.RoundToInt(4f * sc));
                string ascii = ToLedSafe(p.text);
                int tw = ascii.Length * 6 * scale;
                int x = Mathf.RoundToInt(w * p.x01) - tw / 2;
                // CSS top 32% + dyPx (dy negative upward). Texture Y bottom-up.
                int y = Mathf.RoundToInt(h * (1f - p.y01) + dyPx * (h / 1280f)) - 10;
                DrawLedText(pixels, w, h, x, y, ascii, scale, col);
            }

            if (countdownActive)
            {
                string label = countdownIsGo ? "GO!" : countdownValue.ToString();
                int scale = countdownIsGo ? 10 : 14;
                int tw = label.Length * 6 * scale;
                int x = (w - tw) / 2;
                int y = h / 2 - 3 * scale;
                DrawLedText(pixels, w, h, x, y, label, scale, new Color32(255, 210, 63, 255));
            }

            // Diagnostic watermark when verifyForced
            if (verifyForced)
            {
                DrawLedText(pixels, w, h, 12, 12, "GRK31 DIAGNOSTIC", 2, new Color32(255, 210, 63, 160));
            }

            overlayTex.SetPixels32(pixels);
            overlayTex.Apply(false);
            if (overlayMat != null) overlayMat.mainTexture = overlayTex;
            overlayDirty = false;
        }

        private static string ToLedSafe(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            // Keep ASCII; map common score marks; drop unsupported CJK for LED atlas.
            var chars = s.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                if (c == '＋') chars[i] = '+';
                else if (c == '✔' || c == '✓') chars[i] = '*';
                else if (c == '·') chars[i] = '.';
                else if (c > 127) chars[i] = ' ';
            }
            return new string(chars).Replace("  ", " ").Trim();
        }

        private static void ClearTex(Texture2D tex, Color32 c)
        {
            var px = new Color32[tex.width * tex.height];
            for (int i = 0; i < px.Length; i++) px[i] = c;
            tex.SetPixels32(px);
            tex.Apply(false);
        }

        private static void FillRect(Color32[] px, int w, int h, int x, int y, int rw, int rh, Color32 c)
        {
            for (int yy = y; yy < y + rh; yy++)
            {
                if (yy < 0 || yy >= h) continue;
                int row = yy * w;
                for (int xx = x; xx < x + rw; xx++)
                {
                    if (xx < 0 || xx >= w) continue;
                    px[row + xx] = Blend(px[row + xx], c);
                }
            }
        }

        private static void DrawDashed(Color32[] px, int w, int h, int y, int x0, int x1, Color32 c)
        {
            int dash = 22, gap = 12;
            int x = Mathf.Min(x0, x1);
            int end = Mathf.Max(x0, x1);
            while (x < end)
            {
                int dw = Mathf.Min(dash, end - x);
                FillRect(px, w, h, x, y, dw, 2, c);
                x += dash + gap;
            }
        }

        private static void DrawLedText(Color32[] px, int w, int h, int x, int y, string text, int scale, Color32 color)
        {
            int cursor = x;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = char.ToUpperInvariant(text[i]);
                byte[] rows = LedGlyph(ch);
                for (int r = 0; r < 7; r++)
                {
                    byte bits = rows[r];
                    int py = y + (6 - r) * scale;
                    for (int c = 0; c < 5; c++)
                    {
                        if ((bits & (1 << (4 - c))) == 0) continue;
                        FillRect(px, w, h, cursor + c * scale, py, scale, scale, color);
                    }
                }
                cursor += 6 * scale;
            }
        }

        private static Color32 Blend(Color32 under, Color32 over)
        {
            if (over.a >= 250) return over;
            if (over.a == 0) return under;
            float a = over.a / 255f;
            float ia = 1f - a;
            return new Color32(
                (byte)(over.r * a + under.r * ia),
                (byte)(over.g * a + under.g * ia),
                (byte)(over.b * a + under.b * ia),
                (byte)Mathf.Clamp(under.a + over.a, 0, 255));
        }

        private static byte[] LedGlyph(char ch) => ch switch
        {
            '0' => new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E },
            '1' => new byte[] { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E },
            '2' => new byte[] { 0x0E, 0x11, 0x01, 0x02, 0x04, 0x08, 0x1F },
            '3' => new byte[] { 0x1E, 0x01, 0x01, 0x0E, 0x01, 0x01, 0x1E },
            '4' => new byte[] { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 },
            '5' => new byte[] { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E },
            '6' => new byte[] { 0x06, 0x08, 0x10, 0x1E, 0x11, 0x11, 0x0E },
            '7' => new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 },
            '8' => new byte[] { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E },
            '9' => new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C },
            'A' => new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
            'B' => new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E },
            'C' => new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E },
            'D' => new byte[] { 0x1E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x1E },
            'E' => new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F },
            'F' => new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10 },
            'G' => new byte[] { 0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0F },
            'H' => new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
            'I' => new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E },
            'J' => new byte[] { 0x01, 0x01, 0x01, 0x01, 0x11, 0x11, 0x0E },
            'K' => new byte[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 },
            'L' => new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F },
            'M' => new byte[] { 0x11, 0x1B, 0x15, 0x11, 0x11, 0x11, 0x11 },
            'N' => new byte[] { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 },
            'O' => new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
            'P' => new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 },
            'R' => new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 },
            'S' => new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E },
            'T' => new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 },
            'U' => new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
            'V' => new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 },
            'W' => new byte[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x1B, 0x11 },
            'X' => new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11 },
            'Y' => new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04, 0x04 },
            'Z' => new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F },
            '+' => new byte[] { 0x00, 0x04, 0x04, 0x1F, 0x04, 0x04, 0x00 },
            '!' => new byte[] { 0x04, 0x04, 0x04, 0x04, 0x04, 0x00, 0x04 },
            '*' => new byte[] { 0x00, 0x04, 0x15, 0x0E, 0x15, 0x04, 0x00 },
            '.' => new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x0C, 0x0C },
            ':' => new byte[] { 0x00, 0x04, 0x00, 0x00, 0x04, 0x00, 0x00 },
            '-' => new byte[] { 0x00, 0x00, 0x00, 0x1F, 0x00, 0x00, 0x00 },
            ' ' => new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 },
            _ => new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00 }
        };

        private void ResolveRefs()
        {
            if (liveDriver == null)
                liveDriver = FindFirstObjectByType<TrainingGymRackRushDriver>();
        }

        private void TrySubscribe()
        {
            ResolveRefs();
            if (liveDriver == null || liveDriver.Session == null) return;
            if (subscribedSession == liveDriver.Session && noticeSubscribed && snapshotSubscribed) return;
            Unsubscribe();
            subscribedSession = liveDriver.Session;
            subscribedSession.NoticePublished += HandleNotice;
            subscribedSession.SnapshotPublished += HandleSnapshot;
            noticeSubscribed = true;
            snapshotSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (subscribedSession != null)
            {
                if (noticeSubscribed) subscribedSession.NoticePublished -= HandleNotice;
                if (snapshotSubscribed) subscribedSession.SnapshotPublished -= HandleSnapshot;
            }
            noticeSubscribed = false;
            snapshotSubscribed = false;
            subscribedSession = null;
        }

        private void SyncPauseFromDriver()
        {
            bool paused = GrkVenueFxLifecycle.IsGameplayFrozen(liveDriver);
            if (paused == lastPaused) return;
            lastPaused = paused;
        }

        private void HandleNotice(RackRushNotice notice)
        {
            if (lastPaused && !verifyForced) return;
            if (notice.kind != RackRushEvent.ShotResolved) return;
            bool made = notice.made || notice.points > 0;
            if (!made) return;

            int pts = Mathf.Max(0, notice.points);
            Color col = ColorForPoints(pts);
            if (pts > 0) PopScore("+" + pts, col);
            else PopScore("* MAKE", NeonGreen);
        }

        private void HandleSnapshot(RackRushSnapshot snap)
        {
            if (snap.runId != lastRunId)
            {
                // New run — clear leftovers (GRK-22 style) but do NOT auto-start countdown
                // into a live shootable session (would be cosmetic-only / misleading).
                if (lastRunId != -1) ResetOnSwitch();
                lastRunId = snap.runId;
                finalRunLatched = false;
                lastMeScore = snap.totalScore;
                lastOpScore = liveDriver != null ? liveDriver.Session.OpponentScore : 0;
            }

            int me = snap.totalScore;
            int op = liveDriver != null ? liveDriver.Session.OpponentScore : 0;
            TryAutoFinalRun(me, op);
            lastMeScore = me;
            lastOpScore = op;
        }

        private void TryAutoFinalRun(int me, int op)
        {
            if (finalRunLatched || finalRunActive) return;
            if (liveDriver == null || liveDriver.Session == null) return;
            if (liveDriver.Session.Mode != GameModeKind.PercentBattle) return;
            int prevMax = Mathf.Max(lastMeScore, lastOpScore);
            int nowMax = Mathf.Max(me, op);
            if (prevMax < FinalRunScoreMark && nowMax >= FinalRunScoreMark)
                TriggerFinalRun(Mathf.Min(me, 100), Mathf.Min(op, 100));
        }

        public static Color ColorForPoints(int pts)
        {
            if (pts >= 10) return Gold;          // midcourt / super
            if (pts >= 3) return DeepGreen;      // deep 3 heuristic
            if (pts == 2) return NeonGreen;
            if (pts == 1) return NeonGreen;
            return NeonGreen;
        }

        private void ClearToast()
        {
            toastActive = false;
            toastAge = -1f;
            toastText = "";
            overlayDirty = true;
        }

        private void ClearPops()
        {
            for (int i = 0; i < pops.Count; i++)
            {
                var p = pops[i];
                if (!p.active) continue;
                p.active = false;
                pops[i] = p;
                popPool.Push(p);
            }
            overlayDirty = true;
        }

        private void TearDownOwned()
        {
            if (overlayMat != null)
            {
                if (Application.isPlaying) Destroy(overlayMat);
                else DestroyImmediate(overlayMat);
                overlayMat = null;
            }
            if (overlayTex != null)
            {
                if (Application.isPlaying) Destroy(overlayTex);
                else DestroyImmediate(overlayTex);
                overlayTex = null;
            }
            if (overlayRoot != null)
            {
                if (Application.isPlaying) Destroy(overlayRoot.gameObject);
                else DestroyImmediate(overlayRoot.gameObject);
                overlayRoot = null;
            }
            built = false;
        }

        private static void DestroyCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }
    }
}
