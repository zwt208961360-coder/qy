"""
原创战斗曲《天佛窟 · 诛魔》(暂名): 带佛号的激昂战斗音乐, 全部程序合成。
  - 佛号: Windows 中文语音(慧慧)逐字录"那摩阿弥陀佛"(chant_src/*.wav), 降调到男声音区并钉在音高上, 多层叠成僧众齐诵
  - 其余: 太鼓/堂鼓/镲/木鱼/梵钟/磬、低音弦乐固定音型、贝斯、唢呐式主旋律、"啊"音合唱垫, 旋律原创(D 小调五声为主)
用法: python -I tianfoku_original.py <chant_src目录> <输出wav>
"""
import sys, os, wave
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve

SR = 44100
BPM = 132.0
BEAT = 60.0 / BPM
BAR = 4 * BEAT
rng = np.random.default_rng(20261203)

CHANT_DIR, OUT = sys.argv[1], sys.argv[2]
TOTAL_BARS = 56
N = int((TOTAL_BARS * BAR + 6.0) * SR)

# ---------------------------------------------------------------- buses (stereo)
dry = np.zeros((N, 2)); wet = np.zeros((N, 2))      # wet -> reverb


def mf(m): return 440.0 * 2 ** ((m - 69) / 12.0)


def t_of(bar, beat=0.0): return bar * BAR + beat * BEAT


def put(sig, t, gain=1.0, pan=0.0, send=0.0):
    """mix mono sig at time t (s) into dry (+ wet send). pan -1..1"""
    i = int(t * SR)
    if i >= N or len(sig) == 0: return
    s = sig[: N - i] * gain
    l, r = np.cos((pan + 1) * np.pi / 4), np.sin((pan + 1) * np.pi / 4)
    dry[i:i + len(s), 0] += s * l; dry[i:i + len(s), 1] += s * r
    if send:
        wet[i:i + len(s), 0] += s * l * send; wet[i:i + len(s), 1] += s * r * send


def filt(x, kind, f, order=2):
    if kind == "bp": sos = butter(order, [f[0] / (SR / 2), f[1] / (SR / 2)], "band", output="sos")
    else: sos = butter(order, f / (SR / 2), kind, output="sos")
    return sosfilt(sos, x)


def tt(dur): return np.arange(int(dur * SR)) / SR


# ---------------------------------------------------------------- percussion
def taiko(big=True):
    t = tt(1.2 if big else .7)
    f = (42 if big else 70) + (75 if big else 90) * np.exp(-t * 28)
    body = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * (5 if big else 9))
    hit = filt(rng.standard_normal(len(t)), "lowpass", 900) * np.exp(-t * 60) * .9
    return np.tanh((body + hit) * 1.6) * .8


def tanggu():    # 堂鼓(高音鼓)
    t = tt(.4)
    f = 150 + 110 * np.exp(-t * 35)
    body = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 14)
    sn = filt(rng.standard_normal(len(t)), "bp", (900, 4000)) * np.exp(-t * 30) * .5
    return (body * .8 + sn) * .7


def cymbal(long=True):    # 大镲 / 小镲
    d = 2.6 if long else .22
    t = tt(d)
    n = filt(rng.standard_normal(len(t)), "highpass", 2500 if long else 5000)
    metal = sum(np.sin(2 * np.pi * f * t + rng.uniform(0, 6)) for f in (3120, 4370, 5230, 6810, 7940)) * .08
    env = np.exp(-t * (1.6 if long else 22)) * (1 - np.exp(-t * 400))
    return (n * .5 + metal) * env * (.55 if long else .3)


def muyu():     # 木鱼
    t = tt(.18)
    s = (np.sin(2 * np.pi * 820 * t) + .5 * np.sin(2 * np.pi * 1290 * t)) * np.exp(-t * 55)
    return s * .5


def bell(f0=mf(38)):    # 梵钟: 非谐泛音, 长衰减, 轻微拍频
    t = tt(9.0)
    parts = [(.5, 1., .25), (1, .8, .35), (1.183, .55, .5), (1.506, .45, .6), (2, .4, .8), (2.514, .3, 1.1),
             (2.662, .25, 1.3), (3.011, .2, 1.6), (4.166, .12, 2.2), (5.433, .07, 3.0)]
    s = np.zeros(len(t))
    for r, a, dec in parts:
        s += a * np.sin(2 * np.pi * f0 * r * t) * (1 + .3 * np.sin(2 * np.pi * (.7 + r * .3) * t)) * np.exp(-t * dec)
    s += filt(rng.standard_normal(len(t)), "bp", (300, 2500)) * np.exp(-t * 40) * .3
    return s * .35


