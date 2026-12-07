Shader "AiBA/AlpineMeadowGround"
{
    Properties
    {
        _GrassTex ("Leafy Grass Detail (RGB)", 2D) = "gray" {}
        _OverlayTex ("World Chalk Markings (RGBA)", 2D) = "black" {}
        _OverlayBounds ("Overlay Bounds (x,z,w,h)", Vector) = (-16, -13, 32, 36)
        _Tint ("Tint", Color) = (1, 1, 1, 1)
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

            sampler2D _GrassTex;
            sampler2D _OverlayTex;
            float4 _OverlayBounds;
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
                fixed4 color : COLOR;
                float3 worldPos : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                UNITY_FOG_COORDS(2)
                SHADOW_COORDS(3)
            };

            float meadowHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float meadowNoise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = meadowHash(i);
                float b = meadowHash(i + float2(1.0, 0.0));
                float c = meadowHash(i + float2(0.0, 1.0));
                float d = meadowHash(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float meadowFbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 3; i++)
                {
                    v += a * meadowNoise2D(p);
                    p = p * 2.03 + float2(5.1, 3.7);
                    a *= 0.5;
                }
                return v;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                UNITY_TRANSFER_FOG(o, o.pos);
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Exact 1:1 port of src/rendering/world-wonders.js lines 2253-2330
                // Mirror Unity X back to Three.js world XZ
                float2 m = float2(-i.worldPos.x, i.worldPos.z);
                float3 viewVec = _WorldSpaceCameraPos - i.worldPos;
                float camDist = length(viewVec.xz);
                float3 viewRay = normalize(float3(-viewVec.x, viewVec.y, viewVec.z));

                // 1) Domain-warped anti-tiling UV + 2-layer parallax micro-fur offset (world-wonders.js:2257-2273)
                float2 uvWarp = float2(
                    meadowNoise2D(m * 0.14 + float2(3.7, -6.2)) - 0.5,
                    meadowNoise2D(m * 0.14 + float2(-11.4, 8.9)) - 0.5
                ) * 2.6;
                float2 mOrg = m + uvWarp;
                float2x2 rotA = float2x2(0.866, -0.500, 0.500, 0.866);
                float2x2 rotB = float2x2(0.588,  0.809, -0.809, 0.588);
                float2 furOffset = (viewRay.xz / max(0.32, viewRay.y)) * 0.042;

                // Convert sRGB GrassTex samples to Linear to match Three.js SRGBColorSpace auto-decode (0.4^2.2 ≈ 0.13)
                float3 microRoot = pow(max(tex2D(_GrassTex, mul(rotA, mOrg) * 1.55).rgb, 0.0), 2.2);
                float3 microTip  = pow(max(tex2D(_GrassTex, mul(rotB, mOrg + furOffset) * 2.35 + float2(0.37, 0.71)).rgb, 0.0), 2.2);
                float3 blades    = pow(max(tex2D(_GrassTex, mul(rotA, mOrg) * 0.48 + float2(0.19, 0.43)).rgb, 0.0), 2.2);
                float3 patches   = pow(max(tex2D(_GrassTex, mOrg * 0.088 + float2(0.26, 0.31)).rgb, 0.0), 2.2);
                float3 macroTex  = pow(max(tex2D(_GrassTex, mul(rotB, m) * 0.024 + float2(0.61, 0.17)).rgb, 0.0), 2.2);

                float3 gLum = float3(0.22, 0.70, 0.08);
                float rootGrain = dot(microRoot, gLum);
                float tipGrain  = dot(microTip, gLum);
                float micro  = lerp(rootGrain, tipGrain, 0.58);
                float fine   = dot(blades, gLum);
                float coarse = dot(patches, gLum);
                float macro  = dot(macroTex, gLum);

                // 2) 3-layer procedural micro-blade fur shell + organic tussock AO (world-wonders.js:2279-2292)
                float closeGrain = 1.0 - smoothstep(28.0, 115.0, camDist);
                float nearFur = 1.0 - smoothstep(4.5, 20.0, camDist);
                float organicTussock = meadowFbm(m * 0.34 + float2(-4.7, 9.3));
                float tussockHeight = coarse * 0.44 + fine * 0.30 + organicTussock * 0.26;
                float tussockAO = lerp(0.80, 1.16, smoothstep(0.10, 0.34, tussockHeight));

                float2 shellStep = (viewRay.xz / max(0.38, viewRay.y)) * 0.018;
                float sh0 = meadowNoise2D(m * 34.0);
                float sh1 = meadowNoise2D((m + shellStep * 0.55) * 38.0 + float2(13.7, 5.9));
                float sh2 = meadowNoise2D((m + shellStep * 1.15) * 42.0 + float2(-7.3, 19.1));
                float microFur = lerp(0.76, 1.24, saturate(sh0 * 0.22 + smoothstep(0.36, 0.78, sh1) * 0.36 + smoothstep(0.52, 0.88, sh2) * 0.52));
                float furPile = lerp(1.0, lerp(0.84, 1.20, smoothstep(0.06, 0.24, tipGrain * 0.72 + (tipGrain - rootGrain) * 0.65)), closeGrain)
                              * lerp(1.0, microFur, nearFur * 0.78);
                float bladeDetail = (0.72 + coarse * 1.25 + (fine - 0.13) * (0.95 + 0.42 * closeGrain) + (organicTussock - 0.48) * 0.18) * tussockAO * furPile;

                // Organic Xinjiang grassland color modulation (calm Kodak olive-sage pasture matching Web)
                float3 grassCol = i.color.rgb * _Tint.rgb * bladeDetail * 0.70;
                grassCol *= lerp(float3(0.86, 0.90, 0.74), float3(1.02, 0.98, 0.80), saturate(macro * 1.8 + organicTussock * 0.42));
                float gLumFinal = dot(grassCol, float3(0.2126, 0.7152, 0.0722));
                grassCol = lerp(float3(gLumFinal, gLumFinal, gLumFinal), grassCol, 0.68);

                // 3) Organic tussock normal & grazing-angle velvet turf backscatter (world-wonders.js:2300-2309)
                float nEps = 0.55;
                float hC = meadowFbm(m * 0.28);
                float hX = meadowFbm((m + float2(nEps, 0.0)) * 0.28);
                float hZ = meadowFbm((m + float2(0.0, nEps)) * 0.28);
                float2 softBump = (float2(hC - hX, hC - hZ) * 0.16 + float2(tipGrain - rootGrain, fine - coarse) * 0.18) * (1.0 - smoothstep(24.0, 78.0, camDist));
                float3 n = normalize(i.worldNormal + float3(-softBump.x, 0.0, softBump.y));
                float3 vDir = normalize(viewVec);
                float velvet = pow(1.0 - max(0.0, dot(vDir, n)), 2.0) * (0.44 + 0.62 * saturate(tipGrain * 4.4));
                grassCol += float3(0.076, 0.104, 0.039) * velvet;

                // 4) Hand-dusted lime chalk court lines with organic grass blade gaps (world-wonders.js:2254, 2326-2327)
                float2 markUV = float2(
                    (m.x - _OverlayBounds.x) / max(0.001, _OverlayBounds.z),
                    1.0 - (m.y - _OverlayBounds.y) / max(0.001, _OverlayBounds.w)
                );
                if (markUV.x > 0.0 && markUV.x < 1.0 && markUV.y > 0.0 && markUV.y < 1.0)
                {
                    fixed4 chalk = tex2D(_OverlayTex, markUV);
                    float chalkFiber = clamp(0.44 + tipGrain * 3.2 + fine * 1.6, 0.28, 1.0);
                    grassCol = lerp(grassCol, chalk.rgb, chalk.a * chalkFiber * 0.76);
                }

                // 5) Real-time shadow & hemisphere lighting
                float3 l = normalize(_WorldSpaceLightPos0.xyz);
                float ndotl = saturate(dot(n, l));
                fixed shadow = SHADOW_ATTENUATION(i);
                fixed3 ambient = ShadeSH9(half4(n, 1.0));
                fixed3 lit = ambient + _LightColor0.rgb * (ndotl * 0.82 * shadow + 0.12);

                fixed4 col = fixed4(grassCol * lit, 1.0);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
