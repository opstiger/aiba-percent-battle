using System;
using System.Collections.Generic;
using System.Text;
using AiBA.Bootstrap;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    public enum GearSlot { Shoes, Sleeve, Knee, Compression, Band }

    public enum GearStat { Speed, Aim, Clutch, Stamina, Recovery, Cost }

    public readonly struct GearModifiers
    {
        public readonly float Speed;
        public readonly float Aim;
        public readonly float Clutch;
        public readonly float StaminaMax;
        public readonly float Cost;
        public readonly float Recovery;

        public GearModifiers(float speed, float aim, float clutch, float staminaMax, float cost, float recovery)
        {
            Speed = speed;
            Aim = aim;
            Clutch = clutch;
            StaminaMax = staminaMax;
            Cost = cost;
            Recovery = recovery;
        }

        public static GearModifiers Neutral => new GearModifiers(1f, 1f, 0f, 1f, 1f, 1f);
    }

    public readonly struct GearItem
    {
        public readonly string Id;
        public readonly string Name;
        public readonly string Description;
        public readonly uint ColorHex;
        public readonly GearStat Stat;
        public readonly float Amount;
        public readonly bool HasDualMods;
        public readonly float Speed;
        public readonly float Aim;
        public readonly float Clutch;
        public readonly float Stamina;
        public readonly float Cost;
        public readonly float Recovery;

        // Single-stat item (src/gear.js CATALOG: stat + amt).
        public GearItem(string id, string name, uint colorHex, string description, GearStat stat, float amount)
        {
            Id = id;
            Name = name;
            Description = description;
            ColorHex = colorHex;
            Stat = stat;
            Amount = amount;
            HasDualMods = false;
            Speed = Aim = Clutch = Stamina = Cost = Recovery = 0f;
        }

        // Multiplier item with explicit mods (head-mask / head-cap / head-shades / head-hoodie / head-weird).
        public GearItem(string id, string name, uint colorHex, string description,
            float speed, float aim, float clutch, float stamina, float cost, float recovery)
        {
            Id = id;
            Name = name;
            Description = description;
            ColorHex = colorHex;
            Stat = GearStat.Aim;
            Amount = 0f;
            HasDualMods = true;
            Speed = speed;
            Aim = aim;
            Clutch = clutch;
            Stamina = stamina;
            Cost = cost;
            Recovery = recovery;
        }
    }

    /// <summary>
    /// QD-16 five-slot / 28-item gear lab ported from the frozen web src/gear.js and
    /// src/rendering/equipment-visuals.js: persisted loadout, one active-slot stat bonus
    /// (aim/speed/clutch wired into ClassicRackRush), and procedural worn visuals that live
    /// on the active shooter's Mixamo bones in both the locker and live gameplay.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AiBAGearEquipController : MonoBehaviour
    {
        public const string PrefKey = "aiba_gear_v1";
        private const int PrefVersion = 1;

        public static readonly GearSlot[] Slots =
        {
            GearSlot.Shoes, GearSlot.Sleeve, GearSlot.Knee, GearSlot.Compression, GearSlot.Band
        };

        public static AiBAGearEquipController Current { get; private set; }

        private static readonly Dictionary<GearSlot, GearItem[]> Catalog = BuildCatalog();
        private static readonly Dictionary<GearSlot, string> SlotNameZh = new Dictionary<GearSlot, string>
        {
            { GearSlot.Shoes, "球鞋" },
            { GearSlot.Sleeve, "护臂护腕" },
            { GearSlot.Knee, "护膝腿套" },
            { GearSlot.Compression, "压缩内搭" },
            { GearSlot.Band, "头部装扮" }
        };
        private static readonly Dictionary<GearSlot, string> SlotNameEn = new Dictionary<GearSlot, string>
        {
            { GearSlot.Shoes, "SHOES" },
            { GearSlot.Sleeve, "SLEEVE" },
            { GearSlot.Knee, "KNEE" },
            { GearSlot.Compression, "COMPRESSION" },
            { GearSlot.Band, "HEAD" }
        };
        private static readonly Dictionary<GearStat, string> StatNameZh = new Dictionary<GearStat, string>
        {
            { GearStat.Speed, "投速" }, { GearStat.Aim, "准星" }, { GearStat.Clutch, "关键" },
            { GearStat.Stamina, "精力" }, { GearStat.Recovery, "回复" }, { GearStat.Cost, "节能" }
        };

        private readonly Dictionary<GearSlot, string> loadout = new Dictionary<GearSlot, string>();
        private GearSlot activeSlot = GearSlot.Shoes;
        private bool hasActive;
        private int revision;

        private Transform lastRig;
        private int builtRevision = -1;
        private readonly List<GameObject> wornVisuals = new List<GameObject>();
        private float nextScanAt;
        private PlayerRosterSwitcher roster;
        private TrainingGymRackRushDriver driver;
        private object lastSession;
        private int pushedRevision = -1;
        private bool warnedMissingBones;

        public int LoadoutRevision => revision;
        public int WornVisualCount => wornVisuals.Count;
        public GearSlot ActiveSlot => activeSlot;
        public bool HasActiveBonus => hasActive && !string.IsNullOrEmpty(ItemIdFor(activeSlot));
        public int TotalCatalogCount
        {
            get
            {
                int total = 0;
                foreach (var entry in Catalog.Values) total += entry.Length;
                return total;
            }
        }

        private void Awake()
        {
            Current = this;
            Load();
            EnsureDriver();
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            ClearVisuals();
        }

        public static GearItem[] ItemsFor(GearSlot slot) => Catalog[slot];

        public static string DisplayName(GearSlot slot) =>
            AiBALocalization.Current == AiBALanguage.ZhCN ? SlotNameZh[slot] : SlotNameEn[slot];

        public static string StatName(GearStat stat) => StatNameZh[stat];

        public string ItemIdFor(GearSlot slot) => loadout.TryGetValue(slot, out var id) ? id : string.Empty;

        public GearItem? ItemFor(GearSlot slot)
        {
            string id = ItemIdFor(slot);
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var item in Catalog[slot])
                if (string.Equals(item.Id, id, StringComparison.Ordinal)) return item;
            return null;
        }

        public GearItem? ActiveItem => hasActive ? ItemFor(activeSlot) : null;

        public string ActiveSummary()
        {
            var item = ActiveItem;
            return item.HasValue ? item.Value.Name + " · " + item.Value.Description : string.Empty;
        }

        public string SlotSummary(GearSlot slot)
        {
            var item = ItemFor(slot);
            return item.HasValue ? item.Value.Name : "未装备";
        }

        public bool IsEquipped(GearSlot slot, string id) =>
            string.Equals(ItemIdFor(slot), id, StringComparison.Ordinal);

        public void Equip(GearSlot slot, string id)
        {
            if (!Catalog.TryGetValue(slot, out var items)) return;
            bool exists = false;
            foreach (var item in items)
                if (string.Equals(item.Id, id, StringComparison.Ordinal)) { exists = true; break; }
            if (!exists) return;

            if (IsEquipped(slot, id)) loadout[slot] = string.Empty;
            else loadout[slot] = id;

            if (!string.IsNullOrEmpty(loadout[slot]) && !hasActive)
            {
                activeSlot = slot;
                hasActive = true;
            }
            else if (string.IsNullOrEmpty(loadout[slot]) && hasActive && activeSlot == slot)
            {
                hasActive = false;
                foreach (var candidate in Slots)
                {
                    if (!string.IsNullOrEmpty(ItemIdFor(candidate)))
                    {
                        activeSlot = candidate;
                        hasActive = true;
                        break;
                    }
                }
            }

            revision++;
            Save();
            RebuildVisuals();
            PushModifiers(force: true);
        }

        public void SetActiveSlot(GearSlot slot)
        {
            if (string.IsNullOrEmpty(ItemIdFor(slot))) return;
            activeSlot = slot;
            hasActive = true;
            revision++;
            Save();
            PushModifiers(force: true);
        }

        public GearModifiers Mods()
        {
            var mods = GearModifiers.Neutral;
            if (!hasActive) return mods;
            var item = ItemFor(activeSlot);
            if (!item.HasValue) return mods;
            return Apply(item.Value, mods);
        }

        private static GearModifiers Apply(GearItem item, GearModifiers m)
        {
            float speed = m.Speed, aim = m.Aim, clutch = m.Clutch, stamina = m.StaminaMax, cost = m.Cost, recovery = m.Recovery;
            if (item.HasDualMods)
            {
                speed += item.Speed;
                aim += item.Aim;
                clutch += item.Clutch;
                stamina += item.Stamina;
                cost += item.Cost;
                recovery += item.Recovery;
                speed = Mathf.Max(0.7f, speed);
                aim = Mathf.Max(0.72f, aim);
                cost = Mathf.Max(0.55f, cost);
            }
            else
            {
                switch (item.Stat)
                {
                    case GearStat.Speed: speed += item.Amount; break;
                    case GearStat.Aim: aim += item.Amount; break;
                    case GearStat.Clutch: clutch = item.Amount; break;
                    case GearStat.Stamina: stamina += item.Amount; break;
                    case GearStat.Cost: cost -= item.Amount; break;
                    case GearStat.Recovery: recovery += item.Amount; break;
                }
            }
            return new GearModifiers(speed, aim, clutch, stamina, cost, recovery);
        }

        /// <summary>Clutch window mirrors the frozen web: last-shot is always clutch, percent battle from 85 points,
        /// and timed modes inside the final 10 seconds.</summary>
        public static bool IsClutchActive(int remainingTicks, bool percentBattle, int myScore, int opponentScore) =>
            (percentBattle && Math.Max(myScore, opponentScore) >= 85) || (remainingTicks > 0 && remainingTicks <= 10 * 60);

        private void Update()
        {
            if (Time.unscaledTime < nextScanAt) return;
            nextScanAt = Time.unscaledTime + 0.3f;
            EnsureDriver();

            var rig = ResolveActiveRig();
            if (rig != lastRig || revision != builtRevision)
                RebuildVisuals(rig);

            PushModifiers(force: false);
        }

        private void EnsureDriver()
        {
            if (roster == null) roster = FindFirstObjectByType<PlayerRosterSwitcher>();
            if (driver == null) driver = FindFirstObjectByType<TrainingGymRackRushDriver>();
        }

        private void PushModifiers(bool force)
        {
            if (driver == null) return;
            var session = driver.Session;
            if (session == null) return;
            if (!force && ReferenceEquals(session, lastSession) && revision == pushedRevision) return;
            var mods = Mods();
            driver.ApplyGearModifiers(mods.Aim, mods.Speed, mods.Clutch);
            lastSession = session;
            pushedRevision = revision;
        }

        public void ApplyNow()
        {
            RebuildVisuals(ResolveActiveRig());
            PushModifiers(force: true);
        }

        public Transform ResolveActiveRig()
        {
            if (roster == null) roster = FindFirstObjectByType<PlayerRosterSwitcher>();
            string id = roster != null ? roster.ActivePlayerId : null;
            if (!string.IsNullOrEmpty(id))
            {
                var spawned = GameObject.Find("ActiveShooter_" + id);
                if (spawned != null) return spawned.transform;
            }
            var fallback = GameObject.Find("TrainingGymShooterAvatar");
            return fallback != null ? fallback.transform : null;
        }

        private void Load()
        {
            loadout.Clear();
            foreach (var slot in Slots) loadout[slot] = string.Empty;
            hasActive = false;

            string raw = PlayerPrefs.GetString(PrefKey, string.Empty);
            if (string.IsNullOrEmpty(raw)) return;
            foreach (var entry in raw.Split('|'))
            {
                int eq = entry.IndexOf('=');
                if (eq <= 0) continue;
                string key = entry.Substring(0, eq);
                string value = entry.Substring(eq + 1);
                if (key == "active")
                {
                    if (Enum.TryParse(value, out GearSlot parsed) && !string.IsNullOrEmpty(ItemIdFor(parsed)))
                    {
                        activeSlot = parsed;
                        hasActive = true;
                    }
                    continue;
                }
                if (!Enum.TryParse(key, out GearSlot slot)) continue;
                if (!Catalog.TryGetValue(slot, out var items)) continue;
                foreach (var item in items)
                {
                    if (string.Equals(item.Id, value, StringComparison.Ordinal))
                    {
                        loadout[slot] = value;
                        break;
                    }
                }
            }

            if (!hasActive)
            {
                foreach (var slot in Slots)
                {
                    if (!string.IsNullOrEmpty(ItemIdFor(slot)))
                    {
                        activeSlot = slot;
                        hasActive = true;
                        break;
                    }
                }
            }
        }

        private void Save()
        {
            var sb = new StringBuilder();
            sb.Append("v=").Append(PrefVersion);
            foreach (var slot in Slots)
                sb.Append('|').Append(slot).Append('=').Append(ItemIdFor(slot));
            sb.Append("|active=").Append(hasActive ? activeSlot.ToString() : string.Empty);
            PlayerPrefs.SetString(PrefKey, sb.ToString());
            PlayerPrefs.Save();
        }

        private void ClearVisuals()
        {
            foreach (var go in wornVisuals)
                if (go != null) Destroy(go);
            wornVisuals.Clear();
        }

        private void RebuildVisuals() => RebuildVisuals(ResolveActiveRig());

        private void RebuildVisuals(Transform rig)
        {
            lastRig = rig;
            builtRevision = revision;
            ClearVisuals();
            if (rig == null) return;

            var bones = CollectBones(rig);
            if (bones.Count == 0)
            {
                if (!warnedMissingBones)
                {
                    warnedMissingBones = true;
                    Debug.LogWarning("[QD-16] Gear visuals skipped: no Mixamo bones found under " + rig.name);
                }
                return;
            }

            var shoes = ItemFor(GearSlot.Shoes);
            var sleeve = ItemFor(GearSlot.Sleeve);
            var knee = ItemFor(GearSlot.Knee);
            var compression = ItemFor(GearSlot.Compression);
            var band = ItemFor(GearSlot.Band);
            if (shoes.HasValue) GearVisuals.BuildShoes(rig, bones, shoes.Value, wornVisuals);
            if (sleeve.HasValue) GearVisuals.BuildSleeve(rig, bones, sleeve.Value, wornVisuals);
            if (knee.HasValue) GearVisuals.BuildKnee(rig, bones, knee.Value, wornVisuals);
            if (compression.HasValue) GearVisuals.BuildCompression(rig, bones, compression.Value, wornVisuals);
            if (band.HasValue) GearVisuals.BuildHead(rig, bones, band.Value, wornVisuals);
        }

        private static Dictionary<string, Transform> CollectBones(Transform rig)
        {
            var map = new Dictionary<string, Transform>(64, StringComparer.OrdinalIgnoreCase);
            foreach (var t in rig.GetComponentsInChildren<Transform>(true))
            {
                string name = Normalize(t.name);
                if (name.Length == 0 || map.ContainsKey(name)) continue;
                map[name] = t;
            }
            return map;
        }

        private static string Normalize(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            int colon = raw.LastIndexOf(':');
            if (colon >= 0 && colon + 1 < raw.Length) raw = raw.Substring(colon + 1);
            if (raw.StartsWith("mixamorig", StringComparison.OrdinalIgnoreCase))
            {
                raw = raw.Substring(9);
                if (raw.Length > 0 && (raw[0] == '_' || raw[0] == '.' || raw[0] == '-')) raw = raw.Substring(1);
            }
            return raw;
        }

        // ---------------------------------------------------------------- catalog

        private static Dictionary<GearSlot, GearItem[]> BuildCatalog()
        {
            var catalog = new Dictionary<GearSlot, GearItem[]>
            {
                {
                    GearSlot.Shoes, new[]
                    {
                        new GearItem("shoes-blaze", "疾风橙", 0xe8771e, "投射蓄力 +12%", GearStat.Speed, 0.12f),
                        new GearItem("shoes-anchor", "稳踏青", 0x7ee7ff, "准星甜区 +12%", GearStat.Aim, 0.12f),
                        new GearItem("shoes-marathon", "长跑灰", 0x9aa7b8, "精力上限 +25%", GearStat.Stamina, 0.25f),
                        new GearItem("shoes-spring", "回弹紫", 0xb07ff2, "精力恢复 +35%", GearStat.Recovery, 0.35f)
                    }
                },
                {
                    GearSlot.Sleeve, new[]
                    {
                        new GearItem("sleeve-steady", "稳定白护臂", 0xf2f5fa, "准星甜区 +10%", GearStat.Aim, 0.10f),
                        new GearItem("sleeve-ice", "冷血黑护臂", 0x252a36, "关键时刻准星 +25%", GearStat.Clutch, 0.25f),
                        new GearItem("sleeve-snap", "快弹红护臂", 0xe03a3e, "投射蓄力 +8%", GearStat.Speed, 0.08f),
                        new GearItem("sleeve-hex", "蜂窝防撞肘", 0x1e222a, "精力上限 +18% / 肘部防护", GearStat.Stamina, 0.18f),
                        new GearItem("sleeve-wrist-terry", "毛圈吸汗腕", 0xf2f5fa, "精力恢复 +25% / 加厚手感", GearStat.Recovery, 0.25f),
                        new GearItem("sleeve-wrist-bands", "硅胶双手环", 0x7ee7ff, "投射蓄力 +10% / 潮流手环", GearStat.Speed, 0.10f),
                        new GearItem("sleeve-saver", "节能蓝护臂", 0x4aa3ff, "精力消耗 -20%", GearStat.Cost, 0.20f)
                    }
                },
                {
                    GearSlot.Knee, new[]
                    {
                        new GearItem("knee-hex-black", "黑蜂窝双膝", 0x1f242d, "精力上限 +20% / 对抗减震", GearStat.Stamina, 0.20f),
                        new GearItem("knee-sleeve-white", "加压长腿套", 0xf2f5fa, "准星甜区 +12% / 腿部支撑", GearStat.Aim, 0.12f),
                        new GearItem("knee-strap-pro", "战术髌骨带", 0x2a313d, "精力恢复 +25% / 减轻负荷", GearStat.Recovery, 0.25f),
                        new GearItem("knee-single-black", "单侧神射膝", 0x1f242d, "关键时刻准星 +22%", GearStat.Clutch, 0.22f)
                    }
                },
                {
                    GearSlot.Compression, new[]
                    {
                        new GearItem("comp-hex-black", "黑蜂窝短袖", 0x181a22, "精力消耗 -25% / 核心防护", GearStat.Cost, 0.25f),
                        new GearItem("comp-pro-white", "白风暴短袖", 0xf3f6fa, "投射蓄力 +10% / 高弹排汗", GearStat.Speed, 0.10f),
                        new GearItem("comp-tank-dark", "无袖黑武士", 0x181a22, "关键时刻准星 +20% / 极致贴合", GearStat.Clutch, 0.20f),
                        new GearItem("comp-long-volt", "电光黑长袖", 0x181a22, "准星甜区 +10% / 全臂锁温", GearStat.Aim, 0.10f)
                    }
                },
                {
                    GearSlot.Band, new[]
                    {
                        new GearItem("band-gold", "冷静金", 0xffd23f, "关键时刻准星 +20%", GearStat.Clutch, 0.20f),
                        new GearItem("band-focus", "专注青", 0x7ee7ff, "准星甜区 +8%", GearStat.Aim, 0.08f),
                        new GearItem("band-iron", "铁人绿", 0x69d98c, "精力上限 +20%", GearStat.Stamina, 0.20f),
                        new GearItem("band-volt", "闪电黄", 0xf2ef6a, "投射蓄力 +10%", GearStat.Speed, 0.10f),
                        new GearItem("head-mask", "黑面具", 0x252a36, "关键准星 +22% / 投速 -5%", 0f, 0f, 0.22f, 0f, 0f, 0f),
                        new GearItem("head-cap", "棒球帽", 0x7ee7ff, "精力上限 +18% / 准星 -4%", 0f, -0.04f, 0f, 0.18f, 0f, 0f),
                        new GearItem("head-shades", "太阳镜", 0x111111, "准星 +12% / 关键 -6%", 0f, 0.12f, -0.06f, 0f, 0f, 0f),
                        new GearItem("head-hoodie", "连帽衫", 0x9aa7b8, "恢复 +32% / 投速 -8%", -0.08f, 0f, 0f, 0f, 0f, 0.32f),
                        new GearItem("head-weird", "奇葩头套", 0xff8df0, "投速 +14% / 准星 -8%", 0.14f, -0.08f, 0f, 0f, 0f, 0f)
                    }
                }
            };
            return catalog;
        }

        // ------------------------------------------------------------- visuals

        private static class GearVisuals
        {
            private static Shader standard;

            private static Material Mat(uint hex, float factor = 1f, float emission = 0f)
            {
                if (standard == null) standard = Shader.Find("Standard");
                var mat = new Material(standard) { name = "GearMat" };
                float r = Mathf.Clamp01(((hex >> 16) & 0xFF) / 255f * factor);
                float g = Mathf.Clamp01(((hex >> 8) & 0xFF) / 255f * factor);
                float b = Mathf.Clamp01((hex & 0xFF) / 255f * factor);
                mat.color = new Color(r, g, b, 1f);
                mat.SetFloat("_Glossiness", 0.08f);
                mat.SetFloat("_Metallic", 0f);
                if (emission > 0f)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(r, g, b) * emission);
                }
                return mat;
            }

            private static Transform Piece(Transform bone, List<GameObject> owned, string name, Vector3 size, Vector3 offset,
                Vector3 up, Vector3 right, Vector3 forward, Material mat, PrimitiveType shape = PrimitiveType.Cube,
                float rotX = 0f, float rotY = 0f, float rotZ = 0f)
            {
                var go = GameObject.CreatePrimitive(shape);
                owned?.Add(go);
                go.name = name;
                var col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.Destroy(col);
                var t = go.transform;
                t.SetParent(bone, false);
                t.localRotation = Quaternion.LookRotation(forward, up) * Quaternion.Euler(rotX, rotY, rotZ);
                // Mixamo bone nodes carry a ~0.01 import scale; convert meter-space offsets/sizes
                // into the bone's local units so worn pieces match the avatar.
                var lossy = bone.lossyScale;
                float sx = Mathf.Abs(lossy.x) > 1e-4f ? lossy.x : 1f;
                float sy = Mathf.Abs(lossy.y) > 1e-4f ? lossy.y : 1f;
                float sz = Mathf.Abs(lossy.z) > 1e-4f ? lossy.z : 1f;
                var localOffset = right * offset.x + up * offset.y + forward * offset.z;
                t.localPosition = new Vector3(localOffset.x / sx, localOffset.y / sy, localOffset.z / sz);
                t.localScale = new Vector3(size.x / sx, size.y / sy, size.z / sz);
                var renderer = go.GetComponent<Renderer>();
                if (renderer != null) renderer.sharedMaterial = mat;
                return t;
            }

            private static bool Frame(Transform bone, Transform child, Transform rig, out Vector3 up, out Vector3 right, out Vector3 forward)
            {
                up = Vector3.up;
                right = Vector3.right;
                forward = Vector3.forward;
                if (bone == null) return false;
                bool childDir = false;
                if (child != null)
                {
                    var dir = child.position - bone.position;
                    if (dir.sqrMagnitude > 1e-8f)
                    {
                        up = bone.InverseTransformDirection(dir.normalized).normalized;
                        childDir = true;
                    }
                }
                if (!childDir)
                {
                    // No child to derive from (e.g. HeadTop_End is missing on some rigs):
                    // convert the world up axis into bone-local space instead of assuming Y.
                    var worldUp = rig != null ? rig.up : Vector3.up;
                    up = bone.InverseTransformDirection(worldUp).normalized;
                }
                var rigRight = rig != null ? rig.right : Vector3.right;
                var localRight = bone.InverseTransformDirection(rigRight);
                localRight -= up * Vector3.Dot(localRight, up);
                if (localRight.sqrMagnitude < 1e-6f)
                    localRight = bone.InverseTransformDirection(rig != null ? rig.forward : Vector3.forward);
                right = localRight.normalized;
                forward = Vector3.Cross(right, up).normalized;
                return true;
            }

            private static float Len(Transform a, Transform b) =>
                a != null && b != null ? Vector3.Distance(a.position, b.position) : 0f;

            private static Transform Bone(Dictionary<string, Transform> bones, string name) =>
                bones.TryGetValue(name, out var t) ? t : null;

            private static float AvatarScale(Transform rig, Dictionary<string, Transform> bones)
            {
                var head = Bone(bones, "HeadTop_End");
                var foot = Bone(bones, "LeftFoot");
                var toe = Bone(bones, "LeftToeBase");
                float top = head != null ? head.position.y : rig.position.y + 1.8f;
                float bottom = toe != null ? toe.position.y : (foot != null ? foot.position.y : rig.position.y);
                float height = top - bottom;
                return height > 0.5f ? height / 1.8f : 1f;
            }

            public static void BuildShoes(Transform rig, Dictionary<string, Transform> bones, GearItem item, List<GameObject> owned)
            {
                var main = Mat(item.ColorHex);
                var dark = Mat(item.ColorHex, 0.23f);
                var light = Mat(0xf3f6f6);
                var accent = Mat(item.ColorHex, 1.25f, 0.06f);
                float s = AvatarScale(rig, bones);
                for (int side = 0; side < 2; side++)
                {
                    var foot = Bone(bones, side == 0 ? "LeftFoot" : "RightFoot");
                    var toe = Bone(bones, side == 0 ? "LeftToeBase" : "RightToeBase");
                    if (foot == null) continue;
                    Frame(foot, toe, rig, out var footUp, out var footRight, out var footForward);
                    // Shoe frame: world up, forward along the foot, independent of the ankle bone tilt.
                    var up = foot.InverseTransformDirection(Vector3.up).normalized;
                    var fwd = foot.InverseTransformDirection(toe != null ? (toe.position - foot.position) : foot.forward);
                    fwd -= up * Vector3.Dot(fwd, up);
                    if (fwd.sqrMagnitude < 1e-6f) fwd = footForward;
                    fwd = fwd.normalized;
                    var right = Vector3.Cross(up, fwd).normalized;
                    float len = Mathf.Max(0.22f, Len(foot, toe) * 1.7f);
                    float width = len * 0.48f;
                    float height = len * 0.36f;
                    var offset = new Vector3(0f, -0.10f * s, len * 0.06f);

                    switch (item.Id)
                    {
                        case "shoes-anchor":
                            Piece(foot, owned, "GearShoeSole", new Vector3(width, height * 0.62f, len), offset, up, right, fwd, dark, PrimitiveType.Cube);
                            Piece(foot, owned, "GearShoeUpper", new Vector3(width * 0.92f, height * 0.82f, len * 0.62f), offset + new Vector3(0f, height * 0.55f, -len * 0.06f), up, right, fwd, main);
                            Piece(foot, owned, "GearShoeStrap", new Vector3(width * 1.02f, height * 0.42f, len * 0.16f), offset + new Vector3(0f, height * 0.2f, -len * 0.05f), up, right, fwd, accent);
                            break;
                        case "shoes-marathon":
                            Piece(foot, owned, "GearShoeSole", new Vector3(width, height * 0.55f, len), offset, up, right, fwd, light, PrimitiveType.Cube);
                            Piece(foot, owned, "GearShoeUpper", new Vector3(width * 0.9f, height * 0.78f, len * 0.66f), offset + new Vector3(0f, height * 0.5f, -len * 0.04f), up, right, fwd, main);
                            Piece(foot, owned, "GearShoeHeel", new Vector3(width * 0.8f, height * 0.55f, len * 0.18f), offset + new Vector3(0f, height * 0.1f, -len * 0.4f), up, right, fwd, accent, PrimitiveType.Cylinder, 0f, 0f, 90f);
                            break;
                        case "shoes-spring":
                            Piece(foot, owned, "GearShoeSole", new Vector3(width, height * 0.6f, len), offset, up, right, fwd, dark, PrimitiveType.Cube);
                            Piece(foot, owned, "GearShoeUpper", new Vector3(width * 0.9f, height * 0.8f, len * 0.62f), offset + new Vector3(0f, height * 0.5f, -len * 0.02f), up, right, fwd, main);
                            Piece(foot, owned, "GearShoeSpring", new Vector3(width * 0.42f, height * 0.5f, len * 0.14f), offset + new Vector3(0f, height * 0.05f, -len * 0.32f), up, right, fwd, accent, PrimitiveType.Cylinder, 0f, 0f, 90f);
                            break;
                        default: // shoes-blaze
                            Piece(foot, owned, "GearShoeSole", new Vector3(width, height * 0.62f, len), offset, up, right, fwd, dark, PrimitiveType.Cube);
                            Piece(foot, owned, "GearShoeUpper", new Vector3(width * 0.92f, height * 0.8f, len * 0.64f), offset + new Vector3(0f, height * 0.5f, -len * 0.03f), up, right, fwd, main);
                            Piece(foot, owned, "GearShoeStripe", new Vector3(width * 0.12f, height * 0.5f, len * 0.5f), offset + new Vector3(side == 0 ? width * 0.5f : -width * 0.5f, height * 0.35f, -len * 0.02f), up, right, fwd, accent);
                            Piece(foot, owned, "GearShoeToe", new Vector3(width * 0.7f, height * 0.3f, len * 0.2f), offset + new Vector3(0f, height * 0.3f, len * 0.42f), up, right, fwd, light);
                            break;
                    }
                }
            }

            public static void BuildSleeve(Transform rig, Dictionary<string, Transform> bones, GearItem item, List<GameObject> owned)
            {
                var main = Mat(item.ColorHex);
                var dark = Mat(item.ColorHex, 0.28f);
                var accent = Mat(item.ColorHex, 1.24f, 0.05f);
                var arm = Bone(bones, "RightArm");
                var fore = Bone(bones, "RightForeArm");
                var hand = Bone(bones, "RightHand");
                if (arm == null || fore == null) return;
                Frame(arm, fore, rig, out var upperUp, out var upperRight, out var upperForward);
                Frame(fore, hand, rig, out var foreUp, out var foreRight, out var foreForward);

                bool wristOnly = item.Id == "sleeve-wrist-terry" || item.Id == "sleeve-wrist-bands";
                if (!wristOnly)
                {
                    float upperLen = Mathf.Max(0.15f, Len(arm, fore));
                    float foreLen = Mathf.Max(0.15f, Len(fore, hand));
                    Piece(arm, owned, "GearSleeveUpper", new Vector3(upperLen * 0.56f, upperLen * 0.46f, upperLen * 0.56f),
                        new Vector3(0f, upperLen * 0.46f, 0f), upperUp, upperRight, upperForward, main, PrimitiveType.Cylinder);
                    Piece(fore, owned, "GearSleeveFore", new Vector3(foreLen * 0.52f, foreLen * 0.44f, foreLen * 0.52f),
                        new Vector3(0f, foreLen * 0.44f, 0f), foreUp, foreRight, foreForward, main, PrimitiveType.Cylinder);
                    Piece(fore, owned, "GearSleeveCuff", new Vector3(foreLen * 0.55f, foreLen * 0.05f, foreLen * 0.55f),
                        new Vector3(0f, foreLen * 0.84f, 0f), foreUp, foreRight, foreForward, accent, PrimitiveType.Cylinder);
                    if (item.Id == "sleeve-ice")
                        Piece(fore, owned, "GearSleeveElbow", new Vector3(foreLen * 0.46f, foreLen * 0.26f, foreLen * 0.46f),
                            new Vector3(0f, foreLen * 0.02f, 0f), foreUp, foreRight, foreForward, dark, PrimitiveType.Sphere);
                    if (item.Id == "sleeve-hex")
                    {
                        Piece(fore, owned, "GearSleevePad", new Vector3(foreLen * 0.34f, foreLen * 0.38f, foreLen * 0.14f),
                            new Vector3(0f, foreLen * 0.06f, foreLen * 0.2f), foreUp, foreRight, foreForward, dark);
                        Piece(fore, owned, "GearSleevePadInlay", new Vector3(foreLen * 0.22f, foreLen * 0.24f, foreLen * 0.06f),
                            new Vector3(0f, foreLen * 0.06f, foreLen * 0.28f), foreUp, foreRight, foreForward, accent);
                    }
                    if (item.Id == "sleeve-saver")
                        Piece(arm, owned, "GearSleeveStrip", new Vector3(upperLen * 0.08f, upperLen * 0.7f, upperLen * 0.42f),
                            new Vector3(upperLen * 0.18f, upperLen * 0.5f, 0f), upperUp, upperRight, upperForward, accent);
                }

                if (item.Id == "sleeve-snap")
                {
                    Piece(fore, owned, "GearWristSnap", new Vector3(foreUp.sqrMagnitude > 0 ? Len(fore, hand) * 0.4f : 0.09f, 0.03f, Len(fore, hand) * 0.45f),
                        new Vector3(0f, Len(fore, hand) * 0.9f, 0f), foreUp, foreRight, foreForward, accent, PrimitiveType.Cylinder);
                }
                else if (wristOnly)
                {
                    foreach (var side in new[] { "Right", "Left" })
                    {
                        var f = Bone(bones, side + "ForeArm");
                        var h = Bone(bones, side + "Hand");
                        if (f == null) continue;
                        Frame(f, h, rig, out var up, out var right, out var forward);
                        float len = Mathf.Max(0.12f, Len(f, h));
                        if (item.Id == "sleeve-wrist-terry")
                        {
                            Piece(f, owned, "GearWristTerry", new Vector3(len * 0.42f, len * 0.34f, len * 0.44f),
                                new Vector3(0f, len * 0.92f, 0f), up, right, forward, main, PrimitiveType.Cylinder);
                            Piece(f, owned, "GearWristTerryStripe", new Vector3(len * 0.44f, len * 0.06f, len * 0.46f),
                                new Vector3(0f, len * 0.92f, 0f), up, right, forward, accent, PrimitiveType.Cylinder);
                        }
                        else
                        {
                            Piece(f, owned, "GearWristBandA", new Vector3(len * 0.40f, len * 0.09f, len * 0.42f),
                                new Vector3(0f, len * 0.86f, 0f), up, right, forward, main, PrimitiveType.Cylinder);
                            Piece(f, owned, "GearWristBandB", new Vector3(len * 0.40f, len * 0.09f, len * 0.42f),
                                new Vector3(0f, len * 0.72f, 0f), up, right, forward, accent, PrimitiveType.Cylinder);
                        }
                    }
                }
            }

            public static void BuildKnee(Transform rig, Dictionary<string, Transform> bones, GearItem item, List<GameObject> owned)
            {
                var main = Mat(item.ColorHex);
                var dark = Mat(item.ColorHex, 0.22f);
                var accent = Mat(item.ColorHex, 1.25f, 0.06f);
                bool single = item.Id.IndexOf("single", StringComparison.Ordinal) >= 0;
                for (int i = 0; i < 2; i++)
                {
                    if (single && i == 0) continue;
                    var leg = Bone(bones, i == 0 ? "LeftLeg" : "RightLeg");
                    var foot = Bone(bones, i == 0 ? "LeftFoot" : "RightFoot");
                    if (leg == null) continue;
                    Frame(leg, foot, rig, out var up, out var right, out var forward);
                    float len = Mathf.Max(0.2f, Len(leg, foot));

                    if (item.Id.IndexOf("hex", StringComparison.Ordinal) >= 0)
                    {
                        Piece(leg, owned, "GearKneeSleeve", new Vector3(len * 0.34f, len * 0.34f, len * 0.36f),
                            new Vector3(0f, len * 0.06f, 0f), up, right, forward, main, PrimitiveType.Sphere);
                        Piece(leg, owned, "GearKneePad", new Vector3(len * 0.20f, len * 0.22f, len * 0.08f),
                            new Vector3(0f, len * 0.05f, len * 0.19f), up, right, forward, dark);
                        Piece(leg, owned, "GearKneePadInlay", new Vector3(len * 0.14f, len * 0.16f, len * 0.03f),
                            new Vector3(0f, len * 0.05f, len * 0.24f), up, right, forward, accent);
                        Piece(leg, owned, "GearKneeBandTop", new Vector3(len * 0.36f, len * 0.05f, len * 0.38f),
                            new Vector3(0f, len * 0.2f, 0f), up, right, forward, accent, PrimitiveType.Cylinder);
                    }
                    else if (item.Id.IndexOf("sleeve", StringComparison.Ordinal) >= 0)
                    {
                        Piece(leg, owned, "GearKneeLong", new Vector3(len * 0.34f, len * 0.66f, len * 0.36f),
                            new Vector3(0f, len * 0.32f, 0f), up, right, forward, main, PrimitiveType.Cylinder);
                        Piece(leg, owned, "GearKneeLongCuff", new Vector3(len * 0.36f, len * 0.06f, len * 0.38f),
                            new Vector3(0f, len * 0.62f, 0f), up, right, forward, dark, PrimitiveType.Cylinder);
                    }
                    else
                    {
                        Piece(leg, owned, "GearKneeStrap", new Vector3(len * 0.36f, len * 0.08f, len * 0.38f),
                            new Vector3(0f, len * 0.16f, 0f), up, right, forward, main, PrimitiveType.Cylinder);
                        Piece(leg, owned, "GearKneeStrapClip", new Vector3(len * 0.07f, len * 0.06f, len * 0.04f),
                            new Vector3(0f, len * 0.16f, len * 0.2f), up, right, forward, accent);
                    }
                }
            }

            public static void BuildCompression(Transform rig, Dictionary<string, Transform> bones, GearItem item, List<GameObject> owned)
            {
                var main = Mat(item.ColorHex);
                var seam = Mat(item.ColorHex, 1.20f, 0.05f);
                var spine = Bone(bones, "Spine1");
                var neck = Bone(bones, "Neck");
                var hips = Bone(bones, "Hips");
                var lArm = Bone(bones, "LeftArm");
                var rArm = Bone(bones, "RightArm");
                if (spine == null || neck == null) return;
                Frame(spine, neck, rig, out var up, out var right, out var forward);
                float span = Len(hips, neck);
                float shoulders = Len(lArm, rArm);
                if (shoulders < 0.2f) shoulders = span * 0.5f;
                float torsoH = span * 0.62f;
                // The jersey mesh covers the torso, so the compression layer only shows at the
                // neckline and (for non-tank items) on the upper arms.
                Piece(spine, owned, "GearCompressionCollar",
                    new Vector3(shoulders * 0.40f, torsoH * 0.06f, shoulders * 0.40f),
                    new Vector3(0f, torsoH * 0.34f, 0f), up, right, forward, seam, PrimitiveType.Cylinder);

                bool tank = item.Id.IndexOf("tank", StringComparison.Ordinal) >= 0;
                if (!tank)
                {
                    foreach (var name in new[] { "Right", "Left" })
                    {
                        var arm = Bone(bones, name + "Arm");
                        var fore = Bone(bones, name + "ForeArm");
                        var hand = Bone(bones, name + "Hand");
                        if (arm == null || fore == null) continue;
                        Frame(arm, fore, rig, out var aUp, out var aRight, out var aForward);
                        float aLen = Mathf.Max(0.15f, Len(arm, fore));
                        Piece(arm, owned, "GearCompressionSleeve",
                            new Vector3(aLen * 0.56f, aLen * 0.36f, aLen * 0.56f),
                            new Vector3(0f, aLen * 0.36f, 0f), aUp, aRight, aForward, main, PrimitiveType.Cylinder);
                        if (item.Id.IndexOf("long", StringComparison.Ordinal) >= 0 && fore != null)
                        {
                            Frame(fore, hand, rig, out var fUp, out var fRight, out var fForward);
                            float fLen = Mathf.Max(0.15f, Len(fore, hand));
                            Piece(fore, owned, "GearCompressionFore",
                                new Vector3(fLen * 0.52f, fLen * 0.44f, fLen * 0.52f),
                                new Vector3(0f, fLen * 0.44f, 0f), fUp, fRight, fForward, main, PrimitiveType.Cylinder);
                        }
                    }
                }
            }

            public static void BuildHead(Transform rig, Dictionary<string, Transform> bones, GearItem item, List<GameObject> owned)
            {
                var head = Bone(bones, "Head");
                var top = Bone(bones, "HeadTop_End");
                if (head == null) return;
                Frame(head, top, rig, out var up, out var right, out var forward);
                // This avatar has no HeadTop_End leaf, so fall back to a nominal head height.
                float headLen = Len(head, top);
                if (headLen < 0.05f) headLen = 0.22f;
                var main = Mat(item.ColorHex);
                var dark = Mat(item.ColorHex, 0.2f);
                var accent = Mat(0x77e7ff, 1f, 0.08f);
                var trim = Mat(item.ColorHex, 1.18f, 0.05f);

                if (item.Id.StartsWith("band-", StringComparison.Ordinal))
                {
                    int segments = 12;
                    float radius = headLen * 0.75f;
                    float arc = 2f * Mathf.PI * radius / segments * 1.08f;
                    for (int i = 0; i < segments; i++)
                    {
                        float a = (i / (float)segments) * Mathf.PI * 2f;
                        var radial = right * Mathf.Cos(a) + forward * Mathf.Sin(a);
                        var tangent = -right * Mathf.Sin(a) + forward * Mathf.Cos(a);
                        // Piece aligns size.x to right x up (radial) and size.z to forward (tangent).
                        Piece(head, owned, "GearHeadband", new Vector3(headLen * 0.05f, headLen * 0.12f, arc),
                            new Vector3(radius, headLen * 0.42f, 0f),
                            up, radial, tangent, main);
                    }
                    return;
                }

                switch (item.Id)
                {
                    case "head-mask":
                        Piece(head, owned, "GearMaskFace", new Vector3(headLen * 0.92f, headLen * 0.55f, headLen * 0.10f),
                            new Vector3(0f, -headLen * 0.02f, headLen * 0.48f), up, right, forward, dark);
                        Piece(head, owned, "GearMaskVisor", new Vector3(headLen * 0.8f, headLen * 0.12f, headLen * 0.04f),
                            new Vector3(0f, headLen * 0.12f, headLen * 0.54f), up, right, forward, Mat(0x0e1014));
                        Piece(head, owned, "GearMaskStrapL", new Vector3(headLen * 0.06f, headLen * 0.1f, headLen * 0.7f),
                            new Vector3(-headLen * 0.5f, 0f, 0f), up, right, forward, dark);
                        Piece(head, owned, "GearMaskStrapR", new Vector3(headLen * 0.06f, headLen * 0.1f, headLen * 0.7f),
                            new Vector3(headLen * 0.5f, 0f, 0f), up, right, forward, dark);
                        Piece(head, owned, "GearMaskChin", new Vector3(headLen * 0.7f, headLen * 0.14f, headLen * 0.2f),
                            new Vector3(0f, -headLen * 0.34f, headLen * 0.42f), up, right, forward, dark);
                        break;
                    case "head-cap":
                        Piece(head, owned, "GearCapCrown", new Vector3(headLen * 1.02f, headLen * 0.34f, headLen * 1.02f),
                            new Vector3(0f, headLen * 0.46f, 0f), up, right, forward, main, PrimitiveType.Cylinder);
                        Piece(head, owned, "GearCapBrim", new Vector3(headLen * 0.9f, headLen * 0.06f, headLen * 0.5f),
                            new Vector3(0f, headLen * 0.30f, headLen * 0.56f), up, right, forward, main, PrimitiveType.Cube, 8f);
                        Piece(head, owned, "GearCapButton", new Vector3(headLen * 0.08f, headLen * 0.05f, headLen * 0.08f),
                            new Vector3(0f, headLen * 0.66f, 0f), up, right, forward, dark, PrimitiveType.Sphere);
                        break;
                    case "head-shades":
                        Piece(head, owned, "GearShadesLens", new Vector3(headLen * 0.86f, headLen * 0.16f, headLen * 0.06f),
                            new Vector3(0f, headLen * 0.08f, headLen * 0.52f), up, right, forward, Mat(0x050608));
                        Piece(head, owned, "GearShadesBrow", new Vector3(headLen * 0.9f, headLen * 0.04f, headLen * 0.07f),
                            new Vector3(0f, headLen * 0.19f, headLen * 0.52f), up, right, forward, Mat(0x181a20));
                        Piece(head, owned, "GearShadesTempleL", new Vector3(headLen * 0.05f, headLen * 0.05f, headLen * 0.56f),
                            new Vector3(-headLen * 0.46f, headLen * 0.10f, headLen * 0.2f), up, right, forward, Mat(0x181a20));
                        Piece(head, owned, "GearShadesTempleR", new Vector3(headLen * 0.05f, headLen * 0.05f, headLen * 0.56f),
                            new Vector3(headLen * 0.46f, headLen * 0.10f, headLen * 0.2f), up, right, forward, Mat(0x181a20));
                        break;
                    case "head-hoodie":
                        Piece(head, owned, "GearHoodTop", new Vector3(headLen * 1.16f, headLen * 0.24f, headLen * 1.12f),
                            new Vector3(0f, headLen * 0.46f, -headLen * 0.06f), up, right, forward, main);
                        Piece(head, owned, "GearHoodBack", new Vector3(headLen * 1.14f, headLen * 0.86f, headLen * 0.22f),
                            new Vector3(0f, 0f, -headLen * 0.56f), up, right, forward, main);
                        Piece(head, owned, "GearHoodSideL", new Vector3(headLen * 0.2f, headLen * 0.82f, headLen * 0.96f),
                            new Vector3(-headLen * 0.56f, 0f, -headLen * 0.06f), up, right, forward, main);
                        Piece(head, owned, "GearHoodSideR", new Vector3(headLen * 0.2f, headLen * 0.82f, headLen * 0.96f),
                            new Vector3(headLen * 0.56f, 0f, -headLen * 0.06f), up, right, forward, main);
                        Piece(head, owned, "GearHoodTrim", new Vector3(headLen * 1.1f, headLen * 0.06f, headLen * 0.1f),
                            new Vector3(0f, headLen * 0.35f, headLen * 0.48f), up, right, forward, trim);
                        Piece(head, owned, "GearHoodYoke", new Vector3(headLen * 1.5f, headLen * 0.24f, headLen * 0.6f),
                            new Vector3(0f, -headLen * 0.66f, -headLen * 0.02f), up, right, forward, main);
                        break;
                    default: // head-weird
                        Piece(head, owned, "GearWeirdCube", new Vector3(headLen * 1.3f, headLen * 1.3f, headLen * 1.3f),
                            new Vector3(0f, headLen * 0.08f, 0f), up, right, forward, main);
                        Piece(head, owned, "GearWeirdEyeL", new Vector3(headLen * 0.2f, headLen * 0.2f, headLen * 0.08f),
                            new Vector3(-headLen * 0.32f, headLen * 0.2f, headLen * 0.66f), up, right, forward, dark);
                        Piece(head, owned, "GearWeirdEyeR", new Vector3(headLen * 0.2f, headLen * 0.2f, headLen * 0.08f),
                            new Vector3(headLen * 0.32f, headLen * 0.2f, headLen * 0.66f), up, right, forward, dark);
                        Piece(head, owned, "GearWeirdMouth", new Vector3(headLen * 0.55f, headLen * 0.1f, headLen * 0.08f),
                            new Vector3(0f, -headLen * 0.28f, headLen * 0.66f), up, right, forward, dark);
                        Piece(head, owned, "GearWeirdEarL", new Vector3(headLen * 0.22f, headLen * 0.42f, headLen * 0.3f),
                            new Vector3(-headLen * 0.74f, headLen * 0.3f, 0f), up, right, forward, main);
                        Piece(head, owned, "GearWeirdEarR", new Vector3(headLen * 0.22f, headLen * 0.42f, headLen * 0.3f),
                            new Vector3(headLen * 0.74f, headLen * 0.3f, 0f), up, right, forward, main);
                        break;
                }
            }
        }
    }
}
