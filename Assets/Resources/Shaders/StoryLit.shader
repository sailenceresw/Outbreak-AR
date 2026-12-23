// Everything in a story scene, sets and people alike. It has its own four lights, set by StoryStage, so
// the scene looks the same whatever the real room's light is doing to the rest of the game.
Shader "Outbreak/StoryLit"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2)) = 0
        // light the surface gives off by itself: lamps, screens, windows
        _Glow ("Glow", Range(0, 4)) = 0
        _Shine ("Shine", Range(0, 1)) = 0.15
        // 1: the texture is laid on in metres from the world's axes, for boxes of any size
        _Planar ("World Texture", Float) = 0
        _Tile ("Metres Per Tile", Float) = 2
        _Cutoff ("Cutoff", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);
        SAMPLER(sampler_BumpMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Glow;
            half _Shine;
            half _Planar;
            float _Tile;
            half _Cutoff;
        CBUFFER_END

        // xyz place, w one over its reach in metres; colour already multiplied by strength
        float4 _StoryLightPosition[4];
        half4 _StoryLightColor[4];
        half4 _StorySky;
        half4 _StoryGround;
        // rgb colour, a how much of it per metre
        half4 _StoryFog;
        // where people stand: xyz feet, w how wide the soft shadow under them is
        float4 _StoryFeet[4];

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half4 tangentWS : TEXCOORD2;
            float2 uv : TEXCOORD3;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.tangentWS = half4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w * GetOddNegativeScale());
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            return output;
        }

        float2 SurfaceUV(Varyings input)
        {
            if (_Planar < 0.5h) return input.uv;
            half3 facing = abs(input.normalWS);
            float2 uv = facing.y > max(facing.x, facing.z) ? input.positionWS.xz
                : facing.x > facing.z ? input.positionWS.zy : input.positionWS.xy;
            return uv / _Tile;
        }
        ENDHLSL

        Pass
        {
            Name "StoryLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local_fragment _ _ALPHATEST_ON

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 surface = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, SurfaceUV(input)) * _BaseColor;
                #if defined(_ALPHATEST_ON)
                clip(surface.a - _Cutoff);
                #endif

                half3 normal = normalize(input.normalWS);
                if (_BumpScale > 0.01h)
                {
                    half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                    half3 tangent = normalize(input.tangentWS.xyz);
                    half3 bitangent = cross(normal, tangent) * input.tangentWS.w;
                    normal = normalize(bump.x * tangent + bump.y * bitangent + bump.z * normal);
                }
                if (!front) normal = -normal;

                float3 toEye = _WorldSpaceCameraPos - input.positionWS;
                float depth = length(toEye);
                half3 view = toEye / depth;
                half3 light = lerp(_StoryGround.rgb, _StorySky.rgb, normal.y * 0.5h + 0.5h);
                half3 shine = 0;
                for (int i = 0; i < 4; i++)
                {
                    float3 toLight = _StoryLightPosition[i].xyz - input.positionWS;
                    float away = max(length(toLight), 0.01);
                    half reach = saturate(1.0 - away * _StoryLightPosition[i].w);
                    half3 direction = toLight / away;
                    half3 color = _StoryLightColor[i].rgb * (reach * reach);
                    // wrapped a little past the edge, as light does on skin and in dusty rooms
                    light += color * saturate((dot(normal, direction) + 0.2h) / 1.2h);
                    // to the power of 32
                    half glint = saturate(dot(normal, normalize(direction + view)));
                    glint *= glint;
                    glint *= glint;
                    glint *= glint;
                    glint *= glint;
                    shine += color * (glint * glint);
                }

                if (normal.y > 0.7h)
                {
                    for (int f = 0; f < 4; f++)
                    {
                        float3 away = input.positionWS - _StoryFeet[f].xyz;
                        half near = saturate(1.0 - length(away.xz) / max(_StoryFeet[f].w, 0.01)) * step(abs(away.y), 0.15);
                        light *= 1.0h - 0.75h * near * near;
                    }
                }

                half3 color = surface.rgb * (light + _Glow) + shine * _Shine;
                half fog = 1.0 - exp(-depth * _StoryFog.a);
                return half4(lerp(color, _StoryFog.rgb, fog * saturate(1.0h - _Glow * 0.2h)), 1);
            }
            ENDHLSL
        }

        // the pipeline reads depth back after the opaque pass; without this the scene would be missing from it
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth
            #pragma multi_compile_local_fragment _ _ALPHATEST_ON

            half4 FragDepth(Varyings input) : SV_Target
            {
                #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, SurfaceUV(input)).a * _BaseColor.a - _Cutoff);
                #endif
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
