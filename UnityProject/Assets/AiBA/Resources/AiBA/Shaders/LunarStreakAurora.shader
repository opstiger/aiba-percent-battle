Shader "AiBA/LunarStreakAurora"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.39, 0.85, 0.63, 1)
        _Strength ("Strength", Range(0, 2)) = 0.85
        _Phase ("Phase", Float) = 0
        _TimeScale ("Time Scale", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Fog { Mode Off }
        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Tint;
            float _Strength;
            float _Phase;
            float _TimeScale;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata v)
            {
                v2f o;
                float t = _Time.y * _TimeScale;
                float3 p = v.vertex.xyz;
                p.y += sin(v.uv.x * 8.0 + _Phase + t * 0.09) * 0.55 + sin(v.uv.x * 17.0 - t * 0.06) * 0.18;
                p.z += sin(v.uv.x * 10.0 + _Phase + t * 0.07) * 0.85;
                o.pos = UnityObjectToClipPos(float4(p, 1));
                o.uv = v.uv;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y * _TimeScale;
                float fibers = 0.72 + 0.28 * sin(i.uv.x * 330.0 + sin(i.uv.x * 29.0 + t * 0.11) * 3.0);
                float edge = smoothstep(0.0, 0.12, i.uv.x) * (1.0 - smoothstep(0.82, 1.0, i.uv.x));
                float veil = smoothstep(0.0, 0.09, i.uv.y) * exp(-i.uv.y * 3.7);
                float pulse = 0.77 + 0.15 * sin(i.uv.x * 7.0 + t * 0.14 + _Phase);
                float3 tint = _Tint.rgb;
                float3 color = lerp(tint, float3(0.24, 0.13, 0.29), smoothstep(0.25, 0.95, i.uv.y));
                float a = edge * veil * fibers * pulse * 0.75 * _Strength;
                return fixed4(color * 1.35, saturate(a));
            }
            ENDCG
        }
    }
    FallBack Off
}
