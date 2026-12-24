// Water, shark and ink wings of Skyfang Striker (SkyfangTide.cs). Drawn like a comic print: flat colours with one
// step of shade, patterns worked out per pixel so the meshes stay light, and an ink line from a slightly fatter copy
// that shows only its far side. Vertex colours are linear.
//   uv0.x: 0 flat, 1 foam, 2 current with 9 drawn lines, 6 with 5, 3 shark body, 4 fin, 7 small fin, 5 water finger
//   uv0.w: 9 on the shark of the run (SkyfangFlightFX.cs), which is lit from behind, where its camera is
//   uv1: width of the ink line, how far the line is pushed back from the camera
Shader "HijackHighway/SkyfangInk"
{
    Properties
    {
        [HideInInspector] _Ink ("Ink copy", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 0
        [HideInInspector] _ZWrite ("Depth write", Float) = 1
        [HideInInspector] _Src ("Source", Float) = 1
        [HideInInspector] _Dst ("Destination", Float) = 0
        _Clock ("Clip frame", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            ZWrite [_ZWrite]
            Blend [_Src] [_Dst], Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Ink, _Cull, _ZWrite, _Src, _Dst, _Clock;
            CBUFFER_END
            struct A { float3 p : POSITION; float3 n : NORMAL; half4 c : COLOR; float4 d : TEXCOORD0; float2 k : TEXCOORD1; };
            struct V { float4 pos : SV_POSITION; half4 c : COLOR; float4 d : TEXCOORD0; half3 n : TEXCOORD1; float h : TEXCOORD2; };

            static const half3 Tone = half3(.46, .60, .80), Ink = half3(.0029, .0254, .1011);
            static const half3 Deep = half3(.0050, .0564, .1975), Mid = half3(.0242, .2158, .4878), Pale = half3(.3297, .6800, .8277), Foam = half3(1, .957, .8745);
            static const half3 FoamShade = half3(.3392, .5924, .7969), FoamMid = half3(.7012, .8592, .9323);
            static const half3 Cream = half3(1, .957, .8745), Aqua = half3(.0582, .5605, .7969), Blue = half3(.0242, .2801, .5605), Dark = half3(.0097, .1220, .3250);

            V Vert(A v)
            {
                V o;
                float3 p = TransformObjectToWorld(v.p + v.n * (_Ink * v.k.x));
                if (_Ink > .5) p -= SafeNormalize(GetWorldSpaceViewDir(p)) * v.k.y;
                o.pos = TransformWorldToHClip(p);
                o.c = v.c;
                o.d = v.d;
                o.n = v.n;                                              // light is fixed to her, like the drawing
                o.h = v.p.y;
                return o;
            }

            half Step(float a, float b, float x) { float t = saturate((x - a) / (b - a)); return t * t * (3 - 2 * t); }
            half On(float v, float w) { return 1 - Step(w - .05, w + .05, v); }
            half3 Lit(half3 c, half s, half wob, half edge) { return lerp(c * Tone, c, Step(edge - .025, edge + .025, s + wob)); }
            half3 White(half s) { return lerp(lerp(FoamShade, FoamMid, Step(-.38, -.28, s)), Foam, Step(.02, .12, s)); }

            half4 Frag(V i) : SV_Target
            {
                clip(i.h - .002);                                       // nothing shows below her floor
                half3 c = i.c.rgb;
                int kind = (int)(i.d.x + .5);
                if (_Ink > .5) c = Ink;
                else if (kind > 0)
                {
                    half s = dot(SafeNormalize(i.n), i.d.w > 8.5 ? half3(.381, .822, -.421) : half3(.5217, .7424, .4214));
                    if (kind == 1) c = White(s);
                    else if (kind == 5)
                    {
                        half w = Step(i.d.z - .12, i.d.z + .12, i.d.y + .10 * sin(i.d.w * 3));
                        c = lerp(Lit(Mid, s, 0, -.02), White(s), w);
                    }
                    else if (kind == 2 || kind == 6)
                    {
                        float lines = kind == 2 ? 9 : 5, x = i.d.y, run = i.d.z - _Clock * .62;
                        float id = floor(x); id -= lines * floor(id / lines + .001);
                        float d = abs(frac(x) - .5) * 2, g = sin(run + 2.4 * sin(id * 2.7)) * .62, which = id - 3 * floor(id / 3 + .001);
                        c = Mid;
                        if (which > .5 && which < 1.5) { c = lerp(c, Pale, On(d, .30 + .42 * g)); c = lerp(c, Foam, On(d, .10 + .22 * g)); }
                        else
                        {
                            c = lerp(c, Deep, On(d, .62 + .22 * g));
                            if (which < .5) c = lerp(c, Pale, On(d, -.05 + .22 * g));
                        }
                        c = Lit(c, s, .10 * sin(run * 2 + 4 * (x - .25) * 6.2832 / lines), -.12);
                    }
                    else if (kind == 3)
                    {
                        float a = i.d.y, z = i.d.z, amp = sqrt(max(0, sin(saturate(a * 1.02) * 3.1416)));
                        float w1 = -.30 + .13 * sin(a * 15 - _Clock * .30) * amp + .25 * a - 1.9 * Step(.72, .90, a);
                        float w2 = .16 + .11 * sin(a * 12 - _Clock * .34 + 1) * amp + .1 * a, w3 = .72 + .12 * sin(a * 10 - _Clock * .26 + 2) * amp;
                        c = lerp(lerp(lerp(Cream, Aqua, Step(-.022, .022, z - w1)), Blue, Step(-.022, .022, z - w2)), Dark, Step(-.022, .022, z - w3));
                        c = Lit(c, s, .07 * sin(a * 22 - _Clock * .3 + z * 2), -.06);
                    }
                    else
                    {
                        float u = i.d.y, v = i.d.z, w = v + .05 * sin(u * 6 - _Clock * .33 + v * 9) * sin(u * 3.1416);
                        c = lerp(lerp(Dark, Blue, Step(.318, .362, w)), Aqua, Step(.638, .682, w));
                        if (kind == 4) c = lerp(c, Cream, (1 - Step(.018, .034, abs(w - .12))) * Step(.06, .14, u) * (1 - Step(.80, .92, u)));
                        c = Lit(c, s, .06 * sin(u * 14 + v * 5), -.12);
                    }
                }
                #ifdef UNITY_COLORSPACE_GAMMA
                    c = LinearToSRGB(saturate(c));
                #endif
                return half4(c, i.c.a);
            }
            ENDHLSL
        }
    }
}
