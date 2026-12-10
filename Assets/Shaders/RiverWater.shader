Shader "TerraIncognita/RiverWater"
{
    Properties
    {
        _DeepColor ("Deep River Color", Color) = (0.11, 0.36, 0.49, 0.96)
        _ShallowColor ("Shallow River Color", Color) = (0.24, 0.55, 0.60, 0.88)
        _MouthColor ("Ocean Mouth Blend Color", Color) = (0.27, 0.58, 0.62, 1.0)
        _FoamColor ("Bank Foam Color", Color) = (0.88, 0.94, 0.96, 0.55)
        _FlowSpeed ("River Flow Speed", Float) = 0.85
        _RippleScale ("River Ripple Scale", Float) = 2.8
        _RippleStrength ("River Ripple Strength", Range(0, 0.3)) = 0.085
        _NormalStrength ("Surface Normal Strength", Range(0, 0.2)) = 0.055
        _EdgeSoftness ("Bank Edge Softness", Range(0.05, 0.5)) = 0.30
        _FoamWidth ("Bank Foam Width", Range(0, 0.35)) = 0.065
        _FoamStrength ("Bank Foam Strength", Range(0, 1)) = 0.45
        _Smoothness ("Water Smoothness", Range(0, 1)) = 0.72
        _WaveSpeed ("Ocean Wave Sync Speed", Float) = 0.85
        _OceanRippleScale ("Ocean Ripple Sync Scale", Float) = 2.6
        _WorldWidth ("World Width", Float) = 1024
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent-10"
        }

        Pass
        {
            Name "RiverForward"
            Tags { "LightMode" = "UniversalForwardOnly" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -2, -2
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex RiverVertex
            #pragma fragment RiverFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _MouthColor;
                half4 _FoamColor;
                float _FlowSpeed;
                float _RippleScale;
                half _RippleStrength;
                half _NormalStrength;
                half _EdgeSoftness;
                half _FoamWidth;
                half _FoamStrength;
                half _Smoothness;
                float _WaveSpeed;
                float _OceanRippleScale;
                float _WorldWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                float4 color : TEXCOORD4;
                float4 shadowCoord : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 value)
            {
                value = frac(value * float2(0.1031, 0.1030));
                value += dot(value, value.yx + 33.33);
                return frac((value.x + value.y) * value.x);
            }

            float ValueNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(cell);
                float b = Hash21(cell + float2(1.0, 0.0));
                float c = Hash21(cell + float2(0.0, 1.0));
                float d = Hash21(cell + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float PeriodicOceanNoise(float2 posXZ, float scale)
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

            Varyings RiverVertex(Attributes input)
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
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                output.shadowCoord = TransformWorldToShadowCoord(posInputs.positionWS);
                return output;
            }

            half4 RiverFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Vertex color channels: r = mouth blend (0 inland -> 1 ocean mouth), a = end/mouth alpha fade
                half mouthBlend = saturate((half)input.color.r);
                half endFadeAlpha = saturate((half)input.color.a);

                float edgeDist = abs(input.uv.x - 0.5) * 2.0;
                float flowOffset = _Time.y * _FlowSpeed;

                // 1. Directional flowing river current ripples
                float2 flowUv1 = float2(input.uv.x * 2.4, input.uv.y * _RippleScale - flowOffset);
                float2 flowUv2 = float2(input.uv.x * 4.1 + 0.37, input.uv.y * _RippleScale * 1.65 - flowOffset * 1.35);
                half flowR1 = (half)ValueNoise(flowUv1);
                half flowR2 = (half)ValueNoise(flowUv2);
                half riverRipple = (flowR1 * 0.6h + flowR2 * 0.4h - 0.5h) * 2.0h;

                // 2. World-periodic ocean ripples matching CoastalOcean.shader verbatim
                float oceanTime = _Time.y * _WaveSpeed;
                float2 posXZ = input.positionWS.xz;
                float oceanR1 = PeriodicOceanNoise(posXZ + float2(oceanTime * 0.35, -oceanTime * 0.22), _OceanRippleScale);
                float oceanR2 = PeriodicOceanNoise(posXZ * 1.65 + float2(-oceanTime * 0.28, oceanTime * 0.31), _OceanRippleScale * 1.4);
                half oceanRipple = (half)((oceanR1 * 0.6 + oceanR2 * 0.4) - 0.5) * 2.0h;

                // Cross-fade directional flow into ocean surface ripples as the river enters the sea
                half ripple = lerp(riverRipple, oceanRipple, mouthBlend * 0.85h);

                // 3. Cohesive water color gradient blending smoothly into ocean shallow water at the mouth
                half centerDepth = 1.0h - smoothstep(0.0h, 1.0h, (half)edgeDist);
                half3 riverBaseColor = lerp(_ShallowColor.rgb, _DeepColor.rgb, saturate(centerDepth * 0.85h + 0.1h));
                half3 waterAlbedo = lerp(riverBaseColor, _MouthColor.rgb, smoothstep(0.0h, 1.0h, mouthBlend));
                waterAlbedo += ripple * _RippleStrength * lerp(0.55h, 1.0h, centerDepth);

                // 4. Subtle riverbank foam that dissolves cleanly before entering open ocean water
                half edgeSoft = max(_EdgeSoftness, 0.05h);
                half foamNoise = saturate(ripple * 0.45h + 0.65h);
                half foamBand = smoothstep(1.0h - _FoamWidth - edgeSoft, 1.0h - edgeSoft * 0.45h, (half)edgeDist) *
                                (1.0h - smoothstep(1.0h - edgeSoft * 0.35h, 1.0h, (half)edgeDist));
                half foamFactor = saturate(foamBand * foamNoise * _FoamStrength * _FoamColor.a * (1.0h - mouthBlend));
                waterAlbedo = lerp(waterAlbedo, _FoamColor.rgb, foamFactor);

                // 5. Full URP PBR lighting identical to CoastalOcean.shader for seamless specular & ambient continuity
                half3 baseNormal = normalize(input.normalWS);
                if (baseNormal.y < 0.0h)
                    baseNormal = -baseNormal;
                half3 normalWS = normalize(baseNormal + half3(ripple * _NormalStrength, 0.0h, ripple * _NormalStrength));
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
                surfaceData.smoothness = lerp(_Smoothness, 0.18h, foamFactor);
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = 1.0h;
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.alpha = 1.0h;

                half4 litColor = UniversalFragmentPBR(inputData, surfaceData);
                litColor.rgb = MixFog(litColor.rgb, inputData.fogCoord);

                half bankAlpha = 1.0h - smoothstep(1.0h - edgeSoft, 1.0h, (half)edgeDist);
                half baseOpacity = max(0.15h, lerp(_ShallowColor.a, _DeepColor.a, centerDepth));
                // Keep opacity near 1.0 at the mouth before endFadeAlpha smoothly dissolves into CoastalOcean
                baseOpacity = lerp(baseOpacity, 1.0h, mouthBlend * 0.85h);
                litColor.a = saturate(bankAlpha * baseOpacity * endFadeAlpha);
                return litColor;
            }
            ENDHLSL
        }
    }
}
