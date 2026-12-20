// The ruined surfaces laid over the real floor, walls and tables. Drawn right after the camera
// picture and before everything else, so zombies are never hidden behind a wall the phone guessed wrong.
Shader "Outbreak/RoomSkin"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "gray" {}
        _Opacity ("Opacity", Range(0, 1)) = 0.95
        // metres the surface is pulled toward the camera when it's compared with the real room's depth
        _Bias ("Depth Bias", Float) = 0.12
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry-100" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "RoomSkin"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half _Opacity;
                float _Bias;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half alpha : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(world);

                // the phone's depth estimate is a few centimetres out; compare as if slightly nearer
                float3 toPoint = world - _WorldSpaceCameraPos;
                float range = max(length(toPoint), 0.001);
                float nearer = max(range - _Bias, range * 0.5);
                float4 nearCS = TransformWorldToHClip(_WorldSpaceCameraPos + toPoint * (nearer / range));
                if (output.positionCS.w > 0.01 && nearCS.w > 0.01)
                {
                    output.positionCS.z = nearCS.z / nearCS.w * output.positionCS.w;
                }

                output.uv = input.uv;
                output.alpha = input.color.a * _Opacity;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb;
                // follow the real room's brightness, so the ruins don't glow in the dark
                half light = saturate(dot(GetMainLight().color, half3(0.33h, 0.33h, 0.33h)));
                return half4(color * (0.55h + 0.75h * light), input.alpha);
            }
            ENDHLSL
        }
    }
}
