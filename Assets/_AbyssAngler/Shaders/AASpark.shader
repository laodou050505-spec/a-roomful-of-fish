// 交互提示的小星星（11-28）：金色四芒星、中心发白。用预乘半透明（不是叠加）—— 叠在奶白的猫、浅色木头上也看得清；
// 透明度单独混合（Blend One OneMinusSrcAlpha, One OneMinusSrcAlpha），透视画面上不会擦透实物。形状按 UV 画柔圆，光芒由细长四边形拼出来（同 AA/Glow）。
Shader "AA/Spark"
{
    Properties { _Gold ("金", Color) = (0.97, 0.72, 0.22, 1) _Core ("白芯", Color) = (1, 0.98, 0.9, 1) }
    SubShader
    {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual Blend One OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _Gold, _Core; CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 c : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.cs = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; o.c = i.c; return o; }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float r = length(i.uv - 0.5) * 2;
                half cov = saturate((1 - r) * 1.6) * i.c.a;                 // 边缘柔、中间实
                half3 col = lerp(_Gold.rgb, _Core.rgb, smoothstep(0.35, 0.85, 1 - r));
                return half4(col * cov, cov);
            }
            ENDHLSL
        }
    }
}
