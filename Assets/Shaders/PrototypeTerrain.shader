Shader "TerraIncognita/PrototypeTerrain"
{
    Properties
    {
        _Level1Color ("Level 1", Color) = (0.24, 0.39, 0.19, 1)
        _Level2Color ("Level 2", Color) = (0.38, 0.43, 0.2, 1)
        _Level3Color ("Level 3", Color) = (0.48, 0.38, 0.23, 1)
        _Level4Color ("Level 4", Color) = (0.55, 0.52, 0.43, 1)
        _RockColor ("Rock", Color) = (0.31, 0.3, 0.27, 1)
        _SandColor ("Shore", Color) = (0.68, 0.59, 0.38, 1)
        _RampColor ("Ramp", Color) = (0.72, 0.53, 0.29, 1)
        _NoiseScale ("Noise Scale", Float) = 24
        _NoiseStrength ("Noise Strength", Range(0, 1)) = 0.22
        _SlopeStart ("Rock Slope Start", Range(0, 1)) = 0.24
        _SlopeEnd ("Rock Slope End", Range(0, 1)) = 0.68
        _ContourInterval ("Contour Interval", Float) = 8
        _ContourStrength ("Contour Strength", Range(0, 1)) = 0.16
        _WorldWidth ("World Width", Float) = 1024
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Level1Color;
                half4 _Level2Color;
                half4 _Level3Color;
                half4 _Level4Color;
                half4 _RockColor;
                half4 _SandColor;
                half4 _RampColor;
                float _NoiseScale;
                half _NoiseStrength;
                half _SlopeStart;
                half _SlopeEnd;
                float _ContourInterval;
                half _ContourStrength;
                float _WorldWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                half fogFactor : TEXCOORD2;
                float4 shadowCoord : TEXCOORD3;
            };

            float Hash31(float3 samplePosition)
            {
                samplePosition = frac(samplePosition * 0.1031);
                samplePosition += dot(
                    samplePosition,
                    samplePosition.yzx + 33.33);
                return frac(
                    (samplePosition.x + samplePosition.y) * samplePosition.z);
            }

            float PeriodicNoise(float3 position, float worldX)
            {
                float width = max(_WorldWidth, 1.0);
                float theta = worldX * (6.28318530718 / width);
                float scale = max(_NoiseScale, 0.1);
                float radius = width / (6.28318530718 * scale);
                float3 samplePosition = float3(
                    cos(theta) * radius + radius,
                    sin(theta) * radius + radius,
                    position.z / scale);

                float3 cell = floor(samplePosition);
                float3 blend = frac(samplePosition);
                blend = blend * blend * (3.0 - 2.0 * blend);

                float n000 = Hash31(cell);
                float n100 = Hash31(cell + float3(1, 0, 0));
                float n010 = Hash31(cell + float3(0, 1, 0));
                float n110 = Hash31(cell + float3(1, 1, 0));
                float n001 = Hash31(cell + float3(0, 0, 1));
                float n101 = Hash31(cell + float3(1, 0, 1));
                float n011 = Hash31(cell + float3(0, 1, 1));
                float n111 = Hash31(cell + float3(1, 1, 1));

                float lower = lerp(
                    lerp(n000, n100, blend.x),
                    lerp(n010, n110, blend.x),
                    blend.y);
                float upper = lerp(
                    lerp(n001, n101, blend.x),
                    lerp(n011, n111, blend.x),
                    blend.y);
                return lerp(lower, upper, blend.z);
            }

            half3 GetElevationColor(half level)
            {
                half3 color = lerp(_Level1Color.rgb, _Level2Color.rgb, saturate(level * 3.0));
                color = lerp(color, _Level3Color.rgb, saturate((level - 0.3333) * 3.0));
                return lerp(color, _Level4Color.rgb, saturate((level - 0.6667) * 3.0));
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(positions.positionCS.z);
                output.shadowCoord = TransformWorldToShadowCoord(positions.positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normalWS = normalize(input.normalWS);
                half3 color = GetElevationColor(input.color.r);

                half noise = (half)PeriodicNoise(input.positionWS, input.positionWS.x);
                color *= 1.0h + (noise - 0.5h) * _NoiseStrength;

                half slope = 1.0h - saturate(normalWS.y);
                half rockBlend = smoothstep(_SlopeStart, max(_SlopeStart + 0.01h, _SlopeEnd), slope);
                color = lerp(color, _RockColor.rgb, rockBlend);
                color = lerp(color, _SandColor.rgb, saturate(input.color.b));
                color = lerp(color, _RampColor.rgb, saturate(input.color.g) * 0.78h);

                float contourInterval = max(_ContourInterval, 0.1);
                float heightPhase = frac(input.positionWS.y / contourInterval);
                float contourDistance = min(heightPhase, 1.0 - heightPhase);
                half contour = 1.0h - smoothstep(0.012, 0.045, contourDistance);
                color *= 1.0h - contour * _ContourStrength;

                Light mainLight = GetMainLight(input.shadowCoord);
                half diffuse = saturate(dot(normalWS, mainLight.direction));
                half3 lighting = SampleSH(normalWS) +
                                 mainLight.color * (0.22h + 0.78h * diffuse) *
                                 mainLight.shadowAttenuation;
                color *= lighting;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
