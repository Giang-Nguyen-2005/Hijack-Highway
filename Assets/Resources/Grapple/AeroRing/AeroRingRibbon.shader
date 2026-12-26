Shader "HijackHighway/AeroRingRibbon"
{
    // Cel-Erosion 3D Ribbon & Halo shader (Unity 6 URP Mobile, zero Bloom).
    // Used for: Ring Orbiting Aero Wind-Arcs, Beat 3 Golden Lock-In Halo, Anchor Shock Ring & Perfect Rope Helix!
    Properties
    {
        _FlowTex ("Flow & Erosion (Linear RGB)", 2D) = "gray" {}
        _Clock ("Time", Float) = 0
        _Scroll ("UV Scroll Speed", Float) = 1.8
        _Tile ("UV Tile", Float) = 1.6
        _Erode ("Erosion Threshold", Float) = 0.18
        _GoldMix ("Sky (0) -> Gold (1)", Range(0, 1)) = 0
        _WrapU ("0 = Tapered Ribbon, 1 = Closed Halo", Float) = 0
        _Alpha ("Alpha", Range(0, 1)) = 1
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
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_FlowTex);
            SAMPLER(sampler_FlowTex);

            CBUFFER_START(UnityPerMaterial)
                float _Clock;
                float _Scroll;
                float _Tile;
                float _Erode;
                float _GoldMix;
                float _WrapU;
                float _Alpha;
            CBUFFER_END

            struct Attributes { float3 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(v.pos);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float vEdge = 1.0 - abs(i.uv.y - 0.5) * 2.0;
                float uTap = smoothstep(0.0, 0.16, i.uv.x) * (1.0 - smoothstep(0.72, 1.0, i.uv.x));
                float uTip = lerp(uTap, 1.0, _WrapU);
                float shape = pow(saturate(vEdge), 0.72) * uTip;

                float2 uvFlow = float2(i.uv.x * _Tile - _Clock * _Scroll, i.uv.y * 0.85);
                half3 noise = SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, uvFlow).rgb;
                float field = shape * (0.46 + 0.66 * noise.g);

                clip(field - _Erode);

                half gm = (half)_GoldMix;
                half3 ink  = half3(0.035h, 0.055h, 0.125h);
                half3 mid  = lerp(half3(0.08h, 0.76h, 0.56h), half3(0.96h, 0.30h, 0.08h), gm);
                half3 brt  = lerp(half3(0.46h, 0.98h, 0.62h), half3(1.00h, 0.82h, 0.16h), gm);
                half3 core = half3(1.00h, 0.98h, 0.90h);

                half eInk    = (half)smoothstep(_Erode,        _Erode + 0.045, field);
                half eBright = (half)smoothstep(_Erode + 0.08, _Erode + 0.14,  field);
                half eCore   = (half)smoothstep(_Erode + 0.20, _Erode + 0.27,  field);

                half3 col = lerp(ink, mid, eInk);
                col = lerp(col, brt, eBright);
                col = lerp(col, core, eCore);

                #ifndef UNITY_COLORSPACE_GAMMA
                    col = SRGBToLinear(saturate(col));
                #endif
                return half4(col, (half)_Alpha);
            }
            ENDHLSL
        }
    }
}
