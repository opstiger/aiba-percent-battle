using System;
using AiBA.Runtime;
using UnityEngine;

namespace AiBA.Presentation
{
    /// <summary>
    /// Code-level 1:1 port of frozen web v2.49.16 src/rendering/court.js
    /// (paintHardwood + makeCourtTexture for "theater90s" and "indoor").
    /// Renders authentic Northern Hard Maple staggered strips, wood blotches, grain,
    /// sneaker scuffs, burgundy/purple painted key, free-throw solid+dashed circle,
    /// 4 lane hash marks, restricted area arc, and regulation 7.24m 3-point line.
    /// </summary>
    public static class CourtTextureGenerator
    {
        private const int TexW = 1024;
        private const int TexH = 1536;

        private struct WoodRng
        {
            private uint state;
            public WoodRng(uint seed) { state = seed; }
            public float Next()
            {
                unchecked { state = state * 1664525u + 1013904223u; }
                return state / 4294967296f;
            }
        }

        public static Texture2D GenerateCourtTexture(bool theater90s)
        {
            var buf = new Color32[TexW * TexH];
            var rng = new WoodRng(theater90s ? 0x51a7c3d9u : 0x9e3779b1u);

            // 1. Base Northern Hard Maple (#c89c5e for theater90s, #cfc3b0 for indoor)
            Color32 baseCol = theater90s ? new Color32(200, 156, 94, 255) : new Color32(207, 195, 176, 255);
            for (int i = 0; i < buf.Length; i++) buf[i] = baseCol;

            float pxPerMeterX = TexW / TrainingGymConfig.CourtWidth;
            float pxPerMeterZ = TexH / TrainingGymConfig.CourtLength;

            // 1.5 Staggered narrow NBA maple strips (0.12m theater, 0.28m indoor)
            float plankW = (theater90s ? 0.12f : 0.28f) * pxPerMeterX;
            for (float px = 0f; px < TexW; px += plankW)
            {
                int ix0 = Mathf.Clamp(Mathf.FloorToInt(px), 0, TexW - 1);
                int ix1 = Mathf.Clamp(Mathf.CeilToInt(px + plankW), ix0 + 1, TexW);
                float py = -rng.Next() * 2.5f * pxPerMeterZ;
                while (py < TexH)
                {
                    float plen = (theater90s ? (1.6f + rng.Next() * 2.8f) : (2.4f + rng.Next() * 2.8f)) * pxPerMeterZ;
                    float tone = rng.Next();
                    int iy0 = Mathf.Clamp(Mathf.FloorToInt(py), 0, TexH);
                    int iy1 = Mathf.Clamp(Mathf.CeilToInt(py + plen), iy0, TexH);

                    if (theater90s)
                    {
                        if (tone < 0.38f)
                        {
                            float a = 0.045f + rng.Next() * 0.055f;
                            BlendRect(buf, ix0, iy0, ix1, iy1, 232, 192, 130, a);
                        }
                        else if (tone > 0.62f)
                        {
                            float a = 0.040f + rng.Next() * 0.052f;
                            BlendRect(buf, ix0, iy0, ix1, iy1, 138, 94, 44, a);
                        }
                        // Fine plank end seam
                        if (iy0 >= 0 && iy0 < TexH)
                            BlendRect(buf, ix0, iy0, ix1, Mathf.Min(TexH, iy0 + 1), 96, 62, 28, 0.038f);
                    }
                    else
                    {
                        if (tone < 0.42f)
                        {
                            float a = 0.020f + rng.Next() * 0.022f;
                            BlendRect(buf, ix0, iy0, Mathf.Max(ix0 + 1, ix1 - 1), iy1, 232, 224, 210, a);
                        }
                        else if (tone > 0.60f)
                        {
                            float a = 0.018f + rng.Next() * 0.020f;
                            BlendRect(buf, ix0, iy0, Mathf.Max(ix0 + 1, ix1 - 1), iy1, 164, 150, 130, a);
                        }
                    }
                    py += plen;
                }
                if (theater90s)
                    BlendRect(buf, ix0, 0, Mathf.Min(TexW, ix0 + 1), TexH, 92, 58, 24, 0.028f);
            }

            // 2. Low-frequency natural wood blotches (14 soft radial gradients)
            for (int i = 0; i < 14; i++)
            {
                float cx = rng.Next() * TexW;
                float cy = rng.Next() * TexH;
                float rad = (2.5f + rng.Next() * 6.5f) * pxPerMeterX;
                bool warm = rng.Next() < 0.5f;
                byte r = warm ? (byte)228 : (byte)154;
                byte g = warm ? (byte)218 : (byte)142;
                byte b = warm ? (byte)200 : (byte)126;
                float maxA = warm ? 0.048f : 0.045f;
                BlendRadial(buf, cx, cy, rad, r, g, b, maxA);
            }

            // 3. 185 wavy wood grain lines
            for (int i = 0; i < 185; i++)
            {
                float x0 = rng.Next() * TexW;
                float amp = 6f + rng.Next() * 20f;
                float y0 = rng.Next() * TexH;
                float y1 = Mathf.Min(TexH - 1, y0 + (0.3f + rng.Next() * 0.9f) * TexH);
                bool dark = rng.Next() < 0.55f;
                byte r = dark ? (byte)156 : (byte)236;
                byte g = dark ? (byte)142 : (byte)228;
                byte b = dark ? (byte)122 : (byte)214;
                float alpha = dark ? (0.022f + rng.Next() * 0.028f) : (0.018f + rng.Next() * 0.026f);
                float prevX = x0, prevY = y0;
                float y = y0;
                while (y < y1)
                {
                    y += 35f + rng.Next() * 90f;
                    float ny = Mathf.Min(y, y1);
                    float nx = x0 + Mathf.Sin(ny * 0.004f + i) * amp;
                    DrawLine(buf, prevX, prevY, nx, ny, 1.5f, r, g, b, alpha);
                    prevX = nx;
                    prevY = ny;
                }
            }

            // 4. 240 sneaker scuff marks (140 concentrated in paint & near 3pt arc)
            for (int i = 0; i < 240; i++)
            {
                bool inHotZone = i < 140;
                float wx = inHotZone ? (rng.Next() - 0.5f) * 11.5f : (rng.Next() - 0.5f) * 14.2f;
                float wz = inHotZone ? (-9.0f + rng.Next() * 10.5f) : (-9.2f + rng.Next() * 27.5f);
                float sx = U(wx), sy = V(wz);
                float ang = rng.Next() * Mathf.PI * 2f;
                float len = (0.14f + rng.Next() * 0.34f) * pxPerMeterX;
                bool darkScuff = rng.Next() < 0.65f;
                byte r = darkScuff ? (byte)64 : (byte)235;
                byte g = darkScuff ? (byte)54 : (byte)228;
                byte b = darkScuff ? (byte)46 : (byte)215;
                float alpha = darkScuff ? (0.032f + rng.Next() * 0.038f) : (0.024f + rng.Next() * 0.026f);
                DrawLine(buf, sx, sy, sx + Mathf.Cos(ang) * len, sy + Mathf.Sin(ang) * len, 1.6f, r, g, b, alpha);
            }

            // 5. Subtle warm stage spotlight falloff centered on near halfcourt for theater90s
            if (theater90s)
            {
                BlendRadial(buf, U(0f), V(-4.2f), 8.2f * pxPerMeterX, 255, 224, 168, 0.11f);
            }

            // --- Court Markings (exact src/rendering/court.js lines 242-316) ---
            float nearBase = TrainingGymConfig.NearBaselineZ; // -9.58f
            float farBase = TrainingGymConfig.FarBaselineZ;   // +19.07f
            float midZ = TrainingGymConfig.CourtCenterZ;      // +4.745f
            float hoopZ = TrainingGymConfig.HoopCenter.z;     // -8.00f
            float farHoopZ = 17.49f;
            float nearFT = nearBase + 5.79f;                  // -3.79f
            float farFT = farBase - 5.79f;                    // +13.28f

            // Near painted key: Theater 90s Bulls Burgundy rgba(138,32,44,0.76), Indoor Lakers Purple rgba(52,22,90,0.46)
            if (theater90s)
            {
                BlendRect(buf, Mathf.RoundToInt(U(-2.45f)), Mathf.RoundToInt(V(nearBase)),
                    Mathf.RoundToInt(U(2.45f)), Mathf.RoundToInt(V(nearFT)), 138, 32, 44, 0.78f);
            }
            else
            {
                BlendRect(buf, Mathf.RoundToInt(U(-2.45f)), Mathf.RoundToInt(V(nearBase)),
                    Mathf.RoundToInt(U(2.45f)), Mathf.RoundToInt(V(nearFT)), 52, 22, 90, 0.48f);
                DrawRectOutline(buf, U(-2.33f), V(nearBase + 0.12f), U(2.33f), V(nearFT - 0.12f), 3.2f, 253, 185, 39, 0.82f);
            }

            // Perimeter sidelines & baselines (#f4f4f6, 3.4px)
            DrawRectOutline(buf, U(-7.62f) + 2f, V(nearBase) + 2f, U(7.62f) - 2f, V(farBase) - 2f, 3.5f, 244, 244, 246, 0.96f);

            // Midcourt line & center circle (r = 1.8m)
            DrawLine(buf, U(-7.62f), V(midZ), U(7.62f), V(midZ), 3.2f, 244, 244, 246, 0.86f);
            DrawArcWorld(buf, 0f, midZ, 1.8f, 0f, Mathf.PI * 2f, 72, 3.2f, 244, 244, 246, 0.86f, false);

            // Near key outline
            DrawRectOutline(buf, U(-2.45f), V(nearBase), U(2.45f), V(nearFT), 3.2f, 242, 242, 242, 0.90f);

            // Near free-throw circle: solid upper half (z >= nearFT, 0..PI), dashed lower half (PI..2PI)
            DrawArcWorld(buf, 0f, nearFT, 1.8f, 0f, Mathf.PI, 48, 3.2f, 242, 242, 242, 0.90f, false);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, Mathf.PI, Mathf.PI * 2f, 48, 3.2f, 242, 242, 242, 0.88f, true);

            // 4 Lane Hash Marks per side + Restricted Area Arc (r = 1.22m around hoopZ)
            float[] hashDz = { 2.13f, 2.44f, 3.35f, 4.27f };
            for (int side = -1; side <= 1; side += 2)
            {
                float lx = side * 2.45f;
                for (int h = 0; h < hashDz.Length; h++)
                {
                    float hz = nearBase + hashDz[h];
                    DrawLine(buf, U(lx), V(hz), U(lx + side * 0.28f), V(hz), 3.2f, 242, 242, 242, 0.90f);
                }
                float rx = side * 1.22f;
                DrawLine(buf, U(rx), V(nearBase + 1.20f), U(rx), V(hoopZ), 3.0f, 242, 242, 242, 0.90f);
            }
            DrawArcWorld(buf, 0f, hoopZ, 1.22f, 0f, Mathf.PI, 40, 3.0f, 242, 242, 242, 0.90f, false);

            // Near 3-point line (#dce2e8, arcR = 7.24m, corner sideX = 6.71m)
            const float arcR = 7.24f;
            const float sideX = 6.71f;
            float zJoin = hoopZ + Mathf.Sqrt(arcR * arcR - sideX * sideX);
            DrawLine(buf, U(-sideX), V(nearBase), U(-sideX), V(zJoin), 3.4f, 220, 226, 232, 0.96f);
            DrawLine(buf, U(sideX), V(nearBase), U(sideX), V(zJoin), 3.4f, 220, 226, 232, 0.96f);
            float aR = Mathf.Atan2(zJoin - hoopZ, sideX);
            float aL = Mathf.Atan2(zJoin - hoopZ, -sideX);
            DrawArcWorld(buf, 0f, hoopZ, arcR, aR, aL, 84, 3.4f, 220, 226, 232, 0.96f, false);

