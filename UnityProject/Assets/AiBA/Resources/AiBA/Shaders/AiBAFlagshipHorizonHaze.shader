Shader "AiBA/FlagshipHorizonHaze"
{
    // GRK-24 · Soft horizontal horizon haze band (NOT a vacuum-dome sphere).
    // Vertical UV falloff + optional world-Y feather; Fog Off so the band itself is the haze.
    Properties
    {
        _Color ("Tint", Color) = (0.72, 0.78, 0.84, 1)
        _Alpha ("Alpha", Range(0, 1)) = 0.28
        _EdgeSoftness ("Edge Softness", Range(0.05, 0.49)) = 0.32
        _NoiseStrength ("Noise Strength", Range(0, 0.4)) = 0.12
        _Scroll ("Scroll", Float) = 0
    }
    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+3"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderPipeline" = ""
        }
        Fog { Mode Off }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            ZTest LEqual

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Alpha;
            float _EdgeSoftness;
            float _NoiseStrength;
            float _Scroll;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
            };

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
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            v2f vert(appdata v)
            {
                v2f o;
                float4 wp = mul(unity_ObjectToWorld, v.vertex);
                o.worldPos = wp.xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Soft vertical envelope — dense mid band, fades at top/bottom (no hard tube lip).
                float edge = saturate(_EdgeSoftness);
                float v = i.uv.y;
                float envelope = smoothstep(0.0, edge, v) * smoothstep(1.0, 1.0 - edge, v);

                // Mild lateral noise so the band does not read as a plastic cylinder shell.
                float n = vnoise(float2(i.uv.x * 6.0 + _Scroll * 0.03, i.uv.y * 2.4 + _Scroll * 0.01));
                float dens = envelope * (1.0 - _NoiseStrength + _NoiseStrength * n);

                fixed4 col = _Color;
                col.a = saturate(_Alpha * dens * _Color.a);
                return col;
            }
            ENDCG
        }
    }
    FallBack Off
}
