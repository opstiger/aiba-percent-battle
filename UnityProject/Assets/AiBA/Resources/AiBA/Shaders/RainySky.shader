Shader "AiBA/RainySky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.04, 0.06, 0.09, 1)
        _MidColor ("Mid Color", Color) = (0.24, 0.29, 0.33, 1)
        _HorizonColor ("Horizon Color", Color) = (0.46, 0.53, 0.57, 1)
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

            fixed4 _ZenithColor;
            fixed4 _MidColor;
            fixed4 _HorizonColor;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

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
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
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
                float y = saturate(d.y);
                float3 col = lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.28, y));
                col = lerp(col, _ZenithColor.rgb, smoothstep(0.22, 0.72, y));

                // Soft overcast raincloud patches drifting overhead
                if (d.y > 0.04)
                {
                    float2 uv = d.xz / (d.y + 0.25) * 1.4;
                    float c1 = vnoise(uv + float2(_Time.y * 0.015, 0.0));
                    float c2 = vnoise(uv * 2.3 - float2(0.0, _Time.y * 0.01));
                    float cloud = smoothstep(0.45, 0.80, c1 * 0.65 + c2 * 0.35);
                    col = lerp(col, col * 0.72, cloud * smoothstep(0.04, 0.25, d.y) * 0.55);
                }

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
