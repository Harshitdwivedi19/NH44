Shader "NH44/Lamp Mist"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15" "RenderType"="Transparent" }
        Pass
        {
            Cull Front ZWrite Off ZTest Always Blend One One ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float4 _Cone; // lamp xyz, shaft length
            float4 _Scatter;
            struct Varyings { float4 clip : SV_POSITION; float3 ws : TEXCOORD0; };
            Varyings Vert(float3 pos : POSITION)
            {
                Varyings o;
                o.ws = TransformObjectToWorld(pos);
                o.clip = TransformWorldToHClip(o.ws);
                return o;
            }
            float4 Frag(Varyings i) : SV_Target
            {
                float3 delta = i.ws - _WorldSpaceCameraPos;
                float3 ray = normalize(delta);
                float eye = LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.clip)),_ZBufferParams);
                float endT = min(length(delta), eye/max(.001,dot(ray,-UNITY_MATRIX_V[2].xyz)));
                // Intersect the camera ray with the lamp's box, including when inside.
                float3 rel = _WorldSpaceCameraPos - _Cone.xyz;
                float3 size = float3(.49,1,.49)*_Cone.w;
                float3 nearFace = -step(0.0,ray)*size + float3(size.x,0,size.z)*step(ray,0.0);
                float3 t = (nearFace-rel)/(ray+1e-7);
                float startT = max(0,max(t.x,max(t.y,t.z)));
                float stride = max(0,endT-startT)/12;
                float jitter = frac(52.982*frac(dot(i.clip.xy,float2(.06711,.00584))));
                float sum = 0;
                [unroll] for(int s=0;s<12;s++)
                {
                    float3 p = (rel + ray*(startT + (jitter+s)*stride))/_Cone.w;
                    float depth = saturate(-p.y);
                    float radius = .045 + .43*depth;
                    float falloff = saturate(1-dot(p.xz,p.xz)/(radius*radius));
                    sum += falloff*falloff*(1-smoothstep(.77,1,depth))/(1+depth*depth*6);
                }
                return float4(_Scatter.rgb * (sum*stride/_Cone.w),0);
            }
            ENDHLSL
        }
    }
}
