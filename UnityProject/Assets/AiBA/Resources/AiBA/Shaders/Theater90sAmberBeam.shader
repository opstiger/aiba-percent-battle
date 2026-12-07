Shader "AiBA/Theater90sAmberBeam"
{
    Properties
    {
        _Strength ("Beam Strength", Range(0, 0.4)) = 0.12
        _AmberBias ("Amber Bias", Range(0, 1)) = 0.82
        _Color ("Tint", Color) = (1.0, 0.86, 0.58, 1)
    }
    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+3"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
            };

            float _Strength;
            float _AmberBias;
            fixed4 _Color;

            v2f vert(appdata v)
            {
                v2f o;
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.normalWS = UnityObjectToWorldNormal(v.normal);
                o.viewDirWS = _WorldSpaceCameraPos - wp;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Warm-amber dome shafts for theater90s (GRK-07). Fresnel soft edge like ArenaVolumetricBeam.
                float3 n = normalize(i.normalWS);
                float3 v = normalize(i.viewDirWS);
                float fresnel = pow(max(0.0, abs(dot(n, v))), 2.85);
                float vGrad = smoothstep(0.02, 0.34, i.uv.y) * smoothstep(1.0, 0.16, i.uv.y);
                float t = _Time.y;
                float wisp = 0.82 + 0.18 * sin(i.uv.x * 18.849 + t * 0.35 + i.uv.y * 4.5) * cos(i.uv.y * 6.283 - t * 0.22);
                fixed3 cool = fixed3(0.76, 0.84, 0.96);
                fixed3 warm = fixed3(1.0, 0.90, 0.62);
                fixed3 amber = lerp(warm, _Color.rgb, 0.55);
                fixed3 col = lerp(cool, amber, saturate(_AmberBias + i.uv.y * 0.25));
                float alpha = saturate(fresnel * vGrad * wisp * _Strength);
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
    FallBack Off
}
