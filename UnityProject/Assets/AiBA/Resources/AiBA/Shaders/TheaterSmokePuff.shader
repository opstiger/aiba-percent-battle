Shader "AiBA/TheaterSmokePuff"
{
    Properties
    {
        _Color ("Smoke Color", Color) = (0.36, 0.46, 0.60, 1)
        _Alpha ("Base Alpha", Float) = 0.068
        _IsMote ("Is Dust Mote (Additive)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+3" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off
        Cull Off
        Fog { Mode Off }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Alpha;
            float _IsMote;

            struct appdata
            {
                float4 vertex : POSITION; // quad center in world space
                float2 uv : TEXCOORD0;    // 0..1 quad corner
                float2 uv2 : TEXCOORD1;   // (quadSize, phase)
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float fade : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 centerWS = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
                float3 camRight = UNITY_MATRIX_V[0].xyz;
                float3 camUp = UNITY_MATRIX_V[1].xyz;
                float size = v.uv2.x;
                float2 offset = (v.uv - 0.5) * size;
                float3 worldPos = centerWS + camRight * offset.x + camUp * offset.y;

                float dist = length(_WorldSpaceCameraPos - centerWS);
                if (_IsMote > 0.5)
                {
                    o.fade = smoothstep(2.0, 6.0, dist) * (1.0 - smoothstep(22.0, 34.0, dist));
                }
                else
                {
                    // Exact src/rendering/environments.js lines 776-777
                    float groundSoft = smoothstep(0.35, 2.2, centerWS.y);
                    o.fade = groundSoft * smoothstep(4.5, 11.5, dist) * (1.0 - smoothstep(24.0, 38.0, dist));
                }

                o.pos = UnityWorldToClipPos(float4(worldPos, 1.0));
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 d = i.uv - 0.5;
                float r2 = dot(d, d);
                if (r2 > 0.25) discard;
                // Exact src/rendering/environments.js lines 787-789
                float soft = exp(-r2 * 14.5) * smoothstep(0.25, 0.06, r2);
                return fixed4(_Color.rgb, saturate(soft * i.fade * _Alpha));
            }
            ENDCG
        }
    }
}
