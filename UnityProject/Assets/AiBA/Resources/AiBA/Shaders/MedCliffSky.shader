Shader "AiBA/MedCliffSky"
{
    Properties
    {
        _SunDir ("Sun Direction", Vector) = (-0.178, 0.422, -0.889, 0)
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

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = frac(sin(dot(i, float2(127.1, 311.7))) * 43758.5453);
                float b = frac(sin(dot(i + float2(1.0, 0.0), float2(127.1, 311.7))) * 43758.5453);
                float c = frac(sin(dot(i + float2(0.0, 1.0), float2(127.1, 311.7))) * 43758.5453);
                float d = frac(sin(dot(i + float2(1.0, 1.0), float2(127.1, 311.7))) * 43758.5453);
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                float2x2 m = float2x2(0.8, 0.6, -0.6, 0.8);
                for (int i = 0; i < 5; i++)
                {
                    v += a * vnoise(p);
                    p = mul(m, p) * 2.04 + float2(2.3, 1.7);
                    a *= 0.5;
                }
                return v;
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
                // Exact 1:1 port of src/rendering/world-places.js lines 1955-1984
                float3 d = normalize(i.dir);
                float3 L = normalize(_SunDir.xyz);
                float h = saturate(d.y);

                float3 zenith = float3(0.10, 0.36, 0.66);
                float3 midSky = float3(0.22, 0.55, 0.82);
                float3 lowSky = float3(0.52, 0.79, 0.93);
                float3 marineMist = float3(0.73, 0.80, 0.85);

                float3 sky = lerp(marineMist, lowSky, smoothstep(0.0, 0.085, h));
                sky = lerp(sky, midSky, smoothstep(0.06, 0.28, h));
                sky = lerp(sky, zenith, smoothstep(0.24, 0.76, h));

                float cosT = max(dot(d, L), 0.0);
                sky += float3(0.86, 0.92, 0.96) * pow(cosT, 12.0) * 0.12;
                sky += float3(0.98, 0.97, 0.94) * pow(cosT, 180.0) * 0.22;

                if (d.y > 0.04)
                {
                    float2 uv = (d.xz / (d.y + 0.12)) * 1.35;
                    float2 wind = float2(_Time.y * 0.004, _Time.y * 0.0015);
                    float2 diag = float2(uv.x * 0.30 + uv.y * 0.16, uv.y * 0.65 - uv.x * 0.22);
                    float w = fbm(diag * 1.15 + wind) * 0.65 + fbm(diag * 2.6 - wind * 1.4) * 0.35;
                    float veil = smoothstep(0.54, 0.82, w) * smoothstep(0.04, 0.22, d.y) * smoothstep(0.85, 0.35, d.y);
                    float3 veilCol = lerp(float3(0.82, 0.88, 0.93), float3(0.96, 0.97, 0.98), 0.6);
                    sky = lerp(sky, veilCol, veil * 0.24);
                }

                return fixed4(sky, 1.0);
            }
            ENDCG
        }
    }
}
