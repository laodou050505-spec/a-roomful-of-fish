// 真机的“天空一点点包裹真实房间”：画在房间盒子内壁（天花板 + 四墙）上。按全局 _AAEnv 化开的地方显示天空（按视线方向取色，远在无穷处），
// 没化开的地方 alpha = 0 → 露出透视。边缘：一条平涂的云边（奶白）+ 很窄的金线，不是渐变虚边（和概念图 04 一致）。
// 化开顺序见 AAEnv.hlsl（11-27 起边缘是不规则的云团 / 长条，会慢慢漂）。
// 写深度：天空在最远处（Background 队列、ZWrite Off），家具 / 手不被遮（透视层本身没有深度，虚拟物体都画在它前面）。
Shader "AA/SkyWindow"
{
    Properties { _Clock ("时刻", Float) = 0.45 _Wet ("雨", Float) = 0 _Flash ("远雷", Float) = 0 _Ceiling ("天花板 1 / 墙 0", Float) = 1 _RoomH ("房高", Float) = 2.6 }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AANoise.hlsl"
            CBUFFER_START(UnityPerMaterial) float _Clock, _Wet, _Flash, _Ceiling, _RoomH; CBUFFER_END
            float _AATime, _AAEnv; float4 _PondC;
            #include "AASkyFn.hlsl"
            #include "AAEnv.hlsl"
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.w = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.w); return o; }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_AAEnv < 0.002) discard;
                float eS; float e = aaEnvE(i.w, _Ceiling, _RoomH, _PondC.xz, _AATime, _AAEnv, eS);   // 已经化开多深（米）：>0 是天空
                float a = smoothstep(-0.004, 0.004, e); if (a <= 0.001) discard;
                float3 d = normalize(i.w - GetCameraPositionWS());
                half3 c = aaSkyView(d, _Clock, _Wet, _Flash);   // 11-28：天色查烘好的全景图 + 星月雨电实时
                half4 rim = aaEnvRim(e, eS, i.w, _Ceiling, _RoomH, _AATime, saturate((_Clock - 2.6) / 0.7)); c = lerp(c, rim.rgb, rim.a);   // 云边 + 金色霞带
                return half4(c * a, a);
            }
            ENDHLSL
        }
    }
}
