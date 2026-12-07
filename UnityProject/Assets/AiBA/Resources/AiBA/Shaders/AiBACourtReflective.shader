Shader "AiBA/CourtReflective"
{
    Properties
    {
        _Color ("Color", Color) = (0.85, 0.77, 0.64, 1)
        _MainTex ("Maple Albedo (RGB)", 2D) = "white" {}
        _Roughness ("Clearcoat Roughness", Range(0.05, 0.95)) = 0.34
        _SpecStrength ("Varnish Specular Strength", Range(0, 1.5)) = 0.42
        _SpecPower ("Varnish Specular Power", Range(8, 128)) = 36.0
        _ReflMultiplier ("Local Reflection Multiplier", Range(0, 1.5)) = 1.0
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }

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
            float _Roughness;
            float _SpecStrength;
            float _SpecPower;
            float _ReflMultiplier;

            sampler2D _AiBAFloorReflTex;
            float4 _AiBAFloorReflTexel;
            float _AiBAFloorReflStrength;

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
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                SHADOW_COORDS(4)
                UNITY_FOG_COORDS(5)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.screenPos = ComputeScreenPos(o.pos);
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, i.uv);
                fixed3 albedo = tex.rgb * _Color.rgb;
                float3 n = normalize(i.worldNormal);
                float3 v = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                float3 h = normalize(l + v);

                float ndl = saturate(dot(n, l));
                float spec = pow(saturate(dot(n, h)), _SpecPower) * _SpecStrength;
                float atten = SHADOW_ATTENUATION(i);

                fixed3 ambient = ShadeSH9(half4(n, 1.0));
                fixed3 col = albedo * (ambient + _LightColor0.rgb * ndl * atten) + _LightColor0.rgb * spec * atten;

                // Exact 1:1 port of src/rendering/floor-reflect.js lines 49-69
                float reflStrength = _AiBAFloorReflStrength * _ReflMultiplier;
                if (reflStrength > 0.001)
                {
                    float2 ruv = i.screenPos.xy / max(0.0001, i.screenPos.w);
                    float rough = _Roughness;
                    float2 along = float2(0.0, 1.0) * lerp(1.15, 3.65, rough) * _AiBAFloorReflTexel.xy;
                    float2 across = float2(1.0, 0.0) * lerp(0.75, 1.75, rough) * _AiBAFloorReflTexel.xy;

                    fixed4 rf = tex2D(_AiBAFloorReflTex, ruv) * 0.40
                        + (tex2D(_AiBAFloorReflTex, ruv + along) + tex2D(_AiBAFloorReflTex, ruv - along)) * 0.16
                        + (tex2D(_AiBAFloorReflTex, ruv + across) + tex2D(_AiBAFloorReflTex, ruv - across)) * 0.14;

                    float grazing = 1.0 - saturate(abs(v.y));
                    float varnish = lerp(1.15, 0.69, rough) * lerp(0.55, 1.12, grazing * grazing);
                    float opacity = clamp(rf.a * reflStrength * varnish, 0.0, 0.82);
                    fixed3 reflection = (rf.rgb / max(rf.a, 0.001)) * fixed3(1.0, 0.95, 0.88) * 0.81;
                    col = lerp(col, col * 0.64 + reflection, opacity);
                }

                UNITY_APPLY_FOG(i.fogCoord, col);
                return fixed4(col, 1.0);
            }
            ENDCG
        }

        // Additional Spot/Point lights pass (for overhead theater spotlight pool & courtside spillover!)
        Pass
        {
            Tags { "LightMode"="ForwardAdd" }
            Blend One One
            ZWrite Off
            CGPROGRAM
            #pragma vertex vertAdd
            #pragma fragment fragAdd
            #pragma multi_compile_fwdadd_fullshadows
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            fixed4 _Color;
            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _SpecStrength;
            float _SpecPower;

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
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                LIGHTING_COORDS(3, 4)
                UNITY_FOG_COORDS(5)
            };

            v2f vertAdd(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                TRANSFER_VERTEX_TO_FRAGMENT(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 fragAdd(v2f i) : SV_Target
            {
                fixed3 albedo = tex2D(_MainTex, i.uv).rgb * _Color.rgb;
                float3 n = normalize(i.worldNormal);
                float3 v = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 l = normalize(_WorldSpaceLightPos0.xyz - i.worldPos * _WorldSpaceLightPos0.w);
                float3 h = normalize(l + v);

                float ndl = saturate(dot(n, l));
                float spec = pow(saturate(dot(n, h)), _SpecPower) * _SpecStrength;
                float atten = LIGHT_ATTENUATION(i);

                fixed3 col = (albedo * ndl + spec) * _LightColor0.rgb * atten;
                UNITY_APPLY_FOG_COLOR(i.fogCoord, col, fixed4(0, 0, 0, 0));
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
