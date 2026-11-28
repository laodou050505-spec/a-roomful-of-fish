"""全部声音原创合成（numpy），输出到 Assets/_AbyssAngler/Resources/Audio/*.wav（44.1 kHz 单声道 / 音乐立体声）。无任何第三方素材。
音乐：箏（Karplus–Strong 拨弦）+ 尺八感的柔气声垫，都节音阶（D E♭ G A B♭），按时段四首，慢、留白多、可无缝循环。"""
import numpy as np, wave, pathlib
SR = 44100; OUT = pathlib.Path(__file__).resolve().parents[1] / 'Assets/_AbyssAngler/Resources/Audio'
rng = np.random.default_rng(7)


def save(name, x, peak=0.8):
    x = np.asarray(x, dtype=np.float64); m = np.abs(x).max()
    if m > 0: x = x / m * peak
    d = (x * 32767).astype('<i2')
    with wave.open(str(OUT / (name + '.wav')), 'wb') as w:
        w.setnchannels(1 if d.ndim == 1 else 2); w.setsampwidth(2); w.setframerate(SR); w.writeframes(d.tobytes())


def t(d): return np.arange(int(SR * d)) / SR
def env(n, a=0.005, curve=5.0):
    k = np.arange(n) / SR; e = np.minimum(1, k / a) * np.exp(-curve * k / (n / SR)); tail = min(n, int(0.01 * SR)); e[-tail:] *= np.linspace(1, 0, tail); return e
def tone(f, d, slide=1.0, a=0.005, curve=5, harm=(1,)):
    x = t(d); fr = f * slide ** (x / d); ph = 2 * np.pi * np.cumsum(fr) / SR; y = sum(h * np.sin(ph * (i + 1)) for i, h in enumerate(harm)); return y * env(len(x), a, curve)
def lp(x, f):
    a = np.exp(-2 * np.pi * f / SR); y = np.empty_like(x); s = 0.0
    for i in range(len(x)): s = (1 - a) * x[i] + a * s; y[i] = s
    return y
def hp(x, f): return x - lp(x, f)
def bp(x, lo, hi): return hp(lp(x, hi), lo)
def noise(d, lo, hi, curve=5, a=0.003): n = int(SR * d); return bp(rng.standard_normal(n), lo, hi) * env(n, a, curve)
def mix(*parts):
    n = max(int(o * SR) + len(p) for o, p in parts); y = np.zeros(n)
    for o, p in parts: i = int(o * SR); y[i:i + len(p)] += p
    return y
def pluck(f, d=3.0, bright=0.5, decay=0.996):
    """Karplus–Strong 拨弦：f 音高，bright 亮度（拨弦位置），decay 每周期衰减"""
    n = int(SR * d); p = int(SR / f); buf = rng.uniform(-1, 1, p); buf = lp(buf, 800 + 6000 * bright); y = np.empty(n)
    for i in range(n): y[i] = buf[i % p]; buf[i % p] = decay * 0.5 * (buf[i % p] + buf[(i + 1) % p])
    return y * np.exp(-np.arange(n) / SR * 0.9)
def reverb(x, wet=0.25, length=1.8):
    n = int(SR * length); ir = rng.standard_normal(n) * np.exp(-np.arange(n) / SR * 4.2); ir = lp(ir, 3500); ir /= np.abs(ir).sum() ** 0.5 * 12
    L = len(x) + n; F = np.fft.rfft(x, L) * np.fft.rfft(ir, L); w = np.fft.irfft(F, L); y = np.zeros(L); y[:len(x)] += x; return y + wet * w * 6


