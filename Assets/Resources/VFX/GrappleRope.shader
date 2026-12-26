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
        _Perfect ("Perfect window",Range(0,1))=0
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
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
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
                half _Perfect;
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
                    // Approved Sleek 3D Tension Cable: gunmetal spine + luminous Fresnel core + world-locked energy wave + razor navy ink rim.
                    half facing=abs(viewDot);
                    half core=smoothstep(.40h-.12h*_CableNight,.82h,facing);
                    half edge=1-smoothstep(.14h,.36h,facing);
                    half3 gunmetal=half3(.08h,.12h,.21h);
                    half3 ink=half3(.035h,.055h,.125h);
                    half3 cNorm=half3(.18h,.90h,.68h);
                    half3 cPerf=half3(1.00h,.80h,.16h);
                    half3 cream=half3(1.00h,.98h,.90h);
                    half3 charge=lerp(cNorm,cPerf,_Perfect)*(1.0h+.16h*_CableNight);
                    float metres=i.uv.y*_CableLength;
                    float wavePhase=frac(metres*.28+_Flow*(1.4+1.2*_Perfect));
                    half pulse=smoothstep(.70h,.94h,(half)wavePhase)*(1-smoothstep(.94h,1.0h,(half)wavePhase));
                    half latch=1-smoothstep(.0h,.16h,(half)abs(i.uv.y-_Pulse));
                    half goldWave=1-smoothstep(.0h,.14h,(half)abs(i.uv.y-_GoldPulse));
                    half3 col=lerp(gunmetal,charge,saturate(.28h+core*.62h+pulse*.55h+_Perfect*.35h+.16h*_CableNight));
                    col=lerp(col,cream,saturate(core*(.28h+_Perfect*.45h)+pulse*.65h+latch*.95h+goldWave*.75h));
                    col=lerp(col,ink,edge*(.92h-_Perfect*.30h-.22h*_CableNight));
                    #ifndef UNITY_COLORSPACE_GAMMA
                        col=SRGBToLinear(saturate(col));
                    #endif
                    c=col;
                }
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
