Shader "HijackHighway/Skyline"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4x4 _Part[8];
            half4 _Signal;
            struct Out { float4 p:SV_POSITION; float3 world:TEXCOORD0; half3 rgb:COLOR; };
            Out Vert(float3 p:POSITION, half4 color:COLOR, float2 index:TEXCOORD0)
            {
                Out o;
                float3 local=mul(_Part[(int)index.x],float4(p,1)).xyz;
                o.world=TransformObjectToWorld(local);
                o.p=TransformWorldToHClip(o.world);
                o.rgb=color.rgb;
                if (color.g>.85 && color.b>.85 && color.r<.5) o.rgb=_Signal.rgb;
                return o;
            }
            half4 Frag(Out i):SV_Target
            {
                half3 n=normalize(cross(ddy(i.world),ddx(i.world)));
                half shade=.72h+.28h*abs(dot(n,half3(.35,.85,-.4)));
                return half4(i.rgb*shade,1);
            }
            ENDHLSL
        }
    }
}