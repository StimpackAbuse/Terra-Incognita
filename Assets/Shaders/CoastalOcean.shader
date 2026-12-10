Shader "TerraIncognita/CoastalOcean"
{
    Properties
    {
        _DeepColor ("Deep Ocean Color", Color) = (0.07, 0.24, 0.38, 1)
        _MidColor ("Mid Coastal Water Color", Color) = (0.13, 0.38, 0.50, 1)
        _ShallowColor ("Shallow Coastal Water Color", Color) = (0.27, 0.58, 0.62, 1)
        _LakeColor ("Inland Lake Color", Color) = (0.15, 0.44, 0.56, 1)
        _FoamColor ("Shoreline Foam Color", Color) = (0.88, 0.94, 0.96, 0.85)
        _ShallowThreshold ("Shallow-to-Mid Depth Threshold", Range(0.05, 0.95)) = 0.55
        _FoamWidth ("Shoreline Foam Width", Range(0.01, 0.5)) = 0.16
        _CliffFoamBoost ("Cliff Base Foam Boost", Range(0, 1)) = 0.45
        _WaveSpeed ("Wave & Foam Speed", Float) = 0.85
        _FoamNoiseScale ("Foam Noise Scale", Float) = 3.2
        _RippleScale ("Water Ripple Scale", Float) = 2.6
        _RippleStrength ("Water Ripple Strength", Range(0, 0.3)) = 0.08
        _Smoothness ("Water Smoothness", Range(0, 1)) = 0.72
        _WorldWidth ("World Width", Float) = 1024
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry+1"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Cull Back
            ZWrite On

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

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _MidColor;
                half4 _ShallowColor;
                half4 _LakeColor;
                half4 _FoamColor;
                half _ShallowThreshold;
                half _FoamWidth;
                half _CliffFoamBoost;
                float _WaveSpeed;
                float _FoamNoiseScale;
                float _RippleScale;
                half _RippleStrength;
                half _Smoothness;
                float _WorldWidth;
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

            float PeriodicValueNoise(float2 posXZ, float scale)
            {
                float width = max(_WorldWidth, 1.0);
                float safeScale = max(scale, 0.05);
                float periodCells = max(round(width * safeScale * 0.1), 1.0);
                float2 p = float2(
                    frac(posXZ.x / width) * periodCells,
                    posXZ.y * safeScale * 0.1);
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float x0 = fmod(cell.x, periodCells);
                if (x0 < 0.0) x0 += periodCells;
                float x1 = fmod(x0 + 1.0, periodCells);

                float a = Hash21(float2(x0, cell.y));
                float b = Hash21(float2(x1, cell.y));
                float c = Hash21(float2(x0, cell.y + 1.0));
                float d = Hash21(float2(x1, cell.y + 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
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

                // Vertex colors: r = normalized water depth (0..1), g = cliff proximity, b = lake mask, a = river mouth mask
                half depth = saturate((half)input.color.r);
                half cliffProx = saturate((half)input.color.g);
                half lakeMask = saturate((half)input.color.b);
                half riverMouthMask = saturate((half)input.color.a);

                float t = _Time.y * _WaveSpeed;
                float2 posXZ = input.positionWS.xz;

                float r1 = PeriodicValueNoise(posXZ + float2(t * 0.35, -t * 0.22), _RippleScale);
                float r2 = PeriodicValueNoise(posXZ * 1.65 + float2(-t * 0.28, t * 0.31), _RippleScale * 1.4);
                half ripple = (half)((r1 * 0.6 + r2 * 0.4) - 0.5) * 2.0h;

                // 3-stop coastal water depth gradient: shallow turquoise -> mid sea -> deep ocean
                half shallowSplit = max(0.05h, _ShallowThreshold);
                half shallowToMid = smoothstep(0.0h, shallowSplit, depth);
                half midToDeep = smoothstep(shallowSplit * 0.65h, 1.0h, depth);

                half3 oceanColor = lerp(_ShallowColor.rgb, _MidColor.rgb, shallowToMid);
                oceanColor = lerp(oceanColor, _DeepColor.rgb, midToDeep);

                // Blend inland lakes cleanly to lake water color while preserving subtle shallow edges
                half3 lakeColor = lerp(_ShallowColor.rgb * 0.92h, _LakeColor.rgb, smoothstep(0.0h, 0.45h, depth));
                half3 waterAlbedo = lerp(oceanColor, lakeColor, lakeMask);

                // Subtle organic wave modulation
                waterAlbedo += ripple * _RippleStrength * lerp(0.55h, 1.0h, depth);

                // Animated shoreline foam / surf hugging beaches and cliff bases
                float foamNoise = PeriodicValueNoise(posXZ + float2(t * 0.18, t * 0.14), _FoamNoiseScale);
                float foamWave = sin(depth * 26.0 - t * 2.2 + foamNoise * 4.5) * 0.5 + 0.5;
                half effectiveFoamWidth = _FoamWidth * (1.0h + cliffProx * _CliffFoamBoost * 0.85h) * (1.0h - lakeMask * 0.35h);

                // Primary shoreline contact edge + secondary gentle surf ripple band
                half edgeFoam = 1.0h - smoothstep(0.0h, max(0.015h, effectiveFoamWidth * 0.52h), depth);
                half surfBand = (1.0h - smoothstep(effectiveFoamWidth * 0.25h, max(0.03h, effectiveFoamWidth * 1.25h), depth)) *
                                smoothstep(0.32h, 0.82h, (half)(foamWave * 0.65 + foamNoise * 0.35));

                half foamIntensity = saturate(edgeFoam * (0.68h + (half)foamNoise * 0.32h) + surfBand * (0.45h + cliffProx * _CliffFoamBoost * 0.45h));
                // Softly suppress shoreline foam right inside river mouths so rivers merge smoothly into coastal water
                foamIntensity *= 1.0h - riverMouthMask * 0.75h;
                foamIntensity *= _FoamColor.a;

                waterAlbedo = lerp(waterAlbedo, _FoamColor.rgb, saturate(foamIntensity));

                half3 normalWS = normalize(input.normalWS + half3(ripple * 0.045h, 0.0h, ripple * 0.045h));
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
                surfaceData.albedo = waterAlbedo;
                surfaceData.metallic = 0.04h;
                surfaceData.specular = half3(0.18h, 0.18h, 0.18h);
                surfaceData.smoothness = lerp(_Smoothness, 0.18h, saturate(foamIntensity));
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = 1.0h;
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.alpha = 1.0h;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
