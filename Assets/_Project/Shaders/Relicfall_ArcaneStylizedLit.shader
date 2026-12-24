Shader "Relicfall/ArcaneStylizedLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Painted Albedo (RGB) Alpha (A)", 2D) = "white" {}
        [MainColor] _BaseColor("Base Tint", Color) = (1,1,1,1)
        [NoScaleOffset] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Strength", Range(0, 2)) = 1.0
        [NoScaleOffset] _MaskMap("Mask (R:Metallic G:AO B:Detail A:Smoothness)", 2D) = "white" {}
        _Metallic("Metallic", Range(0, 1)) = 0.25
        _Smoothness("Smoothness", Range(0, 1)) = 0.52

        [Header(Arcane Painterly Shading)]
        _ShadowTint("Warm/Cool Shadow Tint", Color) = (0.24, 0.22, 0.32, 1)
        _RampThreshold("Shadow Terminator Threshold", Range(-0.5, 0.5)) = 0.05
        _RampSmoothness("Painterly Shadow Softness", Range(0.01, 0.5)) = 0.18
        _SpecularStep("Stylized Specular Cutoff", Range(0.1, 0.98)) = 0.76
        _SpecularStrength("Specular Intensity", Range(0, 2)) = 0.65

        [Header(Dual Rim Lighting)]
        [HDR] _RimColor("Sunlit Fresnel Rim Color", Color) = (1.0, 0.84, 0.55, 1)
        _RimPower("Rim Sharpness", Range(1.0, 8.0)) = 3.2
        _RimStrength("Rim Intensity", Range(0, 2)) = 0.85
        [HDR] _BackRimColor("Cool Fill Rim Color", Color) = (0.21, 0.89, 0.97, 1)
        _BackRimStrength("Cool Fill Strength", Range(0, 1.5)) = 0.35

        [Header(Relic Energy Emissive)]
        [NoScaleOffset] _EmissionMap("Emission Mask", 2D) = "black" {}
        [HDR] _EmissionColor("Relic Conduit Glow", Color) = (0.21, 0.89, 0.97, 1)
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
        LOD 250

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);     SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);     SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MaskMap);     SAMPLER(sampler_MaskMap);
            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _BumpScale;
                half   _Metallic;
                half   _Smoothness;
                half4  _ShadowTint;
                half   _RampThreshold;
                half   _RampSmoothness;
                half   _SpecularStep;
                half   _SpecularStrength;
                half4  _RimColor;
                half   _RimPower;
                half   _RimStrength;
                half4  _BackRimColor;
                half   _BackRimStrength;
                half4  _EmissionColor;
                half   _PulseSpeed;
                half   _PulseAmount;
                half   _HitFlash;
            CBUFFER_END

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
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                half4 albedoSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                half4 maskSample   = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, IN.uv);
                half3 normalTS     = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);

                float3 N = normalize(IN.normalWS);
                float3 T = normalize(IN.tangentWS.xyz);
                float3 B = cross(N, T) * IN.tangentWS.w;
                float3 normalWS = normalize(mul(normalTS, float3x3(T, B, N)));

                float3 viewDirWS = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half NdotL = dot(normalWS, mainLight.direction);
                half shadowAtten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                // Soft Arcane-style painterly shadow ramp (never harsh flat cartoons)
                half litTerm = smoothstep(_RampThreshold - _RampSmoothness, _RampThreshold + _RampSmoothness, NdotL) * shadowAtten;
                half ao = lerp(1.0h, maskSample.g, 0.7h);
                half3 diffuseLight = lerp(_ShadowTint.rgb, mainLight.color.rgb, litTerm) * ao;

                // Stylized crisp brushstroke specular highlight
                float3 halfVec = normalize(mainLight.direction + viewDirWS);
                half NdotH = saturate(dot(normalWS, halfVec));
                half smoothVal = saturate(_Smoothness * maskSample.a);
                half specPower = exp2(10.0h * smoothVal + 1.0h);
                half specRaw = pow(NdotH, specPower);
                half stylizedSpec = smoothstep(_SpecularStep - 0.08h, _SpecularStep + 0.08h, specRaw) * litTerm;
                half3 specColor = lerp(half3(1, 1, 1), albedoSample.rgb, _Metallic * maskSample.r);
                half3 specular = specColor * mainLight.color.rgb * stylizedSpec * _SpecularStrength;

                // Dual Fresnel Rim Lighting (warm sun rim + cool cyan shadow fill)
                half fresnel = pow(1.0h - saturate(dot(normalWS, viewDirWS)), _RimPower);
                half sunMask = smoothstep(-0.2h, 0.65h, NdotL);
                half3 warmRim = _RimColor.rgb * smoothstep(0.25h, 0.78h, fresnel) * sunMask * _RimStrength;
                half3 coolRim = _BackRimColor.rgb * smoothstep(0.32h, 0.85h, fresnel) * (1.0h - sunMask) * _BackRimStrength;

                // Spherical Harmonics indirect bounce
                half3 indirect = SampleSH(normalWS) * 0.45h * ao;

                // Additional mobile point lights (campfire, holo-table, explosions)
                half3 addLightAccum = 0;
                #ifdef _ADDITIONAL_LIGHTS
                uint count = GetAdditionalLightsCount();
                for (uint i = 0u; i < count; ++i)
                {
                    Light addLight = GetAdditionalLight(i, IN.positionWS);
                    half addNdotL = saturate(dot(normalWS, addLight.direction));
                    half addRamp = smoothstep(0.05h, 0.45h, addNdotL);
                    addLightAccum += addLight.color * addLight.distanceAttenuation * addRamp;
                }
                #endif

                // Pulsing Relic Energy Emissive
                half pulse = 1.0h + sin(_Time.y * _PulseSpeed) * _PulseAmount;
                half3 emission = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb * _EmissionColor.rgb * pulse;

                half3 color = albedoSample.rgb * (diffuseLight + indirect + addLightAccum) + specular + warmRim + coolRim + emission;
                color = lerp(color, half3(1.0h, 0.96h, 0.88h), _HitFlash);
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
