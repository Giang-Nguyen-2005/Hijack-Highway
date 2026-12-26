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
                half away=length(i.local);
                half fade=saturate(1-away*away);
                half softness=fade*fade;
                half charging=step(.0001,_Lock);
                half3 beam=lerp(half3(1,.96,.87)*.16,half3(1,.1,.05)*.62,charging)*softness;
                // Red: a fixed rim, and a second ring that closes in until it strikes.
                half edge=fwidth(away)*1.2;
                half rim=smoothstep(.86-edge,.86,away)*(1-smoothstep(.95,.95+edge,away));
                half closing=lerp(.86,.1,_Lock);
                half ring=smoothstep(closing-.05-edge,closing-.05,away)*(1-smoothstep(closing,closing+edge,away));
                half ink=charging*max(rim,ring);
                if(_Pulse>0)
                {
                    // The strike: a flat comic burst that snaps open, then burns away from the middle.
                    half2 way=i.local/max(away,.001);
                    half turn=atan2(way.y,way.x)*1.75070;                       // 11 points
                    half spike=abs(frac(turn+.5*_Pulse)-.5)*2;
                    half size=(.6+.36*spike)*saturate((1-_Pulse)*7+.35);
                    half reach=away/size, soft=fwidth(away)*1.5/size;
                    half hole=saturate(.62-_Pulse)*1.7;
                    half solid=(1-smoothstep(1-soft,1+soft,reach))*smoothstep(hole-soft,hole+soft,reach+soft*2);
                    half3 burst=lerp(half3(1,.96,.8),half3(1,.72,.1),smoothstep(.4-soft,.4+soft,reach));
                    burst=lerp(burst,half3(.94,.2,.05),smoothstep(.66-soft,.66+soft,reach));
                    burst=lerp(burst,half3(.03,.03,.07),smoothstep(.88-soft,.88+soft,reach));
                    return half4(burst*solid,solid);
                }
                return half4(beam*(1-ink)+half3(1,.12,.06)*ink,ink);
            }
            ENDHLSL
        }
    }
}
