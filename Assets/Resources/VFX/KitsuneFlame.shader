// The menu stage goes dark for the entrance of Kitsune Striker (KitsuneFlames.cs): one see-through sheet over the
// whole picture, drawn after the stage and before the runner. Positions are clip space, the colour is linear.
Shader "HijackHighway/KitsuneFlame"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            struct V { float4 pos:SV_POSITION; half4 c:COLOR; };
            V Vert(float3 v:POSITION, half4 c:COLOR)
            {
                V o;
                o.pos=float4(v.xy,.5,1);
                o.c=c;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                #ifdef UNITY_COLORSPACE_GAMMA
                    i.c.rgb=LinearToSRGB(i.c.rgb);
                #endif
                return i.c;
            }
            ENDHLSL
        }
    }
}