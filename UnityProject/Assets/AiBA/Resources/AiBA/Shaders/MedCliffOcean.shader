Shader "AiBA/MedCliffOcean"
{
    Properties
    {
        _SunDir ("Sun Direction", Vector) = (-0.178, 0.422, -0.889, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Geometry-1" "RenderType" = "Opaque" }
        Fog { Mode Off }

        Pass
        {
            Cull Back
            ZWrite On

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _SunDir;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
            };

            float wHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float wNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = wHash(i);
                float b = wHash(i + float2(1.0, 0.0));
                float c = wHash(i + float2(0.0, 1.0));
                float d = wHash(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float2 waveSlope(float2 uv)
            {
                float e = 0.04;
                float h0 = wNoise(uv);
                float hx = wNoise(uv + float2(e, 0.0));
                float hy = wNoise(uv + float2(0.0, e));
                return float2(hx - h0, hy - h0) / e;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Exact 1:1 port of src/rendering/world-places.js lines 2008-2050
                float3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 L = normalize(_SunDir.xyz);
                float dist = length(i.worldPos.xz - _WorldSpaceCameraPos.xz);

                float2 uvLong = float2(i.worldPos.x * 0.045, i.worldPos.z * 0.19);
                float2 n1 = waveSlope(uvLong + float2(_Time.y * 0.06, -_Time.y * 0.12));
                float2 n2 = waveSlope(uvLong * 1.85 + float2(-_Time.y * 0.09, _Time.y * 0.08));
                float distFade = 1.0 - smoothstep(40.0, 260.0, dist) * 0.68;
                float2 slope = (n1 * 0.58 + n2 * 0.32) * 0.055 * distFade;
                float3 N = normalize(float3(slope.x, 1.0, slope.y));
                float3 H = normalize(L + V);

                float swellBand = sin(i.worldPos.z * 0.14 + n1.x * 0.8 + _Time.y * 0.45) * 0.5 + 0.5;
                float3 waterNear = float3(0.22, 0.42, 0.59);
                float3 waterFar = float3(0.36, 0.56, 0.70);
                float3 waterCol = lerp(waterNear, waterFar, smoothstep(20.0, 200.0, dist));
                waterCol *= lerp(0.92, 1.06, swellBand * distFade);

                float NdotV = max(dot(N, V), 0.001);
                float F = 0.02 + 0.98 * pow(1.0 - NdotV, 4.5);
                float3 marineMist = float3(0.73, 0.80, 0.85);
                float3 reflSky = lerp(marineMist, float3(0.42, 0.68, 0.86), 0.45);
                float3 col = lerp(waterCol, reflSky, saturate(F * 0.58 + 0.08) * 0.72);

                float NdotH = max(dot(N, H), 0.0);
                float softSheen = pow(NdotH, 32.0);
                float microGlint = pow(NdotH, 180.0);
                float2 toSea = normalize(i.worldPos.xz - _WorldSpaceCameraPos.xz);
                float sunPath = smoothstep(0.86, 0.996, dot(toSea, normalize(L.xz)));
                float rippleBreak = smoothstep(-0.25, 0.45, n1.y + n2.y * 0.5);
                col += float3(0.84, 0.90, 0.95) * softSheen * sunPath * (0.16 + 0.16 * rippleBreak);
                col += float3(0.96, 0.97, 0.98) * microGlint * sunPath * (0.35 + 0.45 * rippleBreak);

                float haze = smoothstep(85.0, 330.0, dist);
                col = lerp(col, marineMist, haze);
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
