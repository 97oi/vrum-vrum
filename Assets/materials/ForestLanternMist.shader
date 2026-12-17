Shader "FarshMatch/Forest Lantern Mist"
{
    Properties
    {
        [HDR] _GlowColor ("Glow Color", Color) = (1, 0.53, 0.22, 1)
        _Strength ("Glow Strength", Range(0, 0.5)) = 0.22
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Front
            ZWrite Off
            ZTest Always
            Blend One One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                float _Strength;
            CBUFFER_END

            struct Vertex
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 sphere : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Vertex input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output = (Varyings)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.sphere.xyz = TransformObjectToWorld(float3(0, 0, 0));
                output.sphere.w = distance(output.sphere.xyz, TransformObjectToWorld(float3(0.5, 0, 0)));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 camera = GetCameraPositionWS();
                float3 ray = normalize(input.positionWS - camera);
                float3 center = input.sphere.xyz - camera;
                float radius = input.sphere.w;
                float closest = dot(ray, center);
                float chordSquared = radius * radius - dot(center, center) + closest * closest;
                if (chordSquared <= 0) return 0;
                float halfChord = sqrt(chordSquared);

                float2 uv = input.positionCS.xy / _ScaledScreenParams.xy;
                float depth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 surface = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float end = min(closest + halfChord, dot(surface - camera, ray));
                float path = saturate((end - max(0, closest - halfChord)) / (2 * radius));
                float glow = path * saturate(chordSquared / (radius * radius)) * exp(-max(0, closest) * 0.023);
                return half4(_GlowColor.rgb * (glow * _Strength), 0);
            }
            ENDHLSL
        }
    }
}
