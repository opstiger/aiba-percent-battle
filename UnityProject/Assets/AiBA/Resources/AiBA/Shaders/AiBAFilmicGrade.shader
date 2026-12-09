Shader "Hidden/AiBA/FilmicGrade"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _BlurTex ("Blur & Bloom Mask", 2D) = "black" {}
        _Exposure ("Exposure", Float) = 0.90
        _Contrast ("Contrast", Float) = 1.0764
        _Saturation ("Saturation", Float) = 0.9416
        _Lift ("Lift", Float) = 0.018
        _ShadowKeep ("Shadow Keep", Float) = 0.32
        _ToeEnd ("Toe End", Float) = 0.26
        _Warm ("Warm Tint", Vector) = (1.020, 1.003, 0.974, 0)
        _BloomThreshold ("Bloom Threshold", Float) = 0.84
        _BloomStrength ("Bloom Strength", Float) = 0.26
        _HighlightsOnly ("Highlights Only", Float) = 1.0
        _Vignette ("Vignette Strength", Float) = 0.30
        _VigInner ("Vignette Inner", Float) = 0.28
        _VigOuter ("Vignette Outer", Float) = 1.16
        _DofStrength ("DoF Strength", Float) = 0.36
        _DofNear ("DoF Near", Float) = 11.0
        _DofFar ("DoF Far", Float) = 32.0
        _AoStrength ("Micro-SSAO Strength", Float) = 0.40
        _ArenaGrade ("Arena LUT Mode", Float) = 0.0
        _MeadowGrade ("Meadow LUT + Depth Air Mode", Float) = 0.0
        _MeadowGold ("Meadow Alpenglow (0..1)", Float) = 0.08
        _ForestGrade ("Rainforest Depth Tyndall + LUT Mode", Float) = 0.0
        _CastleGrade ("WalkingCastle Ghibli Air + LUT Mode", Float) = 0.0
        _LunarGrade ("LunarCrater Apollo Hasselblad LUT Mode", Float) = 0.0
        _GrainAmp ("35mm Grain", Float) = 0.010
        _UseDepth ("Use Depth", Float) = 1.0
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        // Pass 0: Half-res downsample + selective highlight mask in alpha (grade.js bright pass)
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragDown
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _BloomThreshold;

            float luma(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }

            fixed4 fragDown(v2f_img i) : SV_Target
            {
                float2 d = _MainTex_TexelSize.xy;
                float3 c = (
                    tex2D(_MainTex, i.uv + float2(-d.x, -d.y)).rgb +
                    tex2D(_MainTex, i.uv + float2( d.x, -d.y)).rgb +
                    tex2D(_MainTex, i.uv + float2(-d.x,  d.y)).rgb +
                    tex2D(_MainTex, i.uv + float2( d.x,  d.y)).rgb
                ) * 0.25;
                float lum = luma(c);
            #if !defined(UNITY_COLORSPACE_GAMMA)
                // _BloomThreshold is authored in display space (grade.js bright pass); the buffer is linear here.
                lum = pow(max(lum, 0.0), 1.0 / 2.2);
            #endif
                float mask = smoothstep(_BloomThreshold, _BloomThreshold + 0.22, lum);
                return float4(c, mask);
            }
            ENDCG
        }

        // Pass 1: Horizontal 9-tap Gaussian blur
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragBlurH
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            fixed4 fragBlurH(v2f_img i) : SV_Target
            {
                float2 tx = float2(_MainTex_TexelSize.x * 1.6, 0.0);
                float4 sum = tex2D(_MainTex, i.uv) * 0.227027;
                sum += (tex2D(_MainTex, i.uv + tx * 1.0) + tex2D(_MainTex, i.uv - tx * 1.0)) * 0.1945946;
                sum += (tex2D(_MainTex, i.uv + tx * 2.0) + tex2D(_MainTex, i.uv - tx * 2.0)) * 0.1216216;
                sum += (tex2D(_MainTex, i.uv + tx * 3.0) + tex2D(_MainTex, i.uv - tx * 3.0)) * 0.054054;
                sum += (tex2D(_MainTex, i.uv + tx * 4.0) + tex2D(_MainTex, i.uv - tx * 4.0)) * 0.016216;
                return sum;
            }
            ENDCG
        }

        // Pass 2: Vertical 9-tap Gaussian blur
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragBlurV
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            fixed4 fragBlurV(v2f_img i) : SV_Target
            {
                float2 ty = float2(0.0, _MainTex_TexelSize.y * 1.6);
                float4 sum = tex2D(_MainTex, i.uv) * 0.227027;
                sum += (tex2D(_MainTex, i.uv + ty * 1.0) + tex2D(_MainTex, i.uv - ty * 1.0)) * 0.1945946;
                sum += (tex2D(_MainTex, i.uv + ty * 2.0) + tex2D(_MainTex, i.uv - ty * 2.0)) * 0.1216216;
                sum += (tex2D(_MainTex, i.uv + ty * 3.0) + tex2D(_MainTex, i.uv - ty * 3.0)) * 0.054054;
                sum += (tex2D(_MainTex, i.uv + ty * 4.0) + tex2D(_MainTex, i.uv - ty * 4.0)) * 0.016216;
                return sum;
            }
            ENDCG
        }

        // Pass 3: Exact 1:1 port of src/rendering/grade.js composite shader
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            sampler2D _BlurTex;
            sampler2D _CameraDepthTexture;

            float _Exposure;
            float _Contrast;
            float _Saturation;
            float _Lift;
            float _ShadowKeep;
            float _ToeEnd;
            float4 _Warm;
            float _BloomThreshold;
            float _BloomStrength;
            float _HighlightsOnly;
            float _Vignette;
            float _VigInner;
            float _VigOuter;
            float _DofStrength;
            float _DofNear;
            float _DofFar;
            float _AoStrength;
            float _ArenaGrade;
            float _MeadowGrade;
            float _MeadowGold;
            float _ForestGrade;
            float _CastleGrade;
            float _LunarGrade;
            float _GrainAmp;
            float _UseDepth;
            // W3-GRK-01 globals (set from IndoorArenaAtmosphere). 0 = off.
            float _AiBAIndoorStandDarken;
            float _AiBAIndoorFloorLift;
            float4x4 _CamInvProj;
            float4x4 _CamToWorld;

            float rfLobe(float2 p, float2 origin, float2 spread)
            {
                float2 d = (p - origin) / spread;
                return exp(-dot(d, d));
            }

            float rfLightShaft(float3 p, float3 sunDir)
            {
                // Project p along sun ray to canopy foot (rainforest.js:69-97)
                float2 q = p.xz - sunDir.xz * (p.y / max(0.25, sunDir.y));
                float rays = 0.87 * rfLobe(q, float2(-5.4, -13.8), float2(1.45, 5.2))
                           + 0.55 * rfLobe(q, float2(-3.55, -16.5), float2(0.95, 5.2))
                           + 0.77 * rfLobe(q, float2(6.7, -22.7), float2(1.75, 7.6))
                           + 0.61 * rfLobe(q, float2(2.22, -19.4), float2(1.35, 4.6))
                           + 0.70 * rfLobe(q, float2(12.1, -36.9), float2(2.45, 8.6))
                           + 0.54 * rfLobe(q, float2(-18.2, -40.2), float2(2.65, 7.2))
                           + 0.74 * rfLobe(q, float2(-2.2, -7.4), float2(1.65, 4.2))
                           + 0.68 * rfLobe(q, float2(2.8, -4.2), float2(1.65, 4.4))
                           + 0.64 * rfLobe(q, float2(-1.6, -0.8), float2(1.75, 4.1));
                float courtZone = 1.0 - smoothstep(9.5, 24.0, length(p.xz - float2(0.0, -2.5)));
                rays = lerp(rays, rays * 0.32, courtZone);
                return rays * (1.0 - smoothstep(18.0, 29.0, p.y));
            }

            float rfClearing(float3 p)
            {
                float depth = max(0.0, -p.z + 6.5);
                float center = p.x + 0.12 * (depth - 25.0) + 8.0;
                float open = exp(-pow(center / (7.5 + depth * 0.045), 2.0));
                return smoothstep(12.0, 38.0, depth) * open;
            }

            float luma(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }

            float linearDepthAt(float2 uv)
            {
                float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv);
                return LinearEyeDepth(raw);
            }

            // Exact Three.js r187 RRTAndODTFit / ACESFilmicToneMapping approximation
            float3 ACESFilmic(float3 x)
            {
                const float a = 2.51;
                const float b = 0.03;
                const float c = 2.43;
                const float d = 0.59;
                const float e = 0.14;
                return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
            }

            // Build 42/43 (Linear colorspace): the camera/post RT is LINEAR when the player runs in
            // Linear color space, so the historical "pow(x, 2.2) -> ACES -> pow(1/2.2)" chain
            // decoded an already-linear signal and crushed the low end (dark maple / weak floor
            // reflection / cold-blue stands). Keep grading authored in DISPLAY space: linear->ACES
            // ->display on the way in, display->linear on the way out under Linear.
            float3 ToDisplaySpace(float3 linearColor, float exposure)
            {
            #if defined(UNITY_COLORSPACE_GAMMA)
                return pow(max(ACESFilmic(pow(max(linearColor, 0.0), 2.2) * exposure), 0.0), 1.0 / 2.2);
            #else
                return pow(max(ACESFilmic(max(linearColor, 0.0) * exposure), 0.0), 1.0 / 2.2);
            #endif
            }

            float3 ToOutputSpace(float3 displayColor)
            {
            #if defined(UNITY_COLORSPACE_GAMMA)
                return displayColor;
            #else
                return pow(max(displayColor, 0.0), 2.2);
            #endif
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float2 texelSize = _MainTex_TexelSize.xy;
                float aspect = _ScreenParams.x / max(1.0, _ScreenParams.y);

                // Subtle 35mm radial chromatic aberration (grade.js:357-365)
                float2 fromCenter = uv - 0.5;
                float edgeDist = length(fromCenter);
                float caMult = _ArenaGrade > 0.5 ? 0.55 : 0.35;
                float2 caOffset = fromCenter * smoothstep(0.32, 0.72, edgeDist) * texelSize * 1.35 * caMult;
                float3 baseCol = float3(
                    tex2D(_MainTex, uv + caOffset).r,
                    tex2D(_MainTex, uv).g,
                    tex2D(_MainTex, uv - caOffset).b
                );

                // Convert scene color -> Linear, apply ACESFilmic tone mapping, keep grading in display space
                float3 col = ToDisplaySpace(baseCol, _Exposure);

                float4 blurSample = tex2D(_BlurTex, uv);
                float3 blur = ToDisplaySpace(blurSample.rgb, _Exposure);

                float lin = 0.0;
                if (_UseDepth > 0.5)
                {
                    lin = linearDepthAt(uv);

                    // 1) Screen-Space Micro-SSAO (grade.js:404-423)
                    if (_AoStrength > 0.001 && lin > 0.3 && lin < 36.0)
                    {
                        float2 step1 = texelSize * 2.4;
                        float2 step2 = texelSize * 5.8;
                        float dL = linearDepthAt(uv - float2(step1.x, 0.0));
                        float dR = linearDepthAt(uv + float2(step1.x, 0.0));
                        float dU = linearDepthAt(uv - float2(0.0, step1.y));
                        float dD = linearDepthAt(uv + float2(0.0, step1.y));
                        float dU2 = linearDepthAt(uv - float2(0.0, step2.y));
                        float dD2 = linearDepthAt(uv + float2(0.0, step2.y));
                        float tol = 0.008 + lin * 0.012;
                        float cap = 0.34 + lin * 0.042;
                        float occ = 0.0;
                        occ += smoothstep(tol, tol + 0.08, lin - dL) * (1.0 - smoothstep(cap, cap * 1.8, lin - dL));
                        occ += smoothstep(tol, tol + 0.08, lin - dR) * (1.0 - smoothstep(cap, cap * 1.8, lin - dR));
                        occ += smoothstep(tol, tol + 0.08, lin - dU) * (1.0 - smoothstep(cap, cap * 1.8, lin - dU));
                        occ += smoothstep(tol, tol + 0.08, lin - dD) * (1.0 - smoothstep(cap, cap * 1.8, lin - dD));
                        occ += 0.68 * smoothstep(tol * 1.4, tol + 0.14, lin - dD2) * (1.0 - smoothstep(cap * 1.2, cap * 2.2, lin - dD2));
                        occ += 0.48 * smoothstep(tol * 1.4, tol + 0.14, lin - dU2) * (1.0 - smoothstep(cap * 1.2, cap * 2.2, lin - dU2));
                        float aoFade = 1.0 - smoothstep(20.0, 36.0, lin);
                        float ao = clamp(occ * 0.095 * aoFade * (_AoStrength / 0.40), 0.0, 0.32);
                        col *= 1.0 - ao;
                    }

                    // 2) Focal Plane Micro-Clarity (1.8m..17.5m) + Far-Field Depth DoF (grade.js:428-470)
                    float inFocusPlane = smoothstep(1.4, 2.8, lin) * (1.0 - smoothstep(15.5, 21.5, lin));
                    col += (col - blur) * inFocusPlane * 0.10;

                    if (_DofStrength > 0.001)
                    {
                        float farCoC = smoothstep(_DofNear, _DofFar, lin) * _DofStrength * 0.45;
                        col = lerp(col, blur, saturate(farCoC));
                    }
                }

                // 3) Selective Highlight Bloom (grade.js:473-488)
                float haloLum = luma(blur);
                if (_BloomStrength > 0.001)
                {
                    if (_HighlightsOnly > 0.5)
                    {
                        float3 bloomTint = lerp(float3(haloLum, haloLum, haloLum), blur, 1.16);
                        col += max(bloomTint, 0.0) * blurSample.a * _BloomStrength;
                    }
                    else
                    {
                        float knee = 0.11;
                        float tr = clamp(haloLum - _BloomThreshold + knee, 0.0, 2.0 * knee);
                        float bright = max(haloLum - _BloomThreshold, tr * tr / (4.0 * knee));
                        float3 bloomCol = lerp(float3(haloLum, haloLum, haloLum), blur, 1.14);
                        col += max(bloomCol, 0.0) * (bright / max(haloLum, 0.001)) * _BloomStrength;
                    }
                }

                // 4) Toe-Protected Contrast + Lift + Saturation + Warm Balance (grade.js:514-517)
                float3 graded = (col - 0.5) * _Contrast + 0.5 + _Lift;
                col = lerp(col, graded, lerp(_ShadowKeep, 1.0, smoothstep(0.0, _ToeEnd, luma(col))));
                float satLum = luma(col);
                col = lerp(float3(satLum, satLum, satLum), col, _Saturation);
                col *= _Warm.rgb;

                // 5) Venue Filmic LUT + Gamut Harmony + Optical Light-Wrap + Depth Air + 35mm Grain (grade.js:526-613)
                if (_ArenaGrade > 0.5 || _MeadowGrade > 0.5 || _ForestGrade > 0.5 || _CastleGrade > 0.5 || _LunarGrade > 0.5)
                {
                    // Exact 1:1 port of rainforest.js:2026-2090 full-screen depth volumetric mist & Tyndall god-rays
                    if (_ForestGrade > 0.5 && _UseDepth > 0.5)
                    {
                        float4 viewRayH = mul(_CamInvProj, float4(uv * 2.0 - 1.0, 1.0, 1.0));
                        float3 viewRay = normalize(viewRayH.xyz / max(0.0001, viewRayH.w));
                        float3 worldDir = normalize(mul((float3x3)_CamToWorld, viewRay));
                        float3 originU = _CamToWorld._m03_m13_m23;
                        // Convert Unity LH (x,y,z) -> Three.js RH (-x,y,z) so shaft coordinates match 1:1
                        float3 origin = float3(-originU.x, originU.y, originU.z);
                        float3 dir = normalize(float3(-worldDir.x, worldDir.y, worldDir.z));
                        float3 forestSun = normalize(float3(-15.16, 11.72, -41.82));

                        float rayDepth = min(135.0, lin / max(0.15, abs(viewRay.z)));
                        float toward = max(0.0, dot(dir, forestSun));
                        float angle = pow(toward, 3.45);
                        float accumulated = 0.0;
                        float glow = 0.0;
                        float amber = 0.0;
                        const int STEPS = 10;
                        for (int si = 0; si < STEPS; si++)
                        {
                            float f0 = (float)si / (float)STEPS;
                            float f1 = (float)(si + 1) / (float)STEPS;
                            float lo = rayDepth * f0 * (0.58 + 0.42 * f0);
                            float hi = rayDepth * f1 * (0.58 + 0.42 * f1);
                            float stride = hi - lo;
                            float t = lerp(lo, hi, 0.5);
                            float3 p = origin + dir * t;

                            float layers = 0.77 + 0.16 * sin(p.z * 0.116 + p.x * 0.19) + 0.13 * cos(p.x * 0.312 - p.z * 0.126);
                            float valley = exp(-max(0.0, p.y + 1.2) * 0.11) * layers;
                            float win = rfClearing(p);
                            float woodland = smoothstep(14.0, 54.0, length((p.xz - float2(0.0, 4.5)) * float2(1.0, 0.79)));
                            float nearMist = smoothstep(0.8, 14.0, t) * exp(-max(0.0, p.y - 0.5) * 0.20) * 0.0115;
                            float density = (0.0078 + nearMist + valley * (0.0172 + woodland * 0.0052) + win * 0.017) * lerp(0.28, 1.0, woodland);

                            float trans = exp(-accumulated * 0.68);
                            accumulated += density * stride;
                            amber += win * (0.42 + 0.58 * valley) * stride * 0.145 * trans * (0.38 + 0.62 * angle);
                            glow += rfLightShaft(p, forestSun) * (valley * 0.78 + 0.52) * stride * 0.285 * trans * smoothstep(0.35, 3.2, t) * (0.54 + 0.46 * angle);
                        }
                        float warmAmt = 1.0 - exp(-amber);
                        float mistAmt = (1.0 - exp(-accumulated)) * (0.56 + 0.30 * warmAmt);
                        float shaftAmt = (1.0 - exp(-glow)) * 0.62;
                        float airAlpha = min(0.82, mistAmt + shaftAmt * (1.0 - mistAmt));
                        float3 dayMist = lerp(float3(0.30, 0.43, 0.38), float3(0.96, 0.80, 0.54), saturate(warmAmt * 1.25));
                        float3 sunCol = float3(1.0, 0.82, 0.53);
                        float3 airRgb = (dayMist * mistAmt + sunCol * shaftAmt * (1.0 - mistAmt)) / max(0.001, airAlpha);
                        float airWeight = lerp(0.07, 1.0, smoothstep(8.0, 26.0, lin));
                        col = lerp(col, airRgb, airAlpha * airWeight * 0.78);
                    }

                    float lum = luma(col);
                    float cMax = max(col.r, max(col.g, col.b));
                    float cMin = min(col.r, min(col.g, col.b));
                    float sat = (cMax - cMin) / max(0.001, cMax);
                    float overSat = smoothstep(0.42, 0.92, sat);
                    float gamutW = _ForestGrade > 0.5 ? 0.52 : (_MeadowGrade > 0.5 ? 0.38 : (_CastleGrade > 0.5 ? 0.36 : (_LunarGrade > 0.5 ? 0.35 : 0.25)));
                    col = lerp(col, lerp(float3(lum, lum, lum), col, 0.80), overSat * gamutW);

                    float shade = 1.0 - smoothstep(0.04, 0.44, lum);
                    float mid = smoothstep(0.10, 0.45, lum) * (1.0 - smoothstep(0.55, 0.92, lum));
                    float sun = smoothstep(0.30, 0.88, lum);

                    if (_ForestGrade > 0.5)
                    {
                        // Exact grade.js:537-547 Rainforest CineStill Emerald-Amber LUT + Optical Light-Wrap
                        if (_UseDepth > 0.5)
                        {
                            float nearHaze = smoothstep(6.0, 28.0, lin) * 0.044;
                            col = lerp(col, float3(0.58, 0.58, 0.41), nearHaze);
                            float wrapMask = clamp(luma(blur) - lum, 0.0, 1.0) * smoothstep(1.0, 16.0, lin);
                            col += blur * float3(0.30, 0.25, 0.14) * wrapMask;
                        }
                        float3 cooled = col * (1.0 - 0.09 * shade) + float3(0.004, 0.012, 0.009) * shade;
                        float3 midTint = cooled * lerp(float3(1.0, 1.0, 1.0), float3(1.018, 1.006, 0.932), mid * 0.64);
                        float3 warmed = midTint * lerp(float3(1.0, 1.0, 1.0), float3(1.058, 1.012, 0.912), sun);
                        col = lerp(warmed, warmed / (0.90 + 0.18 * max(0.0, lum)), sun * 0.44);
                    }
                    else if (_MeadowGrade > 0.5)
                    {
                        // Exact meadow-weather.js:280-315 outer valley mist + grade.js:548-563 Kodak-Natural LUT
                        if (_UseDepth > 0.5)
                        {
                            float valleyMist = smoothstep(26.0, 145.0, lin) * 0.24;
                            float3 mistTone = lerp(float3(0.54, 0.62, 0.69), float3(0.84, 0.72, 0.56), _MeadowGold);
                            col = lerp(col, mistTone, valleyMist);
                            float wrapMask = clamp(luma(blur) - lum, 0.0, 1.0) * smoothstep(1.0, 18.0, lin);
                            col += blur * lerp(float3(0.12, 0.14, 0.18), float3(0.25, 0.17, 0.09), _MeadowGold) * wrapMask;
                        }
                        float3 shadowTint = lerp(float3(-0.004, 0.005, 0.014), float3(0.008, 0.003, -0.003), _MeadowGold);
                        float3 hiTint = lerp(float3(1.028, 1.008, 0.962), float3(1.075, 1.005, 0.900), _MeadowGold);
                        float3 midWarm = lerp(float3(1.006, 1.002, 0.982), float3(1.040, 1.002, 0.936), _MeadowGold);
                        float3 toned = col + shadowTint * shade;
                        toned *= lerp(float3(1.0, 1.0, 1.0), midWarm, mid * 0.58);
                        toned *= lerp(float3(1.0, 1.0, 1.0), hiTint, sun * 0.75);
                        col = lerp(toned, toned / (0.92 + 0.15 * max(0.0, lum)), sun * 0.38);
                    }
                    else if (_CastleGrade > 0.5)
                    {
                        // Exact grade.js:518-524, 576-586 Ghibli Gouache Highland LUT + createCastleAir depth veil
                        if (_UseDepth > 0.5)
                        {
                            float castleHaze = smoothstep(10.0, 68.0, lin) * 0.075;
                            col = lerp(col, float3(0.56, 0.64, 0.66), castleHaze);
                            float wrapMask = clamp(luma(blur) - lum, 0.0, 1.0) * smoothstep(1.2, 22.0, lin);
                            col += blur * float3(0.13, 0.16, 0.19) * wrapMask;
                        }
                        float3 cShadow = col + float3(-0.003, 0.005, 0.012) * shade;
                        float3 cMid = cShadow * lerp(float3(1.0, 1.0, 1.0), float3(1.005, 1.002, 0.986), mid * 0.52);
                        float3 cHi = cMid * lerp(float3(1.0, 1.0, 1.0), float3(1.024, 1.008, 0.972), sun * 0.72);
                        col = lerp(cHi, cHi / (0.92 + 0.15 * max(0.0, lum)), sun * 0.36);
                    }
                    else if (_LunarGrade > 0.5)
                    {
                        // Exact grade.js:563-575 Apollo 70mm Hasselblad Ektachrome Neutral-Titanium & Earthshine LUT
                        if (_UseDepth > 0.5)
                        {
                            float onSurface = 1.0 - step(650.0, lin);
                            float lunarHaze = smoothstep(24.0, 110.0, lin) * onSurface * 0.043;
                            col = lerp(col, float3(0.52, 0.56, 0.63), lunarHaze);
                            float wrapMask = clamp(luma(blur) - lum, 0.0, 1.0) * smoothstep(1.0, 20.0, lin);
                            col += blur * float3(0.13, 0.16, 0.21) * wrapMask;
                        }
                        float3 earthShadow = col * (1.0 - 0.04 * shade) + float3(0.002, 0.006, 0.014) * shade;
                        float3 tiMid = earthShadow * lerp(float3(1.0, 1.0, 1.0), float3(0.998, 1.000, 1.006), mid * 0.55);
                        float3 solarHi = tiMid * lerp(float3(1.0, 1.0, 1.0), float3(1.022, 1.012, 0.992), sun * 0.68);
                        col = lerp(solarHi, solarHi / (0.88 + 0.24 * max(0.0, lum)), sun * 0.52);
                    }
                    else
                    {
                        if (_UseDepth > 0.5)
                        {
                            float arenaHaze = smoothstep(19.0, 57.0, lin) * 0.045;
                            col = lerp(col, float3(0.19, 0.15, 0.27), arenaHaze);
                            float wrapMask = clamp(luma(blur) - lum, 0.0, 1.0) * smoothstep(1.2, 16.5, lin) * (1.0 - smoothstep(0.42, 0.68, lum));
                            col += blur * float3(0.21, 0.17, 0.11) * wrapMask;
                        }
                        float3 bowlShadow = col + float3(-0.002, -0.004, 0.004) * shade;
                        float3 showMid = bowlShadow * lerp(float3(1.0, 1.0, 1.0), float3(1.016, 1.002, 0.982), mid * 0.54);
                        float3 goldHi = showMid * lerp(float3(1.0, 1.0, 1.0), float3(1.020, 1.005, 0.972), sun * 0.58);
                        col = lerp(goldHi, goldHi / (0.93 + 0.13 * max(0.0, lum)), sun * 0.32);
                    }

                    // Subtle 35mm monochrome micro-grain (grade.js:610-612)
                    float gHash = frac(sin(dot(uv * _ScreenParams.xy + float2(_Time.y * 43.1, _Time.y * 19.7), float2(12.9898, 78.233))) * 43758.5453);
                    col += (gHash - 0.5) * _GrainAmp * (0.45 + 0.55 * mid);
                }

                // 6) Display-space midtone curve & anti-clip highlight shoulder (grade.js:618-622)
                float displayLum = clamp(luma(col), 0.0, 1.0);
                col *= 1.0 + 0.24 * (displayLum - 0.35) * (1.0 - displayLum);
                float peak = max(col.r, max(col.g, col.b));
                float shoulder = max(peak - 0.78, 0.0);
                col *= 1.0 - (shoulder - shoulder / (1.0 + 2.5 * shoulder)) / max(0.0001, peak);

                // W3-GRK-01: portrait left-wing stands sit in the upper frame; maple floor in the lower.
                // uv.y = 1 is the top of the screen. Darken the bowl, lift the nearer maple without
                // a global exposure move that would drag both the same way.
                if (_AiBAIndoorStandDarken > 0.001 || _AiBAIndoorFloorLift > 0.001)
                {
                    float fromTop = 1.0 - uv.y;
                    float standMask = 1.0 - smoothstep(0.46, 0.58, fromTop);
                    float floorMask = smoothstep(0.50, 0.62, fromTop);
                    float standMul = lerp(1.0, 0.52, standMask * saturate(_AiBAIndoorStandDarken));
                    col *= standMul;
                    float floorLum = luma(col);
                    // Lift darker maple more than already-bright foreground maple.
                    float floorRoom = 1.0 - smoothstep(0.42, 0.72, floorLum);
                    float floorMul = 1.0 + _AiBAIndoorFloorLift * floorMask * floorRoom;
                    col *= floorMul;
                }

                // 7) Aspect-corrected 35mm Vignette (grade.js:624-625)
                float2 vd = (uv - 0.5) * float2(aspect, 1.0);
                col *= 1.0 - _Vignette * smoothstep(_VigInner, _VigOuter, length(vd) / 0.72);

                return fixed4(saturate(ToOutputSpace(col)), 1.0);
            }
            ENDCG
        }
    }
}
