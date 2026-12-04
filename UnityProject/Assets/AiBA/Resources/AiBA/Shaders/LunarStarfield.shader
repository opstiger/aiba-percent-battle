Shader "AiBA/LunarStarfield"
{
    Properties
    {
        _SunDir ("Sun Direction", Vector) = (0.30, 0.14, -0.94, 0)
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

            float3 hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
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
                // Deep space black with subtle navy horizon sheen (matching web_lunarcrater.png)
                float hGlow = exp(-max(d.y, 0.0) * 6.5);
                float3 col = lerp(float3(0.002, 0.003, 0.008), float3(0.016, 0.024, 0.055), hGlow);

                // Crisp pinpoint vacuum starfield (distance-to-jittered-center so stars are tiny dots, never squares)
                if (d.y > 0.01)
                {
                    float3 p = d * 210.0;
                    float3 id = floor(p);
                    float3 f = frac(p);
                    float3 rnd = hash33(id);
                    if (rnd.x > 0.965)
                    {
                        float dist = length(f - (0.2 + 0.6 * rnd));
                        float star = smoothstep(0.16, 0.02, dist);
                        float b = saturate((rnd.x - 0.965) / 0.035);
                        float3 tint = lerp(float3(0.75, 0.86, 1.0), float3(1.0, 0.95, 0.86), rnd.y);
                        col += tint * star * (0.35 + 0.85 * b * b);
                    }
                }

                // Tight crisp Apollo sun corona behind left gantry tower
                float3 L = normalize(_SunDir.xyz);
                float cosT = max(dot(d, L), 0.0);
                col += float3(0.42, 0.56, 0.85) * pow(cosT, 48.0) * 0.22;
                col += float3(0.85, 0.92, 1.0) * pow(cosT, 420.0) * 0.55;
                col += float3(1.0, 0.99, 0.97) * pow(cosT, 2800.0) * 1.45;

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
