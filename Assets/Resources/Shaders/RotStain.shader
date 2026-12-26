// A patch of rust, blood or cracked glass on a real thing. It eats outward from its middle through the same pattern
// as the room (RotNoise), and is compared with the real room's depth as if a little nearer, like RoomSkin.
Shader "Outbreak/RotStain"
{
    Properties
    {
        _Grow ("Grow", Range(0, 1)) = 1
        _Dark ("Dark", Color) = (0.06, 0.01, 0.01, 1)
        _Light ("Light", Color) = (0.24, 0.03, 0.03, 1)
        _Cracks ("Cracks", Range(0, 1)) = 0
        _Offset ("Offset", Vector) = (0, 0, 0, 0)
        _Bias ("Depth Bias", Float) = 0.12
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Geometry-80" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "RotStain"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_RotNoise);
            SAMPLER(sampler_RotNoise);

            CBUFFER_START(UnityPerMaterial)
                half4 _Dark;
                half4 _Light;
                float4 _Offset;
                half _Grow;
                half _Cracks;
                float _Bias;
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
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half2 pattern = SAMPLE_TEXTURE2D(_RotNoise, sampler_RotNoise, input.uv * 0.45 + _Offset.xy).rg;
                half2 fine = SAMPLE_TEXTURE2D(_RotNoise, sampler_RotNoise, input.uv * 1.7 + _Offset.yx).rg;
                float2 fromMiddle = input.uv - 0.5;
                half away = saturate(length(fromMiddle) * 2.0);

                // ragged all round: the pattern decides how far out each part reaches
                half reach = _Grow * 1.2h - away - pattern.r * 0.5h;
                // gone before the edge of the square it's drawn on
                half patch = smoothstep(0.0h, 0.12h, reach) * (1.0h - smoothstep(0.82h, 0.98h, away));

                // broken glass: lines out from the middle, and rings that cross them
                half turn = atan2(fromMiddle.y, fromMiddle.x) * 0.159155 + pattern.r * 0.16;
                half spokes = smoothstep(0.44h + away * 0.04h, 0.5h, abs(frac(turn * 9.0) - 0.5h));
                half rings = smoothstep(0.44h, 0.5h, abs(frac(away * 4.0 + pattern.r * 0.8) - 0.5h));
                half glass = max(spokes, rings * 0.7h) * step(away, _Grow * (0.75h + pattern.r * 0.25h));

                half3 stain = lerp(_Dark.rgb, _Light.rgb, saturate(fine.r * 1.2h - 0.2h));
                stain = lerp(stain, _Dark.rgb, smoothstep(0.7h, 0.95h, fine.g) * 0.7h);
                half3 color = lerp(stain, lerp(_Dark.rgb, _Light.rgb, glass), _Cracks);
                half alpha = lerp(patch * (0.74h + 0.24h * fine.r), max(glass * 0.9h, patch * 0.45h), _Cracks);
                clip(alpha - 0.01h);

                // as bright as the real room
                Light main = GetMainLight();
                half light = saturate(dot(main.color, half3(0.33h, 0.33h, 0.33h)));
                return half4(color * (0.5h + 0.9h * light), alpha);
            }
            ENDHLSL
        }
    }
}
