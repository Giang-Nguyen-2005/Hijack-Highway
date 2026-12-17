Shader "HijackHighway/VehicleWreck"
{
    Properties
    {
        _BaseMap ("Paint", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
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
                float4 _BaseMap_ST, _BaseColor, _Hit;
                float4x4 _ToBox, _ToModel;
            CBUFFER_END
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 chassis : TEXCOORD1;
                half light : TEXCOORD2;
            };
            Varyings Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 p = mul(_ToBox, float4(positionOS,1)).xyz;
                o.chassis = p;
                float side = saturate(.55 + p.x * _Hit.x);
                float crush = saturate((p.z - .08)*2.4) * _Hit.y;
                p.z -= crush * (.085 + .14*side);
                p.x -= crush * .09 * _Hit.x;
                p.y += crush * (.12 - .23*side - .22*p.y);
                o.positionCS = TransformObjectToHClip(mul(_ToModel, float4(p,1)).xyz);
                o.uv = TRANSFORM_TEX(uv, _BaseMap);
                o.light = .72h + .28h * saturate(dot(TransformObjectToWorldNormal(normalOS),half3(.4,.8,-.4)));
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 paint = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb * _BaseColor.rgb;
                half3 p = i.chassis;
                half edge = p.z + .15h*p.x*_Hit.x + .06h*abs(frac(8*p.x + 3*p.y)-.5h);
                half soot = saturate((edge-.09h)*4) * _Hit.y;
                half3 color = lerp(paint * .77h, half3(.052,.042,.048), soot);
                color += half3(.75,.14,.02) * saturate(1-abs(edge-.37h)*95) * _Hit.y;
                return half4(color*i.light,1);
            }
            ENDHLSL
        }
    }
}
