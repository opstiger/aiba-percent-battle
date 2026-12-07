Shader "AiBA/AlpineSnowPeaks"
{
    Properties
    {
        _MainTex ("Rock Detail (RGB)", 2D) = "gray" {}
        _SkyPhase ("Sky Clearness (0=overcast, 1=clear)", Range(0, 1)) = 0.22
        _GoldPhase ("Alpenglow Sunset (0..1)", Range(0, 1)) = 0.08
        _FogColor ("Alpine Haze Color", Color) = (0.58, 0.65, 0.71, 1)
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _SkyPhase;
            float _GoldPhase;
            fixed4 _FogColor;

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
            };

            float hash21(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float cloudDensity(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                p *= 0.012;
                for (int i = 0; i < 3; i++)
                {
                    v += a * vnoise(p);
                    p = p * 2.04 + float2(7.3, 4.1);
                    a *= 0.5;
                }
                return v;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Exact 1:1 port of src/rendering/world-wonders.js lines 2508-2565
                float2 uv = i.uv;
                float3 rockCoarse = tex2D(_MainTex, uv * 0.65).rgb;
                float3 rockDetail = tex2D(_MainTex, uv * 1.95 + float2(uv.y * 0.28, 0.0)).rgb;
                float3 rockStrata = tex2D(_MainTex, float2(uv.x * 2.6, uv.y * 0.72)).rgb;
                float3 lumW = float3(0.22, 0.70, 0.08);
                float macroG = dot(rockCoarse, lumW);
                float fineG = dot(rockDetail, lumW);
                float strataG = dot(rockStrata, lumW);

                float hC = macroG * 0.55 + fineG * 0.30 + strataG * 0.15;
                float hX = dot(tex2D(_MainTex, uv * 1.95 + float2(0.014, 0.0)).rgb, lumW);
                float hY = dot(tex2D(_MainTex, uv * 1.95 + float2(0.0, 0.014)).rgb, lumW);

                // Mirror X normal back to Three.js convention for exact sunlight/shadow side match
                float3 baseN = normalize(float3(-i.worldNormal.x, i.worldNormal.y, i.worldNormal.z));
                float3 nrm = normalize(baseN + float3((fineG - hX) * 1.65, (fineG - hY) * 1.15, (macroG - 0.30) * 0.45));

                // Reconstruct elevation & ridge snowline metadata from world altitude
                float wy = i.worldPos.y;
                float elev01 = saturate((wy - 10.0) / 52.0);
                float valleyOcc = saturate(1.0 - elev01 * 1.15);
                float summitMask = smoothstep(26.0, 62.0, wy);

                float steepCliff = 1.0 - smoothstep(0.16, 0.62, nrm.y);
                float snowField = elev01 * 0.92 + (macroG - 0.28) * 0.38 + (strataG - 0.28) * 0.24 - valleyOcc * 0.22 - steepCliff * 0.16 + smoothstep(0.42, 0.88, elev01) * 0.38;
                float snowMask = smoothstep(0.24, 0.52, snowField);

                float3 graniteBase = float3(0.18, 0.21, 0.27) * (0.45 + 1.35 * macroG + 0.55 * fineG + 0.35 * strataG);
                float3 snowBase = float3(0.90, 0.93, 0.97) * (0.80 + 0.26 * hC);
                float3 surf = lerp(graniteBase, snowBase, snowMask);

                // True Xinjiang "日照金山" Alpenglow: sunlit knife ridges vs deep glacial cobalt shadows
                float3 sunDir = normalize(float3(-0.62, 0.39, 0.63));
                float3 alpenSun = normalize(lerp(sunDir, normalize(float3(-0.78, 0.20, 0.59)), 0.48));
                float face = dot(nrm, alpenSun);
                float litCrest = smoothstep(-0.04, 0.22, face + (macroG - 0.30) * 0.16);
                float razorRim = pow(saturate(1.0 - abs(face - 0.06) * 2.4), 2.0) * summitMask;

                float goldenPhase = clamp(lerp(0.28, 1.0, _GoldPhase) * (0.66 + 0.34 * _SkyPhase), 0.20, 1.0);
                float3 shadowSnow = lerp(float3(0.32, 0.44, 0.64), float3(0.18, 0.30, 0.56), _GoldPhase);
                float3 shadowRock = lerp(float3(0.14, 0.18, 0.28), float3(0.08, 0.12, 0.22), _GoldPhase);
                float3 shadedFace = lerp(shadowRock, shadowSnow, snowMask) * (0.72 + 0.38 * max(0.0, nrm.y));
                shadedFace += float3(0.06, 0.10, 0.18) * snowMask * (1.0 - valleyOcc);

                float3 dayLit = surf * float3(1.04, 0.99, 0.91);
                float3 goldSnow = lerp(float3(1.22, 0.82, 0.48), float3(1.52, 0.64, 0.24), summitMask * 0.65 + 0.35 * _GoldPhase);
                float3 goldRock = float3(0.62, 0.38, 0.22) * (0.58 + 1.05 * macroG + 0.45 * strataG);
                float3 goldLit = lerp(goldRock, goldSnow, snowMask) * (0.86 + 0.32 * fineG);
                goldLit += float3(1.15, 0.62, 0.22) * razorRim * 0.42;

                float3 litFace = lerp(dayLit, goldLit, goldenPhase * (0.35 + 0.65 * summitMask));
                float3 col = lerp(shadedFace, litFace, litCrest);
                col = lerp(col, col * float3(0.86, 0.91, 1.03) + float3(0.02, 0.03, 0.045), (1.0 - _SkyPhase) * 0.28 * (1.0 - summitMask * 0.55));

                // Delicate low-foot valley mist ("薄云缠脚，金顶破空")
                float2 wpXZ = float2(-i.worldPos.x, i.worldPos.z);
                float cA = cloudDensity(wpXZ * 1.45 * 0.55);
                float cB = cloudDensity(wpXZ * 1.45 * 1.55 + float2(wy * 2.0, 17.0));
                float lowMist = exp(-pow((wy - 16.0) / 11.5, 2.0)) * smoothstep(38.0, 14.0, wy);
                float mistOpacity = saturate(lowMist * smoothstep(0.32, 0.78, cA * 0.6 + cB * 0.4) * lerp(0.55, 0.22, _SkyPhase));
                float3 mistCol = lerp(float3(0.56, 0.63, 0.71), float3(0.84, 0.86, 0.88), smoothstep(0.24, 0.82, cB));
                col = lerp(col, mistCol, mistOpacity);

                // Alpine atmospheric distance haze into misty sky
                float dist = length(i.worldPos - _WorldSpaceCameraPos);
                float hazeAmt = smoothstep(85.0, 320.0, dist) * lerp(0.46, 0.22, _SkyPhase) * (1.0 - summitMask * 0.35);
                col = lerp(col, _FogColor.rgb, saturate(hazeAmt));

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
