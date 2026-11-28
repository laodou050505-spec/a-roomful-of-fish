// 鱼（空中 / 手里 / 出水展示）：哑光水粉为底（美术标准：概念图 05），在这之上只加鱼该有的几样东西，都画成“笔触”而不是写实光泽：
//   · 明暗两档平涂，暗部偏暖紫；鳍（顶点色 R = 薄度）背光时透出亮色，边缘更透
//   · 珠光：侧身顺着身长一条很淡的偏色带，随视角移动（银鳞鱼明显、底栖鱼几乎没有：_Pearl）
//   · 湿（_Wet 1→0）：刚出水背上有几笔硬边高光 + 整体略深，十几秒慢慢干成哑光
//   · 自发光花纹（_GlowCol × 贴图里和 _GlowKey 相近的颜色）：发光的鱼夜里亮，白天几乎看不出
// 摆尾、水面裁剪和 AA/Toon 一致。贴图是图集：上半正图、下半去鳍补全图（Tools/p2_fish_project.py）。
Shader "AA/Fish"
{
    Properties
    {
        _FinHinge ("鲸胸鳍根（x 横向 y 高度）", Vector) = (0, 0, 0, 0)
        _BaseMap ("颜色贴图", 2D) = "white" {}
        _BaseColor ("颜色", Color) = (1, 1, 1, 1)
        _ShadowTint ("暗面色", Color) = (0.66, 0.58, 0.66, 1)
        _ShadowEdge ("明暗交界", Range(0, 1)) = 0.42
        _ShadowSoft ("交界软硬", Range(0.001, 0.3)) = 0.13
        _Fin ("鳍透光", Range(0, 1)) = 0.5
        _Pearl ("珠光", Range(0, 1)) = 0.35
        _PearlA ("珠光色 A", Color) = (0.75, 0.95, 0.95, 1)
        _PearlB ("珠光色 B", Color) = (0.98, 0.8, 0.85, 1)
        _Wet ("湿", Range(0, 1)) = 0
        [HDR] _GlowCol ("发光色", Color) = (0, 0, 0, 0)
        _GlowKey ("发光花纹的底色（贴图里和它相近的地方发光）", Color) = (1, 1, 1, 1)
        _GlowTol ("发光容差", Range(0.02, 0.6)) = 0.2
        _SwimAmp ("摆幅", Float) = 0.09
        _SwimFreq ("频率", Float) = 5
        _SwimLen ("身长（物体空间）", Float) = 1
        _SwimPhase ("相位", Float) = 0
        _SwimDir ("鱼头方向", Float) = -1
        _SwimCenter ("身体中心", Float) = 0
        _SwimAxis ("身长轴（0 = x 摆 z；1 = z 摆 x；2 = 蝠鲼：翼尖上下扇）", Float) = 0
        _SwimSpan ("翼展（蝠鲼）", Float) = 1
        _FlopBend ("扑腾：脊柱弯曲", Float) = 0
        _FlopTail ("扑腾：尾巴拍打", Float) = 0
        _FlopHop ("扑腾：弹起（身长）", Float) = 0
        _FlopPivot ("扑腾：弯曲支点（0 头 1 尾）", Float) = 0.38
        _FlopPlane ("扑腾：弯曲平面（弧度，0 左右 / π/2 上下）", Float) = 0
        _ClipY ("水面裁剪高度", Float) = 0
        _ClipDir ("水面裁剪", Float) = 0
        _Emission ("（兼容）", Color) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "AANoise.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor, _ShadowTint, _PearlA, _PearlB, _GlowCol, _GlowKey, _Emission; half _ShadowEdge, _ShadowSoft, _Fin, _Pearl, _Wet, _GlowTol;
            float _SwimAmp, _SwimFreq, _SwimLen, _SwimPhase, _SwimDir, _SwimCenter, _SwimAxis, _SwimSpan, _ClipY, _ClipDir, _FlopBend, _FlopTail, _FlopHop, _FlopPivot, _FlopPlane;
            float4 _FinHinge;
            CBUFFER_END
            float _AATime, _AANight;
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; float3 n : TEXCOORD2; float3 os : TEXCOORD3; half4 c : COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            #include "AASwim.hlsl"
            V vert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i); V o; UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = aaSwimEx(i.pos.xyz, i.c.r, i.c.g); o.w = TransformObjectToWorld(p); o.cs = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.os = i.pos.xyz; o.c = i.c; return o;
            }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_ClipDir != 0 && (i.w.y - _ClipY) * _ClipDir < 0) discard;
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor; half3 base = tex.rgb * lerp(1, 0.88, _Wet);
                float3 n = normalize(i.n), v = normalize(GetWorldSpaceViewDir(i.w)); half fin = i.c.r * _Fin;
                Light L = GetMainLight(); half h = dot(n, L.direction) * 0.5 + 0.5; half lit = smoothstep(_ShadowEdge - _ShadowSoft, _ShadowEdge + _ShadowSoft, h);
                // 鳍：背面来的光透过来
                half back = saturate(dot(-n, L.direction)); lit = max(lit, fin * smoothstep(0.1, 0.5, back) * 0.9); lit = lerp(lit, max(lit, 0.8), fin * 0.8);
                half3 li = lerp(_ShadowTint.rgb, 1, lit) * L.color * 0.8 + SampleSH(n) * 0.3; li *= 1 + 0.08 * fin;
                #if defined(_ADDITIONAL_LIGHTS)
                    uint cnt = GetAdditionalLightsCount(); InputData inputData = (InputData)0; inputData.positionWS = i.w; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                    LIGHT_LOOP_BEGIN(cnt)
                        Light al = GetAdditionalLight(lightIndex, i.w); half ah = max(saturate(dot(n, al.direction) * 0.5 + 0.5), fin * 0.8);
                        li += al.color * min(al.distanceAttenuation * 0.5, 1.0) * smoothstep(0.35, 0.55, ah);
                    LIGHT_LOOP_END
                #endif
                // 最亮不超过贴图本色的 1.12 倍：水粉是“颜色本身”，不是被灯打亮（浅色鱼不发白）
                li /= max(1, max(li.r, max(li.g, li.b)) / 1.12); half3 c = base * li;
                float ndv = saturate(dot(n, v)); float len = max(_SwimLen, 1e-4);
                // 11-27 用户：鱼不要反光 —— 珠光（掠射角偏色）和湿身高光都去掉，只留贴图本色 + 两档明暗（日式动画的平涂）
                // 发光花纹
                half key = 1 - smoothstep(_GlowTol * 0.6, _GlowTol, distance(tex.rgb, _GlowKey.rgb)); c += _GlowCol.rgb * key * lerp(0.12, 1.0, _AANight) + _Emission.rgb;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
