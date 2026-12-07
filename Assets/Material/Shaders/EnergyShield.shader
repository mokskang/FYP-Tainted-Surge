// The Tainted Bulwark: a round shield of energy. A honeycomb of light over a thin skin, veins of taint turning in
// it, rings running out from its middle, and a bright rim cut into as many arcs as it has charges - spent arcs
// go dark, and the one burning now drains away round its length. _Hit flares the whole of it for a moment.
// Drawn on a shallow dome whose uv is 0.5 at the middle and reaches the rim at the uv's border.
Shader "TaintedSurge/EnergyShield"
{
    Properties
    {
        [HDR] _Color ("Energy", Color) = (1.5, 0.45, 2.2, 1)
        _Skin ("Skin (how solid between the lines)", Range(0, 1)) = 0.14
        _Alpha ("How much of it shows", Range(0, 1)) = 1
        _Cells ("Honeycomb cells across", Float) = 9
        _Speed ("Speed", Float) = 1
        _Max ("Charges it can hold", Float) = 3
        _Charges ("Charges left", Float) = 3
        _Burn ("Left of the charge burning now", Range(0, 1)) = 1
        _Hit ("Flare of a hit", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Shield"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Skin;
                half _Alpha;
                half _Cells;
                half _Speed;
                half _Max;
                half _Charges;
                half _Burn;
                half _Hit;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            float ShieldHash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float ShieldNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = ShieldHash(i);
                float b = ShieldHash(i + float2(1.0, 0.0));
                float c = ShieldHash(i + float2(0.0, 1.0));
                float d = ShieldHash(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // How far a point is from the edge of the honeycomb cell it is in: 0 on a line, 0.5 in a cell's middle.
            float HoneycombEdge(float2 p)
            {
                float2 size = float2(1.0, 1.7320508);
                float2 halfSize = size * 0.5;
                float2 a = p - size * floor(p / size) - halfSize;
                float2 q = p - halfSize;
                float2 b = q - size * floor(q / size) - halfSize;
                float2 cell = dot(a, a) < dot(b, b) ? a : b;
                cell = abs(cell);
                float across = max(dot(cell, float2(0.5, 0.8660254)), cell.x);
                return 0.5 - across;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y * _Speed;
                float2 p = (input.uv - 0.5) * 2.0;          // 1 = the rim
                float r = length(p);
                float inside = 1.0 - smoothstep(0.985, 1.0, r);

                float comb = 1.0 - smoothstep(0.0, 0.07, HoneycombEdge(p * _Cells * 0.5));
                // Cells here and there glow for a moment.
                float2 cellAt = floor(p * _Cells * 0.5);
                float glint = step(0.9, ShieldHash(cellAt + floor(t * 3.0) * 0.61)) * 0.35;

                float angle = atan2(p.y, p.x);
                float veins = ShieldNoise(float2(angle * 1.9 + t * 0.5, r * 5.0 - t * 0.8));
                veins = veins * veins * veins;
                float rings = smoothstep(0.75, 1.0, frac(r * 2.5 - t * 0.7)) * (1.0 - r) * 0.8;

                // The rim, in arcs: one for each charge.
                float most = max(1.0, floor(_Max + 0.5));
                float turned = frac(angle / 6.2831853 + 0.25) * most;   // (the first arc starts at the top)
                float arc = floor(turned);
                float along = frac(turned);
                float gap = step(0.035, along) * step(along, 0.965);
                float left = floor(_Charges + 0.5);
                float lit = arc < left - 1.0 ? 1.0 : (arc < left ? step(along, saturate(_Burn) * 0.93 + 0.035) : 0.0);
                float band = smoothstep(0.84, 0.9, r) * (1.0 - smoothstep(0.97, 1.0, r));
                float rim = band * gap * lerp(0.12, 1.0, lit);

                float glow = comb * 0.55 + glint * (1.0 - comb) + veins * 0.6 + rings + rim * 1.6;
                half3 rgb = _Color.rgb * (0.35 + glow) * (1.0 + _Hit * 1.5);
                half alpha = saturate(_Skin + comb * 0.4 + glint + veins * 0.35 + rings * 0.6 + rim + _Hit * 0.35) * inside * _Alpha;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
