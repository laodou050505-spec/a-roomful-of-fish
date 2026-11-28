// 水下空间（大圆柱内壁 + 底）：上青下深蓝，越深越暗；只在池口里画（stencil == 1）
Shader "AA/Underwater"
{
    Properties
    {
        _Top ("靠近水面", Color) = (0.13, 0.42, 0.46, 1)
        _Deep ("最深处", Color) = (0.03, 0.08, 0.16, 1)
        _Depth ("渐变深度（m）", Float) = 6
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("剔除", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Geometry-10" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Cull [_Cull] ZWrite On
            Stencil { Ref 1 Comp Equal }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AANoise.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _Top, _Deep; float _Depth, _Cull; CBUFFER_END
            float4 _PondC; float _AATime, _AANight;
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); float4 p = i.p; o.w = TransformObjectToWorld(p.xyz); o.cs = TransformWorldToHClip(o.w); return o; }
            half4 frag(V i) : SV_Target
            { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float k = saturate((_PondC.y - i.w.y) / _Depth);
                half3 c = lerp(_Top.rgb, _Deep.rgb, pow(k, 0.6));
                // 远处的一点点水流明暗（很淡）
                c *= 0.92 + 0.12 * fbmT(i.w.xz * 0.4 + i.w.y * 0.3 + _AATime * 0.02) * (1 - k);   // 11-28 性能：查表
                c *= lerp(1, 0.4, _AANight);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
