Shader "TerraIncognita/PrototypeTerrain"
{
    Properties
    {
        _Level1Color ("Biome Tint", Color) = (1, 1, 1, 1)
        _RockColor ("Rock", Color) = (0.28, 0.30, 0.29, 1)
        _SandColor ("Sand", Color) = (0.67, 0.55, 0.36, 1)
        _RiverColor ("River", Color) = (0.12, 0.32, 0.40, 1)
        _SnowColor ("Snow", Color) = (0.78, 0.84, 0.88, 1)
        _NoiseScale ("Macro Detail Scale", Float) = 64
        _NoiseStrength ("Macro Color Variation", Range(0, 0.5)) = 0.14
        _DetailScale ("Fine Detail Scale", Float) = 4.5
        _DetailStrength ("Fine Color Variation", Range(0, 0.5)) = 0.08
        _BumpStrength ("Procedural Bump Strength", Range(0, 0.5)) = 0.15
        _SlopeStart ("Rock Slope Start", Range(0, 1)) = 0.2
        _SlopeEnd ("Rock Slope End", Range(0, 1)) = 0.55
        _RockHeightStart ("Rock Elevation Start", Float) = 24
        _RockHeightBlend ("Rock Elevation Blend", Float) = 30
        _ShoreBlend ("Shore Blend", Range(0, 1)) = 0.9
        _SnowHeight ("Snow Elevation Start", Float) = 38
        _SnowHeightFade ("Snow Elevation Fade", Float) = 12
        _SnowTempStart ("Snow Temperature Start", Range(0, 1)) = 0.18
        _SnowTempEnd ("Snow Temperature End", Range(0, 1)) = 0.45
        _DrySmoothness ("Dry Surface Smoothness", Range(0, 1)) = 0.12
        _WetSmoothness ("Wet Surface Smoothness", Range(0, 1)) = 0.42
        _WetnessStrength ("Climate Wetness", Range(0, 1)) = 0.65
        _OcclusionStrength ("Procedural Occlusion", Range(0, 1)) = 0.18
        _ContourInterval ("Contour Interval", Float) = 8
        _ContourStrength ("Contour Strength", Range(0, 1)) = 0
        _WorldWidth ("World Width", Float) = 1024
        _BiomeDebugView ("Biome Debug View", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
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
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex TerrainVertex
            #pragma fragment TerrainFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Level1Color;
                half4 _RockColor;
                half4 _SandColor;
                half4 _RiverColor;
                half4 _SnowColor;
                float _NoiseScale;
                half _NoiseStrength;
                float _DetailScale;
                half _DetailStrength;
                half _BumpStrength;
                half _SlopeStart;
                half _SlopeEnd;
                float _RockHeightStart;
                float _RockHeightBlend;
                half _ShoreBlend;
                float _SnowHeight;
                float _SnowHeightFade;
                half _SnowTempStart;
                half _SnowTempEnd;
                half _DrySmoothness;
                half _WetSmoothness;
                half _WetnessStrength;
                half _OcclusionStrength;
                float _ContourInterval;
                half _ContourStrength;
                float _WorldWidth;
                half _BiomeDebugView;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float4 climateData : TEXCOORD1;
                float4 biomeColor : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float4 color : TEXCOORD2;
                float4 climateData : TEXCOORD3;
                half3 biomeColor : TEXCOORD4;
                half fogFactor : TEXCOORD5;
                float4 shadowCoord : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 value)
            {
                value = frac(value * float2(0.1031, 0.1030));
                value += dot(value, value.yx + 33.33);
                return frac((value.x + value.y) * value.x);
            }

            float PeriodicNoise(float3 positionWS, float scale)
            {
                float width = max(_WorldWidth, 1.0);
                float safeScale = max(scale, 0.01);
                float periodCells = max(round(width / safeScale), 1.0);
                float2 noisePosition = float2(
                    frac(positionWS.x / width) * periodCells,
                    positionWS.z / safeScale);
                float2 cell = floor(noisePosition);
                float2 blend = frac(noisePosition);
                blend = blend * blend * (3.0 - 2.0 * blend);
                float wrappedCellX = fmod(cell.x, periodCells);
                float wrappedNextCellX = fmod(cell.x + 1.0, periodCells);

                float lower = lerp(
                    Hash21(float2(wrappedCellX, cell.y)),
                    Hash21(float2(wrappedNextCellX, cell.y)),
                    blend.x);
                float upper = lerp(
                    Hash21(float2(wrappedCellX, cell.y + 1.0)),
                    Hash21(float2(wrappedNextCellX, cell.y + 1.0)),
                    blend.x);
                return lerp(lower, upper, blend.y);
            }

            Varyings TerrainVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.climateData = input.climateData;
                output.biomeColor = input.biomeColor.rgb;
                output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);
                output.shadowCoord = TransformWorldToShadowCoord(positionInputs.positionWS);
                return output;
            }

            half3 ApplyProceduralNormal(float3 positionWS, half3 normalWS, half detail)
            {
                float3 positionDx = ddx(positionWS);
                float3 positionDy = ddy(positionWS);
                float3 r1 = cross(positionDy, normalWS);
                float3 r2 = cross(normalWS, positionDx);
                float determinant = dot(positionDx, r1);
                float3 gradient = sign(determinant) * (ddx(detail) * r1 + ddy(detail) * r2);
                return normalize(abs(determinant) * normalWS - gradient * _BumpStrength);
            }

            half3 GetDebugColor(Varyings input)
            {
                if (_BiomeDebugView < 1.5h)
                {
                    half latitude = saturate(input.climateData.x);
                    return lerp(half3(0.18h, 0.52h, 0.24h), half3(0.86h, 0.82h, 0.68h), latitude);
                }

                if (_BiomeDebugView < 2.5h)
                {
                    half temperature = saturate(input.climateData.y);
                    return lerp(half3(0.12h, 0.24h, 0.72h), half3(0.88h, 0.27h, 0.12h), temperature);
                }

                if (_BiomeDebugView < 3.5h)
                {
                    half humidity = saturate(input.climateData.z);
                    return lerp(half3(0.72h, 0.58h, 0.35h), half3(0.08h, 0.46h, 0.22h), humidity);
                }

                return input.biomeColor.rgb;
            }

            half4 TerrainFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 geometricNormal = normalize(input.normalWS);
                float macroNoise = PeriodicNoise(input.positionWS, _NoiseScale);
                float detailNoise = PeriodicNoise(input.positionWS, _DetailScale);
                half3 albedo = input.biomeColor * _Level1Color.rgb;
                half smoothness = _DrySmoothness;
                half occlusion = 1.0h;

                if (_BiomeDebugView > 0.5h)
                {
                    albedo = GetDebugColor(input);
                }
                else
                {
                    float macroVariation = (macroNoise - 0.5) * 2.0 * _NoiseStrength;
                    float detailVariation = (detailNoise - 0.5) * 2.0 * _DetailStrength;
                    albedo *= max(0.55, 1.0 + macroVariation + detailVariation);

                    half slope = 1.0h - saturate(geometricNormal.y);
                    half slopeRock = smoothstep(_SlopeStart, max(_SlopeEnd, _SlopeStart + 0.001h), slope);
                    half elevationRock = smoothstep(
                        _RockHeightStart,
                        _RockHeightStart + max(_RockHeightBlend, 0.01),
                        input.positionWS.y) * 0.35h;
                    half rockBlend = saturate(max(slopeRock, elevationRock));
                    half3 rockAlbedo = _RockColor.rgb * lerp(0.82h, 1.12h, detailNoise);
                    albedo = lerp(albedo, rockAlbedo, rockBlend);
                    smoothness = lerp(smoothness, _DrySmoothness * 0.7h, rockBlend);

                    half shoreBlend = saturate(input.color.b) * _ShoreBlend;
                    half3 sandAlbedo = _SandColor.rgb * lerp(0.9h, 1.08h, macroNoise);
                    albedo = lerp(albedo, sandAlbedo, shoreBlend);

                    half riverBlend = saturate(input.color.r);
                    albedo = lerp(albedo, _RiverColor.rgb * lerp(0.88h, 1.08h, detailNoise), riverBlend);
                    smoothness = lerp(smoothness, 0.28h, riverBlend);

                    half temperatureSnow = 1.0h - smoothstep(
                        _SnowTempStart,
                        max(_SnowTempEnd, _SnowTempStart + 0.001h),
                        input.climateData.y);
                    half elevationSnow = smoothstep(
                        _SnowHeight,
                        _SnowHeight + max(_SnowHeightFade, 0.01),
                        input.positionWS.y);
                    half snowBlend = saturate(max(temperatureSnow * 0.82h, elevationSnow * 0.9h));
                    albedo = lerp(albedo, _SnowColor.rgb * lerp(0.96h, 1.04h, macroNoise), snowBlend);
                    smoothness = lerp(smoothness, 0.22h, snowBlend);

                    half wetness = saturate(input.climateData.z * input.climateData.w * _WetnessStrength);
                    albedo *= lerp(1.0h, 0.88h, wetness);
                    smoothness = lerp(smoothness, _WetSmoothness, wetness);
                    occlusion = lerp(1.0h, 0.82h, saturate((1.0h - detailNoise) * _OcclusionStrength));

                    if (_ContourStrength > 0.001h && _ContourInterval > 0.01)
                    {
                        float contour = abs(frac(input.positionWS.y / _ContourInterval) - 0.5);
                        float contourLine = 1.0 - smoothstep(0.47, 0.495, contour);
                        albedo *= 1.0h - contourLine * _ContourStrength;
                    }
                }

                half3 normalWS = ApplyProceduralNormal(input.positionWS, geometricNormal, detailNoise);
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = input.shadowCoord;
                inputData.fogCoord = input.fogFactor;
                inputData.vertexLighting = VertexLighting(input.positionWS, normalWS);
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = 0.0h;
                surfaceData.specular = half3(0.04h, 0.04h, 0.04h);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = occlusion;
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.alpha = 1.0h;
                surfaceData.clearCoatMask = 0.0h;
                surfaceData.clearCoatSmoothness = 0.0h;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
