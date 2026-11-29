// 交互描边（11-28 用户：星星很丑；物体本身加个简单描边提示）—— 只画在“正被看着的那一个物件”上（GazeCueView 临时给它套一层外壳）。
// 11-29 改成“模板描轮廓”，只出现在物件外轮廓的外面，不会盖到物件本身（原来的沿法线外撑壳在凹进去的地方会露到前面：猫脸上一片金色碎斑）。
//   GazeCueView 给每块部件挂两份材质：遮罩材质（只开 Mask，队列 2989）和描边材质（只开 Outer / Inner，队列 2990）→ 所有部件先全部标完，再画描边，
//   部件之间、部件内部的线都被遮掉，只剩整个物件最外面一圈：
//   第 1 遍 Mask：用物件原网格（同样的摆尾变形）只写模板值 8，不出颜色 —— 标出“物件本身占的像素”；
//   第 2 遍 Outer：外撑 2.4 倍宽画暖棕，模板 ≠ 8 才画（物件本身那一块被挡掉）；
//   第 3 遍 Inner：外撑 1 倍宽画亮金，同样模板 ≠ 8。三遍按 Pass 顺序、同一个材质一次画完。
//   立体物件（_Mode 0）沿法线外撑；纸（_Mode 1）从中心按各轴放大，按撕边透明度裁；鱼（_Swim 1）走同一套摆尾。宽度 _W 按距离换算（远近一样细）。
//   不写深度、深度测试照常（被挡住的地方不画）；预乘半透明，_Alpha 淡入淡出。模板值 8 只在这三遍里用（池子 / 水下用的是 1）。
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
    }
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    CBUFFER_START(UnityPerMaterial)
    half4 _Color; half _Alpha, _Cutoff; float _W, _Mode, _Swim; float4 _Pivot, _Grow, _BaseMap_ST;
    float _SwimAmp, _SwimFreq, _SwimLen, _SwimPhase, _SwimDir, _SwimCenter, _SwimAxis, _SwimSpan, _ClipY, _ClipDir, _FlopBend, _FlopTail, _FlopHop, _FlopPivot, _FlopPlane;
    float4 _FinHinge;
    CBUFFER_END
    float _AATime;
    #include "AASwim.hlsl"
    struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
    V Build(A i, float k)
    {
        UNITY_SETUP_INSTANCE_ID(i);
        V o; UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        float3 p = i.pos.xyz;
        if (_Swim > 0.5) p = aaSwimEx(p, i.c.r, i.c.g);
        float3 w;
        if (_Mode < 0.5) w = TransformObjectToWorld(p) + normalize(TransformObjectToWorldNormal(i.n)) * _W * k;
        else { p = _Pivot.xyz + (p - _Pivot.xyz) * (1 + (_Grow.xyz - 1) * k); w = TransformObjectToWorld(p); }
        o.cs = TransformWorldToHClip(w); o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
        return o;
    }
    V vertMask(A i) { return Build(i, 0); }
    V vertOuter(A i) { return Build(i, 2.4); }
    V vertInner(A i) { return Build(i, 1); }
    void Cut(float2 uv) { if (_Cutoff > 0) clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - _Cutoff); }
    half4 fragMask(V i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); Cut(i.uv); return 0; }
    half4 fragOuter(V i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); Cut(i.uv); half a = _Alpha * 0.8; return half4(half3(0.30, 0.17, 0.08) * a, a); }
    half4 fragInner(V i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); Cut(i.uv); return half4(_Color.rgb * _Alpha, _Alpha); }
    ENDHLSL
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Mask"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off ZWrite Off ZTest Always ColorMask 0   // 11-29：不做深度测试 —— 远处显示的是简化模型（LOD1/2），和这里的完整网格深度对不上，测深度会漏标一块块（用户截图里物件身上的金色斑块）
            Stencil { Ref 8 ReadMask 8 WriteMask 8 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex vertMask
            #pragma fragment fragMask
            #pragma multi_compile_instancing
            #pragma multi_compile _ _STEREO_INSTANCING_ON _STEREO_MULTIVIEW_ENABLED
            ENDHLSL
        }
        Pass
        {
            Name "Outer"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha, One OneMinusSrcAlpha
            Stencil { Ref 8 ReadMask 8 Comp NotEqual }
            HLSLPROGRAM
            #pragma vertex vertOuter
            #pragma fragment fragOuter
            #pragma multi_compile_instancing
            #pragma multi_compile _ _STEREO_INSTANCING_ON _STEREO_MULTIVIEW_ENABLED
            ENDHLSL
        }
        Pass
        {
            Name "Inner"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Off ZWrite Off ZTest LEqual
            Blend One OneMinusSrcAlpha, One OneMinusSrcAlpha
            Stencil { Ref 8 ReadMask 8 Comp NotEqual }
            HLSLPROGRAM
            #pragma vertex vertInner
            #pragma fragment fragInner
            #pragma multi_compile_instancing
            #pragma multi_compile _ _STEREO_INSTANCING_ON _STEREO_MULTIVIEW_ENABLED
            ENDHLSL
        }
    }
}
