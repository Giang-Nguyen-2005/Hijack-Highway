Shader "HijackHighway/AirPool"
{
    Properties { _Pulse ("EMP", Range(0,1)) = 0
         _Lock ("Exposure", Range(0,1)) = 0 }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-35"}
        Pass
        {
            Cull Off
            ZWrite Off Blend One OneMinusSrcAlpha
            ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Lock, _Pulse;
            CBUFFER_END
            struct Output { float4 position:SV_POSITION; half4 tint:COLOR; float2 local:TEXCOORD0; };
            Output Vert(float3 vertex:POSITION, half4 tint:COLOR)
            {
                Output o;
                o.position=TransformObjectToHClip(vertex);
                o.tint=tint;
                o.local=vertex.xz/float2(2.4,3.4);
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                // Premultiply the aircraft shadow; the lamp only adds light to the road.
                if(i.tint.r<.5) return half4(half3(.01,.016,.04)*i.tint.a,i.tint.a);
                half fade=saturate(1-dot(i.local,i.local));
                half softness=fade*fade;
                half3 beam=half3(1,.96,.87)*(.16+.02*_Lock);
                if(_Pulse>0) beam=half3(.33,.78,1)*(.32*_Pulse);
                return half4(beam*softness,0);
            }
            ENDHLSL
        }
    }
}
