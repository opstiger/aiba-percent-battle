Shader "AiBA/FoliageCutout"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo (RGB) Alpha (A)", 2D) = "white" {}
        _AlphaMap ("Alpha Mask (R)", 2D) = "white" {}
        _HasAlphaMap ("Has Alpha Map", Float) = 0
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.4
        _UseVertexColor ("Use Vertex Color", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "IgnoreProjector"="True" "RenderType"="TransparentCutout" }
        Cull Off

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            fixed4 _Color;
            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _AlphaMap;
            float4 _AlphaMap_ST;
            float _HasAlphaMap;
            float _Cutoff;
            float _UseVertexColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                float3 worldPos : TEXCOORD4;
                fixed4 vcol : COLOR;
                SHADOW_COORDS(2)
                UNITY_FOG_COORDS(3)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.vcol = v.color;
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i, fixed facing : VFACE) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                float alpha = tex.a * _Color.a;
                if (_HasAlphaMap > 0.5)
                {
                    alpha *= tex2D(_AlphaMap, i.uv).r;
                }
                clip(alpha - _Cutoff);

                fixed3 albedo = tex.rgb * _Color.rgb;
                if (_UseVertexColor > 0.5)
                {
                    albedo *= i.vcol.rgb;
                }

                float3 n = normalize(i.worldNormal) * (facing >= 0 ? 1.0 : -1.0);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                float3 v = normalize(_WorldSpaceCameraPos - i.worldPos);
                float ndl = saturate(dot(n, l));
                float wrap = saturate((dot(n, l) + 0.35) / 1.35);
                float atten = SHADOW_ATTENUATION(i);

                // Backlit foliage subsurface translucency (port of rainforest.js:1289 transmission)
                float sss = pow(saturate(dot(-l, v)), 2.8) * 0.42;
                fixed3 transCol = albedo * fixed3(0.95, 1.12, 0.48) * _LightColor0.rgb * sss;

                fixed3 ambient = ShadeSH9(half4(n, 1.0));
                fixed3 diffuse = _LightColor0.rgb * lerp(ndl, wrap, 0.35) * atten;
                fixed3 col = albedo * (ambient + diffuse) + transCol;

                UNITY_APPLY_FOG(i.fogCoord, col);
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback "Transparent/Cutout/Diffuse"
}
