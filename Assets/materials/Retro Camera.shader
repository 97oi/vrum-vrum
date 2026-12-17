Shader "FarshMatch/Retro Camera"
{
    Properties
    {
        _PixelHeight ("Pixel Grid Height", Range(180, 1080)) = 540
        _ColorSteps ("Color Steps", Range(8, 64)) = 40
        _Dither ("Dither Strength", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Retro Camera"
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _PixelHeight;
                float _ColorSteps;
                float _Dither;
            CBUFFER_END

            float _RacePixelSpread;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 screenSize = GetScaledScreenParams().xy;
                float2 uv = saturate((input.texcoord - _BlitScaleBias.zw) / _BlitScaleBias.xy);
                float2 grid = max(1.0, round(screenSize * min(1.0, _PixelHeight / screenSize.y)));
                float2 cell = min(floor(uv * grid), grid - 1.0);
                float2 pixel = (cell + 0.5) / grid;
                half4 source = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, DYNAMIC_SCALING_APPLY_SCALEBIAS(pixel), 0);

                // Blend into a coarser grid so the edges soften as the overlay comes in.
                if (_RacePixelSpread > 0.001)
                {
                    float spread = smoothstep(0.0, 1.0, _RacePixelSpread);
                    float2 coarseGrid = max(1.0, round(grid * 0.35));
                    float2 coarseCell = min(floor(uv * coarseGrid), coarseGrid - 1.0);
                    float2 coarsePixel = (coarseCell + 0.5) / coarseGrid;
                    float2 offset = float2(0.65, 0.0) / coarseGrid;
                    half4 left = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, DYNAMIC_SCALING_APPLY_SCALEBIAS(saturate(coarsePixel - offset)), 0);
                    half4 right = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, DYNAMIC_SCALING_APPLY_SCALEBIAS(saturate(coarsePixel + offset)), 0);
                    half4 bottom = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, DYNAMIC_SCALING_APPLY_SCALEBIAS(saturate(coarsePixel - offset.yx * coarseGrid.x / coarseGrid.y)), 0);
                    half4 top = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, DYNAMIC_SCALING_APPLY_SCALEBIAS(saturate(coarsePixel + offset.yx * coarseGrid.x / coarseGrid.y)), 0);
                    source = lerp(source, (left + right + bottom + top) * 0.25, spread);
                    source.rgb *= lerp(1.0, 0.64, spread);
                }

                // Keep the dither on the pixel grid and preserve bright lantern highlights.
                float2 parity = fmod(cell, 2.0);
                float threshold = (2.0 * parity.x + 3.0 * parity.y - 4.0 * parity.x * parity.y - 1.5) * 0.25;
                float3 color = saturate(source.rgb);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    color = LinearToSRGB(color);
                #endif
                color = saturate(floor(color * _ColorSteps + 0.5 + threshold * _Dither) / _ColorSteps);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    color = SRGBToLinear(color);
                #endif
                return half4(color + max(source.rgb - 1.0, 0.0), source.a);
            }
            ENDHLSL
        }
    }
}
