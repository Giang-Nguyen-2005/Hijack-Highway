Shader "HijackHighway/HighwayContact"
{
    SubShader
    {
        Tags { "Queue"="Transparent-40" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 pos:SV_POSITION; half3 uv:TEXCOORD0; };
            Varyings Vert(float3 p:POSITION, half3 uv:TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(p);
                o.uv = uv;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half2 p = abs(i.uv.xy);
                half2 corner = max(0,p-half2(.45,.58));
                half shade = 1-smoothstep(.03,.41,length(corner));
                return half4(.012,.023,.07,shade*i.uv.z);
            }
            ENDHLSL
        }
    }
}
