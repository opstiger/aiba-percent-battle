Shader "AiBA/PuddleRipple"
{
    // GRK-21 exclusive · flowerCourt puddle liquid with procedural ripple normals.
    // Composes with GRK-12 quads; NOT a second puddle controller. Not waterGLSL/SSR.
    Properties
    {
        _Color ("Tint", Color) = (0.42, 0.58, 0.72, 0.78)
        _RippleStrength ("Ripple Strength", Range(0, 3)) = 1.8
        _RippleSpeed ("Ripple Speed", Range(0, 8)) = 2.4
        _RippleScale ("Ripple Scale", Range(0.5, 32)) = 10.0
        _Wet ("Wet", Range(0, 1)) = 1.0
        _Rain ("Rain", Range(0, 1)) = 0.5
        _FresnelPower ("Fresnel Power", Range(0.5, 6)) = 2.0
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
            float _RippleStrength;
            float _RippleSpeed;
            float _RippleScale;
            float _Wet;
            float _Rain;
            float _FresnelPower;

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

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            // Multi-drop concentric rings. Amplitude tuned so still frames read as ripples.
            float rippleHeight(float2 p, float t)
            {
                float2 c1 = float2(0.12, -0.08);
                float2 c2 = float2(-0.16, 0.12);
                float2 c3 = float2(0.02, 0.18);
                float r1 = length(p - c1);
                float r2 = length(p - c2);
                float r3 = length(p - c3);
                float s = _RippleScale;
                float sp = _RippleSpeed;
                float w1 = sin(r1 * s - t * sp);
                float w2 = sin(r2 * (s * 1.35) - t * (sp * 0.8) + 1.9);
                float w3 = sin(r3 * (s * 0.9) - t * (sp * 1.25) + 3.4);
                // Harder crests for mobile still readability
                float crest = pow(abs(w1), 0.65) * sign(w1) * 0.55
                            + pow(abs(w2), 0.65) * sign(w2) * 0.30
                            + pow(abs(w3), 0.65) * sign(w3) * 0.25;
                float rim = saturate(1.0 - length(p) * 1.7);
                return crest * rim;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float t = _Time.y;
                float h = rippleHeight(p, t);

                float eps = 0.006;
                float hx = rippleHeight(p + float2(eps, 0), t) - h;
                float hz = rippleHeight(p + float2(0, eps), t) - h;
                float bump = _RippleStrength * (0.9 + 1.2 * _Rain) * (0.5 + 0.5 * _Wet);
                float3 nRipple = normalize(float3(-hx * bump, 1.0, -hz * bump));

                float3 nBase = normalize(i.worldNormal);
                float3 n = normalize(lerp(nBase, nRipple, saturate(0.6 + 0.4 * _Wet)));

                float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
                float ndotv = saturate(abs(dot(n, viewDir)));
                float fres = pow(1.0 - ndotv, _FresnelPower);

                float3 lightDir = normalize(float3(0.18, 0.95, 0.22));
                float3 halfVec = normalize(lightDir + viewDir);
                float spec = pow(saturate(dot(n, halfVec)), 28.0) * (0.4 + 0.6 * _Wet);

                // High-contrast ring bands (dark trough / bright crest) — still-frame readable.
                float ring = saturate(0.5 + 0.5 * h);
                float trough = saturate(0.5 - 0.5 * h);
                fixed3 deep = fixed3(0.22, 0.38, 0.48);
                fixed3 crestCol = fixed3(0.78, 0.92, 1.0);
                fixed3 baseCol = lerp(_Color.rgb * 0.85, _Color.rgb * 1.1, fres);
                fixed3 rgb = lerp(baseCol, deep, trough * (0.55 + 0.35 * _Wet));
                rgb = lerp(rgb, crestCol, ring * (0.45 + 0.40 * _Rain) * _Wet);
                rgb += fixed3(0.90, 0.96, 1.0) * spec * (0.55 + 0.55 * _Rain);

                float ellipse = saturate(1.0 - pow(length(p * float2(1.0, 1.25)), 1.9));
                float a = _Color.a * saturate(0.45 + 0.55 * _Wet) * ellipse;
                a *= (0.70 + 0.25 * fres + 0.20 * spec + 0.15 * abs(h));
                a = saturate(a);

                return fixed4(rgb, a);
            }
            ENDCG
        }
    }
    Fallback Off
}