            // Far halfcourt markings (subtler rgba(216,221,226,0.65))
            DrawRectOutline(buf, U(-2.45f), V(farFT), U(2.45f), V(farBase), 3.0f, 216, 221, 226, 0.65f);
            DrawArcWorld(buf, 0f, farFT, 1.8f, 0f, Mathf.PI * 2f, 48, 3.0f, 216, 221, 226, 0.65f, false);
            for (int side = -1; side <= 1; side += 2)
            {
                float lx = side * 2.45f;
                for (int h = 0; h < hashDz.Length; h++)
                {
                    float hz = farBase - hashDz[h];
                    DrawLine(buf, U(lx), V(hz), U(lx + side * 0.28f), V(hz), 2.8f, 216, 221, 226, 0.65f);
                }
            }
            DrawArcWorld(buf, 0f, farHoopZ, 1.22f, Mathf.PI, Mathf.PI * 2f, 36, 2.8f, 216, 221, 226, 0.65f, false);
            float farJoin = farHoopZ - Mathf.Sqrt(arcR * arcR - sideX * sideX);
            DrawLine(buf, U(-sideX), V(farBase), U(-sideX), V(farJoin), 3.0f, 216, 221, 226, 0.65f);
            DrawLine(buf, U(sideX), V(farBase), U(sideX), V(farJoin), 3.0f, 216, 221, 226, 0.65f);
            float faL = Mathf.Atan2(farJoin - farHoopZ, -sideX);
            float faR = Mathf.Atan2(farJoin - farHoopZ, sideX);
            DrawArcWorld(buf, 0f, farHoopZ, arcR, faL, faR, 64, 3.0f, 216, 221, 226, 0.65f, false);

            // Center Court Purple-Gold AIBA Winged Basketball Logo (court.js lines 317-392)
            DrawCenterAibaLogo(buf, midZ, pxPerMeterX, pxPerMeterZ);

            // Shooting spot decals (court.js lines 394-401: 5 racks + 2 deeps + halfcourt)
            for (int i = 0; i < TrainingGymConfig.Racks.Length; i++)
            {
                Vector3 rp = TrainingGymConfig.Racks[i].Position;
                DrawSpotDecal(buf, rp.x, rp.z, 0.42f, 124, 252, 107, 0.06f, 150, 230, 140, 0.42f, 3.2f);
            }
            DrawSpotDecal(buf, -3.7f, 0.95f, 0.46f, 80, 190, 255, 0.07f, 120, 205, 255, 0.45f, 3.2f);
            DrawSpotDecal(buf, 3.7f, 0.95f, 0.46f, 80, 190, 255, 0.07f, 120, 205, 255, 0.45f, 3.2f);
            DrawSpotDecal(buf, 0f, 4.245f, 0.58f, 255, 210, 63, 0.08f, 255, 210, 63, 0.50f, 3.4f);

            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Exact 1:1 port of src/rendering/world-places.js lines 375-456:
        /// Weathered Angels Gate Park LA asphalt court (#57585b base, #535558 field, #505255 key,
        /// organic asphalt mottling, repair patches, high-traffic wear, tar cracks, and heavily worn #dfe1dd lines).
        /// </summary>
        public static Texture2D GenerateMedCliffAsphaltTexture()
        {
            var buf = new Color32[TexW * TexH];
            var rng = new WoodRng(0x7a3f91c5u);

            // Base weathered asphalt (#535558)
            var fieldCol = new Color32(83, 85, 88, 255);
            for (int i = 0; i < buf.Length; i++) buf[i] = fieldCol;

            float pxPerMeterX = TexW / TrainingGymConfig.CourtWidth;
            float nearBase = TrainingGymConfig.NearBaselineZ;
            float farBase = TrainingGymConfig.FarBaselineZ;
            float midZ = TrainingGymConfig.CourtCenterZ;
            float hoopZ = TrainingGymConfig.HoopCenter.z;
            float farHoopZ = 17.49f;
            float nearFT = nearBase + 5.79f;
            float farFT = farBase - 5.79f;

            // Slightly darker painted key (#505255)
            BlendRect(buf, Mathf.RoundToInt(U(-2.45f)), Mathf.RoundToInt(V(nearBase)),
                Mathf.RoundToInt(U(2.45f)), Mathf.RoundToInt(V(nearFT)), 72, 74, 78, 0.35f);

            // 1) 70 large organic warm/cool asphalt mottling gradients (no grid)
            for (int i = 0; i < 70; i++)
            {
                float cx = rng.Next() * TexW;
                float cy = rng.Next() * TexH;
                float rad = (1.4f + rng.Next() * 4.2f) * pxPerMeterX;
                float pick = rng.Next();
                byte r = pick < 0.45f ? (byte)150 : (pick < 0.72f ? (byte)36 : (byte)68);
                byte g = pick < 0.45f ? (byte)148 : (pick < 0.72f ? (byte)37 : (byte)69);
                byte b = pick < 0.45f ? (byte)144 : (pick < 0.72f ? (byte)40 : (byte)72);
                BlendRadial(buf, cx, cy, rad, r, g, b, 0.07f + rng.Next() * 0.08f);
            }

            // 2) Organic asphalt repair patches
            var patches = new (float x, float z, float rx, float rz)[]
            {
                (-4.9f, -5.4f, 1.75f, 1.15f), (4.1f, -2.1f, 2.0f, 1.2f), (-2.1f, 2.6f, 1.6f, 1.05f),
                (5.8f, -7.8f, 1.9f, 1.25f), (-6.8f, -1.5f, 1.5f, 1.0f), (1.6f, -9.4f, 1.8f, 0.95f)
            };
            foreach (var p in patches)
                BlendRadial(buf, U(p.x), V(p.z), p.rx * pxPerMeterX, 38, 40, 44, 0.16f + rng.Next() * 0.06f);

            // 3) High-traffic sneaker wear zones (paint, FT line, top of key, wings)
            var wearZones = new (float x, float z, float r)[]
            {
                (0f, nearBase + 1.7f, 2.4f), (0f, nearBase + 5.8f, 2.1f), (0f, nearBase + 7.9f, 1.9f),
                (-5.4f, nearBase + 5.2f, 1.6f), (5.4f, nearBase + 5.2f, 1.6f)
            };
            foreach (var wz in wearZones)
                BlendRadial(buf, U(wz.x), V(wz.z), wz.r * pxPerMeterX, 22, 23, 26, 0.24f);

            // 4) 16 meandering black tar cracks
            for (int i = 0; i < 16; i++)
            {
                float cx = (rng.Next() - 0.5f) * 14.4f;
                float cz = nearBase + rng.Next() * TrainingGymConfig.CourtLength;
                bool tar = i < 7;
                byte cr = tar ? (byte)14 : (byte)28;
                byte cg = tar ? (byte)15 : (byte)29;
                byte cb = tar ? (byte)17 : (byte)32;
                float ca = tar ? (0.48f + rng.Next() * 0.20f) : (0.24f + rng.Next() * 0.14f);
                float lw = tar ? 2.2f : 1.2f;
                for (int s = 0; s < 10; s++)
                {
                    float nx = cx + (rng.Next() - 0.5f) * 0.78f;
                    float nz = cz + (rng.Next() - 0.42f) * 0.72f;
                    DrawLine(buf, U(cx), V(cz), U(nx), V(nz), lw, cr, cg, cb, ca);
                    cx = nx; cz = nz;
                }
            }

            // 5) Regulation weathered white markings (#dfe1dd)
            DrawRectOutline(buf, U(-7.62f) + 2f, V(nearBase) + 2f, U(7.62f) - 2f, V(farBase) - 2f, 3.4f, 223, 225, 221, 0.88f);
            DrawLine(buf, U(-7.62f), V(midZ), U(7.62f), V(midZ), 3.0f, 223, 225, 221, 0.80f);
            DrawArcWorld(buf, 0f, midZ, 1.8f, 0f, Mathf.PI * 2f, 64, 3.0f, 223, 225, 221, 0.80f, false);
            DrawRectOutline(buf, U(-2.45f), V(nearBase), U(2.45f), V(nearFT), 3.2f, 223, 225, 221, 0.88f);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, 0f, Mathf.PI, 48, 3.2f, 223, 225, 221, 0.88f, false);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, Mathf.PI, Mathf.PI * 2f, 48, 3.0f, 223, 225, 221, 0.78f, true);

            float[] hashDz = { 1.75f, 2.65f, 3.55f, 4.45f };
            for (int side = -1; side <= 1; side += 2)
            {
                float lx = side * 2.45f;
                for (int h = 0; h < hashDz.Length; h++)
                    DrawLine(buf, U(lx), V(nearBase + hashDz[h]), U(lx + side * 0.25f), V(nearBase + hashDz[h]), 3.0f, 223, 225, 221, 0.85f);
            }
            DrawArcWorld(buf, 0f, hoopZ, 1.22f, 0f, Mathf.PI, 36, 2.8f, 223, 225, 221, 0.82f, false);

            const float arcR = 7.24f, sideX = 6.71f;
            float zJoin = hoopZ + Mathf.Sqrt(arcR * arcR - sideX * sideX);
            DrawLine(buf, U(-sideX), V(nearBase), U(-sideX), V(zJoin), 3.2f, 223, 225, 221, 0.88f);
            DrawLine(buf, U(sideX), V(nearBase), U(sideX), V(zJoin), 3.2f, 223, 225, 221, 0.88f);
            DrawArcWorld(buf, 0f, hoopZ, arcR, Mathf.Atan2(zJoin - hoopZ, sideX), Mathf.Atan2(zJoin - hoopZ, -sideX), 84, 3.2f, 223, 225, 221, 0.88f, false);

            // Far halfcourt lines
            DrawRectOutline(buf, U(-2.45f), V(farFT), U(2.45f), V(farBase), 2.8f, 210, 212, 208, 0.62f);
            DrawArcWorld(buf, 0f, farFT, 1.8f, 0f, Mathf.PI * 2f, 48, 2.8f, 210, 212, 208, 0.62f, false);
            float farJoin = farHoopZ - Mathf.Sqrt(arcR * arcR - sideX * sideX);
            DrawLine(buf, U(-sideX), V(farBase), U(-sideX), V(farJoin), 2.8f, 210, 212, 208, 0.62f);
            DrawLine(buf, U(sideX), V(farBase), U(sideX), V(farJoin), 2.8f, 210, 212, 208, 0.62f);
            DrawArcWorld(buf, 0f, farHoopZ, arcR, Mathf.Atan2(farJoin - farHoopZ, -sideX), Mathf.Atan2(farJoin - farHoopZ, sideX), 64, 2.8f, 210, 212, 208, 0.62f, false);

