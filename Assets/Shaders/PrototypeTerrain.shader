Shader "TerraIncognita/PrototypeTerrain"
{
    Properties
    {
        _Level1Color ("Land", Color) = (0.24, 0.39, 0.19, 1)
        _RockColor ("Rock", Color) = (0.31, 0.3, 0.27, 1)
        _SandColor ("Shore", Color) = (0.68, 0.59, 0.38, 1)
        _RiverColor ("River", Color) = (0.13, 0.38, 0.48, 1)
        _NoiseScale ("Noise Scale", Float) = 24
        _NoiseStrength ("Noise Strength", Range(0, 1)) = 0.22
        _SlopeStart ("Rock Slope Start", Range(0, 1)) = 0.24
        _SlopeEnd ("Rock Slope End", Range(0, 1)) = 0.68
        _ContourInterval ("Contour Interval", Float) = 8
        _ContourStrength ("Contour Strength", Range(0, 1)) = 0.16
        _WorldWidth ("World Width", Float) = 1024
        _BiomeDebugView ("Biome Debug View", Float) = 0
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
                half4 _RockColor;
                half4 _SandColor;
                half4 _RiverColor;
                float _NoiseScale;
                half _NoiseStrength;
                half _SlopeStart;
                half _SlopeEnd;
                float _ContourInterval;
                half _ContourStrength;
                float _WorldWidth;
                float _BiomeDebugView;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float4 climateData : TEXCOORD1;
                float4 biomeColor : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                half fogFactor : TEXCOORD2;
                float4 shadowCoord : TEXCOORD3;
                half4 climateData : TEXCOORD4;
                half4 biomeColor : TEXCOORD5;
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

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positions = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.climateData = input.climateData;
                output.biomeColor = input.biomeColor;
                output.fogFactor = ComputeFogFactor(positions.positionCS.z);
                output.shadowCoord = TransformWorldToShadowCoord(positions.positionWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normalWS = normalize(input.normalWS);
                half slope = 1.0h - saturate(normalWS.y);
                Light mainLight = GetMainLight(input.shadowCoord);
                half diffuse = saturate(dot(normalWS, mainLight.direction));
                half3 ambientLighting = SampleSH(normalWS) * 0.7h;
                half3 directLighting = mainLight.color *
                    (0.12h + 0.88h * diffuse) *
                    mainLight.shadowAttenuation;
                half slopeOcclusion = 1.0h -
                    smoothstep(0.3h, 0.85h, slope) * 0.16h;
                half3 lighting = (ambientLighting + directLighting) *
                                 slopeOcclusion;
                half3 viewDirectionWS =
                    SafeNormalize(GetWorldSpaceViewDir(input.positionWS));

                if (_BiomeDebugView > 0.5)
                {
                    half3 debugColor;
                    if (_BiomeDebugView < 1.5)
                    {
                        debugColor = lerp(
                            half3(0.92, 0.34, 0.16),
                            half3(0.12, 0.32, 0.82),
                            saturate(input.climateData.x));
                    }
                    else if (_BiomeDebugView < 2.5)
                    {
                        debugColor = lerp(
                            half3(0.12, 0.28, 0.82),
                            half3(0.92, 0.27, 0.12),
                            saturate(input.climateData.y));
                    }
                    else if (_BiomeDebugView < 3.5)
                    {
                        debugColor = lerp(
                            half3(0.68, 0.48, 0.24),
                            half3(0.12, 0.68, 0.36),
                            saturate(input.climateData.z));
                    }
                    else
                    {
                        debugColor = input.biomeColor.rgb;
                    }

                    half3 debugHalfDirectionWS =
                        SafeNormalize(mainLight.direction + viewDirectionWS);
                    half debugSpecular = pow(
                        saturate(dot(normalWS, debugHalfDirectionWS)),
                        32.0h) *
                        lerp(0.015h, 0.07h, slope) *
                        mainLight.shadowAttenuation;
                    debugColor = debugColor * lighting +
                                 mainLight.color * debugSpecular;
                    debugColor = MixFog(debugColor, input.fogFactor);
                    return half4(debugColor, 1.0h);
                }

                half3 color = lerp(_Level1Color.rgb, input.biomeColor.rgb, 0.8h);
                color = lerp(color, _RiverColor.rgb, saturate(input.color.r));

                half noise = (half)PeriodicNoise(input.positionWS, input.positionWS.x);
                color *= 1.0h + (noise - 0.5h) * _NoiseStrength;

                half rockBlend = smoothstep(_SlopeStart, max(_SlopeStart + 0.01h, _SlopeEnd), slope);
                color = lerp(color, _RockColor.rgb, rockBlend);
                color = lerp(color, _SandColor.rgb, saturate(input.color.b));

                float contourInterval = max(_ContourInterval, 0.1);
                float heightPhase = frac(input.positionWS.y / contourInterval);
                float contourDistance = min(heightPhase, 1.0 - heightPhase);
                half contour = 1.0h - smoothstep(0.012, 0.045, contourDistance);
                color *= 1.0h - contour * _ContourStrength;

                half3 halfDirectionWS =
                    SafeNormalize(mainLight.direction + viewDirectionWS);
                half specular = pow(
                    saturate(dot(normalWS, halfDirectionWS)),
                    32.0h) *
                    lerp(0.015h, 0.07h, rockBlend) *
                    mainLight.shadowAttenuation;
                color = color * lighting + mainLight.color * specular;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
