Shader "HijackHighway/GrappleComicScreen"
{
    // Super Launch frame. Drawn on a hollow frame mesh whose vertices are already in clip space
    // (x,y in -1..1), so only the screen border is shaded and the centre stays clear.
    // Speedlines converge on _Focus (the rider on screen), halftone dots thicken toward the edge,
    // _Impact (1 -> 0 over a few frames) floods the border with an inverted ink frame.
    Properties
    {
        _Ink ("Ink", Color) = (0.063,0.094,0.169,1)
        _Fill ("Lines", Color) = (1,0.941,0.824,1)
        _Accent ("Accent", Color) = (1,0.808,0.196,1)
        _Hot ("Hot", Color) = (1,0.294,0.196,1)
        _Focus ("Focus (clip xy), aspect", Vector) = (0,0,0.5,0)
        _Phase ("Line phase", Float) = 0
        _Impact ("Impact frame", Range(0,1)) = 0
        _Alpha ("Alpha", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+40" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Ink;
                half4 _Fill;
                half4 _Accent;
                half4 _Hot;
                float4 _Focus;
                float _Phase;
                half _Impact;
                half _Alpha;
            CBUFFER_END

            struct Attributes { float3 pos:POSITION; };
            struct Varyings { float4 pos:SV_POSITION; float2 ndc:TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.ndc = v.pos.xy;
                o.pos = float4(v.pos.x, v.pos.y * _ProjectionParams.x, UNITY_NEAR_CLIP_VALUE, 1);
                return o;
            }

            float Hash(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

            half4 Frag(Varyings i):SV_Target
            {
                float2 p = i.ndc;
                // 0 in the clear centre, 1 at the screen edge (rounded box)
                float2 q = abs(p);
                float edge = saturate((max(q.x * .92, q.y) - .6) / .4);
                float2 d = (p - _Focus.xy) * float2(1.0 / max(_Focus.z, .1), 1);
                float r = length(d);
                float ang = atan2(d.y, d.x) * (1.0 / 6.2831853) + .5;

                // converging speedlines: 72 angular slots, each a tapered wedge rushing toward the focus
                float slots = 72.0;
                float id = floor(ang * slots);
                float h = Hash(id + 3.1);
                float across = abs(frac(ang * slots) - .5) * 2.0;
                float start = .62 + .5 * h - frac(_Phase * (1.2 + h)) * .35;
                float along = saturate((r - start) * 3.0);
                float width = (.18 + .3 * Hash(id + 9.7)) * along;
                float streak = step(.42, h) * step(across, width);
                float core = step(across, width * .45) * streak;

                // halftone dots in screen pixels, growing toward the border
                float2 cell = frac(i.pos.xy / 14.0) - .5;
                float dotR = saturate(edge * 1.25 - .35) * .55;
                float halftone = step(length(cell), dotR);

                half3 c = _Ink.rgb;
                half a = halftone * .38h;
                // ink lines with ivory or gold cores
                a = max(a, streak * .9h);
                c = lerp(c, lerp(_Fill.rgb, _Accent.rgb, step(.8, h)), core);
                // impact frame: a solid inverted border with vermilion slashes, gone in a few frames
                half flood = saturate(edge * 1.6 - .25) * _Impact;
                c = lerp(c, lerp(_Ink.rgb, _Hot.rgb, streak * step(.7, h)), flood * (1 - core));
                c = lerp(c, _Fill.rgb, flood * core);
                a = max(a, flood * .92h);
                a *= smoothstep(0.0, .35, edge) * _Alpha;
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
