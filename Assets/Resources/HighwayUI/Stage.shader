Shader "Highway/Stage"
{
    Properties { _Dusk ("Sunset", Float)=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Contact;
                float4 _Axis;
                float _Dusk;
            CBUFFER_END
            struct V { float4 pos:SV_POSITION; half3 c:COLOR; float3 p:TEXCOORD0; };
            V Vert(float3 p:POSITION,half4 col:COLOR)
            {
                V o;
                o.pos=TransformObjectToHClip(p);
                o.c=col.rgb;
                o.p=p;
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                float3 p=i.p;
                half3 c=i.c;
                if (_Dusk>.5 && p.z>11)
                {
                    half t=saturate((p.y+.5)*.19);
                    c=lerp(half3(1,.62,.39),half3(.94,.24,.28),smoothstep(0,.56,t));
                    c=lerp(c,half3(.46,.115,.34),smoothstep(.65,1,t));
                    float2 d=p.xy-float2(-2.18,1.38);
                    float dist=dot(d,d);
                    c+=half3(.15,.115,.035)*saturate(1-dist*.34);
                    c=lerp(c,half3(1,.9,.59),1-smoothstep(.45,.47,dist));
                }
                else if (p.y<.235)
                {
                    float2 off=p.xz-_Contact.xy;
                    float2 uv=float2(dot(off,_Axis.xy),dot(off,_Axis.zw))*_Contact.zw;
                    float2 a=abs(uv);
                    float d=max(a.x,a.y)+.18*min(a.x,a.y);
                    half shade=(1-smoothstep(.71,1.34,d))*.52+(1-smoothstep(.88,1.02,d))*.26;
                    if(_Dusk>.5)
                    {
                        c=lerp(c,half3(.96,.39,.26),.25*saturate(.5-.15*p.x+.14*p.z));
                        c+=.05*saturate(1-abs(p.x+.8*p.z+2));
                    }
                    else
                        c+=half3(.07,.10,.12)*saturate(1-dot(off,off)*.12);
                        float2 shoes=(p.xz-float2(3.04,-.4))*float2(1.65,3.2);
                        c*=.45+.55*smoothstep(.06,1,dot(shoes,shoes));
                    c=lerp(c,half3(.035,.048,.104),shade);
                }
                else if (_Dusk<.5 && p.z>2.5)
                {
                    half below=saturate((2.46-p.y)*1.15);
                    half beam=saturate(1-abs(abs(p.x)-1.68)/(.95+below));
                    c+=half3(.27,.22,.13)*beam*beam*saturate((p.y-.3)*.47)*below;
                    c+=half3(.05,.12,.14)*saturate(1-abs(p.x)*.25);
                }
                if(_Dusk>.5)
                {
                    // Printed dots near the screen edge, clear centre behind the rider.
                    float2 uv=i.pos.xy/_ScaledScreenParams.xy;
                    float2 grid=frac((i.pos.xy+float2(i.pos.y*.42,0))*.115)-.5;
                    float edge=smoothstep(.34,.55,abs(uv.x-.5)+.18*abs(uv.y-.5));
                    c=lerp(c,half3(.07,.07,.17),.63*(1-smoothstep(.01,.05,dot(grid,grid)+.07*(1-edge))));
                    if(p.z < -3.2) c=lerp(c,half3(.063,.087,.157),smoothstep(3.2,11,-p.z)*.86);
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                    c=SRGBToLinear(saturate(c));
                #endif
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
