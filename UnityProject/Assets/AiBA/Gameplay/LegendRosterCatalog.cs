using System;
using System.Collections.Generic;

namespace AiBA.Gameplay
{
    public readonly struct LegendShotProfile
    {
        public readonly double Speed;
        public readonly double Window;
        public readonly double Arc;
        public readonly string Label;

        public LegendShotProfile(double speed, double window, double arc, string label)
        {
            Speed = speed;
            Window = window;
            Arc = arc;
            Label = label;
        }
    }

    public readonly struct LegendRosterSpec
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly string Subtitle;
        public readonly int Rating;
        public readonly int JerseyNumber;
        public readonly bool IsCoverStar;
        public readonly bool IsLeftHanded;
        public readonly bool IsFemale;
        public readonly uint PrimaryHex;
        public readonly uint SecondaryHex;
        public readonly uint ShortsHex;
        public readonly uint SkinHex;
        public readonly uint HairHex;
        public readonly uint ShoeHex;
        public readonly float HeightMeters;
        public readonly LegendShotProfile ShotProfile;

        public LegendRosterSpec(
            string id, string displayName, string subtitle, int rating, int jerseyNumber,
            bool isCoverStar, bool isLeftHanded, bool isFemale,
            uint primaryHex, uint secondaryHex, uint shortsHex, uint skinHex, uint hairHex, uint shoeHex,
            float heightMeters, LegendShotProfile shotProfile)
        {
            Id = id;
            DisplayName = displayName;
            Subtitle = subtitle;
            Rating = rating;
            JerseyNumber = jerseyNumber;
            IsCoverStar = isCoverStar;
            IsLeftHanded = isLeftHanded;
            IsFemale = isFemale;
            PrimaryHex = primaryHex;
            SecondaryHex = secondaryHex;
            ShortsHex = shortsHex;
            SkinHex = skinHex;
            HairHex = hairHex;
            ShoeHex = shoeHex;
            HeightMeters = heightMeters;
            ShotProfile = shotProfile;
        }

