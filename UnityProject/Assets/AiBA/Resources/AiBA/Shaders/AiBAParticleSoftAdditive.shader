// Wave 1 P0 follow-up (build 41 simulator: bright magenta square plates).
// Packaged under Resources so iOS player builds always include it. Built-in
// "Legacy Shaders/Particles/Additive" / "Particles/Standard Unlit" /
// "Unlit/Transparent" and all URP particle shaders are NOT shipped (build 41 log),
// so runtime Shader.Find on them yields no usable program and billboards render
// as the magenta error shader.
// Multiplies particle vertex colour (ParticleSystem startColor / colorOverLifetime).
Shader "AiBA/ParticleSoftAdditive"
{
    Properties
    {
        _MainTex ("Particle Texture", 2D) = "white" {}
        _TintColor ("Tint Color", Color) = (0.5, 0.5, 0.5, 0.5)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Lighting Off
        Fog { Mode Off }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _TintColor;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Legacy Particles/Additive convention: 2x tint * vertex colour * texture.
                fixed4 col = 2.0f * i.color * _TintColor * tex2D(_MainTex, i.uv);
                return col;
            }
            ENDCG
        }
    }
    Fallback Off
}
