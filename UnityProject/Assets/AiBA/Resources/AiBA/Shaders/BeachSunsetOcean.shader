Shader "AiBA/BeachSunsetOcean"
{
    Properties
    {
        _SunPos ("Sun Position", Vector) = (24, 7.5, -92, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Geometry-1" "RenderType" = "Opaque" }
        Fog { Mode Off }

        Pass
        {
            Cull Back
            ZWrite On

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _SunPos;

            struct appdata { float4 vertex : POSITION; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Exact 1:1 port of src/rendering/world-places.js lines 2317-2338
                float3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                float t = _Time.y;
                float gx = cos(i.worldPos.x * 0.18 - i.worldPos.z * 0.19 + t * 1.05) * 0.025
                         + cos(i.worldPos.z * 0.28 + t * 1.4 + i.worldPos.x * 0.05) * 0.011;
                float gz = cos(i.worldPos.z * 0.28 + t * 1.4 + i.worldPos.x * 0.05) * 0.061
                         - cos(i.worldPos.x * 0.18 - i.worldPos.z * 0.19 + t * 1.05) * 0.027
                         + cos(i.worldPos.z * 0.65 + t * 2.1) * 0.045;
                float3 N = normalize(float3(-gx, 1.0, -gz));

                float fres = pow(1.0 - max(dot(N, V), 0.0), 3.2);
                float3 deepCol = float3(0.18, 0.28, 0.38);
                float3 skyRef  = float3(0.86, 0.56, 0.58);
                float3 col = lerp(deepCol, skyRef, saturate(fres * 0.68 + 0.18));

                float3 L = normalize(_SunPos.xyz - i.worldPos);
                float3 H = normalize(L + V);
                float glint = pow(max(dot(N, H), 0.0), 58.0);
                col += float3(1.0, 0.74, 0.44) * glint * 1.15;

                // Shore surf foam & distance horizon blend into rose mist
                float shore = smoothstep(-25.0, -18.0, i.worldPos.z);
                float surfBand = smoothstep(0.52, 0.96, sin(i.worldPos.z * 0.85 + t * 1.75 + sin(i.worldPos.x * 0.14)));
                col = lerp(col, float3(0.95, 0.88, 0.84), shore * surfBand * 0.65);

                float dist = length(i.worldPos.xz - _WorldSpaceCameraPos.xz);
                col = lerp(col, float3(0.84, 0.64, 0.64), smoothstep(65.0, 180.0, dist));
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
}
