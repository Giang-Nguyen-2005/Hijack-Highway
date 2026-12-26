// The ink line around the thief and the car of the lobby: the model once more, a little larger, inside out.
Shader "Highway/Ink"
{
    Properties
    {
        _Ink ("Ink", Color) = (.063,.082,.16,1)
        _Line ("Line in pixels of a 1792 high picture", Float) = 5
        _Centre ("Centre, w=1 for a box shaped part", Vector) = (0,0,0,0)
        _Size ("Half size", Vector) = (1,1,1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Cull Front
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Ink;
                float4 _Centre, _Size;
                float _Line;
            CBUFFER_END
            float4 Vert(float3 p : POSITION, float3 n : NORMAL) : SV_POSITION
            {
                // Hard edged car panels would tear apart along their normals, so they grow like an ellipsoid instead.
                if (_Centre.w > .5) n = (p - _Centre.xyz) / (_Size.xyz * _Size.xyz);
                // Pushed a little away from the eye, so that only real edges get a line and not every fold of a face.
                float3 seen = TransformWorldToView(TransformObjectToWorld(p));
                float4 at = TransformWViewToHClip(seen - float3(0, 0, .045));
                float3 view = mul((float3x3)UNITY_MATRIX_V, TransformObjectToWorldDir(n));
                float2 way = mul((float2x2)UNITY_MATRIX_P, view.xy);
                way *= _ScreenParams.xy;
                float size = max(length(way), 1e-5);
                at.xy += way / size * (_Line * _ScreenParams.y / 1792.0) * 2.0 / _ScreenParams.xy * at.w;
                return at;
            }
            half4 Frag() : SV_Target { return _Ink; }
            ENDHLSL
        }
    }
}