        /// <summary>
        /// Exact port of rackSideFor(): right-handed shooters have rack on +1 side, left-handed (h13) mirrored to -1.
        /// </summary>
        public int RackSideSign => IsLeftHanded ? -1 : 1;
    }

    /// <summary>
    /// Exact code-level 1:1 port of frozen web v2.49.16 src/config.js CLASSIC_LEGENDS (17 procedural legends + WNBA)
    /// and coverStars (5 cover legends k24/j23/a03/v15/t01) with exact SHOT_PROFILES & left-handed h13 mirror flag.
    /// </summary>
    public static class LegendRosterCatalog
    {
        public static readonly LegendRosterSpec[] ClassicProcedural17 =
        {
            new LegendRosterSpec("nova24", "N-24 夜航者", "VOXEL PRO 原型 · 双层战衣", 94, 24, false, false, false, 0x11151c, 0xf4c542, 0x11151c, 0x8d5524, 0x101010, 0xf0f2ed, 1.98f, new LegendShotProfile(1.02, 1.04, 1.05, "节奏快射")),
            new LegendRosterSpec("curry", "斯蒂芬·库里", "四届总冠军 · 历史三分王", 97, 30, false, false, false, 0x1d428a, 0xffc72c, 0x1d428a, 0xc99b76, 0x211b18, 0xf4f4ef, 1.88f, new LegendShotProfile(1.13, 1.10, 1.10, "极速出手")),
            new LegendRosterSpec("h13", "詹姆斯·哈登", "三届得分王 · 左手后撤步", 93, 13, false, true, false, 0xce1141, 0xf7f7f7, 0xce1141, 0x895a3c, 0x171310, 0xd33238, 1.96f, new LegendShotProfile(0.96, 1.03, 1.04, "左手后撤")),
            new LegendRosterSpec("durant", "凯文·杜兰特", "两届FMVP · 四届得分王", 95, 35, false, false, false, 0x007ac1, 0xef3b24, 0x007ac1, 0x6c412d, 0x1d1511, 0xf1efea, 2.08f, new LegendShotProfile(0.98, 1.06, 1.06, "无解高点")),
            new LegendRosterSpec("doncic", "卢卡·东契奇", "得分王 · 后撤步三分", 95, 77, false, false, false, 0x552583, 0xfdb927, 0x552583, 0xd6a887, 0x5a3c27, 0x552583, 2.01f, new LegendShotProfile(0.94, 1.00, 1.09, "慢速后撤")),
            new LegendRosterSpec("nowitzki", "德克·诺维茨基", "2011总冠军+FMVP · 金鸡独立", 93, 41, false, false, false, 0x0b5cad, 0x0c2340, 0x0b5cad, 0xd2a283, 0x9b7a4f, 0xf1efea, 2.13f, new LegendShotProfile(0.90, 1.02, 1.12, "后仰高点")),
            new LegendRosterSpec("irving", "凯里·欧文", "2016总冠军 · 抢七关键三分", 92, 2, false, false, false, 0x141416, 0x6f263d, 0x141416, 0x93603f, 0x1a1310, 0x141416, 1.88f, new LegendShotProfile(1.06, 1.03, 1.07, "丝滑急停")),
            new LegendRosterSpec("thompson", "克莱·汤普森", "四届总冠军 · 单节37分", 93, 11, false, false, false, 0xffc72c, 0x1d428a, 0xffc72c, 0xc6a080, 0x29221c, 0xeeeeea, 1.98f, new LegendShotProfile(1.09, 1.08, 0.98, "快速定点")),
            new LegendRosterSpec("allen", "雷·阿伦", "两届总冠军 · 致命底角", 91, 20, false, false, false, 0x007a33, 0xffffff, 0x007a33, 0xa87851, 0x211813, 0xf3f3ee, 1.96f, new LegendShotProfile(1.02, 1.09, 0.94, "标准快出手")),
            new LegendRosterSpec("bird", "拉里·伯德", "三届总冠军 · 三届MVP", 89, 33, false, false, false, 0x007a33, 0x111111, 0x007a33, 0xe8bd98, 0xa78a4d, 0x111111, 2.06f, new LegendShotProfile(0.88, 1.10, 1.12, "沉稳高出手")),
            new LegendRosterSpec("miller", "雷吉·米勒", "五届全明星 · 关键三分", 88, 31, false, false, false, 0xfdbb30, 0x002d62, 0xfdbb30, 0xac7b58, 0x211a15, 0xeeeeea, 2.01f, new LegendShotProfile(1.00, 1.02, 1.00, "标准出手")),
            new LegendRosterSpec("lillard", "达米安·利拉德", "八届全明星 · 超远三分", 90, 0, false, false, false, 0xe03a3e, 0x111111, 0xe03a3e, 0x986744, 0x1c1713, 0xeeeeea, 1.88f, new LegendShotProfile(1.07, 0.98, 1.08, "快速远射")),
            new LegendRosterSpec("korver", "凯尔·科沃尔", "全明星射手 · 接球投篮", 86, 26, false, false, false, 0xc8102e, 0x26282a, 0xc8102e, 0xe8c3a3, 0x65492e, 0xeeeeea, 2.01f, new LegendShotProfile(1.10, 1.12, 1.02, "极速接投")),
            new LegendRosterSpec("stojakovic", "佩贾·斯托贾科维奇", "两届三分大赛冠军", 87, 16, false, false, false, 0x5a2d81, 0x8a8d8f, 0x5a2d81, 0xd5ae8b, 0x35271e, 0x111111, 2.06f, new LegendShotProfile(0.94, 1.07, 1.11, "舒展出手")),
            new LegendRosterSpec("ionescu", "萨布丽娜·约内斯库", "WNBA全明星 · 三分大赛纪录", 91, 20, false, false, true, 0x6eceb2, 0x101820, 0x6eceb2, 0xe5bc9c, 0x463020, 0xd8eee5, 1.80f, new LegendShotProfile(1.08, 1.06, 1.05, "快速出手")),
            new LegendRosterSpec("taurasi", "戴安娜·陶乐西", "三届WNBA总冠军 · 历史得分王", 92, 3, false, false, true, 0x2b1a4e, 0xe56020, 0x2b1a4e, 0xdbb28e, 0x29201b, 0xeeeeea, 1.83f, new LegendShotProfile(1.00, 1.05, 1.03, "冷血出手")),
            new LegendRosterSpec("sue-bird", "苏·伯德", "四届WNBA总冠军 · 传奇控卫", 89, 10, false, false, true, 0x2c5234, 0xffc600, 0x2c5234, 0xe2b999, 0x3c2a20, 0xeeeeea, 1.75f, new LegendShotProfile(0.99, 1.04, 1.00, "节奏出手"))
        };

        public static readonly LegendRosterSpec[] CoverStars5 =
        {
            new LegendRosterSpec("k24", "24 号 · 黑曼巴", "封面传奇 · 沉稳后仰", 98, 24, true, false, false, 0xfdb927, 0x552583, 0xfdb927, 0x8a5a3a, 0x14110f, 0x552583, 1.98f, new LegendShotProfile(0.89, 0.97, 1.06, "沉稳后仰")),
            new LegendRosterSpec("j23", "23 号 · 飞人", "封面传奇 · 滞空出手", 99, 23, true, false, false, 0xce1141, 0x111111, 0xce1141, 0x7a4b32, 0x14110f, 0xce1141, 1.98f, new LegendShotProfile(0.84, 0.94, 1.13, "滞空出手")),
            new LegendRosterSpec("a03", "3 号 · 答案", "封面传奇 · 快速拔起", 95, 3, true, false, false, 0x111111, 0x006bb6, 0x111111, 0x8a5a3a, 0x14110f, 0xffffff, 1.83f, new LegendShotProfile(1.04, 0.99, 0.96, "快速拔起")),
            new LegendRosterSpec("v15", "15 号 · 半人半神", "封面传奇 · 高点出手", 95, 15, true, false, false, 0x753bbd, 0xce1141, 0x753bbd, 0x7a4b32, 0x14110f, 0xf4f4f0, 1.98f, new LegendShotProfile(0.87, 0.92, 1.15, "高点出手")),
            new LegendRosterSpec("t01", "1 号 · 干拔", "封面传奇 · 舒展远射", 96, 1, true, false, false, 0xce1141, 0xffffff, 0xce1141, 0x8a5a3a, 0x14110f, 0x111111, 2.03f, new LegendShotProfile(0.92, 0.97, 0.90, "舒展远射"))
        };

        private static Dictionary<string, LegendRosterSpec> byId;

        public static bool TryGet(string id, out LegendRosterSpec spec)
        {
            if (byId == null)
            {
                byId = new Dictionary<string, LegendRosterSpec>(StringComparer.OrdinalIgnoreCase);
                foreach (var s in ClassicProcedural17) byId[s.Id] = s;
                foreach (var s in CoverStars5) byId[s.Id] = s;
            }
            return byId.TryGetValue(id ?? string.Empty, out spec);
        }
    }
}
