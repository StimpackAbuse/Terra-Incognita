Shader "TerraIncognita/PrototypeTerrain"
{
    Properties
    {
        _Level1Color ("Biome Tint", Color) = (1, 1, 1, 1)
        _RockColor ("Rock Texture Tint", Color) = (1, 1, 1, 1)
        _SandColor ("Sand Texture Tint", Color) = (1, 1, 1, 1)
        _RiverColor ("Riverbank Texture Tint", Color) = (1, 1, 1, 1)
        _SnowColor ("Snow Texture Tint", Color) = (1, 1, 1, 1)
        _SeabedColor ("Shallow Seabed Tint", Color) = (0.78, 0.90, 0.88, 1)
        _SeabedDeepColor ("Deep Seabed Tint", Color) = (0.20, 0.40, 0.48, 1)
        [NoScaleOffset] _GrasslandTex ("Grassland", 2D) = "white" {}
        [NoScaleOffset] _PlainsTex ("Plains", 2D) = "white" {}
        [NoScaleOffset] _DesertTex ("Desert", 2D) = "white" {}
        [NoScaleOffset] _SavannaTex ("Savanna", 2D) = "white" {}
        [NoScaleOffset] _RainforestTex ("Tropical Rainforest", 2D) = "white" {}
        [NoScaleOffset] _TemperateForestTex ("Temperate Forest", 2D) = "white" {}
        [NoScaleOffset] _BorealForestTex ("Boreal Forest", 2D) = "white" {}
        [NoScaleOffset] _TundraTex ("Tundra", 2D) = "white" {}
        [NoScaleOffset] _WetlandTex ("Wetland", 2D) = "white" {}
        [NoScaleOffset] _MountainRockTex ("Mountain Rock", 2D) = "white" {}
        [NoScaleOffset] _AlpineTex ("Alpine", 2D) = "white" {}
        [NoScaleOffset] _RockyHillsTex ("Rocky Hills", 2D) = "white" {}
        [NoScaleOffset] _SnowTex ("Snow", 2D) = "white" {}
        [NoScaleOffset] _SandCoastTex ("Sand / Coast", 2D) = "white" {}
        [NoScaleOffset] _WetRiverbankTex ("Wet Riverbank", 2D) = "white" {}
        [NoScaleOffset] _SeabedTex ("Underwater Seabed", 2D) = "white" {}
        _BiomeTextureScale ("Biome Texture World Scale", Float) = 0.08
        _SeabedTextureScale ("Seabed Texture World Scale", Float) = 0.14
        _SeabedTransitionHeight ("Seabed Waterline Height", Float) = 0.0
        _SeabedTransitionWidth ("Seabed Waterline Blend Width", Range(0.005, 0.25)) = 0.032
        _SeabedDepthFade ("Seabed Depth Darkening Distance", Range(0.05, 1.5)) = 0.34
        _WetShoreHeight ("Wet Shoreline Band Height", Range(0.01, 0.25)) = 0.065
        _WetShoreDarken ("Wet Shoreline Darkening", Range(0, 0.65)) = 0.32
        _BiomeBlendWidth ("Biome Blend Width", Range(0.01, 0.5)) = 0.22
        _ClimateBiomeBlendWidth ("Climate Biome Gradient Width", Range(0.1, 0.8)) = 0.22
        _BiomeBoundaryNoiseScale ("Biome Boundary Noise Scale", Float) = 24
        _BiomeBoundaryNoiseStrength ("Biome Boundary Noise Strength", Range(0, 0.5)) = 0.38
        _PlainsBoundaryScale ("Plains Boundary Warp Scale", Float) = 28
        _PlainsBoundaryStrength ("Plains Boundary Warp Strength", Range(0, 2)) = 0.2
        _RiverbankBlendStrength ("Riverbank Blend Strength", Range(0, 1)) = 0.24
        _NoiseScale ("Macro Detail Scale", Float) = 64
        _NoiseStrength ("Macro Color Variation", Range(0, 0.5)) = 0.14
        _DetailScale ("Fine Detail Scale", Float) = 4.5
        _DetailStrength ("Fine Color Variation", Range(0, 0.5)) = 0.08
        _BumpStrength ("Procedural Bump Strength", Range(0, 0.5)) = 0.15
        _SlopeStart ("Rock Slope Start", Range(0, 1)) = 0.2
        _SlopeEnd ("Rock Slope End", Range(0, 1)) = 0.55
        _RockHeightStart ("Rock Elevation Start", Float) = 0.95
        _RockHeightBlend ("Rock Elevation Blend", Float) = 0.45
        _AlpineHeightStart ("Alpine Elevation Start", Float) = 0.72
        _AlpineHeightBlend ("Alpine Elevation Blend", Float) = 0.38
        _MountainRidgeStart ("Mountain Ridge Start", Range(0, 1)) = 0.74
        _HillRidgeStart ("Hill Ridge Start", Range(0, 1)) = 0.60
        _ShoreBlend ("Shore Blend", Range(0, 1)) = 0.9
        _CoastalCliffBaseColor ("Coastal Cliff Base Color", Color) = (0.38, 0.31, 0.25, 1)
        _CoastalCliffHighlightColor ("Coastal Cliff Highlight Color", Color) = (0.58, 0.50, 0.41, 1)
        _CoastalCliffCreviceColor ("Coastal Cliff Crevice Color", Color) = (0.20, 0.16, 0.13, 1)
        _CoastalCliffSlopeStart ("Coastal Cliff Slope Start", Range(0.02, 0.6)) = 0.14
        _CoastalCliffSlopeEnd ("Coastal Cliff Slope End", Range(0.1, 0.85)) = 0.38
        _CoastalCliffStrataScale ("Coastal Cliff Strata Scale", Float) = 6.5
        _CoastalCliffWetHeight ("Coastal Cliff Wet Band Height", Range(0.02, 0.35)) = 0.12
        _CoastalSnowSuppression ("Coastal Snow Suppression", Range(0, 1)) = 0.85
        _SnowHeight ("Snow Elevation Start", Float) = 1.48
        _SnowHeightFade ("Snow Elevation Fade", Float) = 0.55
        _SnowTempStart ("Snow Temperature Start", Range(0, 1)) = 0.18
        _SnowTempEnd ("Snow Temperature End", Range(0, 1)) = 0.30
        _DrySmoothness ("Dry Surface Smoothness", Range(0, 1)) = 0.12
        _WetSmoothness ("Wet Surface Smoothness", Range(0, 1)) = 0.42
        _WetnessStrength ("Climate Wetness", Range(0, 1)) = 0.65
        _OcclusionStrength ("Procedural Occlusion", Range(0, 1)) = 0.18
        _ForestFloorAODarkening ("Forest Floor Darkening", Range(0, 0.65)) = 0.28
        _ForestFloorAOStrength ("Forest Floor Ambient Occlusion", Range(0, 1)) = 0.55
        _ForestFloorTint ("Forest Floor Shadow Tint", Color) = (0.76, 0.80, 0.72, 1)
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_GrasslandTex);
            SAMPLER(sampler_GrasslandTex);
            TEXTURE2D(_PlainsTex);
            TEXTURE2D(_DesertTex);
            TEXTURE2D(_SavannaTex);
            TEXTURE2D(_RainforestTex);
            TEXTURE2D(_TemperateForestTex);
            TEXTURE2D(_BorealForestTex);
            TEXTURE2D(_TundraTex);
            TEXTURE2D(_WetlandTex);
            TEXTURE2D(_MountainRockTex);
            TEXTURE2D(_AlpineTex);
            TEXTURE2D(_RockyHillsTex);
            TEXTURE2D(_SnowTex);
            TEXTURE2D(_SandCoastTex);
            TEXTURE2D(_WetRiverbankTex);
            TEXTURE2D(_SeabedTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Level1Color;
                half4 _RockColor;
                half4 _SandColor;
                half4 _RiverColor;
                half4 _SnowColor;
                half4 _SeabedColor;
                half4 _SeabedDeepColor;
                float _BiomeTextureScale;
                float _SeabedTextureScale;
                float _SeabedTransitionHeight;
                float _SeabedTransitionWidth;
                float _SeabedDepthFade;
                float _WetShoreHeight;
                half _WetShoreDarken;
                half _BiomeBlendWidth;
                half _ClimateBiomeBlendWidth;
                float _BiomeBoundaryNoiseScale;
                half _BiomeBoundaryNoiseStrength;
                float _PlainsBoundaryScale;
                half _PlainsBoundaryStrength;
                half _RiverbankBlendStrength;
                float _NoiseScale;
                half _NoiseStrength;
                float _DetailScale;
                half _DetailStrength;
                half _BumpStrength;
                half _SlopeStart;
                half _SlopeEnd;
                float _RockHeightStart;
                float _RockHeightBlend;
                float _AlpineHeightStart;
                float _AlpineHeightBlend;
                half _MountainRidgeStart;
                half _HillRidgeStart;
                half _ShoreBlend;
                half4 _CoastalCliffBaseColor;
                half4 _CoastalCliffHighlightColor;
                half4 _CoastalCliffCreviceColor;
                half _CoastalCliffSlopeStart;
                half _CoastalCliffSlopeEnd;
                float _CoastalCliffStrataScale;
                float _CoastalCliffWetHeight;
                half _CoastalSnowSuppression;
                float _SnowHeight;
                float _SnowHeightFade;
                half _SnowTempStart;
                half _SnowTempEnd;
                half _DrySmoothness;
                half _WetSmoothness;
                half _WetnessStrength;
                half _OcclusionStrength;
                half _ForestFloorAODarkening;
                half _ForestFloorAOStrength;
                half4 _ForestFloorTint;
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
                float4 surfaceData : TEXCOORD3;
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
                float4 surfaceData : TEXCOORD7;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 value)
            {
                value = frac(value * float2(0.1031, 0.1030));
                value += dot(value, value.yx + 33.33);
                return frac((value.x + value.y) * value.x);
            }

            float2 PeriodicGradient(float2 cell, float periodCells)
            {
                float wrappedCellX = fmod(cell.x, periodCells);
                if (wrappedCellX < 0.0)
                    wrappedCellX += periodCells;

                float angle = Hash21(float2(wrappedCellX, cell.y)) * 6.2831853;
                return float2(cos(angle), sin(angle));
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
                float2 local = frac(noisePosition);
                float2 blend = local * local * local *
                    (local * (local * 6.0 - 15.0) + 10.0);
                float2 lowerLeft = local;
                float2 lowerRight = local - float2(1.0, 0.0);
                float2 upperLeft = local - float2(0.0, 1.0);
                float2 upperRight = local - float2(1.0, 1.0);
                float lower = lerp(
                    dot(PeriodicGradient(cell, periodCells), lowerLeft),
                    dot(PeriodicGradient(cell + float2(1.0, 0.0), periodCells), lowerRight),
                    blend.x);
                float upper = lerp(
                    dot(PeriodicGradient(cell + float2(0.0, 1.0), periodCells), upperLeft),
                    dot(PeriodicGradient(cell + float2(1.0, 1.0), periodCells), upperRight),
                    blend.x);
                float noise = lerp(lower, upper, blend.y);
                return saturate(0.5 + noise * 0.70710678);
            }

            half3 SampleBiomeTexture(TEXTURE2D_PARAM(textureName, samplerName), float2 uv, float macroNoise)
            {
                half3 primary = SAMPLE_TEXTURE2D(textureName, samplerName, uv).rgb;
                half3 secondary = SAMPLE_TEXTURE2D(textureName, samplerName, uv * 0.43 + float2(0.37, 0.71)).rgb;
                return lerp(primary, secondary, saturate(macroNoise * 0.35h));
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
                output.surfaceData = input.surfaceData;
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
                    half slope = 1.0h - saturate(geometricNormal.y);
                    float blendWidth = max(_BiomeBlendWidth, 0.001h);
                    float blendHalfWidth = blendWidth * 0.5;
                    float climateBlendHalfWidth =
                        max(_ClimateBiomeBlendWidth, blendWidth) * 0.5;
                    float boundaryWarpScale = max(_BiomeBoundaryNoiseScale, 0.5);
                    float boundaryWarpDistance =
                        boundaryWarpScale * 1.75 * _BiomeBoundaryNoiseStrength;
                    float2 boundaryDomainWarp = float2(
                        PeriodicNoise(
                            input.positionWS + float3(-53.1, 0.0, 27.4),
                            boundaryWarpScale * 0.8) - 0.5,
                        PeriodicNoise(
                            input.positionWS + float3(36.8, 0.0, -72.6),
                            boundaryWarpScale * 0.8) - 0.5) *
                        (2.0 * boundaryWarpDistance);
                    float3 warpedBoundaryPosition = input.positionWS +
                        float3(boundaryDomainWarp.x, 0.0, boundaryDomainWarp.y);
                    float boundaryNoise = (PeriodicNoise(
                        warpedBoundaryPosition,
                        boundaryWarpScale) - 0.5) * _BiomeBoundaryNoiseStrength;
                    float detailBoundaryNoise = (PeriodicNoise(
                        warpedBoundaryPosition + float3(23.7, 0.0, 41.3),
                        max(_BiomeBoundaryNoiseScale * 0.55, 0.5)) - 0.5) *
                        _BiomeBoundaryNoiseStrength;
                    float coastBoundaryNoise = (PeriodicNoise(
                        warpedBoundaryPosition + float3(-37.1, 0.0, 13.9),
                        max(_BiomeBoundaryNoiseScale * 0.82, 0.5)) - 0.5) *
                        _BiomeBoundaryNoiseStrength;
                    float plainsWarpScale = max(_PlainsBoundaryScale, 0.5);
                    float plainsWarpDistance =
                        plainsWarpScale * 1.25 * _PlainsBoundaryStrength;
                    float2 plainsDomainWarp = float2(
                        PeriodicNoise(
                            input.positionWS + float3(17.3, 0.0, -29.1),
                            plainsWarpScale * 0.8) - 0.5,
                        PeriodicNoise(
                            input.positionWS + float3(-41.7, 0.0, 11.9),
                            plainsWarpScale * 0.8) - 0.5) *
                        (2.0 * plainsWarpDistance);
                    float3 warpedPlainsPosition = input.positionWS +
                        float3(plainsDomainWarp.x, 0.0, plainsDomainWarp.y);
                    float plainsMacroNoise = PeriodicNoise(
                        warpedPlainsPosition,
                        plainsWarpScale);
                    float plainsDetailNoise = PeriodicNoise(
                        warpedPlainsPosition + float3(61.2, 0.0, -13.7),
                        max(plainsWarpScale * 0.38, 0.5));
                    float plainsBoundaryNoise =
                        (plainsMacroNoise - 0.5) * _PlainsBoundaryStrength * 1.7 +
                        (plainsDetailNoise - 0.5) * _PlainsBoundaryStrength * 0.45;
                    half temperature = saturate(
                        input.climateData.y + boundaryNoise * 1.5);
                    half humidity = saturate(
                        input.climateData.z + detailBoundaryNoise);
                    half precipitation = saturate(
                        input.climateData.w + detailBoundaryNoise);
                    half climateMoisture = saturate((humidity + precipitation) * 0.5h);
                    half ridge = saturate(input.surfaceData.x);
                    float2 biomeUv = float2(
                        frac(input.positionWS.x / max(_WorldWidth, 1.0)) *
                            max(round(_WorldWidth * max(_BiomeTextureScale, 0.001)), 1.0),
                        input.positionWS.z * max(_BiomeTextureScale, 0.001));

                    half shoreNoiseMod = 1.0h + coastBoundaryNoise * 1.2h;
                    half shoreMask = smoothstep(
                        0.12h,
                        0.88h,
                        saturate(input.color.b * shoreNoiseMod));
                    half coastalSnowMask = smoothstep(
                        0.15h,
                        0.5h,
                        saturate(input.color.b));
                    half polarCoastFactor = smoothstep(
                        _SnowTempStart * 0.75h,
                        _SnowTempEnd,
                        temperature);
                    half tempSnow = 1.0h - smoothstep(
                        _SnowTempStart - blendHalfWidth * 0.4h,
                        _SnowTempEnd + blendHalfWidth * 0.5h,
                        temperature);
                    half heightSnow = smoothstep(
                        _SnowHeight + boundaryNoise * 0.35h,
                        _SnowHeight + max(_SnowHeightFade, 0.05h) + boundaryNoise * 0.35h,
                        input.positionWS.y);
                    // Only apply elevation snow on actual mountain/hill peaks or cool highlands,
                    // not on flat warm inland plains.
                    half glacierMask = smoothstep(0.25h, 0.75h, saturate(input.color.g));
                    half peakOrCoolMask = saturate(max(
                        smoothstep(_HillRidgeStart - 0.06h, _MountainRidgeStart + 0.04h, ridge),
                        smoothstep(0.55h, 0.22h, temperature)));
                    half snowWeight = saturate(max(
                        max(tempSnow, heightSnow * peakOrCoolMask) *
                        (1.0h - coastalSnowMask * _CoastalSnowSuppression * polarCoastFactor),
                        glacierMask));
                    half coastalCliffMask = saturate(input.color.a);
                    half coastalCliffSuppress = smoothstep(0.05h, 0.45h, coastalCliffMask);
                    // Include geometric triangle face slope so steep cliff triangles plunging into the seabed
                    // retain crisp rock shading right down through the waterline without seabed-normal dilution.
                    float3 dpdxWS = ddx(input.positionWS);
                    float3 dpdyWS = ddy(input.positionWS);
                    float3 geomNormalWS = cross(dpdyWS, dpdxWS);
                    float geomNormalLenSq = dot(geomNormalWS, geomNormalWS);
                    half faceSlope = geomNormalLenSq > 1e-10
                        ? saturate(1.0h - (half)(abs(geomNormalWS.y) * rsqrt(geomNormalLenSq)))
                        : slope;
                    half cliffFaceSlope = max(slope, faceSlope * 0.92h);
                    half coastalCliffFace = smoothstep(0.16h, 0.55h, coastalCliffMask) *
                        smoothstep(
                            _CoastalCliffSlopeStart,
                            max(_CoastalCliffSlopeEnd, _CoastalCliffSlopeStart + 0.04h),
                            saturate(cliffFaceSlope * (1.0h + detailVariation * 1.5h)));
                    half slopeRock = smoothstep(
                        _SlopeStart,
                        max(_SlopeEnd, _SlopeStart + 0.02h),
                        saturate(slope * (1.0h + boundaryNoise * 1.4h))) *
                        (1.0h - coastalCliffSuppress);
                    half mountainWeight = saturate(max(
                        smoothstep(
                            _MountainRidgeStart - blendHalfWidth + boundaryNoise * 0.5h,
                            _MountainRidgeStart + blendHalfWidth + boundaryNoise * 0.5h,
                            ridge),
                        slopeRock * 0.85h) * smoothstep(
                            _RockHeightStart + boundaryNoise * 0.35h,
                            _RockHeightStart + max(_RockHeightBlend, 0.05h) + boundaryNoise * 0.35h,
                            input.positionWS.y));
                    half hillWeight = saturate(max(
                        smoothstep(
                            _HillRidgeStart - blendHalfWidth + boundaryNoise * 0.5h,
                            _HillRidgeStart + blendHalfWidth + boundaryNoise * 0.5h,
                            ridge),
                        slopeRock * 0.72h));
                    half alpineElevation = smoothstep(
                        _AlpineHeightStart + boundaryNoise * 0.35h,
                        _AlpineHeightStart + max(_AlpineHeightBlend, 0.05h) + boundaryNoise * 0.35h,
                        input.positionWS.y);
                    half alpineWeight = saturate(max(
                        alpineElevation * smoothstep(0.78h, 0.38h, temperature),
                        hillWeight * 0.65h * alpineElevation));
                    alpineWeight *= 1.0h - saturate(mountainWeight + snowWeight);
                    hillWeight *= 1.0h - saturate(mountainWeight + alpineWeight * 0.75h);
                    half sandWeight = shoreMask * _ShoreBlend;
                    half riverLayer = 0.0h;

                    half warpedHumidity = saturate(humidity + plainsBoundaryNoise * 0.45h);
                    half grassRatio = smoothstep(
                        0.47h - climateBlendHalfWidth,
                        0.47h + climateBlendHalfWidth,
                        warpedHumidity);

                    half coldToTemperate = smoothstep(
                        0.38h - climateBlendHalfWidth,
                        0.38h + climateBlendHalfWidth,
                        temperature);
                    half temperateToHot = smoothstep(
                        0.60h - climateBlendHalfWidth,
                        0.60h + climateBlendHalfWidth,
                        temperature);
                    half dryToSavanna = smoothstep(
                        0.33h - climateBlendHalfWidth,
                        0.33h + climateBlendHalfWidth,
                        climateMoisture);
                    half savannaToRainforest = smoothstep(
                        0.58h - climateBlendHalfWidth,
                        0.58h + climateBlendHalfWidth,
                        climateMoisture);
                    half temperateForestBlend = smoothstep(
                            0.50h - climateBlendHalfWidth,
                            0.64h + climateBlendHalfWidth,
                            climateMoisture) *
                        lerp(0.55h, 1.0h, saturate(input.surfaceData.y));
                    half borealFraction = smoothstep(
                        0.52h - climateBlendHalfWidth,
                        0.64h + climateBlendHalfWidth,
                        climateMoisture) *
                        lerp(0.45h, 1.0h, saturate(input.surfaceData.y));
                    half wetlandWeight = smoothstep(
                        0.32h + detailBoundaryNoise * 0.25h,
                        0.68h + detailBoundaryNoise * 0.25h,
                        saturate(input.surfaceData.w));
                    half specialWeightSum =
                        snowWeight + mountainWeight + alpineWeight + hillWeight + sandWeight;
                    half specialCoverage = saturate(specialWeightSum);
                    half specialScale = specialCoverage / max(specialWeightSum, 0.001h);

                    half3 groundTexture = lerp(
                        SampleBiomeTexture(TEXTURE2D_ARGS(_PlainsTex, sampler_GrasslandTex), biomeUv, macroNoise),
                        SampleBiomeTexture(TEXTURE2D_ARGS(_GrasslandTex, sampler_GrasslandTex), biomeUv, macroNoise),
                        grassRatio);
                    half3 temperateTexture = lerp(
                        groundTexture,
                        SampleBiomeTexture(TEXTURE2D_ARGS(_TemperateForestTex, sampler_GrasslandTex), biomeUv, macroNoise),
                        temperateForestBlend);
                    half3 coldTexture = lerp(
                        SampleBiomeTexture(TEXTURE2D_ARGS(_TundraTex, sampler_GrasslandTex), biomeUv, macroNoise),
                        SampleBiomeTexture(TEXTURE2D_ARGS(_BorealForestTex, sampler_GrasslandTex), biomeUv, macroNoise),
                        borealFraction);
                    half3 hotTexture = lerp(
                        SampleBiomeTexture(TEXTURE2D_ARGS(_DesertTex, sampler_GrasslandTex), biomeUv, macroNoise),
                        SampleBiomeTexture(TEXTURE2D_ARGS(_SavannaTex, sampler_GrasslandTex), biomeUv, macroNoise),
                        dryToSavanna);
                    hotTexture = lerp(
                        hotTexture,
                        SampleBiomeTexture(TEXTURE2D_ARGS(_RainforestTex, sampler_GrasslandTex), biomeUv, macroNoise),
                        savannaToRainforest);

                    half3 climateTexture = lerp(
                        coldTexture,
                        temperateTexture,
                        coldToTemperate);
                    climateTexture = lerp(
                        climateTexture,
                        hotTexture,
                        temperateToHot);
                    climateTexture = lerp(
                        climateTexture,
                        SampleBiomeTexture(TEXTURE2D_ARGS(_WetlandTex, sampler_GrasslandTex), biomeUv, macroNoise),
                        wetlandWeight);

                    half3 glacierTint = lerp(_SnowColor.rgb, _SnowColor.rgb * half3(0.78h, 0.92h, 1.0h), glacierMask * 0.85h);
                    half3 specialTexture =
                        SampleBiomeTexture(TEXTURE2D_ARGS(_SnowTex, sampler_GrasslandTex), biomeUv, macroNoise) *
                            glacierTint * snowWeight * specialScale +
                        SampleBiomeTexture(TEXTURE2D_ARGS(_MountainRockTex, sampler_GrasslandTex), biomeUv, macroNoise) *
                            _RockColor.rgb * mountainWeight * specialScale +
                        SampleBiomeTexture(TEXTURE2D_ARGS(_AlpineTex, sampler_GrasslandTex), biomeUv, macroNoise) *
                            _Level1Color.rgb * alpineWeight * specialScale +
                        SampleBiomeTexture(TEXTURE2D_ARGS(_RockyHillsTex, sampler_GrasslandTex), biomeUv, macroNoise) *
                            _RockColor.rgb * hillWeight * specialScale +
                        SampleBiomeTexture(TEXTURE2D_ARGS(_SandCoastTex, sampler_GrasslandTex), biomeUv, macroNoise) *
                            _SandColor.rgb * sandWeight * specialScale;
                    half3 terrainTexture = lerp(
                        climateTexture,
                        specialTexture,
                        specialCoverage);
                    half snowLayer = snowWeight * specialScale;
                    half mountainLayer = mountainWeight * specialScale;
                    albedo = terrainTexture * _Level1Color.rgb;
                    albedo *= max(0.55, 1.0 + macroVariation + detailVariation);

                    half rockBlend = saturate(max(slopeRock, mountainWeight));
                    smoothness = lerp(smoothness, _DrySmoothness * 0.7h, rockBlend);
                    smoothness = lerp(smoothness, 0.28h, riverLayer);
                    smoothness = lerp(smoothness, 0.22h, snowLayer);

                    half wetness = saturate(humidity * _WetnessStrength);
                    albedo *= lerp(1.0h, 0.88h, wetness);
                    smoothness = lerp(smoothness, _WetSmoothness, wetness);
                    occlusion = lerp(1.0h, 0.82h, saturate((1.0h - detailNoise) * _OcclusionStrength));

                    // Dedicated coastal cliff face shading (warm stratified rock, isolated from mountain rock)
                    if (coastalCliffFace > 0.001h)
                    {
                        float cliffStrata = PeriodicNoise(
                            float3(input.positionWS.x, 0.0, input.positionWS.z) +
                            float3(0.0, 0.0, input.positionWS.y * _CoastalCliffStrataScale),
                            max(1.2, 8.0 / max(_CoastalCliffStrataScale, 0.5)));
                        float cliffFissure = PeriodicNoise(
                            input.positionWS + float3(19.3, 0.0, -31.7),
                            1.85);
                        half fissureAO = smoothstep(0.22h, 0.72h, (half)cliffFissure);
                        half strataBand = saturate((half)cliffStrata * 0.7h + (half)detailNoise * 0.3h);
                        half3 cliffAlbedo = lerp(_CoastalCliffCreviceColor.rgb, _CoastalCliffBaseColor.rgb, lerp(0.32h, 1.0h, fissureAO));
                        cliffAlbedo = lerp(cliffAlbedo, _CoastalCliffHighlightColor.rgb, smoothstep(0.45h, 0.88h, strataBand) * 0.65h);
                        // Darkened wet rock band at the waterline
                        half wetCliffBand = 1.0h - smoothstep(-0.02h, max(0.02h, (half)_CoastalCliffWetHeight), (half)input.positionWS.y);
                        cliffAlbedo *= lerp(1.0h, 0.58h, wetCliffBand);
                        albedo = lerp(albedo, cliffAlbedo, coastalCliffFace);
                        smoothness = lerp(smoothness, lerp(0.16h, 0.52h, wetCliffBand), coastalCliffFace);
                        occlusion = lerp(occlusion, lerp(0.62h, 1.0h, fissureAO), coastalCliffFace);
                    }

                    // Crisp wet shoreline darkening just above sea level (clearly separates dry land from water)
                    float heightAboveSea = input.positionWS.y - _SeabedTransitionHeight;
                    half wetShoreBand = (1.0h - (half)smoothstep(0.0, max(0.01, _WetShoreHeight), heightAboveSea)) *
                                        (half)smoothstep(-0.02, 0.01, heightAboveSea) *
                                        (1.0h - coastalCliffFace);
                    albedo *= lerp(1.0h, 1.0h - _WetShoreDarken, wetShoreBand);
                    smoothness = lerp(smoothness, max(smoothness, 0.48h), wetShoreBand);

                    // Dedicated underwater seabed texture below sea level (y < _SeabedTransitionHeight);
                    // allow steep plunging coastal cliff rock to continue cleanly below the waterline onto the nearshore shelf.
                    half seabedBlendWidth = max(0.005h, (half)_SeabedTransitionWidth);
                    half underwaterMask = 1.0h - (half)smoothstep(-seabedBlendWidth, seabedBlendWidth * 0.35h, heightAboveSea);
                    underwaterMask *= lerp(1.0h, 1.0h - (half)smoothstep(-0.14, -0.01, heightAboveSea), coastalCliffFace);
                    if (underwaterMask > 0.001h)
                    {
                        float seabedScale = max(_SeabedTextureScale, 0.005);
                        float2 seabedUv = float2(
                            frac(input.positionWS.x / max(_WorldWidth, 1.0)) *
                                max(round(_WorldWidth * seabedScale), 1.0),
                            input.positionWS.z * seabedScale);
                        half3 seabedTex = SampleBiomeTexture(
                            TEXTURE2D_ARGS(_SeabedTex, sampler_GrasslandTex),
                            seabedUv,
                            macroNoise);
                        half seabedDepthRatio = (half)saturate(-heightAboveSea / max(0.05, _SeabedDepthFade));
                        half3 seabedTint = lerp(_SeabedColor.rgb, _SeabedDeepColor.rgb, smoothstep(0.0h, 1.0h, seabedDepthRatio));
                        half3 seabedAlbedo = seabedTex * seabedTint * max(0.62h, 1.0h + (half)detailVariation * 0.85h);
                        albedo = lerp(albedo, seabedAlbedo, underwaterMask);
                        smoothness = lerp(smoothness, lerp(0.45h, 0.25h, seabedDepthRatio), underwaterMask);
                    }

                    // Baked per-vertex tree canopy ambient occlusion & ground darkening (grounds trees with shadows off)
                    half forestCanopyAO = saturate(input.surfaceData.z) * (1.0h - underwaterMask);
                    if (forestCanopyAO > 0.001h)
                    {
                        half3 shadedForestFloor = albedo * _ForestFloorTint.rgb * (1.0h - _ForestFloorAODarkening);
                        albedo = lerp(albedo, shadedForestFloor, forestCanopyAO);
                        occlusion *= lerp(1.0h, 1.0h - _ForestFloorAOStrength, forestCanopyAO);
                        smoothness *= lerp(1.0h, 0.72h, forestCanopyAO);
                    }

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
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    inputData.shadowCoord = input.shadowCoord;
                #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #else
                    inputData.shadowCoord = float4(0, 0, 0, 0);
                #endif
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
