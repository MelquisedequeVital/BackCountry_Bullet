// Luminária redonda de tecido acesa por dentro: clara no meio (onde está a lâmpada), mais escura na borda
// e com gomos horizontais leves. Não recebe luz nem sombra: a cor já é o brilho dela.
// Usa só a direção da superfície (normal), então não precisa de UV e funciona com objetos estáticos.
Shader "BackCountry/Luminaria de Tecido"
{
    Properties
    {
        [MainColor] _BaseColor("Cor do tecido", Color) = (1, 0.5, 0.2, 1)
        _CorDaLampada("Cor da lâmpada", Color) = (1, 0.85, 0.6, 1)
        _Centro("Brilho no meio", Range(0, 3)) = 1.4
        _Borda("Brilho na borda", Range(0, 1)) = 0.28
        _Mistura("Quanto a lâmpada clareia o meio", Range(0, 1)) = 0.3
        _Gomos("Número de gomos", Range(0, 30)) = 11
        _ForcaDosGomos("Força dos gomos", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _CorDaLampada;
            half _Centro;
            half _Borda;
            half _Mistura;
            half _Gomos;
            half _ForcaDosGomos;
        CBUFFER_END

        struct Entrada
        {
            float4 posicao : POSITION;
            float3 normal : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Saida
        {
            float4 posicaoNaTela : SV_POSITION;
            float3 posicaoNoMundo : TEXCOORD0;
            float3 normal : TEXCOORD1;
            half neblina : TEXCOORD2;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Saida Vertice(Entrada i)
        {
            Saida o = (Saida)0;
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.posicaoNoMundo = TransformObjectToWorld(i.posicao.xyz);
            o.posicaoNaTela = TransformWorldToHClip(o.posicaoNoMundo);
            o.normal = TransformObjectToWorldNormal(i.normal);
            o.neblina = ComputeFogFactor(o.posicaoNaTela.z);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Luminaria"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma vertex Vertice
            #pragma fragment Fragmento
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            half4 Fragmento(Saida i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 v = GetWorldSpaceNormalizeViewDir(i.posicaoNoMundo);
                half frente = saturate(dot(n, v));          // 1 no meio da bola, 0 na borda
                half meio = frente * frente;

                // Gomos: sulcos finos de cima a baixo, pela altura do ponto na esfera
                float altura = asin(clamp(n.y, -1.0, 1.0)) / PI + 0.5;
                half onda = abs(sin(altura * _Gomos * PI));
                half sulco = 1.0 - _ForcaDosGomos * pow(1.0 - onda, 3.0);

                half3 tecido = lerp(_BaseColor.rgb, _CorDaLampada.rgb, meio * meio * _Mistura);
                half3 cor = tecido * lerp(_Borda, _Centro, meio) * sulco;
                return half4(MixFog(cor, i.neblina), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vertice
            #pragma fragment Fragmento
            #pragma multi_compile_instancing
            half Fragmento(Saida i) : SV_Target { return i.posicaoNaTela.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode" = "DepthNormalsOnly" }

            HLSLPROGRAM
            #pragma vertex Vertice
            #pragma fragment Fragmento
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 Fragmento(Saida i) : SV_Target
            {
                float3 n = normalize(i.normal);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = saturate(PackNormalOctQuadEncode(n) * 0.5 + 0.5);
                return half4(PackFloat2To888(oct), 0);
            #else
                return half4(n, 0);
            #endif
            }
            ENDHLSL
        }
    }
}
