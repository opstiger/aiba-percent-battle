Shader "AiBA/VertexColorTerrain"
{
    Properties
    {
        _MainTex ("Albedo Texture", 2D) = "white" {}
        _BumpMap ("Height Bump Texture", 2D) = "gray" {}
        _BumpScale ("Bump Scale", Range(0, 2)) = 0.45
        _OverlayTex ("World Markings Overlay", 2D) = "black" {}
        _OverlayBounds ("Overlay Bounds (x,z,w,h)", Vector) = (0, 0, 1, 1)
        _HasOverlay ("Has Overlay", Float) = 0
        _SoftenAlbedo ("Soften Albedo (Lunar)", Range(0, 1)) = 0
        _AlphaOverlayMainTex ("Alpha Overlay MainTex (Chalk Lines)", Float) = 0
        _Tint ("Tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _BumpMap;
            float _BumpScale;
            sampler2D _OverlayTex;
            float4 _OverlayBounds;
            float _HasOverlay;
            float _SoftenAlbedo;
            float _AlphaOverlayMainTex;
            fixed4 _Tint;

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
                fixed4 color : COLOR;
                float3 normalWS : TEXCOORD1;
                float3 worldPos : TEXCOORD3;
                UNITY_FOG_COORDS(2)
                SHADOW_COORDS(4)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                o.normalWS = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                // Optional lunar dust softening (only active when _SoftenAlbedo > 0)
                fixed3 softTex = _SoftenAlbedo > 0.01 ? lerp(tex.rgb, fixed3(0.52, 0.53, 0.55), _SoftenAlbedo) : tex.rgb;
                // Subtle finite-difference grayscale bump perturbation
                float eps = 0.0025;
                float hC = tex2D(_BumpMap, i.uv).r;
                float hR = tex2D(_BumpMap, i.uv + float2(eps, 0.0)).r;
                float hU = tex2D(_BumpMap, i.uv + float2(0.0, eps)).r;
                float3 bumpDelta = float3((hC - hR) * _BumpScale * 1.05, 0.0, (hC - hU) * _BumpScale * 1.05);
                float3 n = normalize(i.normalWS + bumpDelta);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                float ndotl = saturate(dot(n, l));
                fixed shadow = SHADOW_ATTENUATION(i);
                fixed3 ambient = ShadeSH9(half4(n, 1.0));
                fixed3 lit = ambient + _LightColor0.rgb * (ndotl * 0.78 * shadow + 0.14);
                fixed3 baseCol = _AlphaOverlayMainTex > 0.5
                    ? lerp(i.color.rgb * _Tint.rgb, tex.rgb, tex.a)
                    : (softTex * i.color.rgb * _Tint.rgb);

                if (_HasOverlay > 0.5)
                {
                    // Mirror Unity X back to Three.js world X to match Web world-projected court markings 1:1
                    float wx = -i.worldPos.x;
                    float wz = i.worldPos.z;
                    float2 markUV = float2(
                        (wx - _OverlayBounds.x) / max(0.001, _OverlayBounds.z),
                        1.0 - (wz - _OverlayBounds.y) / max(0.001, _OverlayBounds.w));
                    if (markUV.x > 0.0 && markUV.x < 1.0 && markUV.y > 0.0 && markUV.y < 1.0)
                    {
                        fixed4 paint = tex2D(_OverlayTex, markUV);
                        baseCol = lerp(baseCol, paint.rgb, paint.a);
                    }
                }

                fixed4 col = fixed4(baseCol * lit, 1.0);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
