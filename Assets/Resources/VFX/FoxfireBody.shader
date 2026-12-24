// Flames, tails and flame fox of Kitsune Striker in a run (KitsuneFoxfire.cs builds the meshes every frame).
// Vertex colour is linear and already final; uv.x = how pink the rim is. Two uses: opaque body, blended flames.
Shader "HijackHighway/FoxfireBody"
{
    Properties
    {
        _Rim ("Rim strength", Float) = 1
        [HideInInspector] _ZWrite ("Depth write", Float) = 1
        [HideInInspector] _Src ("Source", Float) = 1
        [HideInInspector] _Dst ("Destination", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite [_ZWrite]
            Blend [_Src] [_Dst], Zero One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Rim, _ZWrite, _Src, _Dst;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; half4 c : COLOR; float3 p : TEXCOORD0; half pink : TEXCOORD1; };

            V Vert(float3 v : POSITION, half4 c : COLOR, float2 uv : TEXCOORD0)
            {
                V o;
                o.p = TransformObjectToWorld(v);
                o.pos = TransformWorldToHClip(o.p);
                o.c = c;
                o.pink = uv.x;
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                half3 c = i.c.rgb;
                if (_Rim > .5)
                {
                    float3 n = normalize(cross(ddx(i.p), ddy(i.p)));               // flat facets
                    float3 v = normalize(GetWorldSpaceViewDir(i.p));
                    half facing = 1 - pow(max(abs(dot(n, v)), 1e-4), .7);          // deeper toward the outline
                    c *= lerp(half3(1,1,1), lerp(half3(.12,.45,.95), half3(1,.66,.80), i.pink), facing);
                }
                c *= 1.15;
                #ifdef UNITY_COLORSPACE_GAMMA
                    c = LinearToSRGB(saturate(c));
                #endif
                return half4(c, i.c.a);
            }
            ENDHLSL
        }
    }
}
