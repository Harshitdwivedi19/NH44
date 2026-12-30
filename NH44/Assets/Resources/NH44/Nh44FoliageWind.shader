Shader "NH44/Foliage Wind"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.24, 0.36, 0.19, 1)
        _SSSColor ("Backlight SSS Color", Color) = (0.46, 0.58, 0.22, 1)
        _RimColor ("Fresnel Rim Color", Color) = (0.85, 0.82, 0.68, 1)
        _WindSpeed ("Wind Speed", Range(0, 4)) = 1.45
        _WindStrength ("Wind Strength", Range(0, 0.5)) = 0.12
        _Smoothness ("Wet Leaf Smoothness", Range(0, 1)) = 0.28
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 150

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _SSSColor;
                float4 _RimColor;
                float _WindSpeed;
                float _WindStrength;
                float _Smoothness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float fogCoord    : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float phase = posWS.x * 0.35 + posWS.z * 0.28 + _Time.y * _WindSpeed;
                float sway = sin(phase) * _WindStrength;
                float flutter = cos(phase * 2.3 + posWS.y) * (_WindStrength * 0.35);
                // Keep bottom of cluster mostly anchored while upper crown sways gently
                float mask = saturate(v.positionOS.y + 0.5);
                posWS.x += (sway + flutter) * mask;
                posWS.z += (sway * 0.65 - flutter) * mask;

                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogCoord = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);

                float ndl = saturate((dot(N, L) + 0.25) / 1.25);
                float atten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                // Soft subsurface backlight translucency through rain-damp foliage
                float sss = pow(saturate(dot(V, -L)), 3.0) * 0.55;
                float fresnel = pow(1.0 - saturate(dot(N, V)), 3.4) * 0.26;
                float3 H = normalize(L + V);
                float spec = pow(saturate(dot(N, H)), lerp(12.0, 48.0, _Smoothness)) * _Smoothness * 0.35 * atten;

                float3 albedo = _BaseColor.rgb;
                float3 col = albedo * SampleSH(N) * 0.85
                           + albedo * mainLight.color * ndl * atten
                           + _SSSColor.rgb * mainLight.color * sss
                           + _RimColor.rgb * fresnel
                           + mainLight.color * spec;
                col = MixFog(col, i.fogCoord);
                return float4(col, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex VertS
            #pragma fragment FragS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings VertS(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(TransformObjectToWorld(v.positionOS.xyz));
                return o;
            }
            float4 FragS(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
