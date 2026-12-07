Shader "AiBA/ChristmasPineNeedle"
{
    // GRK-20 exclusive: double-sided opaque lit spruce for procedural needle sprigs.
    Properties
    {
        _Color ("Color", Color) = (0.16, 0.34, 0.24, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        LOD 150

        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows
        #pragma target 3.0

        fixed4 _Color;

        struct Input
        {
            float4 color : COLOR;
        };

        void surf(Input IN, inout SurfaceOutput o)
        {
            o.Albedo = _Color.rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
