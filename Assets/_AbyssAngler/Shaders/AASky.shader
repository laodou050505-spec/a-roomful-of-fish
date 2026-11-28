// 天空罩 + 房间替身的“化开”遮罩（方案第 0.1 节：天空 = 进度）
//   AA/Sky         天空球：绘本感平涂天空（上下两三层色带）+ 软软的平涂云；晨 / 午 / 黄昏 / 夜由 _Clock 0~4 插值
//   AA/RoomStandIn 电脑上的“透视画面替身”（墙 / 天花板）：按 _AAEnv 化开的区域 discard，露出后面的天空
//                  真机上没有这个材质：天空罩用同一个遮罩函数决定显示在哪里，其余地方是透视画面
Shader "AA/Sky"
{
    Properties { _Clock ("时刻 0 晨 1 午 2 黄昏 3 夜", Range(0, 4)) = 0.4 }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Cull Front ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AANoise.hlsl"
            CBUFFER_START(UnityPerMaterial) float _Clock, _Wet, _Flash; CBUFFER_END
            float _AATime;
            #include "AASkyFn.hlsl"
            struct V { float4 cs : SV_POSITION; float3 d : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); float4 p = i.p; o.d = p.xyz; o.cs = TransformObjectToHClip(p.xyz); return o; }
            half4 frag(V i) : SV_Target
            { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 c = aaSkyView(i.d, _Clock, _Wet, _Flash);   // 11-28：和头显天窗同一个函数（同一张全景图、同样上抬 0.15）
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
