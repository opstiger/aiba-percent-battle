Shader "AiBA/TheaterHazeVeil"
{
    Properties
    {
        _Opacity ("Opacity", Range(0, 1)) = 0.58
        _HazeTime ("Haze Time", Float) = 0
    }
    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+2"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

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

            float _Opacity;
            float _HazeTime;

            float hHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float hNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hHash(i);
                float b = hHash(i + float2(1.0, 0.0));
                float c = hHash(i + float2(0.0, 1.0));
                float d = hHash(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float hFbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 3; i++)
                {
                    v += a * hNoise(p);
                    p = p * 2.03 + float2(5.1, 3.7);
                    a *= 0.5;
                }
                return v;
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
                // Exact 1:1 port of src/rendering/environments.js lines 726-735
                // U-LIGHTSHOW-01: driven solely by IndoorArenaAtmosphere atmosphereClock (PIT-02)
                float t = _HazeTime;
                float ang = atan2(i.worldPos.x, i.worldPos.z);
                float2 p = float2(ang * 2.4 + t * 0.025, i.uv.y * 2.6 - t * 0.014);
                float w = hFbm(p + float2(hFbm(p * 1.4) * 0.65, -hFbm(p * 1.2 + 4.2) * 0.45));
                float vMask = smoothstep(0.0, 0.28, i.uv.y) * (1.0 - smoothstep(0.68, 1.0, i.uv.y));
                float density = vMask * (0.24 + 0.34 * smoothstep(0.24, 0.82, w));
                fixed3 col = lerp(fixed3(0.14, 0.20, 0.28), fixed3(0.32, 0.42, 0.56), smoothstep(0.35, 0.85, w));
                return fixed4(col, saturate(density * _Opacity));
            }
            ENDCG
        }
    }
}
