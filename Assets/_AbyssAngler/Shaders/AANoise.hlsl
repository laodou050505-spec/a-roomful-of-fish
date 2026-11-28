// 共用噪声
#ifndef LW_NOISE
#define LW_NOISE
float lw_h21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float vnoise(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(lw_h21(i), lw_h21(i + float2(1, 0)), f.x), lerp(lw_h21(i + float2(0, 1)), lw_h21(i + float2(1, 1)), f.x), f.y);
}
float fbm(float2 p) { float s = 0, a = 0.5; for (int k = 0; k < 5; k++) { s += a * vnoise(p); p = p * 2.03 + 7.1; a *= 0.5; } return s; }
// 查表版（11-28 性能）：一次采样 = 一次 5 层 fbm。噪声图 aa_noise.png（AANoiseTex 生成，AAGlobals 设成全局 _AANoise）可无缝平铺。
//   R = 5 层 fbm（4 格 / 整张 → 坐标 ×0.25）  G = 3 层 fbm（0~1）  B = 单层值噪声（32 格 / 整张）  A = 另一套 5 层 fbm
//   只用第 0 级（不算导数，便宜；噪声频率低，不会闪）。值域和分布与程序版一致，阈值不用改。
float _AAFog, _AAStorm, _AAWet, _AAMoonK;   // _AAMoonK：月鲸出水时月亮变大变亮（0~1）   // 天气（0~1，SkyView 慢慢过渡）：天空和边缘的云都用
TEXTURE2D(_AANoise); SAMPLER(sampler_AANoise); TEXTURE2D(_AAPuff); SAMPLER(sampler_AAPuff);
float4 noiseT4(float2 p) { return SAMPLE_TEXTURE2D_LOD(_AANoise, sampler_AANoise, p * 0.25, 0); }
float fbmT(float2 p) { return noiseT4(p).r; }
float fbmT_b(float2 p) { return noiseT4(p).a; }
float fbm3T(float2 p) { return noiseT4(p).g; }
// 圆鼓云团查表（aa_puff.png：每边 16 格、可平铺，同 aaPuff 一格一个圆顶）—— 11-28 性能：aaPuff 每次 9 格循环，天空烘焙里一个像素要算十几次
float aaPuffT(float2 p) { return SAMPLE_TEXTURE2D_LOD(_AAPuff, sampler_AAPuff, p * (1.0 / 16.0), 0).r; }
float aaPuffT2(float2 p) { return SAMPLE_TEXTURE2D_LOD(_AAPuff, sampler_AAPuff, p * (1.0 / 16.0), 0).g; }
float vnoiseT(float2 p) { return SAMPLE_TEXTURE2D_LOD(_AANoise, sampler_AANoise, p * (1.0 / 32.0), 0).b; }
// 一团团圆鼓的云：抖动格点上各一个圆顶（半径随机），取最高的 → 0~1（圆心 1、圆外 0）。圆和圆之间是尖的凹口，像动画里积云的轮廓。
float aaPuff(float2 p)
{
    float2 i = floor(p), f = frac(p); float best = 0;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 g = float2(x, y), c = i + g;
        float2 o = float2(lw_h21(c), lw_h21(c + 17.3)) * 0.8 + 0.1;
        float r = 0.55 + 0.4 * lw_h21(c + 41.7);
        float dd = length(g + o - f) / r;
        best = max(best, sqrt(saturate(1 - dd * dd)));
    }
    return best;
}

#endif
