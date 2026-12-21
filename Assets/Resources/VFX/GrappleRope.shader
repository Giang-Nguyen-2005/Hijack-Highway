Shader "HijackHighway/GrappleRope"
{
    // Toon-lit rope and fallback grapple parts. _Stripe > 0 draws the Green Hook cable: dark braided steel
    // with a lime signal line running along it (uv.y), a white latch wave (_Pulse) and a gold Perfect
    // pulse (_GoldPulse) that runs from the anchor (uv.y = 1) back to the wrist (uv.y = 0).
    Properties
    {
        _Helix ("Braided cable",2D)="white"{}
        _Color ("Color",Color)=(.12,.16,.14,1)
        _Glow ("Glow",Color)=(.55,1,.3,1)
        _Stripe ("Stripe strength",Range(0,1))=0
        _Flow ("Stripe flow",Float)=0
        _Pulse ("Latch wave",Float)=-1
        _GoldPulse ("Perfect pulse",Float)=-1
        _CableLength ("Metres",Float)=1
        _CableNight ("Night visibility",Range(0,1))=0
        _VertexTint ("Use vertex color",Range(0,1))=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+20" "RenderType"="Opaque" }
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Helix);
            SAMPLER(sampler_Helix);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _Glow;
                half _Stripe;
                half _Flow;
                float _CableLength;
                half _CableNight;
                float _Pulse;
                float _GoldPulse;
                half _VertexTint;
            CBUFFER_END

            struct Attributes { float3 pos:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR; };
            struct Varyings { float4 pos:SV_POSITION; float3 normal:TEXCOORD0; float3 world:TEXCOORD1; float2 uv:TEXCOORD2; half4 color:COLOR; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world=TransformObjectToWorld(v.pos);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.uv=v.uv;
                o.color=v.color;
                o.pos=TransformWorldToHClip(o.world);
                return o;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                half3 n=normalize(i.normal)*IS_FRONT_VFACE(face,1,-1);
                half3 l=normalize(half3(.35,.85,-.4));
                half lambert=dot(n,l);
                half toon=lambert>.15?1:.62;
                half viewDot=dot(n,GetWorldSpaceNormalizeViewDir(i.world));
                half rim=pow(1-saturate(viewDot),3);
                half3 albedo=_Color.rgb*lerp(half3(1,1,1),i.color.rgb,_VertexTint);
                half3 c=albedo*toon+_Glow.rgb*rim*.45;
                if (_Stripe > .5)
                {
                    float metres=i.uv.y*_CableLength;
                    half3 weave=SAMPLE_TEXTURE2D(_Helix,sampler_Helix,float2(metres*.12-_Flow*.125,i.uv.x)).rgb;
                    half braid=saturate(weave.g*1.18h-weave.b*.35h);
                    half ferrule=1-smoothstep(.035,.065,abs(frac(metres*.4)-.5));
                    // View-facing core stays readable across twists and either winding of the tube.
                    half facing=abs(viewDot);
                    half core=smoothstep(.58h-.18h*_CableNight,.96h,facing);
                    half edge=1-smoothstep(.10h,.42h,facing);
                    half3 steel=half3(.045,.07,.13)*toon+weave.b*.10h;
                    half3 charge=_Color.rgb*(1.0h+.28h*_CableNight);
                    // Two asymmetric travelling sparks. Normalized UV avoids strobing as the rope reels in.
                    float phase=frac(2.0*i.uv.y-_Flow+.5)-.5;
                    half trail=smoothstep(-.38,.0,phase)*(1-smoothstep(.0,.075,phase));
                    half spark=1-smoothstep(.0,.055,abs(phase));
                    half energy=saturate(.24h+.18h*_CableNight+.16h*braid+.49h*core+.45h*trail);
                    c=lerp(steel,charge,energy);
                    c=lerp(c,half3(.53,.69,.78)*toon,ferrule*(1-core)*.52h);
                    half3 ice=lerp(charge,half3(1,1,.94),.83h);
                    c=lerp(c,ice,saturate(core*(.14h+.46h*trail)+spark*.82h));
                    half pulse=1-smoothstep(.0,.13,abs(i.uv.y-_Pulse));
                    c=lerp(c,half3(.94,1,.76),pulse*.93h);
                    half gold=1-smoothstep(.0,.12,abs(i.uv.y-_GoldPulse));
                    c=lerp(c,half3(1,.81,.2),gold);
                    c=lerp(c,half3(.009,.018,.03),edge*(.9h-.44h*_CableNight)*(1-gold*.6h));
                }
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
