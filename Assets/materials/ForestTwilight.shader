Shader "FarshMatch/Forest Twilight"
{
    Properties
    {
        _HorizonColor ("Horizon", Color) = (0.212, 0.286, 0.388, 1)
        _TwilightColor ("Twilight", Color) = (0.29, 0.39, 0.53, 1)
        _ZenithColor ("Upper Sky", Color) = (0.071, 0.115, 0.221, 1)
        _SunsetDirection ("Sunset Direction", Vector) = (-0.94, 0, 0.34, 0)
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

            half4 _HorizonColor;
            half4 _TwilightColor;
            half4 _ZenithColor;
            float4 _SunsetDirection;

            Varyings Vert(Vertex input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                UNITY_INITIALIZE_OUTPUT(Varyings, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = UnityObjectToClipPos(input.position);
                output.direction = input.position.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float height = saturate(direction.y);
                float2 azimuth = direction.xz / max(length(direction.xz), 0.0001);
                float alignment = dot(azimuth, normalize(_SunsetDirection.xz));
                half glow = smoothstep(0.2, 0.94, alignment) * smoothstep(0, 0.06, height)
                    * (1 - smoothstep(0.08, 0.42, height));
                half4 sky = lerp(_HorizonColor, _ZenithColor, smoothstep(0, 0.05, height));
                return lerp(sky, _TwilightColor, glow);
            }
            ENDCG
        }
    }
}
