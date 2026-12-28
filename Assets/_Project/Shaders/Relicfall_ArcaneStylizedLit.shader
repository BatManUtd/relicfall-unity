Shader "Relicfall/ArcaneStylizedLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Painted Albedo (RGB) Alpha (A)", 2D) = "white" {}
        [MainColor] _BaseColor("Base Tint", Color) = (1,1,1,1)
        [NoScaleOffset] _BumpMap("Tangent Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Strength", Range(0, 2)) = 1.0
        [NoScaleOffset] _RoughnessMap("Roughness Map (G)", 2D) = "white" {}
        _RoughnessScale("Roughness Multiplier", Range(0.05, 1.5)) = 0.55
        [NoScaleOffset] _OcclusionMap("Ambient Occlusion Map (G)", 2D) = "white" {}
        _OcclusionStrength("AO Strength", Range(0, 1)) = 0.75
        _Metallic("Metallic", Range(0, 1)) = 0.28

        [Header(Procedural 3D Noise Brushwork)]
        _NoiseScale("Procedural Noise Scale", Range(1, 32)) = 10.0
        _NoiseRoughnessInfluence("Noise Roughness Breakup", Range(0, 0.45)) = 0.16
        _NoiseColorInfluence("Noise Albedo Brush Breakup", Range(0, 0.35)) = 0.10

        [Header(Arcane Painterly Shading & Soft Shadows)]
        _ShadowTint("Warm/Cool Shadow Tint", Color) = (0.22, 0.20, 0.30, 1)
        _RampThreshold("Shadow Terminator Threshold", Range(-0.5, 0.5)) = 0.04
        _RampSmoothness("Painterly Shadow Softness", Range(0.01, 0.5)) = 0.18
        _SpecularStep("Stylized Specular Cutoff", Range(0.1, 0.98)) = 0.74
        _SpecularStrength("Specular Intensity", Range(0, 2)) = 0.72

        [Header(Subsurface Scattering SSS)]
        _SubsurfaceColor("SSS Warm Transmission Color", Color) = (0.98, 0.42, 0.24, 1)
        _SubsurfaceWeight("SSS Strength (Skin / Cloak / Crystals)", Range(0, 1.5)) = 0.35
        _SubsurfacePower("SSS Wrap Falloff", Range(1.0, 8.0)) = 2.6

        [Header(Dual Fresnel Rimlight)]
        [HDR] _RimColor("Sunlit Fresnel Rim Color", Color) = (1.0, 0.84, 0.55, 1)
        _RimPower("Rim Sharpness", Range(1.0, 8.0)) = 3.1
        _RimStrength("Rim Intensity", Range(0, 2.5)) = 0.90
        [HDR] _BackRimColor("Cool Cyan Fill Rim Color", Color) = (0.21, 0.89, 0.97, 1)
        _BackRimStrength("Cool Fill Strength", Range(0, 1.8)) = 0.42

        [Header(HDR Emissive Bloom Conduits)]
        [NoScaleOffset] _EmissionMap("Emission Mask", 2D) = "black" {}
        [HDR] _EmissionColor("Relic Conduit Glow", Color) = (0.21, 1.35, 1.55, 1)
        _PulseSpeed("Conduit Pulse Speed", Range(0, 8)) = 2.2
        _PulseAmount("Conduit Pulse Amplitude", Range(0, 0.6)) = 0.22

        [Header(Hit Flash Override)]
        _HitFlash("Hit Flash Amount", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS  : POSITION;
                float3 normalOS    : NORMAL;
                float4 tangentOS   : TANGENT;
                float2 uv          : TEXCOORD0;
                float2 lightmapUV  : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float4 tangentWS   : TEXCOORD3;
                float  fogFactor   : TEXCOORD4;
                DECLARE_LIGHTMAP_OR_SH(lightmapUV, vertexSH, 5);
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);      SAMPLER(sampler_BumpMap);
            TEXTURE2D(_RoughnessMap); SAMPLER(sampler_RoughnessMap);
            TEXTURE2D(_OcclusionMap); SAMPLER(sampler_OcclusionMap);
            TEXTURE2D(_EmissionMap);  SAMPLER(sampler_EmissionMap);

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(half4, _BaseColor)
                UNITY_DEFINE_INSTANCED_PROP(half,  _HitFlash)
            UNITY_INSTANCING_BUFFER_END(Props)

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half   _BumpScale;
                half   _RoughnessScale;
                half   _OcclusionStrength;
                half   _Metallic;
                float  _NoiseScale;
                half   _NoiseRoughnessInfluence;
                half   _NoiseColorInfluence;
                half4  _ShadowTint;
                half   _RampThreshold;
                half   _RampSmoothness;
                half   _SpecularStep;
                half   _SpecularStrength;
                half4  _SubsurfaceColor;
                half   _SubsurfaceWeight;
                half   _SubsurfacePower;
                half4  _RimColor;
                half   _RimPower;
                half   _RimStrength;
                half4  _BackRimColor;
                half   _BackRimStrength;
                half4  _EmissionColor;
                half   _PulseSpeed;
                half   _PulseAmount;
            CBUFFER_END

            // Compact 3D Procedural Value Noise for organic painterly breakup
            half Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            half ProceduralNoise3D(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);

                half n000 = Hash31(i + float3(0, 0, 0));
                half n100 = Hash31(i + float3(1, 0, 0));
                half n010 = Hash31(i + float3(0, 1, 0));
                half n110 = Hash31(i + float3(1, 1, 0));
                half n001 = Hash31(i + float3(0, 0, 1));
                half n101 = Hash31(i + float3(1, 0, 1));
                half n011 = Hash31(i + float3(0, 1, 1));
                half n111 = Hash31(i + float3(1, 1, 1));

                half nx00 = lerp(n000, n100, f.x);
                half nx10 = lerp(n010, n110, f.x);
                half nx01 = lerp(n001, n101, f.x);
                half nx11 = lerp(n011, n111, f.x);
                half nxy0 = lerp(nx00, nx10, f.y);
                half nxy1 = lerp(nx01, nx11, f.y);
                return lerp(nxy0, nxy1, f.z);
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS   = normInputs.normalWS;
                OUT.tangentWS  = float4(normInputs.tangentWS, IN.tangentOS.w);
                OUT.uv         = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor  = ComputeFogFactor(posInputs.positionCS.z);

                OUTPUT_LIGHTMAP_UV(IN.lightmapUV, unity_LightmapST, OUT.lightmapUV);
                OUTPUT_SH(OUT.normalWS, OUT.vertexSH);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half4 baseColorProp = UNITY_ACCESS_INSTANCED_PROP(Props, _BaseColor);
                half  hitFlashProp  = UNITY_ACCESS_INSTANCED_PROP(Props, _HitFlash);

                // Multi-octave Procedural Noise in world space
                half procN = ProceduralNoise3D(IN.positionWS * _NoiseScale) * 0.65h
                           + ProceduralNoise3D(IN.positionWS * (_NoiseScale * 2.3)) * 0.35h;

                half4 albedoSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * baseColorProp;
                albedoSample.rgb *= (1.0h + (procN - 0.5h) * _NoiseColorInfluence);

                // Dedicated Roughness Map + Procedural Noise breakup
                half roughSample = SAMPLE_TEXTURE2D(_RoughnessMap, sampler_RoughnessMap, IN.uv).g;
                half roughness = saturate(roughSample * _RoughnessScale + (procN - 0.5h) * _NoiseRoughnessInfluence);
                half smoothness = 1.0h - roughness;

                // Dedicated Ambient Occlusion Map
                half aoSample = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, IN.uv).g;
                half ao = lerp(1.0h, aoSample, _OcclusionStrength);

                // Tangent-space Normal Mapping
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                float3 N = normalize(IN.normalWS);
                float3 T = normalize(IN.tangentWS.xyz);
                float3 B = cross(N, T) * IN.tangentWS.w;
                float3 normalWS = normalize(mul(normalTS, float3x3(T, B, N)));

                float3 viewDirWS = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                // Soft Directional Shadows + Arcane Painterly Ramp
                half NdotL = dot(normalWS, mainLight.direction);
                half shadowAtten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                half litTerm = smoothstep(_RampThreshold - _RampSmoothness, _RampThreshold + _RampSmoothness, NdotL) * shadowAtten;
                half3 diffuseLight = lerp(_ShadowTint.rgb, mainLight.color.rgb, litTerm) * ao;

                // Subsurface Scattering (SSS): Wrapped diffuse + View-dependent backlit translucency
                half wrapDiffuse = saturate((NdotL + 0.45h) / 1.45h);
                float3 sssHalf = normalize(mainLight.direction + normalWS * 0.45);
                half backlit = pow(saturate(dot(viewDirWS, -sssHalf)), _SubsurfacePower);
                half3 sssContrib = _SubsurfaceColor.rgb * mainLight.color.rgb * (backlit * 0.75h + wrapDiffuse * (1.0h - litTerm) * 0.45h) * _SubsurfaceWeight * ao;

                // Stylized Specular Highlight driven by Roughness Map
                float3 halfVec = normalize(mainLight.direction + viewDirWS);
                half NdotH = saturate(dot(normalWS, halfVec));
                half specPower = exp2(9.5h * smoothness + 1.0h);
                half specRaw = pow(NdotH, specPower);
                half stylizedSpec = smoothstep(_SpecularStep - 0.08h, _SpecularStep + 0.08h, specRaw) * litTerm * smoothness;
                half3 specColor = lerp(half3(1, 1, 1), albedoSample.rgb, _Metallic);
                half3 specular = specColor * mainLight.color.rgb * stylizedSpec * _SpecularStrength;

                // Dual Fresnel Rimlight (Golden Sun Rim + Cool Cyan Fill Rim)
                half fresnel = pow(1.0h - saturate(dot(normalWS, viewDirWS)), _RimPower);
                half sunMask = smoothstep(-0.2h, 0.65h, NdotL);
                half3 warmRim = _RimColor.rgb * smoothstep(0.24h, 0.78h, fresnel) * sunMask * _RimStrength;
                half3 coolRim = _BackRimColor.rgb * smoothstep(0.32h, 0.86h, fresnel) * (1.0h - sunMask) * _BackRimStrength;

                // Baked Lightmaps + Light Probes Indirect GI
                half3 bakedGI = SAMPLE_GI(IN.lightmapUV, IN.vertexSH, normalWS) * ao;

                // Additional Dynamic Lights
                half3 addLightAccum = 0;
                #ifdef _ADDITIONAL_LIGHTS
                uint count = GetAdditionalLightsCount();
                for (uint i = 0u; i < count; ++i)
                {
                    Light addLight = GetAdditionalLight(i, IN.positionWS);
                    half addNdotL = saturate(dot(normalWS, addLight.direction));
                    addLightAccum += addLight.color * addLight.distanceAttenuation * smoothstep(0.05h, 0.45h, addNdotL);
                }
                #endif

                // HDR Emissive Conduits (triggers URP ACES Emissive Bloom)
                half pulse = 1.0h + sin(_Time.y * _PulseSpeed) * _PulseAmount;
                half3 emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb * _EmissionColor.rgb * pulse;

                half3 color = albedoSample.rgb * (diffuseLight + bakedGI + addLightAccum) + sssContrib + specular + warmRim + coolRim + emission;
                color = lerp(color, half3(1.1h, 1.0h, 0.9h), hitFlashProp);

                // Exponential / Distance Fog
                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
    FallBack "Universal Render Pipeline/Lit"
}
