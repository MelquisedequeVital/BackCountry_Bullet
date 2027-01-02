// Cone de luz visível dos postes: transparente, sem peso de sombra, e some nas bordas em vez de cortar reto.
Shader "Backcountry/Facho de Luz"
{
    Properties
    {
        [HDR] _BaseColor("Cor", Color) = (1, 0.86, 0.5, 0.5)
        _Suavidade("Suavidade da borda", Range(0.5, 6)) = 2
        _Perto("Some a esta distância / inteiro a esta (m)", Vector) = (4, 14, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Suavidade;
                float4 _Perto;
            CBUFFER_END

            struct Entrada { float4 posicao : POSITION; float3 normal : NORMAL; half4 cor : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Saida { float4 posicao : SV_POSITION; float3 normal : TEXCOORD0; float3 mundo : TEXCOORD1; half4 cor : COLOR; UNITY_VERTEX_OUTPUT_STEREO };

            Saida Vert(Entrada e)
            {
                Saida s;
                UNITY_SETUP_INSTANCE_ID(e);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(s);
                s.mundo = TransformObjectToWorld(e.posicao.xyz);
                s.posicao = TransformWorldToHClip(s.mundo);
                s.normal = TransformObjectToWorldNormal(e.normal);
                s.cor = e.cor;
                return s;
            }

            half4 Frag(Saida s) : SV_Target
            {
                half frente = saturate(dot(normalize(s.normal), normalize(GetWorldSpaceViewDir(s.mundo))));
                // De perto o cone some: na conversa ele não pode embaçar o rosto do personagem
                half longe = smoothstep(_Perto.x, _Perto.y, distance(_WorldSpaceCameraPos, s.mundo));
                return half4(_BaseColor.rgb, saturate(_BaseColor.a * s.cor.a * longe * pow(frente, _Suavidade)));
            }
            ENDHLSL
        }
    }
}
