Shader "AiBA/ArenaVolumetricBeam"
{
    Properties
    {
        _Strength ("Beam Strength", Range(0, 0.4)) = 0.105
        _BeamTime ("Beam Time", Float) = 0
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
            Cull Back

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
            float _BeamTime;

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
                // Exact 1:1 port of src/rendering/environments.js lines 893-903
                float3 n = normalize(i.normalWS);
                float3 v = normalize(i.viewDirWS);
                float fresnel = pow(max(0.0, abs(dot(n, v))), 2.85);
                float vGrad = smoothstep(0.02, 0.34, i.uv.y) * smoothstep(1.0, 0.16, i.uv.y);
                // U-LIGHTSHOW-01: clock from IndoorArenaAtmosphere (Web theaterClock / arenaBeams.uTime); pauses with IsGameplayPaused
                float t = _BeamTime;
                float wisp = 0.82 + 0.18 * sin(i.uv.x * 18.849 + t * 0.35 + i.uv.y * 4.5) * cos(i.uv.y * 6.283 - t * 0.22);
                fixed3 col = lerp(fixed3(0.76, 0.84, 0.96), fixed3(1.0, 0.92, 0.76), i.uv.y * 0.65);
                float alpha = saturate(fresnel * vGrad * wisp * _Strength);
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
}
