Shader "AiBA/RainforestCanopyGodRay"
{
    Properties
    {
        _Strength ("Beam Strength", Range(0, 0.5)) = 0.145
        _Color ("Shaft Color", Color) = (0.92, 0.78, 0.42, 1)
        _WarmBias ("Warm Bias", Range(0, 1)) = 0.72
    }
    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+4"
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
            float _WarmBias;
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
                // Soft Tyndall shaft: Fresnel + vertical falloff + slow canopy wisp.
                float3 n = normalize(i.normalWS);
                float3 v = normalize(i.viewDirWS);
                float fresnel = pow(max(0.0, abs(dot(n, v))), 2.55);
                float vGrad = smoothstep(0.02, 0.28, i.uv.y) * smoothstep(1.0, 0.18, i.uv.y);
                float t = _Time.y;
                float wisp = 0.80 + 0.20 * sin(i.uv.x * 14.0 + t * 0.28 + i.uv.y * 3.8)
                                    * cos(i.uv.y * 5.6 - t * 0.19);
                fixed3 warm = lerp(fixed3(0.55, 0.72, 0.42), _Color.rgb, _WarmBias);
                fixed3 col = lerp(warm * 0.72, warm, i.uv.y * 0.55 + 0.25);
                float alpha = saturate(fresnel * vGrad * wisp * _Strength);
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
}
