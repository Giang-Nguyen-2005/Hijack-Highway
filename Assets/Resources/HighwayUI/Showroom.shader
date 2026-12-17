Shader "Highway/Showroom"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Finish", Color) = (1,1,1,1)
        _Part ("Panel type", Float) = 0
        _Dusk ("Sunset", Float) = 0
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
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Part, _Dusk;
            CBUFFER_END
            struct V { float4 clipPos:SV_POSITION; float2 uv:TEXCOORD0; half3 normal:TEXCOORD1; float3 p:TEXCOORD2; };
            V Vert(float3 p:POSITION, float3 n:NORMAL, float2 uv:TEXCOORD0)
            {
                V o;
                o.clipPos=TransformObjectToHClip(p);
                o.uv=TRANSFORM_TEX(uv,_BaseMap);
                o.normal=TransformObjectToWorldNormal(n);
                o.p=TransformObjectToWorld(p)+float3(0,350,0);
                return o;
            }
            half4 Frag(V i):SV_Target
            {
                half3 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb*_BaseColor.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    c=LinearToSRGB(c);
                #endif
                half3 n=SafeNormalize(i.normal);
                half3 view=UNITY_MATRIX_V[2].xyz;
                half3 r=reflect(-view,n);
                half edge=1-saturate(dot(n,view));
                edge*=edge;
                half key=dot(n,half3(-.48,.78,-.39));
                half3 warm=lerp(half3(.46,.85,1),half3(1,.51,.28),_Dusk);
                half3 rim=lerp(warm,half3(.39,.71,1),smoothstep(-.7,.55,n.x));
                half h=r.y+.08h*r.x;
                half gloss=smoothstep(.22,.27,h)*(1-smoothstep(.48,.51,h));
                half stripe=frac(i.p.x*.34-i.p.y*.21+i.p.z*.13+r.x*.23);
                half streak=smoothstep(.12,.14,stripe)*(1-smoothstep(.26,.28,stripe));
                if (_Part==1) // tinted windows
                {
                    c=lerp(half3(.075,.14,.235),half3(.35,.57,.74),saturate(.5+h*.45+i.p.y*.18));
                    c+=half3(.14,.19,.21)*streak+rim*(.16*edge+.12*gloss);
                }
                else if (_Part==2) c=half3(.065,.077,.11)+.095*saturate(key)+.055*edge;
                else if (_Part==3) c=lerp(half3(.26,.34,.46),half3(.94,.96,.99),saturate(.58+key*.36+gloss*.4));
                else if (_Part==4) c=half3(1,.96,.78);
                else if (_Part==5) c=half3(.97,.13,.16);
                else if (_Part==6) // runner
                {
                    c*=.83+.23*smoothstep(-.15,.01,key)+.08*saturate(key);
                    c+=rim*.51*edge*saturate(n.y+.78);
                }
                else
                {
                    half dark=1-smoothstep(.06,.26,max(c.r,max(c.g,c.b)));
                    c=lerp(c,half3(.084,.12,.205),dark);
                    c*=.66+.32*saturate(key)+.12*smoothstep(.39,.48,key);
                    c+=rim*edge*.21+half3(.12,.165,.22)*(gloss*.62+saturate(n.y)*.68);
                    c+=warm*.19*smoothstep(.8,1,n.y)*streak;
                    c*=.72+.28*smoothstep(.1,.7,i.p.y);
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
