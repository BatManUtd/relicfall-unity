Shader "Relicfall/VolumetricFogScatter"
{
    Properties
    {
        _FogColor("Volumetric Haze Color", Color) = (0.86, 0.58, 0.36, 1)
        [HDR] _SunScatterColor("Golden Sun Shaft Scatter", Color) = (1.35, 0.96, 0.55, 1)
        _Density("Height Fog Density", Range(0, 0.08)) = 0.018
        _HeightFalloff("Height Falloff", Range(0.05, 1.5)) = 0.28
        _BaseHeight("Fog Base Altitude", Float) = 0.0
        _Anisotropy("Mie Scattering Anisotropy (g)", Range(0.0, 0.92)) = 0.68
        _StepCount("Raymarch Steps", Range(8, 24)) = 12
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "VolumetricFogPass"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { uint vertexID : SV_VertexID; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            TEXTURE2D(_BlitTexture); SAMPLER(sampler_BlitTexture);

            CBUFFER_START(UnityPerMaterial)
                half4 _FogColor;
                half4 _SunScatterColor;
                float _Density;
                float _HeightFalloff;
                float _BaseHeight;
                float _Anisotropy;
                float _StepCount;
            CBUFFER_END

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = GetFullScreenTriangleVertexPosition(IN.vertexID);
                OUT.uv = GetFullScreenTriangleTexCoord(IN.vertexID);
                return OUT;
            }

            // Henyey-Greenstein Mie phase function for golden volumetric god-rays
            half HenyeyGreenstein(half cosTheta, half g)
            {
                half g2 = g * g;
                return (1.0h - g2) / (4.0h * 3.14159h * pow(max(0.001h, 1.0h + g2 - 2.0h * g * cosTheta), 1.5h));
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                half4 sceneCol = SAMPLE_TEXTURE2D(_BlitTexture, sampler_BlitTexture, IN.uv);
                float rawDepth = SampleSceneDepth(IN.uv);
                float3 worldPos = ComputeWorldSpacePosition(IN.uv, rawDepth, UNITY_MATRIX_I_VP);

                float3 camPos = _WorldSpaceCameraPos;
                float3 ray = worldPos - camPos;
                float maxDist = min(length(ray), 85.0);
                float3 rayDir = ray / max(0.0001, length(ray));

                Light mainLight = GetMainLight();
                half cosTheta = dot(rayDir, mainLight.direction);
                half phase = HenyeyGreenstein(cosTheta, _Anisotropy);

                int steps = (int)clamp(_StepCount, 8.0, 24.0);
                float stepLen = maxDist / steps;
                float opticalDepth = 0.0;

                for (int i = 0; i < steps; i++)
                {
                    float dist = (i + 0.5) * stepLen;
                    float3 p = camPos + rayDir * dist;
                    float heightFactor = exp(-max(0.0, p.y - _BaseHeight) * _HeightFalloff);
                    // Subtle animated dust turbulence
                    float dustWave = 0.8 + 0.2 * sin(p.x * 0.25 + _Time.y * 0.4) * cos(p.z * 0.25 - _Time.y * 0.3);
                    opticalDepth += _Density * heightFactor * dustWave * stepLen;
                }

                half transmittance = exp(-opticalDepth);
                half3 inScatter = _FogColor.rgb + _SunScatterColor.rgb * saturate(phase * 1.8h);
                half3 finalCol = sceneCol.rgb * transmittance + inScatter * (1.0h - transmittance);
                return half4(finalCol, 1.0h);
            }
            ENDHLSL
        }
    }
}
