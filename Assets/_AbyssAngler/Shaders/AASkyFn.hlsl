// 天空（天空球 AA/Sky 和真机天窗 AA/SkyWindow 共用）—— 11-27 日式治愈重画（参考概念图 04：柔和天色 + 平涂白云描金边 + 远山 + すやり霞）
//   天色：柔和的竖向渐变（原来是三档硬色带，大面积天窗里像一个大锅盖）
//   远山：地平线上两三层蓝灰山脊，越远越淡（墙化开以后平视能看到，像屏风画）
//   すやり霞：地平线附近几条横长的圆头云带
//   云：平涂的团云，亮面 / 暗底两色 + 奶白描边（黄昏描金）
//   夜：星点 + 有柔晕的月亮；雨：整体压成灰蓝的阴天；远雷：微亮
// d = 视线方向（单位向量），clock 0~4（0.5 晨 1.5 午 2.5 黄昏 3.3 夜）
// 11-28 性能：天空里的噪声和云团全部查表（fbmT / fbm3T / vnoiseT / aaPuffT），烘焙一条从约 24 ms 降下来
#ifndef AA_SKYFN
#define AA_SKYFN

// 各时段的 天顶 / 地平 / 远山 / 云亮面 颜色（0 晨 1 午 2 黄昏 3 夜）
half3 skyKey(int k, int which)
{
    // which: 0 天顶 1 地平 2 远山 3 云亮面
    half3 z[4] = { half3(0.52, 0.72, 0.93), half3(0.30, 0.56, 0.91), half3(0.50, 0.45, 0.72), half3(0.10, 0.13, 0.30) };   // 11-28：天顶更蓝（日式动画那种通透的夏空）
    half3 h[4] = { half3(0.99, 0.91, 0.84), half3(0.76, 0.89, 0.98), half3(0.99, 0.76, 0.60), half3(0.22, 0.24, 0.42) };
    half3 m[4] = { half3(0.62, 0.70, 0.84), half3(0.47, 0.63, 0.82), half3(0.58, 0.47, 0.64), half3(0.12, 0.15, 0.30) };
    half3 c[4] = { half3(1.00, 0.97, 0.94), half3(1.00, 1.00, 0.98), half3(1.00, 0.88, 0.80), half3(0.42, 0.46, 0.64) };
    return which == 0 ? z[k] : which == 1 ? h[k] : which == 2 ? m[k] : c[k];
}
half3 skyCol(float t, int which)
{
    float i = clamp(t - 0.5, 0, 3); int a = (int)floor(i); int b = min(a + 1, 3); float f = smoothstep(0, 1, frac(i)); if (i >= 3) { a = 3; b = 3; }
    return lerp(skyKey(a, which), skyKey(b, which), f);
}

// _AAFog / _AAStorm / _AAWet 声明在 AANoise.hlsl（天窗同时引用这里和 AAEnv，避免重复声明）

