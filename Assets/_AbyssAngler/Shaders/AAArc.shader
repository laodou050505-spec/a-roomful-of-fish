// 电弧（11-28 雷鳗身边噼啪的细电光）：LineRenderer 用。横截面中间亮、两边软；叠加混合、透明度跟亮度走（透视上是亮光不是黑块）。颜色走顶点色。
Shader "AA/Arc"
{
    Properties { _BaseColor ("颜色", Color) = (0.75, 0.9, 1, 1) }
    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Off ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _BaseColor; CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; half4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half4 c : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.cs = TransformObjectToHClip(i.p.xyz); o.uv = i.uv; o.c = i.c; return o; }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float x = abs(i.uv.y - 0.5) * 2;                         // 横截面：0 中心 → 1 边缘
                half core = saturate(1 - x * 2.2), halo = saturate(1 - x); halo *= halo;
                half3 col = (_BaseColor.rgb * halo * 0.8 + half3(1, 1, 1) * core * 1.1) * i.c.rgb * i.c.a;
                return half4(col, saturate(max(col.r, max(col.g, col.b))) * 0.6);
            }
            ENDHLSL
        }
    }
}
