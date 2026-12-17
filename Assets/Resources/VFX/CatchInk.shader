Shader "HijackHighway/CatchInk"
{
    SubShader
    {
        Tags { "Queue"="Transparent+42" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "CatchInk"
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float edge : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION, half4 color : COLOR, float edge : TEXCOORD0)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.color = color;
                #ifndef UNITY_COLORSPACE_GAMMA
                output.color.rgb = SRGBToLinear(color.rgb);
                #endif
                output.edge = edge;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // +/-1 are the two edges of a stroke. Feather only its outermost pixel.
                float softness = clamp(fwidth(input.edge), 0.025, 0.85);
                input.color.a *= smoothstep(0.0, softness, 1.0 - abs(input.edge));
                return input.color;
            }
            ENDHLSL
        }
    }
}
