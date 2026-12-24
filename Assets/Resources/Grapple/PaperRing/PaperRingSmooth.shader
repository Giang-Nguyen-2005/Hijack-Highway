Shader "HijackHighway/PaperRingSmooth"
{
    // The hand-drawn paper ring, bent instead of flipped: the drawing is wrapped on a band whose hole, thickness and
    // squash are plain numbers, so it moves at the full frame rate. One mesh, one draw call, one or two samples.
    Properties
    {
        _MainTex ("Green sheet", 2D) = "white" {}
        _GoldTex ("Gold sheet", 2D) = "white" {}
        _Shape ("Hole, thickness, squash x, squash y", Vector) = (1, 1, 1, 1)
        _State ("Gold sweep, crack, break, alpha", Vector) = (0, 0, 0, 1)
        _Dim ("Dim", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+16" "RenderType"="Transparent" "IgnoreProjector"="True" }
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

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_GoldTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Shape;
                float4 _State;
                float _Dim;
            CBUFFER_END

            struct Attributes
            {
                float3 pos : POSITION;      // xy: direction, z: radius in the drawing (tile units, 0.5 = tile edge)
                float4 a   : TEXCOORD0;     // turn from the top 0-1, place across its piece 0-1, piece direction xy
                float2 b   : TEXCOORD1;     // seed, spare
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float2 uv  : TEXCOORD0;
                float3 k   : TEXCOORD1;     // turn, across, radius
            };

            #define HOLE 0.297
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float r = HOLE * _Shape.x + (v.pos.z - HOLE) * _Shape.y;
                float2 p = v.pos.xy * r * _Shape.zw;
                float gone = _State.z;
                if (gone > 0.0)
                {
                    float2 mid = v.a.zw * (HOLE * _Shape.x + 0.06 * _Shape.y) * _Shape.zw;
                    float s, c;
                    sincos((v.b.x - 0.5) * 5.0 * gone, s, c);
                    float2 q = (p - mid) * (1.0 - gone * gone);
                    p = mid + float2(q.x * c - q.y * s, q.x * s + q.y * c) + v.a.zw * (0.34 + 0.26 * v.b.x) * (1.0 - (1.0 - gone) * (1.0 - gone));
                    p.y -= 0.35 * gone * gone;
                }
                o.pos = TransformObjectToHClip(float3(p, 0.0));
                // First drawing of the first row of a 4 x 7 sheet.
                float2 t = 0.5 + v.pos.xy * v.pos.z;
                o.uv = float2(t.x / 4.0, (6.0 + t.y) / 7.0);
                o.k = float3(v.a.x, v.a.y, v.pos.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 green = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half4 gold = SAMPLE_TEXTURE2D(_GoldTex, sampler_MainTex, i.uv);
                float ahead = i.k.x - _State.x;
                half4 col = _State.x >= 0.999 || ahead < 0.0 ? gold : green;
                half band = green.a;
                half3 ink = half3(0.039h, 0.055h, 0.110h);
                // The front of the sweep: a cream lick with an ink line.
                if (_State.x > 0.001 && _State.x < 0.999)
                {
                    col.rgb = lerp(col.rgb, half3(1.0h, 0.96h, 0.84h), (half)step(abs(ahead + 0.012), 0.012) * band);
                    col.rgb = lerp(col.rgb, ink, (half)step(abs(ahead - 0.004), 0.004) * band);
                }
                // Cracks run in from the outer edge at the joints; once broken every piece has an inked end.
                float joint = min(i.k.y, 1.0 - i.k.y) + 0.018 * (abs(frac(i.k.z * 38.0) * 2.0 - 1.0) - 0.5);
                float deep = saturate((i.k.z - lerp(0.46, 0.27, _State.y)) * 40.0);
                col.rgb = lerp(col.rgb, ink, (half)(step(joint, 0.030) * deep * step(0.01, _State.y)) * band);
                col.rgb = lerp(col.rgb, half3(0.36h, 0.42h, 0.54h), (half)_Dim * 0.7h);
                col.a *= (half)_State.w;
                clip(col.a - 0.02h);
                return col;
            }
            ENDHLSL
        }
    }
}