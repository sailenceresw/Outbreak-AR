// The ruined surfaces laid over the real floor, walls and tables. Drawn right after the camera
// It only shows where the rot has crept to: dark veins first, then the surface behind them.
// Drawn before the zombies, so zombies are never hidden behind a wall the phone guessed wrong.
Shader "Outbreak/RoomSkin"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "gray" {}
        // the surface's bumps: bricks, cracks, chipped plaster; flat when missing
        _BumpMap ("Normal Map", 2D) = "bump" {}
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
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            // the rot from above, repeating as the player walks, and the pattern it eats its way through:
            // r is how long each spot holds out, g the veins that run ahead
            TEXTURE2D(_RotTex);
            SAMPLER(sampler_RotTex);
            TEXTURE2D(_RotNoise);
            SAMPLER(sampler_RotNoise);
            float _RotScale;
            float _RotFloor;

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half _Opacity;
                float _Bias;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half alpha : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                float3 toCamera : TEXCOORD4;
                float3 world : TEXCOORD5;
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
                VertexNormalInputs normals = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.normalWS = normals.normalWS;
                output.tangentWS = half4(normals.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.toCamera = _WorldSpaceCameraPos - world;
                output.world = world;
                return output;
            }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                // it climbs: the top of a wall turns last
                half rot = SAMPLE_TEXTURE2D(_RotTex, sampler_RotTex, input.world.xz * _RotScale).r;
                half height = saturate((input.world.y - _RotFloor) / 2.4);
                half turned = saturate(rot * 1.5h - height * 0.5h);
                half2 pattern = SAMPLE_TEXTURE2D(_RotNoise, sampler_RotNoise, input.uv * 0.8).rg;
                half solid = smoothstep(pattern.r, pattern.r + 0.14h, turned * 1.25h - 0.08h);
                half veins = smoothstep(0.7h, 0.92h, pattern.g) * smoothstep(0.02h, 0.3h, turned) * (1.0h - solid);
                half cover = max(solid, veins * 0.9h);
                clip(cover - 0.01h);
                // wet and dark where it's fresh, with a slow red pulse
                half fresh = saturate(solid * (1.0h - solid) * 4.0h + veins) * (1.0h - turned * 0.6h);

                half3 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb;
                half3 bump = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv));
                half3 n = normalize(input.normalWS);
                half3 t = normalize(input.tangentWS.xyz);
                half3 b = cross(n, t) * input.tangentWS.w;
                n = normalize(bump.x * t + bump.y * b + bump.z * n);
                // the surfaces are drawn from both sides
                n = front ? n : -n;

                // follow the real room's brightness, so the ruins don't glow in the dark
                Light main = GetMainLight();
                half light = saturate(dot(main.color, half3(0.33h, 0.33h, 0.33h)));
                // lit partly from the room's light and partly from the player, so bricks and cracks
                // stand out from wherever they're seen
                half3 view = normalize(input.toCamera);
                half3 from = normalize(view * 0.7h + main.direction * 0.3h + half3(0, 0.35h, 0));
                half shade = 0.35h + 0.65h * saturate(dot(n, from));
                half3 lit = color * (0.45h + 0.9h * light) * shade * 1.15h;
                half pulse = 0.75h + 0.25h * sin(_Time.y * 2.5);
                lit = lerp(lit, half3(0.16h, 0.012h, 0.015h) * pulse, fresh * 0.85h);
                return half4(lit, input.alpha * cover);
            }
            ENDHLSL
        }
    }
}
