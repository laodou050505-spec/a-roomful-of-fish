// 摆尾（AA/Fish、AA/FishShadow 共用）：整条鱼的行波 —— 不是只有尾巴甩，从鳃盖后开始有 S 形，越往尾越大、有相位延迟；
// 头部反向微摆（游起来有平衡感）；薄片（鳍，顶点色 R = 薄度）跟着水的扰动颤一下。蝠鲼（_SwimAxis 2）翼尖上下扇 + 尾巴轻摆。
// 参数：_SwimAmp 摆幅系数（相对身长）、_SwimFreq 每秒周期数、_SwimPhase 累加相位（FishActor 每帧加 dt×freq，所以改频率不会跳）、
//       _SwimAxis 0 = 身长沿 x 摆 z；1 = 身长沿 z 摆 x；2 = 蝠鲼、_SwimSpan 翼展
#ifndef AA_SWIM
#define AA_SWIM
// 11-26 修正：材质里 _SwimCenter = 网格中心、_SwimDir = 指向鱼头（AAArt 按包围盒填）。原来直接拿 (z − 中心) × 方向 当“离头的距离”，
//   结果后半身和尾巴的系数被截成 0、摆的反而是头（用户：尾巴不动、转弯僵）。现在统一用“从鱼头往尾巴量”的距离：0 头 → 1 尾。
float aaFromHead(float along, float len) { return 0.5 * len - (along - _SwimCenter) * _SwimDir; }
float aaAlong(float fromHead, float len) { return _SwimCenter + (0.5 * len - fromHead) * _SwimDir; }
// 扑腾（离水的鱼活蹦乱跳）：脊柱真的弯 —— 鱼身沿一段圆弧卷过去（身长不变，头尾一起卷成 C 形，不是把顶点横着推），
//   支点 _FlopPivot（0 头 → 1 尾；平时 0.38 ≈ 重心，捏着尾巴时 0.92，甩的是头）；_FlopBend ±1 ≈ 尾端卷 70°；
//   _FlopTail 尾巴快速拍打（越靠尾越大，鳍片多颤一点）；_FlopHop 整条往上弹（单位 = 身长）。参数由 FishActor 的扑腾状态机每帧给。
float3 aaFlop(float3 p, float thin)
{
    float len = max(_SwimLen, 1e-4);
    float along = (_SwimAxis < 0.5) ? p.x : p.z; float lat0 = (_SwimAxis < 0.5) ? p.z : p.x;
    // 弯曲平面绕脊柱转 _FlopPlane（0 = 左右甩；π/2 = 上下拱背）：侧身对着人时要偏竖直，从侧面才看得出在扑腾
    float ca = cos(_FlopPlane), sa = sin(_FlopPlane); float lat = lat0 * ca + p.y * sa, perp = -lat0 * sa + p.y * ca;
    float px = aaFromHead(along, len); float t0 = saturate(px / len);
    float k = _FlopBend * 2.2 / len; float pv = _FlopPivot * len; float s = px - pv;
    if (abs(k) > 1e-4)
    {
        float th = k * s; float sn = sin(th), cs = cos(th);
        float pxn = pv + sn / k - lat * sn; lat = (1 - cs) / k + lat * cs; px = pxn;
    }
    float tip = pow(saturate(abs(t0 - _FlopPivot) / max(1 - _FlopPivot, _FlopPivot)), 2.2);   // 离支点越远甩得越大
    lat += _FlopTail * len * (0.16 * tip + thin * 0.05);
    along = aaAlong(px, len);
    float latW = lat * ca - perp * sa; p.y = lat * sa + perp * ca;
    if (_SwimAxis < 0.5) { p.x = along; p.z = latW; } else { p.z = along; p.x = latW; }
    p.y += _FlopHop * len;
    return p;
}

