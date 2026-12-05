Shader "AiBA/WalkingCastleSky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.02, 0.05, 0.11, 1)
        _MidColor ("Mid Color", Color) = (0.14, 0.27, 0.44, 1)
        _HorizonColor ("Horizon Color", Color) = (0.76, 0.84, 0.89, 1)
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

                // Dramatic sculpted Ghibli cumulus cloud towers with crisp sunlit gold edges & deep slate-violet undersides
                if (d.y > 0.01 && d.y < 0.68)
                {
                    float ang = atan2(d.x, -d.z);
                    float2 cuv = float2(ang * 3.2 + 0.8, d.y * 5.2);
                    float n = fbm(cuv + float2(_Time.y * 0.006, 0.0));
                    float n2 = fbm(cuv * 2.4 + float2(4.2, -1.7));
                    float shape = n * 0.68 + n2 * 0.32;
                    float tower = smoothstep(0.45, 0.56, shape) * smoothstep(0.01, 0.06, d.y) * (1.0 - smoothstep(0.36, 0.64, d.y));
                    float sunLit = saturate(0.18 + 0.82 * smoothstep(0.06, 0.32, d.y) + 0.55 * (n2 - 0.46));
                    float3 cloudShadow = float3(0.24, 0.32, 0.46);
                    float3 cloudGold = float3(0.96, 0.86, 0.70);
                    float3 cloudCol = lerp(cloudShadow, cloudGold, sunLit);
                    col = lerp(col, cloudCol, tower * 0.96);
                }

                // Crisp pinpoint twilight stars in the deep indigo zenith
                if (d.y > 0.22)
                {
                    float2 suv = float2(atan2(d.x, -d.z) * 160.0, d.y * 320.0);
                    float2 cell = floor(suv);
                    float2 f = frac(suv) - 0.5;
                    float dist = length(f);
                    float st = step(0.9965, hash21(cell)) * smoothstep(0.32, 0.08, dist) * smoothstep(0.22, 0.48, d.y);
                    col += float3(0.82, 0.88, 1.0) * st * 0.72;
                }

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
