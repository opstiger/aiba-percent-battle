using System;
using System.Collections.Generic;
using UnityEngine;

namespace AiBA.Presentation
{
    public enum MotionPackId
    {
        CommonRun = 0,
        CommonBackstep = 1,
        PregameDunkAj = 2,
        JeanTmacShot = 3,
        Nvidia23KbShot = 4,
        TextMotion0Shot = 5,
        Dances = 6
    }

    [Serializable]
    public sealed class MotionClipHeader
    {
        public string source;
        public int n;
        public float dur;
        public float stride;
        public string[] bones;
    }

    public sealed class MotionClipAsset
    {
        public MotionPackId Id;
        public string ResourceName;
        public string Source;
        public int FrameCount;
        public float DurationSeconds;
        public float StrideMeters;
        public string[] Bones;
        public int RawByteLength;
    }

    /// <summary>
    /// Exact code-level 1:1 loader for all 7 frozen web v2.49.16 assets/dance/*.json motion packs
    /// (common_run, common_backstep, pregame_dunk_aj, jean_tmac_shot, nvidia23_kb_shot, textmotion0_shot, dances).
    /// </summary>
    public static class MotionPackLibrary
    {
        private static readonly Dictionary<MotionPackId, string> ResourceNames = new Dictionary<MotionPackId, string>
        {
            { MotionPackId.CommonRun, "common_run" },
            { MotionPackId.CommonBackstep, "common_backstep" },
            { MotionPackId.PregameDunkAj, "pregame_dunk_aj" },
            { MotionPackId.JeanTmacShot, "jean_tmac_shot" },
            { MotionPackId.Nvidia23KbShot, "nvidia23_kb_shot" },
            { MotionPackId.TextMotion0Shot, "textmotion0_shot" },
            { MotionPackId.Dances, "dances" }
        };

        private static readonly Dictionary<MotionPackId, MotionClipAsset> Cache = new Dictionary<MotionPackId, MotionClipAsset>();

        public static bool TryLoad(MotionPackId id, out MotionClipAsset clip)
        {
            if (Cache.TryGetValue(id, out clip)) return clip != null;
            if (!ResourceNames.TryGetValue(id, out string resName))
            {
                clip = null;
                return false;
            }
            var ta = Resources.Load<TextAsset>($"AiBA/Motions/{resName}");
            if (ta == null || string.IsNullOrEmpty(ta.text))
            {
                clip = null;
                return false;
            }
            var header = JsonUtility.FromJson<MotionClipHeader>(ta.text);
            clip = new MotionClipAsset
            {
                Id = id,
                ResourceName = resName,
                Source = header != null && !string.IsNullOrEmpty(header.source) ? header.source : resName,
                FrameCount = header != null ? header.n : 0,
                DurationSeconds = header != null ? header.dur : 0f,
                StrideMeters = header != null ? header.stride : 0f,
                Bones = header != null && header.bones != null ? header.bones : Array.Empty<string>(),
                RawByteLength = ta.bytes != null ? ta.bytes.Length : ta.text.Length
            };
            Cache[id] = clip;
            return true;
        }

        public static int LoadAllCount()
        {
            int loaded = 0;
            foreach (MotionPackId id in Enum.GetValues(typeof(MotionPackId)))
            {
                if (TryLoad(id, out _)) loaded++;
            }
            return loaded;
        }
    }
}
