// 和风小池的三个着色器（美术标准：Docs/概念图/02_池子.png，平涂色块、不勾线）
//   AA/PondMask  只写 stencil=1（池口形状），不出颜色
//   AA/PondWater 水面：按离池心的距离分层平涂（外圈碧绿 → 青绿 → 青蓝 → 深蓝 → 池心深渊），边界用噪声扭成不规则色块；
//                方块光斑（缓慢漂移）、断续的涟漪弧线（浮漂、咬钩、雨滴都会起涟漪，最多 8 个）。半透明：底下的鱼影透出来。
//   AA/Underwater 水下空间（大圆柱 + 底）：上青下深蓝，越深越暗；只在池口里画
Shader "AA/PondMask"
{
    SubShader
    {
        Tags { "Queue" = "Geometry-20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ColorMask 0 ZWrite Off
            Stencil { Ref 1 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID }; struct V { float4 cs : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.cs = TransformObjectToHClip(i.p.xyz); return o; }
            half4 frag(V i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); return 0; }
            ENDHLSL
        }
    }
}
