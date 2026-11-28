// 电脑上的“透视画面替身”（墙 / 天花板 / 地板）：贴图 × 颜色 × 顶点色明暗（不受虚拟灯光影响，和真机透视一致）。
// _Ceiling=1 的天花板 / _Ceiling=0 的墙：按全局 _AAEnv 化开（见 AASky.shader 顶部），化开的地方 discard 露出天空。
Shader "AA/RoomStandIn"
{
    Properties
    {
        _BaseMap ("贴图", 2D) = "white" {}
        _BaseColor ("颜色", Color) = (1, 1, 1, 1)
        _Ceiling ("天花板(1) / 墙(0) / 不化开(-1)", Float) = -1
        _RoomH ("房高", Float) = 2.6
    }
    SubShader
    {
        Tags { "Queue" = "Geometry-50" "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AANoise.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial) float4 _BaseMap_ST; half4 _BaseColor; float _Ceiling, _RoomH; CBUFFER_END
            float _AAEnv, _AATime, _AANight; float4 _PondC;
            #include "AAEnv.hlsl"
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 vc : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; half4 vc : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.w = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.w); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.vc = i.vc; return o; }
            half4 frag(V i) : SV_Target
            { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_Ceiling > -0.5 && _AAEnv > 0.002)   // 和真机天窗同一个化开顺序和云边（AAEnv.hlsl）
                {
                    float eS; float e = aaEnvE(i.w, _Ceiling, _RoomH, _PondC.xz, _AATime, _AAEnv, eS);
                    if (e > 0) { half4 rim = aaEnvRim(e, eS, i.w, _Ceiling, _RoomH, _AATime, _AANight); if (rim.a < 0.5) discard; return half4(rim.rgb, 1); }
                }
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor * i.vc;
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }
    }
}
