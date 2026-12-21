Shader "HijackHighway/GrappleComic"
{
    // Green Hook comic marks. One atlas (Resources/Grapple/Comic/ComicFX) stores data, not colour:
    // R silhouette (navy ink), G inner fill, B accent mix inside the fill, A brush order.
    // _Reveal sweeps the brush in (order <= _Reveal shows), _Erode eats it away (order < _Erode hides),
    // _Inkify drains the fill so the mark crumbles into bare ink. Vertex alpha fades ribbons.
    Properties
    {
        _MainTex ("Comic atlas", 2D) = "black" {}
        _Rect ("Atlas rect (uv x,y,w,h)", Vector) = (0,0,1,1)
        _Ink ("Ink", Color) = (0.063,0.094,0.169,1)
        _Fill ("Fill", Color) = (1,0.941,0.824,1)
        _Accent ("Accent", Color) = (0.549,1,0.302,1)
        _Reveal ("Reveal", Float) = 2
        _Erode ("Erode", Float) = -1
        _Inkify ("Inkify", Range(0,1)) = 0
        _Alpha ("Alpha", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+16" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _Rect;
                half4 _Ink;
                half4 _Fill;
                half4 _Accent;
                half _Reveal;
                half _Erode;
                half _Inkify;
                half _Alpha;
            CBUFFER_END

            struct Attributes { float3 pos:POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half fade:TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(v.pos);
                o.uv = _Rect.xy + saturate(v.uv) * _Rect.zw;
                o.fade = v.color.a;
                return o;
            }

            half4 Frag(Varyings i):SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                // Hard brush edge with a hair of softness so mips do not shimmer.
                half shown = saturate((_Reveal - t.a) * 24.0h) * saturate((t.a - _Erode) * 24.0h);
                half fill = t.g * (1.0h - _Inkify);
                half3 paint = lerp(_Fill.rgb, _Accent.rgb, t.b);
                half3 c = lerp(_Ink.rgb, paint, fill);
                half a = t.r * shown * _Alpha * i.fade;
                clip(a - .004h);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
