Shader "HijackHighway/UI/InkSlice"
{
    Properties
    {
        [PerRendererData] _MainTex("Ink",2D)="white" {}
        _Phase("Seconds",Float)=0
        _Accent("Ink color",Color)=(1,0,0,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Phase;
            half4 _Accent;
            struct V { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            V vert(float4 p:POSITION,float2 uv:TEXCOORD0,half4 c:COLOR)
            {
                V o; o.pos=UnityObjectToClipPos(p); o.uv=uv; o.color=c; return o;
            }
            half4 frag(V i):SV_Target
            {
                float t=_Phase;
                float2 uv=i.uv;
                float2 px=float2(uv.x,1-uv.y)*float2(1200,432);
                // Break the travelling cut along short, uneven dry-brush strokes.
                float row=px.y+.19*px.x;
                float blade=uv.x+.00092*(row-320)+.027*frac(floor(row*.16)*.618);
                float leading=lerp(-.28,1.32,1-pow(saturate(1-t/.225),2));
                float trailing=lerp(-.30,1.35,smoothstep(.64,.84,t));
                float edge=min(leading-blade,blade-trailing);
                clip(edge);
                // A short glance confined to the exposed iris, with the upper lid held still.
                float eye=1-smoothstep(24,53,length(px-float2(622,199)));
                float glance=1-smoothstep(.085,.235,t);
                uv.x+=eye*glance*.006;
                half4 c=tex2D(_MainTex,uv);
                half key=saturate((c.r-3*max(c.g,c.b))*4);
                c.rgb=lerp(c.rgb,c.r*_Accent.rgb,key);
                float2 star=px-float2(644-7*glance,199);
                star.y+=star.x*.18;
                float flare=saturate(1-abs(star.y)*.42-abs(star.x)*.011)
                    +saturate(1-abs(star.x)*.43-abs(star.y)*.038);
                c.rgb+=flare*(1-smoothstep(0,.11,abs(t-.253)));
                c.rgb=lerp(c.rgb,half3(1,.96,.84),1-smoothstep(.004,.023,edge));
                return c*i.color;
            }
            ENDHLSL
        }
    }
}