def qing(f0=mf(86)):    # 磬
    t = tt(4.0)
    s = sum(a * np.sin(2 * np.pi * f0 * r * t) * np.exp(-t * d) for r, a, d in ((1, 1, 1.1), (2.76, .5, 1.8), (5.4, .25, 3)))
    return s * .18


# ---------------------------------------------------------------- tonal instruments
def saw_bl(freq_arr, nh_max=60):
    """band-limited saw from instantaneous frequency array"""
    ph = 2 * np.pi * np.cumsum(freq_arr) / SR
    fmax = max(freq_arr.max(), 1)
    nh = int(min(nh_max, (SR / 2.2) / fmax))
    return sum(np.sin(k * ph) / k for k in range(1, nh + 1)) * (2 / np.pi)


def adsr(n, a=.01, d=.1, s=.8, r=.1):
    e = np.ones(n) * s
    na, nd, nr = int(a * SR), int(d * SR), int(r * SR)
    na = min(na, n); e[:na] = np.linspace(0, 1, na)
    if na + nd < n: e[na:na + nd] = np.linspace(1, s, nd)
    if nr and nr < n: e[-nr:] *= np.linspace(1, 0, nr)
    return e


def strings_note(m, dur, bright=1400):
    t = tt(dur)
    f = mf(m)
    s = sum(saw_bl(np.full(len(t), f * (1 + d))) for d in (-.006, 0, .007)) / 3
    s = filt(s, "lowpass", bright)
    return s * adsr(len(t), .006, .08, .55, .05) * .32


def bass_note(m, dur):
    t = tt(dur)
    f = mf(m)
    s = np.sin(2 * np.pi * f * t) + .35 * filt(saw_bl(np.full(len(t), f)), "lowpass", 400)
    return s * adsr(len(t), .01, .2, .7, .12) * .45


def lead_phrase(notes, start_t, octave_shift=0):
    """唢呐式主旋律: 连续相位、滑音、延迟颤音、鼻音共振峰。notes=[(midi or None, beats)]"""
    total = sum(b for _, b in notes) * BEAT + .4
    n = int(total * SR)
    f = np.zeros(n); amp = np.zeros(n)
    i = 0; prev = None
    for m, b in notes:
        L = int(b * BEAT * SR)
        seg = slice(i, min(i + L, n))
        k = seg.stop - seg.start
        if m is None:
            f[seg] = f[i - 1] if i else 200; i += L; prev = None; continue
        tgt = mf(m + octave_shift)
        tl = np.arange(k) / SR
        glide = int(.045 * SR)
        fr = np.full(k, tgt)
        if prev is not None: fr[:glide] = np.linspace(prev, tgt, min(glide, k))[:k] if k >= glide else np.linspace(prev, tgt, k)
        vib = 1 + .011 * np.sin(2 * np.pi * 5.6 * tl) * np.clip((tl - .14) / .2, 0, 1)
        f[seg] = fr * vib
        e = np.ones(k); a = int(.018 * SR); e[:a] = np.linspace(.2 if prev else 0, 1, a) if k > a else 1
        rel = int(.05 * SR)
        if k > rel: e[-rel:] *= np.linspace(1, .55, rel)
        amp[seg] = e * (1 + .08 * np.sin(2 * np.pi * 5.6 * tl))
        prev = tgt; i += L
    if i < n: f[i:] = f[i - 1]; amp[i:] = amp[i - 1] * np.exp(-np.arange(n - i) / SR * 18)
    raw = saw_bl(f, 40) * .7 + .3 * np.sign(np.sin(2 * np.pi * np.cumsum(f) / SR)) * .5
    nasal = filt(raw, "bp", (900, 1700)) * 1.4 + filt(raw, "bp", (2400, 3400)) * .6 + filt(raw, "lowpass", 900) * .5
    return nasal * amp * .42, start_t


VOWEL_A = ((730, 1.0, 90), (1090, .55, 110), (2440, .35, 160))
VOWEL_O = ((500, 1.0, 80), (850, .6, 100), (2500, .25, 160))


def formant(x, vowel):
    return sum(g * filt(x, "bp", (max(40, f - bw), f + bw)) for f, g, bw in vowel)


