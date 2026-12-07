Shader "AiBA/AlpineSky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.42, 0.49, 0.56, 1)
        _MidColor ("Mid Sky Color", Color) = (0.58, 0.64, 0.69, 1)
        _HorizonColor ("Horizon Color", Color) = (0.72, 0.76, 0.78, 1)
        _CloudColor ("Cloud Tint", Color) = (0.84, 0.86, 0.87, 1)
        _CloudStrength ("Cloud Strength", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Front
        ZWrite Off
        Fog { Mode Off }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _ZenithColor;
            fixed4 _MidColor;
            fixed4 _HorizonColor;
            fixed4 _CloudColor;
            float _CloudStrength;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += a * vnoise(p);
                    p = p * 2.03 + float2(13.7, 9.2);
                    a *= 0.5;
                }
                return v;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.dir = normalize(wp);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = saturate(d.y);
                fixed3 sky = lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.28, h));
                sky = lerp(sky, _ZenithColor.rgb, smoothstep(0.22, 0.78, h));

                // Soft overcast alpine cloud deck
                float2 uv = d.xz / (max(d.y, 0.08) + 0.18);
                float n = fbm(uv * 1.45 + float2(2.3, 1.1));
                float cloud = smoothstep(0.38, 0.78, n) * smoothstep(0.02, 0.18, h);
                sky = lerp(sky, _CloudColor.rgb, cloud * _CloudStrength);

                // Subtle warm overcast sun break near back-left horizon
                float3 sunDir = normalize(float3(0.55, 0.34, 0.56));
                float sunGlow = pow(saturate(dot(d, sunDir)), 6.0) * 0.16;
                sky += fixed3(1.0, 0.96, 0.88) * sunGlow;

                return fixed4(sky, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
