Shader "TerraIncognita/HexGridOverlay"
{
    Properties
    {
        _Color ("Grid Color", Color) = (0.18, 0.25, 0.2, 0.24)
        _Opacity ("Overlay Opacity", Range(0, 1)) = 1.0
        _DistanceFadeStart ("Distance Fade Start", Float) = 45.0
        _DistanceFadeEnd ("Distance Fade End", Float) = 140.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+10"
        }

        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Off

            HLSLPROGRAM
            #pragma vertex GridVertex
            #pragma fragment GridFragment
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Opacity;
                float _DistanceFadeStart;
                float _DistanceFadeEnd;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half fogFactor : TEXCOORD1;
            };

            Varyings GridVertex(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 GridFragment(Varyings input) : SV_Target
            {
                float cameraDistance = distance(_WorldSpaceCameraPos, input.positionWS);
                half distanceFade = 1.0h - (half)smoothstep(_DistanceFadeStart, max(_DistanceFadeEnd, _DistanceFadeStart + 0.01), cameraDistance);
                half4 color = _Color;
                color.a *= _Opacity * distanceFade;
                color.rgb = MixFog(color.rgb, input.fogFactor);
                return color;
            }
            ENDHLSL
        }
    }
}
