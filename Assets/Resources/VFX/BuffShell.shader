Shader "HijackHighway/BuffShell"
{
    // Additive shell around the player's car. _Flame 0: shield bubble, 1: Fever flame shell.
    // Procedural only: no textures, one pass, SRP Batcher compatible.
    Properties
    {
        _Tint ("Tint",Color)=(.35,.9,1,1)
        _Alpha ("Alpha",Range(0,1))=1
        _Pop ("Break progress",Range(0,1))=0
        _Flame ("Flame mode",Range(0,1))=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Cull Back ZWrite Off ZTest LEqual
            Blend SrcAlpha One
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Alpha;
                half _Pop;
                half _Flame;
            CBUFFER_END

            struct Attributes { float3 pos:POSITION; float3 normal:NORMAL; };
            struct Varyings
            {
                float4 pos:SV_POSITION;
                float3 normal:TEXCOORD0;
                float3 world:TEXCOORD1;
                float3 local:TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 p=v.pos*(1+_Pop*.3);
                o.world=TransformObjectToWorld(p);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.local=v.pos;
                o.pos=TransformWorldToHClip(o.world);
                return o;
            }

            half4 Frag(Varyings i):SV_Target
            {
                float t=_Time.y;
                half3 n=normalize(i.normal);
                half rim=1-saturate(abs(dot(n,GetWorldSpaceNormalizeViewDir(i.world))));
                float3 q=i.local;
                if(_Flame<.5)
                {
                    // Clean soap bubble: soft rim, faint body, one slow highlight near the top.
                    half edge=pow(rim,3);
                    half top=saturate(q.y*2+.2);
                    half spec=pow(saturate(1-length(q.xz*float2(2.2,1.6)-float2(-.35,.25))),6)*top;
                    half a=(edge*.75+.04+spec*.5)*_Alpha*(1-_Pop);
                    half3 c=lerp(_Tint.rgb,half3(1,1,1),saturate(spec+_Pop*.8));
                    return half4(c,saturate(a));
                }
                // Fever: steady warm rim glow, brighter at the base, gently breathing.
                half h=saturate(q.y+.5);
                half glow=pow(rim,2.4)*(1-h*.7)*(.85+.15*sin(t*4));
                half3 col=lerp(half3(1,.85,.3),half3(1,.4,.08),h);
                return half4(col,saturate(glow*_Alpha));
            }
            ENDHLSL
        }
    }
}
