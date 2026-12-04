Shader "AiBA/ArcticSky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.031, 0.082, 0.141, 1)
        _MidColor ("Mid Color", Color) = (0.14, 0.22, 0.29, 1)
        _HorizonColor ("Horizon Color", Color) = (0.325, 0.424, 0.486, 1)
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
                float y = saturate(d.y);
                float3 col = lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(0.0, 0.26, y));
                col = lerp(col, _ZenithColor.rgb, smoothstep(0.22, 0.68, y));

                // Subtle pinpoint arctic stars in upper night sky
                if (d.y > 0.12)
                {
                    float3 p = d * 200.0;
                    float3 id = floor(p);
                    float3 f = frac(p);
                    float3 rnd = hash33(id);
                    if (rnd.x > 0.978)
                    {
                        float dist = length(f - (0.2 + 0.6 * rnd));
                        float star = smoothstep(0.16, 0.02, dist) * smoothstep(0.12, 0.35, d.y);
                        col += float3(0.82, 0.92, 1.0) * star * 0.55;
                    }
                }

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
