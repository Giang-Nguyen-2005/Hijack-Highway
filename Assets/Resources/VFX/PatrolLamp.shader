Shader "HijackHighway/PatrolLamp"
{
    Properties { _Color ("Tint",Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            half4 _Color;
            float4 Vert(float3 p:POSITION):SV_POSITION { return TransformObjectToHClip(p); }
            half4 Frag():SV_Target { return _Color; }
            ENDHLSL
        }
    }
}
