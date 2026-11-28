// 查破面用：正面 = 贴图 × 简单明暗；背面 = 纯红。破洞 / 漏面 / 法线反了都会露出红色。
// 两遍画：红色背面往后偏一点深度，正面盖在上面 → 双面件（正反两层面重合）显示正面，只有游戏里真会透空的地方露红。
Shader "AA/Inspect"
{
    Properties { _BaseMap ("贴图", 2D) = "white" {} _BaseColor ("颜色", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST, _BaseColor; CBUFFER_END
        struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V { float4 cs : SV_POSITION; float3 n : TEXCOORD0; float2 uv : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
        V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.cs = TransformObjectToHClip(i.pos.xyz); o.n = TransformObjectToWorldNormal(i.n); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); return o; }
        ENDHLSL
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front Offset 2, 2
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment fragBack
            half4 fragBack(V i) : SV_Target { return half4(1, 0.05, 0.05, 1); }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            half4 frag(V i) : SV_Target
            { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float l = 0.45 + 0.55 * saturate(dot(normalize(i.n), normalize(float3(0.4, 0.8, 0.5))));
                return half4(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb * l, 1);
            }
            ENDHLSL
        }
    }
}