// ── 11-28 性能：天空拆成“烘焙 + 实时”两部分 ──
//   aaSkyBase：天色 / 霞带 / 远山 / 积云 / 雨天云层 / 雾 —— 只跟视线方向和慢变参数有关，AAGlobals 每帧烘一条进全景图（双缓冲，约 18 次 / 秒换一张）；
//              a 通道 = 星星 / 月亮“露出来多少”（后面每一层盖上去都乘掉一点）。
//   aaSkyLive：星点、月亮、远处雨丝、电光 —— 细小或变化快的，在天窗 / 天空罩上每像素实时算（都很便宜，而且只在夜里 / 雨天 / 打雷时算）。
//   aaSkyView：天窗和编辑器天空罩共用（视线往上抬 0.15 再取色，两边地平线高度一致）。
half4 aaSkyBase(float3 d, float clock, float wet, float fog, float storm, float time)
{
    float h = d.y, night = saturate((clock - 2.6) / 0.7), dusk = saturate(1 - abs(clock - 2.45) / 0.55);
    float az = atan2(d.x, d.z);
    float2 rg = normalize(d.xz + float2(1e-5, 0));   // 水平方向（圆上的点）：按方位角取噪声都用它 —— 绕一圈连续（直接用 az 在正后方 ±180° 处会跳一下，有一道竖缝）
    half3 zen = skyCol(clock, 0), hor = skyCol(clock, 1), mtn = skyCol(clock, 2), cloudLit = skyCol(clock, 3);
    half3 c = lerp(hor, zen, pow(saturate((h + 0.03) / 0.72), 0.62));   // 地平一窄条亮、往上很快变蓝
    float3 md = normalize(float3(-0.35, 0.75, 0.55)); float mdot = dot(d, md);
    c += half3(0.55, 0.58, 0.7) * pow(saturate((mdot - 0.985) / 0.015), 3) * 0.3 * night * (1 - wet);                    // 月晕（柔，烘进去）
    half V = 1;   // 星星 / 月亮露出来多少
    for (int b = 0; b < 2; b++)
    {
        float hb = 0.10 + 0.11 * b, len = vnoiseT(rg * (1.6 + b) + float2(4.1, b * 7.3));
        float th = 0.022 * smoothstep(0.42, 0.62, len);
        float band = smoothstep(th, th * 0.6, abs(h - hb - 0.01 * sin(az * 3 + b)));
        half3 bc = lerp(cloudLit * 0.97, lerp(cloudLit, half3(0.96, 0.84, 0.55), 0.5), dusk);
        float k = band * (1 - wet * 0.5) * 0.92; c = lerp(c, bc, k); V *= 1 - k;
    }
    for (int m = 0; m < 3; m++)
    {
        float fm = m / 2.0;
        float ridge = 0.06 + 0.07 * (1 - fm) + 0.11 * fbm3T(rg * (1.3 + m * 0.8) + float2(m * 5.1, m * 3.7)) * (1.1 - fm * 0.4);
        float hill = smoothstep(ridge + 0.002, ridge - 0.002, h);
        half3 mc = lerp(mtn, hor, 0.55 - 0.4 * (1 - fm)); mc = lerp(mc, mtn * 0.86, (1 - fm) * 0.35);
        mc = lerp(mc, mc * 0.92, smoothstep(ridge - 0.06, ridge, h));
        c = lerp(c, mc, hill); V *= 1 - hill;
    }
    // 云海（11-28）：地平线以下铺一片云海，远山的脚埋在里面（原来地平线以下就是远山的颜色一直延下去）
    {
        float2 sp = d.xz / max(0.05, -h + 0.07) * 0.32 + float2(time * 0.003, -time * 0.001);
        float sea = fbmT(sp * 0.7) + 0.18 * (aaPuffT2(sp * 1.9) - 0.5) + 0.08 * (aaPuffT2(sp * 4.7 + 1.7) - 0.5);
        float seaTop = -0.012 + 0.03 * aaPuffT2(rg * 5.0 + 1.3) + 0.012 * aaPuffT2(rg * 13.0 + 4.1);   // 云海顶上一团团鼓起来
        float cover = smoothstep(seaTop + 0.004, seaTop - 0.004, h);
        half3 seaLit = lerp(cloudLit, cloudLit * half3(1.0, 0.93, 0.9), dusk * 0.4), seaShade = lerp(seaLit, zen * 0.78 + half3(0.17, 0.17, 0.2), 0.6);
        half3 sc = lerp(seaShade, seaLit, smoothstep(0.42, 0.52, sea));
        sc = lerp(sc, lerp(seaShade, hor, 0.35), smoothstep(-0.05, -0.6, h) * 0.5);   // 越往下越远越淡
        c = lerp(c, sc, cover * (1 - night * 0.2)); V *= 1 - cover;
    }
    // 积云（11-28 重画）：fbm 定大轮廓 + 两层圆鼓的云团（aaPuff）把边缘鼓成一团团 → 动画里那种棉花糖似的积云，不是一摊白
    float2 cp = d.xz / max(0.16, d.y + 0.22) * 0.8 + float2(time * 0.006, time * 0.002);
    float body = fbmT(cp * 0.9) + wet * 0.16;
    float n = body + 0.16 * (aaPuffT2(cp * 2.4) - 0.5) + 0.07 * (aaPuffT2(cp * 6.1 + 3.7) - 0.5);
    float2 sd = float2(0.0, -0.11);   // 光从上面来：往下挪一点取样，挪出去的地方是背光的云底
    float n2 = fbmT((cp + sd) * 0.9) + 0.16 * (aaPuffT2((cp + sd) * 2.4) - 0.5) + 0.07 * (aaPuffT2((cp + sd) * 6.1 + 3.7) - 0.5) + wet * 0.16;
    float cov = 0.56 - wet * 0.1, cl = smoothstep(cov, cov + 0.01, n) * smoothstep(-0.02, 0.12, h);
    half3 lit = lerp(cloudLit, cloudLit * half3(1.0, 0.92, 0.9), dusk * 0.4);
    half3 shadeC = lerp(lit, zen * 0.82 + half3(0.16, 0.16, 0.18), 0.62);                   // 背光面：带天色的淡蓝灰（两档平涂）
    float shadeK = smoothstep(cov + 0.02, cov + 0.045, n2) * smoothstep(cov + 0.2, cov + 0.08, n);   // 云底 / 背光面范围大一点、分界利落一点
    half3 cc = lerp(lit, shadeC, shadeK);
    float rim = smoothstep(cov, cov + 0.006, n) * smoothstep(cov + 0.03, cov + 0.012, n);
    half3 rimC = lerp(half3(1.0, 1.0, 0.98), half3(0.98, 0.82, 0.5), dusk * 0.8);
    cc = lerp(cc, rimC, rim * 0.85 * (1 - night * 0.6));
    float kc = cl * (1 - night * 0.25); c = lerp(c, cc, kc); V *= 1 - kc;
    // 天气
    half3 rainTop = lerp(half3(0.47, 0.56, 0.69), half3(0.27, 0.29, 0.41), storm), rainLow = lerp(half3(0.73, 0.78, 0.85), half3(0.47, 0.47, 0.57), storm);
    half3 tint = lerp(half3(1, 1, 1), half3(1.08, 0.9, 0.92), dusk) * lerp(half3(1, 1, 1), half3(1.02, 0.98, 0.95), saturate(1 - abs(clock - 0.5) / 0.6) * 0.6);
    rainTop *= tint * lerp(1, 0.34, night); rainLow *= tint * lerp(1, 0.4, night);
    half3 over = lerp(rainLow, rainTop, smoothstep(-0.05, 0.6, h));
    // 雨云（11-28 第二版）：柔和的分层雨云（稍横长、边缘软、对比低），只在地平线以上；云底深一档、云缝亮一点（第一版圆鼓雨云像一块块污渍）
    float up = smoothstep(-0.02, 0.12, h);
    float2 sq = d.xz / max(0.12, abs(d.y) + 0.22) * 0.7 + float2(time * 0.008, 0.002 * time);
    float nb = fbmT(sq * float2(0.7, 1.6)) + 0.07 * (aaPuffT2(sq * 1.6) - 0.5);
    float2 sq2 = sq + float2(0, -0.08);
    float nb2 = fbmT(sq2 * float2(0.7, 1.6)) + 0.07 * (aaPuffT2(sq2 * 1.6) - 0.5);
    float lump = smoothstep(0.45, 0.53, nb) * up, under = smoothstep(0.5, 0.62, nb2) * lump;
    over = lerp(over * 1.05 + 0.012, over, lump);                                          // 云缝：亮一点
    over = lerp(over, over * lerp(0.88, 0.76, storm), under);                               // 云底：深一档
    float2 hq = d.xz / max(0.25, abs(d.y) + 0.35) * 0.45 + float2(3.1, time * 0.004);
    float heap = fbmT(hq) + 0.1 * (aaPuffT2(hq * 2.6) - 0.5);                                  // 雷雨：大团压下来的积雨云
    over = lerp(over, over * 0.66, storm * smoothstep(0.48, 0.56, heap) * smoothstep(0.0, 0.25, h));
    float wk = wet * lerp(0.75, 0.92, up);   // 地平线以下：灰色的云海隐约透出来
    c = lerp(c, over, wk); V *= 1 - wk;
    half3 mist = lerp(half3(0.9, 0.91, 0.9), half3(0.28, 0.31, 0.4), night);
    mist = lerp(mist, mist * half3(1.03, 0.95, 0.9), saturate(1 - abs(clock - 2.45) / 0.55) * 0.6);
    float band = fbmT(rg * 1.6 + float2(time * 0.004, h * 7.0));                                  // 雾带：横着一层层、慢慢飘
    mist = lerp(mist * 0.97, mist * 1.02 + 0.01, smoothstep(0.42, 0.6, band));
    mist = lerp(mist, lerp(zen, mist, 0.55), smoothstep(0.2, 0.9, h) * 0.5);                          // 天顶透出一点淡蓝
    float kf = fog * (0.86 - 0.5 * smoothstep(0.0, 0.85, h)); c = lerp(c, mist, kf); V *= 1 - kf;   // 雾里还能隐约看见云和远山的影子
    return half4(c, V);
}

