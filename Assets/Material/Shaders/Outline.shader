// A coloured line round a model: the model drawn again, slightly fatter
// and inside out, in one flat colour - so only the rim shows round the
// real model. The line keeps the same thickness on screen however big
// or far away the model is.
Shader "TaintedSurge/Outline"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 1, 1, 1)
        _Width ("Width (share of the screen's height)", Float) = 0.004
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Width;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                // Pushed outwards on the screen, along the way the surface faces.
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float2 out2 = mul((float3x3)UNITY_MATRIX_VP, normalWS).xy;
                float len = length(out2);
                if (len > 1e-5)
                {
                    out2 /= len;
                    out2.x *= _ScreenParams.y / _ScreenParams.x;
                    output.positionCS.xy += out2 * _Width * 2.0 * output.positionCS.w;
                }
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return half4(_Color.rgb, 1);
            }
            ENDHLSL
        }
    }
}
