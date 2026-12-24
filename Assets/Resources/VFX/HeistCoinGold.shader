Shader "HijackHighway/HeistCoinGold"
{
    Properties { _MainTex ("Stamped gold", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            struct Varyings { float4 pos : SV_POSITION; float3 uvFace : TEXCOORD0; };
            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(positionOS);
                o.uvFace = float3(abs(uv.x), uv.y, sign(uv.x));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Both caps have constant +/-1. Only the shared rim interpolates between them.
                half4 stamp = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uvFace.xy);
                #ifdef UNITY_COLORSPACE_GAMMA
                    const half3 amber = half3(.8941h, .5412h, .0706h);
                #else
                    const half3 amber = half3(.7758h, .2542h, .00605h);
                #endif
                return half4(lerp(amber, stamp.rgb, step(.9999, abs(i.uvFace.z))), 1);
            }
            ENDHLSL
        }
    }
}
