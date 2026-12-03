Shader "Hidden/Skyward/Reset Fade"
{
    Properties
    {
        _Opacity ("Opacity", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Overlay+100" "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            float _Opacity;

            struct Attributes
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 clipPosition : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                UNITY_INITIALIZE_OUTPUT(Varyings, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                // Use the full viewport of each eye regardless of the camera projection.
                output.clipPosition = float4(input.vertex.xy, 0.5, 1);
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                return fixed4(0, 0, 0, _Opacity);
            }
            ENDCG
        }
    }
}
