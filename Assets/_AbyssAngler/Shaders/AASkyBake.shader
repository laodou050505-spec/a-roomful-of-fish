// 天空全景图烘焙（11-28 性能）：AAGlobals 每帧画一条（全屏三角形画进纹理数组的一层），不经过相机 —— 非相机渲染，不需要双目（头显自查按“非相机渲染”跳过双目检查）。
//   参数（_B*）在一轮四条开始时冻结，四条同一时刻 → 换上去时没有接缝。
Shader "Hidden/AA/SkyBake"
{
    SubShader
    {
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AANoise.hlsl"
            float _AATime;
            float _SkySlice, _BClock, _BWet, _BFog, _BStorm, _BTime;
            #include "AASkyFn.hlsl"
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(uint id : SV_VertexID) { V o; o.cs = GetFullScreenTriangleVertexPosition(id); o.uv = GetFullScreenTriangleTexCoord(id); return o; }
            half4 frag(V i) : SV_Target { return aaSkyBase(aaSkyBakeDir(i.uv, _SkySlice), _BClock, _BWet, _BFog, _BStorm, _BTime); }
            ENDHLSL
        }
    }
}
