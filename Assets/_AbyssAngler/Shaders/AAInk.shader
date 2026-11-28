// 印泥（朱印、盖在纸 / 木牌上的印）：真印原件图集（Resources/UI/seals.png，alpha = 印泥浓淡）半透明叠在纸面上
//   明暗和 AA/Paper 一样（印泥是纸面的一部分，跟纸一起亮暗）；只画正面，不写深度（紧贴纸面 0.3 mm，排在纸后面画）
Shader "AA/Ink"
{
    Properties
    {
        _BaseMap ("印章图集", 2D) = "white" {}
        _BaseColor ("颜色", Color) = (1, 1, 1, 1)
        _ShadowTint ("暗面色", Color) = (0.84, 0.78, 0.8, 1)
        _BackTint ("背面色", Color) = (0.86, 0.82, 0.78, 1)
        _Cutoff ("裁切", Range(0, 1)) = 0.02
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha   // 透明度单独混合：只往上叠，免得头显透视下后面的实物被“擦透”
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; half4 _BaseColor, _ShadowTint, _BackTint; half _Cutoff;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; float3 n : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                V o; UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.w = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv;
                return o;
            }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                clip(base.a - _Cutoff);
                float3 n = normalize(i.n) * (front ? 1 : -1);
                Light L = GetMainLight();
                half lit = smoothstep(0.42, 0.5, dot(n, L.direction) * 0.5 + 0.5);
                half3 c = base.rgb * lerp(_ShadowTint.rgb, 1, lit) * L.color + base.rgb * SampleSH(n) * 0.45;
                #if defined(_ADDITIONAL_LIGHTS)
                    uint cnt = GetAdditionalLightsCount();
                    InputData inputData = (InputData)0; inputData.positionWS = i.w; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                    LIGHT_LOOP_BEGIN(cnt)
                        Light al = GetAdditionalLight(lightIndex, i.w);
                        c += base.rgb * al.color * al.distanceAttenuation * smoothstep(0.35, 0.55, saturate(dot(n, al.direction) * 0.5 + 0.5));
                    LIGHT_LOOP_END
                #endif
                if (!front) c *= _BackTint.rgb;
                return half4(min(c, base.rgb * 1.12), base.a * 0.92);   // 印泥略透一点纸纹
            }
            ENDHLSL
        }
    }
}
