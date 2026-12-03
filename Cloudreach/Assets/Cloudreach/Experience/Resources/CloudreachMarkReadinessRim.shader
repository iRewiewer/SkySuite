Shader "Cloudreach/Mark Readiness Rim"
{
    Properties
    {
        _RimColor ("Next mark color", Color) = (1, 1, 1, 1)
        _Strength ("Pulse strength", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent-50" "RenderType" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Back
            ZWrite Off
            ZTest LEqual
            Offset -1, -1

            CGPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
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
                float3 worldPosition : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
                UNITY_FOG_COORDS(2)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _RimColor;
            half _Strength;

            RasterVertex Vertex(MeshVertex vertex)
            {
                RasterVertex output;
                UNITY_SETUP_INSTANCE_ID(vertex);
                UNITY_INITIALIZE_OUTPUT(RasterVertex, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = UnityObjectToClipPos(vertex.vertex);
                output.worldPosition = mul(unity_ObjectToWorld, vertex.vertex).xyz;
                output.worldNormal = UnityObjectToWorldNormal(vertex.normal);
                UNITY_TRANSFER_FOG(output, output.position);
                return output;
            }

            fixed4 Fragment(RasterVertex input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 viewDirection = normalize(UnityWorldSpaceViewDir(input.worldPosition));
                float facing = saturate(dot(normalize(input.worldNormal), viewDirection));
                float edge = smoothstep(0.4, 0.9, 1.0 - facing);
                fixed4 color = fixed4(_RimColor.rgb, edge * _Strength * 0.72);
                UNITY_APPLY_FOG(input.fogCoord, color);
                return color;
            }
            ENDCG
        }
    }
    Fallback Off
}
