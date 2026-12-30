Shader "NH44/Verge"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _Patch; // centre x, y, z, radius
            float _Daylight;
            struct Varyings { float4 clip : SV_POSITION; half3 color : TEXCOORD0; float fog : TEXCOORD1; };
            float3 random3(float v)
            {
                float3 x = frac(v*float3(.1031,.11369,.13787));
                x += dot(x, x.yzx + 19.19);
                return frac((x.xxy + x.yzz)*x.zyx);
            }
            Varyings Vert(float3 pos : POSITION, uint id : SV_InstanceID)
            {
                Varyings o;
                float3 r = random3(id + dot(_Patch.xz, float2(1.71, .89)));
                float2 dir = float2(cos(6.283*r.x),sin(6.283*r.x));
                float3 anchor = _Patch.xyz;
                anchor.xz += dir * sqrt(r.y)*_Patch.w;
                float height = pos.y;
                float size = (.16 + .31*r.z)*saturate((65-distance(_WorldSpaceCameraPos,anchor))*.0667);
                float3 world = anchor + pos*size;
                world.xz += height*height*size*(dir*.24 + float2(.14,.06)*sin(_Time.y*2.2+dot(anchor.xz,float2(.8,.3))));
                o.clip = TransformWorldToHClip(world);
                o.fog = ComputeFogFactor(o.clip.z);
                o.color = lerp(half3(.054,.133,.021),half3(.48,.41,.104),r.z)
                        * (.38+.86*height) * (.065+_Daylight);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(MixFog(i.color,i.fog),1); }
            ENDHLSL
        }
    }
}
