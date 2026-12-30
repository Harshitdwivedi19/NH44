Shader "NH44/Planar Water"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Mirror); SAMPLER(sampler_Mirror);
            TEXTURE2D(_Weather); SAMPLER(sampler_Weather);
            float4x4 _MirrorVP;
            float _Lake, _Rain, _Daylight, _Valid;
            struct Varyings { float4 clip : SV_POSITION; float3 ws : TEXCOORD0; float2 uv : TEXCOORD1; float fog : TEXCOORD2; };
            Varyings Vert(float3 pos : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.ws = TransformObjectToWorld(pos);
                o.clip = TransformWorldToHClip(o.ws);
                o.uv = 2*uv-1;
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.ws.xz;
                float edge = SAMPLE_TEXTURE2D(_Weather,sampler_Weather,p*.023).r;
                float shore = 1 - length(i.uv) - (.92-.68*_Lake)*edge;
                float alpha = smoothstep(0,.085,shore);
                float4 projected = mul(_MirrorVP, float4(i.ws,1));
                float2 uv = .5+.5*(projected.xy/max(.0001,projected.w));
                #if UNITY_UV_STARTS_AT_TOP
                    uv.y = 1-uv.y;
                #endif
                float2 waves = float2(SAMPLE_TEXTURE2D(_Weather,sampler_Weather,p*float2(.021,.08)+_Time.y*.012).r,
                    SAMPLE_TEXTURE2D(_Weather,sampler_Weather,p*float2(.061,.14)-_Time.y*.018).r)-.5;
                uv += waves*(.007+.024*_Lake+.013*_Rain);
                float2 fade = saturate(min(uv,1-uv)*18);
                float weight = _Valid*fade.x*fade.y*step(.001,projected.w);
                float3 reflection = SAMPLE_TEXTURE2D(_Mirror,sampler_Mirror,saturate(uv)).rgb;
                reflection = lerp(unity_FogColor.rgb,reflection,weight);
                float3 normal = normalize(float3(waves.x*.11,1,waves.y*.11));
                float view = saturate(dot(normal,normalize(_WorldSpaceCameraPos-i.ws)));
                float fresnel = .19+.81*pow(1-view,4);
                float3 bed = lerp(float3(.04,.042,.038),float3(.022,.106,.095),_Lake)*(.1+_Daylight);
                float3 color = lerp(bed,reflection,fresnel);
                return float4(MixFog(color,i.fog), alpha*lerp(.56+.26*_Rain,.98,_Lake));
            }
            ENDHLSL
        }
    }
}