def choir_chord(midis, dur, vowel=VOWEL_A):
    t = tt(dur)
    s = np.zeros(len(t))
    for m in midis:
        for d in (-.004, .003):
            fr = mf(m) * (1 + d) * (1 + .004 * np.sin(2 * np.pi * (4.8 + d * 300) * t))
            s += saw_bl(fr, 50)
    s = formant(s / (2 * len(midis)), vowel)
    return s * adsr(len(t), .5, .3, .85, .8) * .55


# ---------------------------------------------------------------- 佛号 (chant)
def read_wav(p):
    with wave.open(p) as w:
        x = np.frombuffer(w.readframes(w.getnframes()), np.int16).astype(float) / 32768
        if w.getnchannels() == 2: x = x.reshape(-1, 2).mean(1)
    return x


def trim(x, thr=.02):
    env = np.convolve(np.abs(x), np.ones(441) / 441, "same")
    idx = np.where(env > thr * env.max())[0]
    return x[max(0, idx[0] - 200): idx[-1] + 600] if len(idx) else x


def f0_of(x):
    # median pitch over voiced frames via autocorrelation (80-400 Hz)
    fr, hop = 2048, 512; est = []
    lo, hi = int(SR / 400), int(SR / 80)
    e_all = np.sqrt(np.mean(x ** 2))
    for s in range(0, len(x) - fr, hop):
        w = x[s:s + fr] * np.hanning(fr)
        if np.sqrt(np.mean(w ** 2)) < .5 * e_all: continue
        ac = np.correlate(w, w, "full")[fr - 1:]
        lag = lo + np.argmax(ac[lo:hi])
        if ac[lag] > .3 * ac[0]: est.append(SR / lag)
    return float(np.median(est)) if est else 220.0


SYL = {}
for k in ("na", "mo", "e", "mi", "tuo", "fo"):
    x = trim(read_wav(os.path.join(CHANT_DIR, k + ".wav")))
    SYL[k] = (x, f0_of(x))


def shifted(k, target_hz, cents=0.0):
    x, f0 = SYL[k]
    r = target_hz * 2 ** (cents / 1200) / f0          # <1 → lower & longer (tape style: formants drop too = deeper monk voice)
    pos = np.arange(0, len(x) - 1, r)
    return np.interp(pos, np.arange(len(x)), x)


def chant_syl(k, midi, dur, t, gain=1.0):
    """one syllable sung by a small group of monks: main voice + fifth below + octave above(soft), 3 copies each."""
    L = int((dur + .25) * SR)
    for interval, g in ((0, 1.0), (-5, .55), (12, .18)):
        for c, (cents, dt, pan) in enumerate(((0, 0, 0), (-9, .013, -.45), (8, .021, .45))):
            s = shifted(k, mf(midi + interval), cents)[:L]
            fade = int(.12 * SR)
            if len(s) > fade: s = s.copy(); s[-fade:] *= np.linspace(1, 0, fade)
            s = filt(s, "highpass", 70)
            put(s, t + dt, gain * g * (.9 if c == 0 else .55) * 1.3, pan, send=.55)


WORDS = ("na", "mo", "e", "mi", "tuo", "fo")


def chant(bar, pattern, pitches, gain=1.0, beat0=0.0):
    b = beat0
    for k, d, m in zip(WORDS, pattern, pitches):
        chant_syl(k, m, d * BEAT * .95, t_of(bar, b), gain); b += d


FAST = (.5, .5, .5, .5, 1, 1)           # 一小节念完
SLOW = (2, 2, 2, 2, 4, 4)               # 四小节念完
P_FAST = (50, 50, 53, 55, 53, 50)       # D3 D3 F3 G3 F3 D3
P_SLOW = (50, 50, 50, 53, 48, 50)

# ---------------------------------------------------------------- harmony
PROG = [50, 48, 46, 45]                 # Dm C Bb A (root midi, octave 3)
CHORD = {50: (50, 57, 62, 65), 48: (48, 55, 60, 64), 46: (46, 53, 58, 62), 45: (45, 52, 57, 61)}


def bar_root(bar): return PROG[bar % 4]


def ostinato(bar, bright=1400, gain=1.0):
    r = bar_root(bar)
    for i, iv in enumerate((0, 12, 7, 12, 0, 12, 7, 10)):
        put(strings_note(r + iv, BEAT * .48, bright), t_of(bar, i * .5), gain, -.2 + .4 * (i % 2), send=.12)


