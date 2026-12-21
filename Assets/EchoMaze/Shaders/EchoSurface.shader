Shader "EchoMaze/EchoSurface"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.65, 0.70, 0.74, 1)
        _EdgeColor ("Edge Tint", Color) = (0.85, 0.94, 1.0, 1)
        _AmbientTint ("Echo Ambient Tint", Color) = (0.14, 0.18, 0.22, 1)
        _TouchTint ("Touch Glow Tint", Color) = (0.55, 0.62, 0.68, 1)
        _SurfaceGrain ("Surface Pattern Strength", Range(0, 0.5)) = 0.15
        _PatternScale ("Surface Pattern Scale", Float) = 1.5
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
            Name "ForwardEcho"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EdgeColor;
                half4 _AmbientTint;
                half4 _TouchTint;
                half _SurfaceGrain;
                half _PatternScale;
            CBUFFER_END

            // Global echo uniforms driven by EchoController using scaled game time
            float4 _EchoOrigin;      // xyz = clap world pos, w = unused
            float4 _EchoParams;      // x = current radius (m), y = max range (m), z = time since clap (s), w = active (0 or 1)
            float4 _EchoStyle;       // x = ring width (m), y = fade multiplier (0..1), z = ring intensity, w = trail intensity
            float4 _EchoColor;       // rgb = pulse hue
            float4 _TouchOrigin;     // xyz = player touch glow world pos, w = touch radius (m)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            // Subtle procedural concrete/panel variation so flat placeholder walls have spatial readability
            half ProceduralSurface(float3 posWS, float3 normalWS)
            {
                float3 p = posWS * _PatternScale;
                float3 grid = abs(frac(p) - 0.5);
                float lineMask = 1.0 - smoothstep(0.0, 0.04, min(min(grid.x, grid.y), grid.z));
                float grain = frac(sin(dot(floor(posWS * 6.0), float3(12.9898, 78.233, 37.719))) * 43758.5453);
                half variation = (half)(grain * 0.5 + lineMask * 0.5);
                return lerp(1.0h, 1.0h + variation, _SurfaceGrain);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float NdotV = saturate(dot(normalWS, viewDirWS));
                half fresnel = pow(1.0h - (half)NdotV, 2.5h);

                half pattern = ProceduralSurface(input.positionWS, normalWS);
                half3 albedo = _BaseColor.rgb * pattern;

                // Start from absolute pitch blackness
                half3 color = half3(0.0h, 0.0h, 0.0h);

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);

                half echoActive = (half)_EchoParams.w;
                float echoRadius = _EchoParams.x;
                float echoMaxRange = max(_EchoParams.y, 0.001);
                float ringWidth = max(_EchoStyle.x, 0.05);
                half echoFade = (half)_EchoStyle.y;
                half ringIntensity = (half)_EchoStyle.z;
                half trailIntensity = (half)_EchoStyle.w;

                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    #if USE_CLUSTER_LIGHT_LOOP
                        int resolvedIndex = lightIndex;
                    #else
                        int resolvedIndex = GetPerObjectLightIndex(lightIndex);
                    #endif

                    float3 lightPosWS = _AdditionalLightsPosition[resolvedIndex].xyz;
                    // Echo light has range ~16 m (1/range^2 ≈ 0.004); touch glow has range ~1.5 m (1/range^2 ≈ 0.444).
                    // Distinguishing by range avoids collision even when the player stands still after clapping.
                    float invRangeSqr = _AdditionalLightsAttenuation[resolvedIndex].x;
                    bool isEchoLight = (echoActive > 0.5h) && (invRangeSqr < 0.08) && (distance(lightPosWS, _EchoOrigin.xyz) < 0.35);
                    bool isTouchLight = (invRangeSqr >= 0.08) && (distance(lightPosWS, _TouchOrigin.xyz) < 0.35);

                    Light light = GetAdditionalLight(lightIndex, inputData.positionWS, half4(1.0h, 1.0h, 1.0h, 1.0h), true);

                    // Hardware shadow map attenuation guarantees geometry behind walls stays dark.
                    half shadowAtten = light.shadowAttenuation;
                    half NdotL = saturate(dot(normalWS, light.direction));

                    if (isEchoLight)
                    {
                        float d = distance(input.positionWS, _EchoOrigin.xyz);
                        if (d <= echoRadius + ringWidth && d <= echoMaxRange + ringWidth)
                        {
                            // Crisp expanding wavefront ring
                            float ringDist = abs(d - echoRadius);
                            half ring = (half)(1.0 - smoothstep(0.0, ringWidth, ringDist));

                            // Revealed interior behind the wavefront, fading with distance & time
                            half insideWave = (half)smoothstep(echoRadius + 0.05, echoRadius - ringWidth * 0.6, d);
                            half distFalloff = (half)saturate(1.0 - (d / echoMaxRange));
                            half trail = insideWave * distFalloff * distFalloff * trailIntensity;

                            // Grazing angle / subtle contour accent helps read walls & corners
                            half contour = lerp(0.55h, 1.0h, NdotL) + fresnel * 0.35h;

                            half3 ringCol = lerp(_EchoColor.rgb, _EdgeColor.rgb, fresnel * 0.5h) * (ring * ringIntensity);
                            half3 trailCol = (albedo * contour + _AmbientTint.rgb * 0.5h) * trail;

                            color += (ringCol + trailCol) * echoFade * shadowAtten;
                        }
                    }
                    else if (isTouchLight)
                    {
                        // Faint 1.5 m touch glow around player, also shadow-occluded by walls
                        float touchRadius = max(_TouchOrigin.w, 0.001);
                        float d = distance(input.positionWS, _TouchOrigin.xyz);
                        half touchFalloff = (half)saturate(1.0 - d / touchRadius);
                        touchFalloff *= touchFalloff;
                        half shade = lerp(0.35h, 1.0h, NdotL);
                        color += albedo * _TouchTint.rgb * (touchFalloff * shade * 0.42h) * shadowAtten;
                    }
                LIGHT_LOOP_END
                #endif

                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        // Required so maze walls/floors/ceilings cast occlusion shadows into the Echo Light shadow map
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = positionCS;
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DepthFrag(Varyings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
