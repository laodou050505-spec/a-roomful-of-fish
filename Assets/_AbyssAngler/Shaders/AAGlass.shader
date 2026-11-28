// 玻璃（饵瓶 / 铜钱罐）：透明、ZWrite 关。正面几乎全透，越到轮廓越实（菲涅尔）；主光一点高光 + 一条竖向环境反光带（像窗户映在瓶身上）。
// 瓶壁是有厚度的闭合壳：外壁、内壁两层都画，透过去的那一侧会再叠一层很淡的玻璃色，读起来就是“厚玻璃”。
Shader "AA/Glass"
{
    Properties
    {
        _Tint ("玻璃色", Color) = (0.84, 0.95, 0.94, 1)
        _Alpha ("正对时的不透明度", Range(0, 1)) = 0.06
        _Edge ("轮廓处的不透明度", Range(0, 1)) = 0.5
        _Spec ("高光", Range(0, 2)) = 0.9
        _Streak ("竖向反光带", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha   // 透明度单独混合：只往上叠，免得头显透视下后面的实物被“擦透”
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Tint; half _Alpha, _Edge, _Spec, _Streak;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                V o; UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.w = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n);
                return o;
            }
            half4 frag(V i) : SV_Target
            { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.n);
                float3 v = normalize(GetWorldSpaceViewDir(i.w));
                Light L = GetMainLight();
                half ndv = saturate(dot(n, v));
                half fres = pow(1 - ndv, 3);
                half spec = pow(saturate(dot(n, normalize(L.direction + v))), 140) * _Spec;
                // 竖向反光带：用视空间法线的横向分量，瓶子转到哪里都在同一侧
                float3 nv = mul((float3x3)UNITY_MATRIX_V, n);
                half band = smoothstep(0.42, 0.5, nv.x) * smoothstep(0.72, 0.62, nv.x) * _Streak;
                half3 c = _Tint.rgb * (SampleSH(n) * 0.6 + L.color * 0.45) + (spec + band) * L.color;
                half a = saturate(_Alpha + _Edge * fres + spec + band * 0.6);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
