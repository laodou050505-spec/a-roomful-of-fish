// 水下鱼影（概念图 02：鱼影是“画在水面上的深色剪影”，越深越淡越蓝）
// 画在水面之后（Transparent 队列），只在池口里（stencil == 1）；平涂单色 + 按深度变淡；会发光的鱼留几个亮点（_Glow）。
// 和 AA/Toon 一样的摆尾（物体空间：_SwimDir 指向鱼头的轴向符号，_SwimCenter 身体中心，_SwimLen 身长）。
Shader "AA/FishShadow"
{
    Properties
    {
        _FinHinge ("鲸胸鳍根（x 横向 y 高度）", Vector) = (0, 0, 0, 0)
        _Shadow ("影子颜色", Color) = (0.08, 0.22, 0.33, 1)
        _Alpha ("最浅处不透明度", Range(0, 1)) = 0.55
        _Fade ("每米变淡", Float) = 0.45
        [HDR] _Glow ("发光色（深层会发光的鱼）", Color) = (0, 0, 0, 0)
        _SwimAmp ("摆幅", Float) = 0.12
        _SwimFreq ("频率", Float) = 5
        _SwimLen ("身长（物体空间）", Float) = 1
        _SwimDir ("鱼头方向（+1 / -1，沿 x）", Float) = 1
        _SwimCenter ("身体中心 x", Float) = 0
        _SwimPhase ("相位", Float) = 0
        _SwimAxis ("身长轴", Float) = 0
        _SwimSpan ("翼展", Float) = 1
        _FlopBend ("扑腾：脊柱弯曲", Float) = 0
        _FlopTail ("扑腾：尾巴拍打", Float) = 0
        _FlopHop ("扑腾：弹起（身长）", Float) = 0
        _FlopPivot ("扑腾：弯曲支点（0 头 1 尾）", Float) = 0.38
        _FlopPlane ("扑腾：弯曲平面（弧度，0 左右 / π/2 上下）", Float) = 0
        _ClipY ("水面裁剪高度", Float) = 0
        _ClipDir ("水面裁剪", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-40" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha ZWrite Off ZTest Always Cull Off
            Stencil { Ref 1 Comp Equal Pass IncrSat }   // IncrSat：同一像素只画一次（鱼自己的重叠部分不会叠深）
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Shadow, _Glow; half _Alpha, _Fade; float _SwimAmp, _SwimFreq, _SwimLen, _SwimDir, _SwimCenter, _SwimPhase, _SwimAxis, _SwimSpan, _ClipY, _ClipDir, _FlopBend, _FlopTail, _FlopHop, _FlopPivot, _FlopPlane;
            float4 _FinHinge;
            CBUFFER_END
            float4 _PondC; float _AATime, _AANight;
            #include "AASwim.hlsl"
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            struct A { float4 pos : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V vert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i); float4 pos = i.pos; float3 n = i.n;
                float3 p = aaSwim(pos.xyz, 0);
                V o; UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.w = TransformObjectToWorld(p); o.cs = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(n); return o;
            }
            half4 frag(V i) : SV_Target
            { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); if (_ClipDir != 0 && (i.w.y - _ClipY) * _ClipDir < 0) discard;
                float d = max(0, _PondC.y - i.w.y);
                half a = _Alpha * exp(-d * _Fade);
                half3 c = lerp(_Shadow.rgb, half3(0.05, 0.1, 0.22), saturate(d / 3));
                // 会发光的鱼：剪影里透出暖光（深处更显眼）
                c += _Glow.rgb * (0.5 + 0.5 * saturate(d / 2));
                a = max(a, length(_Glow.rgb) > 0 ? 0.35 : 0);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