half3 aaSkyLive(float3 d, half4 base, float clock, float wet, float flash, float time, float fog)
{
    half3 c = base.rgb; half V = base.a;
    float h = d.y, night = saturate((clock - 2.6) / 0.7), show = night * (1 - wet) * V;
    if (show > 0.002)
    {
        float3 md = normalize(float3(-0.35, 0.75, 0.55)); float mdot = dot(d, md);
        float mr = 0.0458 * (1 + 0.9 * _AAMoonK), mc = cos(mr), me = cos(mr * 1.06);   // 月亮视半径约 2.6°，月鲸出水时放大到约 5°
        c += half3(0.55, 0.6, 0.75) * pow(saturate((mdot - 0.95) / 0.05), 3) * 0.35 * _AAMoonK * show;   // 月晕跟着铺开
        c = lerp(c, lerp(half3(0.98, 0.96, 0.88), half3(1.0, 0.99, 0.95), _AAMoonK), smoothstep(me, mc, mdot) * show);                                   // 月亮（视直径约 5°，边缘要利落 → 实时）
        float2 sp = d.xz / max(0.15, d.y + 0.35) * 26; float2 gi = floor(sp); float r = lw_h21(gi); float2 off = float2(lw_h21(gi + 3.7), lw_h21(gi + 9.1)) * 0.6 + 0.2;
        float star = step(0.86, r) * smoothstep(0.09, 0.03, length(frac(sp) - off)) * (0.7 + 0.3 * sin(time * 0.8 + r * 40)) * step(0.08, h);
        c += star * show * half3(0.9, 0.92, 1);
    }
    float kf = fog * (0.92 - 0.55 * smoothstep(0.0, 0.85, h));
    if (wet > 0.01)   // 雨丝（11-28 重画）：浅色的斜细线一根根往下落，动画里的雨；每格约 1°，线宽约 0.1°（头显里约 2 像素，不闪）
    {
        float az = atan2(d.x, d.z);
        [unroll] for (int L = 0; L < 2; L++)
        {
            float sc2 = L == 0 ? 364.0 : 258.0;   // 绕一圈整数列（正后方不断开）
            float2 rp = float2((az * 0.15915494 + 0.5) * sc2 + h * 9.0, h * (L == 0 ? 7.0 : 5.0) + time * (L == 0 ? 2.6 : 1.9) + L * 0.37);
            float2 cell = floor(rp), f = frac(rp); float rnd = lw_h21(cell + L * 13.1);
            float on = step(0.7, rnd), x = abs(f.x - 0.5 - (lw_h21(cell + 7.7) - 0.5) * 0.6);
            float len = 0.35 + 0.4 * lw_h21(cell + 3.3), y0 = lw_h21(cell + 5.9) * (1 - len);
            float streak = on * (1 - smoothstep(0.05, 0.11, x)) * smoothstep(y0, y0 + 0.08, f.y) * smoothstep(y0 + len, y0 + len - 0.12, f.y);
            c = lerp(c, c * 1.15 + 0.07, streak * wet * (L == 0 ? 0.55 : 0.35) * (1 - kf) * smoothstep(-0.3, 0.05, h));
        }
    }
    if (flash > 0.001)   // 电光：只把云的亮面照白一点
    {
        float2 sq = d.xz / max(0.2, d.y + 0.3) * 0.9 + float2(time * 0.01, 0);
        c += flash * (0.06 + 0.16 * smoothstep(0.45, 0.6, fbmT(sq * float2(0.8, 2.4)))) * half3(0.85, 0.9, 1) * (0.5 + 0.5 * wet) * (1 - kf);
    }
    return c;
}

