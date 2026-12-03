Shader "Rainkeeper/Watering Cloud Outline"
{
    Properties
    {
        _OutlineColor ("Watering window color", Color) = (1, 0.85, 0.4, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent-50" "RenderType" = "Transparent" }
        Pass
        {
            Cull Front
            ZWrite Off
            ZTest LEqual

            CGPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct MeshVertex
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct RasterVertex
            {
                float4 position : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _OutlineColor;

            RasterVertex Vertex(MeshVertex vertex)
            {
                RasterVertex output;
                UNITY_SETUP_INSTANCE_ID(vertex);
                UNITY_INITIALIZE_OUTPUT(RasterVertex, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = UnityObjectToClipPos(vertex.vertex);

                // Project the normal per eye and expand the back faces by a fixed screen width.
                // The original opaque puffs hide the parts of the expanded hull inside the cloud.
                float3 worldNormal = UnityObjectToWorldNormal(vertex.normal);
                float4 clipNormal = mul(UNITY_MATRIX_VP, float4(worldNormal, 0.0));
                float2 screenSize = _ScreenParams.xy;
                #if defined(UNITY_SINGLE_PASS_STEREO)
                screenSize *= unity_StereoScaleOffset[unity_StereoEyeIndex].xy;
                #endif
                float2 outward = (clipNormal.xy * output.position.w - output.position.xy * clipNormal.w) * screenSize;
                outward *= rsqrt(max(dot(outward, outward), 1e-8));
                output.position.xy += outward * (4.0 / screenSize) * output.position.w;
                return output;
            }

            fixed4 Fragment(RasterVertex input) : SV_Target
            {
                return _OutlineColor;
            }
            ENDCG
        }
    }
    Fallback Off
}
