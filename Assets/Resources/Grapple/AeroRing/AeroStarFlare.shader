Shader "HijackHighway/AeroStarFlare"
{
    // Crisp 4-point Anime Star Flare with built-in dark ink outline in a single draw call (vertex color r = 0 ink, 1 core).
    Properties
    {
        _Color ("Core Color", Color) = (1, 0.95, 0.62, 1)
        _Alpha ("Alpha", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+18" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Alpha;
            CBUFFER_END

            struct Attributes { float3 pos : POSITION; half4 color : COLOR; };
            struct Varyings   { float4 pos : SV_POSITION; half layer : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(v.pos);
                o.layer = v.color.r;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                clip(_Alpha - 0.02h);
                half3 ink = half3(0.035h, 0.055h, 0.125h);
                half3 col = lerp(ink, _Color.rgb, step(0.5h, i.layer));
                #ifndef UNITY_COLORSPACE_GAMMA
                    col = SRGBToLinear(saturate(col));
                #endif
                return half4(col, _Alpha);
            }
            ENDHLSL
        }
    }
}

