Shader "HijackHighway/PaperRingSolid"
{
    // The swing rings as solid hoops: opaque, unlit, one pass. The ink outline is part of the mesh (vertex alpha 1),
    // an outer shell turned inside out, so a ring is a single draw call and costs no blending on phones.
    Properties
    {
        _Paint ("Paint", Color) = (0.56, 0.96, 0.17, 1)
        _Shade ("Shaded side", Color) = (0.06, 0.62, 0.27, 1)
        _Shine ("Highlight", Color) = (0.95, 1, 0.66, 1)
        _Ink ("Ink", Color) = (0.03, 0.04, 0.10, 1)
        _Dim ("Dim", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+20" "RenderType"="Opaque" "IgnoreProjector"="True" }
        Pass
        {
            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Paint;
                half4 _Shade;
                half4 _Shine;
                half4 _Ink;
                half _Dim;
            CBUFFER_END

            struct Attributes
            {
                float3 pos    : POSITION;
                float3 normal : NORMAL;
                half4  color  : COLOR;
            };

            struct Varyings
            {
                float4 pos   : SV_POSITION;
                half   light : TEXCOORD0;
                half   ink   : TEXCOORD1;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(v.pos);
                half3 n = normalize((half3)TransformObjectToWorldDir(v.normal));
                o.light = dot(n, half3(-0.33h, 0.92h, -0.20h));
                o.ink = v.color.a;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Comic print: flat paint, a band of dots, a flat shaded side and one hard highlight.
                float2 cell = frac(float2(i.pos.x + i.pos.y, i.pos.x - i.pos.y) * (90.0 / _ScreenParams.x)) - 0.5;
                half dots = step(dot(cell, cell), 0.10);
                half3 col = _Paint.rgb;
                col = lerp(col, _Shade.rgb, saturate(step(i.light, 0.10h) * dots * 0.8h + step(i.light, -0.22h)));
                col = lerp(col, _Shine.rgb, step(0.86h, i.light));
                col = lerp(col, half3(0.42h, 0.46h, 0.56h), _Dim);
                return half4(lerp(col, _Ink.rgb, step(0.5h, i.ink)), 1.0h);
            }
            ENDHLSL
        }
    }
}