// 全景图布局：方位角 0~360° → u；仰角 −50°~90° → 1024 行，切成 4 条 × 256 行（每条上下各多烘 4 行，双线性取样不跨条）；
//   纹理数组 8 层：0~3 一份、4~7 另一份（双缓冲），_AASkyBase = 当前在用的那份的起始层。仰角 −12° 以下所有天空层都是同一种颜色，夹到 −12° 就行。
#define AASKY_EL0 (-0.87266)   // 11-28：−12° → −50°（离墙近时视线会往下看到 −40° 左右，原来最下面一行被竖着拉长）
#define AASKY_EL1 (1.5707963)
TEXTURE2D_ARRAY(_AASkyArr); SAMPLER(sampler_AASkyArr); float _AASkyBase;
float3 aaSkyBakeDir(float2 uv, float slice)
{
    float row = slice * 256.0 - 4.0 + uv.y * 264.0;
    float el = lerp(AASKY_EL0, AASKY_EL1, row / 1024.0), az = (uv.x - 0.5) * 6.2831853;
    return float3(cos(el) * sin(az), sin(el), cos(el) * cos(az));
}
half4 aaSkyLookup(float3 d)
{
    float u = atan2(d.x, d.z) * 0.15915494 + 0.5;
    float v = saturate((asin(clamp(d.y, -1, 1)) - AASKY_EL0) / (AASKY_EL1 - AASKY_EL0));
    float row = v * 1024.0, slice = min(3.0, floor(row / 256.0));
    return SAMPLE_TEXTURE2D_ARRAY_LOD(_AASkyArr, sampler_AASkyArr, float2(u, (row - slice * 256.0 + 4.0) / 264.0), _AASkyBase + slice, 0);
}
half3 aaSkyView(float3 viewDir, float clock, float wet, float flash)
{
    float3 d = normalize(normalize(viewDir) + float3(0, 0.15, 0));
    return aaSkyLive(d, aaSkyLookup(d), clock, wet, flash, _AATime, _AAFog);
}
// 旧接口（全程序计算，备用）
half3 aaSky(float3 d, float clock, float wet, float flash) { return aaSkyLive(d, aaSkyBase(d, clock, wet, _AAFog, _AAStorm, _AATime), clock, wet, flash, _AATime, _AAFog); }
#endif
