Shader "Highway/RunnerDuotone"
{
    Properties {
        [MainTexture] _BaseMap ("Fabric", 2D) = "white" {}
        _Accent ("Dye", Color) = (1,1,1,1)
        _StudioRim ("Preview rim", Float) = 0
        _Shadow ("Shade", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _Accent, _Shadow;
                half _StudioRim;
            CBUFFER_END
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half light:TEXCOORD1; half rim:TEXCOORD2; };
            Output Vert(float3 p:POSITION, float3 n:NORMAL, float2 uv:TEXCOORD0)
            {
                Output o;
                o.pos=TransformObjectToHClip(p);
                o.uv=uv;
                half grazing=1-saturate(dot(TransformObjectToWorldNormal(n),UNITY_MATRIX_V[2].xyz));
                o.rim=grazing*grazing*_StudioRim;
                o.light=.73h+.32h*saturate(dot(TransformObjectToWorldNormal(n),half3(-.4,.85,-.32)));
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                half3 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half v=dot(c,half3(.26,.6,.14));
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    v=sqrt(v);
                #endif
                half3 dye=lerp(_Shadow.rgb*.24h,_Shadow.rgb,saturate(v*4));
                dye=lerp(dye,_Accent.rgb,smoothstep(.23h,.61h,v));
                dye=lerp(dye,half3(1,.98,.91),smoothstep(.64h,.95h,v));
                return half4(dye*i.light+half3(.38,.21,.12)*i.rim,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
