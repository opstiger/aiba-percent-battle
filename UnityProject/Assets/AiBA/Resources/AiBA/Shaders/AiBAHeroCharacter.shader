Shader "AiBA/HeroCharacter"
{
    Properties
    {
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _MainTex ("Albedo (RGB)", 2D) = "white" {}
        _Roughness ("Fabric/Skin Roughness", Range(0.25, 0.95)) = 0.72
        _WrapStrength ("Soft Lighting Wrap", Range(0.0, 0.5)) = 0.24
        _GroundColor ("Court Bounce Color", Color) = (0.76, 0.58, 0.36, 1)
        _GroundBounce ("Court Bounce Strength", Range(0.0, 0.45)) = 0.16
        _RimColor ("Key Rim Color", Color) = (1.0, 0.94, 0.84, 1)
        _RimStrength ("Key Rim Strength", Range(0.0, 1.2)) = 0.52
        _FillColor ("Cool Fill Edge Color", Color) = (0.64, 0.78, 0.96, 1)
        _FillStrength ("Cool Fill Edge Strength", Range(0.0, 0.8)) = 0.22
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            Name "FORWARD"
            Tags { "LightMode"="ForwardBase" }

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
            fixed4 _Color;
            float _Roughness;
            float _WrapStrength;
            fixed4 _GroundColor;
            float _GroundBounce;
            fixed4 _RimColor;
            float _RimStrength;
            fixed4 _FillColor;
            float _FillStrength;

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
                float3 viewDir : TEXCOORD3;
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
                o.viewDir = normalize(_WorldSpaceCameraPos - o.worldPos);
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            // Code-level 1:1 port of frozen web v2.49.16 src/rendering/character-shading.js (HERO_FRAG_BODY)
            fixed4 frag(v2f i) : SV_Target
            {
                float3 wn = normalize(i.worldNormal);
                float3 vdir = normalize(i.viewDir);
                float3 ldir = normalize(_WorldSpaceLightPos0.xyz);
                float worldY = i.worldPos.y;

                fixed4 texCol = tex2D(_MainTex, i.uv) * _Color;
                float3 albedo = texCol.rgb;

                float ndl = dot(wn, ldir);
                float atten = SHADOW_ATTENUATION(i);

                // Soft half-Lambert skin/fabric wrap to prevent harsh plastic shadow creases
                float wrapDiff = saturate((ndl + _WrapStrength) / (1.0 + _WrapStrength));
                float3 shAmbient = ShadeSH9(float4(wn, 1.0));
                float3 ambientFloor = max(shAmbient, float3(0.24, 0.24, 0.26));

                // Hemisphere sky/ground balance so shadowed jersey folds stay natural
                float hemi = 0.5 + 0.5 * wn.y;
                float3 hemiTint = lerp(float3(0.84, 0.86, 0.92), float3(1.04, 1.02, 0.99), hemi);

                float3 direct = _LightColor0.rgb * wrapDiff * lerp(0.55, 1.0, atten);
                float3 color = albedo * (ambientFloor * hemiTint + direct * 0.88);

                // 1. Warm court hardwood bounce (character-shading.js:185-187)
                float bounce = (1.0 - smoothstep(0.04, 1.15, worldY)) * (0.18 + 0.82 * saturate(-wn.y));
                float3 groundLight = _GroundColor.rgb * _GroundColor.rgb;
                color += albedo * groundLight * bounce * _GroundBounce;

                // 2. Ground contact AO near shoe soles (character-shading.js:203-204)
                float contact = smoothstep(0.015, 0.20, worldY);
                color *= lerp(0.84, 1.0, contact);

                // 3. Directional arena rim + cool fill edge (character-shading.js:205-213)
                float facing = saturate(dot(wn, vdir));
                float rim = 1.0 - facing;
                float keySide = smoothstep(-0.20, 0.72, ndl);
                float3 fillDir = normalize(float3(-ldir.x, 0.35, -ldir.z));
                float fillSide = smoothstep(-0.10, 0.76, dot(wn, fillDir));
                float3 edge = (_RimColor.rgb * _RimStrength * keySide * 0.40) + (_FillColor.rgb * _FillStrength * fillSide);
                color += edge * (rim * rim * rim) * contact;

                // 4. Microfiber jersey sheen + soft matte skin specular (character-shading.js:217-222)
                float3 halfDir = normalize(vdir + ldir);
                float rough = clamp(_Roughness, 0.25, 0.95);
                float sheen = pow(saturate(dot(wn, halfDir)), lerp(36.0, 8.5, rough));
                float sheenStrength = lerp(0.12, 0.042, rough);
                float clothSheen = pow(rim, 2.4) * smoothstep(0.45, 0.92, rough) * 0.075;
                color += (_RimColor.rgb * sheen * sheenStrength + lerp(_RimColor.rgb, albedo + 0.12, 0.45) * clothSheen) * keySide * _RimStrength * contact;

                fixed4 outCol = fixed4(color, 1.0);
                UNITY_APPLY_FOG(i.fogCoord, outCol);
                return outCol;
            }
            ENDCG
        }

        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
    Fallback "Standard"
}
