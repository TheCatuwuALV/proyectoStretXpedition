Shader "StreetXpedition/SenalDistrito"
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

            struct Datos
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
            };

            struct Salida
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
            };

            Salida Vert(Datos datos)
            {
                Salida salida;
                salida.positionCS = TransformObjectToHClip(datos.positionOS);
                salida.color = datos.color;
                return salida;
            }

            half4 Frag(Salida entrada) : SV_Target
            {
                return half4(entrada.color.rgb * 1.6h, entrada.color.a);
            }
            ENDHLSL
        }
    }
}
