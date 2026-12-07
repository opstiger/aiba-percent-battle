Shader "AiBA/PanoramaSky"
{
    Properties
    {
        _MainTex ("Panorama (RGB)", 2D) = "white" {}
        _FogColor ("Horizon Fog Color", Color) = (0.74, 0.69, 0.62, 1)
        _Exposure ("Exposure", Range(0.2, 2.0)) = 0.96
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Front
        ZWrite Off
        ZTest LEqual
        Fog { Mode Off }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _FogColor;
            float _Exposure;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                // Render unit sphere centered on camera at far plane (matches walking-castle.js:533)
                float3 worldDir = mul((float3x3)unity_ObjectToWorld, v.vertex.xyz);
                float3 camWorldPos = _WorldSpaceCameraPos + normalize(worldDir) * 100.0;
                float4 clipPos = UnityWorldToClipPos(camWorldPos);
                o.pos = clipPos.xyww;
                #if defined(UNITY_REVERSED_Z)
                    o.pos.z = 0.00001 * clipPos.w;
                #endif
                o.dir = normalize(worldDir);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Mirror Unity X back to Three.js ray.x for exact 1:1 azimuth match
                float3 ray = normalize(float3(-i.dir.x, i.dir.y, i.dir.z));
                float az = atan2(ray.x, ray.z) / 6.2831853 + 0.5;
                float h = clamp(0.17 + 1.16 * asin(clamp(ray.y, -1.0, 1.0)), 0.012, 0.993);
                float m = fmod(az * 2.0 + 0.37, 2.0);
                if (m < 0.0) m += 2.0;
                float u = 0.003 + 0.994 * (1.0 - abs(m - 1.0));
                fixed3 pano = tex2D(_MainTex, float2(u, h)).rgb * _Exposure;
                // Seamless horizon blend into scene fog color below horizon
                float below = 1.0 - smoothstep(-0.19, -0.04, ray.y);
                fixed3 col = lerp(pano, _FogColor.rgb, below);
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
