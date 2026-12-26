Shader "HijackHighway/HighwayPalette"
{
    Properties { [HideInInspector] _Cull("Cull", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            // Extra light on bright paint only: snow, petals and sand keep their colour after tonemapping.
            half _DistrictGlare;
            struct Varyings {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                half4 paint : TEXCOORD2;
                half fog : TEXCOORD1;
                float2 street : TEXCOORD3;
                float span : TEXCOORD4;
            };
            Varyings Vert(float3 p : POSITION, half4 paint : COLOR)
            {
                Varyings o;
                float mode = round(paint.a * 255);
                float clock=_Time.y;
                // Move in local street coordinates so the train follows rotated road chunks.
                if(mode==16) p.z-=20*frac(clock*.58);
                if(mode==11 && p.y<8) p.y+=1.32*sin(clock*1.32);
                if(mode==14 || mode==15)
                {
                    bool bolt=frac(clock*.23)>.5;
                    if((mode==15)!=bolt) p.z+=.23;
                }
                float3 w = TransformObjectToWorld(p);
                if(mode == 3) w.x += .095 * sin(w.z * 1.4 + _Time.y * 2.4 + w.y);
                o.world = w;
                o.span=p.z;
                // Keep longitudinal paint and wheel wear in the outgoing street frame.
                float3 forwardAxis = TransformObjectToWorldDir(float3(0,0,1));
                float seam = TransformObjectToWorld(float3(0,0,0)).z;
                o.street = abs(forwardAxis.x) > .5 ? float2(p.x, seam+abs(w.x)) : w.xz;
                o.pos = TransformWorldToHClip(w);
                o.fog = ComputeFogFactor(o.pos.z);
                o.paint = half4(paint.rgb, mode);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 c = i.paint.rgb;
                float2 p = i.street;
                int mode = (int)round(i.paint.a);
                if(mode == 1)
                {
                    // Broad moving cloud shade and dark contact bands against the kerbs.
                    float a = abs(p.x);
                    float cloud = sin(p.x*.29 + p.y*.16 + _Time.y*.29) + sin(p.y*.46 - _Time.y*.28);
                    c *= 1.0 - .065*smoothstep(.75,1.8,cloud) - .26*smoothstep(7.64,8.6,a);
                    float lane = abs(frac(p.x/3.8)-.5);
                    c += .008*smoothstep(.04,.16,lane)*(1-smoothstep(.21,.36,lane));
                    c += .005*sin(1.2*p.y+sin(p.x*3.5));
                    // World-locked aggregate fades before it can alias in the distance.
                    float2 cell = floor(p*13);
                    float3 hash3 = frac(cell.xyx * float3(.1031,.1030,.0973));
                    hash3 += dot(hash3,hash3.yzx+33.33);
                    float grain = frac((hash3.x+hash3.y)*hash3.z)-.5;
                    float closeFade = 1-smoothstep(12,36,length(_WorldSpaceCameraPos.xz-i.world.xz));
                    c += grain*.038*closeFade;
                    float track = 1-smoothstep(.018,.095,abs(lane-.205));
                    c *= 1-.065*track*(.8+.2*sin(p.y*.73));
                    float glancing = smoothstep(7,45,length(_WorldSpaceCameraPos.xz-i.world.xz));
                    c += glancing*half3(.018,.026,.04);
                    // Neon light spilling from the shoulder onto the tarmac.
                    float dark = 1-smoothstep(.16,.28,c.r);
                    c += dark*smoothstep(4.2,8.55,a) * (.55+.45*sin(p.y*.62)) *
                         lerp(half3(.04,.29,.40),half3(.48,.04,.36),.5+.5*sin(.27*p.y));
                    // Soft pockets of reflected colour at the outer lanes.
                    c += .13 * smoothstep(5.9,8.5,a) * max(0,sin(.63*p.y)) * half3(.3,.65,1);
                }
                if(mode == 2)
                {
                    float t = _Time.y;
                    float swell = sin(3.8*p.y + t*1.6 + 1.7*sin(.66*p.x+t));
                    float glitter = sin(7*p.y-t*2.8 + sin(2*p.x+t)) + sin(p.x*1.3+t);
                    c = lerp(c,half3(.13,.57,.77),smoothstep(10,24,abs(p.x))*.72);
                    c += .033*swell + half3(.78,.57,.34)*smoothstep(1.60,1.95,glitter);
                    c += .26 * smoothstep(.83,1,swell) * (1-smoothstep(11,16,abs(p.x)));
                }
                if(mode==16) clip(min(i.span,20-i.span));
                if(mode>=8 && mode<=10)
                {
                    float phase=frac(_Time.y*.135);
                    int lamp=phase<.43 ? 8 : phase<.55 ? 9 : 10;
                    c*=lamp==mode ? 1.18 : .26;
                }
                if(mode==13) c*=.88+.32*smoothstep(.28,.92,sin(_Time.y*3-p.y*.32));
                if(mode == 4) c *= 1.07 + .11*sin(_Time.y*4.5-p.y*1.4);
                if(mode == 6)
                {
                    float flicker = .5+.5*sin(5*p.y+.7*_Time.y+22*p.x);
                    c = lerp(half3(.16,.21,.36),c,.24+.29*flicker);
                }
                if(mode == 7)
                    c *= .74+.64*smoothstep(.65,1,sin(_Time.y*3.2));
                #ifndef UNITY_COLORSPACE_GAMMA
                c = SRGBToLinear(max(c,0));
                #endif
                c *= 1 + _DistrictGlare*dot(c,half3(.3,.59,.11));
                if(mode == 1 || mode == 5)
                {
                    half light = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.world));
                    c *= lerp(half3(.52,.61,.76),half3(1,1,1),light);
                }
                return half4(MixFog(c, i.fog),1);
            }
            ENDHLSL
        }
    }
}
