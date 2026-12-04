Shader "AiBA/WalkingCastleSky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.04, 0.12, 0.22, 1)
        _MidColor ("Mid Color", Color) = (0.26, 0.44, 0.60, 1)
        _HorizonColor ("Horizon Color", Color) = (0.74, 0.83, 0.87, 1)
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
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(hash21(i), hash21(i + float2(1, 0)), f.x),
                    lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), f.x),
                    f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { v += a * vnoise(p); p *= 2.04; a *= 0.5; }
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
                float3 d = normalize(i.dir);
                float y = saturate(d.y);
                float3 col = lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.24, y));
                col = lerp(col, _ZenithColor.rgb, smoothstep(0.20, 0.72, y));

                // Dramatic sunlit Ghibli cumulus cloud towers above the horizon (matching web_walkingcastle.png!)
                if (d.y > 0.01 && d.y < 0.62)
                {
                    float ang = atan2(d.x, -d.z);
                    float2 cuv = float2(ang * 3.6 + 1.2, d.y * 5.8);
                    float n = fbm(cuv + float2(_Time.y * 0.008, 0.0));
                    float n2 = fbm(cuv * 2.1 + float2(4.2, -1.7));
                    float shape = n * 0.72 + n2 * 0.28;
                    float tower = smoothstep(0.42, 0.62, shape) * smoothstep(0.01, 0.08, d.y) * (1.0 - smoothstep(0.30, 0.58, d.y));
                    float sunLit = saturate(0.28 + 0.72 * smoothstep(0.08, 0.34, d.y) + 0.35 * (n2 - 0.45));
                    float3 cloudCol = lerp(float3(0.32, 0.41, 0.55), float3(0.95, 0.89, 0.78), sunLit);
                    col = lerp(col, cloudCol, tower * 0.94);
                }

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
