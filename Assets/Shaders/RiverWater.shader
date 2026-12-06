Shader "TerraIncognita/RiverWater"
{
    Properties
    {
        _DeepColor ("Deep Water Color", Color) = (0.08, 0.36, 0.58, 0.92)
        _ShallowColor ("Shallow Water Color", Color) = (0.16, 0.54, 0.76, 0.78)
        _FoamColor ("Edge Foam Color", Color) = (0.72, 0.88, 0.96, 0.25)
        _FlowSpeed ("Flow Speed", Float) = 0.85
        _RippleScale ("Ripple Scale", Float) = 3.2
        _RippleStrength ("Ripple Strength", Range(0, 0.5)) = 0.14
        _EdgeSoftness ("Bank Edge Softness", Range(0.05, 0.5)) = 0.28
        _FoamWidth ("Bank Foam Width", Range(0, 0.4)) = 0.06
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
            #pragma target 3.0
            #pragma vertex RiverVertex
            #pragma fragment RiverFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _FoamColor;
                float _FlowSpeed;
                float _RippleScale;
                half _RippleStrength;
                half _EdgeSoftness;
                half _FoamWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : TEXCOORD4;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float4 color : TEXCOORD4;
                float2 uv : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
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
                return output;
            }

            half4 RiverFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float edgeDist = abs(input.uv.x - 0.5) * 2.0;
                float flowOffset = _Time.y * _FlowSpeed;
                float2 flowUv1 = float2(input.uv.x * 2.5, input.uv.y * _RippleScale - flowOffset);
                float2 flowUv2 = float2(input.uv.x * 4.2 + 0.37, input.uv.y * _RippleScale * 1.65 - flowOffset * 1.35);

                half ripple1 = (half)ValueNoise(flowUv1);
                half ripple2 = (half)ValueNoise(flowUv2);
                half ripple = (ripple1 * 0.6h + ripple2 * 0.4h - 0.5h) * 2.0h;

                half centerDepth = 1.0h - smoothstep(0.0h, 1.0h, (half)edgeDist);
                half4 waterColor = lerp(_ShallowColor, _DeepColor, saturate(centerDepth * 0.9h + 0.1h));
                waterColor.rgb += ripple * _RippleStrength * (0.45h + 0.55h * centerDepth);

                half foamNoise = saturate(ripple * 0.5h + 0.65h);
                half foamMask = smoothstep(1.0h - _FoamWidth - _EdgeSoftness, 1.0h - _EdgeSoftness * 0.45h, (half)edgeDist) *
                                (1.0h - smoothstep(1.0h - _EdgeSoftness * 0.35h, 1.0h, (half)edgeDist));
                waterColor.rgb = lerp(waterColor.rgb, _FoamColor.rgb, saturate(foamMask * foamNoise * _FoamColor.a));

                Light mainLight = GetMainLight();
                half3 viewDir = normalize(GetWorldSpaceNormalizeViewDir(input.positionWS));
                half3 halfVec = normalize(mainLight.direction + viewDir);
                half3 perturbedNormal = normalize(input.normalWS + half3(ripple * 0.08h, 0.0h, ripple * 0.08h));
                half ndotl = saturate(dot(perturbedNormal, mainLight.direction));
                half spec = pow(saturate(dot(perturbedNormal, halfVec)), 48.0h) * 0.35h;

                waterColor.rgb *= lerp(0.65h, 1.05h, ndotl) * mainLight.color;
                waterColor.rgb += mainLight.color * spec;

                half bankAlpha = 1.0h - smoothstep(1.0h - _EdgeSoftness, 1.0h, (half)edgeDist);
                waterColor.a *= bankAlpha * (half)input.color.a;
                waterColor.rgb = MixFog(waterColor.rgb, input.fogFactor);
                return waterColor;
            }
            ENDHLSL
        }
    }
}
