Shader "HijackHighway/Flipbook"
{
    Properties { [HideInInspector] _Depth ("Depth",Float) = 4
        [MainTexture] _MainTex ("Sheet", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent+16" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest [_Depth]
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            struct Data { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            Data Vert(float3 p:POSITION, float2 uv:TEXCOORD0, half4 color:COLOR)
            {
                Data o;
                o.pos=TransformObjectToHClip(p);
                o.uv=uv;
                o.color=color;
                return o;
            }
            half4 Frag(Data i):SV_Target
            {
                return SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv)*i.color;
            }
            ENDHLSL
        }
    }
}
