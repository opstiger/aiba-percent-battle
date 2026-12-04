Shader "AiBA/CourtPlanarReflectionOverlay"
{
    Properties
    {
        _ReflectionTex ("Planar Reflection Tex", 2D) = "black" {}
        _Strength ("Reflection Strength", Range(0, 1)) = 0.48
        _WarmTint ("Warm Maple Tint", Color) = (1.0, 0.93, 0.82, 1.0)
        _BlurSpread ("Wood Grain Blur", Range(0, 0.012)) = 0.0032
    }
    SubShader
    {
        Tags
        {
            "Queue" = "Transparent-10"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _ReflectionTex;
            float _Strength;
            fixed4 _WarmTint;
            float _BlurSpread;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 screenPos : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.screenPos = ComputeScreenPos(o.pos);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Exact 1:1 concept of src/rendering/floor-reflect.js:
                // Sample mirrored reflection texture with subtle anisotropic wood-grain blur + Fresnel boost.
                float2 suv = i.screenPos.xy / max(0.0001, i.screenPos.w);
                float2 ruv = float2(suv.x, 1.0 - suv.y);

                float b = _BlurSpread;
                fixed4 c0 = tex2D(_ReflectionTex, ruv);
                fixed4 c1 = tex2D(_ReflectionTex, ruv + float2(0.0, b * 1.4));
                fixed4 c2 = tex2D(_ReflectionTex, ruv - float2(0.0, b * 1.4));
                fixed4 c3 = tex2D(_ReflectionTex, ruv + float2(b * 0.6, 0.0));
                fixed4 c4 = tex2D(_ReflectionTex, ruv - float2(b * 0.6, 0.0));
                fixed4 refl = c0 * 0.36 + (c1 + c2) * 0.22 + (c3 + c4) * 0.10;

                float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
                float ndotv = saturate(viewDir.y);
                float fresnel = lerp(0.32, 0.88, pow(1.0 - ndotv, 2.2));

                float dist = length(_WorldSpaceCameraPos - i.worldPos);
                float distFade = 1.0 - smoothstep(10.0, 22.0, dist);

                // Only reflect lit/bright subjects (players, hoop, shot clock, lightboxes) so dark arena stands never darken the maple wood
                float luma = dot(refl.rgb, float3(0.299, 0.587, 0.114));
                float brightMask = smoothstep(0.11, 0.36, luma);

                fixed4 col = fixed4(refl.rgb * _WarmTint.rgb, saturate(refl.a * _Strength * fresnel * distFade * brightMask));
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
