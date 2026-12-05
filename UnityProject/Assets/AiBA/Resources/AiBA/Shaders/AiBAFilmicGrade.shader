Shader "Hidden/AiBA/FilmicGrade"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _Exposure ("Exposure", Float) = 1.0
        _Saturation ("Saturation", Float) = 0.94
        _Vignette ("Vignette", Float) = 0.10
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Exposure;
            float _Saturation;
            float _Vignette;

            // Exact Three.js r187 RRTAndODTFit / ACESFilmicToneMapping approximation
            float3 ACESFilmic(float3 x)
            {
                const float a = 2.51;
                const float b = 0.03;
                const float c = 2.43;
                const float d = 0.59;
                const float e = 0.14;
                return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float3 col = tex2D(_MainTex, i.uv).rgb;
                // Convert sRGB -> Linear, apply Three.js ACESFilmic + exposure, convert back to sRGB
                float3 lin = pow(max(col, 0.0), 2.2) * _Exposure;
                lin = ACESFilmic(lin);
                float3 srgb = pow(max(lin, 0.0), 1.0 / 2.2);

                // Subtle filmic saturation balance
                float luma = dot(srgb, float3(0.2126, 0.7152, 0.0722));
                srgb = lerp(float3(luma, luma, luma), srgb, _Saturation);

                // Subtle broadcast vignette matching Web grade.js
                float2 d = i.uv - 0.5;
                float vig = 1.0 - dot(d, d) * _Vignette;
                srgb *= saturate(vig);

                return fixed4(srgb, 1.0);
            }
            ENDCG
        }
    }
}
