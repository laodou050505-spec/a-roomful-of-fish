// 绘本感卡通光照（屋台、猫掌柜、石头、鱼共用；美术标准见 Docs/美术风格.md）
//   明暗只分两档平涂色块（亮面 / 暗面），暗部偏暖紫，交界很窄 —— 水粉色块的感觉，不做写实软阴影
//   主光 + 附加点光（纸灯笼、石灯笼的暖光能照到附近的物件）+ 环境光；轻微边缘光让轮廓在透视画面上站得住
//   _SWIM：鱼的摆尾（物体空间沿 x 轴，_SwimDir 指向鱼头；顶点沿 z 横摆，越靠尾巴越大）
//   _Stencil 比较方式：水下的鱼设为 Equal（只画在池口里）；_UNDER：水下雾（越深越蓝越淡）
Shader "AA/Toon"
{
    Properties
    {
        _BaseMap ("颜色贴图", 2D) = "white" {}
        _BaseColor ("颜色", Color) = (1, 1, 1, 1)
        _ShadowTint ("暗面色（乘在颜色上）", Color) = (0.62, 0.52, 0.62, 1)
        _ShadowEdge ("明暗交界（半兰伯特）", Range(0, 1)) = 0.48
        _ShadowSoft ("交界软硬", Range(0.001, 0.3)) = 0.04
        _Rim ("边缘光", Range(0, 1)) = 0.12
        [HDR] _Emission ("自发光", Color) = (0, 0, 0, 0)
        _EmissionMap ("自发光遮罩", 2D) = "white" {}
        _EmisRim ("自发光边缘变暗（纸灯笼：中间亮边缘暗）", Range(0, 1)) = 0
        _LampEmis ("自发光跟灯走（0 一直亮 / 1 按 _AALamp）", Range(0, 1)) = 0
        _ClipY ("水面裁剪高度", Float) = 0
        _ClipDir ("水面裁剪：1 只画上面 / -1 只画下面 / 0 不裁", Float) = 0
        [Toggle(_SWIM)] _Swim ("摆尾", Float) = 0
        _SwimAmp ("摆幅", Float) = 0.12
        _SwimFreq ("频率", Float) = 6
        _SwimLen ("身长（物体空间）", Float) = 1
        _SwimPhase ("相位", Float) = 0
        _SwimDir ("鱼头方向（+1 / -1，沿 x）", Float) = 1
        _SwimCenter ("身体中心 x", Float) = 0
        [Toggle(_UNDER)] _Under ("水下雾", Float) = 0
        [Toggle(_VCOL)] _VCol ("顶点色 + 风摆（池边草 / 芦苇：顶点色 rgb 乘颜色，a = 摆动权重）", Float) = 0
        _Wind ("风摆幅度（米）", Float) = 0.025
        [Toggle(_INK)] _Ink ("印墨（图鉴翻页纸：第二套 UV 乘墨迹图，u≥2 是背面）", Float) = 0
        _InkMap ("墨迹·正面", 2D) = "white" {}
        _InkBack ("墨迹·背面", 2D) = "white" {}
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil 比较", Float) = 8
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("剔除", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            Stencil { Ref 1 Comp [_StencilComp] }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _SWIM
            #pragma shader_feature_local _UNDER
            #pragma shader_feature_local _INK
            #pragma shader_feature_local _VCOL
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap); TEXTURE2D(_InkMap); TEXTURE2D(_InkBack); SAMPLER(sampler_InkMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor, _ShadowTint, _Emission; half _ShadowEdge, _ShadowSoft, _Rim, _EmisRim, _LampEmis; float _ClipY, _ClipDir;
            float _SwimAmp, _SwimFreq, _SwimLen, _SwimPhase, _SwimDir, _SwimCenter, _StencilComp, _Cull, _Wind;
            CBUFFER_END
            float4 _PondC; float _AATime, _AANight, _AALamp; half4 _AAFogTop, _AAFogDeep; float _AAVis;
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; half4 vc : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; float3 n : TEXCOORD2; float2 uv2 : TEXCOORD3; half4 vc : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 p = i.pos.xyz;
                #if defined(_SWIM)
                    float px = (p.x - _SwimCenter) * _SwimDir;                      // 沿鱼头方向的坐标
                    float tail = saturate((_SwimLen * 0.5 - px) / _SwimLen);        // 0 头 → 1 尾
                    float w = sin(_AATime * _SwimFreq + _SwimPhase - px / _SwimLen * 6.0);
                    p.z += _SwimAmp * _SwimLen * w * pow(tail, 1.7);
                #endif
                V o; UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.w = TransformObjectToWorld(p);
                o.vc = 1;
                #if defined(_VCOL)
                    o.vc = i.vc;
                    // 风：两股慢风叠一起，按世界位置错开相位（一片草不会齐步走）；摆动量 = a²（根不动、梢摆得最多）
                    float wa = i.vc.a * i.vc.a, ph = dot(o.w.xz, float2(1.7, 1.3));
                    float2 gust = float2(sin(_AATime * 1.1 + ph) + 0.5 * sin(_AATime * 2.3 + ph * 1.9), 0.6 * sin(_AATime * 0.8 + ph * 0.7 + 1.3));
                    o.w.xz += gust * wa * _Wind; o.w.y -= dot(gust, gust) * wa * _Wind * 0.15;
                #endif
                o.cs = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(i.n); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.uv2 = i.uv2;
                return o;
            }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_ClipDir != 0 && (i.w.y - _ClipY) * _ClipDir < 0) discard;
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor; base.rgb *= i.vc.rgb;
                #if defined(_INK)
                    if (i.uv2.x < 1.5) base.rgb *= SAMPLE_TEXTURE2D(_InkMap, sampler_InkMap, i.uv2).rgb;
                    else base.rgb *= SAMPLE_TEXTURE2D(_InkBack, sampler_InkMap, i.uv2 - float2(2, 0)).rgb;
                #endif
                float3 n = normalize(i.n) * (front ? 1 : -1);
                Light L = GetMainLight();
                half h = dot(n, L.direction) * 0.5 + 0.5;
                half lit = smoothstep(_ShadowEdge - _ShadowSoft, _ShadowEdge + _ShadowSoft, h);
                half3 c = base.rgb * lerp(_ShadowTint.rgb, 1, lit) * L.color;
                c += base.rgb * SampleSH(n) * 0.45;
                // 附加点光（灯笼）：也分两档，暖光照到的地方一块亮
                #if defined(_ADDITIONAL_LIGHTS)
                    uint cnt = GetAdditionalLightsCount();
                    InputData inputData = (InputData)0; inputData.positionWS = i.w; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                    LIGHT_LOOP_BEGIN(cnt)
                        Light al = GetAdditionalLight(lightIndex, i.w);
                        half ah = saturate(dot(n, al.direction) * 0.5 + 0.5);
                        c += base.rgb * al.color * min(al.distanceAttenuation * 0.5, 1.0) * smoothstep(0.35, 0.55, ah);   // 11-27：点光衰减封顶（原来离灯笼几十厘米就亮好几倍，柱子发光、柜台一片橙）
                    LIGHT_LOOP_END
                #endif
                float3 vdir = normalize(GetWorldSpaceViewDir(i.w));
                c += base.rgb * _Rim * pow(1 - saturate(dot(n, vdir)), 3);
                c = min(c, base.rgb * 1.3);   // 受光最亮不超过本色 1.3 倍（防过曝；自发光在下面另加，不受限）
                half ndv = saturate(dot(n, vdir));
                c += _Emission.rgb * lerp(1, _AALamp, _LampEmis) * SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).r * lerp(1, pow(ndv, 1.5), _EmisRim);
                #if defined(_UNDER)
                    float dk = max(0, _PondC.y - i.w.y);
                    float k = 1 - exp(-dk * 0.42 / max(0.2, _AAVis));
                    half3 fogc = lerp(_AAFogTop.rgb, _AAFogDeep.rgb, saturate(dk / 6));
                    c = lerp(c, fogc, saturate(k) * 0.97);
                #endif
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
