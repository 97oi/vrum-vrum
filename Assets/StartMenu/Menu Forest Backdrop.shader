Shader "FarshMatch/Menu Forest Backdrop"
{
    Properties
    {
        _ForestTex ("Forest panorama strip", 2D) = "white" {}
        _FogColor ("Fog", Color) = (0.263, 0.369, 0.412, 1)
        _SourceSky ("Sky color in the forest texture", Color) = (0.576, 0.690, 0.659, 1)
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _ForestTex;
            half4 _FogColor;
            half4 _SourceSky;

            struct Vertex
            {
                float4 position : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Vertex input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = UnityObjectToClipPos(input.position);
                output.direction = input.position.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float yaw = atan2(direction.x, direction.z);
                // Mirrored strips meet at identical texels in all directions.
                float u = 1.0 - abs(frac(yaw * 0.318309886 + 0.25) * 2.0 - 1.0);
                float v = saturate((direction.y + 0.20) / 0.47);
                half3 forest = tex2D(_ForestTex, float2(u, v)).rgb;
                half3 tinted = forest * _FogColor.rgb / max(_SourceSky.rgb, 0.01);
                half visible = smoothstep(0.30, 0.52, v) *
                    (1.0 - smoothstep(0.13, 0.26, direction.y));
                return half4(lerp(_FogColor.rgb, tinted, visible * 0.62), 1.0);
            }
            ENDCG
        }
    }
}
