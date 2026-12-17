Shader "HijackHighway/DistrictSky"
{
    Properties
    {
        _Dusk ("Dusk", Range(0,1)) = 0
        _Zenith ("Zenith", Color) = (.2,.55,1,1)
        _Horizon ("Horizon", Color) = (.7,.85,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith;
                half4 _Horizon;
                half _Dusk;
            CBUFFER_END
            struct Varyings { float4 pos:SV_POSITION; float3 dir:TEXCOORD0; };
            Varyings Vert(float3 position:POSITION)
            {
                Varyings o;
                o.pos=TransformObjectToHClip(position);
                o.dir=position;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 ray=normalize(i.dir);
                half3 sky=lerp(_Horizon.rgb,_Zenith.rgb,smoothstep(0,.47,ray.y));
                float night=smoothstep(.48,.96,_Dusk);
                float2 uv=ray.xy / max(.35,abs(ray.z));
                float2 cell=floor(uv*85);
                float3 h=frac(cell.xyx*float3(.1031,.1030,.0973));
                h+=dot(h,h.yxz+33.33);
                float star=step(.985,frac((h.x+h.y)*h.z))*
                    (1-smoothstep(.04,.16,length(frac(uv*85)-.5)));
                sky+=night*star*.49*smoothstep(.06,.2,ray.y);
                float d=distance(ray,normalize(float3(-.24,.17-.09*_Dusk,1)));
                float glow=(1-smoothstep(.02,.3,d))*.24 + (1-smoothstep(.047,.05,d))*.83;
                half3 sun=lerp(sky,half3(1,.91,.7),saturate(glow)*(1-night));
                float moon=distance(ray,normalize(float3(.29,.24,1)));
                float halo=(1-smoothstep(.025,.17,moon))*.19 + (1-smoothstep(.026,.03,moon))*.83;
                return half4(lerp(sun,half3(.68,.88,1),saturate(halo)*night),1);
            }
            ENDHLSL
        }
    }
}
