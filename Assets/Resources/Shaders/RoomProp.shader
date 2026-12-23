// Things fixed to the ruined walls (pipes, a boarded window, a notice, a vent). Lit like RoomSkin and,
// like it, compared with the real room's depth as if a little nearer, so the phone's rough idea of
// where the real wall is doesn't cut them off. Solid, so a zombie behind a pipe is hidden by it.
Shader "Outbreak/RoomProp"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "gray" {}
        _Bias ("Depth Bias", Float) = 0.15
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry-90" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "RoomProp"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Bias;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float3 toCamera : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(world);

                float3 toPoint = world - _WorldSpaceCameraPos;
                float range = max(length(toPoint), 0.001);
                float nearer = max(range - _Bias, range * 0.5);
                float4 nearCS = TransformWorldToHClip(_WorldSpaceCameraPos + toPoint * (nearer / range));
                if (output.positionCS.w > 0.01 && nearCS.w > 0.01)
                {
                    output.positionCS.z = nearCS.z / nearCS.w * output.positionCS.w;
                }

                output.uv = input.uv;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.toCamera = _WorldSpaceCameraPos - world;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb;
                half3 n = normalize(input.normalWS);
                Light main = GetMainLight();
                half light = saturate(dot(main.color, half3(0.33h, 0.33h, 0.33h)));
                half3 view = normalize(input.toCamera);
                half3 from = normalize(view * 0.7h + main.direction * 0.3h + half3(0, 0.35h, 0));
                half shade = 0.35h + 0.65h * saturate(dot(n, from));
                return half4(color * (0.45h + 0.9h * light) * shade * 1.15h, 1.0h);
            }
            ENDHLSL
        }
    }
}
