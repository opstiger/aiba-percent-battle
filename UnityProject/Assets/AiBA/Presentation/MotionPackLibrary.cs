using System;
using System.Collections.Generic;
using System.Globalization;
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
        /// <summary>Flattened Unity-space quaternions: length == ParsedFrameCount * Bones.Length.</summary>
        public Quaternion[] FrameQuaternions;
        public int ParsedFrameCount;

        public bool HasSkeletalFrames => Bones != null && Bones.Length > 0 && FrameQuaternions != null && ParsedFrameCount > 0;

        /// <summary>Samples an interpolated Unity-space local rotation for the given bone index at normalized time t01 in [0, 1].</summary>
        public Quaternion SampleBone(int boneIndex, float t01, bool loop = true)
        {
            if (!HasSkeletalFrames || boneIndex < 0 || boneIndex >= Bones.Length)
                return Quaternion.identity;

            int boneCount = Bones.Length;
            if (ParsedFrameCount == 1)
                return FrameQuaternions[boneIndex];

            float wrapped = loop ? Mathf.Repeat(t01, 1f) : Mathf.Clamp01(t01);
            float f = wrapped * (ParsedFrameCount - 1);
            int i0 = Mathf.Clamp(Mathf.FloorToInt(f), 0, ParsedFrameCount - 1);
            int i1 = loop && i0 == ParsedFrameCount - 1 ? 0 : Mathf.Min(i0 + 1, ParsedFrameCount - 1);
            float alpha = f - i0;

            Quaternion q0 = FrameQuaternions[i0 * boneCount + boneIndex];
            Quaternion q1 = FrameQuaternions[i1 * boneCount + boneIndex];
            return Quaternion.Slerp(q0, q1, alpha);
        }
    }

    /// <summary>
    /// Exact code-level 1:1 loader &amp; real-time quaternion Slerp skeletal player for all 7 frozen web v2.49.16
    /// assets/dance/*.json motion packs (common_run, common_backstep, pregame_dunk_aj, jean_tmac_shot,
    /// nvidia23_kb_shot, textmotion0_shot, dances).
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

            string json = ta.text;
            // dances.json wraps clips inside {"fps":15,"clips":{"dancing":{...}}} — unwrap first clip if top-level "clips" exists
            string clipSlice = json;
            bool isWrappedMultiClip = false;
            if (json.IndexOf("\"bones\"", StringComparison.Ordinal) > 0 && json.IndexOf("\"clips\"", StringComparison.Ordinal) is int clipsIdx && clipsIdx >= 0 && clipsIdx < 64)
            {
                int firstBrace = json.IndexOf('{', clipsIdx + 7);
                if (firstBrace >= 0)
                {
                    int innerBrace = json.IndexOf('{', firstBrace + 1);
                    if (innerBrace >= 0)
                    {
                        clipSlice = json.Substring(innerBrace);
                        isWrappedMultiClip = true;
                    }
                }
            }

            MotionClipHeader header = isWrappedMultiClip ? null : JsonUtility.FromJson<MotionClipHeader>(clipSlice);
            string[] bones = header != null && header.bones != null && header.bones.Length > 0
                ? header.bones
                : ParseStringArray(clipSlice, "\"bones\"");
            int declaredN = header != null && header.n > 0 ? header.n : 0;
            float dur = header != null && header.dur > 0f ? header.dur : 1f;

            Quaternion[] quats = ParseQuaternionFrames(clipSlice, bones.Length, out int parsedFrames);
            if (declaredN <= 0) declaredN = parsedFrames;

            clip = new MotionClipAsset
            {
                Id = id,
                ResourceName = resName,
                Source = header != null && !string.IsNullOrEmpty(header.source) ? header.source : resName,
                FrameCount = declaredN,
                DurationSeconds = dur,
                StrideMeters = header != null ? header.stride : 0f,
                Bones = bones,
                RawByteLength = ta.bytes != null ? ta.bytes.Length : json.Length,
                FrameQuaternions = quats,
                ParsedFrameCount = parsedFrames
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

        public static Action<float> BindRunCycle(Transform rigRoot)
        {
            if (!TryLoad(MotionPackId.CommonRun, out var clip) || !clip.HasSkeletalFrames)
                return null;

            // common_run stores rotations relative to each bone's bind orientation
            // in the avatar's space, rather than rotations local to its parent.
            var bones = new Transform[clip.Bones.Length];
            var bindRotations = new Quaternion[bones.Length];
            foreach (var skin in rigRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.sharedMesh == null) continue;
                var skinBones = skin.bones;
                var bindPoses = skin.sharedMesh.bindposes;
                var skinToRig = rigRoot.worldToLocalMatrix * skin.localToWorldMatrix;
                for (int i = 0; i < Math.Min(skinBones.Length, bindPoses.Length); i++)
                {
                    var bone = skinBones[i];
                    if (bone == null || bone.parent == null) continue;
                    int index = Array.IndexOf(clip.Bones, NormalizeMixamoBoneName(bone.name));
                    if (index < 0 || bones[index] != null) continue;
                    bones[index] = bone;
                    bindRotations[index] = (skinToRig * bindPoses[i].inverse).rotation;
                }
            }

            if (Array.Exists(bones, bone => bone == null)) return null;
            float stride = clip.StrideMeters > 0.1f ? clip.StrideMeters : 1.6f;
            int count = clip.ParsedFrameCount;
            return distance =>
            {
                float frame = Mathf.Repeat(distance / stride, 1f) * count;
                int from = Mathf.FloorToInt(frame) % count;
                int to = (from + 1) % count;
                float blend = frame - Mathf.Floor(frame);
                for (int i = 0; i < bones.Length; i++)
                {
                    var delta = Quaternion.Slerp(clip.FrameQuaternions[from * bones.Length + i],
                        clip.FrameQuaternions[to * bones.Length + i], blend);
                    // The clip lists parents before their children. Convert the
                    // target orientation using the parent's newly sampled pose.
                    var target = rigRoot.rotation * delta * bindRotations[i];
                    bones[i].localRotation = Quaternion.Inverse(bones[i].parent.rotation) * target;
                }
            };
        }

        /// <summary>
        /// Applies interpolated quaternion bone rotations from a loaded motion pack onto a Mixamo rig hierarchy.
        /// Keeps root transform grounded and blends smoothly via blendWeight in [0, 1].
        /// </summary>
        public static int ApplyPoseToRig(Transform rigRoot, MotionPackId id, float t01, float blendWeight = 1f, bool loop = true)
        {
            if (rigRoot == null || blendWeight <= 0.001f) return 0;
            if (!TryLoad(id, out MotionClipAsset clip) || !clip.HasSkeletalFrames) return 0;

            var boneMap = new Dictionary<string, Transform>(32, StringComparer.OrdinalIgnoreCase);
            foreach (Transform t in rigRoot.GetComponentsInChildren<Transform>(true))
            {
                string norm = NormalizeMixamoBoneName(t.name);
                if (!boneMap.ContainsKey(norm)) boneMap[norm] = t;
            }

            int driven = 0;
            float w = Mathf.Clamp01(blendWeight);
            for (int i = 0; i < clip.Bones.Length; i++)
            {
                string boneName = clip.Bones[i];
                if (!boneMap.TryGetValue(boneName, out Transform boneTf)) continue;
                Quaternion targetRot = clip.SampleBone(i, t01, loop);
                boneTf.localRotation = w >= 0.999f ? targetRot : Quaternion.Slerp(boneTf.localRotation, targetRot, w);
                driven++;
            }
            return driven;
        }

        private static string NormalizeMixamoBoneName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            int colon = raw.LastIndexOf(':');
            if (colon >= 0 && colon + 1 < raw.Length) raw = raw.Substring(colon + 1);
            if (raw.StartsWith("mixamorig", StringComparison.OrdinalIgnoreCase))
            {
                raw = raw.Substring(9);
                if (raw.Length > 0 && (raw[0] == '_' || raw[0] == '.' || raw[0] == '-'))
                    raw = raw.Substring(1);
            }
            return raw;
        }

        private static string[] ParseStringArray(string json, string key)
        {
            int idx = json.IndexOf(key, StringComparison.Ordinal);
            if (idx < 0) return Array.Empty<string>();
            int lb = json.IndexOf('[', idx);
            int rb = lb >= 0 ? json.IndexOf(']', lb) : -1;
            if (lb < 0 || rb < 0) return Array.Empty<string>();
            var list = new List<string>(24);
            int p = lb + 1;
            while (p < rb)
            {
                int q0 = json.IndexOf('"', p);
                if (q0 < 0 || q0 >= rb) break;
                int q1 = json.IndexOf('"', q0 + 1);
                if (q1 < 0 || q1 >= rb) break;
                list.Add(json.Substring(q0 + 1, q1 - q0 - 1));
                p = q1 + 1;
            }
            return list.ToArray();
        }

        private static Quaternion[] ParseQuaternionFrames(string json, int boneCount, out int frameCount)
        {
            frameCount = 0;
            if (boneCount <= 0) return Array.Empty<Quaternion>();
            int qKey = json.IndexOf("\"q\"", StringComparison.Ordinal);
            if (qKey < 0) return Array.Empty<Quaternion>();
            int outerStart = json.IndexOf('[', qKey);
            if (outerStart < 0) return Array.Empty<Quaternion>();

            var quats = new List<Quaternion>(boneCount * 24);
            int p = outerStart + 1;
            int len = json.Length;
            var frameFloats = new List<float>(boneCount * 4);

            while (p < len)
            {
                char c = json[p];
                if (c == ']') break; // end of outer q array
                if (c == '[')
                {
                    p++;
                    frameFloats.Clear();
                    while (p < len)
                    {
                        char fc = json[p];
                        if (fc == ']') { p++; break; }
                        if ((fc >= '0' && fc <= '9') || fc == '-' || fc == '.')
                        {
                            int start = p;
                            p++;
                            while (p < len)
                            {
                                char nc = json[p];
                                if ((nc >= '0' && nc <= '9') || nc == '.' || nc == '-' || nc == '+' || nc == 'e' || nc == 'E') p++;
                                else break;
                            }
                            if (float.TryParse(json.Substring(start, p - start), NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                                frameFloats.Add(v);
                        }
                        else
                        {
                            p++;
                        }
                    }

                    if (frameFloats.Count >= boneCount * 4)
                    {
                        for (int b = 0; b < boneCount; b++)
                        {
                            int o = b * 4;
                            // Convert Three.js right-handed quaternion (x,y,z,w) -> Unity left-handed (-x, y, z, -w)
                            var q = new Quaternion(-frameFloats[o], frameFloats[o + 1], frameFloats[o + 2], -frameFloats[o + 3]);
                            float magSq = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
                            if (magSq > 1e-6f)
                            {
                                float inv = 1f / Mathf.Sqrt(magSq);
                                q = new Quaternion(q.x * inv, q.y * inv, q.z * inv, q.w * inv);
                            }
                            else
                            {
                                q = Quaternion.identity;
                            }
                            quats.Add(q);
                        }
                        frameCount++;
                    }
                }
                else
                {
                    p++;
                }
            }

            return quats.ToArray();
        }
    }
}
