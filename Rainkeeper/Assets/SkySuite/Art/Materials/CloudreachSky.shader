Shader "Cloudreach/Quiet Sky"
{
    Properties { _Zenith("Zenith",Color)=(0.31,0.66,0.73,1) _Horizon("Horizon",Color)=(0.85,0.92,0.89,1) _Lower("Lower",Color)=(0.79,0.84,0.82,1) }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct appdata { float4 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos:SV_POSITION;float3 dir:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            float4 _Zenith,_Horizon,_Lower;
            v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.dir=v.vertex.xyz;return o;}
            fixed4 frag(v2f i):SV_Target{float3 d=normalize(i.dir);float t=pow(saturate(d.y),0.65);float3 c=lerp(_Horizon.rgb,_Zenith.rgb,t);c=lerp(c,_Lower.rgb,saturate(-d.y*2));float sun=pow(saturate(dot(d,normalize(float3(-0.6,0.4,0.7)))),130);c+=float3(0.11,0.08,0.03)*sun;return float4(c,1);}
            ENDCG
        }
    }
}
