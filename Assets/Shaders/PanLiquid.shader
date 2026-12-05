Shader "LoveAtFirstBite/PanLiquid"
{
    // Liquid in a pan (melted butter, oil). Drawn on a closed cylinder that fills the inside of the pan.
    //
    // PanLiquid sends (in a MaterialPropertyBlock):
    //   _PlanePoint, _PlaneNormal   the liquid surface in world space (the normal is world up, so it stays level)
    //   _BaseColor                  color and opacity of the liquid
    //   _Film                       1 = also draw a thin film on the floor above the surface (a coated pan)
    //   _SpreadCenter, _SpreadRadius   how far a fresh liquid has spread over the floor, in world space
    //
    // Everything above the surface plane is cut away. What is left and seen from inside (the floor and far walls,
    // through the cut) is lit with the surface normal, so it reads as a flat liquid surface. Lighting uses
    // UniversalFragmentPBR like URP Lit, so highlights from the scene lights make it look wet.
    Properties
    {
        _BaseColor ("Color", Color) = (0.98, 0.82, 0.35, 0.8)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.92
        _FilmOpacity ("Film Opacity (fraction of the color alpha)", Range(0, 1)) = 0.35
        _PlanePoint ("Surface Point (world)", Vector) = (0, -1000, 0, 0)
        _PlaneNormal ("Surface Normal (world)", Vector) = (0, 1, 0, 0)
        _Film ("Film (0 or 1)", Range(0, 1)) = 0
        _SpreadCenter ("Spread Center (world)", Vector) = (0, 0, 0, 0)
        _SpreadRadius ("Spread Radius (m)", Float) = 10
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                half fogFactor     : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Smoothness;
                float _FilmOpacity;
                float4 _PlanePoint;
                float4 _PlaneNormal;
                float _Film;
                float4 _SpreadCenter;
                float _SpreadRadius;
            CBUFFER_END

            Varyings vert (Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs vertexInput = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = vertexInput.positionCS;
                OUT.positionWS = vertexInput.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
                return OUT;
            }

            void frag (Varyings IN, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC, out half4 outColor : SV_Target0)
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float3 planeNormal = normalize(_PlaneNormal.xyz);
                float above = dot(IN.positionWS - _PlanePoint.xyz, planeNormal);
                bool onFloor = IN.uv.x > 0.5;
                bool film = above > 0.0 && onFloor && _Film > 0.5;

                // Not reached by the liquid yet, or above the surface (except the film on the floor).
                if (distance(IN.positionWS, _SpreadCenter.xyz) > _SpreadRadius) discard;
                if (above > 0.0 && !film) discard;

                // Seen from inside (through the cut) or on the floor: this is the surface, so use its normal.
                bool front = IS_FRONT_VFACE(face, true, false);
                float3 normalWS = (front && !onFloor) ? normalize(IN.normalWS) : planeNormal;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = _BaseColor.rgb;
                surfaceData.metallic = 0;
                surfaceData.smoothness = _Smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = 1;
                surfaceData.alpha = 1;

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.positionCS = IN.positionHCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                #else
                    inputData.shadowCoord = float4(0, 0, 0, 0);
                #endif
                inputData.fogCoord = InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogFactor);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionHCS);
                inputData.bakedGI = SampleSH(normalWS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);

                // Liquids reflect more at grazing angles, so they look more solid from the side.
                float fresnel = pow(1.0 - saturate(dot(normalWS, inputData.viewDirectionWS)), 4.0);
                float alpha = _BaseColor.a * (film ? _FilmOpacity : 1.0);
                color.a = saturate(lerp(alpha, 1.0, fresnel * 0.6));
                outColor = color;
            }
            ENDHLSL
        }
    }
}
