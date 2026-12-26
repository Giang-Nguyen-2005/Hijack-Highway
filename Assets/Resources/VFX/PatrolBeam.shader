Shader "HijackHighway/PatrolBeam"
{
    Properties
    {
        _Aim ("Ground displacement",Vector)=(0,-6,0,0)
        _Power ("Lamp intensity",Range(0,1))=0
        _Heat ("Red while it takes aim",Range(0,1))=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-30" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha One
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Aim;
                float _Power, _Heat;
            CBUFFER_END

            struct Varyings
            {
                float4 pos:SV_POSITION;
                float4 data:TEXCOORD0;
            };

            Varyings Vert(float3 v:POSITION)
            {
                Varyings o;
                float3 origin=TransformObjectToWorld(float3(0,0,0));
                float3 world;
                if(v.y>1.5)
                {
                    world=origin+.89*(UNITY_MATRIX_I_V._m00_m10_m20*v.x+UNITY_MATRIX_I_V._m01_m11_m21*v.z);
                    o.data=float4(v.xz,0,1);
                }
                else
                {
                    float2 radius=lerp(float2(.13,.13),float2(2.4,3.4)*_Power,v.y);
                    world=origin+_Aim.xyz*v.y;
                    world.xz+=v.xz*radius;
                    // Fade at the projected silhouette, even at a shallow search angle.
                    float3 tangent=float3(-v.z*radius.x,0,v.x*radius.y);
                    float3 slope=_Aim.xyz+float3(v.x*(2.4*_Power-.13),0,v.z*(3.4*_Power-.13));
                    float3 normal=normalize(cross(tangent,slope));
                    float viewDot=dot(normal,GetWorldSpaceNormalizeViewDir(world));
                    o.data=float4(viewDot,v.y,0,0);
                }
                o.pos=TransformWorldToHClip(world);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half alpha;
                if(i.data.w>.5)
                {
                    half r=length(i.data.xy);
                    half halo=saturate(1-r);
                    alpha=saturate(halo*halo*halo+.78*(1-smoothstep(.11,.22,r)));
                }
                else
                {
                    half t=i.data.y;
                    half feather=smoothstep(0,.46,abs(i.data.x));
                    alpha=feather*(.044+.145*(1-t)*(1-t))*(1-smoothstep(.78,1,t));
                }
                return half4(lerp(half3(1,.941,.735),half3(1,.13,.06),_Heat),saturate(alpha*(1+1.6*_Heat))*_Power);
            }
            ENDHLSL
        }
    }
}
