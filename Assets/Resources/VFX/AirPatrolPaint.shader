Shader "HijackHighway/AirPatrolPaint"
{
    Properties { _Lock ("Exposure", Range(0,1)) = 0 }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Geometry"}
        Pass
        {
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Lock;
            CBUFFER_END
            struct Output { float4 position:SV_POSITION; half4 tint:COLOR; };
            Output Vert(float3 vertex:POSITION, half4 tint:COLOR)
            {
                Output o;
                o.position=TransformObjectToHClip(vertex);
                o.tint=tint;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                half3 c=i.tint.rgb;
                // Baked blue fuselage, neutral markings, glass and amber rotor tips.
                if(c.b>c.r*1.3 && c.g<c.r*2)
                    c=half3(1,.37,.045)*saturate(c.b*2.1);
                else if(abs(c.r-c.b)<.1)
                    c=half3(.095,.105,.145)*c.b;
                else if(c.g>c.r*2)
                    c=half3(.14,.72,.86)*c.b;
                #ifndef UNITY_COLORSPACE_GAMMA
                c*=c;
                #endif
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
