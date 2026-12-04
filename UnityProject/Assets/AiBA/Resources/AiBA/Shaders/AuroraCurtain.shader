Shader "AiBA/AuroraCurtain"
{
    Properties
    {
        _Tint ("Aurora Tint", Color) = (0.392, 0.851, 0.627, 1)
        _Phase ("Phase", Float) = 0.0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Fog { Mode Off }

        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Tint;
            float _Phase;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.uv = v.uv;
                float3 p = v.vertex.xyz;
                float t = _Time.y;
                p.y += sin(v.uv.x * 8.0 + _Phase + t * 0.09) * 3.1 + sin(v.uv.x * 17.0 - t * 0.06) * 1.1;
                p.z += sin(v.uv.x * 10.0 + _Phase + t * 0.07) * 5.0;
                o.pos = UnityObjectToClipPos(float4(p, 1.0));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y;
                float fibers = 0.72 + 0.28 * sin(i.uv.x * 330.0 + sin(i.uv.x * 29.0 + t * 0.11) * 3.0);
                float edge = smoothstep(0.0, 0.12, i.uv.x) * (1.0 - smoothstep(0.82, 1.0, i.uv.x));
                float veil = smoothstep(0.0, 0.09, i.uv.y) * exp(-i.uv.y * 3.7);
                float pulse = 0.77 + 0.15 * sin(i.uv.x * 7.0 + t * 0.14 + _Phase);
                float3 col = lerp(_Tint.rgb, float3(0.24, 0.13, 0.29), smoothstep(0.25, 0.95, i.uv.y));
                return fixed4(col * 1.35, saturate(edge * veil * fibers * pulse * 0.78));
            }
            ENDCG
        }
    }
}
