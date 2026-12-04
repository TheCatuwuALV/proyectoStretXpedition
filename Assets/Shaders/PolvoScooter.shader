Shader "StreetXpedition/PolvoScooter"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half Borde(float2 punto, float2 centro, float radio)
            {
                return 1.0h - smoothstep(radio * 0.35, radio, length(punto - centro));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 punto = input.uv * 2.0 - 1.0;
                half nube = Borde(punto, float2(-0.10, -0.10), 0.81);
                nube = max(nube, Borde(punto, float2(0.37, 0.08), 0.53) * 0.83h);
                nube = max(nube, Borde(punto, float2(-0.13, 0.45), 0.50) * 0.74h);
                half granos = Borde(punto, float2(0.60, 0.56), 0.15) * 0.52h;
                granos = max(granos, Borde(punto, float2(-0.60, 0.39), 0.14) * 0.52h);
                half silueta = max(nube, granos);
                return half4(input.color.rgb, input.color.a * silueta);
            }
            ENDHLSL
        }
    }
}
