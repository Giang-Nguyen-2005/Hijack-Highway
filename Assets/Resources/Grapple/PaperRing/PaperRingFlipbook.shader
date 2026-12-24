Shader "HijackHighway/PaperRingFlipbook"
{
    // Green Hook 2D Paper-Cut Cel Flipbook & Manga Callout shader (URP Mobile Unlit Cutout/Alpha).
    // Supports optional diagonal manga wipe (_Wipe) and 1-frame anime hit-flash (_Flash);
    // both default to 0 so rings render with zero extra cost.
    Properties
    {
        [MainTexture] _MainTex ("Paper Ring Sheet", 2D) = "white" {}
        _Rect ("Tile UV Rect (u, v, w, h)", Vector) = (0, 0, 0.25, 0.142857)
        _Tint ("Tint RGBA", Color) = (1, 1, 1, 1)
        _Wipe ("Diagonal Anime Wipe (-1..0 in, 0..1 out)", Float) = 0
        _Flash ("1-Frame Anime Impact Flash", Range(0, 1)) = 0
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

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Rect;
                half4 _Tint;
                half _Wipe;
                half _Flash;
            CBUFFER_END

            struct Attributes
            {
                float3 pos : POSITION;
                float2 uv  : TEXCOORD0;
            };

            struct Varyings
            {
                float4 pos     : SV_POSITION;
                float2 uv      : TEXCOORD0;
                half2  localUv : TEXCOORD1;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(v.pos);
                half2 lu = saturate((half2)v.uv);
                o.uv = _Rect.xy + lu * _Rect.zw;
                o.localUv = lu;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Optional dry-brush jagged strip wipe (adapted from HighwayUI/AirCut/InkSlice.shader)
                // for callout entrance (-1..0) & exit (0..1); rings keep _Wipe = 0 and skip it cleanly.
                half edgeFlash = 0.0h;
                if (_Wipe < -0.001h || _Wipe > 0.001h)
                {
                    half rowStrip = i.localUv.y * 26.0h + i.localUv.x * 5.0h;
                    half brushJitter = frac(floor(rowStrip) * 0.618034h) * 0.095h;
                    half blade = i.localUv.x * 0.84h + (1.0h - i.localUv.y) * 0.16h + brushJitter;
                    if (_Wipe < -0.001h)
                    {
                        half reveal = 1.12h + _Wipe * 1.16h;
                        half d = reveal - blade;
                        clip(d);
                        edgeFlash = 1.0h - smoothstep(0.012h, 0.065h, d);
                    }
                    else
                    {
                        half cut = _Wipe * 1.16h - 0.04h;
                        half d = blade - cut;
                        clip(d);
                        edgeFlash = 1.0h - smoothstep(0.012h, 0.065h, d);
                    }
                }

                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half4 col = tex * _Tint;
                // Crisp 2D paper-cut silhouette edge — eliminates muddy translucent fringe.
                clip(col.a - 0.08h);

                half f = saturate(_Flash + edgeFlash * 0.88h);
                col.rgb = lerp(col.rgb, half3(1.0h, 0.96h, 0.84h), f);
                return col;
            }
            ENDHLSL
        }
    }
}
