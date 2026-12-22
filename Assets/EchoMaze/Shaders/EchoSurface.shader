Shader "EchoMaze/EchoSurface"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.28, 0.36, 0.38, 1)
        _BandColor ("Recessed Band / Trim Color", Color) = (0.09, 0.13, 0.14, 1)
        _EdgeColor ("Edge Tint", Color) = (0.64, 0.82, 0.84, 1)
        _AmbientTint ("Echo Ambient Tint", Color) = (0.05, 0.09, 0.10, 1)
        _TouchTint ("Touch Glow Tint", Color) = (0.36, 0.49, 0.52, 1)
        _SurfaceGrain ("Surface Weathering Strength", Range(0, 1)) = 0.42
        _PatternScale ("Surface Pattern Scale", Float) = 1.0
        _Smoothness ("Damp Specular Strength", Range(0, 1)) = 0.32
        _SurfaceMode ("Surface Mode (0=Wall,1=Floor,2=Ceiling,3=Entity/Trim)", Float) = 0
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
                half4 _BandColor;
                half4 _EdgeColor;
                half4 _AmbientTint;
                half4 _TouchTint;
                half _SurfaceGrain;
                half _PatternScale;
                half _Smoothness;
                half _SurfaceMode;
            CBUFFER_END

            // Global echo uniforms driven by EchoController using scaled game time
            float4 _EchoOrigin;      // xyz = clap world pos, w = unused
            float4 _EchoParams;      // x = current radius (m), y = max range (m), z = time since clap (s), w = active (0 or 1)
            float4 _EchoStyle;       // x = ring width (m), y = fade multiplier (0..1), z = ring intensity, w = trail intensity
            float4 _EchoColor;       // rgb = pulse hue
            float4 _TouchOrigin;     // xyz = player touch glow world pos, w = touch radius (m)
            float4 _ScreenLightParams; // x = near-field ambient vis, y = brightness boost, z = shadow gamma, w = initialized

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

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm2(float2 p)
            {
                float v = 0.0;
                float a = 0.55;
                v += ValueNoise(p) * a; p *= 2.07; a *= 0.5;
                v += ValueNoise(p) * a; p *= 2.13; a *= 0.5;
                v += ValueNoise(p) * a;
                return v;
            }

            // Procedural industrial corridor surface evaluator (zero texture memory for WebGL).
            // Outputs albedo, bumped world-space normal, and local specular/damp mask.
            void EvaluateIndustrialSurface(
                float3 posWS,
                float3 baseNormalWS,
                out half3 outAlbedo,
                out float3 outNormalWS,
                out half outSpecMask)
            {
                int mode = (int)round(_SurfaceMode);
                outAlbedo = _BaseColor.rgb;
                outNormalWS = baseNormalWS;
                outSpecMask = 0.35h;

                // Determine primary planar UVs based on dominant world normal axis
                float3 absN = abs(baseNormalWS);
                float2 wallUV = absN.x > absN.z ? posWS.zy : posWS.xy;
                wallUV.x *= _PatternScale;

                if (mode == 0)
                {
                    // Industrial corridor wall:
                    //   0.00 - 0.56 m : dark heavy baseboard / plinth
                    //   0.56 - 1.38 m : horizontal ribbed panel
                    //   1.38 - 1.94 m : recessed smooth dark steel mid-band
                    //   1.94 - 2.82 m : upper horizontal ribbed panel
                    //   2.82 - 3.60 m : dark soffit / cornice transition
                    float y = posWS.y;
                    float x = wallUV.x;

                    float fineGrime = Fbm2(float2(x * 2.1, y * 2.4));
                    float macroGrime = Fbm2(float2(x * 0.55, y * 0.65) + 11.7);
                    float streak = ValueNoise(float2(x * 5.2, y * 0.9));
                    float grit = lerp(1.0, 0.58 + 0.55 * fineGrime - 0.18 * (1.0 - streak), (float)_SurfaceGrain);

                    // Vertical panel seams every 2.0 m
                    float seamCoord = abs(frac(x * 0.5) - 0.5);
                    float seamMask = 1.0 - smoothstep(0.0, 0.018, seamCoord);
                    float seamBevel = (frac(x * 0.5) < 0.04 ? -1.0 : (frac(x * 0.5) > 0.96 ? 1.0 : 0.0));

                    float plinth = 1.0 - smoothstep(0.54, 0.59, y);
                    float plinthLip = smoothstep(0.53, 0.56, y) * (1.0 - smoothstep(0.59, 0.63, y));
                    float midBand = smoothstep(1.36, 1.41, y) * (1.0 - smoothstep(1.91, 1.96, y));
                    float midTrim = (smoothstep(1.34, 1.37, y) * (1.0 - smoothstep(1.40, 1.43, y)))
                                  + (smoothstep(1.90, 1.93, y) * (1.0 - smoothstep(1.96, 1.99, y)));
                    float cornice = smoothstep(2.78, 2.86, y);
                    float corniceLip = smoothstep(2.76, 2.80, y) * (1.0 - smoothstep(2.83, 2.87, y));

                    // Horizontal corrugated ribbing inside lower and upper wall panels
                    float inRibZone = (1.0 - plinth) * (1.0 - midBand) * (1.0 - cornice);
                    float ribPhase = sin(y * 74.0);
                    float ribShade = lerp(1.0, 0.72 + 0.28 * (ribPhase * 0.5 + 0.5), inRibZone);
                    float ribSlope = cos(y * 74.0) * inRibZone * 0.26;

                    // Subtle base-of-wall AO & ceiling shadow falloff
                    float verticalAO = smoothstep(0.0, 0.35, y) * lerp(1.0, 0.52, smoothstep(2.7, 3.6, y));

                    // Mix base steel-concrete vs dark plinth/mid-band/cornice
                    float darkBandMix = saturate(plinth * 0.88 + midBand * 0.78 + cornice * 0.90);
                    half3 surfCol = lerp(_BaseColor.rgb, _BandColor.rgb, (half)darkBandMix);
                    surfCol *= (half)(grit * ribShade * lerp(0.55, 1.0, verticalAO));
                    surfCol *= (half)(1.0 - seamMask * 0.65);

                    // Subtle edge catch on lips/trims
                    surfCol = lerp(surfCol, _EdgeColor.rgb * 0.45h, (half)(saturate(plinthLip * 0.5 + midTrim * 0.35 + corniceLip * 0.4)));
                    // Darken damp splotches slightly for realistic weathered look
                    surfCol *= (half)lerp(0.84, 1.12, macroGrime);

                    // Bump tangent normal along horizontal ribs & vertical seams
                    float3 tangentX = absN.x > absN.z ? float3(0, 0, 1) : float3(1, 0, 0);
                    float lipSlope = (plinthLip - corniceLip) * 0.32;
                    outNormalWS = normalize(baseNormalWS + float3(0.0, ribSlope + lipSlope, 0.0) + tangentX * (seamBevel * 0.22));
                    outSpecMask = (half)(lerp(0.28, 0.82, midBand * 0.8 + plinth * 0.65) * (0.65 + 0.45 * macroGrime));
                    outAlbedo = surfCol;
                }
                else if (mode == 1)
                {
                    // Industrial bolted concrete/metal floor plates
                    float2 p = posWS.xz * (0.85 * _PatternScale);
                    float2 tile = floor(p);
                    float2 f = frac(p);
                    float tileRand = Hash21(tile);

                    // Recessed plate seams + thin inner lip
                    float edgeDist = min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y));
                    float seam = 1.0 - smoothstep(0.012, 0.032, edgeDist);
                    float innerGroove = smoothstep(0.055, 0.072, edgeDist) * (1.0 - smoothstep(0.072, 0.088, edgeDist));

                    // Subtle corner & mid-edge rivets/bolts
                    float2 sym = abs(f - 0.5);
                    float dCornerBolt = length(sym - float2(0.39, 0.39));
                    float dMidBoltX = length(sym - float2(0.39, 0.0));
                    float dMidBoltY = length(sym - float2(0.0, 0.39));
                    float bolt = 1.0 - smoothstep(0.018, 0.030, min(dCornerBolt, min(dMidBoltX, dMidBoltY)));

                    // Grime & speckled aggregate concrete noise
                    float grit = Fbm2(posWS.xz * 4.8);
                    float damp = Fbm2(posWS.xz * 0.48 + 3.1);
                    float tileTint = lerp(0.86, 1.14, tileRand);

                    half3 plateCol = lerp(_BaseColor.rgb, _BandColor.rgb, (half)(seam * 0.85 + innerGroove * 0.25 + bolt * 0.58));
                    plateCol *= (half)(tileTint * lerp(1.0, 0.65 + 0.62 * grit, (float)_SurfaceGrain));
                    // Subtle damp darker puddles catching sharper specular
                    plateCol *= (half)lerp(0.80, 1.10, damp);

                    // Micro-bevel bump at plate edges
                    float bx = (f.x < 0.05 ? -1.0 : (f.x > 0.95 ? 1.0 : 0.0));
                    float bz = (f.y < 0.05 ? -1.0 : (f.y > 0.95 ? 1.0 : 0.0));
                    outNormalWS = normalize(baseNormalWS + float3(bx * 0.14, 0.0, bz * 0.14));
                    outSpecMask = (half)(lerp(0.22, 0.92, smoothstep(0.38, 0.72, damp)) * (1.0 - seam * 0.8));
                    outAlbedo = plateCol;
                }
                else if (mode == 2)
                {
                    // Dark ribbed industrial ceiling coffers
                    float2 p = posWS.xz * (0.5 * _PatternScale);
                    float2 f = frac(p);
                    float beam = 1.0 - smoothstep(0.04, 0.09, min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y)));
                    float fineRib = sin(posWS.z * 26.0) * 0.08 + 0.92;
                    float noise = Fbm2(posWS.xz * 1.4);

                    half3 col = lerp(_BaseColor.rgb, _BandColor.rgb, (half)(beam * 0.82));
                    col *= (half)(fineRib * lerp(0.75, 1.1, noise));
                    outSpecMask = (half)(0.18 + beam * 0.25);
                    outAlbedo = col;
                }
                else
                {
                    // Entity / bulkhead trim (dark weathered metal)
                    float n = Fbm2(float2(wallUV.x * 2.5, posWS.y * 2.5));
                    float subtleRib = absN.y < 0.5 ? (0.88 + 0.12 * sin(posWS.y * 36.0)) : 1.0;
                    outAlbedo = _BaseColor.rgb * (half)(subtleRib * lerp(1.0, 0.75 + 0.45 * n, (float)_SurfaceGrain));
                    outSpecMask = 0.45h;
                }
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 baseNormalWS = normalize(input.normalWS);
                float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                half3 albedo;
                float3 normalWS;
                half specMask;
                EvaluateIndustrialSurface(input.positionWS, baseNormalWS, albedo, normalWS, specMask);

                float NdotV = saturate(dot(normalWS, viewDirWS));
                half fresnel = pow(1.0h - (half)NdotV, 2.8h);

                // Start from absolute pitch blackness, plus optional player-controlled near-field Screen Light
                // (preserves abyssal far corridors & keeps the void-black entity hidden in the dark!)
                half ambientVis = _ScreenLightParams.w > 0.5 ? (half)_ScreenLightParams.x : 0.036h;
                half brightnessBoost = _ScreenLightParams.w > 0.5 ? (half)_ScreenLightParams.y : 1.32h;
                half shadowGamma = _ScreenLightParams.w > 0.5 ? (half)_ScreenLightParams.z : 1.24h;

                half3 color = half3(0.0h, 0.0h, 0.0h);
                int surfaceMode = (int)round(_SurfaceMode);
                if (surfaceMode != 3 && ambientVis > 0.001h)
                {
                    float camDist = distance(input.positionWS, _WorldSpaceCameraPos);
                    half nearMask = (half)smoothstep(10.5, 1.5, camDist);
                    half nearShade = lerp(0.55h, 1.0h, (half)NdotV);
                    color += albedo * half3(0.68h, 0.92h, 0.96h) * (ambientVis * nearMask * nearShade);
                }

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
                    float3 halfVec = normalize(light.direction + viewDirWS);
                    half spec = pow(saturate((half)dot(normalWS, halfVec)), 28.0h) * _Smoothness * specMask;

                    if (isEchoLight)
                    {
                        float d = distance(input.positionWS, _EchoOrigin.xyz);
                        if (d <= echoRadius + ringWidth && d <= echoMaxRange + ringWidth)
                        {
                            // Crisp expanding wavefront ring
                            float ringDist = abs(d - echoRadius);
                            half ring = (half)(1.0 - smoothstep(0.0, ringWidth, ringDist));

                            // Revealed corridor behind the wavefront, fading smoothly into abyssal darkness
                            half insideWave = (half)smoothstep(echoRadius + 0.08, echoRadius - ringWidth * 0.65, d);
                            half distFalloff = (half)saturate(1.0 - (d / echoMaxRange));
                            half smoothFalloff = distFalloff * distFalloff;
                            half trail = insideWave * smoothFalloff * trailIntensity;

                            // Directional shading + micro-rib specular sheen gives the steel-concrete tunnel look
                            half diff = lerp(0.28h, 1.15h, NdotL);
                            half3 ringCol = lerp(_EchoColor.rgb, _EdgeColor.rgb, fresnel * 0.6h) * (ring * ringIntensity * (0.45h + 0.55h * NdotL));
                            half3 trailCol = (albedo * diff * _EdgeColor.rgb * 1.15h + _AmbientTint.rgb * 0.35h + _EdgeColor.rgb * spec * 1.35h) * trail;
                            // Subtle rim on silhouette edges (reads pillars & doorways clearly)
                            trailCol += _EdgeColor.rgb * (fresnel * 0.16h * trail);

                            color += (ringCol + trailCol) * echoFade * shadowAtten * brightnessBoost;
                        }
                    }
                    else if (isTouchLight)
                    {
                        // Slightly boosted 1.5 m touch glow keeps cooldown playable without brightening corridors
                        float touchRadius = max(_TouchOrigin.w, 0.001);
                        float d = distance(input.positionWS, _TouchOrigin.xyz);
                        half touchFalloff = (half)saturate(1.0 - d / touchRadius);
                        touchFalloff = pow(touchFalloff, 1.45h);
                        half shade = lerp(0.35h, 1.15h, NdotL);
                        color += (albedo * _TouchTint.rgb * shade + _TouchTint.rgb * spec * 1.1h) * (touchFalloff * 1.22h * brightnessBoost) * shadowAtten;
                    }
                LIGHT_LOOP_END
                #endif

                // Subtle gamma lift fights OLED/LCD near-black crush on phones without turning fog milky grey
                color = MixFog(color, input.fogFactor);
                if (shadowGamma > 1.001h)
                {
                    color = pow(max(color, half3(0.0h, 0.0h, 0.0h)), 1.0h / shadowGamma);
                }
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