def bassline(bar, gain=1.0):
    r = bar_root(bar) - 12
    put(bass_note(r, BEAT * 1.9), t_of(bar, 0), gain); put(bass_note(r, BEAT * 1.4), t_of(bar, 2), gain)
    put(bass_note(r + 7, BEAT * .45), t_of(bar, 3.5), gain * .8)


def choir(bar, bars=1, vowel=VOWEL_A, gain=1.0, up=0):
    put(choir_chord([m + up for m in CHORD[bar_root(bar)]], bars * BAR + .3, vowel), t_of(bar), gain, 0, send=.6)


def drums_a(bar, fill=False):
    for b in (0, 1.5, 2.5): put(taiko(True), t_of(bar, b), 1.0, 0, .08)
    for b in (1, 3): put(tanggu(), t_of(bar, b), .9, .25, .1)
    for i in range(8):
        if i % 2: put(cymbal(False), t_of(bar, i * .5), .6, -.35)
    if fill:
        for i in range(4): put(tanggu(), t_of(bar, 3 + i * .25), .5 + .15 * i, -.2 + .13 * i, .1)


def drums_b(bar, fill=False):
    for b in (0, .75, 1.5, 2, 2.5, 3.25): put(taiko(b in (0, 2)), t_of(bar, b), 1.0 if b in (0, 2) else .75, 0, .08)
    for b in (1, 3): put(tanggu(), t_of(bar, b), 1.0, .25, .1)
    for i in range(8): put(cymbal(False), t_of(bar, i * .5), .45 if i % 2 == 0 else .7, -.35)
    if fill:
        for i in range(8): put(tanggu() if i % 2 else taiko(False), t_of(bar, 2 + i * .25), .6 + .05 * i, -.3 + .08 * i, .1)


# ---------------------------------------------------------------- melody (原创)
# (midi, beats); D4=62
PH1 = [(69, 1.5), (67, .5), (65, 1), (67, 1),
       (69, 1), (72, 1), (74, 2),
       (72, .5), (69, .5), (67, 1), (65, 1), (62, 1),
       (67, 1), (65, .5), (64, .5), (64, 2)]
PH2 = [(74, 1.5), (72, .5), (69, 1), (72, 1),
       (74, 1), (77, 1), (76, 1), (72, 1),
       (74, .5), (72, .5), (69, 1), (67, 1), (69, 1),
       (62, .5), (65, .5), (67, .5), (69, .5), (74, 2)]
PH3 = [(69, 1), (72, 1), (74, 1.5), (72, .5),
       (70, 1), (69, 1), (67, 2),
       (65, .5), (67, .5), (69, 1), (72, 1), (74, 1),
       (76, 1.5), (74, .5), (73, 2)]
PH4 = [(74, .5), (77, .5), (79, 1), (77, .5), (76, .5), (74, 1),
       (72, 1), (74, 1), (76, 2),
       (77, .5), (76, .5), (74, 1), (72, 1), (70, 1),
       (69, 1), (73, 1), (74, 2)]


def melody(bar, phrase, shift=0, gain=1.0, harmony=False):
    sig, t0 = lead_phrase(phrase, t_of(bar), shift)
    put(sig, t0, gain, .1, send=.22)
    if harmony:   # 下方四度和声, 稍弱
        sig2, _ = lead_phrase([(m - 5 if m else None, b) for m, b in phrase], t_of(bar), shift)
        put(sig2, t0 + .008, gain * .5, -.3, send=.25)


# ================================================================ arrangement
# Intro 0-3: 梵钟 + 木鱼 + 慢诵 + 低音持续
put(bell(), t_of(0), 1.0, 0, .5); put(bell(), t_of(2), .8, 0, .5)
for bar in range(4):
    for b in range(4): put(muyu(), t_of(bar, b), .8, .3, .15)
    put(choir_chord([38, 45, 50], BAR + .4, VOWEL_O), t_of(bar), .5, 0, .5)
chant(0, SLOW, P_SLOW, 1.0)

# A 4-11: 太鼓进入, 弦乐固定音型, 每两小节快诵一次
put(cymbal(True), t_of(4), 1.0, .3, .3)
for bar in range(4, 12):
    drums_a(bar, fill=(bar == 11)); ostinato(bar, 1100); bassline(bar)
    if bar % 2 == 0: chant(bar, FAST, P_FAST, 1.0)
    else: choir(bar, 1, VOWEL_A, .55)