def plop(k=1): return mix((0, tone(420 * k, .14, .45, curve=4) * .6), (0, noise(.16, 500, 1400) * .9))
S = {}
S['plop'] = plop(); S['nibble'] = plop(1.6) * .7; S['cast'] = mix((0, noise(.05, 1500, 4000) * .4), (.03, plop(1.3)))
S['bite'] = mix((0, plop(.8)), (0, noise(.35, 300, 900)), (.02, tone(660, .2, harm=(1, .4)) * .35))
S['hook'] = mix((0, noise(.12, 1800, 5000)), (0, tone(196, .5, harm=(1, .5, .3)) * .4))
S['hook_legend'] = mix((0, noise(.15, 1200, 4000)), (0, reverb(tone(98, 1.8, a=.05, harm=(1, .6, .4, .2))) * .6))
S['reel'] = noise(.035, 2200, 4200, curve=8); S['warn'] = mix((0, tone(880, .18, harm=(1, .3))), (.13, tone(660, .2, harm=(1, .3)) * .8))
S['run'] = noise(.6, 250, 1000, curve=4, a=.05); S['breath'] = mix((0, tone(392, 1, a=.08)), (.12, tone(494, 1, a=.08)))
S['broke'] = mix((0, noise(.08, 3000, 9000)), (.02, tone(300, .5, .3) * .5)); S['miss'] = tone(330, .35, .7, harm=(1, .3)); S['retrieve'] = mix(*[(i * .08, noise(.03, 2000, 4000, 8) * .6) for i in range(10)])
S['splash'] = mix((0, noise(.7, 400, 2500, 3)), (.05, noise(1.4, 120, 700, 3) * .8), *[(.2 + .08 * i, plop(1 + .15 * i) * .25) for i in range(6)])
S['newfish'] = reverb(mix(*[(i * .09, pluck(f, 1.6, .7)) for i, f in enumerate((587, 698, 880, 1175))]), .2)
S['legend'] = reverb(mix(*[(i * .32, pluck(f, 3.2, .6)) for i, f in enumerate((147, 196, 220, 294, 392, 440))]), .35)
S['grab'] = tone(520, .08) * .7; S['basket'] = noise(.2, 200, 900); S['free'] = mix(*[(i * .09, pluck(f, 1.2, .5)) for i, f in enumerate((784, 932, 1175))])
def coin(): return mix((0, tone(2600 + rng.uniform(-200, 200), .25, harm=(1, .6, .5), curve=6)), (0, noise(.02, 4000, 9000)))
S['coin'] = coin(); S['sold'] = mix(*[(.06 + i * .07, coin() * .6) for i in range(5)], (0, tone(1320, .6, harm=(1, .3)) * .3))
S['order'] = reverb(mix(*[(i * .12, pluck(f, 1.8, .6)) for i, f in enumerate((440, 587, 698, 880))], *[(.4 + i * .06, coin() * .35) for i in range(6)]), .2)
S['reject'] = mix((0, noise(.18, 80, 300)), (.12, noise(.14, 80, 260) * .7)); S['bought'] = mix((0, tone(1320, .5, harm=(1, .3))), (.09, tone(1760, .6, harm=(1, .3)) * .7)); S['fail'] = mix((0, tone(240, .18, harm=(1, .5))), (.16, tone(200, .22, harm=(1, .5))))
S['page'] = noise(.28, 1800, 6000, 4, .02); S['button'] = mix((0, noise(.03, 600, 2000) * .6), (0, tone(740, .18, harm=(1, .3)) * .5)); S['bait'] = noise(.05, 700, 2400) * .7
S['tock'] = reverb(mix((0, tone(520, .16, .82, curve=7, harm=(1, .5, .25))), (0, noise(.05, 1200, 3200)), (.1, noise(.5, 400, 1100) * .12)), .3)
S['thunder'] = lp(noise(3.2, 30, 220, 2.2, .25), 180); S['bell'] = reverb(mix(*[(0, tone(f, 2.4, curve=4) * g) for f, g in ((1568, 1), (2637, .5), (3951, .25))]), .3)
S['day'] = reverb(mix(*[(i * .3, pluck(f, 2.6, .5)) for i, f in enumerate((294, 392, 440, 587))]), .3); S['dayend'] = reverb(mix(*[(i * .35, pluck(f, 2.6, .4)) for i, f in enumerate((587, 466, 440, 392))]), .3)
S['intro'] = reverb(mix((0, noise(3.2, 250, 1400, 1.2, .8) * .3), (2.6, pluck(294, 3, .5)), (3.0, pluck(440, 3, .5)), (3.5, pluck(587, 3.5, .5))), .3)
S['envelop'] = reverb(mix(*[(i * .35, tone(f, 2.8, a=.5, curve=3) * .6) for i, f in enumerate((587, 784, 880, 1175))]), .4)
S['all'] = reverb(mix(*[(i * .22, pluck(f, 4, .6)) for i, f in enumerate((147, 220, 294, 392, 440, 587, 784, 880))]), .4)
for k, v in S.items(): save(k, v, .7 if k not in ('reel',) else .35)


def loop(x, fade=0.5):
    n = int(SR * fade); y = x[:-n].copy(); k = np.linspace(0, 1, n); y[:n] = x[:n] * k ** .5 + x[-n:] * (1 - k) ** .5; return y
n = int(SR * 6.5); w = bp(rng.standard_normal(n), 150, 700); m = 1 + .35 * np.sin(2 * np.pi * np.arange(n) / SR / 3.0) * np.sin(2 * np.pi * np.arange(n) / SR / 2.0)
save('amb_water', loop(w * m + sum(np.pad(plop(1 + .3 * (i % 4)) * .5, (int(SR * (.4 + i * .55)), n))[:n] for i in range(10)) * .6), .5)
save('amb_rain', loop(hp(rng.standard_normal(int(SR * 6.5)), 1500)), .35); save('amb_night', loop(sum(np.sin(2 * np.pi * f * np.arange(n) / SR) * (np.sin(2 * np.pi * np.arange(n) / SR * r) > .6) for f, r in ((4200, 9), (4650, 7.5))) * (.5 + .5 * np.sin(2 * np.pi * np.arange(n) / SR / 3.2))), .12)

