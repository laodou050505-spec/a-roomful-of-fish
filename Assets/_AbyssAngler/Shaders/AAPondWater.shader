// 池水水面（见 AAPond.shader 顶部说明）。全局参数由 PondView 每帧写：_PondC(xz 池心, y 水面高, w 半径)、_Rip[8](x,z,开始时间,强度)、_AimPos(x,z,强度)
Shader "AA/PondWater"
{
    Properties
    {
        _C0 ("最外圈（亮碧绿）", Color) = (0.49, 0.91, 0.80, 1)
        _C1 ("浅水", Color) = (0.22, 0.78, 0.65, 1)
        _C2 ("中层", Color) = (0.18, 0.63, 0.60, 1)
        _C3 ("深层", Color) = (0.12, 0.49, 0.51, 1)
        _C4 ("深渊外", Color) = (0.14, 0.43, 0.6, 1)
        _C5 ("池心", Color) = (0.11, 0.3, 0.52, 1)
        _Edges ("分层位置（离池心比例：x 深渊 y 深层 z 中层 w 浅水）", Vector) = (0.2, 0.38, 0.58, 0.8)
        _Wobble ("色块边界扭曲", Float) = 0.17
        _Alpha ("不透明度（外圈, 池心）", Vector) = (1, 1, 0, 0)
        _Patch ("（已不用）", Vector) = (4.2, 0.7, 0.5, 0.03)
        _Emerald ("交叠的碧绿色块", Color) = (0.28, 0.8, 0.52, 1)
        _Night ("夜（0~1）", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-50" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha ZWrite Off Cull Back
            Stencil { Ref 1 Comp Equal }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "AANoise.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _C0, _C1, _C2, _C3, _C4, _C5, _Emerald; float4 _Edges, _Alpha, _Patch; float _Wobble, _Night;
            CBUFFER_END
            float4 _PondC; float4 _Rip[8]; float4 _AimPos; float4 _AALegendTint; float _AATime, _AANight;
            struct V { float4 cs : SV_POSITION; float3 w : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            struct A { float4 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); float4 p = i.p; o.w = TransformObjectToWorld(p.xyz); o.cs = TransformWorldToHClip(o.w); return o; }

            // 平涂分层：每层一个纯色，交界只留很窄的过渡（水粉色块感）
            half3 bands(float r)
            {
                half3 c = _C5;
                c = lerp(c, _C4, smoothstep(_Edges.x - 0.006, _Edges.x + 0.006, r));
                c = lerp(c, _C3, smoothstep(_Edges.y - 0.006, _Edges.y + 0.006, r));
                c = lerp(c, _C2, smoothstep(_Edges.z - 0.006, _Edges.z + 0.006, r));
                c = lerp(c, _C1, smoothstep(_Edges.w - 0.006, _Edges.w + 0.006, r));
                return c;
            }

            half4 frag(V i) : SV_Target
            { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.w.xz;
                float R = _PondC.w;
                // 深处的中心偏离池心一点（慢慢游移），越往里偏得越多 → 色块不是同心圆
                float2 off = (float2(fbmT(float2(3.1, _AATime * 0.01)), fbmT_b(float2(7.7, _AATime * 0.012))) - 0.5) * R * 0.6;   // 11-28 性能：噪声全部查表（AANoise.hlsl *T）
                float r0 = length(p - _PondC.xz) / R;
                float2 d = p - (_PondC.xz + off * saturate(1.2 - r0));
                float r = length(d) / R;
                float t = _AATime; float night = max(_Night, _AANight);
                // 色块边界：两层噪声扭曲半径（慢慢流动）→ 不规则的一圈圈色块
                float wob = (fbmT(p * 1.3 + float2(t * 0.02, -t * 0.015)) - 0.5) * _Wobble * 2.2 + (fbmT_b(p * 4.0 - t * 0.03) - 0.5) * _Wobble * 0.5;
                float rr = r + wob;
                half3 col = bands(rr);
                // 大块的半透明叠色（浅一号的色块，像水粉叠涂）
                float layer = step(0.55, fbmT(p * 1.6 + 11.0 + t * 0.01));
                col = lerp(col, lerp(col, _C0, 0.35), layer * smoothstep(0.35, 0.6, rr));
                // 碧绿色块：和青蓝交叠（概念图里绿 / 蓝两种色块穿插）
                float em = step(0.57, fbmT_b(p * 1.1 - 5.0 + t * 0.008));
                col = lerp(col, lerp(col, _Emerald.rgb, 0.55), em * smoothstep(0.3, 0.55, rr));
                // 11-27 用户：水里的方块是什么 → 方块光斑删掉。改成岸边（池口形状和 MeshKit.EdgeR 一致）：
                //   浅水往岸边渐亮、半透明（看得到水下的池壁）+ 一条断续的白浪线慢慢拍岸又退回 + 退下去时留一道淡淡的湿痕
                float2 dc = p - _PondC.xz; float ang = atan2(dc.y, dc.x);
                float re = length(dc) / (R * (1 + 0.035 * sin(ang * 3 + 0.7) + 0.02 * sin(ang * 7 + 1.9)));   // 1 = 池口边（石头底下）
                float shoreN = (fbmT(float2(ang * 2.5465, 5.1)) - 0.5) * 0.05;   // 绕一圈 = 整 4 个周期（噪声图可平铺）→ ±180° 处没有接缝（原来有一道）
                float shallow = smoothstep(0.74, 0.97, re + shoreN);
                col = lerp(col, lerp(_C1, _C0, 0.65), shallow * 0.75);
                float wave = 0.5 + 0.5 * sin(t * 0.55 + fbmT_b(float2(ang * 1.9099, 2.3)) * 9.0);                                   // 拍岸：每段岸各自的节拍
                float lapR = 0.988 - 0.03 * wave + shoreN * 0.35;   // 11-28：岸边盖了卵石滩，浪线贴着滩面拍上去、退回来（不再是离岸几厘米的一道圆圈）
                float seg = smoothstep(0.38, 0.72, vnoiseT(float2(ang * 5.093 + t * 0.03, 3.7 + wave * 0.6)));              // 浪线断断续续：一段一段长短不一
                float fw = 0.0015 + 0.0075 * seg;                                                                            // 中间粗、两头收细
                float foam = (1 - smoothstep(fw * 0.4, fw, abs(re - lapR))) * step(0.02, seg);
                float seg2 = smoothstep(0.45, 0.75, vnoiseT(float2(ang * 5.093 - t * 0.02, 19.2)));
                foam = max(foam, (1 - smoothstep(0.001, 0.004 * seg2 + 0.001, abs(re - lapR + 0.028 * (1 - wave) + 0.012))) * seg2 * 0.45);   // 后面跟一条更淡更细的
                float wet = (1 - smoothstep(0.0, 0.028, re - lapR)) * step(lapR, re) * (1 - wave) * 0.5;                      // 浪退下去后的一道湿痕
                col = lerp(col, half3(0.95, 1.0, 0.98), saturate(foam * 0.9 + wet * 0.35) * (1 - night * 0.55));
                float on = foam * 0.5;
                // 涟漪：一圈圈断续的细弧线（白），越往外越淡
                float ring = 0;
                [unroll] for (int k = 0; k < 8; k++)
                {
                    float4 rp = _Rip[k]; float age = t - rp.z;
                    if (age < 0 || age > 2.6 || rp.w <= 0) continue;
                    float2 dv = p - rp.xy; float dd = length(dv);
                    float ang = atan2(dv.y, dv.x);
                    [unroll] for (int j = 0; j < 3; j++)
                    {
                        float front = age * 0.14 + j * 0.04;
                        float w = 0.005 + 0.002 * j;
                        float arc = step(0.35, vnoise(float2(ang * 3.0 + j * 5.0 + rp.z * 7.0, 0.5)));   // 断续：只画一段段弧
                        ring += rp.w * arc * (1 - smoothstep(w * 0.5, w, abs(dd - front))) * (1 - age / 2.6) * (1 - j * 0.25);
                    }
                }
                col = lerp(col, half3(0.92, 1.0, 1.0), saturate(ring));
                // 拿着饵时的落点圈
                if (_AimPos.z > 0) { float da = length(p - _AimPos.xy); col = lerp(col, half3(1.0, 0.92, 0.65), _AimPos.z * (1 - smoothstep(0.003, 0.007, abs(da - 0.045)))); }
                col = lerp(col, _AALegendTint.rgb, _AALegendTint.a * (1 - smoothstep(0.1, 0.9, rr)) * (0.75 + 0.25 * sin(t * 2.2)));   // 11-28：传说咬钩时池水从深处泛起它的颜色
                col *= lerp(1, 0.42, night);
                float a = lerp(_Alpha.y, _Alpha.x, smoothstep(0.1, 0.9, rr));
                a = lerp(a, 0.72, shallow * 0.8);   // 岸边浅水透一点，看得到下面的池壁
                a = saturate(a + ring * 0.3 + on * 0.1);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
