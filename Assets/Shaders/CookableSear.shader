Shader "LoveAtFirstBite/CookableSear"
{
    // URP shader for food that cooks per side. Each side shows its OWN cook state: the side on the pan browns and burns,
    // the side facing up stays raw until the food is flipped.
    //
    // Cookable sends (in a MaterialPropertyBlock):
    //   _CookRamp = 1       use the four state colors below instead of _BaseColor
    //   _RawColor ... _BurnedColor   the colors of the four states, taken from the CookingProfile materials
    //   _AlmostDoneAt, _CookedAt     where the AlmostDone and Cooked states start, as a fraction of the heat that burns the food
    //   _SearDown, _SearUp  how cooked each side is, 0 (raw) to 1 (burned)
    //   _SearAxis           the flat axis of the mesh in object space (the thin direction), which separates the two sides
    //
    // Without _CookRamp the shader just shows _BaseColor, so the plain state materials still look as before.
    //
    // The side is chosen from the normal in OBJECT space, not the world, so a side seared on the pan stays seared when
    // the food is flipped over.
    //
    // Lighting uses UniversalFragmentPBR with the same keywords as URP Lit (including Forward+ and per-vertex lights),
    // so the food is lit like everything else in the scene, with highlights and the warm point lights.
    Properties
    {
        _BaseMap ("Base Texture", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.3
        _Metallic ("Metallic", Range(0, 1)) = 0

        _CookRamp ("Use Cook Ramp (0 or 1)", Range(0, 1)) = 0
        _RawColor ("Raw Color", Color) = (0.69, 0.10, 0.12, 1)
        _AlmostDoneColor ("Almost Done Color", Color) = (0.52, 0.19, 0.115, 1)
        _CookedColor ("Cooked Color", Color) = (0.34, 0.13, 0.055, 1)
        _BurnedColor ("Burned Color", Color) = (0.003, 0.002, 0.002, 1)
        _AlmostDoneAt ("Almost Done At (0-1)", Range(0, 1)) = 0.25
        _CookedAt ("Cooked At (0-1)", Range(0, 1)) = 0.5

        _SearDown ("Cook Down (0-1)", Range(0, 1)) = 0
        _SearUp ("Cook Up (0-1)", Range(0, 1)) = 0
        _SearAxis ("Flat Axis (object space)", Vector) = (0, 1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Lit" "Queue"="Geometry" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 2.0

            #pragma vertex vert
            #pragma fragment frag

            // Universal Pipeline keywords, the same as URP Lit. _CLUSTER_LIGHT_LOOP is Forward+, which this project uses on PC.
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float3 normalOS    : TEXCOORD3;
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                half4 fogFactorAndVertexLight : TEXCOORD5; // x: fog factor, yzw: light from the per-vertex lights
            #else
                half fogFactor : TEXCOORD5;
            #endif
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float _Smoothness;
                float _Metallic;
                float _CookRamp;
                float4 _RawColor;
                float4 _AlmostDoneColor;
                float4 _CookedColor;
                float4 _BurnedColor;
                float _AlmostDoneAt;
                float _CookedAt;
                float _SearDown;
                float _SearUp;
                float4 _SearAxis;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings OUT = (Varyings)0;

                VertexPositionInputs vertexInput = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(IN.normalOS);

                half3 vertexLight = VertexLighting(vertexInput.positionWS, normalInput.normalWS);
                half fogFactor = 0;
                #if !defined(_FOG_FRAGMENT)
                    fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
                #endif

                OUT.positionHCS = vertexInput.positionCS;
                OUT.positionWS = vertexInput.positionWS;
                OUT.normalWS = normalInput.normalWS;
                OUT.normalOS = IN.normalOS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);

                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    OUT.fogFactorAndVertexLight = half4(fogFactor, vertexLight);
                #else
                    OUT.fogFactor = fogFactor;
                #endif
                return OUT;
            }

            // Color of a side that is h cooked (0 = raw, 1 = burned): a blend through the four state colors.
            float3 RampColor(float h)
            {
                float a = max(_AlmostDoneAt, 0.0001);
                float c = max(_CookedAt, a + 0.0001);

                float3 color = lerp(_RawColor.rgb, _AlmostDoneColor.rgb, saturate(h / a));
                color = lerp(color, _CookedColor.rgb, saturate((h - a) / (c - a)));
                color = lerp(color, _BurnedColor.rgb, saturate((h - c) / max(1.0 - c, 0.0001)));
                return color;
            }

            void frag (Varyings IN
                , out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                // 0 on the side the flat axis points away from (down), 1 on the side it points to (up), a smooth mix on the edges.
                float axisSide = dot(normalize(IN.normalOS), normalize(_SearAxis.xyz + float3(0.0, 0.00001, 0.0)));
                float up = saturate(axisSide * 0.5 + 0.5);
                float cooked = saturate(lerp(_SearDown, _SearUp, up));

                float3 stateColor = lerp(_BaseColor.rgb, RampColor(cooked), _CookRamp);
                float3 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = stateColor * baseTex;
                surfaceData.metallic = _Metallic;
                // A burned side is matte, a raw or cooked one keeps the shine of the material.
                surfaceData.smoothness = _Smoothness * (1.0 - smoothstep(0.5, 1.0, cooked) * _CookRamp);
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = 1;
                surfaceData.alpha = 1;

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.positionCS = IN.positionHCS;
                inputData.normalWS = NormalizeNormalPerPixel(IN.normalWS);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);

                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                #else
                    inputData.shadowCoord = float4(0, 0, 0, 0);
                #endif

                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    inputData.fogCoord = InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogFactorAndVertexLight.x);
                    inputData.vertexLighting = IN.fogFactorAndVertexLight.yzw;
                #else
                    inputData.fogCoord = InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogFactor);
                #endif

                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionHCS);
                inputData.bakedGI = SampleSH(inputData.normalWS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = 1;
                outColor = color;

                #ifdef _WRITE_RENDERING_LAYERS
                    outRenderingLayers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }

        // Shadow caster, so the food still casts shadows (from the sun and from point lights).
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex shadowVert
            #pragma fragment shadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings  { float4 positionCS : SV_POSITION; };

            Varyings shadowVert (Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - posWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                OUT.positionCS = positionCS;
                return OUT;
            }

            half4 shadowFrag (Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        // Depth pass, so the food also writes depth when the pipeline needs a depth texture (ambient occlusion, depth priming).
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex depthVert
            #pragma fragment depthFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings  { float4 positionCS : SV_POSITION; };

            Varyings depthVert (Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half depthFrag (Varyings IN) : SV_Target { return IN.positionCS.z; }
            ENDHLSL
        }
    }
}
