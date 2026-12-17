Shader "HijackHighway/HighwayContact"
{
    SubShader
    {
        Tags { "Queue"="Transparent-40" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 pos:SV_POSITION; half3 uv:TEXCOORD0; };
            Varyings Vert(float3 p:POSITION, half3 uv:TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(p);
                o.uv = uv;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half2 p = abs(i.uv.xy);
                // Rear lamp pools share the contact mesh, encoded above the shadow range.
                if(i.uv.z > 1)
                {
                    half falloff = saturate(1-dot(p,p));
                    return half4(1,.045,.013,falloff*falloff*(i.uv.z-1));
                }
                if(i.uv.z < 0)
                {
                    half ahead = saturate(.5 + i.uv.y*.5);
                    half cone = 1-smoothstep(.04,.36+.64*ahead,p.x);
                    half glow = cone * smoothstep(0,.24,ahead) * (1-smoothstep(.29,1,ahead));
                    return half4(.36,.78,1,glow*glow*(-i.uv.z));
                }
                half2 corner = max(0,p-half2(.45,.58));
                half shade = 1-smoothstep(.03,.41,length(corner));
                return half4(.012,.023,.07,shade*i.uv.z);
            }
            ENDHLSL
        }
    }
}
