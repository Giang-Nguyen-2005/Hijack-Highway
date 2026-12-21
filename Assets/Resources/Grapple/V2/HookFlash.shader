Shader "HijackHighway/HookFlash"
{
    Properties { _MainTex("Sheet",2D)="white"{} _Frame("Frame",Float)=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float _Frame;
            CBUFFER_END
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            V vert(float3 p:POSITION, float2 uv:TEXCOORD0)
            {
                V o;
                o.pos=TransformObjectToHClip(p);
                o.uv=(float2(fmod(_Frame,4.0),3-floor(_Frame/4.0))+lerp(.01,.99,uv))*.25;
                return o;
            }
            half4 frag(V i):SV_Target { return SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv); }
            ENDHLSL
        }
    }
}
