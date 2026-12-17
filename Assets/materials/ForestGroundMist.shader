Shader "FarshMatch/Forest Ground Mist"
{
    Properties
    {
        _MistColor ("Mist Color", Color) = (0.16, 0.22, 0.31, 1)
        _Density ("Ground Density", Range(0, 0.1)) = 0.046
        _Height ("Height Falloff", Float) = 1.45
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZWrite Off
            ZTest Always
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _MistColor;
                float _Density;
                float _Height;
            CBUFFER_END

            float DensityAtHeight(float y)
            {
                return exp(-max(y, 0) / max(_Height, 0.01));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.positionCS.xy / _ScaledScreenParams.xy;
                float depth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    if (depth <= 0.00001) return 0;
                #else
                    if (depth >= 0.99999) return 0;
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif

                float3 surface = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 camera = GetCameraPositionWS();
                float thickness = (DensityAtHeight(lerp(camera.y, surface.y, 1.0 / 6.0))
                    + DensityAtHeight(lerp(camera.y, surface.y, 0.5))
                    + DensityAtHeight(lerp(camera.y, surface.y, 5.0 / 6.0))) / 3;
                float distance = max(length(surface - camera) - 3, 0);
                float opacity = 1 - exp(-distance * _Density * thickness);
                return half4(_MistColor.rgb, opacity);
            }
            ENDHLSL
        }
    }
}