            // 6) Heavy post-line asphalt aggregate grain & chipped paint flecks OVER the white lines (world-places.js:443-456)
            for (int i = 0; i < 45000; i++)
            {
                int px = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexW), 0, TexW - 1);
                int py = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexH), 0, TexH - 1);
                bool light = rng.Next() > 0.46f;
                BlendPixel(buf, px, py, light ? (byte)176 : (byte)18, light ? (byte)176 : (byte)19, light ? (byte)172 : (byte)22, light ? 0.11f : 0.15f);
            }
            for (int i = 0; i < 850; i++)
            {
                int px = Mathf.FloorToInt(rng.Next() * TexW);
                int py = Mathf.FloorToInt(rng.Next() * (TexH * 0.55f));
                int rw = 2 + Mathf.FloorToInt(rng.Next() * 8f);
                int rh = 1 + Mathf.FloorToInt(rng.Next() * 5f);
                BlendRect(buf, px, py, px + rw, py + rh, 83, 85, 88, 0.42f + rng.Next() * 0.34f);
            }

            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Exact 1:1 port of src/rendering/world-wonders.js lunarCrater regolith court:
        /// Dusty Apollo lunar basalt (#717479) with micro-craters and chalky #cfd3d9 court lines.
        /// </summary>
        public static Texture2D GenerateLunarRegolithCourtTexture()
        {
            var buf = new Color32[TexW * TexH];
            var rng = new WoodRng(0x19690720u);

            var regolith = new Color32(113, 116, 121, 255); // #717479
            for (int i = 0; i < buf.Length; i++) buf[i] = regolith;

            float pxPerMeterX = TexW / TrainingGymConfig.CourtWidth;
            float nearBase = TrainingGymConfig.NearBaselineZ;
            float farBase = TrainingGymConfig.FarBaselineZ;
            float midZ = TrainingGymConfig.CourtCenterZ;
            float hoopZ = TrainingGymConfig.HoopCenter.z;
            float nearFT = nearBase + 5.79f;

            // Lunar dust mottling & subtle micro-craters
            for (int i = 0; i < 85; i++)
            {
                float cx = rng.Next() * TexW;
                float cy = rng.Next() * TexH;
                float rad = (0.8f + rng.Next() * 3.2f) * pxPerMeterX;
                bool dark = rng.Next() < 0.55f;
                BlendRadial(buf, cx, cy, rad, dark ? (byte)64 : (byte)158, dark ? (byte)66 : (byte)160, dark ? (byte)70 : (byte)166, 0.08f + rng.Next() * 0.08f);
            }

            // Chalky regolith court lines (#cfd3d9)
            DrawRectOutline(buf, U(-7.62f) + 2f, V(nearBase) + 2f, U(7.62f) - 2f, V(farBase) - 2f, 3.0f, 207, 211, 217, 0.78f);
            DrawLine(buf, U(-7.62f), V(midZ), U(7.62f), V(midZ), 2.8f, 207, 211, 217, 0.72f);
            DrawArcWorld(buf, 0f, midZ, 1.8f, 0f, Mathf.PI * 2f, 64, 2.8f, 207, 211, 217, 0.72f, false);
            DrawRectOutline(buf, U(-2.45f), V(nearBase), U(2.45f), V(nearFT), 2.8f, 207, 211, 217, 0.78f);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, 0f, Mathf.PI, 48, 2.8f, 207, 211, 217, 0.78f, false);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, Mathf.PI, Mathf.PI * 2f, 48, 2.6f, 207, 211, 217, 0.65f, true);
            DrawArcWorld(buf, 0f, hoopZ, 1.22f, 0f, Mathf.PI, 36, 2.6f, 207, 211, 217, 0.75f, false);

            const float arcR = 7.24f, sideX = 6.71f;
            float zJoin = hoopZ + Mathf.Sqrt(arcR * arcR - sideX * sideX);
            DrawLine(buf, U(-sideX), V(nearBase), U(-sideX), V(zJoin), 3.0f, 207, 211, 217, 0.78f);
            DrawLine(buf, U(sideX), V(nearBase), U(sideX), V(zJoin), 3.0f, 207, 211, 217, 0.78f);
            DrawArcWorld(buf, 0f, hoopZ, arcR, Mathf.Atan2(zJoin - hoopZ, sideX), Mathf.Atan2(zJoin - hoopZ, -sideX), 84, 3.0f, 207, 211, 217, 0.78f, false);

            // Fine regolith powder grain over lines
            for (int i = 0; i < 36000; i++)
            {
                int px = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexW), 0, TexW - 1);
                int py = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexH), 0, TexH - 1);
                bool light = rng.Next() > 0.5f;
                BlendPixel(buf, px, py, light ? (byte)176 : (byte)42, light ? (byte)178 : (byte)44, light ? (byte)184 : (byte)48, 0.11f);
            }

            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Exact 1:1 port of src/rendering/world-wonders.js tokyoRooftop court:
        /// Dark slate-navy rooftop asphalt (#252c38), bold Tokyo crimson key (#b8382c),
        /// crisp ice-white markings (#eef2f8) & subtle nighttime specular wear.
        /// </summary>
        public static Texture2D GenerateTokyoRooftopCourtTexture()
        {
            var buf = new Color32[TexW * TexH];
            var rng = new WoodRng(0x706b7930u);

            var fieldCol = new Color32(37, 44, 56, 255); // #252c38
            for (int i = 0; i < buf.Length; i++) buf[i] = fieldCol;

            float pxPerMeterX = TexW / TrainingGymConfig.CourtWidth;
            float nearBase = TrainingGymConfig.NearBaselineZ;
            float farBase = TrainingGymConfig.FarBaselineZ;
            float midZ = TrainingGymConfig.CourtCenterZ;
            float hoopZ = TrainingGymConfig.HoopCenter.z;
            float nearFT = nearBase + 5.79f;

            // Bold Tokyo crimson key (#b8382c)
            BlendRect(buf, Mathf.RoundToInt(U(-2.45f)), Mathf.RoundToInt(V(nearBase)),
                Mathf.RoundToInt(U(2.45f)), Mathf.RoundToInt(V(nearFT)), 184, 56, 44, 0.96f);

            // Subtle rooftop concrete mottling
            for (int i = 0; i < 65; i++)
            {
                float cx = rng.Next() * TexW;
                float cy = rng.Next() * TexH;
                float rad = (1.0f + rng.Next() * 2.8f) * pxPerMeterX;
                bool light = rng.Next() < 0.55f;
                BlendRadial(buf, cx, cy, rad, light ? (byte)64 : (byte)22, light ? (byte)74 : (byte)28, light ? (byte)92 : (byte)38, 0.08f + rng.Next() * 0.07f);
            }

            // Crisp ice-white markings (#eef2f8)
            DrawRectOutline(buf, U(-7.62f) + 2f, V(nearBase) + 2f, U(7.62f) - 2f, V(farBase) - 2f, 3.2f, 238, 242, 248, 0.95f);
            DrawLine(buf, U(-7.62f), V(midZ), U(7.62f), V(midZ), 3.0f, 238, 242, 248, 0.90f);
            DrawArcWorld(buf, 0f, midZ, 1.8f, 0f, Mathf.PI * 2f, 64, 3.0f, 238, 242, 248, 0.90f, false);
            DrawRectOutline(buf, U(-2.45f), V(nearBase), U(2.45f), V(nearFT), 3.0f, 238, 242, 248, 0.95f);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, 0f, Mathf.PI, 48, 3.0f, 238, 242, 248, 0.95f, false);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, Mathf.PI, Mathf.PI * 2f, 48, 2.8f, 238, 242, 248, 0.74f, true);
            DrawArcWorld(buf, 0f, hoopZ, 1.22f, 0f, Mathf.PI, 36, 2.8f, 238, 242, 248, 0.92f, false);

            const float arcR = 7.24f, sideX = 6.71f;
            float zJoin = hoopZ + Mathf.Sqrt(arcR * arcR - sideX * sideX);
            DrawLine(buf, U(-sideX), V(nearBase), U(-sideX), V(zJoin), 3.2f, 238, 242, 248, 0.95f);
            DrawLine(buf, U(sideX), V(nearBase), U(sideX), V(zJoin), 3.2f, 238, 242, 248, 0.95f);
            DrawArcWorld(buf, 0f, hoopZ, arcR, Mathf.Atan2(zJoin - hoopZ, sideX), Mathf.Atan2(zJoin - hoopZ, -sideX), 84, 3.2f, 238, 242, 248, 0.95f, false);

            for (int i = 0; i < 20000; i++)
            {
                int px = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexW), 0, TexW - 1);
                int py = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexH), 0, TexH - 1);
                bool light = rng.Next() > 0.5f;
                BlendPixel(buf, px, py, light ? (byte)110 : (byte)16, light ? (byte)122 : (byte)20, light ? (byte)142 : (byte)28, 0.09f);
            }

            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Exact 1:1 port of src/rendering/christmas-court.js court:
        /// Frost-dusted winter slate court (#58646e) with soft swept snow patches (#d6dfe6),
        /// deeper slate key (#4c5862) & crisp snow-white lines (#eef3f8).
        /// </summary>
        public static Texture2D GenerateChristmasEveCourtTexture()
        {
            var buf = new Color32[TexW * TexH];
            var rng = new WoodRng(0x1225c4e7u);

            var fieldCol = new Color32(88, 100, 110, 255); // #58646e
            for (int i = 0; i < buf.Length; i++) buf[i] = fieldCol;

            float pxPerMeterX = TexW / TrainingGymConfig.CourtWidth;
            float nearBase = TrainingGymConfig.NearBaselineZ;
            float farBase = TrainingGymConfig.FarBaselineZ;
            float midZ = TrainingGymConfig.CourtCenterZ;
            float hoopZ = TrainingGymConfig.HoopCenter.z;
            float nearFT = nearBase + 5.79f;

            // Deeper frosted key (#4c5862)
            BlendRect(buf, Mathf.RoundToInt(U(-2.45f)), Mathf.RoundToInt(V(nearBase)),
                Mathf.RoundToInt(U(2.45f)), Mathf.RoundToInt(V(nearFT)), 76, 88, 98, 0.90f);

            // Soft blown snow & frost dusting across the court (matching web_christmaseve.png!)
            for (int i = 0; i < 95; i++)
            {
                float cx = rng.Next() * TexW;
                float cy = rng.Next() * TexH;
                float rad = (1.2f + rng.Next() * 3.8f) * pxPerMeterX;
                bool snow = rng.Next() < 0.72f;
                BlendRadial(buf, cx, cy, rad, snow ? (byte)214 : (byte)64, snow ? (byte)223 : (byte)74, snow ? (byte)232 : (byte)84, 0.14f + rng.Next() * 0.14f);
            }

            // Crisp snow-white lines (#eef3f8)
            DrawRectOutline(buf, U(-7.62f) + 2f, V(nearBase) + 2f, U(7.62f) - 2f, V(farBase) - 2f, 3.2f, 238, 243, 248, 0.88f);
            DrawLine(buf, U(-7.62f), V(midZ), U(7.62f), V(midZ), 3.0f, 238, 243, 248, 0.84f);
            DrawArcWorld(buf, 0f, midZ, 1.8f, 0f, Mathf.PI * 2f, 64, 3.0f, 238, 243, 248, 0.84f, false);
            DrawRectOutline(buf, U(-2.45f), V(nearBase), U(2.45f), V(nearFT), 3.0f, 238, 243, 248, 0.88f);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, 0f, Mathf.PI, 48, 3.0f, 238, 243, 248, 0.88f, false);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, Mathf.PI, Mathf.PI * 2f, 48, 2.8f, 238, 243, 248, 0.70f, true);
            DrawArcWorld(buf, 0f, hoopZ, 1.22f, 0f, Mathf.PI, 36, 2.8f, 238, 243, 248, 0.84f, false);

            const float arcR = 7.24f, sideX = 6.71f;
            float zJoin = hoopZ + Mathf.Sqrt(arcR * arcR - sideX * sideX);
            DrawLine(buf, U(-sideX), V(nearBase), U(-sideX), V(zJoin), 3.2f, 238, 243, 248, 0.88f);
            DrawLine(buf, U(sideX), V(nearBase), U(sideX), V(zJoin), 3.2f, 238, 243, 248, 0.88f);
            DrawArcWorld(buf, 0f, hoopZ, arcR, Mathf.Atan2(zJoin - hoopZ, sideX), Mathf.Atan2(zJoin - hoopZ, -sideX), 84, 3.2f, 238, 243, 248, 0.88f, false);

            for (int i = 0; i < 24000; i++)
            {
                int px = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexW), 0, TexW - 1);
                int py = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexH), 0, TexH - 1);
                bool frost = rng.Next() > 0.38f;
                BlendPixel(buf, px, py, frost ? (byte)228 : (byte)54, frost ? (byte)235 : (byte)64, frost ? (byte)242 : (byte)74, 0.11f);
            }

            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Exact 1:1 port of src/rendering/rainforest.js court:
        /// Deep mossy olive-green forest floor (#374a38), deeper key (#324434),
        /// warm sunlit dapples, fallen bronze leaves & soft cream chalk lines (#e4dcc0).
        /// </summary>
        public static Texture2D GenerateRainforestCourtTexture()
        {
            var buf = new Color32[TexW * TexH];
            var rng = new WoodRng(0x284e19a7u);

            var fieldCol = new Color32(55, 74, 56, 255); // #374a38
            for (int i = 0; i < buf.Length; i++) buf[i] = fieldCol;

            float pxPerMeterX = TexW / TrainingGymConfig.CourtWidth;
            float nearBase = TrainingGymConfig.NearBaselineZ;
            float farBase = TrainingGymConfig.FarBaselineZ;
            float midZ = TrainingGymConfig.CourtCenterZ;
            float hoopZ = TrainingGymConfig.HoopCenter.z;
            float nearFT = nearBase + 5.79f;

            // Deeper mossy key (#324434)
            BlendRect(buf, Mathf.RoundToInt(U(-2.45f)), Mathf.RoundToInt(V(nearBase)),
                Mathf.RoundToInt(U(2.45f)), Mathf.RoundToInt(V(nearFT)), 50, 68, 52, 0.94f);

            // Warm golden canopy dapples & deep damp moss shadows
            for (int i = 0; i < 85; i++)
            {
                float cx = rng.Next() * TexW;
                float cy = rng.Next() * TexH;
                float rad = (1.1f + rng.Next() * 3.2f) * pxPerMeterX;
                bool sunlit = rng.Next() < 0.45f;
                BlendRadial(buf, cx, cy, rad, sunlit ? (byte)132 : (byte)28, sunlit ? (byte)136 : (byte)40, sunlit ? (byte)64 : (byte)26, 0.14f + rng.Next() * 0.10f);
            }

            // Soft cream-moss chalk lines (#e4dcc0)
            DrawRectOutline(buf, U(-7.62f) + 2f, V(nearBase) + 2f, U(7.62f) - 2f, V(farBase) - 2f, 3.0f, 228, 220, 192, 0.68f);
            DrawLine(buf, U(-7.62f), V(midZ), U(7.62f), V(midZ), 2.8f, 228, 220, 192, 0.64f);
            DrawArcWorld(buf, 0f, midZ, 1.8f, 0f, Mathf.PI * 2f, 64, 2.8f, 228, 220, 192, 0.64f, false);
            DrawRectOutline(buf, U(-2.45f), V(nearBase), U(2.45f), V(nearFT), 2.8f, 228, 220, 192, 0.68f);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, 0f, Mathf.PI, 48, 2.8f, 228, 220, 192, 0.68f, false);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, Mathf.PI, Mathf.PI * 2f, 48, 2.6f, 228, 220, 192, 0.52f, true);
            DrawArcWorld(buf, 0f, hoopZ, 1.22f, 0f, Mathf.PI, 36, 2.6f, 228, 220, 192, 0.66f, false);

            const float arcR = 7.24f, sideX = 6.71f;
            float zJoin = hoopZ + Mathf.Sqrt(arcR * arcR - sideX * sideX);
            DrawLine(buf, U(-sideX), V(nearBase), U(-sideX), V(zJoin), 3.0f, 228, 220, 192, 0.68f);
            DrawLine(buf, U(sideX), V(nearBase), U(sideX), V(zJoin), 3.0f, 228, 220, 192, 0.68f);
            DrawArcWorld(buf, 0f, hoopZ, arcR, Mathf.Atan2(zJoin - hoopZ, sideX), Mathf.Atan2(zJoin - hoopZ, -sideX), 84, 3.0f, 228, 220, 192, 0.68f, false);

            // Moss grain & tiny fallen bronze leaves
            for (int i = 0; i < 28000; i++)
            {
                int px = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexW), 0, TexW - 1);
                int py = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexH), 0, TexH - 1);
                bool leaf = rng.Next() > 0.96f;
                if (leaf) BlendPixel(buf, px, py, 165, 114, 54, 0.55f);
                else BlendPixel(buf, px, py, 32, 46, 30, 0.12f);
            }

            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Exact 1:1 port of src/rendering/walking-castle.js deck court:
        /// Weathered sky-ship timber planks (#8a7256 / #786248 / #988062) with caulked plank seams,
        /// subtle grain & worn chalk court lines (#ebe5d4).
        /// </summary>
        public static Texture2D GenerateWalkingCastleDeckTexture()
        {
            var buf = new Color32[TexW * TexH];
            var rng = new WoodRng(0x6c42a819u);

            const int plankCount = 34;
            float plankW = TexW / (float)plankCount;
            var plankTones = new Color32[]
            {
                new Color32(138, 114, 86, 255),
                new Color32(124, 102, 76, 255),
                new Color32(148, 124, 94, 255),
                new Color32(114, 93, 70, 255),
                new Color32(132, 110, 82, 255)
            };

            for (int x = 0; x < TexW; x++)
            {
                int pIdx = Mathf.Min(plankCount - 1, Mathf.FloorToInt(x / plankW));
                float localU = (x - pIdx * plankW) / plankW;
                bool isSeam = localU < 0.06f || localU > 0.94f;
                Color32 baseC = plankTones[(pIdx * 7 + 3) % plankTones.Length];
                for (int y = 0; y < TexH; y++)
                {
                    float wave = Mathf.Sin(y * 0.045f + pIdx * 1.9f) * 6f + Mathf.Sin(x * 0.7f + y * 0.02f) * 4f;
                    int r = Mathf.Clamp(baseC.r + (int)wave, 0, 255);
                    int g = Mathf.Clamp(baseC.g + (int)(wave * 0.85f), 0, 255);
                    int b = Mathf.Clamp(baseC.b + (int)(wave * 0.70f), 0, 255);
                    if (isSeam) { r = (int)(r * 0.45f); g = (int)(g * 0.45f); b = (int)(b * 0.45f); }
                    buf[y * TexW + x] = new Color32((byte)r, (byte)g, (byte)b, 255);
                }
            }

            float nearBase = TrainingGymConfig.NearBaselineZ;
            float farBase = TrainingGymConfig.FarBaselineZ;
            float midZ = TrainingGymConfig.CourtCenterZ;
            float hoopZ = TrainingGymConfig.HoopCenter.z;
            float nearFT = nearBase + 5.79f;

            // Worn hand-painted chalk court lines (#ebe5d4)
            DrawRectOutline(buf, U(-7.62f) + 2f, V(nearBase) + 2f, U(7.62f) - 2f, V(farBase) - 2f, 3.2f, 235, 229, 212, 0.80f);
            DrawLine(buf, U(-7.62f), V(midZ), U(7.62f), V(midZ), 3.0f, 235, 229, 212, 0.76f);
            DrawArcWorld(buf, 0f, midZ, 1.8f, 0f, Mathf.PI * 2f, 64, 3.0f, 235, 229, 212, 0.76f, false);
            DrawRectOutline(buf, U(-2.45f), V(nearBase), U(2.45f), V(nearFT), 3.0f, 235, 229, 212, 0.80f);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, 0f, Mathf.PI, 48, 3.0f, 235, 229, 212, 0.80f, false);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, Mathf.PI, Mathf.PI * 2f, 48, 2.8f, 235, 229, 212, 0.62f, true);
            DrawArcWorld(buf, 0f, hoopZ, 1.22f, 0f, Mathf.PI, 36, 2.8f, 235, 229, 212, 0.76f, false);

            const float arcR = 7.24f, sideX = 6.71f;
            float zJoin = hoopZ + Mathf.Sqrt(arcR * arcR - sideX * sideX);
            DrawLine(buf, U(-sideX), V(nearBase), U(-sideX), V(zJoin), 3.2f, 235, 229, 212, 0.80f);
            DrawLine(buf, U(sideX), V(nearBase), U(sideX), V(zJoin), 3.2f, 235, 229, 212, 0.80f);
            DrawArcWorld(buf, 0f, hoopZ, arcR, Mathf.Atan2(zJoin - hoopZ, sideX), Mathf.Atan2(zJoin - hoopZ, -sideX), 84, 3.2f, 235, 229, 212, 0.80f, false);

            for (int i = 0; i < 20000; i++)
            {
                int px = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexW), 0, TexW - 1);
                int py = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexH), 0, TexH - 1);
                bool light = rng.Next() > 0.5f;
                BlendPixel(buf, px, py, light ? (byte)176 : (byte)58, light ? (byte)154 : (byte)46, light ? (byte)124 : (byte)34, 0.08f);
            }

            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Exact 1:1 port of src/rendering/meadow-court.js flowerCourt (Tianshan Alpine Meadow):
        /// Lush alpine meadow turf (#5a7838) with natural grass mottling, worn dirt paths,
        /// and soft chalk court markings (#d8dcc8) painted directly onto the grass.
        /// </summary>
        public static Texture2D GenerateFlowerCourtTexture()
        {
            var buf = new Color32[TexW * TexH];
            var rng = new WoodRng(0x3a91e74bu);

            var fieldCol = new Color32(90, 120, 56, 255); // #5a7838
            for (int i = 0; i < buf.Length; i++) buf[i] = fieldCol;

            float pxPerMeterX = TexW / TrainingGymConfig.CourtWidth;
            float nearBase = TrainingGymConfig.NearBaselineZ;
            float farBase = TrainingGymConfig.FarBaselineZ;
            float midZ = TrainingGymConfig.CourtCenterZ;
            float hoopZ = TrainingGymConfig.HoopCenter.z;
            float nearFT = nearBase + 5.79f;

            // Organic meadow grass & sunlit clover mottling
            for (int i = 0; i < 95; i++)
            {
                float cx = rng.Next() * TexW;
                float cy = rng.Next() * TexH;
                float rad = (1.1f + rng.Next() * 3.4f) * pxPerMeterX;
                bool light = rng.Next() < 0.55f;
                BlendRadial(buf, cx, cy, rad, light ? (byte)118 : (byte)64, light ? (byte)148 : (byte)92, light ? (byte)70 : (byte)42, 0.11f + rng.Next() * 0.08f);
            }

            // Soft worn chalk lines on meadow grass (#d8dcc8)
            DrawRectOutline(buf, U(-7.62f) + 2f, V(nearBase) + 2f, U(7.62f) - 2f, V(farBase) - 2f, 3.4f, 216, 220, 200, 0.72f);
            DrawLine(buf, U(-7.62f), V(midZ), U(7.62f), V(midZ), 3.0f, 216, 220, 200, 0.68f);
            DrawArcWorld(buf, 0f, midZ, 1.8f, 0f, Mathf.PI * 2f, 64, 3.0f, 216, 220, 200, 0.68f, false);
            DrawRectOutline(buf, U(-2.45f), V(nearBase), U(2.45f), V(nearFT), 3.0f, 216, 220, 200, 0.72f);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, 0f, Mathf.PI, 48, 3.0f, 216, 220, 200, 0.72f, false);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, Mathf.PI, Mathf.PI * 2f, 48, 2.8f, 216, 220, 200, 0.56f, true);
            DrawArcWorld(buf, 0f, hoopZ, 1.22f, 0f, Mathf.PI, 36, 2.8f, 216, 220, 200, 0.70f, false);

            const float arcR = 7.24f, sideX = 6.71f;
            float zJoin = hoopZ + Mathf.Sqrt(arcR * arcR - sideX * sideX);
            DrawLine(buf, U(-sideX), V(nearBase), U(-sideX), V(zJoin), 3.4f, 216, 220, 200, 0.74f);
            DrawLine(buf, U(sideX), V(nearBase), U(sideX), V(zJoin), 3.4f, 216, 220, 200, 0.74f);
            DrawArcWorld(buf, 0f, hoopZ, arcR, Mathf.Atan2(zJoin - hoopZ, sideX), Mathf.Atan2(zJoin - hoopZ, -sideX), 84, 3.4f, 216, 220, 200, 0.74f, false);

            // Grass blade texture grain
            for (int i = 0; i < 32000; i++)
            {
                int px = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexW), 0, TexW - 1);
                int py = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexH), 0, TexH - 1);
                bool light = rng.Next() > 0.48f;
                BlendPixel(buf, px, py, light ? (byte)138 : (byte)48, light ? (byte)166 : (byte)74, light ? (byte)80 : (byte)32, 0.12f);
            }

            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Exact 1:1 port of src/rendering/world-places.js outdoorSunny (Vice City Street):
        /// Dark charcoal-navy asphalt (#252938), hot Vice magenta-pink key (#d43b73),
        /// warm crisp lines (#f7efdc), speckled urban streetball wear.
        /// </summary>
        public static Texture2D GenerateViceStreetCourtTexture()
        {
            var buf = new Color32[TexW * TexH];
            var rng = new WoodRng(0x88ff2e73u);

            var fieldCol = new Color32(37, 41, 56, 255); // #252938
            for (int i = 0; i < buf.Length; i++) buf[i] = fieldCol;

            float pxPerMeterX = TexW / TrainingGymConfig.CourtWidth;
            float nearBase = TrainingGymConfig.NearBaselineZ;
            float farBase = TrainingGymConfig.FarBaselineZ;
            float midZ = TrainingGymConfig.CourtCenterZ;
            float hoopZ = TrainingGymConfig.HoopCenter.z;
            float nearFT = nearBase + 5.79f;

            // Hot Vice magenta-pink key (#d43b73)
            BlendRect(buf, Mathf.RoundToInt(U(-2.45f)), Mathf.RoundToInt(V(nearBase)),
                Mathf.RoundToInt(U(2.45f)), Mathf.RoundToInt(V(nearFT)), 212, 59, 115, 0.96f);

            // Urban asphalt aggregate mottling
            for (int i = 0; i < 65; i++)
            {
                float cx = rng.Next() * TexW;
                float cy = rng.Next() * TexH;
                float rad = (0.9f + rng.Next() * 2.6f) * pxPerMeterX;
                bool light = rng.Next() < 0.55f;
                BlendRadial(buf, cx, cy, rad, light ? (byte)64 : (byte)22, light ? (byte)70 : (byte)25, light ? (byte)86 : (byte)36, 0.08f + rng.Next() * 0.07f);
            }

            // Crisp warm-white Vice lines (#f7efdc)
            DrawRectOutline(buf, U(-7.62f) + 2f, V(nearBase) + 2f, U(7.62f) - 2f, V(farBase) - 2f, 3.2f, 247, 239, 220, 0.94f);
            DrawLine(buf, U(-7.62f), V(midZ), U(7.62f), V(midZ), 3.0f, 247, 239, 220, 0.90f);
            DrawArcWorld(buf, 0f, midZ, 1.8f, 0f, Mathf.PI * 2f, 64, 3.0f, 247, 239, 220, 0.90f, false);
            DrawRectOutline(buf, U(-2.45f), V(nearBase), U(2.45f), V(nearFT), 3.0f, 247, 239, 220, 0.94f);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, 0f, Mathf.PI, 48, 3.0f, 247, 239, 220, 0.94f, false);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, Mathf.PI, Mathf.PI * 2f, 48, 2.8f, 247, 239, 220, 0.74f, true);
            DrawArcWorld(buf, 0f, hoopZ, 1.22f, 0f, Mathf.PI, 36, 2.8f, 247, 239, 220, 0.90f, false);

            const float arcR = 7.24f, sideX = 6.71f;
            float zJoin = hoopZ + Mathf.Sqrt(arcR * arcR - sideX * sideX);
            DrawLine(buf, U(-sideX), V(nearBase), U(-sideX), V(zJoin), 3.2f, 247, 239, 220, 0.94f);
            DrawLine(buf, U(sideX), V(nearBase), U(sideX), V(zJoin), 3.2f, 247, 239, 220, 0.94f);
            DrawArcWorld(buf, 0f, hoopZ, arcR, Mathf.Atan2(zJoin - hoopZ, sideX), Mathf.Atan2(zJoin - hoopZ, -sideX), 84, 3.2f, 247, 239, 220, 0.94f, false);

            // Fine white-speckle streetball asphalt texture (matching web_outdoorsunny.png!)
            for (int i = 0; i < 24000; i++)
            {
                int px = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexW), 0, TexW - 1);
                int py = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexH), 0, TexH - 1);
                bool light = rng.Next() > 0.50f;
                BlendPixel(buf, px, py, light ? (byte)130 : (byte)16, light ? (byte)138 : (byte)18, light ? (byte)154 : (byte)28, 0.11f);
            }

            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Exact 1:1 port of src/rendering/world-wonders.js spanishQuarter court:
        /// Terracotta red-clay field (#ad6248), deeper clay key (#944c39), warm cream lines (#e9d9af),
        /// organic terracotta dust mottling & sunlit mineral grain.
        /// </summary>
        public static Texture2D GenerateSpanishQuarterCourtTexture()
        {
            var buf = new Color32[TexW * TexH];
            var rng = new WoodRng(0xd4619b37u);

            var fieldCol = new Color32(173, 98, 72, 255); // #ad6248
            for (int i = 0; i < buf.Length; i++) buf[i] = fieldCol;

            float pxPerMeterX = TexW / TrainingGymConfig.CourtWidth;
            float nearBase = TrainingGymConfig.NearBaselineZ;
            float farBase = TrainingGymConfig.FarBaselineZ;
            float midZ = TrainingGymConfig.CourtCenterZ;
            float hoopZ = TrainingGymConfig.HoopCenter.z;
            float nearFT = nearBase + 5.79f;

            // Deeper burnt-terracotta key (#944c39)
            BlendRect(buf, Mathf.RoundToInt(U(-2.45f)), Mathf.RoundToInt(V(nearBase)),
                Mathf.RoundToInt(U(2.45f)), Mathf.RoundToInt(V(nearFT)), 148, 76, 57, 0.96f);

            // Organic clay dust & sunlit ochre mottling
            for (int i = 0; i < 70; i++)
            {
                float cx = rng.Next() * TexW;
                float cy = rng.Next() * TexH;
                float rad = (1.1f + rng.Next() * 3.0f) * pxPerMeterX;
                bool light = rng.Next() < 0.55f;
                BlendRadial(buf, cx, cy, rad, light ? (byte)202 : (byte)132, light ? (byte)138 : (byte)68, light ? (byte)106 : (byte)50, 0.08f + rng.Next() * 0.07f);
            }

            // Warm Andalusian cream court lines (#e9d9af)
            DrawRectOutline(buf, U(-7.62f) + 2f, V(nearBase) + 2f, U(7.62f) - 2f, V(farBase) - 2f, 3.2f, 233, 217, 175, 0.92f);
            DrawLine(buf, U(-7.62f), V(midZ), U(7.62f), V(midZ), 3.0f, 233, 217, 175, 0.88f);
            DrawArcWorld(buf, 0f, midZ, 1.8f, 0f, Mathf.PI * 2f, 64, 3.0f, 233, 217, 175, 0.88f, false);
            DrawRectOutline(buf, U(-2.45f), V(nearBase), U(2.45f), V(nearFT), 3.0f, 233, 217, 175, 0.92f);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, 0f, Mathf.PI, 48, 3.0f, 233, 217, 175, 0.92f, false);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, Mathf.PI, Mathf.PI * 2f, 48, 2.8f, 233, 217, 175, 0.72f, true);
            DrawArcWorld(buf, 0f, hoopZ, 1.22f, 0f, Mathf.PI, 36, 2.8f, 233, 217, 175, 0.88f, false);

            const float arcR = 7.24f, sideX = 6.71f;
            float zJoin = hoopZ + Mathf.Sqrt(arcR * arcR - sideX * sideX);
            DrawLine(buf, U(-sideX), V(nearBase), U(-sideX), V(zJoin), 3.2f, 233, 217, 175, 0.92f);
            DrawLine(buf, U(sideX), V(nearBase), U(sideX), V(zJoin), 3.2f, 233, 217, 175, 0.92f);
            DrawArcWorld(buf, 0f, hoopZ, arcR, Mathf.Atan2(zJoin - hoopZ, sideX), Mathf.Atan2(zJoin - hoopZ, -sideX), 84, 3.2f, 233, 217, 175, 0.92f, false);

            for (int i = 0; i < 24000; i++)
            {
                int px = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexW), 0, TexW - 1);
                int py = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexH), 0, TexH - 1);
                bool light = rng.Next() > 0.50f;
                BlendPixel(buf, px, py, light ? (byte)216 : (byte)112, light ? (byte)158 : (byte)54, light ? (byte)124 : (byte)38, 0.08f);
            }

            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Exact 1:1 port of src/rendering/world-wonders.js arcticSnow court:
        /// Swept dark arctic slate (#35464f), deeper slate key (#2a3945), crisp frost-white lines (#dddeda),
        /// subtle frost powder mottling along court borders.
        /// </summary>
        public static Texture2D GenerateArcticSnowCourtTexture()
        {
            var buf = new Color32[TexW * TexH];
            var rng = new WoodRng(0x1f88c4a1u);

            var fieldCol = new Color32(53, 70, 79, 255); // #35464f
            for (int i = 0; i < buf.Length; i++) buf[i] = fieldCol;

            float pxPerMeterX = TexW / TrainingGymConfig.CourtWidth;
            float nearBase = TrainingGymConfig.NearBaselineZ;
            float farBase = TrainingGymConfig.FarBaselineZ;
            float midZ = TrainingGymConfig.CourtCenterZ;
            float hoopZ = TrainingGymConfig.HoopCenter.z;
            float nearFT = nearBase + 5.79f;

            // Deeper cold slate key (#2a3945)
            BlendRect(buf, Mathf.RoundToInt(U(-2.45f)), Mathf.RoundToInt(V(nearBase)),
                Mathf.RoundToInt(U(2.45f)), Mathf.RoundToInt(V(nearFT)), 42, 57, 69, 0.96f);

            // Subtle frost & swept snow wisps
            for (int i = 0; i < 60; i++)
            {
                float cx = rng.Next() * TexW;
                float cy = rng.Next() * TexH;
                float rad = (1.0f + rng.Next() * 2.8f) * pxPerMeterX;
                bool frost = rng.Next() < 0.60f;
                BlendRadial(buf, cx, cy, rad, frost ? (byte)165 : (byte)32, frost ? (byte)184 : (byte)44, frost ? (byte)194 : (byte)54, 0.06f + rng.Next() * 0.07f);
            }

            // Crisp frost-white court markings (#dddeda)
            DrawRectOutline(buf, U(-7.62f) + 2f, V(nearBase) + 2f, U(7.62f) - 2f, V(farBase) - 2f, 3.2f, 221, 222, 218, 0.94f);
            DrawLine(buf, U(-7.62f), V(midZ), U(7.62f), V(midZ), 3.0f, 221, 222, 218, 0.90f);
            DrawArcWorld(buf, 0f, midZ, 1.8f, 0f, Mathf.PI * 2f, 64, 3.0f, 221, 222, 218, 0.90f, false);
            DrawRectOutline(buf, U(-2.45f), V(nearBase), U(2.45f), V(nearFT), 3.0f, 221, 222, 218, 0.94f);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, 0f, Mathf.PI, 48, 3.0f, 221, 222, 218, 0.94f, false);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, Mathf.PI, Mathf.PI * 2f, 48, 2.8f, 221, 222, 218, 0.74f, true);
            DrawArcWorld(buf, 0f, hoopZ, 1.22f, 0f, Mathf.PI, 36, 2.8f, 221, 222, 218, 0.90f, false);

            const float arcR = 7.24f, sideX = 6.71f;
            float zJoin = hoopZ + Mathf.Sqrt(arcR * arcR - sideX * sideX);
            DrawLine(buf, U(-sideX), V(nearBase), U(-sideX), V(zJoin), 3.2f, 221, 222, 218, 0.94f);
            DrawLine(buf, U(sideX), V(nearBase), U(sideX), V(zJoin), 3.2f, 221, 222, 218, 0.94f);
            DrawArcWorld(buf, 0f, hoopZ, arcR, Mathf.Atan2(zJoin - hoopZ, sideX), Mathf.Atan2(zJoin - hoopZ, -sideX), 84, 3.2f, 221, 222, 218, 0.94f, false);

            for (int i = 0; i < 20000; i++)
            {
                int px = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexW), 0, TexW - 1);
                int py = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexH), 0, TexH - 1);
                bool light = rng.Next() > 0.45f;
                BlendPixel(buf, px, py, light ? (byte)188 : (byte)28, light ? (byte)204 : (byte)38, light ? (byte)214 : (byte)46, 0.08f);
            }

            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Exact 1:1 port of src/rendering/world-places.js rainyCourt (Kyoto Rain Alley):
        /// Wet teal-slate court (#35565b), deeper slate key (#263f48), soft cream-beige lines (#bcb99e),
        /// subtle dark rain-puddle mottling & damp asphalt grain.
        /// </summary>
        public static Texture2D GenerateRainyCourtTexture()
        {
            var buf = new Color32[TexW * TexH];
            var rng = new WoodRng(0x5573a19du);

            var fieldCol = new Color32(53, 86, 91, 255); // #35565b
            for (int i = 0; i < buf.Length; i++) buf[i] = fieldCol;

            float pxPerMeterX = TexW / TrainingGymConfig.CourtWidth;
            float nearBase = TrainingGymConfig.NearBaselineZ;
            float farBase = TrainingGymConfig.FarBaselineZ;
            float midZ = TrainingGymConfig.CourtCenterZ;
            float hoopZ = TrainingGymConfig.HoopCenter.z;
            float nearFT = nearBase + 5.79f;

            // Deeper rain-soaked slate key (#263f48)
            BlendRect(buf, Mathf.RoundToInt(U(-2.45f)), Mathf.RoundToInt(V(nearBase)),
                Mathf.RoundToInt(U(2.45f)), Mathf.RoundToInt(V(nearFT)), 38, 63, 72, 0.96f);

            // Rain puddles & damp mottling
            for (int i = 0; i < 65; i++)
            {
                float cx = rng.Next() * TexW;
                float cy = rng.Next() * TexH;
                float rad = (1.1f + rng.Next() * 3.0f) * pxPerMeterX;
                bool dark = rng.Next() < 0.65f;
                BlendRadial(buf, cx, cy, rad, dark ? (byte)28 : (byte)96, dark ? (byte)46 : (byte)116, dark ? (byte)50 : (byte)120, 0.09f + rng.Next() * 0.08f);
            }

            // Soft muted cream-beige court markings (#bcb99e)
            DrawRectOutline(buf, U(-7.62f) + 2f, V(nearBase) + 2f, U(7.62f) - 2f, V(farBase) - 2f, 3.2f, 188, 185, 158, 0.90f);
            DrawLine(buf, U(-7.62f), V(midZ), U(7.62f), V(midZ), 3.0f, 188, 185, 158, 0.86f);
            DrawArcWorld(buf, 0f, midZ, 1.8f, 0f, Mathf.PI * 2f, 64, 3.0f, 188, 185, 158, 0.86f, false);
            DrawRectOutline(buf, U(-2.45f), V(nearBase), U(2.45f), V(nearFT), 3.0f, 188, 185, 158, 0.90f);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, 0f, Mathf.PI, 48, 3.0f, 188, 185, 158, 0.90f, false);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, Mathf.PI, Mathf.PI * 2f, 48, 2.8f, 188, 185, 158, 0.72f, true);
            DrawArcWorld(buf, 0f, hoopZ, 1.22f, 0f, Mathf.PI, 36, 2.8f, 188, 185, 158, 0.86f, false);

            const float arcR = 7.24f, sideX = 6.71f;
            float zJoin = hoopZ + Mathf.Sqrt(arcR * arcR - sideX * sideX);
            DrawLine(buf, U(-sideX), V(nearBase), U(-sideX), V(zJoin), 3.2f, 188, 185, 158, 0.90f);
            DrawLine(buf, U(sideX), V(nearBase), U(sideX), V(zJoin), 3.2f, 188, 185, 158, 0.90f);
            DrawArcWorld(buf, 0f, hoopZ, arcR, Mathf.Atan2(zJoin - hoopZ, sideX), Mathf.Atan2(zJoin - hoopZ, -sideX), 84, 3.2f, 188, 185, 158, 0.90f, false);

            for (int i = 0; i < 24000; i++)
            {
                int px = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexW), 0, TexW - 1);
                int py = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexH), 0, TexH - 1);
                bool light = rng.Next() > 0.52f;
                BlendPixel(buf, px, py, light ? (byte)130 : (byte)22, light ? (byte)146 : (byte)32, light ? (byte)150 : (byte)36, 0.08f);
            }

            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Exact 1:1 port of src/rendering/world-places.js beachSunset court:
        /// Vice Beach teal-slate field (#294152), hot flamingo-coral key (#db5478),
        /// Caribbean turquoise FT circle (#38929c), warm cream lines (#faf0dc) + asphalt grain.
        /// </summary>
        public static Texture2D GenerateBeachSunsetCourtTexture()
        {
            var buf = new Color32[TexW * TexH];
            var rng = new WoodRng(0x9a42f1b3u);

            var fieldCol = new Color32(41, 65, 82, 255); // #294152
            for (int i = 0; i < buf.Length; i++) buf[i] = fieldCol;

            float pxPerMeterX = TexW / TrainingGymConfig.CourtWidth;
            float pxPerMeterZ = TexH / TrainingGymConfig.CourtLength;
            float nearBase = TrainingGymConfig.NearBaselineZ;
            float farBase = TrainingGymConfig.FarBaselineZ;
            float midZ = TrainingGymConfig.CourtCenterZ;
            float hoopZ = TrainingGymConfig.HoopCenter.z;
            float farHoopZ = 17.49f;
            float nearFT = nearBase + 5.79f;
            float farFT = farBase - 5.79f;

            // Flamingo coral-pink key (#db5478) & turquoise free-throw circle (#38929c)
            FillEllipse(buf, U(0f), V(nearFT), 1.8f * pxPerMeterX, 1.8f * pxPerMeterZ, 56, 146, 156, 0.92f);
            BlendRect(buf, Mathf.RoundToInt(U(-2.45f)), Mathf.RoundToInt(V(nearBase)),
                Mathf.RoundToInt(U(2.45f)), Mathf.RoundToInt(V(nearFT)), 219, 84, 120, 0.96f);
            BlendRect(buf, Mathf.RoundToInt(U(-2.45f)), Mathf.RoundToInt(V(farFT)),
                Mathf.RoundToInt(U(2.45f)), Mathf.RoundToInt(V(farBase)), 219, 84, 120, 0.72f);

            // Subtle coastal sand/salt mottling
            for (int i = 0; i < 60; i++)
            {
                float cx = rng.Next() * TexW;
                float cy = rng.Next() * TexH;
                float rad = (1.2f + rng.Next() * 3.4f) * pxPerMeterX;
                BlendRadial(buf, cx, cy, rad, 107, 109, 99, 0.06f + rng.Next() * 0.08f);
            }

            // Warm cream-white lines (#faf0dc)
            DrawRectOutline(buf, U(-7.62f) + 2f, V(nearBase) + 2f, U(7.62f) - 2f, V(farBase) - 2f, 3.2f, 250, 240, 220, 0.95f);
            DrawLine(buf, U(-7.62f), V(midZ), U(7.62f), V(midZ), 3.0f, 250, 240, 220, 0.88f);
            DrawArcWorld(buf, 0f, midZ, 1.8f, 0f, Mathf.PI * 2f, 64, 3.0f, 250, 240, 220, 0.88f, false);
            DrawRectOutline(buf, U(-2.45f), V(nearBase), U(2.45f), V(nearFT), 3.0f, 250, 240, 220, 0.95f);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, 0f, Mathf.PI, 48, 3.0f, 250, 240, 220, 0.95f, false);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, Mathf.PI, Mathf.PI * 2f, 48, 2.8f, 250, 240, 220, 0.82f, true);

            float[] hashDz = { 2.13f, 2.44f, 3.35f, 4.27f };
            for (int side = -1; side <= 1; side += 2)
            {
                float lx = side * 2.45f;
                for (int h = 0; h < hashDz.Length; h++)
                    DrawLine(buf, U(lx), V(nearBase + hashDz[h]), U(lx + side * 0.25f), V(nearBase + hashDz[h]), 2.8f, 250, 240, 220, 0.90f);
            }
            DrawArcWorld(buf, 0f, hoopZ, 1.22f, 0f, Mathf.PI, 36, 2.6f, 250, 240, 220, 0.88f, false);

            const float arcR = 7.24f, sideX = 6.71f;
            float zJoin = hoopZ + Mathf.Sqrt(arcR * arcR - sideX * sideX);
            DrawLine(buf, U(-sideX), V(nearBase), U(-sideX), V(zJoin), 3.2f, 250, 240, 220, 0.95f);
            DrawLine(buf, U(sideX), V(nearBase), U(sideX), V(zJoin), 3.2f, 250, 240, 220, 0.95f);
            DrawArcWorld(buf, 0f, hoopZ, arcR, Mathf.Atan2(zJoin - hoopZ, sideX), Mathf.Atan2(zJoin - hoopZ, -sideX), 84, 3.2f, 250, 240, 220, 0.95f, false);

            // Fine beach asphalt grain
            for (int i = 0; i < 24000; i++)
            {
                int px = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexW), 0, TexW - 1);
                int py = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexH), 0, TexH - 1);
                bool light = rng.Next() > 0.5f;
                BlendPixel(buf, px, py, light ? (byte)255 : (byte)24, light ? (byte)235 : (byte)28, light ? (byte)205 : (byte)32, 0.08f);
            }

            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Exact 1:1 port of src/rendering/world-places.js shonanCoast court:
        /// Sea-sage concrete field (#6d8686), deeper slate-teal key (#5b7676), soft off-white lines (#eef0e8),
        /// and fine coastal schoolyard concrete aggregate grain.
        /// </summary>
        public static Texture2D GenerateShonanCoastCourtTexture()
        {
            var buf = new Color32[TexW * TexH];
            var rng = new WoodRng(0x63d1a82fu);

            // Base sea-sage concrete (#6d8686)
            var fieldCol = new Color32(109, 134, 134, 255);
            for (int i = 0; i < buf.Length; i++) buf[i] = fieldCol;

            float pxPerMeterX = TexW / TrainingGymConfig.CourtWidth;
            float nearBase = TrainingGymConfig.NearBaselineZ;
            float farBase = TrainingGymConfig.FarBaselineZ;
            float midZ = TrainingGymConfig.CourtCenterZ;
            float hoopZ = TrainingGymConfig.HoopCenter.z;
            float farHoopZ = 17.49f;
            float nearFT = nearBase + 5.79f;
            float farFT = farBase - 5.79f;

            // Deeper slate-teal painted key (#5b7676)
            BlendRect(buf, Mathf.RoundToInt(U(-2.45f)), Mathf.RoundToInt(V(nearBase)),
                Mathf.RoundToInt(U(2.45f)), Mathf.RoundToInt(V(nearFT)), 91, 118, 118, 0.92f);
            BlendRect(buf, Mathf.RoundToInt(U(-2.45f)), Mathf.RoundToInt(V(farFT)),
                Mathf.RoundToInt(U(2.45f)), Mathf.RoundToInt(V(farBase)), 91, 118, 118, 0.72f);

            // Soft coastal concrete mottling & high-traffic sneaker wear
            for (int i = 0; i < 48; i++)
            {
                float cx = rng.Next() * TexW;
                float cy = rng.Next() * TexH;
                float rad = (1.6f + rng.Next() * 4.0f) * pxPerMeterX;
                bool light = rng.Next() < 0.5f;
                BlendRadial(buf, cx, cy, rad, light ? (byte)154 : (byte)76, light ? (byte)166 : (byte)92, light ? (byte)160 : (byte)92, 0.07f + rng.Next() * 0.06f);
            }
            BlendRadial(buf, U(0f), V(nearBase + 2.2f), 2.5f * pxPerMeterX, 74, 92, 92, 0.16f);
            BlendRadial(buf, U(0f), V(nearFT), 2.0f * pxPerMeterX, 74, 92, 92, 0.14f);

            // Crisp off-white schoolyard lines (#eef0e8)
            DrawRectOutline(buf, U(-7.62f) + 2f, V(nearBase) + 2f, U(7.62f) - 2f, V(farBase) - 2f, 3.4f, 238, 240, 232, 0.94f);
            DrawLine(buf, U(-7.62f), V(midZ), U(7.62f), V(midZ), 3.2f, 238, 240, 232, 0.88f);
            DrawArcWorld(buf, 0f, midZ, 1.8f, 0f, Mathf.PI * 2f, 64, 3.2f, 238, 240, 232, 0.88f, false);
            DrawRectOutline(buf, U(-2.45f), V(nearBase), U(2.45f), V(nearFT), 3.2f, 238, 240, 232, 0.94f);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, 0f, Mathf.PI, 48, 3.2f, 238, 240, 232, 0.94f, false);
            DrawArcWorld(buf, 0f, nearFT, 1.8f, Mathf.PI, Mathf.PI * 2f, 48, 3.0f, 238, 240, 232, 0.82f, true);

            float[] hashDz = { 2.13f, 2.44f, 3.35f, 4.27f };
            for (int side = -1; side <= 1; side += 2)
            {
                float lx = side * 2.45f;
                for (int h = 0; h < hashDz.Length; h++)
                    DrawLine(buf, U(lx), V(nearBase + hashDz[h]), U(lx + side * 0.25f), V(nearBase + hashDz[h]), 3.0f, 238, 240, 232, 0.90f);
            }
            DrawArcWorld(buf, 0f, hoopZ, 1.22f, 0f, Mathf.PI, 36, 2.8f, 238, 240, 232, 0.88f, false);

            const float arcR = 7.24f, sideX = 6.71f;
            float zJoin = hoopZ + Mathf.Sqrt(arcR * arcR - sideX * sideX);
            DrawLine(buf, U(-sideX), V(nearBase), U(-sideX), V(zJoin), 3.4f, 238, 240, 232, 0.94f);
            DrawLine(buf, U(sideX), V(nearBase), U(sideX), V(zJoin), 3.4f, 238, 240, 232, 0.94f);
            DrawArcWorld(buf, 0f, hoopZ, arcR, Mathf.Atan2(zJoin - hoopZ, sideX), Mathf.Atan2(zJoin - hoopZ, -sideX), 84, 3.4f, 238, 240, 232, 0.94f, false);

            // Far halfcourt lines
            DrawRectOutline(buf, U(-2.45f), V(farFT), U(2.45f), V(farBase), 2.8f, 226, 228, 222, 0.65f);
            DrawArcWorld(buf, 0f, farFT, 1.8f, 0f, Mathf.PI * 2f, 48, 2.8f, 226, 228, 222, 0.65f, false);
            float farJoin = farHoopZ - Mathf.Sqrt(arcR * arcR - sideX * sideX);
            DrawLine(buf, U(-sideX), V(farBase), U(-sideX), V(farJoin), 2.8f, 226, 228, 222, 0.65f);
            DrawLine(buf, U(sideX), V(farBase), U(sideX), V(farJoin), 2.8f, 226, 228, 222, 0.65f);
            DrawArcWorld(buf, 0f, farHoopZ, arcR, Mathf.Atan2(farJoin - farHoopZ, -sideX), Mathf.Atan2(farJoin - farHoopZ, sideX), 64, 2.8f, 226, 228, 222, 0.65f, false);

            // Fine concrete grain over stripes
            for (int i = 0; i < 26000; i++)
            {
                int px = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexW), 0, TexW - 1);
                int py = Mathf.Clamp(Mathf.FloorToInt(rng.Next() * TexH), 0, TexH - 1);
                bool light = rng.Next() > 0.5f;
                BlendPixel(buf, px, py, light ? (byte)255 : (byte)28, light ? (byte)240 : (byte)32, light ? (byte)209 : (byte)29, 0.08f);
            }

            var tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Diamond chain-link wire mesh texture (world-places.js lines 1739-1743).
        /// </summary>
        public static Texture2D GenerateChainLinkFenceTexture()
        {
            const int s = 64;
            var buf = new Color32[s * s];
            var clear = new Color32(0, 0, 0, 0);
            var wire = new Color32(214, 220, 214, 215);
            for (int i = 0; i < buf.Length; i++) buf[i] = clear;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    int d1 = ((x - y) % 16 + 16) % 16;
                    int d2 = ((x + y) % 16 + 16) % 16;
                    if (d1 <= 1 || d2 <= 1) buf[y * s + x] = wire;
                }
            }
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Organic California coastal grass grain texture for VertexColorTerrain berm &amp; hills.
        /// </summary>
        public static Texture2D GenerateCoastalGrassTexture()
        {
            const int s = 256;
            var buf = new Color32[s * s];
            var rng = new WoodRng(0x419a22b7u);
            for (int i = 0; i < buf.Length; i++)
            {
                float v = 0.80f + rng.Next() * 0.20f;
                byte c = (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
                buf[i] = new Color32(c, c, (byte)(c * 0.94f), 255);
            }
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
                wrapMode = TextureWrapMode.Repeat
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Exact 1:1 port of src/rendering/court.js lines 201-239:
        /// Championship Amber-Gold (#e09a1e) baseline apron strip with royal purple border &amp; "LAKERS · SHOWTIME".
        /// </summary>
        public static Texture2D GenerateIndoorGoldApronTexture(string inscription)
        {
            const int w = 1024, h = 128;
            var buf = new Color32[w * h];
            var gold = new Color32(224, 154, 30, 255);    // #e09a1e
            var purple = new Color32(44, 20, 77, 235);    // rgba(44,20,77,0.92)
            for (int y = 0; y < h; y++)
            {
                bool border = y < 5 || y >= h - 5;
                for (int x = 0; x < w; x++)
                {
                    float dx = (x - w * 0.5f) / (w * 0.5f);
                    float boost = Mathf.Clamp01(1f - dx * dx) * 0.14f;
                    Color32 c = border ? purple : new Color32(
                        (byte)Mathf.Min(255, Mathf.RoundToInt(gold.r + 31 * boost)),
                        (byte)Mathf.Min(255, Mathf.RoundToInt(gold.g + 74 * boost)),
                        (byte)Mathf.Min(255, Mathf.RoundToInt(gold.b + 108 * boost)),
                        255);
                    buf[y * w + x] = c;
                }
            }
            DrawBitmapStringCentered(buf, w, h, w / 2, h / 2, inscription.ToUpperInvariant(), 6, purple, false);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Bilinear,
                anisoLevel = 8,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        private static void DrawCenterAibaLogo(Color32[] buf, float midZ, float pxPerMeterX, float pxPerMeterZ)
        {
            float cx = U(0f), cy = V(midZ);
            float rx = 2.24f * pxPerMeterX, ry = 2.24f * pxPerMeterZ;
            // Purple badge disc (#281048) + gold outer ring (#fdb927) + white inner ring
            FillEllipse(buf, cx, cy, rx, ry, 40, 16, 72, 0.96f);
            DrawArcWorld(buf, 0f, midZ, 2.12f, 0f, Mathf.PI * 2f, 72, 6.5f, 253, 185, 39, 0.98f, false);
            DrawArcWorld(buf, 0f, midZ, 1.96f, 0f, Mathf.PI * 2f, 72, 2.2f, 255, 255, 255, 0.78f, false);
            // 5 Lakers gold speed-wing stripes
            for (int si = -2; si <= 2; si++)
            {
                float sy = cy + si * 15f;
                float len = (1.42f - Mathf.Abs(si) * 0.18f) * pxPerMeterX;
                int x0 = Mathf.RoundToInt(cx - rx * 0.82f);
                BlendRect(buf, x0, Mathf.RoundToInt(sy - 3f), Mathf.RoundToInt(x0 + len), Mathf.RoundToInt(sy + 4f), 253, 185, 39, 0.92f);
            }
            // Central golden basketball (#f4ad22) + purple seams
            FillEllipse(buf, cx + 0.12f * pxPerMeterX, cy, 1.32f * pxPerMeterX, 1.32f * pxPerMeterZ, 244, 173, 34, 0.96f);
            DrawArcWorld(buf, 0.12f, midZ, 1.32f, 0f, Mathf.PI * 2f, 56, 4.5f, 40, 16, 72, 0.95f, false);
            DrawLine(buf, U(0.12f - 1.32f), cy, U(0.12f + 1.32f), cy, 4.0f, 40, 16, 72, 0.92f);
            DrawLine(buf, U(0.12f), V(midZ - 1.32f), U(0.12f), V(midZ + 1.32f), 4.0f, 40, 16, 72, 0.92f);
            // Bold "AIBA" wordmark with dark outline
            DrawBitmapStringCentered(buf, TexW, TexH, Mathf.RoundToInt(cx) + 2, Mathf.RoundToInt(cy) - 2, "AIBA", 9, new Color32(34, 11, 61, 255), true);
            DrawBitmapStringCentered(buf, TexW, TexH, Mathf.RoundToInt(cx), Mathf.RoundToInt(cy), "AIBA", 9, new Color32(253, 185, 39, 255), true);
        }

        private static void DrawSpotDecal(Color32[] buf, float wx, float wz, float rM,
            byte fr, byte fg, byte fb, float fa, byte lr, byte lg, byte lb, float la, float lw)
        {
            float pxPerMeterX = TexW / TrainingGymConfig.CourtWidth;
            float pxPerMeterZ = TexH / TrainingGymConfig.CourtLength;
            FillEllipse(buf, U(wx), V(wz), rM * pxPerMeterX, rM * pxPerMeterZ, fr, fg, fb, fa);
            DrawArcWorld(buf, wx, wz, rM, 0f, Mathf.PI * 2f, 36, lw, lr, lg, lb, la, false);
        }

        private static void FillEllipse(Color32[] buf, float cx, float cy, float rx, float ry, byte r, byte g, byte b, float a)
        {
            int x0 = Mathf.Clamp(Mathf.FloorToInt(cx - rx), 0, TexW - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(cx + rx), 0, TexW - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(cy - ry), 0, TexH - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt(cy + ry), 0, TexH - 1);
            float invRx = 1f / Mathf.Max(1f, rx);
            float invRy = 1f / Mathf.Max(1f, ry);
            for (int y = y0; y <= y1; y++)
            {
                float dy = (y - cy) * invRy;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = (x - cx) * invRx;
                    if (dx * dx + dy * dy <= 1f)
                        BlendPixel(buf, x, y, r, g, b, a);
                }
            }
        }

        /// <summary>
        /// Exact 1:1 port of src/rendering/environments.js lines 819-825:
        /// 1024x128 charcoal #222936 perimeter board with "aiBA CLASSIC" repeated 3x.
        /// </summary>
        public static Texture2D GenerateTheaterPerimeterBoardTexture()
        {
            const int w = 512, h = 64;
            var buf = new Color32[w * h];
            var bg = new Color32(34, 41, 54, 255); // #222936
            var trim = new Color32(48, 56, 72, 255);
            for (int y = 0; y < h; y++)
            {
                Color32 c = (y < 2 || y >= h - 2) ? trim : bg;
                for (int x = 0; x < w; x++) buf[y * w + x] = c;
            }
            var fg = new Color32(226, 232, 240, 215);
            for (int i = 0; i < 3; i++)
            {
                int cx = 85 + i * 170;
                DrawBitmapStringCentered(buf, w, h, cx, h / 2, "AIBA CLASSIC", 2, fg, true);
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Exact 1:1 port of src/rendering/environments.js lines 807-812:
        /// Crisp unlit floating retro lightbox texture (bg/fg exact web hex).
        /// </summary>
        public static Texture2D GenerateRetroLightboxTexture(string label, Color32 bg, Color32 fg)
        {
            const int w = 256, h = 64;
            var buf = new Color32[w * h];
            for (int i = 0; i < buf.Length; i++) buf[i] = bg;
            int scale = label.Length > 6 ? 4 : 5;
            DrawBitmapStringCentered(buf, w, h, w / 2, h / 2, label.ToUpperInvariant(), scale, fg, false);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(buf);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Soft radial glow texture for floating theater dust motes (environments.js lines 834-841).
        /// </summary>
        public static Texture2D GenerateDustMoteTexture()
        {
            const int s = 32;
            var buf = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - 15.5f) / 15f;
                    float dy = (y - 15.5f) / 15f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d >= 1f) { buf[y * s + x] = new Color32(0, 0, 0, 0); continue; }
                    float a = Mathf.Pow(1f - d, 2.2f);
                    byte r = (byte)Mathf.Lerp(255f, 180f, d);
                    byte g = (byte)Mathf.Lerp(244f, 205f, d);
                    byte b = (byte)Mathf.Lerp(222f, 235f, d);
                    buf[y * s + x] = new Color32(r, g, b, (byte)Mathf.Clamp(Mathf.RoundToInt(a * 220f), 0, 255));
                }
            }
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(buf);
            tex.Apply(false);
            return tex;
        }

        private static float U(float wx) => ((wx + TrainingGymConfig.HalfWidth) / TrainingGymConfig.CourtWidth) * TexW;
        private static float V(float wz) => ((wz - TrainingGymConfig.NearBaselineZ) / TrainingGymConfig.CourtLength) * TexH;

        private static void BlendPixel(Color32[] buf, int x, int y, byte r, byte g, byte b, float a)
        {
            if (x < 0 || x >= TexW || y < 0 || y >= TexH || a <= 0.001f) return;
            int idx = y * TexW + x;
            Color32 dst = buf[idx];
            float inv = 1f - a;
            buf[idx] = new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(dst.r * inv + r * a), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(dst.g * inv + g * a), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(dst.b * inv + b * a), 0, 255),
                255);
        }

        private static void BlendRect(Color32[] buf, int x0, int y0, int x1, int y1, byte r, byte g, byte b, float a)
        {
            int cx0 = Mathf.Clamp(Mathf.Min(x0, x1), 0, TexW);
            int cx1 = Mathf.Clamp(Mathf.Max(x0, x1), 0, TexW);
            int cy0 = Mathf.Clamp(Mathf.Min(y0, y1), 0, TexH);
            int cy1 = Mathf.Clamp(Mathf.Max(y0, y1), 0, TexH);
            float inv = 1f - a;
            float ra = r * a, ga = g * a, ba = b * a;
            for (int y = cy0; y < cy1; y++)
            {
                int row = y * TexW;
                for (int x = cx0; x < cx1; x++)
                {
                    Color32 dst = buf[row + x];
                    buf[row + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(dst.r * inv + ra), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(dst.g * inv + ga), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(dst.b * inv + ba), 0, 255),
                        255);
                }
            }
        }

        private static void BlendRadial(Color32[] buf, float cx, float cy, float rad, byte r, byte g, byte b, float maxA)
        {
            int x0 = Mathf.Clamp(Mathf.FloorToInt(cx - rad), 0, TexW - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(cx + rad), 0, TexW - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(cy - rad), 0, TexH - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt(cy + rad), 0, TexH - 1);
            float invRad = 1f / Mathf.Max(1f, rad);
            for (int y = y0; y <= y1; y++)
            {
                float dy = (y - cy) * invRad;
                int row = y * TexW;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = (x - cx) * invRad;
                    float d2 = dx * dx + dy * dy;
                    if (d2 >= 1f) continue;
                    float t = 1f - Mathf.Sqrt(d2);
                    float a = maxA * t * t;
                    Color32 dst = buf[row + x];
                    float inv = 1f - a;
                    buf[row + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(dst.r * inv + r * a), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(dst.g * inv + g * a), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(dst.b * inv + b * a), 0, 255),
                        255);
                }
            }
        }

        private static void DrawLine(Color32[] buf, float x0, float y0, float x1, float y1, float width, byte r, byte g, byte b, float alpha)
        {
            float dx = x1 - x0, dy = y1 - y0;
            float len = Mathf.Sqrt(dx * dx + dy * dy);
            int steps = Mathf.Max(1, Mathf.CeilToInt(len * 1.5f));
            float halfW = width * 0.5f;
            int rad = Mathf.CeilToInt(halfW);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float px = x0 + dx * t;
                float py = y0 + dy * t;
                int ix = Mathf.RoundToInt(px);
                int iy = Mathf.RoundToInt(py);
                for (int oy = -rad; oy <= rad; oy++)
                {
                    for (int ox = -rad; ox <= rad; ox++)
                    {
                        float d = Mathf.Sqrt(ox * ox + oy * oy);
                        if (d > halfW + 0.5f) continue;
                        float cov = Mathf.Clamp01(halfW + 0.5f - d);
                        BlendPixel(buf, ix + ox, iy + oy, r, g, b, alpha * cov);
                    }
                }
            }
        }

        private static void DrawRectOutline(Color32[] buf, float x0, float y0, float x1, float y1, float width, byte r, byte g, byte b, float alpha)
        {
            DrawLine(buf, x0, y0, x1, y0, width, r, g, b, alpha);
            DrawLine(buf, x1, y0, x1, y1, width, r, g, b, alpha);
            DrawLine(buf, x1, y1, x0, y1, width, r, g, b, alpha);
            DrawLine(buf, x0, y1, x0, y0, width, r, g, b, alpha);
        }

        private static void DrawArcWorld(Color32[] buf, float cxW, float czW, float radiusM, float startRad, float endRad, int segs, float width, byte r, byte g, byte b, float alpha, bool dashed)
        {
            for (int i = 0; i < segs; i++)
            {
                if (dashed && (i % 4 >= 2)) continue;
                float a0 = Mathf.Lerp(startRad, endRad, i / (float)segs);
                float a1 = Mathf.Lerp(startRad, endRad, (i + 1) / (float)segs);
                float x0 = U(cxW + Mathf.Cos(a0) * radiusM);
                float y0 = V(czW + Mathf.Sin(a0) * radiusM);
                float x1 = U(cxW + Mathf.Cos(a1) * radiusM);
                float y1 = V(czW + Mathf.Sin(a1) * radiusM);
                DrawLine(buf, x0, y0, x1, y1, width, r, g, b, alpha);
            }
        }

        private static void DrawBitmapStringCentered(Color32[] buf, int w, int h, int cx, int cy, string text, int scale, Color32 fg, bool italic)
        {
            int charAdvance = 6 * scale;
            int totalW = text.Length * charAdvance - scale;
            int startX = cx - totalW / 2;
            int startY = cy - (7 * scale) / 2;
            for (int i = 0; i < text.Length; i++)
            {
                byte[] glyph = GetGlyph5x7(text[i]);
                if (glyph == null) continue;
                int gx0 = startX + i * charAdvance;
                for (int row = 0; row < 7; row++)
                {
                    byte bits = glyph[row];
                    int slant = italic ? (6 - row) / 2 : 0;
                    for (int col = 0; col < 5; col++)
                    {
                        if ((bits & (1 << (4 - col))) == 0) continue;
                        int px0 = gx0 + col * scale + slant;
                        int py0 = startY + (6 - row) * scale;
                        for (int sy = 0; sy < scale; sy++)
                        {
                            for (int sx = 0; sx < scale; sx++)
                            {
                                int px = px0 + sx, py = py0 + sy;
                                if (px >= 0 && px < w && py >= 0 && py < h)
                                    buf[py * w + px] = fg;
                            }
                        }
                    }
                }
            }
        }

        private static byte[] GetGlyph5x7(char c) => c switch
        {
            'A' => new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
            'B' => new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E },
            'C' => new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E },
            'E' => new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F },
            'F' => new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10 },
            'H' => new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
            'I' => new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E },
            'K' => new byte[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 },
            'L' => new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F },
            'M' => new byte[] { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 },
            'N' => new byte[] { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 },
            'O' => new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
            'R' => new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 },
            'S' => new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E },
            'T' => new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 },
            'V' => new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 },
            'W' => new byte[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x1B, 0x11 },
            '0' => new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E },
            '9' => new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x11, 0x0E },
            _ => null
        };
    }
}
