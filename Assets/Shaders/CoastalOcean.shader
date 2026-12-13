Shader "TerraIncognita/CoastalOcean"
{
    Properties
    {
        [Header(Water Colors)]
        _ShallowColor ("Shallow Coastal Color", Color) = (0.18, 0.68, 0.72, 1)
        _MidColor ("Mid Coastal Color", Color) = (0.08, 0.34, 0.50, 1)
        _DeepColor ("Deep Ocean Color", Color) = (0.045, 0.145, 0.285, 1)
        _LakeShallowColor ("Lake & Inland Sea Bank Color", Color) = (0.14, 0.48, 0.58, 1)
        _LakeColor ("Lake & Inland Sea Deep Color", Color) = (0.08, 0.34, 0.49, 1)
        _FresnelColor ("Sky Fresnel Tint", Color) = (0.45, 0.70, 0.86, 1)

        [Header(Lake and Landlocked Sea Surface)]
        _LakeSurfaceOpacity ("Lake Surface Opacity", Range(0.4, 1.0)) = 0.88
        _LakeSeabedVisibility ("Lake Bank Seabed Hint", Range(0, 1)) = 0.15
        _LakeSmoothness ("Lake Surface Smoothness", Range(0, 1)) = 0.90
        _LakeNormalStrength ("Lake Calm Ripple Normal", Range(0, 0.4)) = 0.10
        _LakeFresnelStrength ("Lake Sky Reflection Strength", Range(0, 1)) = 0.42

        [Header(Depth Visibility and Absorption)]
        [KeywordEnum(Auto, SceneDepth, VertexFallback, Hybrid)] _DepthMode ("Depth Source Mode", Float) = 0
        _ShallowDepth ("Shallow Depth Range", Range(0.02, 2.0)) = 0.14
        _MidDepth ("Mid-Water Depth Range", Range(0.05, 5.0)) = 0.30
        _DeepDepth ("Deep Ocean Depth Range", Range(0.10, 12.0)) = 0.55
        _AbsorptionStrength ("Depth Absorption Strength", Range(0.2, 8.0)) = 2.6
        _ShallowVisibility ("Shallow Seabed Visibility", Range(0, 1)) = 0.88
        _MinOpacity ("Shoreline Min Opacity", Range(0, 1)) = 0.04
        _MaxOpacity ("Deep Ocean Max Opacity", Range(0.5, 1)) = 0.98
        _DepthNoiseStrength ("Depth Gradient Organic Noise", Range(0, 0.35)) = 0.05
        _FallbackMaxDepth ("Fallback Vertex Max Depth", Range(0.05, 10.0)) = 0.55
        [Toggle] _UseSceneColorRefraction ("Use Scene Color Refraction (URP Opaque Tex)", Float) = 1

        [Header(Underwater Refraction and Caustics)]
        _RefractionStrength ("Underwater Refraction Strength", Range(0, 0.06)) = 0.014
        _CausticsStrength ("Shallow Caustics Strength", Range(0, 0.6)) = 0.16
        _CausticsScale ("Caustics World Scale", Range(0.5, 16.0)) = 4.2
        _CausticsSpeed ("Caustics Animation Speed", Range(0, 3.0)) = 0.65

        [Header(Ocean Waves Ripples and Specular)]
        _WaveSpeed ("Wave and Ripple Speed", Range(0, 3.0)) = 0.72
        _RippleScale ("Water Wave Scale", Range(0.5, 16.0)) = 3.2
        _RippleStrength ("Subtle Wave Crest Shading", Range(0, 0.25)) = 0.025
        _NormalStrength ("Wave Normal Strength", Range(0, 0.6)) = 0.24
        _WaveChoppiness ("Fine Wind Choppy Detail", Range(0, 1.5)) = 0.72
        _SpecularSparkle ("Sun Specular Glint Boost", Range(0, 1.5)) = 0.42
        _Smoothness ("Water Smoothness", Range(0, 1)) = 0.86
        _FresnelPower ("Fresnel Power", Range(1.0, 8.0)) = 4.2
        _FresnelStrength ("Fresnel Reflection Strength", Range(0, 1)) = 0.34

        [Header(Shoreline and Obstacle Foam)]
        _FoamColor ("Shoreline Foam Color", Color) = (0.91, 0.96, 0.98, 0.62)
        _FoamWidth ("Shoreline Foam Width", Range(0.005, 0.6)) = 0.065
        _FoamSoftness ("Foam Edge Softness", Range(0.05, 1.0)) = 0.45
        _FoamNoiseScale ("Foam Noise Scale", Range(0.5, 16.0)) = 4.5
        _CliffFoamBoost ("Cliff Base Foam Boost", Range(0, 1.5)) = 0.55

        [Header(World Wrapping)]
        _WorldWidth ("World Width", Float) = 1024
        _ShallowThreshold ("Legacy Shallow Threshold", Range(0.05, 0.95)) = 0.45
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-20"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "CoastalWaterForward"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OceanVertex
            #pragma fragment OceanFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _MidColor;
                half4 _DeepColor;
                half4 _LakeShallowColor;
                half4 _LakeColor;
                half4 _FresnelColor;
                half _LakeSurfaceOpacity;
                half _LakeSeabedVisibility;
                half _LakeSmoothness;
                half _LakeNormalStrength;
                half _LakeFresnelStrength;
                half _DepthMode;
                float _ShallowDepth;
                float _MidDepth;
                float _DeepDepth;
                half _AbsorptionStrength;
                half _ShallowVisibility;
                half _MinOpacity;
                half _MaxOpacity;
                half _DepthNoiseStrength;
                float _FallbackMaxDepth;
                half _UseSceneColorRefraction;
                half _RefractionStrength;
                half _CausticsStrength;
                float _CausticsScale;
                float _CausticsSpeed;
                float _WaveSpeed;
                float _RippleScale;
                half _RippleStrength;
                half _NormalStrength;
                half _WaveChoppiness;
                half _SpecularSparkle;
                half _Smoothness;
                half _FresnelPower;
                half _FresnelStrength;
                half4 _FoamColor;
                float _FoamWidth;
                half _FoamSoftness;
                float _FoamNoiseScale;
                half _CliffFoamBoost;
                float _WorldWidth;
                half _ShallowThreshold;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float4 color : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                float4 shadowCoord : TEXCOORD4;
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
                float x0 = fmod(cell.x, periodCells);
                if (x0 < 0.0) x0 += periodCells;
                float angle = Hash21(float2(x0, cell.y)) * 6.2831853;
                return float2(cos(angle), sin(angle));
            }

            // Smooth quintic Perlin gradient noise, strictly periodic across _WorldWidth with zero seams
            float PeriodicGradientNoise(float2 posXZ, float freq)
            {
                float width = max(_WorldWidth, 1.0);
                float safeFreq = max(freq, 0.01);
                float periodCells = max(round(width * safeFreq), 1.0);
                float actualFreqX = periodCells / width;

                float2 p = float2(posXZ.x * actualFreqX, posXZ.y * safeFreq);
                float2 cell = floor(p);
                float2 f = frac(p);
                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);

                float a = dot(PeriodicGradient(cell, periodCells), f);
                float b = dot(PeriodicGradient(cell + float2(1.0, 0.0), periodCells), f - float2(1.0, 0.0));
                float c = dot(PeriodicGradient(cell + float2(0.0, 1.0), periodCells), f - float2(0.0, 1.0));
                float d = dot(PeriodicGradient(cell + float2(1.0, 1.0), periodCells), f - float2(1.0, 1.0));

                return saturate(0.5 + lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y) * 0.70710678);
            }

            // Single directional periodic wave train whose X frequency is quantized to 2*PI / _WorldWidth
            // so it wraps seamlessly across the globe with zero seams and zero axis-aligned grid artifacts.
            void AccumulatePeriodicWave(
                float2 posXZ,
                float width,
                float2 dir,
                float wavelength,
                float amplitude,
                float speed,
                float time,
                float steepness,
                inout float heightSum,
                inout float2 gradSum)
            {
                float k = 6.2831853 / max(wavelength, 0.05);
                // Quantize kx to an exact integer multiple of 2*PI / width for bit-exact periodic wrapping
                float cyclesX = round((k * dir.x * width) / 6.2831853);
                float kx = cyclesX * (6.2831853 / width);
                float kz = k * dir.y;
                float phase = kx * posXZ.x + kz * posXZ.y + time * speed;

                float s = sin(phase);
                float c = cos(phase);

                // Subtle Gerstner-like crest sharpening for realistic ocean wavelets
                float shaped = s + steepness * 0.25 * (s * s - 0.5);
                float dShaped = c * (1.0 + steepness * 0.5 * s);

                heightSum += shaped * amplitude;
                gradSum += float2(kx, kz) * (dShaped * amplitude);
            }

            // Multi-scale Civ VII-style ocean wave synthesis:
            // Broad rolling swells + mid wind waves + crisp high-frequency capillary chop
            float3 SampleOceanWaves(float2 posXZ, float time, float waveScale, float choppiness, float distanceFade)
            {
                float width = max(_WorldWidth, 1.0);
                float invScale = 3.2 / max(waveScale, 0.2);

                float heightSum = 0.0;
                float2 gradSum = float2(0.0, 0.0);

                // 1. Broad rolling ocean swells (smooth, gentle undulation)
                AccumulatePeriodicWave(posXZ, width, float2(0.92, 0.39),  5.8 * invScale, 0.24, 0.85, time, 0.25, heightSum, gradSum);
                AccumulatePeriodicWave(posXZ, width, float2(-0.68, 0.73), 4.1 * invScale, 0.18, 1.05, time, 0.28, heightSum, gradSum);
                AccumulatePeriodicWave(posXZ, width, float2(0.34, -0.94), 3.1 * invScale, 0.14, 1.20, time, 0.30, heightSum, gradSum);

                // 2. Mid-frequency wind waves (angled criss-crossing wave crests)
                float chop = saturate(choppiness);
                AccumulatePeriodicWave(posXZ, width, float2(0.81, -0.58), 1.85 * invScale, 0.11 * (0.45 + chop * 0.55), 1.65, time, 0.42, heightSum, gradSum);
                AccumulatePeriodicWave(posXZ, width, float2(-0.91, -0.41), 1.38 * invScale, 0.09 * (0.45 + chop * 0.55), 1.95, time, 0.45, heightSum, gradSum);
                AccumulatePeriodicWave(posXZ, width, float2(0.19, 0.98),  1.05 * invScale, 0.075 * (0.40 + chop * 0.60), 2.25, time, 0.48, heightSum, gradSum);

                // 3. Fine crisp capillary wavelets (attenuated gently at extreme distance to prevent aliasing)
                float fineWeight = chop * distanceFade;
                if (fineWeight > 0.01)
                {
                    AccumulatePeriodicWave(posXZ, width, float2(-0.52, 0.85), 0.68 * invScale, 0.048 * fineWeight, 2.75, time, 0.52, heightSum, gradSum);
                    AccumulatePeriodicWave(posXZ, width, float2(0.76, 0.65),  0.46 * invScale, 0.034 * fineWeight, 3.20, time, 0.55, heightSum, gradSum);
                    AccumulatePeriodicWave(posXZ, width, float2(-0.88, 0.47), 0.31 * invScale, 0.022 * fineWeight, 3.70, time, 0.55, heightSum, gradSum);
                }

                return float3(heightSum, gradSum.x, gradSum.y);
            }

            // Soft dual-layer caustic interference pattern for sunlit shallow seabed
            half SampleShallowCaustics(float2 posXZ, float t, float scale)
            {
                float freq = max(scale, 0.2) * 0.22;
                float c1 = PeriodicGradientNoise(posXZ + float2(t * 0.42, t * 0.27), freq);
                float c2 = PeriodicGradientNoise(posXZ + float2(-t * 0.34, t * 0.39) + float2(11.3, 7.1), freq * 1.35);
                float ridge1 = 1.0 - abs(c1 * 2.0 - 1.0);
                float ridge2 = 1.0 - abs(c2 * 2.0 - 1.0);
                float caustic = pow(saturate(ridge1 * ridge2), 2.1);
                return (half)caustic;
            }

            bool IsValidSceneDepth(float rawDepth)
            {
                return rawDepth > 0.00001 && rawDepth < 0.99999;
            }

            // Computes world-space vertical water depth (waterY - seabedY) from URP depth buffer.
            // Works identically for both Orthographic and Perspective cameras.
            bool TrySampleSceneWaterDepth(float2 screenUV, float waterY, out float verticalDepth, out float3 seabedPosWS)
            {
                float rawDepth = SampleSceneDepth(screenUV);
                if (!IsValidSceneDepth(rawDepth))
                {
                    verticalDepth = 0.0;
                    seabedPosWS = float3(0.0, waterY, 0.0);
                    return false;
                }

                seabedPosWS = ComputeWorldSpacePosition(screenUV, rawDepth, UNITY_MATRIX_I_VP);
                verticalDepth = waterY - seabedPosWS.y;
                return true;
            }

            Varyings OceanVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                output.shadowCoord = TransformWorldToShadowCoord(posInputs.positionWS);
                return output;
            }

            half4 OceanFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Vertex colors (from ProceduralHexWorld):
                // r = normalized seabed depth (0..1), g = cliff proximity, b = lake mask, a = river mouth mask
                half vertexNormDepth = saturate((half)input.color.r);
                half cliffProx = saturate((half)input.color.g);
                half lakeMask = saturate((half)input.color.b);
                half riverMouthMask = saturate((half)input.color.a);

                bool isDefaultWhiteVertexColor = (input.color.r > 0.999 && input.color.g > 0.999 && input.color.b > 0.999 && input.color.a > 0.999);
                if (isDefaultWhiteVertexColor)
                {
                    cliffProx = 0.0h;
                    lakeMask = 0.0h;
                    riverMouthMask = 0.0h;
                }

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float t = _Time.y * _WaveSpeed;
                float2 posXZ = input.positionWS.xz;

                // Distance-based anti-aliasing for fine capillary wavelets
                float camDist = distance(_WorldSpaceCameraPos, input.positionWS);
                float fineWaveFade = 1.0 - smoothstep(45.0, 145.0, camDist);

                // 1. Multi-directional seamless ocean waves & crisp normal perturbation
                float3 waveSample = SampleOceanWaves(posXZ, t, _RippleScale, _WaveChoppiness, fineWaveFade);
                half waveHeight = (half)clamp(waveSample.x, -1.0, 1.0);
                half3 baseNormal = normalize(input.normalWS);

                // 2. Water depth calculation (URP Scene Depth with automatic vertex-depth fallback)
                float fallbackDepth = vertexNormDepth * max(_FallbackMaxDepth, 0.05);
                float sceneVerticalDepth = fallbackDepth;
                float3 seabedPosWS = float3(input.positionWS.x, input.positionWS.y - fallbackDepth, input.positionWS.z);
                bool hasSceneDepth = false;

                if (_DepthMode < 1.5h || _DepthMode > 2.5h)
                {
                    hasSceneDepth = TrySampleSceneWaterDepth(screenUV, input.positionWS.y, sceneVerticalDepth, seabedPosWS);
                }

                float waterDepth;
                if (_DepthMode < 0.5h)
                {
                    waterDepth = hasSceneDepth ? max(0.0, sceneVerticalDepth) : fallbackDepth;
                }
                else if (_DepthMode < 1.5h)
                {
                    waterDepth = hasSceneDepth ? max(0.0, sceneVerticalDepth) : max(_DeepDepth, 0.1);
                }
                else if (_DepthMode < 2.5h)
                {
                    waterDepth = fallbackDepth;
                }
                else
                {
                    waterDepth = hasSceneDepth ? min(max(0.0, sceneVerticalDepth), max(fallbackDepth, 0.02) * 1.15) : fallbackDepth;
                }

                // Subtle organic depth perturbation (smooth gradient noise, zero grid blotches)
                float depthNoise = (PeriodicGradientNoise(posXZ + float2(17.3, -29.1), 0.16) - 0.5) * 2.0;
                float safeShallowDepth = max(_ShallowDepth, 0.01);
                float safeMidDepth = max(_MidDepth, safeShallowDepth + 0.02);
                float safeDeepDepth = max(_DeepDepth, safeMidDepth + 0.02);
                float organicDepth = max(0.0, waterDepth + depthNoise * _DepthNoiseStrength * safeShallowDepth);

                // 3. Smooth continuous shallow -> mid -> deep water color gradient
                half opticalDepthNorm = (half)saturate(organicDepth / safeDeepDepth);
                half transmittance = (half)exp(-organicDepth * _AbsorptionStrength / max(safeMidDepth, 0.05));
                half absorption = 1.0h - transmittance;

                half shallowToMid = (half)smoothstep(0.0, safeMidDepth, organicDepth);
                half midToDeep = (half)smoothstep(safeShallowDepth * 0.55, safeDeepDepth, organicDepth);
                midToDeep = midToDeep * midToDeep * (3.0h - 2.0h * midToDeep);

                // Calmer sheltered ripples on lakes/landlocked seas, richer swells & chop in open deep ocean
                half oceanNormalAmp = _NormalStrength * lerp(0.52h, 1.0h, midToDeep);
                half effectiveNormalAmp = lerp(oceanNormalAmp, _LakeNormalStrength, lakeMask);
                half3 normalWS = normalize(baseNormal + half3(-waveSample.y * effectiveNormalAmp, 0.0h, -waveSample.z * effectiveNormalAmp));

                half3 oceanVolumeColor = lerp(_ShallowColor.rgb, _MidColor.rgb, shallowToMid);
                oceanVolumeColor = lerp(oceanVolumeColor, _DeepColor.rgb, midToDeep);

                // Lakes & landlocked seas use a surface-focused freshwater/inland-sea gradient
                half lakeDepthFactor = (half)smoothstep(0.0, max(safeShallowDepth * 1.15, 0.04), organicDepth);
                half3 lakeVolumeColor = lerp(_LakeShallowColor.rgb, _LakeColor.rgb, lakeDepthFactor);
                half3 waterVolumeColor = lerp(oceanVolumeColor, lakeVolumeColor, lakeMask);

                // Subtle crest highlight / trough darkening (clean wave-aligned shading, never blotchy noise)
                half crestFactor = smoothstep(-0.25h, 0.65h, waveHeight);
                half effectiveRippleAlbedo = _RippleStrength * lerp(1.0h, 0.55h, lakeMask);
                waterVolumeColor *= lerp(1.0h - effectiveRippleAlbedo * 0.65h, 1.0h + effectiveRippleAlbedo * 0.85h, crestFactor);

                // 4. Underwater refraction & seabed visibility via URP _CameraOpaqueTexture (with alpha fallback)
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half ndotv = saturate(dot(normalWS, viewDirWS));
                half effectiveFresnelStrength = lerp(_FresnelStrength, _LakeFresnelStrength, lakeMask);
                half fresnel = pow(1.0h - ndotv, _FresnelPower) * effectiveFresnelStrength;

                half shoreFade = (half)smoothstep(0.0, safeShallowDepth * 0.35, waterDepth);
                half visibilityDepthFactor = (1.0h - absorption) * _ShallowVisibility;
                half oceanOpacity = saturate(lerp(_MinOpacity, _MaxOpacity, saturate(1.0h - visibilityDepthFactor + fresnel * 0.55h)));
                oceanOpacity *= lerp(0.35h, 1.0h, shoreFade);

                // Surface-focused opacity for lakes & landlocked seas: clearly readable water with only a subtle bank hint
                half lakeBankFade = (half)smoothstep(0.0, max(0.008, safeShallowDepth * 0.14), waterDepth);
                half lakeBaseOpacity = lerp(_LakeSurfaceOpacity * (1.0h - _LakeSeabedVisibility * 0.55h), _LakeSurfaceOpacity, lakeDepthFactor);
                half lakeOpacity = saturate(lakeBaseOpacity + fresnel * 0.35h) * lerp(0.55h, 1.0h, lakeBankFade);

                half waterOpacity = lerp(oceanOpacity, lakeOpacity, lakeMask);

                half3 refractedSeabed = waterVolumeColor;
                bool useOpaqueRefraction = (_UseSceneColorRefraction > 0.5h) && hasSceneDepth;

                if (useOpaqueRefraction)
                {
                    half refractionMask = saturate((half)(waterDepth / max(safeShallowDepth * 0.65, 0.01))) * (1.0h - midToDeep * 0.72h) * (1.0h - lakeMask * 0.75h);
                    float2 refractOffset = float2(waveSample.y, waveSample.z) * (_RefractionStrength * refractionMask * 0.12);
                    float2 refractedUV = saturate(screenUV + refractOffset);

                    float refractedDepth;
                    float3 refractedPosWS;
                    if (TrySampleSceneWaterDepth(refractedUV, input.positionWS.y, refractedDepth, refractedPosWS) && refractedDepth > 0.002)
                    {
                        refractedSeabed = SampleSceneColor(refractedUV);
                    }
                    else
                    {
                        refractedSeabed = SampleSceneColor(screenUV);
                    }

                    if (_CausticsStrength > 0.001h)
                    {
                        float causticTime = _Time.y * _CausticsSpeed;
                        half caustics = SampleShallowCaustics(seabedPosWS.xz, causticTime, _CausticsScale);
                        half causticMask = (1.0h - shallowToMid) * shoreFade * (1.0h - lakeMask * 0.85h);
                        refractedSeabed += _ShallowColor.rgb * caustics * (_CausticsStrength * causticMask);
                    }

                    half3 seabedTint = lerp(half3(1.0h, 1.0h, 1.0h), lerp(_ShallowColor.rgb, _LakeShallowColor.rgb, lakeMask) * 1.12h, saturate(shallowToMid * 0.65h + 0.15h));
                    refractedSeabed *= seabedTint;
                }

                // 5. Soft, organic Civ VII-style shoreline & obstacle edge foam
                float foamFreq = max(_FoamNoiseScale, 0.5) * 0.14;
                float foamNoise = PeriodicGradientNoise(posXZ + float2(t * 0.16, t * 0.12), foamFreq);
                float foamBreakup = PeriodicGradientNoise(posXZ + float2(-t * 0.11, t * 0.19) + float2(31.7, -14.2), foamFreq * 2.1);
                float foamWave = sin((waterDepth / max(_FoamWidth, 0.01)) * 5.2 - t * 2.1 + foamNoise * 4.2) * 0.5 + 0.5;

                // Keep shoreline foam delicate and tight to the waterline so shallow seabed stays crisp & readable
                float clampedFoamWidth = min(_FoamWidth, max(0.065, safeShallowDepth * 0.55));
                float effectiveFoamWidth = max(0.005, clampedFoamWidth * (1.0 + cliffProx * _CliffFoamBoost * 0.65) * (1.0 - lakeMask * 0.45));
                half foamSoft = max(_FoamSoftness, 0.05h);

                half contactFoam = 1.0h - (half)smoothstep(0.0, effectiveFoamWidth * lerp(0.28, 0.58, foamSoft), waterDepth);
                contactFoam *= smoothstep(0.34h, 0.82h, (half)(foamNoise * 0.62 + foamBreakup * 0.38));

                half surfBand = (1.0h - (half)smoothstep(effectiveFoamWidth * 0.20, effectiveFoamWidth * 1.05, waterDepth)) *
                                (half)smoothstep(0.0, effectiveFoamWidth * 0.18, waterDepth) *
                                smoothstep(0.48h, 0.90h, (half)(foamWave * 0.58 + foamNoise * 0.42));

                half foamIntensity = saturate(contactFoam * 0.58h + surfBand * (0.28h + cliffProx * _CliffFoamBoost * 0.45h));
                // Keep lakes & landlocked seas calm with restrained bank foam instead of ocean surf
                foamIntensity *= lerp(1.0h, 0.32h, lakeMask);
                foamIntensity *= 1.0h - riverMouthMask * 0.85h;
                foamIntensity *= _FoamColor.a;

                // 6. Full URP PBR lighting + crisp Civ VII sun specular wave glints
                half3 surfaceAlbedo = lerp(waterVolumeColor, _FoamColor.rgb, foamIntensity);
                surfaceAlbedo = lerp(surfaceAlbedo, _FresnelColor.rgb, fresnel * (1.0h - foamIntensity));

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = input.shadowCoord;
                inputData.fogCoord = input.fogFactor;
                inputData.vertexLighting = VertexLighting(input.positionWS, normalWS);
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = screenUV;
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = surfaceAlbedo;
                surfaceData.metallic = 0.02h;
                surfaceData.specular = half3(0.26h, 0.26h, 0.26h);
                half baseSmoothness = lerp(_Smoothness, _LakeSmoothness, lakeMask);
                surfaceData.smoothness = lerp(baseSmoothness, 0.16h, foamIntensity);
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = 1.0h;
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.alpha = 1.0h;

                half4 litWater = UniversalFragmentPBR(inputData, surfaceData);

                // Crisp sunlit wavelet sparkle glints on deep & coastal ocean crests
                if (_SpecularSparkle > 0.001h)
                {
                    Light mainLight = GetMainLight(input.shadowCoord);
                    half3 halfDir = normalize(mainLight.direction + viewDirWS);
                    half ndoth = saturate(dot(normalWS, halfDir));
                    half sparkle = pow(ndoth, 110.0h) * _SpecularSparkle * (1.0h - foamIntensity) * mainLight.shadowAttenuation;
                    half broadSheen = pow(ndoth, 24.0h) * (_SpecularSparkle * 0.14h) * (1.0h - foamIntensity) * mainLight.shadowAttenuation;
                    litWater.rgb += mainLight.color * (sparkle + broadSheen);
                }

                // Composite refracted seabed underneath lit water surface
                half4 finalColor;
                if (useOpaqueRefraction)
                {
                    half compositeAlpha = saturate(max(waterOpacity, foamIntensity * 0.92h));
                    half3 blendedRgb = lerp(refractedSeabed, litWater.rgb, compositeAlpha);
                    half shorelineEdgeAlpha = (half)smoothstep(0.0, max(0.004, safeShallowDepth * 0.08), waterDepth);
                    finalColor.rgb = MixFog(blendedRgb, inputData.fogCoord);
                    finalColor.a = saturate(max(shorelineEdgeAlpha, foamIntensity));
                }
                else
                {
                    finalColor.rgb = MixFog(litWater.rgb, inputData.fogCoord);
                    finalColor.a = saturate(max(waterOpacity, foamIntensity * 0.92h));
                }

                return finalColor;
            }
            ENDHLSL
        }
    }
}
