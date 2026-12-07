using System;
using System.Collections.Generic;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// QD-17 locker 3D turntable: ports the frozen web custom player workshop
    /// (src/avatar-customizer.js + src/player-locker-preview.js). Builds a voxel custom player on a
    /// dedicated preview stage (layer 30) rendered through its own camera/RenderTexture, so the IMGUI
    /// locker page can show a finger-draggable 360-degree model that re-dresses live and persists to
    /// PlayerPrefs under the same aiba_custom_player_v1 key as the web build.
    /// </summary>
    public sealed class AiBALocker3DPreviewRig : MonoBehaviour
    {
        public const string PrefKey = "aiba_custom_player_v1";
        public const string ActivePrefKey = "aiba_custom_active_v1";
        private const int PreviewLayer = 30;
        private const int TexWidth = 640;
        private const int TexHeight = 760;

        [Serializable]
        public sealed class CustomPlayerState
        {
            public string name = "自建球员";
            public string num = "88";
            public string jersey = "laker";
            public string skin = "tan";
            public string hair = "short";
            public string hairColor = "black";
            public string top = "vest";
            public string head = "band";
            public string style = "steady";
            public int shoe;
            public long updatedAt;
        }

        public readonly struct JerseyOption
        {
            public readonly string Id;
            public readonly string Name;
            public readonly uint A;
            public readonly uint B;

            public JerseyOption(string id, string name, uint a, uint b)
            {
                Id = id; Name = name; A = a; B = b;
            }
        }

        public readonly struct LookOption
        {
            public readonly string Id;
            public readonly string Name;
            public readonly string Copy;
            public readonly string Tag;
            public readonly uint Color;
            public readonly float Speed;
            public readonly float Window;
            public readonly float Arc;
            public readonly int R;

            public LookOption(string id, string name, string copy, string tag = "", uint color = 0xffffff,
                float speed = 0f, float window = 0f, float arc = 0f, int r = 0)
            {
                Id = id; Name = name; Copy = copy; Tag = tag; Color = color;
                Speed = speed; Window = window; Arc = arc; R = r;
            }
        }

        public readonly struct ShotStyle
        {
            public readonly string Id;
            public readonly string Name;
            public readonly string Tag;
            public readonly string Copy;
            public readonly string Label;
            public readonly string ArcLabel;
            public readonly float Speed;
            public readonly float Window;
            public readonly float Arc;

            public ShotStyle(string id, string name, string tag, string copy, string label, string arcLabel,
                float speed, float window, float arc)
            {
                Id = id; Name = name; Tag = tag; Copy = copy; Label = label; ArcLabel = arcLabel;
                Speed = speed; Window = window; Arc = arc;
            }
        }

        public readonly struct Profile
        {
            public readonly float Speed;
            public readonly float Window;
            public readonly float Arc;
            public readonly string Label;
            public readonly string ArcLabel;

            public Profile(float speed, float window, float arc, string label, string arcLabel)
            {
                Speed = speed; Window = window; Arc = arc; Label = label; ArcLabel = arcLabel;
            }
        }

        // Same palettes and numbers as the frozen web customizer (src/avatar-customizer.js:13-77).
        public static readonly JerseyOption[] Jerseys =
        {
            new JerseyOption("laker", "湖人紫金", 0x552583, 0xfdb927),
            new JerseyOption("celtic", "凯尔特", 0x007a33, 0xede8d5),
            new JerseyOption("bull", "公牛红黑", 0xce1141, 0x101010),
            new JerseyOption("warrior", "勇士蓝金", 0x1d428a, 0xffc72c),
            new JerseyOption("heat", "热火酒红", 0x98002e, 0xf9a01b),
            new JerseyOption("knick", "尼克斯", 0x006bb6, 0xf58426),
            new JerseyOption("spur", "马刺黑银", 0x14161c, 0xc4ced4),
            new JerseyOption("sun", "太阳紫橙", 0x1d1160, 0xe56020)
        };

        public static readonly LookOption[] Skins =
        {
            new LookOption("light", "浅肤", "", color: 0xf4c89c),
            new LookOption("tan", "小麦", "", color: 0xd9a878),
            new LookOption("brown", "深棕", "", color: 0x9c6b43),
            new LookOption("dark", "黑棕", "", color: 0x6b4a2c)
        };

        public static readonly LookOption[] HairColors =
        {
            new LookOption("black", "黑", "", color: 0x101010),
            new LookOption("brown", "棕", "", color: 0x4a2c12),
            new LookOption("gold", "金", "", color: 0xd4a83a),
            new LookOption("grey", "灰白", "", color: 0xb9bdc4)
        };

        public static readonly LookOption[] Tops =
        {
            new LookOption("vest", "球衣背心", "经典无袖，露臂最利落"),
            new LookOption("hoodie", "连帽衫", "帽子戴头上，街头训练感"),
            new LookOption("sweater", "套头卫衣", "长袖+垂帽，冷天加练风")
        };

        public static readonly LookOption[] Hairs =
        {
            new LookOption("short", "短发", ""),
            new LookOption("fade", "渐变寸头", ""),
            new LookOption("buzz", "板寸", ""),
            new LookOption("afro", "爆炸头", ""),
            new LookOption("cornrows", "脏辫", ""),
            new LookOption("ponytail", "高马尾", ""),
            new LookOption("bun", "发髻", ""),
            new LookOption("flattop", "平头", "")
        };

        public static readonly LookOption[] Heads =
        {
            new LookOption("band", "头带", "准星小增益，无明显短板", "BAL", window: 0.02f),
            new LookOption("mask", "面具", "关键气场强，视野略窄", "MSK", speed: -0.02f, window: -0.03f, r: 4),
            new LookOption("cap", "帽子", "稳定一点，出手慢一点", "CAP", speed: -0.03f, window: 0.02f, r: 1),
            new LookOption("shades", "太阳镜", "看起来冷，起手略慢", "SUN", speed: -0.04f, window: 0.04f, r: 2),
            new LookOption("mascot", "奇葩头套", "移动感强，准星明显变窄", "FUN", speed: 0.06f, window: -0.08f, r: -1)
        };

        public static readonly ShotStyle[] Styles =
        {
            new ShotStyle("speed", "快射型", "快", "出手最快，甜区更窄", "极速出手", "平快急停", 1.14f, 0.94f, 0.99f),
            new ShotStyle("steady", "稳定型", "稳", "甜区更宽，节奏普通", "稳定出手", "标准稳弧", 0.98f, 1.10f, 1.01f),
            new ShotStyle("high", "高弧型", "弧", "弧线漂亮，起手偏慢", "舒展高出手", "高弧慢射", 0.92f, 1.03f, 1.14f),
            new ShotStyle("clutch", "关键型", "杀", "关键更强，常规一般", "关键出手", "关键中高弧", 0.96f, 0.99f, 1.06f)
        };

        public static readonly SneakerColorway[] Shoes = LockerRoomCustomizer.SneakerColorways;

        private static readonly Color StageBackground = new Color(0.043f, 0.067f, 0.098f, 1f);

        private readonly Dictionary<uint, Material> materials = new Dictionary<uint, Material>();
        private CustomPlayerState state;
        private Transform stage;
        private Transform guyRoot;
        private Camera previewCamera;
        private RenderTexture texture;
        private GameObject stageLightKey;
        private GameObject stageLightRim;
        private GameObject stageLightFill;
        private bool previewEnabled;

        public float YawDeg { get; private set; }
        public float PitchDeg { get; private set; }
        public float Zoom { get; private set; } = 1f;
        public bool HasCustom { get; private set; }
        public bool CustomActive
        {
            get => PlayerPrefs.GetInt(ActivePrefKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(ActivePrefKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public RenderTexture PreviewTexture => texture;
        public CustomPlayerState State => state;
        public string Number => NormalizeNumber(state != null ? state.num : null);
        public string DisplayName => string.IsNullOrWhiteSpace(state != null ? state.name : null) ? "自建球员" : state.name;

        public static AiBALocker3DPreviewRig Current { get; private set; }

        public static AiBALocker3DPreviewRig Ensure(GameObject host)
        {
            var rig = host.GetComponent<AiBALocker3DPreviewRig>() ?? host.AddComponent<AiBALocker3DPreviewRig>();
            return rig;
        }

        private void Awake()
        {
            Current = this;
            Load();
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            if (previewCamera != null) previewCamera.targetTexture = null;
            if (texture != null) texture.Release();
            if (stage != null) Destroy(stage.gameObject);
            foreach (var mat in materials.Values)
                if (mat != null) Destroy(mat);
            materials.Clear();
        }

        // ------------------------------------------------------------------ state

        public static string NormalizeNumber(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "88";
            var digits = new System.Text.StringBuilder();
            foreach (char c in raw)
            {
                if (char.IsDigit(c) && digits.Length < 2) digits.Append(c);
            }
            return digits.Length == 0 ? "88" : digits.ToString();
        }

        private void Load()
        {
            HasCustom = PlayerPrefs.HasKey(PrefKey);
            var loaded = new CustomPlayerState();
            string raw = PlayerPrefs.GetString(PrefKey, string.Empty);
            if (!string.IsNullOrEmpty(raw))
            {
                try
                {
                    var parsed = JsonUtility.FromJson<CustomPlayerState>(raw);
                    if (parsed != null) loaded = parsed;
                }
                catch (Exception error)
                {
                    Debug.LogWarning("[QD-17] custom player state unreadable: " + error.Message);
                }
            }
            state = Sanitize(loaded);
        }

        private static CustomPlayerState Sanitize(CustomPlayerState value)
        {
            var clean = new CustomPlayerState
            {
                name = string.IsNullOrWhiteSpace(value.name) ? "自建球员" : value.name.Substring(0, Mathf.Min(10, value.name.Length)),
                num = NormalizeNumber(value.num),
                jersey = OptionId(Jerseys, value.jersey, o => o.Id),
                skin = OptionId(Skins, value.skin, o => o.Id),
                hair = OptionId(Hairs, value.hair, o => o.Id),
                hairColor = OptionId(HairColors, value.hairColor, o => o.Id),
                top = OptionId(Tops, value.top, o => o.Id),
                head = OptionId(Heads, value.head, o => o.Id),
                style = OptionId(Styles, value.style, o => o.Id),
                shoe = Mathf.Clamp(value.shoe, 0, Shoes.Length - 1),
                updatedAt = value.updatedAt
            };
            return clean;
        }

        private static string OptionId<T>(T[] list, string id, Func<T, string> idOf)
        {
            foreach (var option in list)
                if (idOf(option) == id) return id;
            return idOf(list[0]);
        }

        private static T Find<T>(T[] list, string id, Func<T, string> idOf) where T : struct
        {
            foreach (var option in list)
                if (idOf(option) == id) return option;
            return list[0];
        }

        public void Pick(string field, string id)
        {
            if (state == null) return;
            switch (field)
            {
                case "jersey": state.jersey = OptionId(Jerseys, id, o => o.Id); break;
                case "skin": state.skin = OptionId(Skins, id, o => o.Id); break;
                case "hair": state.hair = OptionId(Hairs, id, o => o.Id); break;
                case "hairColor": state.hairColor = OptionId(HairColors, id, o => o.Id); break;
                case "top": state.top = OptionId(Tops, id, o => o.Id); break;
                case "head": state.head = OptionId(Heads, id, o => o.Id); break;
                case "style": state.style = OptionId(Styles, id, o => o.Id); break;
                default: return;
            }
            Persist();
            Rebuild();
        }

        public void PickShoe(int index)
        {
            state.shoe = Mathf.Clamp(index, 0, Shoes.Length - 1);
            Persist();
            Rebuild();
        }

        public void SetNumber(string raw)
        {
            state.num = NormalizeNumber(raw);
            Persist();
        }

        public void StepNumber(int delta)
        {
            int value = int.TryParse(Number, out var parsed) ? parsed : 88;
            value = (value + delta + 100) % 100;
            state.num = value.ToString("00");
            Persist();
        }

        public void SetName(string raw)
        {
            if (raw == null) return;
            state.name = raw.Substring(0, Mathf.Min(10, raw.Length));
            Persist();
        }

        public void Save()
        {
            Persist();
            CustomActive = true;
        }

        public void ResetAll()
        {
            state = new CustomPlayerState();
            Persist();
            HasCustom = false;
            Rebuild();
        }

        private void Persist()
        {
            state.updatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(state));
            PlayerPrefs.Save();
            HasCustom = true;
        }

        public Profile ShotProfile
        {
            get
            {
                var style = Find(Styles, state.style, o => o.Id);
                var head = Find(Heads, state.head, o => o.Id);
                float speed = Mathf.Clamp(style.Speed + head.Speed, 0.82f, 1.2f);
                float window = Mathf.Clamp(style.Window + head.Window, 0.86f, 1.14f);
                float arc = Mathf.Clamp(style.Arc + head.Arc, 0.92f, 1.18f);
                return new Profile(speed, window, arc, style.Label, style.ArcLabel);
            }
        }

        public int Rating
        {
            get
            {
                var profile = ShotProfile;
                var head = Find(Heads, state.head, o => o.Id);
                int bonus = state.style == "clutch" ? 3 : 0;
                return Mathf.Clamp(Mathf.RoundToInt(84f + (profile.Window - 1f) * 36f + (profile.Speed - 1f) * 22f + head.R + bonus), 80, 94);
            }
        }

        public string Summary => $"#{Number} {DisplayName} · {Find(Heads, state.head, o => o.Id).Name} · {ShotProfile.Label}";

        // ------------------------------------------------------------------ stage

        public void SetPreviewEnabled(bool enabled)
        {
            previewEnabled = enabled;
            if (enabled) EnsureStage();
            if (previewCamera != null) previewCamera.enabled = enabled;
        }

        private void EnsureStage()
        {
            if (stage != null) return;
            var stageGo = new GameObject("Qd17LockerPreviewStage") { layer = PreviewLayer };
            stageGo.transform.position = new Vector3(0f, -4000f, 0f);
            stage = stageGo.transform;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "LockerFloor";
            Destroy(floor.GetComponent<Collider>());
            floor.layer = PreviewLayer;
            floor.transform.SetParent(stage, false);
            floor.transform.localScale = new Vector3(1.7f, 0.06f, 1.2f);
            floor.transform.localPosition = new Vector3(0f, -0.03f, 0f);
            floor.GetComponent<Renderer>().sharedMaterial = Mat(0x17202b, 0f);

            var rimRing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rimRing.name = "LockerFloorRim";
            Destroy(rimRing.GetComponent<Collider>());
            rimRing.layer = PreviewLayer;
            rimRing.transform.SetParent(stage, false);
            rimRing.transform.localScale = new Vector3(1.74f, 0.012f, 1.24f);
            rimRing.transform.localPosition = new Vector3(0f, -0.058f, 0f);
            rimRing.GetComponent<Renderer>().sharedMaterial = Mat(0x22405a, 0f);

            CreateLight("LockerKey", new Vector3(2.4f, 3.4f, 2.6f), 0xfff2df, 1.5f, 7f);
            CreateLight("LockerRim", new Vector3(-2.3f, 2.1f, -2.3f), 0x77e7ff, 1.1f, 7f);
            CreateLight("LockerFill", new Vector3(0.3f, 1.4f, 3.2f), 0xcfe6ff, 0.7f, 7f);

            var camGo = new GameObject("Qd17LockerPreviewCamera") { layer = PreviewLayer };
            camGo.transform.SetParent(stage, false);
            previewCamera = camGo.AddComponent<Camera>();
            previewCamera.clearFlags = CameraClearFlags.SolidColor;
            previewCamera.backgroundColor = StageBackground;
            previewCamera.fieldOfView = 31f;
            previewCamera.nearClipPlane = 0.1f;
            previewCamera.farClipPlane = 20f;
            previewCamera.cullingMask = 1 << PreviewLayer;
            previewCamera.allowHDR = false;
            previewCamera.allowMSAA = true;
            texture = new RenderTexture(TexWidth, TexHeight, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 4,
                name = "Qd17LockerPreviewRT"
            };
            texture.Create();
            previewCamera.targetTexture = texture;
            previewCamera.enabled = previewEnabled;

            guyRoot = new GameObject("LockerCustomGuy").transform;
            guyRoot.SetParent(stage, false);
            ApplyView();
            Rebuild();
        }

        private void CreateLight(string name, Vector3 position, uint color, float intensity, float range)
        {
            var go = new GameObject(name) { layer = PreviewLayer };
            go.transform.SetParent(stage, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Hex(color);
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            light.cullingMask = 1 << PreviewLayer;
        }

        private Material Mat(uint hex, float gloss = 0.08f)
        {
            uint key = hex;
            if (materials.TryGetValue(key, out var cached) && cached != null) return cached;
            var mat = new Material(Shader.Find("Standard")) { name = "LockerPreviewMat" };
            mat.color = Hex(hex);
            mat.SetFloat("_Glossiness", gloss);
            mat.SetFloat("_Metallic", 0f);
            materials[key] = mat;
            return mat;
        }

        private static Color Hex(uint rgb) => new Color(
            ((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);

        public void SetView(float yawDeg, float pitchDeg, float zoom = 1f)
        {
            YawDeg = yawDeg;
            PitchDeg = Mathf.Clamp(pitchDeg, -70f, 70f);
            Zoom = Mathf.Clamp(zoom, 0.72f, 1.62f);
            ApplyView();
        }

        public void ResetView()
        {
            SetView(0f, 0f, 1f);
        }

        /// <summary>Finger/mouse drag inside the preview rect (call from OnGUI).</summary>
        public void HandleDrag(Rect area)
        {
            var evt = Event.current;
            if (evt == null) return;
            switch (evt.type)
            {
                case EventType.MouseDown:
                    if (evt.button == 0 && area.Contains(evt.mousePosition))
                    {
                        if (evt.clickCount >= 2)
                        {
                            ResetView();
                            evt.Use();
                        }
                    }
                    break;
                case EventType.MouseDrag:
                    if (evt.button == 0 && area.Contains(evt.mousePosition))
                    {
                        SetView(YawDeg + evt.delta.x * 0.8f, PitchDeg + evt.delta.y * 0.6f, Zoom);
                        evt.Use();
                    }
                    break;
                case EventType.ScrollWheel:
                    if (area.Contains(evt.mousePosition))
                    {
                        SetView(YawDeg, PitchDeg, Zoom * Mathf.Exp(-evt.delta.y * 0.02f));
                        evt.Use();
                    }
                    break;
            }
        }

        private void ApplyView()
        {
            if (guyRoot != null)
                guyRoot.localRotation = Quaternion.Euler(0f, YawDeg, 0f);
            if (previewCamera == null || stage == null) return;
            float azimuth = 0.0423f;
            float elevation = 0.0306f + PitchDeg * Mathf.Deg2Rad;
            float radius = 4.25f / Zoom;
            var lookAt = new Vector3(0f, 0.94f, 0f);
            previewCamera.transform.position = stage.position + lookAt + new Vector3(
                Mathf.Sin(azimuth) * Mathf.Cos(elevation) * radius,
                Mathf.Sin(elevation) * radius,
                Mathf.Cos(azimuth) * Mathf.Cos(elevation) * radius);
            previewCamera.transform.LookAt(stage.position + lookAt);
        }

        // ------------------------------------------------------------------ model

        public void Rebuild()
        {
            if (stage == null) return;
            if (guyRoot != null)
            {
                for (int i = guyRoot.childCount - 1; i >= 0; i--)
                    Destroy(guyRoot.GetChild(i).gameObject);
            }
            BuildGuy();
        }

        private void BuildGuy()
        {
            var jersey = Find(Jerseys, state.jersey, o => o.Id);
            uint skinHex = Find(Skins, state.skin, o => o.Id).Color;
            uint hairHex = Find(HairColors, state.hairColor, o => o.Id).Color;
            var shoe = Shoes[Mathf.Clamp(state.shoe, 0, Shoes.Length - 1)];
            bool vest = state.top == "vest";

            // shoes + lower body
            foreach (float side in new[] { -0.115f, 0.115f })
            {
                Box("Sole", new Vector3(0.175f, 0.035f, 0.33f), new Vector3(side, 0.018f, 0.045f), shoe.SoleHex);
                Box("Shoe", new Vector3(0.16f, 0.095f, 0.28f), new Vector3(side, 0.085f, 0.02f), shoe.PrimaryHex);
                Box("ShoeTrim", new Vector3(0.165f, 0.02f, 0.08f), new Vector3(side, 0.105f, 0.15f), shoe.SoleHex);
                Box("Calf", new Vector3(0.135f, 0.34f, 0.15f), new Vector3(side, 0.31f, 0f), skinHex);
                Box("Thigh", new Vector3(0.165f, 0.32f, 0.18f), new Vector3(side, 0.66f, 0f), skinHex);
                Box("ShortsLeg", new Vector3(0.19f, 0.18f, 0.25f), new Vector3(side, 0.83f, 0f), jersey.A);
            }
            Box("Shorts", new Vector3(0.42f, 0.18f, 0.29f), new Vector3(0f, 0.93f, 0f), jersey.A);
            Box("ShortsTrim", new Vector3(0.42f, 0.025f, 0.295f), new Vector3(0f, 0.845f, 0f), jersey.B);

            // torso + jersey trim
            Box("Torso", new Vector3(0.44f, 0.52f, 0.27f), new Vector3(0f, 1.245f, 0f), jersey.A);
            Box("JerseySideL", new Vector3(0.03f, 0.44f, 0.275f), new Vector3(-0.218f, 1.235f, 0f), jersey.B);
            Box("JerseySideR", new Vector3(0.03f, 0.44f, 0.275f), new Vector3(0.218f, 1.235f, 0f), jersey.B);
            Box("Collar", new Vector3(0.2f, 0.05f, 0.28f), new Vector3(0f, 1.5f, 0f), jersey.B);

            // arms (sleeved for hoodie / sweater)
            uint armColor = vest ? skinHex : jersey.A;
            foreach (float side in new[] { -0.285f, 0.285f })
            {
                Box("UpperArm", new Vector3(0.13f, 0.32f, 0.15f), new Vector3(side, 1.31f, 0f), armColor);
                Box("ForeArm", new Vector3(0.115f, 0.30f, 0.13f), new Vector3(side, 1.0f, 0f), armColor);
                Box("Hand", new Vector3(0.1f, 0.12f, 0.11f), new Vector3(side, 0.81f, 0.01f), skinHex);
            }

            // neck + head + face
            Box("Neck", new Vector3(0.11f, 0.08f, 0.11f), new Vector3(0f, 1.535f, 0f), skinHex);
            Box("Head", new Vector3(0.28f, 0.30f, 0.30f), new Vector3(0f, 1.72f, 0f), skinHex);
            Box("EyeL", new Vector3(0.045f, 0.03f, 0.012f), new Vector3(-0.065f, 1.75f, 0.151f), 0x101010);
            Box("EyeR", new Vector3(0.045f, 0.03f, 0.012f), new Vector3(0.065f, 1.75f, 0.151f), 0x101010);
            Box("Mouth", new Vector3(0.07f, 0.012f, 0.012f), new Vector3(0f, 1.655f, 0.151f), 0x5a3a2e);

            BuildHair(hairHex);
            BuildHeadwear(jersey);
            BuildTopOverlay(jersey);
        }

        private void BuildHair(uint hairColor)
        {
            switch (state.hair)
            {
                case "fade":
                    Box("Hair", new Vector3(0.295f, 0.06f, 0.305f), new Vector3(0f, 1.885f, 0f), hairColor);
                    Box("HairFade", new Vector3(0.29f, 0.02f, 0.3f), new Vector3(0f, 1.85f, 0.145f), hairColor);
                    break;
                case "buzz":
                    Box("Hair", new Vector3(0.29f, 0.035f, 0.30f), new Vector3(0f, 1.883f, 0f), hairColor);
                    break;
                case "afro":
                    Box("Hair", new Vector3(0.42f, 0.24f, 0.42f), new Vector3(0f, 1.95f, -0.01f), hairColor);
                    break;
                case "cornrows":
                    Box("Hair", new Vector3(0.3f, 0.05f, 0.305f), new Vector3(0f, 1.885f, 0f), hairColor);
                    for (int i = 0; i < 4; i++)
                        Box("Braid", new Vector3(0.03f, 0.02f, 0.28f), new Vector3(-0.105f + i * 0.07f, 1.915f, 0f), hairColor);
                    break;
                case "ponytail":
                    Box("Hair", new Vector3(0.3f, 0.07f, 0.31f), new Vector3(0f, 1.887f, 0f), hairColor);
                    Box("Tail", new Vector3(0.1f, 0.36f, 0.1f), new Vector3(0f, 1.66f, -0.2f), hairColor);
                    break;
                case "bun":
                    Box("Hair", new Vector3(0.3f, 0.06f, 0.31f), new Vector3(0f, 1.884f, 0f), hairColor);
                    var bun = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    bun.name = "Bun";
                    Destroy(bun.GetComponent<Collider>());
                    bun.layer = PreviewLayer;
                    bun.transform.SetParent(guyRoot, false);
                    bun.transform.localScale = new Vector3(0.16f, 0.16f, 0.16f);
                    bun.transform.localPosition = new Vector3(0f, 1.95f, -0.06f);
                    bun.GetComponent<Renderer>().sharedMaterial = Mat(hairColor);
                    break;
                case "flattop":
                    Box("Hair", new Vector3(0.3f, 0.16f, 0.3f), new Vector3(0f, 1.945f, 0f), hairColor);
                    break;
                default:
                    Box("Hair", new Vector3(0.3f, 0.075f, 0.31f), new Vector3(0f, 1.882f, 0f), hairColor);
                    Box("HairFringe", new Vector3(0.3f, 0.05f, 0.055f), new Vector3(0f, 1.845f, 0.147f), hairColor);
                    break;
            }
        }

        private void BuildHeadwear(JerseyOption jersey)
        {
            switch (state.head)
            {
                case "mask":
                    Box("Mask", new Vector3(0.27f, 0.21f, 0.03f), new Vector3(0f, 1.71f, 0.163f), 0x171a21);
                    Box("MaskEyeL", new Vector3(0.06f, 0.022f, 0.012f), new Vector3(-0.065f, 1.755f, 0.181f), 0xcfe6ff);
                    Box("MaskEyeR", new Vector3(0.06f, 0.022f, 0.012f), new Vector3(0.065f, 1.755f, 0.181f), 0xcfe6ff);
                    Box("MaskVent", new Vector3(0.12f, 0.018f, 0.012f), new Vector3(0f, 1.64f, 0.181f), 0x3c4656);
                    break;
                case "cap":
                    Box("CapCrown", new Vector3(0.3f, 0.095f, 0.315f), new Vector3(0f, 1.9f, 0f), jersey.B);
                    Box("CapBrim", new Vector3(0.27f, 0.028f, 0.15f), new Vector3(0f, 1.865f, 0.225f), jersey.B);
                    break;
                case "shades":
                    Box("Shades", new Vector3(0.3f, 0.022f, 0.035f), new Vector3(0f, 1.777f, 0.158f), 0x101010);
                    Box("ShadeL", new Vector3(0.105f, 0.055f, 0.032f), new Vector3(-0.072f, 1.748f, 0.157f), 0x0b0b0f);
                    Box("ShadeR", new Vector3(0.105f, 0.055f, 0.032f), new Vector3(0.072f, 1.748f, 0.157f), 0x0b0b0f);
                    Box("ShadeTempleL", new Vector3(0.016f, 0.016f, 0.2f), new Vector3(-0.145f, 1.76f, 0.04f), 0x101010);
                    Box("ShadeTempleR", new Vector3(0.016f, 0.016f, 0.2f), new Vector3(0.145f, 1.76f, 0.04f), 0x101010);
                    break;
                case "mascot":
                    Box("MascotHead", new Vector3(0.46f, 0.46f, 0.46f), new Vector3(0f, 1.72f, 0f), jersey.B);
                    Box("MascotEyeL", new Vector3(0.075f, 0.075f, 0.02f), new Vector3(-0.11f, 1.78f, 0.235f), 0x101010);
                    Box("MascotEyeR", new Vector3(0.075f, 0.075f, 0.02f), new Vector3(0.11f, 1.78f, 0.235f), 0x101010);
                    Box("MascotMouth", new Vector3(0.22f, 0.04f, 0.02f), new Vector3(0f, 1.63f, 0.235f), 0x101010);
                    Box("MascotEarL", new Vector3(0.12f, 0.16f, 0.1f), new Vector3(-0.28f, 1.85f, 0f), jersey.B);
                    Box("MascotEarR", new Vector3(0.12f, 0.16f, 0.1f), new Vector3(0.28f, 1.85f, 0f), jersey.B);
                    break;
                default: // band
                    Box("BandFront", new Vector3(0.295f, 0.05f, 0.03f), new Vector3(0f, 1.785f, 0.152f), jersey.B);
                    Box("BandBack", new Vector3(0.295f, 0.05f, 0.03f), new Vector3(0f, 1.785f, -0.152f), jersey.B);
                    Box("BandL", new Vector3(0.03f, 0.05f, 0.305f), new Vector3(-0.152f, 1.785f, 0f), jersey.B);
                    Box("BandR", new Vector3(0.03f, 0.05f, 0.305f), new Vector3(0.152f, 1.785f, 0f), jersey.B);
                    break;
            }
        }

        private void BuildTopOverlay(JerseyOption jersey)
        {
            if (state.top == "hoodie" && state.head != "mascot")
            {
                Box("HoodTop", new Vector3(0.36f, 0.09f, 0.37f), new Vector3(0f, 1.905f, -0.01f), jersey.A);
                Box("HoodBack", new Vector3(0.36f, 0.36f, 0.1f), new Vector3(0f, 1.72f, -0.225f), jersey.A);
                Box("HoodL", new Vector3(0.09f, 0.3f, 0.33f), new Vector3(-0.22f, 1.71f, -0.02f), jersey.A);
                Box("HoodR", new Vector3(0.09f, 0.3f, 0.33f), new Vector3(0.22f, 1.71f, -0.02f), jersey.A);
                Box("HoodTrim", new Vector3(0.34f, 0.03f, 0.05f), new Vector3(0f, 1.84f, 0.17f), jersey.B);
            }
            else if (state.top == "sweater")
            {
                Box("HoodDrop", new Vector3(0.34f, 0.16f, 0.13f), new Vector3(0f, 1.42f, -0.24f), jersey.A);
                Box("HoodDropTip", new Vector3(0.24f, 0.12f, 0.1f), new Vector3(0f, 1.3f, -0.28f), jersey.A);
                Box("SweaterTrim", new Vector3(0.34f, 0.04f, 0.28f), new Vector3(0f, 1.47f, 0f), jersey.B);
            }
        }

        private void Box(string name, Vector3 size, Vector3 center, uint color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.layer = PreviewLayer;
            go.transform.SetParent(guyRoot, false);
            go.transform.localScale = size;
            go.transform.localPosition = center;
            go.GetComponent<Renderer>().sharedMaterial = Mat(color);
        }
    }
}
