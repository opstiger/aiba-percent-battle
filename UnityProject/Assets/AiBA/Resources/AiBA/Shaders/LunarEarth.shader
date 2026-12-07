Shader "AiBA/LunarEarth"
{
    Properties
    {
        _SunDir ("Sun Direction", Vector) = (0.88, 0.31, -0.17, 0)
        // GRK-28 knobs — defaults match pre-GRK-28 hardcoded halo (tight=8.5, gain=1).
        _HaloTight ("Atmosphere Halo Tightness", Float) = 8.5
        _HaloGain ("Atmosphere Halo Gain", Float) = 1.0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+1" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Fog { Mode Off }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _SunDir;
            float _HaloTight;
            float _HaloGain;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            float eHash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float eNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(eHash(i), eHash(i + float2(1, 0)), f.x),
                            lerp(eHash(i + float2(0, 1)), eHash(i + float2(1, 1)), f.x), f.y);
            }
            float eFbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int i = 0; i < 4; i++) { v += a * eNoise(p); p = p * 2.05 + float2(3.1, 1.7); a *= 0.5; }
                return v;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Exact 1:1 concept of world-wonders.js lines 607-660 (half-lit blue Earthrise + atmospheric halo)
                float2 p = (i.uv * 2.0 - 1.0) / 0.62;
                float r2 = dot(p, p);
                float r = sqrt(r2);
                float3 L = normalize(float3(-0.88, 0.30, 0.35));

                if (r > 1.0)
                {
                    float outerDist = r - 1.0;
                    float tight = max(0.1, _HaloTight);
                    float gain = max(0.0, _HaloGain);
                    float blueHalo = exp(-outerDist * tight) * smoothstep(1.45, 1.0, r) * gain;
                    float sunSide = smoothstep(-0.35, 0.55, dot(normalize(float3(p, 0.0)), L));
                    float3 dayCol = float3(0.32, 0.52, 0.78) * blueHalo * (0.06 + 0.55 * sunSide);
                    return fixed4(dayCol, saturate(blueHalo * (0.08 + 0.52 * sunSide)));
                }

                float3 N = float3(p, sqrt(max(0.0, 1.0 - r2)));
                float ndl = dot(N, L);
                float lit = smoothstep(-0.22, 0.36, ndl);

                float lon = atan2(N.x, N.z) / 6.2831853 + 0.5 + _Time.y * 0.003;
                float lat = asin(clamp(N.y, -0.999, 0.999)) / 3.14159265 + 0.5;
                float2 sphUv = float2(lon * 4.2, lat * 2.8);
                float land = smoothstep(0.54, 0.68, eFbm(sphUv));
                float clouds = smoothstep(0.38, 0.70, eFbm(sphUv * 1.6 + float2(2.4, -1.1)));

                // Soft photorealistic Apollo Earthrise palette (desaturated slate-blue ocean, warm dusty ochre land, heavy white cloud swirls)
                float3 oceanCol = float3(0.14, 0.25, 0.42);
                float3 landCol = float3(0.42, 0.38, 0.32);
                float3 albedo = lerp(oceanCol, landCol, land * 0.70);
                albedo = lerp(albedo, float3(0.88, 0.90, 0.92), clouds * 0.86);

                float3 H = normalize(L + float3(0.0, 0.0, 1.0));
                float spec = pow(max(dot(N, H), 0.0), 22.0) * 0.14 * lit * (1.0 - land);
                float3 blueAtmo = float3(0.34, 0.54, 0.78) * pow(1.0 - N.z, 3.6) * (0.05 + 0.80 * lit) * 0.75;
                float3 surface = albedo * (0.015 + 1.25 * lit) + float3(0.75, 0.88, 1.0) * spec + blueAtmo;
                float edgeFade = smoothstep(1.0, 0.96, r);
                return fixed4(surface, edgeFade);
            }
            ENDCG
        }
    }
}
