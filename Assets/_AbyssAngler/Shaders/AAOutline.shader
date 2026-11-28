// 交互描边（11-28 用户：星星很丑；物体本身加个简单描边提示）—— 只画在“正被看着的那一个物件”上（GazeCueView 临时给它套一层外壳）。
//   立体物件（_Mode 0）：沿法线往外撑一圈、只画背面（Cull Front）→ 物件本身挡住中间，露出的一圈就是描边；
//   纸（_Mode 1）：薄片没有“外面”，改成从中心按各轴放大一圈、往后推一点，再按原来的撕边透明度裁掉 → 描边跟着撕边走；
//   鱼（_Swim 1）：外壳也走同一套摆尾变形（参数每帧从鱼的材质抄过来），描边跟着身子摆。
//   宽度 _W 按“离眼睛的距离 × 角度”给（远近都是同样的细线）；颜色预乘半透明，_Alpha 淡入淡出。
Shader "AA/Outline"
{
    Properties
    {
        _Color ("描边色", Color) = (1, 0.86, 0.56, 1)
        _Alpha ("不透明度", Range(0, 1)) = 1
        _W ("宽度（米）", Float) = 0.004
        _Mode ("0 法线外撑 / 1 从中心放大", Float) = 0
        _Pivot ("放大中心（物体空间）", Vector) = (0, 0, 0, 0)
        _Grow ("各轴放大倍数", Vector) = (1, 1, 1, 0)
        _BaseMap ("撕边透明度（纸）", 2D) = "white" {}
        _Cutoff ("透明度阈值", Float) = 0
        _Swim ("跟着摆尾", Float) = 0
        _SwimAmp ("摆幅", Float) = 0.09
        _SwimFreq ("频率", Float) = 0
        _SwimLen ("身长", Float) = 1
        _SwimPhase ("相位", Float) = 0
        _SwimDir ("鱼头方向", Float) = 1
        _SwimCenter ("身体中心", Float) = 0
        _SwimAxis ("身长轴", Float) = 1
        _SwimSpan ("翼展", Float) = 1
        _FlopBend ("", Float) = 0
        _FlopTail ("", Float) = 0
        _FlopHop ("", Float) = 0
        _FlopPivot ("", Float) = 0.38
        _FlopPlane ("", Float) = 0
        _FinHinge ("", Vector) = (0, 0, 0, 0)
        _Cull ("剔除", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull] ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _STEREO_INSTANCING_ON _STEREO_MULTIVIEW_ENABLED
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            half4 _Color; half _Alpha, _Cutoff; float _W, _Mode, _Swim; float4 _Pivot, _Grow, _BaseMap_ST;
            float _SwimAmp, _SwimFreq, _SwimLen, _SwimPhase, _SwimDir, _SwimCenter, _SwimAxis, _SwimSpan, _ClipY, _ClipDir, _FlopBend, _FlopTail, _FlopHop, _FlopPivot, _FlopPlane, _Cull;
            float4 _FinHinge;
            CBUFFER_END
            float _AATime;
            #include "AASwim.hlsl"
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                V o; UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = i.pos.xyz;
                if (_Swim > 0.5) p = aaSwimEx(p, i.c.r, i.c.g);
                float3 w;
                if (_Mode < 0.5)
                {
                    w = TransformObjectToWorld(p) + normalize(TransformObjectToWorldNormal(i.n)) * _W;
                }
                else
                {
                    p = _Pivot.xyz + (p - _Pivot.xyz) * _Grow.xyz;
                    w = TransformObjectToWorld(p);
                    w += normalize(w - GetCameraPositionWS()) * 0.003;   // 往后推 3 mm：纸本身在前面挡住中间
                }
                o.cs = TransformWorldToHClip(w); o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_Cutoff > 0) clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                return half4(_Color.rgb * _Alpha, _Alpha);
            }
            ENDHLSL
        }
    }
}