// 11-28 用户：鳐这种鱼游法要和普通鱼不一样、鲸的两片胸鳍要会动 → 按体型分开游法：
//   _SwimAxis 0 / 1 普通鱼（左右摆尾）；2 鳐（慢慢扇翼）；3 鲸（尾巴上下拍 + 胸鳍划水，胸鳍 = 顶点色 G，鳍根 _FinHinge.xy）；4 鳗（从头到尾整条 S 形）
// _FinHinge（x = 鳍根离中线的横向距离，y = 鳍根高度，物体空间，FishActor 按网格算好给）声明在各着色器的 UnityPerMaterial 里（SRP Batcher）
float3 aaSwimEx(float3 p, float thin, float fin)
{
    if (abs(_SwimAxis - 2) > 0.5) p = aaFlop(p, thin);
    else { p.y += _FlopHop * max(_SwimLen, 1e-4); }
    float body = (_SwimAxis < 0.5) ? p.x : p.z; float len = max(_SwimLen, 1e-4); float px = aaFromHead(body, len);
    float t = saturate(px / len); float ph = _AATime * _SwimFreq + _SwimPhase;
    if (abs(_SwimAxis - 2) < 0.5)   // 只有鳐（11-28 修：原来写成 > 1.5，把鲸（3）和鳗（4）也拦进了扇翼分支，它们的游法一直没生效）
    {
        // 蝠鲼：翼尖上下扇（波从身体传到翼尖），尾巴左右轻摆
        // 11-28：扇得慢、幅度大（原来和普通鱼摆尾一样快，看起来像在抖）—— 一秒不到一下，波从翼根传到翼尖
        float w = saturate(abs(p.x) / max(_SwimSpan * 0.5, 1e-4)); float flap = sin(ph * 0.3 - w * 1.9 - t * 1.6);
        p.y += (_SwimAmp * 3.6 + abs(_FlopTail) * 0.5) * _SwimSpan * flap * w * w;   // 离水时翼扇得更猛
        p.x += _SwimAmp * 0.45 * len * sin(ph * 0.3 - t * 4.0) * pow(saturate(t * 1.8 - 0.8), 2);
        p.x += thin * _SwimAmp * 0.12 * len * sin(ph * 1.7 - w * 6);       // 翼缘颤动
        return p;
    }
    if (_SwimAxis > 3.5)
    {
        // 鳗（11-28 用户：雷鳗很长，游起来要像蛇，别像一条绷直的死鱼）：整条身子一道完整的 S 形行波从头传到尾 ——
        //   一条身子上约 0.9 个波长；头也跟着摆（前半身的摆幅约是尾巴的一半），摆幅比普通鱼大一倍；波往后传得慢、身子像在水里“爬”
        float eg = 0.5 + 0.5 * t; float ew = sin(ph * 0.6 - t * 5.7) * eg;
        p.x += _SwimAmp * len * 1.6 * ew + thin * _SwimAmp * len * 0.08 * sin(ph * 2.0 - t * 12.0);
        p.y += _SwimAmp * len * 0.02 * sin(ph * 0.4 - t * 3.0);
        return p;
    }
    if (_SwimAxis > 2.5)
    {
        // 鲸：尾巴上下拍（尾鳍是平的），慢；身体前半几乎不动
        float wg = pow(t, 2.4); p.y += _SwimAmp * len * 1.3 * sin(ph * 0.5 - t * 3.0) * wg;
        // 胸鳍划水：绕鳍根（沿身长方向的轴）慢慢张开 / 收回，同时往前后划一点；左右对称
        if (fin > 0.001)
        {
            float side = p.x >= 0 ? 1 : -1; float a = (0.32 * sin(ph * 0.5 + 0.9) + 0.08) * fin * side;
            float2 h = float2(side * _FinHinge.x, _FinHinge.y); float2 d = p.xy - h; float ca = cos(a), sa = sin(a);
            p.xy = h + float2(d.x * ca - d.y * sa, d.x * sa + d.y * ca);
            p.z += _SwimAmp * len * 0.5 * sin(ph * 0.5 - 0.6) * fin;
        }
        return p;
    }
    float grow = pow(t, 1.85);                                    // 头 0 → 尾 1
    float wave = sin(ph - t * 5.4) * grow + 0.22 * sin(ph * 1.0 - t * 2.1) * (1 - t) * (1 - t);   // 主行波 + 头部反向微摆
    float amp = _SwimAmp * len * wave;
    amp += thin * _SwimAmp * len * 0.10 * sin(ph * 2.3 - t * 9.0);   // 鳍片颤动（薄的地方）
    if (_SwimAxis < 0.5) p.z += amp; else p.x += amp;
    p.y += _SwimAmp * len * 0.03 * sin(ph * 0.5 - t * 3.0) * grow;   // 起伏
    return p;
}
float3 aaSwim(float3 p, float thin) { return aaSwimEx(p, thin, 0); }
#endif