# B 12-27: 唢呐主旋律, 佛号作应答
for bar in range(12, 28):
    drums_a(bar, fill=(bar in (19, 27))); ostinato(bar, 1500); bassline(bar)
    if bar % 4 == 3: chant(bar, FAST, P_FAST, .85)
for b0, ph in ((12, PH1), (16, PH2), (20, PH3), (24, PH4)):
    melody(b0, ph); put(cymbal(True), t_of(b0), .8, -.3, .3)
for bar in range(12, 28): choir(bar, 1, VOWEL_A, .35)

# Break 28-35: 鼓退, 钟 + 磬 + 合唱 + 慢诵(大混响), 末两小节堂鼓渐强
put(bell(), t_of(28), 1.0, 0, .6); put(bell(mf(33)), t_of(32), .9, 0, .6)
for bar in range(28, 36):
    choir(bar, 1, VOWEL_O, .7)
    for i in range(8): put(muyu(), t_of(bar, i * .5), .55 + .03 * (bar - 28), .3, .15)
    if bar in (29, 31, 33): put(qing(), t_of(bar, 2), 1.0, -.4, .6)
chant(28, SLOW, P_SLOW, 1.1); chant(32, SLOW, P_SLOW, 1.1)
for bar in (34, 35):
    for i in range(16): put(tanggu(), t_of(bar, i * .25), .3 + .6 * ((bar - 34) * 16 + i) / 32, -.2 + .4 * (i % 2), .1)

# Climax 36-51: 主旋律高八度 + 四度和声, 太鼓加倍, 佛号与合唱叠
for bar in range(36, 52):
    drums_b(bar, fill=(bar in (43, 51))); ostinato(bar, 2200, 1.1); bassline(bar, 1.1)
    choir(bar, 1, VOWEL_A, .5, up=12)
    if bar % 2 == 1: chant(bar, FAST, [p + 12 if i < 4 else p for i, p in enumerate(P_FAST)], 1.0)
for b0, ph in ((36, PH1), (40, PH2), (44, PH3), (48, PH4)):
    melody(b0, ph, 12, .8, harmony=True); put(cymbal(True), t_of(b0), 1.0, .3, .3)

# Outro 52-55: 齐奏重拍 + 钟 + "阿弥陀佛"
for bar, beats in ((52, (0, 1.5, 3)), (53, (0, 1.5, 3)), (54, (0, .5, 1, 2)), (55, (0,))):
    for b in beats: put(taiko(True), t_of(bar, b), 1.1, 0, .1); put(strings_note(bar_root(0) - 12, BEAT * .9, 900), t_of(bar, b), 1.2)
b = 0.0
for k, d, m in zip(("e", "mi", "tuo", "fo"), (1, 1, 2, 4), (50, 53, 48, 50)):
    chant_syl(k, m, d * BEAT, t_of(52, b), 1.1); b += d
put(bell(), t_of(55), 1.1, 0, .6); put(cymbal(True), t_of(55), 1.0, 0, .4)
choir(54, 2, VOWEL_O, .6)

# ================================================================ reverb + master
def reverb_ir(sec=2.8):
    t = tt(sec)
    ir = np.stack([rng.standard_normal(len(t)), rng.standard_normal(len(t))], 1) * np.exp(-t * 2.4)[:, None]
    ir[: int(.012 * SR)] = 0
    return filt(ir.T, "lowpass", 6000).T * .06


ir = reverb_ir()
rv = np.stack([fftconvolve(wet[:, c], ir[:, c])[:N] for c in range(2)], 1)
mix = dry + rv
mix = filt(mix.T, "highpass", 28).T
mix /= np.max(np.abs(mix)) + 1e-9
mix = np.tanh(mix * 1.4) / np.tanh(1.4)
end = int((TOTAL_BARS * BAR + 5.0) * SR)
mix = mix[:end]; mix[-int(2 * SR):] *= np.linspace(1, 0, int(2 * SR))[:, None]
os.makedirs(os.path.dirname(OUT), exist_ok=True)
with wave.open(OUT, "wb") as w:
    w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR)
    w.writeframes((np.clip(mix, -1, 1) * 32767 * .95).astype(np.int16).tobytes())
print("chant f0:", {k: round(v[1]) for k, v in SYL.items()})
print("wrote", OUT, f"{len(mix) / SR:.1f}s")
