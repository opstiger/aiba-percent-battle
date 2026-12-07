Shader "AiBA/FlagshipFloorGlossOverlay"
{
    Properties
    {
        _Color ("Tint", Color) = (0.85, 0.92, 1.0, 0.25)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.worldNormal);
                float3 v = normalize(_WorldSpaceCameraPos - i.worldPos);
                // Soft Fresnel sheen — wet film / frost micro-glow without an extra reflection RT.
                float fres = pow(1.0 - saturate(abs(dot(n, v))), 1.6);
                float grazing = saturate(1.0 - abs(v.y));
                // Base film remains visible even from near-zenith (mobile wet-court cue).
                float a = saturate(_Color.a * (0.55 + 0.70 * fres + 0.45 * grazing));
                fixed3 rgb = _Color.rgb * (0.78 + 0.40 * fres + 0.18 * grazing);
                return fixed4(rgb, a);
            }
            ENDCG
        }
    }
    Fallback Off
}