# 音乐：每个时段 32 小节左右，留白多
D = 146.83; SCALE = [0, 1, 5, 7, 8]   # 都节
def deg(i): o, k = divmod(i, 5); return D * 2 ** (o + SCALE[k] / 12)
def piece(seed, bpm, base, bright, density):
    r = np.random.default_rng(seed); beat = 60 / bpm; bars = 16; total = bars * 4 * beat; L = np.zeros(int(SR * (total + 5))); R = L.copy()
    cur = base
    for b in range(bars * 4):
        if r.random() > density and b % 4 != 0: continue
        cur = int(np.clip(cur + r.choice([-2, -1, -1, 0, 1, 1, 2]), base - 5, base + 6)); tt = b * beat + r.uniform(-.015, .015)
        p = pluck(deg(cur), 3.2, bright * r.uniform(.8, 1.1)) * r.uniform(.6, 1); pan = r.uniform(.3, .7); i = max(0, int(tt * SR)); L[i:i + len(p)] += p * (1 - pan); R[i:i + len(p)] += p * pan
        if r.random() < .25: q = pluck(deg(cur - 5), 3.0, .3) * .5; L[i:i + len(q)] += q * .5; R[i:i + len(q)] += q * .5
    pad = np.zeros_like(L); x = np.arange(len(L)) / SR
    for k in range(0, bars, 4):
        f = deg(base - 5 + [0, 3, 2, 0][(k // 4) % 4]); st = k * 4 * beat; en_ = st + 4 * 4 * beat; e = np.clip((x - st) / 3, 0, 1) * np.clip((en_ - x) / 3, 0, 1); pad += e * (np.sin(2 * np.pi * f * x + .6 * np.sin(2 * np.pi * 4.6 * x)) + .4 * np.sin(4 * np.pi * f * x)) * .05
    L = reverb(L + pad, .22)[:len(L)]; R = reverb(R + pad, .22)[:len(R)]
    n = int(SR * total); tail = min(len(L) - n, n); L[:tail] += L[n:n + tail]; R[:tail] += R[n:n + tail]   # 余韵折回开头，循环无缝
    return np.stack([L[:n], R[:n]], 1)
for nm, sd, bpm, base, br, de in (('mus_morning', 3, 66, 7, .5, .5), ('mus_noon', 5, 60, 6, .55, .45), ('mus_dusk', 8, 54, 5, .4, .42), ('mus_night', 13, 46, 4, .3, .34), ('mus_title', 21, 50, 6, .45, .4)):
    save(nm, piece(sd, bpm, base, br, de), .45)
print('done', len(list(OUT.glob('*.wav'))))

# 11-25 鱼离水扑腾的“啪嗒”：湿的拍打（短促宽频噪声，起音极快）+ 鱼身的闷响 + 一两滴水珠。单独的随机数，不影响上面已有声音的结果
_r = np.random.default_rng(1125)
def _slap(d=0.09): n = int(SR * d); return bp(_r.standard_normal(n), 700, 4200) * env(n, 0.0008, 9)
save('flop', mix((0, _slap()), (0, tone(150, .12, .7, a=.001, curve=7) * .7), (.012, _slap(.05) * .45), (.07, plop(2.3) * .18)), .7)

# 11-28 传说 / 满堂祭：单独的随机数，不影响上面已有声音
_q = np.random.default_rng(1128)
def _crack(d):   # 一下电火花：极短的高频噪声脉冲
    n = int(SR * d); return bp(_q.standard_normal(n), 2500, 9000) * env(n, 0.0004, 14)
# 雷鳗身边的噼啪：几下不规则的细小电火花 + 一点嗡声（音量小，不刺耳）
save('zap', mix(*[(o, _crack(_q.uniform(.012, .03)) * _q.uniform(.4, 1)) for o in np.sort(_q.uniform(0, .32, 7))], (0, tone(118, .38, 1.0, a=.01, curve=3, harm=(1, .3, .15)) * .12)), .45)
# 花火：远处一声软软的“噗”+ 散开的沙沙（不响亮、不吓人）
save('pop', mix((0, tone(170, .25, .6, a=.002, curve=6) * .6), (0, noise(.12, 300, 1200) * .5), (.05, noise(1.1, 3000, 8000, curve=4, a=.05) * .25)), .5)
# 满堂祭小调：箏的上行音阶 + 收尾和弦（都节，明亮一点），约 6 秒
_fest = [(i * .22, pluck(deg(5 + k), 2.6, .65) * (.9 if i < 8 else 1)) for i, k in enumerate([0, 1, 2, 3, 4, 5, 6, 7])] + [(1.9 + j * .03, pluck(deg(10 + k), 4.0, .6) * .8) for j, k in enumerate([0, 2, 3, 5])]
save('fest', reverb(mix(*_fest), .3), .55)
