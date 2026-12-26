Shader "HijackHighway/AeroRingCel"
{
    // Green Hook 3D Sculpted Airfoil Ring (Unity 6 URP Mobile, zero Bloom).
    // Uses the exact battle-tested single-pass SkyfangInk.shader pattern:
    //   _Ink = 1, _Cull = Front: Inverted-hull anime ink outline pushed slightly back along view ray + 12h->6h surge bulge.
    //   _Ink = 0, _Cull = Back:  4-band cel-print Sky Emerald -> 4-Beat Crown Ignition Twin-Wave Gold Mythic transformation.
    Properties
    {
        _FlowTex ("Flow & Erosion (Linear RGB)", 2D) = "gray" {}
        [HideInInspector] _Ink ("Ink Pass (0=Cel, 1=Ink)", Float) = 0
        [HideInInspector] _Cull ("Cull Mode", Float) = 2
        _Clock ("Time", Float) = 0
        _FlowSpeed ("Flow Speed", Float) = 0.45
        _GoldProg ("Gold Transform 0..1", Range(0, 1)) = 0
        _WavePos ("Wave Front Arc 0..1", Float) = -1
        _WaveAmp ("Wave 3D Bulge", Float) = 0
        _InkWidth ("Outline Width", Float) = 0.072
        _InkPush ("Outline View Push", Float) = 0.06
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Dim ("Miss Dim", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+14" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "AeroRingCel"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_FlowTex);
            SAMPLER(sampler_FlowTex);

            CBUFFER_START(UnityPerMaterial)
                float _Ink;
                float _Cull;
                float _Clock;
                float _FlowSpeed;
                float _GoldProg;
                float _WavePos;
                float _WaveAmp;
                float _InkWidth;
                float _InkPush;
                float _Alpha;
                float _Dim;
            CBUFFER_END

            struct Attributes { float3 pos : POSITION; float3 nrm : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 pos     : SV_POSITION;
                float3 nrm     : TEXCOORD0;
                float2 uv      : TEXCOORD1;
                float2 localXY : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 lPos = v.pos;
                float3 lNrm = normalize(v.nrm);
                if (_WaveAmp > 0.001)
                {
                    float lenXY = max(length(v.pos.xy), 0.0001);
                    float arc = acos(clamp(v.pos.y / lenXY, -1.0, 1.0)) * 0.31830989;
                    float dF = arc - _WavePos;
                    lPos += lNrm * (exp(-dF * dF * 60.0) * _WaveAmp);
                }
                float3 wPos = TransformObjectToWorld(lPos);
                float3 wNrm = TransformObjectToWorldNormal(lNrm);
                if (_Ink > 0.5)
                {
                    float3 viewDir = SafeNormalize(GetWorldSpaceViewDir(wPos));
                    wPos += wNrm * _InkWidth - viewDir * _InkPush;
                }
                o.nrm = wNrm;
                o.uv = v.uv;
                o.localXY = v.pos.xy;
                o.pos = TransformWorldToHClip(wPos);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half alpha = (half)_Alpha;
                clip(alpha - 0.02h);

                half3 ink = half3(0.035h, 0.055h, 0.125h);
                if (_Ink > 0.5)
                {
                    half3 inkOut = ink;
                    #ifndef UNITY_COLORSPACE_GAMMA
                        inkOut = SRGBToLinear(inkOut);
                    #endif
                    return half4(inkOut, alpha);
                }

                float2 fuv = float2(i.uv.x * 3.0 - _Clock * _FlowSpeed, i.uv.y);
                half3 tex = SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, fuv).rgb;

                // Branch-cut-free exact polar arc in fragment space (0.0 = 12 o'clock top, 1.0 = 6 o'clock bottom)
                float2 dirXY = normalize(i.localXY);
                float vArc = acos(clamp(dirXY.y, -1.0, 1.0)) * 0.31830989;

                half3 n = normalize((half3)i.nrm);
                half3 lightDir = normalize(half3(0.32h, 0.82h, -0.46h));
                half ndl = dot(n, lightDir) * 0.5h + 0.5h;
                half throat = abs((half)i.uv.y - 0.5h) * 2.0h;
                half val = ndl * 0.48h + throat * 0.36h + tex.r * 0.24h;

                half3 sDeep   = half3(0.03h, 0.24h, 0.32h);
                half3 sMid    = half3(0.10h, 0.78h, 0.52h);
                half3 sBright = half3(0.46h, 0.98h, 0.62h);

                half3 gDeep   = half3(0.38h, 0.09h, 0.03h);
                half3 gMid    = half3(0.95h, 0.36h, 0.08h);
                half3 gBright = half3(1.00h, 0.82h, 0.14h);
                half3 hotVerm = half3(1.00h, 0.28h, 0.08h);

                half3 cream   = half3(1.00h, 0.97h, 0.86h);
                half3 whiteH  = half3(1.00h, 0.99h, 0.96h);

                half t1 = smoothstep(0.28h, 0.33h, val);
                half t2 = smoothstep(0.54h, 0.59h, val);
                half t3 = smoothstep(0.79h, 0.84h, val);

                half3 cSky  = lerp(lerp(lerp(sDeep, sMid, t1), sBright, t2), cream, t3);
                half3 cGold = lerp(lerp(lerp(gDeep, gMid, t1), gBright, t2), cream, t3);

                // Seamless liquid-gold diagonal anime metallic sheen
                float diagCoord = dirXY.x * 2.2 + dirXY.y * 2.2;
                half sheenWave = (half)sin(diagCoord * 1.6 - _Clock * 3.0 + tex.r * 1.4);
                half sheenBand = smoothstep(0.84h, 0.96h, sheenWave) * 0.60h;
                cGold = lerp(cGold, whiteH, sheenBand);

                half3 col = cSky;
                if (_GoldProg >= 0.999)
                {
                    col = cGold;
                }
                else if (_GoldProg > 0.001)
                {
                    float brushWarp = (tex.r - 0.5) * 0.14 + (tex.b - 0.5) * 0.06 + sin(i.uv.y * 12.566 + _Clock * 9.0) * 0.02;
                    float surgeT = saturate((_GoldProg - 0.04) / 0.68);
                    float frontPos = lerp(-0.08, 1.14, surgeT * surgeT * (1.8 - 0.8 * surgeT));
                    float d = (vArc + brushWarp) - frontPos;

                    half isGold = 1.0h - (half)smoothstep(-0.015, 0.015, d);
                    col = lerp(cSky, cGold, isGold);

                    // 4-Layer Anime Ignition Seam: Ink Scorch -> Blinding White -> Hot Vermilion -> Cel Gold
                    half seamActive = 1.0h - (half)smoothstep(0.70, 0.84, _GoldProg);
                    if (seamActive > 0.01h)
                    {
                        half scorchInk  = (half)(smoothstep(0.004, 0.018, d) * (1.0 - smoothstep(0.036, 0.058, d)));
                        half plasmaBand = (half)(smoothstep(-0.18, -0.09, d) * (1.0 - smoothstep(-0.032, -0.004, d)));
                        half whiteCore  = (half)(smoothstep(-0.048, -0.016, d) * (1.0 - smoothstep(0.004, 0.022, d)));
                        col = lerp(col, hotVerm, plasmaBand * 0.94h * seamActive);
                        col = lerp(col, ink,     scorchInk  * 0.96h * seamActive);
                        col = lerp(col, whiteH,  whiteCore  * 0.99h * seamActive);
                    }

                    // Beat 3: 6 o'clock Collision Lock-In Metallic Sweep Flash
                    if (_GoldProg >= 0.70 && _GoldProg < 0.98)
                    {
                        float lk = (_GoldProg - 0.70) / 0.28;
                        half diagSweep = (half)(sin(diagCoord * 1.3 - lk * 8.5) * 0.5 + 0.5);
                        half flashEnv = (half)((1.0 - lk) * (1.0 - lk));
                        col = lerp(col, whiteH, clamp(flashEnv * (0.42h + 0.58h * smoothstep(0.42h, 0.84h, diagSweep)), 0.0h, 0.92h));
                    }
                }

                col = lerp(col, half3(0.36h, 0.42h, 0.54h), (half)_Dim * 0.7h);

                #ifndef UNITY_COLORSPACE_GAMMA
                    col = SRGBToLinear(saturate(col));
                #endif
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
