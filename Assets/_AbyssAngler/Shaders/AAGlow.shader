// 柔光点（萤火虫 / 灯笼边的浮尘）：叠加混合，透明度跟着亮度走（《天底》教训：叠加材质输出 alpha = 1 会在头显透视上留黑块）。
// 贴图不用：按 UV 算一个柔圆（中心亮核 + 外晕）。颜色 / 强度走顶点色（粒子或 MeshRenderer 都行）。
Shader "AA/Glow"
{
    Properties { _BaseColor ("颜色", Color) = (0.8, 1, 0.5, 1) _Core ("亮核大小", Range(0.02, 0.5)) = 0.09 }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Off ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _BaseColor; half _Core; CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 c : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.cs = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; o.c = i.c; return o; }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float r = length(i.uv - 0.5) * 2;
                half k = saturate(1 - r); half glow = k * k * k * 0.9 + smoothstep(_Core + 0.05, _Core, r) * 1.6;
                half3 col = _BaseColor.rgb * i.c.rgb * glow * i.c.a;
                return half4(col, saturate(max(col.r, max(col.g, col.b))) * 0.6);   // 透明度跟亮度：透视上是亮光，不是黑块
            }
            ENDHLSL
        }
    }
}
