Shader "AiBA/BeachSunsetSky"
{
    Properties
    {
        _SunDir ("Sun Direction", Vector) = (0.25, 0.08, -0.96, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "IgnoreProjector" = "True" }
        Fog { Mode Off }

        Pass
        {
            Cull Front
            ZWrite Off
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _SunDir;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            float sHash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float sNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(sHash(i), sHash(i + float2(1, 0)), f.x),
                            lerp(sHash(i + float2(0, 1)), sHash(i + float2(1, 1)), f.x), f.y);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.dir = normalize(v.vertex.xyz);
                o.pos = UnityObjectToClipPos(v.vertex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 L = normalize(_SunDir.xyz);
                float h = saturate(d.y);

                // Vice Beach dusk gradient matching web_beachsunset.png
                float3 horizonCol = float3(0.84, 0.64, 0.64);
                float3 roseBand   = float3(0.74, 0.50, 0.62);
                float3 duskPlum   = float3(0.32, 0.24, 0.36);
                float3 zenithCol  = float3(0.08, 0.07, 0.14);

                float3 sky = lerp(horizonCol, roseBand, smoothstep(0.0, 0.14, h));
                sky = lerp(sky, duskPlum, smoothstep(0.12, 0.36, h));
                sky = lerp(sky, zenithCol, smoothstep(0.32, 0.78, h));

                // Warm coral sunset glow near sun azimuth
                float cosT = max(dot(d, L), 0.0);
                sky += float3(1.0, 0.56, 0.38) * pow(cosT, 6.0) * 0.22;
                sky += float3(1.0, 0.80, 0.58) * pow(cosT, 64.0) * 0.35;

                // Hot-pink & coral sunset afterglow cloud streaks (world-places.js:2349-2368)
                if (d.y > 0.03 && d.y < 0.38)
                {
                    float2 uv = float2(d.x * 2.8 + _Time.y * 0.006, d.y * 16.0);
                    float n = sNoise(uv) * 0.65 + sNoise(uv * 2.3 + 4.1) * 0.35;
                    float band = smoothstep(0.04, 0.14, d.y) * smoothstep(0.34, 0.16, d.y);
                    float streak = smoothstep(0.56, 0.80, n) * band;
                    float3 glowCol = lerp(float3(1.0, 0.54, 0.42), float3(0.96, 0.26, 0.58), smoothstep(-0.3, 0.4, -d.x));
                    sky = lerp(sky, glowCol, streak * 0.52);
                }

                return fixed4(sky, 1.0);
            }
            ENDCG
        }
    }
}
