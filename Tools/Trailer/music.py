"""Planet Harvest trailer score: pure code synthesis (numpy/scipy). No samples, no AI audio model.

    music.py OUT.wav [--cues cues.json] [--bits 16|24] [--balance]

48 kHz stereo, 120 BPM (beat 0.5 s, bar 2 s), D minor -> D major on the logo.

Retiming: every section starts its own bar grid on its cue and is filled with whole bars. What is left over
becomes a short last bar (or is merged into it), fills and risers are laid backwards from the next cue, and hits
sit exactly on their cue. cues.json holds only what changes, in seconds, e.g.
    {"race": 43.0, "automation": 48.0, "machine_cuts": [32, 35, 38.5, 41]}
Hits inside a section (CHILDREN) move along with their section unless they are given themselves.

Signal flow: instruments -> buses -> ducking (kick and impacts) -> reverbs/delay -> glue compression -> EQ ->
soft clip -> true peak limiter -> loudness target.
"""
import argparse, json, wave
from functools import lru_cache
import numpy as np
from scipy.ndimage import minimum_filter1d, uniform_filter1d
from scipy.signal import butter, sosfilt, fftconvolve, resample_poly, lfilter

# --------------------------------------------------------------------------------------------------- cue table
CUES = {
    "space": 0.0, "dive": 7.0, "friends": 11.0, "drop": 15.0, "dynamite": 21.5, "singularity": 24.0,
    "implosion": 27.0, "machines": 29.0, "machine_cuts": [32.0, 35.0, 38.0, 40.0], "race": 42.0,
    "automation": 47.0, "discover": 58.0, "timelapse": 65.0, "cannon": 74.0, "blast": 80.5, "finale": 84.0,
    "finale_hit": 86.0, "logo": 88.0, "end": 95.0,
    "hush": 0.5,                       # seconds of near-silence before "implosion" and before "blast"
}
SECTIONS = ["space", "dive", "friends", "drop", "singularity", "machines", "race", "automation", "discover",
            "timelapse", "cannon", "blast", "finale", "logo"]
CHILDREN = {"dynamite": "drop", "implosion": "singularity", "machine_cuts": "machines", "finale_hit": "finale"}

# Level of each section on its way into the buses. This is the dynamic arc of the piece.
SECTION_GAIN = {"space": .62, "dive": .80, "friends": .72, "drop": .92, "singularity": .90, "machines": .90,
                "race": 1.02, "automation": .96, "discover": .58, "timelapse": .84, "cannon": .74,
                "blast": 1.30, "finale": 1.16, "logo": 1.10}
SFX_SECTIONS = ("drop", "machines", "cannon")   # presence dip here, sound effects are loud
TARGET_LUFS, CEILING_DB = -14.0, -1.2

SR, BEAT = 48000, 0.5
rng = np.random.default_rng(1977)


def load_cues(path=None):
    """Cue table with overrides applied, checked for order."""
    c = json.loads(json.dumps(CUES))
    if path:
        new = json.load(open(path, encoding="utf-8"))
        new = new.get("cues", new)
        unknown = set(new) - set(c)
        if unknown:
            raise SystemExit(f"unknown cues: {sorted(unknown)}; known: {sorted(c)}")
        for child, parent in CHILDREN.items():
            if child not in new and parent in new:
                d = new[parent] - CUES[parent]
                c[child] = [x + d for x in c[child]] if isinstance(c[child], list) else c[child] + d
        c.update(new)
    order = [c[k] for k in SECTIONS] + [c["end"]]
    if any(b - a < 1.0 for a, b in zip(order, order[1:])):
        raise SystemExit(f"sections must be in order and at least 1 s long: {order}")
    nxt = dict(zip(SECTIONS, SECTIONS[1:] + ["end"]))
    for child, parent in CHILDREN.items():
        for x in (c[child] if isinstance(c[child], list) else [c[child]]):
            if not c[parent] < x < c[nxt[parent]]:
                raise SystemExit(f"{child}={x} must lie inside section {parent}")
    return c


# ------------------------------------------------------------------------------------------------ small helpers
def mtof(m): return 440.0 * 2 ** ((m - 69) / 12)
def db(x): return 10 ** (x / 20)
def tt(sec): return np.arange(int(sec * SR)) / SR


def filt(x, kind, f, order=2):
    return sosfilt(butter(order, np.array(f) / (SR / 2), kind, output="sos"), x, axis=0)


def peak_eq(x, f, gain_db, q=0.8):
    """RBJ peaking equaliser."""
    a, w = 10 ** (gain_db / 40), 2 * np.pi * f / SR
    al = np.sin(w) / (2 * q)
    b = np.array([1 + al * a, -2 * np.cos(w), 1 - al * a])
    d = np.array([1 + al / a, -2 * np.cos(w), 1 - al / a])
    return lfilter(b / d[0], d / d[0], x, axis=0)


def sweep(x, fc, kind="low", q=0.8, block=128):
    """Resonant biquad with a moving corner (fc: one value per sample)."""
    y, zi = np.empty_like(x), np.zeros((2,) + x.shape[1:])
    for i in range(0, len(x), block):
        w = 2 * np.pi * min(float(fc[min(i + block // 2, len(x) - 1)]), SR * .45) / SR
        c, al = np.cos(w), np.sin(w) / (2 * q)
        b = {"low": [(1 - c) / 2, 1 - c, (1 - c) / 2], "high": [(1 + c) / 2, -1 - c, (1 + c) / 2],
             "band": [al, 0, -al]}[kind]
        y[i:i + block], zi = lfilter(np.array(b) / (1 + al), [1, -2 * c / (1 + al), (1 - al) / (1 + al)],
                                     x[i:i + block], axis=0, zi=zi)
    return y


def env(n, a=.005, d=.2, s=.7, r=.05):
    """Attack, exponential decay to sustain, cosine release that ends exactly at n."""
    t = np.arange(n) / SR
    e = np.where(t < a, np.sin(np.clip(t / a, 0, 1) * np.pi / 2), s + (1 - s) * np.exp(-(t - a) / d))
    k = min(n, max(8, int(r * SR)))
    e[-k:] *= .5 + .5 * np.cos(np.linspace(0, np.pi, k))
    return e


def pan(x, p=0.0):
    a = (p + 1) * np.pi / 4
    return np.stack([x * np.cos(a), x * np.sin(a)], 1) * 1.414 if x.ndim == 1 else x


def noise(n, stereo=True):
    """Stereo noise with a shared part, so that it survives a mono fold-down."""
    if not stereo:
        return rng.standard_normal(n)
    m = rng.standard_normal((n, 1))
    return .7 * m + .71 * rng.standard_normal((n, 2))


# -------------------------------------------------------------------------------------- band-limited oscillators
TS, HC0, LEVELS = 16384, 0.6, 19


def _bank(odd):
    """Wavetables of a saw (or square) behind a 24 dB/oct low-pass; one level per half octave of corner."""
    h = np.arange(1, 401)
    amp = (1 / h) * ((h % 2) if odd else 1)
    out = np.empty((LEVELS, TS), np.float32)
    for l in range(LEVELS):
        sp = np.zeros(TS // 2 + 1, complex)
        sp[1:401] = -1j * amp / np.sqrt(1 + (h / (HC0 * 2 ** (l / 2))) ** 8)
        out[l] = np.fft.irfft(sp) * TS / 2 * (2 / np.pi)
    return out


BANK = {"saw": _bank(False), "square": _bank(True)}


def voice(m, sec, cut, vo=7, spread=.14, width=.75, pitch=None, vib=0.0, shape="saw"):
    """Detuned unison of filtered oscillators. cut: Hz (number or curve); pitch: semitone curve; spread: semitones."""
    n = min([int(sec * SR)] + [len(q) for q in (cut, pitch) if np.ndim(q)])
    t = np.arange(n) / SR
    f = mtof(m) if pitch is None else mtof(m) * 2 ** (pitch[:n] / 12)
    phi = t * f if pitch is None else np.cumsum(f) / SR
    if vib:
        phi = phi + mtof(m) * (2 ** (vib / 12) - 1) / (2 * np.pi * 5.4) * np.sin(2 * np.pi * 5.4 * t) \
            * np.clip((t - .18) / .35, 0, 1)
    lev = np.clip(2 * np.log2(np.asarray(cut)[:n] / f / HC0) if np.ndim(cut) else
                  2 * np.log2(cut / f / HC0), 0, LEVELS - 1.001)
    B, y = BANK[shape], np.zeros((n, 2), np.float32)
    if np.ndim(lev) == 0:
        l0 = int(lev); tab = B[l0] * (1 - (lev - l0)) + B[l0 + 1] * (lev - l0)
    else:
        l0 = lev.astype(np.int32); fr = (lev - l0).astype(np.float32); flat = B.ravel(); off = l0 * TS
    for v in range(vo):
        d = 0 if vo == 1 else v / (vo - 1) * 2 - 1
        p = phi * 2 ** (d * spread / 12) + rng.random()
        ix = ((p - np.floor(p)) * TS).astype(np.int32) & (TS - 1)
        s = tab[ix] if np.ndim(lev) == 0 else flat[off + ix] * (1 - fr) + flat[off + TS + ix] * fr
        a = (d * width * (1 if v % 2 else -1) + 1) * np.pi / 4      # neighbours in pitch sit on opposite sides
        y[:, 0] += s * np.cos(a); y[:, 1] += s * np.sin(a)
    return y * (1.2 / vo ** .5)


FORMANTS = {"ah": [(700, 130, 1), (1150, 150, .55), (2700, 250, .16)],
            "oh": [(430, 110, 1), (820, 130, .40), (2600, 250, .07)]}


def choir(m, sec, a=.5, r=.6, bright=1.0):
    """Wordless choir: harmonics shaped by formants, eight singers, 'oh' opening to 'ah'."""
    n, f = int(sec * SR), mtof(m)
    t = np.arange(n) / SR
    h = np.arange(1, max(2, int(6500 / f)) + 1)
    tabs = []
    for vow in ("oh", "ah"):
        g = sum(q * np.exp(-.5 * ((h * f - c) / (w * 1.5)) ** 2) for c, w, q in FORMANTS[vow]) + .05
        sp = np.zeros(TS // 2 + 1, complex); sp[1:len(h) + 1] = g / h ** .6 * np.exp(1j * h * h * .7)
        x = np.fft.irfft(sp); tabs.append((x / np.sqrt((x ** 2).mean()) * .35).astype(np.float32))
    k = np.clip(np.linspace(0, bright, n) * 1.6, 0, 1).astype(np.float32)
    y = np.zeros((n, 2), np.float32)
    for v in range(8):
        det, rate, ph = rng.normal(0, .07), rng.uniform(4.6, 5.9), rng.random() * 6.28
        p = t * f * 2 ** (det / 12) + f * .011 / (2 * np.pi * rate) * np.sin(2 * np.pi * rate * t + ph) + rng.random()
        ix = ((p - np.floor(p)) * TS).astype(np.int32) & (TS - 1)
        s = tabs[0][ix] * (1 - k) + tabs[1][ix] * k
        q = ((v / 7 * 2 - 1) * .8 + 1) * np.pi / 4
        y[:, 0] += s * np.cos(q); y[:, 1] += s * np.sin(q)
    return y * (.5 * env(n, a, 1, 1, r))[:, None]


def rr(count):
    """Round robin: renders a few variants of a one-shot and cycles through them (no machine-gun effect)."""
    def deco(fn):
        store = {}
        def get(*a):
            v, i = store.setdefault(a, [[], 0])
            store[a][1] = i + 1
            if len(v) < count:
                v.append(fn(*a))
                return v[-1]
            return v[i % count]
        return get
    return deco


# -------------------------------------------------------------------------------------------------- instruments
@rr(2)
def brass(m, ln, bright=2600.0, att=.035):
    """Horn/trombone section: brightness follows loudness, small scoop into the note, late vibrato."""
    sec = ln + .16
    n = int(sec * SR); t = np.arange(n) / SR
    e = env(n, att, .35, .78, .16)
    swell = e * (1 - .35 * np.exp(-t / .09))
    cut = 260 + 1.3 * bright * swell ** 1.8
    scoop = -.35 * np.exp(-t / .03)
    x = voice(m, sec, cut, 6, .12, .55, scoop, .10) + .55 * voice(m - 12, sec, cut * .7, 4, .09, .3, scoop)
    x = peak_eq(x * e[:, None], 620, 3, .7)
    return np.tanh(1.3 * x) * .62


@rr(1)
def braam(m, ln, bright=1500.0):
    """Trailer low brass: stacked fifths, growling filter, saturation."""
    n = int(ln * SR); t = np.arange(n) / SR
    e = env(n, .006, ln * .45, .35, ln * .45)
    cut = 180 + bright * np.exp(-t / (ln * .38)) * (1 + .18 * np.sin(2 * np.pi * 27 * t))
    x = sum(g * voice(m + i, ln, cut, 5, .16, .7) for i, g in ((0, 1), (7, .5), (12, .7), (19, .22)))
    return filt(np.tanh(1.5 * x * e[:, None]), "high", 55) * .7


@rr(3)
def spic(m, ln=.16, bright=3000.0):
    """Spiccato strings for ostinatos."""
    sec = ln + .10
    n = int(sec * SR); t = np.arange(n) / SR
    x = voice(m, sec, 500 + bright * np.exp(-t / .07), 5, .16, .85) * env(n, .006, .09, .35, .09)[:, None]
    x[:int(.02 * SR)] += filt(noise(int(.02 * SR)), "band", [900, 3500]) * .10
    return x


@rr(3)
def pluck(m, bright=3600.0, dec=.10):
    """Bright synth pluck for arpeggios."""
    sec = dec * 4.5
    n = int(sec * SR); t = np.arange(n) / SR
    x = voice(m, sec, 300 + bright * np.exp(-t / dec), 3, .10, .5) + .35 * voice(m + 12, sec, 200 + bright * .7 *
                                                                           np.exp(-t / (dec * .6)), 2, .06, .4, shape="square")
    return x * (np.exp(-t / (dec * 1.4)) * env(n, .002, 9, 1, .03))[:, None]


@rr(1)
def pad(m, ln, cut, a, r):
    """Wide string pad with slowly breathing filter."""
    n = int(ln * SR); t = np.arange(n) / SR
    c = 1.35 * cut * (1 + .18 * np.sin(2 * np.pi * .21 * t + m))
    return voice(m, ln, c, 7, .17, .9) * env(n, a, 1, 1, r)[:, None]


@rr(2)
def strings(m, ln, bright=2600.0, a=.06):
    n = int((ln + .2) * SR)
    x = voice(m, ln + .2, 700 + bright * env(n, a * 2, 1, .85, .2), 7, .15, .8, vib=.16)
    return x * env(n, a, 1, .9, .2)[:, None]


@rr(1)
def bell(m, dec=2.6):
    """Glass/tubular bell: slightly inharmonic partials with their own decay."""
    t = tt(dec * 1.9)
    f, y = mtof(m), np.zeros((len(t), 2))
    for k, (q, g, d) in enumerate([(1, 1, 1), (2.0, .42, .7), (3.01, .26, .45), (4.17, .13, .3), (5.43, .07, .2),
                                   (.5, .20, 1.1)]):
        if q * f < 9000:
            y += pan(np.sin(2 * np.pi * f * q * (1 + .0006 * (k % 2)) * t + k) * g * np.exp(-t * 3.2 / (dec * d)),
                     .35 * (-1) ** k)
    return y * env(len(t), .003, 9, 1, .2)[:, None] * .5


@rr(1)
def sub(m, ln, a=.012, r=.05):
    """Sine sub with a little second and third harmonic, so that small speakers still show the line."""
    t = tt(ln); f = mtof(m)
    return (np.sin(2 * np.pi * f * t) + .16 * np.sin(4 * np.pi * f * t) + .06 * np.sin(6 * np.pi * f * t)) \
        * env(len(t), a, 1, .95, r)


@rr(2)
def bassnote(m, ln, bright=900.0, drive=1.8):
    """Saturated bass; its lowest octave is left to the sub."""
    n = int(ln * SR); t = np.arange(n) / SR
    x = voice(m, ln, 130 + bright * np.exp(-t / .11), 3, .12, .25)
    return filt(np.tanh(drive * x * env(n, .004, .15, .6, .02)[:, None]), "high", 85) * .6


@rr(2)
def reese(m, ln, bright=700.0):
    """Heavy moving bass for the machines."""
    n = int(ln * SR); t = np.arange(n) / SR
    c = 160 + bright * (.45 + .55 * np.exp(-t / .25)) * (1 + .35 * np.sin(2 * np.pi * 4 * t))
    x = voice(m, ln, c, 4, .28, .35)
    return filt(np.tanh(2.6 * x * env(n, .005, .4, .7, .04)[:, None]), "high", 80) * .55


@rr(3)
def kick(deep=False):
    t = tt(.42 if deep else .30)
    f = 47 + (170 if deep else 190) * np.exp(-t * 42) + 40 * np.exp(-t * 12)
    y = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * (7 if deep else 10.5))
    click = filt(rng.standard_normal(len(t)), "band", [1500, 6000]) * np.exp(-t * 320) * .5
    return np.tanh(1.9 * y + click) * env(len(t), .0004, 9, 1, .04)


@rr(4)
def snare(big=False):
    t = tt(.55 if big else .34)
    n = len(t)
    f = (165 if big else 190) * (1 + .5 * np.exp(-t * 60))
    body = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * (14 if big else 20))
    nz = filt(noise(n), "band", [450, 7500], 1) * (np.exp(-t * (9 if big else 15)) + .7 * np.exp(-t * 90))[:, None]
    return np.tanh(pan(body) * .95 + nz * .52) * env(n, .0005, 9, 1, .05)[:, None] * .9


@rr(4)
def clap():
    t = tt(.28)
    e = sum(np.where(t >= d, np.exp(-(t - d) * k), 0) for d, k in ((0, 190), (.010, 190), (.021, 24)))
    return filt(noise(len(t)), "band", [750, 5200], 1) * e[:, None] * .5


@rr(6)
def hat(opened=False):
    """Six detuned squares plus noise, high-passed and rounded off above 12 kHz."""
    t = tt(.24 if opened else .07)
    x = sum(np.sign(np.sin(2 * np.pi * f * 41 * t + rng.random() * 6)) for f in (205, 304, 369, 522, 540, 800)) / 6
    x = x * .5 + rng.standard_normal(len(t)) * .7
    return filt(filt(x, "high", 7000), "low", 12000) * np.exp(-t * (15 if opened else 65)) \
        * env(len(t), .001, 9, 1, .02) * .5


@rr(4)
def shaker():
    t = tt(.09)
    return filt(rng.standard_normal(len(t)), "band", [4500, 9500]) * np.sin(np.pi * np.clip(t / .09, 0, 1)) ** 1.5 * .35


@rr(3)
def taiko(f=72.0, sec=1.1):
    """Drum ensemble: a few skins a little apart in time and tuning, stick noise on top."""
    n = int(sec * SR); y = np.zeros((n, 2)); t = np.arange(n) / SR
    for k in range(3):
        d = 0 if k == 0 else int(rng.uniform(.002, .011) * SR)
        ff = f * rng.uniform(.97, 1.04) * (1 + .7 * np.exp(-t * 28))
        s = np.sin(2 * np.pi * np.cumsum(ff) / SR) * np.exp(-t * 5.2) + .4 * np.sin(2 * np.pi * np.cumsum(ff * 1.59) / SR) \
            * np.exp(-t * 11) + filt(rng.standard_normal(n), "band", [250, 2600], 1) * np.exp(-t * 38) * .8
        y[d:] += pan(s[:n - d], (k - 1) * .45)
    return np.tanh(.75 * y) * env(n, .0004, 9, 1, .15)[:, None]


@rr(3)
def clank(m=62, dec=.12):
    """Tuned metal strike: machinery."""
    t = tt(dec * 5); f = mtof(m)
    y = sum(g * np.sin(2 * np.pi * f * q * t) * np.exp(-t / (dec * d)) for q, g, d in
            ((1, 1, 1), (1.51, .6, .8), (2.76, .5, .5), (4.1, .25, .3)))
    return y * env(len(t), .001, 9, 1, .03) * .4


def tick(m=96, g2=.5):
    t = tt(.05)
    return (np.sin(2 * np.pi * mtof(m) * t) * np.exp(-t * 130) + g2 * filt(rng.standard_normal(len(t)), "band", [2500, 6500])
            * np.exp(-t * 400)) * .6


def crash(sec=3.0, dark=False):
    t = tt(sec); n = len(t)
    x = noise(n) + .8 * sum(np.sin(2 * np.pi * f * t + rng.random() * 6) for f in
                            (411, 587, 845, 1187, 1733, 2411, 3307, 4603, 5711))[:, None] / 3
    x = sweep(filt(x, "high", 500 if dark else 1500), 1200 + (5500 if dark else 9500) * np.exp(-t * 2.2), "low", .6)
    return x * (np.exp(-t * 4.6 / sec) * env(n, .001, 9, 1, .3))[:, None] * .42


def impact(size=1.0, sec=2.8, dark=False, root=26):
    """Trailer hit. All layers start on sample zero: punch, sub falling to the root, roaring noise, metal, crash."""
    t = tt(sec); n = len(t)
    f = mtof(root) + 85 * np.exp(-t * 7.5)
    low = np.tanh(1.7 * np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 3.4 / sec))
    punch = np.sin(2 * np.pi * np.cumsum(60 + 320 * np.exp(-t * 48)) / SR) * np.exp(-t * 11)
    roar = sweep(noise(n), 160 + (2600 if dark else 5200) * np.exp(-t * 5.5), "low", .7) * np.exp(-t * 3.0)[:, None]
    metal = sum(np.sin(2 * np.pi * q * t + k) * np.exp(-t * (1.6 + k * .5)) for k, q in
                enumerate(mtof(root + 12) * np.array((1, 1.5, 2.99, 4.24, 6.3, 9.0)))) / 5
    crack = filt(noise(n), "band", [600, 7000], 1) * np.exp(-t * 70)[:, None]
    y = pan(low * .95 + punch * .9 + metal * .28) + np.tanh(roar * 1.2) * .55 + crack * .75
    y[:, :] += crash(sec, dark) * .55
    return np.tanh(y * .9) * env(n, .0004, 9, 1, sec * .35)[:, None] * size


def riser(sec, f0=250, f1=7000, power=2.4, tone=True, m=50):
    """Noise and a rising cluster; ends 25 ms before its end point, so that the hit has a clean edge."""
    n = int((sec - .025) * SR); u = np.linspace(0, 1, n)
    f1 *= .72
    x = filt(sweep(noise(n), f0 * (f1 / f0) ** u, "band", 1.3), "low", 6500, 1) * .85
    if tone:
        for k, q in enumerate((0, 7, 12)):
            x += voice(m + q, n / SR + 1e-7, 300 + 3200 * u, 5, .25, .8, pitch=24 * u ** 1.4)[:n] * .34
    trem = 1 - .35 * u * (.5 + .5 * np.sin(2 * np.pi * np.cumsum(4 + 14 * u ** 2) / SR))
    return x * (u ** power * trem * env(n, .01, 9, 1, .02))[:, None]


def reverse_crash(sec=2.0):
    x = crash(sec + .4)[:int(sec * SR)][::-1].copy()
    x[-int(.02 * SR):] *= np.linspace(1, 0, int(.02 * SR))[:, None]
    return x


def whoosh(sec, lo=250, hi=2600, direction=1):
    n = int(sec * SR); u = np.linspace(0, 1, n)
    x = sweep(noise(n, False), lo * (hi / lo) ** np.sin(np.pi * u), "band", .9) * np.sin(np.pi * u) ** 2
    a = (direction * (u * 1.6 - .8) + 1) * np.pi / 4
    return np.stack([x * np.cos(a), x * np.sin(a)], 1) * 1.6


# ------------------------------------------------------------------------------------------------------- harmony
# name: (bass note, pad voicing)
CH = {"Dm": (26, [50, 57, 62, 65, 69]), "Dm9": (26, [50, 57, 64, 65, 69]), "F": (29, [53, 57, 60, 65, 72]),
      "Bb": (34, [53, 58, 62, 65, 70]), "Bbmaj7": (34, [53, 58, 62, 69, 74]), "C": (36, [52, 55, 60, 67, 72]),
      "C/E": (28, [52, 55, 60, 67, 72]), "Gm": (31, [50, 55, 58, 62, 70]), "Gm9": (31, [50, 58, 62, 65, 69]),
      "G": (31, [50, 55, 59, 62, 71]), "Asus": (33, [52, 57, 62, 64, 69]), "A": (33, [52, 57, 61, 64, 69]),
      "Eb": (27, [51, 55, 58, 63, 67]), "D": (26, [50, 57, 62, 66, 69])}

# The theme: a fifth up, two steps down, then the leap to the seventh that sinks back (bars 1-2 are "the motif").
# (beat, midi, beats)
THEME = [[(0, 62, 1.5), (1.5, 69, 1.5), (3, 67, .5), (3.5, 65, .5)],
         [(0, 72, 1.5), (1.5, 70, .5), (2, 69, 2)],
         [(0, 65, 1.5), (1.5, 74, 1.5), (3, 72, .5), (3.5, 70, .5)],
         [(0, 76, 1.5), (1.5, 74, .5), (2, 72, 2)]]
THEME_CH = ["Dm", "F", "Bb", "C"]


def cell(root, minor=True):
    """The four-note head of the motif on any root."""
    return [(0, root, 1.5), (1.5, root + 7, 1.5), (3, root + 5, .5), (3.5, root + (3 if minor else 4), .5)]


def bars(t0, t1):
    """Bars (start, beats) filling t0..t1; a leftover of up to one beat joins the last bar."""
    beats = int(round((t1 - t0) / BEAT * 2)) / 2
    full = int(beats // 4); rest = beats - 4 * full
    out = [[t0 + i * 4 * BEAT, 4.0] for i in range(full)]
    if rest and out and rest <= 1:
        out[-1][1] += rest
    elif rest:
        out.append([t0 + full * 4 * BEAT, rest])
    return out


# ----------------------------------------------------------------------------------------------------- the score
class Score:
    #        bus: (hall, plate, space, duck depth by kick, duck depth by impact)
    BUSES = {"kick": (0, .03, 0, 0, .35), "drum": (.05, .20, 0, 0, .35), "taiko": (.20, .10, 0, .15, .35),
             "sub": (0, 0, 0, .88, .80), "bass": (0, .03, 0, .72, .65), "pad": (.22, 0, .05, .48, .40),
             "choir": (.35, 0, .15, .30, .30), "ost": (.14, .10, 0, .34, .35), "lead": (.24, .08, 0, .14, .22),
             "bell": (.20, 0, .55, .10, .20), "air": (.10, 0, .50, 0, .30), "fx": (.20, 0, .06, 0, .20),
             "hit": (.20, .04, .05, 0, 0)}

    TRIM = {"drum": 1.8, "bass": 1.45, "sub": .82, "ost": 1.15, "bell": .85}

    def __init__(self, cues):
        self.c = cues
        self.n = int(round(cues["end"] * SR))
        self.pad_n = self.n + 6 * SR
        self.b = {k: np.zeros((self.pad_n, 2), np.float32) for k in self.BUSES}
        self.kicks, self.hits, self.g = [], [], 1.0

    def add(self, bus, t, x, g=1.0, p=0.0, human=0.0):
        i = int(round((t + (abs(rng.normal(0, human)) if human else 0)) * SR))
        x = pan(x, p)[:max(0, self.pad_n - i)]
        self.b[bus][i:i + len(x)] += (x * (g * self.g)).astype(np.float32)

    # -- building blocks ------------------------------------------------------------------------------------
    def kick(self, t, g=1.0, deep=False):
        self.add("kick", t, kick(deep), .80 * g); self.kicks.append((t, min(1, g)))

    def hit(self, t, size=1.0, sec=2.8, dark=False, root=26):
        self.add("hit", t, impact(1.0, sec, dark, root), size); self.hits.append((t, min(1, size)))

    def chord(self, t, beats, name, g=1.0, cut=2200, a=.03, r=.12, top=None, bus="pad", sub_g=0.0):
        root, notes = CH[name]
        ln = beats * BEAT
        for i, m in enumerate(notes + ([top] if top else [])):
            self.add(bus, t, pad(m, ln + r * .5, cut, a, r), .125 * g)
        if sub_g:
            self.add("sub", t, sub(root, ln, min(.4, a), .04), .42 * sub_g)

    def melody(self, notes, t, beats, g=1.0, tr=0, bright=2600, instr="brass", bus="lead", stretch=1.0, legato=.96):
        """Plays (beat, midi, length); the last note is held to the end of the bar, late notes are dropped."""
        for i, (b, m, l) in enumerate(notes):
            b, l = b * stretch, l * stretch
            if b >= beats - .01:
                break
            l = beats - b if i == len(notes) - 1 else min(l, beats - b)
            ln = l * BEAT * legato
            fn = {"brass": lambda: brass(m + tr, ln, bright), "strings": lambda: strings(m + tr, ln, bright),
                  "bell": lambda: bell(m + tr, 2.6), "whistle": lambda: self._whistle(m + tr, ln)}[instr]
            self.add(bus, t + b * BEAT, fn(), g * (1.06 if b == 0 else 1), (-1) ** i * .3 if instr == "bell" else 0)

    @staticmethod
    def _whistle(m, ln):
        n = int((ln + .08) * SR); t = np.arange(n) / SR
        return voice(m, ln + .08, 1500 + 1800 * np.exp(-t / .12), 2, .06, .3, -.5 * np.exp(-t / .02), .22, "square") \
            * env(n, .008, .2, .75, .08)[:, None]

    def fill(self, t1, beats=1.0, g=1.0):
        """Tom and snare fill that ends on t1."""
        steps = int(beats * 4)
        for k in range(steps):
            t = t1 - (steps - k) * BEAT / 4; u = (k + 1) / steps
            self.add("taiko", t, taiko((150, 128, 104, 86)[k * 4 // steps], .6), g * (.34 + .22 * u), (-.4, .4, -.2, .2)[k % 4])
            if k % 2 or beats <= 1:
                self.add("drum", t, snare(), g * (.12 + .2 * u))

    def roll(self, t0, t1, g0=.05, g1=.42, gap=0.0):
        """Snare roll: 8ths, 16ths, then 32nds, always landing on t1."""
        t, L = t1 - gap, t1 - t0
        times = []
        while t > t0 + 1e-6:
            u = (t1 - t) / L
            t -= BEAT / (8 if u < .22 else 4 if u < .6 else 2); times.append(t)
        for t in times:
            if t >= t0 - 1e-6:
                u = (t - t0) / L
                self.add("drum", t, snare(), g0 + (g1 - g0) * u ** 1.6, .12 * np.sin(t * 9))

    def hats(self, t, beats, g=1.0, dense=4, opened=True):
        acc = (.95, .45, .70, .5)
        for k in range(int(beats * dense)):
            s = k * 4 // dense % 4
            self.add("drum", t + k * BEAT / dense, hat(), .19 * g * acc[s] * rng.uniform(.85, 1.1), .28, .0015)
            if opened and s == 2 and k * 4 % dense == 0:
                self.add("drum", t + k * BEAT / dense, hat(True), .13 * g, -.22)

    # -- render -----------------------------------------------------------------------------------------------
    def compose(self):
        c, ends = self.c, dict(zip(SECTIONS, SECTIONS[1:] + ["end"]))
        for s in SECTIONS:
            self.g = SECTION_GAIN[s]
            getattr(self, s)(c[s], c[ends[s]])

    def space(self, t0, t1):
        """Planet from orbit: drone, air, choir far away, the motif on bells at a third of its speed."""
        L = t1 - t0; n = int((L + 1.5) * SR); t = np.arange(n) / SR; e = env(n, 1.6, 9, 1, 2.0)
        self.add("sub", t0, (np.sin(2 * np.pi * mtof(26) * t) + .5 * np.sin(2 * np.pi * mtof(38) * 1.002 * t)
                             * (.7 + .3 * np.sin(2 * np.pi * .13 * t))) * e, .34)
        self.add("air", t0, sweep(noise(n), 500 + 260 * np.sin(2 * np.pi * .11 * t), "band", .6) * e[:, None], .10)
        self.add("hit", t0, impact(1, 3.5, True), .22)
        half = max(1, round(L / 2 / BEAT))
        for t, bt, nm in ((t0, half, "Dm9"), (t0 + half * BEAT, L / BEAT - half + 1, "Bbmaj7")):
            self.chord(t, bt, nm, .62, 850, 1.4, 1.6)
            for m in CH[nm][1][1:4]:
                self.add("choir", t, choir(m + 12, bt * BEAT + .8, 1.3, 1.5, .5), .11)
        k = (L - 1.0) / 4.0                                     # motif stretched to fill the section
        for i, (b, m) in enumerate([(0, 74), (1.5, 81), (3, 79), (3.5, 77), (4.2, 84), (5.5, 82), (6, 81)]):
            self.add("bell", t0 + .5 + b * BEAT * k, bell(m, 3.4), .40, (-.45, .4, -.2, .25, -.35, .45, 0)[i])

    def dive(self, t0, t1):
        """Through the clouds: wind gusts left and right, everything opens up towards the soft landing."""
        L = t1 - t0
        self.add("fx", t0, riser(L, 180, 2300, 2.0, True, 38), .42)
        for k in range(int(L / .7)):
            self.add("fx", t0 + k * .7, whoosh(1.3, 220, 800 + 1100 * k * .7 / L, (-1) ** k), .15 + .13 * k * .7 / L)
        n = int(L * SR); u = np.linspace(0, 1, n)
        for m, g in ((50, 1), (57, .8), (62, .8), (65, .6), (69, .5)):
            self.add("pad", t0, voice(m, L, 350 + 2600 * u ** 2, 7, .17, .9) * (.35 + .65 * u)[:, None]
                     * env(n, .5, 9, 1, .06)[:, None], .13)
        for k in range(int(round(L / BEAT * 4))):                # measured string tremolo, rising
            v = k * BEAT / 4 / L
            self.add("ost", t0 + k * BEAT / 4, spic((62, 65, 69, 74, 77)[min(4, int(v * 5))], .1, 1800), .05 + .20 * v, .4 * (-1) ** k, .003)
        self.add("sub", t0, sub(26, L - .05, .8, .1), .26)
        self.add("fx", t1 - 2, reverse_crash(2), .18)

    def friends(self, t0, t1):
        """Four small figures: a pulse, half of the motif as a question, then the build."""
        self.hit(t0, .50, 2.6, True)
        bs, L = bars(t0, t1), t1 - t0
        for i, (t, nb) in enumerate(bs):
            u = i / max(1, len(bs) - 1); nm = ("Dm", "Bb")[i % 2]
            self.chord(t, nb, nm, .55 + .2 * u, 900 + 900 * u, .25, .3, sub_g=.55)
            for k in range(int(nb * 2)):
                m = ((62, 62, 69, 62, 65, 62, 69, 74), (62, 62, 70, 62, 65, 62, 70, 74))[i % 2][k % 8]
                self.add("ost", t + k * BEAT / 2, pluck(m, 1500 + 1600 * u, .12), .30, .35 * (-1) ** k, .002)
            for b, f in ((0, 62), (1.5, 78), (2, 62), (3, 62), (3.5, 78)):
                if b < nb: self.add("taiko", t + b * BEAT, taiko(f), .34 + .16 * u)
            self.melody(THEME[0] if i % 2 == 0 else [(0, 70, 1.5), (1.5, 72, 2.5)], t, nb, .34 + .12 * u, 0, 1100)
        gap = BEAT / 2
        self.roll(max(t0 + 1, t1 - 2.5), t1, .05, .40, gap)
        self.add("fx", t1 - min(2.6, L), riser(min(2.6, L) - gap, 400, 7500, 2.6, True, 50), .46)
        self.add("fx", t1 - gap, whoosh(gap, 900, 3000), .12)

    # -- grooves
    def drive_groove(self, t, nb, name, g=1.0, big=False, pump=True):
        """Four on the floor, backbeat, syncopated bass. One bar."""
        root = CH[name][0]
        for b in np.arange(0, nb - .01, 1.0):
            self.kick(t + b * BEAT, g)
            if int(b) % 2:
                self.add("drum", t + b * BEAT, snare(big), (.50 if big else .46) * g); self.add("drum", t + b * BEAT, clap(), .34 * g, .1)
        if nb >= 4: self.kick(t + 2.75 * BEAT, .55 * g)
        self.hats(t, nb, g * (1.15 if big else 1))
        for k in range(int(nb * 4)):
            if k % 2: self.add("drum", t + k * BEAT / 4, shaker(), .24 * g, -.4, .002)
        lo = root if root >= 33 else root + 12
        for s, up, ln in ((0, 0, .9), (3, 0, .9), (6, 12, .8), (8, 0, .9), (10, 0, .5), (11, 7, .8), (14, 12, .8), (15, 0, .8),
                          (16, 0, .9), (18, 12, .8)):
            if s < nb * 4: self.add("bass", t + s * BEAT / 4, bassnote(lo + up, ln * BEAT / 4 * 1.9, 1300 if up else 900), .46 * g)
        self.add("sub", t, sub(root, nb * BEAT - .02, .012, .03), .44 * g)

    def stabs(self, t, nb, name, g=1.0, steps=(0, 3, 6, 11), bright=2400):
        for s in steps:
            if s < nb * 4:
                for m in CH[name][1][1:]:
                    self.add("lead", t + s * BEAT / 4, brass(m, .13, bright, .008), .15 * g)

    def drop(self, t0, t1):
        """Hand tools and dynamite: full groove, theme on brass, a fill into the explosion."""
        hit = self.c["dynamite"]
        self.hit(t0, .80, 2.4)
        bs = bars(t0, hit)
        k0 = (4 - 1 - len(bs)) % 4                                # the bar on the explosion is the theme's last one
        for i, (t, nb) in enumerate(bs):
            j = (i + k0) % 4
            self.drive_groove(t, nb, THEME_CH[j])
            self.chord(t, nb, THEME_CH[j], .80, 2600)
            self.stabs(t, nb, THEME_CH[j], .62, (0, 3, 6, 11) if i % 2 == 0 else (3, 6, 11, 14))
            self.melody(THEME[j], t, nb, .52, 0, 3000)
            if i: self.melody(THEME[j], t, nb, .18, 12, 2200, "strings")
            for k in range(int(nb * 4)):
                nt = CH[THEME_CH[j]][1]; self.add("ost", t + k * BEAT / 4, pluck(nt[(0, 2, 4, 3, 2, 4, 1, 3)[k % 8]] + 12, 2600, .07), .15, .5 * (-1) ** k, .002)
        self.fill(hit, 1.0, 1.0)
        self.hit(hit, .95, 2.4, root=24)
        for i, (t, nb) in enumerate(bars(hit, t1)):
            nm = "C" if i == 0 else "Dm"
            self.drive_groove(t, nb, nm, 1.0); self.chord(t, nb, nm, .85, 3000); self.stabs(t, nb, nm, .7, (3, 6, 10, 12, 14))
            mel = THEME[3] if i == 0 else THEME[0]
            self.melody(mel, t, nb, .54, 0, 3200); self.melody(mel, t, nb, .2, 12, 2400, "strings")

    def singularity(self, t0, t1):
        """Everything is pulled down and in, stops, and comes back as one blow."""
        hit = self.c["implosion"]; L = hit - self.c["hush"] - t0
        n = int(L * SR); u = np.linspace(0, 1, n); e = env(n, .01, 9, 1, .05)
        self.add("hit", t0, impact(1, 2.0, True), .42); self.hits.append((t0, .3))
        for m, g in ((62, 1), (65, .8), (69, .8), (74, .6), (75, .35)):
            self.add("pad", t0, voice(m, L, 3200 * (1 - u) ** 1.5 + 380, 7, .2 + .0, .9, pitch=-26 * u ** 1.7)
                     * (e * (.55 + .6 * u))[:, None], .17)
        x = sweep(noise(n), 5200 * (180 / 5200) ** u, "band", 1.3) * (e * (.15 + u ** 1.6))[:, None]
        self.add("fx", t0, x, .85)
        trem = .5 + .5 * np.cos(2 * np.pi * np.cumsum(3 + 15 * u ** 2) / SR)      # accelerating flutter
        self.add("ost", t0, voice(50, L, 900, 5, .2, .6, pitch=-14 * u ** 2) * (e * trem * (.3 + .7 * u))[:, None], .30)
        self.add("sub", t0, np.sin(2 * np.pi * np.cumsum(62 * 2 ** (-u * .9)) / SR) * e * (.4 + .6 * u), .40)
        k, t, step = 0, t0, BEAT                                                   # tape stop on the drums
        while t < t0 + L - .1:
            self.add("taiko", t, taiko(90.0 - 9 * k, .7), .42 - .04 * k); step *= 1.22; t += step; k += 1
        self.add("fx", hit - .5, filt(np.sin(2 * np.pi * 2960 * tt(.5)) * env(int(.5 * SR), .1, 9, 1, .1), "high", 500), .05)
        # the blow
        self.hit(hit, 1.55, 3.6)
        self.add("lead", hit, braam(26 + 12, t1 - hit + .3, 2200), 1.0)
        self.add("lead", hit, braam(27 + 24, (t1 - hit) * .7, 1200), .22)
        self.add("sub", hit, sub(26, t1 - hit, .01, .8), .40)
        for k in range(9):                                                         # debris
            t = hit + .35 + k * .17
            if t < t1 - .1: self.add("ost", t, clank(rng.choice([62, 69, 74, 77, 81]), .10), .16 * .86 ** k, rng.uniform(-.7, .7))
        self.add("fx", t1 - min(1.2, t1 - hit - .2), reverse_crash(min(1.2, t1 - hit - .2)), .26)

    MACHINE_SEGS = [("Dm", 38, True), ("Bb", 34, False), ("Gm", 31, True), ("Eb", 39, False), ("C", 36, False)]

    def machines(self, t0, t1):
        """Half-time weight. Every cut starts a new bar with a brass blow; the motif's head walks through the keys."""
        cuts = [t0] + list(self.c["machine_cuts"]) + [t1]
        for i, (a, b) in enumerate(zip(cuts, cuts[1:])):
            last = i == len(cuts) - 2
            nm, root, minor = self.MACHINE_SEGS[-1] if last else self.MACHINE_SEGS[i % 4]
            nb = (b - a) / BEAT; grow = .92 + .08 * i / max(1, len(cuts) - 2)
            self.hit(a, .82 if i else .92, 2.0, True, CH[nm][0])
            self.add("lead", a, braam(root + (12 if root < 34 else 0), min(1.7, b - a), 1500 + 200 * i), .50)
            for m in CH[nm][1][:4]: self.add("lead", a, brass(m, .30, 2000, .008), .20)
            self.chord(a, nb, nm, .62 * grow, 1300, .02, .15)
            self.add("sub", a, sub(CH[nm][0], b - a - .03, .01, .05), .46)
            for q in np.arange(0, nb - .01, 4.0):
                for s, g in ((0, 1), (.75, .6), (2.75, .7), (3.5, .5)):
                    if q + s < nb - .01: self.kick(a + (q + s) * BEAT, g, g == 1)
                if q + 2 < nb - .01:
                    self.add("drum", a + (q + 2) * BEAT, snare(True), .62); self.add("taiko", a + (q + 2) * BEAT, taiko(92.0), .46)
                    self.add("drum", a + (q + 2) * BEAT, clap(), .26)
            lo = root if root >= 34 else root + 12
            for k in range(int(nb * 2)):                          # grinding eighths
                m = lo + (0, 0, 12, 0, 1 if nm == "Dm" else 0, 0, 7, 12)[k % 8]
                self.add("bass", a + k * BEAT / 2, reese(m, BEAT / 2 * .94, 650 if k % 2 else 950), .44)
            for k in range(int(nb * 4)):
                self.add("ost", a + k * BEAT / 4, spic(lo + 12 + (0, 0, 7, 0, 0, 12, 0, 7)[k % 8], .09, 1500), .24 if k % 4 == 0 else .15, .35 * (-1) ** k, .002)
                if k % 8 in (3, 6): self.add("ost", a + k * BEAT / 4, clank(CH[nm][1][2] + 12, .09), .15, .55 if k % 8 == 3 else -.55)
            for k in range(int(nb)): self.add("drum", a + (k + .5) * BEAT, hat(k % 2 == 1), .15, .25)
            st = max(1.0, nb / 4)
            self.melody(cell(root + (24 if root < 36 else 12), minor), a, nb, .50, 0, 2100, stretch=st)
            self.melody(cell(root + (12 if root < 36 else 0), minor), a, nb, .30, 0, 1500, stretch=st)
            self.fill(b, 1.0, .85)
        self.add("fx", t1 - 1.5, riser(1.5, 500, 6500, 2, True, 60), .32)

    def race(self, t0, t1):
        """Double time in F major: gallop, claps, bright arpeggio, the motif whistled."""
        self.hit(t0, .55, 1.6, root=29)
        bs = bars(t0, t1)
        mel = [[(0, 65, 1.5), (1.5, 72, 1.5), (3, 70, .5), (3.5, 69, .5)], [(0, 76, 1.5), (1.5, 74, .5), (2, 72, 2)]]
        for i, (t, nb) in enumerate(bs):
            short = nb < 3.5
            nm = ("F", "C/E")[i % 2]
            for b in np.arange(0, nb - .01, .5):
                if b % 1 == 0: self.kick(t + b * BEAT, .86)
                else:
                    self.add("drum", t + b * BEAT, snare(), .36); self.add("drum", t + b * BEAT, clap(), .22, -.12)
                here = ("Bb" if b < nb / 2 else "C") if short else nm
                r = CH[here][0] + (0 if CH[here][0] >= 33 else 12)
                self.add("bass", t + b * BEAT, bassnote(r + (12 if b % 1 else 0), BEAT * .42, 1500), .44)
            self.hats(t, nb, 1.0)
            for h, (name, b0, bl) in enumerate([("Bb", 0, nb / 2), ("C", nb / 2, nb / 2)] if short else [(nm, 0, nb)]):
                self.chord(t + b0 * BEAT, bl, name, .62, 3600, .01, .08)
                self.add("sub", t + b0 * BEAT, sub(CH[name][0], bl * BEAT - .02), .38)
                self.stabs(t + b0 * BEAT, bl, name, .62, (2, 6, 10, 14), 3000)
                nt = CH[name][1] + [CH[name][1][1] + 12, CH[name][1][2] + 12]
                for k in range(int(bl * 4)):
                    j = (0, 2, 4, 5, 6, 5, 4, 2)[k % 8] if not short else min(6, k)
                    self.add("ost", t + (b0 + k / 4) * BEAT, pluck(nt[j] + 12, 4200, .085), .30, .55 * (-1) ** k, .0015)
            if short: m2 = [(0, 77, nb / 2), (nb / 2, 79, nb / 2)]
            else: m2 = mel[i % 2]
            self.melody(m2, t, nb, .30, 12, instr="whistle"); self.melody(m2, t, nb, .34, 0, 2800)
        self.roll(t1 - 1.0, t1, .10, .34)
        self.add("fx", t1 - 1.6, riser(1.6, 500, 8000, 2.2, True, 53), .34)

    def automation(self, t0, t1):
        """The widest groove: whole theme in octaves, string ostinato against plucked arpeggio, choir."""
        self.hit(t0, .95, 3.0)
        bs = bars(t0, t1)
        for i, (t, nb) in enumerate(bs):
            left = len(bs) - i + i % 4
            j = i % 4 if left >= 4 or nb < 3.5 else (2, 3)[i % 2]
            nm = THEME_CH[j] if nb >= 3.5 else "C"
            self.drive_groove(t, nb, nm, 1.06, True)
            for b, f in ((0, 58), (.75, 84), (1.5, 84), (2.5, 66), (3.25, 84), (3.5, 100)):
                if b < nb: self.add("taiko", t + b * BEAT, taiko(float(f)), .30, .3 if f == 84 else -.2)
            self.chord(t, nb, nm, 1.0, 3400, top=CH[nm][1][2] + 12)
            for m in CH[nm][1][1:]: self.add("choir", t, choir(m + 12, nb * BEAT + .1, .06, .15), .11)
            self.stabs(t, nb, nm, .5, (3, 6, 11))
            nt = CH[nm][1]
            for k in range(int(nb * 4)):
                self.add("ost", t + k * BEAT / 4, spic(nt[(0, 2, 1, 2, 3, 2, 1, 2)[k % 8]] + 12, .1, 3000), .26 if k % 4 == 0 else .18, -.45, .003)
                self.add("ost", t + k * BEAT / 4, pluck(nt[(4, 2, 3, 1, 4, 3, 2, 1)[k % 8]] + 24, 3600, .08), .14, .5 * (-1) ** (k // 2), .002)
            if i == 4 or (i % 4 == 0 and i): self.add("fx", t, crash(2.4), .40)
            if i < 4 * (len(bs) // 4) or len(bs) < 4:
                mel = THEME[j]
            elif nb >= 3.5:
                mel = [(0, 77, 1.5), (1.5, 74, .5), (2, 70, 1), (3, 74, 1)]
            else:
                mel = [(0, 76, nb / 2), (nb / 2, 79, nb / 2)]
            self.melody(mel, t, nb, .60, 0, 3300); self.melody(mel, t, nb, .28, 12, 2600, "strings")
        self.fill(t1, 1.0, .9)

    def discover(self, t0, t1):
        """Under water: no drums, dark swaying pad, the motif in pieces, then a shimmer as the ruin wakes."""
        L = t1 - t0
        self.add("hit", t0, filt(impact(1, 3.2, True, 34), "low", 600), .60)
        bs = bars(t0, t1); names = ["Bbmaj7", "Gm9", "Dm9", "Asus"]
        n = int((L + .3) * SR); t = np.arange(n) / SR; u = np.clip(t / L, 0, 1)
        for i, (tb, nb) in enumerate(bs):
            nm = names[i % 4] if i < len(bs) - 1 or len(bs) > 3 else names[i % 4]
            root, nt = CH[nm]; sec = nb * BEAT + .9; k = int(sec * SR); tk = np.arange(k) / SR
            open_ = (tb - t0) / L
            for m in nt:
                x = voice(m, sec, 420 + 900 * open_ ** 2 + 170 * np.sin(2 * np.pi * .5 * tk), 7, .2, .9,
                          pitch=.12 * np.sin(2 * np.pi * .7 * tk + m)) * env(k, .5, 9, 1, .9)[:, None]
                self.add("pad", tb, x, .20)
            self.add("sub", tb, sub(root, nb * BEAT, .2, .2), .40)
            if i >= len(bs) - 2:
                for m in nt[1:4]: self.add("choir", tb, choir(m + 12, sec, .7, .8, .8), .10 + .08 * open_)
        for b, m, p in ((1, 74, -.4), (2.5, 81, .4), (4, 79, -.2), (4.5, 77, .2), (8, 84, .4), (9.5, 82, -.3), (10, 81, 0), (12, 86, .3), (13, 88, -.3)):
            if b * BEAT < L - .5: self.add("bell", t0 + b * BEAT, bell(m, 3.0), .42, p)
        for _ in range(int(L * 5)):                               # bubbles
            q = rng.uniform(300, 1100); s = tt(rng.uniform(.04, .09))
            self.add("air", t0 + rng.uniform(.3, L - .4), np.sin(2 * np.pi * np.cumsum(q * (1 + 6 * s)) / SR) * np.sin(np.pi * s / s[-1]), .035, rng.uniform(-.8, .8))
        self.add("air", t0, sweep(noise(n), 300 + 150 * np.sin(2 * np.pi * .3 * t), "low", .8) * env(n, .6, 9, 1, .8)[:, None], .05)
        self.add("fx", t1 - min(2.5, L), reverse_crash(min(2.5, L)), .22)

    def timelapse(self, t0, t1):
        """The planet is eaten away: a bass line climbing by step, arpeggios doubling their speed, one long roll."""
        bs, L = bars(t0, t1), t1 - t0
        climb = ["Dm", "C/E", "F", "Gm"]
        names = [climb[min(3, i * 4 // max(1, len(bs) - 1))] for i in range(len(bs) - 1)] + ["A"]
        high = {"Dm": 74, "C/E": 76, "F": 77, "Gm": 79, "A": 81}
        self.hit(t0, .45, 2.2, True)
        for i, (t, nb) in enumerate(bs):
            u = (t - t0) / L; nm = names[i]; root, nt = CH[nm]
            self.chord(t, nb, nm, .55 + .45 * u, 1000 + 2600 * u, .05, .15); self.add("sub", t, sub(root, nb * BEAT - .02), .30 + .12 * u)
            for k in range(int(nb * 4)):
                w = (t + k * BEAT / 4 - t0) / L
                if k % 2 and w < .22: continue
                self.add("ost", t + k * BEAT / 4, pluck((nt + [nt[1] + 12, nt[2] + 12, nt[3] + 12])[k % 8] + 12, 1500 + 200 * int(w * 12), .08), .20 + .14 * w, .5 * (-1) ** k, .002)
                self.add("ost", t + k * BEAT / 4, spic(root + 24 + (0, 0, 8 if nm == "C/E" else 7, 0)[k % 4], .09, 1600), (.10 + .16 * w), -.2, .002)
            for b in np.arange(0, nb - .01, .5 if u > .62 else 1.0):
                if u > .15: self.kick(t + b * BEAT, .55 + .35 * u if b % 1 == 0 else .45)
                if u > .15: self.add("bass", t + b * BEAT, bassnote(root + 12, BEAT * .45, 700 + 700 * u), .40)
            if u > .35: self.hats(t, nb, .6 + .4 * u, 4, u > .6)
            for b in (0, 2.5): self.add("taiko", t + b * BEAT, taiko(60.0), .30 + .16 * u) if b < nb else None
            self.melody([(0, high[nm], nb)], t, nb, .20 + .20 * u, 0, 2400, "strings")
            if nb >= 3.5: self.melody(cell(*{"Dm": (62, True), "C/E": (60, False), "F": (65, False), "Gm": (67, True), "A": (69, False)}[nm]), t, nb, .26 + .2 * u, 0, 1500 + 1200 * u)
            else: self.melody([(0, 69, nb / 2), (nb / 2, 73, nb / 2)], t, nb, .48, 0, 2800)
            for m in nt[2:]:
                if u > .4: self.add("choir", t, choir(m + 12, nb * BEAT + .1, .15, .15), .09 + .05 * u)
        self.roll(t1 - min(5, L * .6), t1, .04, .44)
        self.add("fx", t1 - min(6, L), riser(min(6, L), 200, 8000, 2.4, True, 45), .52)

    def cannon(self, t0, t1):
        """Charging: clock, A pedal with its upper neighbour, one new light per step, pitch climbing to the cut."""
        stop = t1 - self.c["hush"]; L = stop - t0
        n = int(L * SR); u = np.linspace(0, 1, n); e = env(n, .02, 9, 1, .03)
        self.hit(t0, .70, 2.6, True, 33)
        self.add("sub", t0, sub(33, L, .02, .03)[:n] * (.55 + .45 * u), .40)
        for m, g in ((45, 1), (52, .7), (57, .8), (58, .35)):
            self.add("pad", t0, voice(m, L, 350 + 2400 * u ** 2, 7, .18, .85) * (e * (.35 + .65 * u))[:, None], .16)
        self.add("pad", t0, voice(57, L, 500 + 2200 * u ** 2, 3, .12, .5, pitch=24 * u ** 2) * (e * (.1 + .9 * u ** 1.5))[:, None], .22)
        steps = int(round(L / BEAT * 4))
        for k in range(steps):
            t = t0 + k * BEAT / 4; w = k / steps
            if t > stop - .06: break
            if k % 2 == 0: self.add("drum", t, tick(96 if k % 4 else 91), .24 + .14 * w, .25 if k % 4 else -.25)
            self.add("ost", t, spic(45 + (0, 0, 1, 0, 0, 0, -1, 0)[k % 8] + (12 if w > .66 else 0), .09, 1200 + 1800 * w), .22 + .16 * w, .3 * (-1) ** k, .002)
        lights = int(round(L / BEAT))
        for k in range(lights):                                   # one segment lights up per beat
            t = t0 + k * BEAT; w = k / lights
            m = 57 + (0, 1, 4, 7, 10, 12, 13, 16, 19, 22, 24, 25)[int(w * 12)]
            self.add("ost", t, pluck(m, 2600, .16), .34 + .10 * w, -.6 + 1.2 * w); self.add("ost", t, clank(m, .16), .14, -.6 + 1.2 * w)
            self.add("taiko", t, taiko(58.0), .30 + .22 * w)
            if w > .5: self.add("taiko", t + BEAT / 2, taiko(74.0), .24 + .22 * w)
        for k in range(8): self.add("drum", stop - (8 - k) * BEAT / 8, snare(), .06 + .03 * k)
        self.add("fx", t0, riser(L, 220, 7500, 2.6, True, 45), .55)

    def epic(self, t, nb, nm, mel, g=1.0, kicks=(0, 1.5, 2.5)):
        """One bar of full orchestra."""
        for b in kicks:
            if b < nb: self.kick(t + b * BEAT, 1.0 if b == 0 else .7, True)
        for b in np.arange(2, nb, 4): self.add("drum", t + b * BEAT, snare(True), .62)
        for b, f in ((0, 56), (.5, 84), (1, 66), (1.5, 84), (2, 56), (2.5, 84), (3, 72), (3.25, 84), (3.5, 96), (3.75, 110)):
            if b < nb: self.add("taiko", t + b * BEAT, taiko(float(f)), .42 if b % 1 == 0 else .28, .3 * (-1) ** int(b * 2))
        self.hats(t, nb, .7, 4, True)
        self.chord(t, nb, nm, 1.25 * g, 3800, .01, .12, CH[nm][1][2] + 12); self.add("sub", t, sub(CH[nm][0], nb * BEAT - .02), .48)
        for m in CH[nm][1][1:]: self.add("choir", t, choir(m + 12, nb * BEAT + .15, .03, .2), .17 * g)
        r = CH[nm][0] + (0 if CH[nm][0] > 33 else 12)
        for k in range(int(nb * 2)): self.add("bass", t + k * BEAT / 2, reese(r, BEAT / 2 * .95, 900), .44)
        for k in range(int(nb * 4)):
            self.add("ost", t + k * BEAT / 4, spic(CH[nm][1][(1, 2, 3, 2, 4, 3, 2, 3)[k % 8]] + 12, .1, 3200), .24, .45 * (-1) ** k, .003)
        self.melody(mel, t, nb, .60 * g, 0, 3500); self.melody(mel, t, nb, .26 * g, -12, 2200); self.melody(mel, t, nb, .30 * g, 12, 2800, "strings")

    def blast(self, t0, t1):
        """The shot: the biggest hit, then the motif with everything there is."""
        self.hit(t0, 1.45, 4.0)
        self.add("lead", t0, braam(38, 2.4, 2200), .60)
        for i, (t, nb) in enumerate(bars(t0, t1)):
            self.epic(t, nb, THEME_CH[i % 2], THEME[i % 2], 1.0)
        self.fill(t1, 1.0, .9)

    def finale(self, t0, t1):
        """Answer to the motif over VI and VII, second blow on its cue."""
        h = self.c["finale_hit"]
        self.hit(t0, .60, 2.4, root=34)
        for a, b, j in ((t0, h, 2), (h, t1, 3)):
            for i, (t, nb) in enumerate(bars(a, b)): self.epic(t, nb, THEME_CH[j], THEME[j] if i == 0 else [(0, THEME[j][-1][1], nb)], .95)
        self.fill(h, 1.0, .9)
        self.hit(h, 1.10, 3.0, root=24)
        self.roll(t1 - 1.0, t1, .10, .44); self.add("fx", t1 - 1.8, riser(1.8, 500, 8000, 2.2, True, 50), .36)

    def logo(self, t0, t1):
        """D major: the theme comes home; bells say the motif once more while the hall rings out."""
        L = t1 - t0
        self.hit(t0, 1.30, 4.2)
        self.add("lead", t0, braam(38, 3.0, 1800), .62)
        n = int(L * SR); t = np.arange(n) / SR; e = env(n, .008, 9, 1, .5) * np.exp(-t * .62)
        for m in (50, 57, 62, 66, 69, 74, 78):
            self.add("pad", t0, voice(m, L, 500 + 3000 * np.exp(-t * .8), 7, .16, .9) * e[:, None], .27)
        for m in (62, 66, 69, 74): self.add("choir", t0, choir(m, min(4.5, L), .05, 2.8), .24)
        self.add("sub", t0, sub(26, min(4.5, L), .01, 3.0), .36)
        for m in (62, 66, 69, 74): self.add("lead", t0, brass(m, 1.9, 2600, .01) * np.exp(-tt(1.9 + .16) * .9)[:, None], .46)
        for b, m, p in ((1, 74, -.4), (2, 81, .4), (3, 79, -.2), (3.5, 78, .2), (4, 85, .4), (5, 83, -.3), (5.5, 81, .1), (7, 86, 0)):
            if b * BEAT < L - 2: self.add("bell", t0 + b * BEAT, bell(m, 3.2), .42, p)

    # -- mix --------------------------------------------------------------------------------------------------
    def duck_curve(self, events, depth, rel, scale=True):
        g = np.ones(self.pad_n, np.float32)
        a = int(.004 * SR); n = int(rel * SR)
        shape = 1 - np.concatenate([np.linspace(0, 1, a), (.5 + .5 * np.cos(np.linspace(0, np.pi, n)))]) * depth
        for t, w in events:
            i = max(0, int(round(t * SR)) - a)
            s = 1 - (1 - shape) * (w if scale else 1)
            m = min(len(s), self.pad_n - i); g[i:i + m] = np.minimum(g[i:i + m], s[:m])
        return g[:, None]

    def mixdown(self, report=False):
        sends = [np.zeros((self.pad_n, 2), np.float32) for _ in range(3)]
        dry = np.zeros((self.pad_n, 2)); music = np.zeros((self.pad_n, 2))
        hp = {"pad": 130, "choir": 200, "ost": 140, "lead": 95, "bell": 250, "air": 150, "drum": 110, "fx": 120, "taiko": 45}
        for k, (hall, plate, space, dk, dh) in self.BUSES.items():
            x = self.b[k] * self.TRIM.get(k, 1.0)
            if k in hp: x = filt(x, "high", hp[k])
            if k == "drum": x = peak_eq(x, 6500, -2.0, .8)
            if k in ("bell", "ost"): x = x + self.delay(x, .16 if k == "ost" else .28)
            if dk: x = x * self.duck_curve(self.kicks, dk, .20)
            if dh: x = x * self.duck_curve(self.hits, dh, .55)
            self.b[k] = x
            for s, a in zip(sends, (hall, plate, space)):
                if a: s += (x * a).astype(np.float32)
            if k in ("pad", "choir", "ost", "lead"): music += x
            else: dry += x
        # presence: a touch less 2.5-4 kHz on all sustained sounds, clearly less where sound effects play
        music = peak_eq(music, 3200, -.8, .7)
        amt = np.zeros(self.pad_n); nx = dict(zip(SECTIONS, SECTIONS[1:] + ["end"]))
        for s in SFX_SECTIONS: amt[int(self.c[s] * SR):int(self.c[nx[s]] * SR)] = 1
        amt = uniform_filter1d(amt, int(.05 * SR))[:, None]
        music = music * (1 - amt) + peak_eq(music, 2600, -3.0, .6) * amt
        mix = dry + music
        for s, (sec, pre, bright, lo) in zip(sends, ((2.9, .024, 5200, 190), (1.1, .008, 7000, 260), (6.0, .045, 4200, 240))):
            mix += self.reverb(s, sec, pre, bright, lo)
        if report: self.report(mix)
        # near-silence before the two biggest hits: choke in 70 ms, then stay 46 dB down until the hit
        gate = np.zeros(self.pad_n)
        for h in ("implosion", "blast"):
            b = int(round(self.c[h] * SR)); a = b - int(self.c["hush"] * SR); r = int(.07 * SR)
            gate[a:b] = -46; gate[a - r:a] = -46 * np.linspace(0, 1, r) ** 1.3
        return (mix * db(gate)[:, None])[:self.n]

    @staticmethod
    def delay(x, g, sec=BEAT * .75):
        """Dotted eighth ping-pong, darker with every repeat."""
        y, tap = np.zeros_like(x), x
        for k in range(1, 5):
            tap = filt(tap, "low", 4200, 1)[:, ::-1] * (g if k == 1 else .45); d = int(k * sec * SR)
            y[d:] += tap[:-d]
        return y

    @staticmethod
    def reverb(x, sec, pre, bright, lo):
        """Convolution with shaped noise: highs die first, soft onset, nothing below lo."""
        n = int(sec * 1.15 * SR); t = np.arange(n) / SR; ir = np.zeros((n, 2))
        edges = [lo, 500, 1400, 3500, bright + 2500]
        for k, (a, b) in enumerate(zip(edges, edges[1:])):
            ir += filt(noise(n), "band", [a, b]) * np.exp(-6.9 * t / (sec * (1, .95, .72, .45)[k]))[:, None]
        ir *= np.clip(t / .015, 0, 1)[:, None]
        F = np.abs(np.fft.rfft(ir, axis=0)) ** 2; fr = np.fft.rfftfreq(n, 1 / SR)
        ir /= np.sqrt(F[(fr > lo) & (fr < 2000)].mean(0))         # a send of 1 returns as loud as it went in
        d = int(pre * SR)
        out = np.stack([fftconvolve(x[:, c], ir[:, c])[:len(x)] for c in (0, 1)], 1)
        return np.concatenate([np.zeros((d, 2)), out[:-d]])

    def report(self, mix):
        ed = [self.c[s] for s in SECTIONS] + [self.c["end"]]
        print("LUFS-like level per bus and section (pre-master)")
        print(f"{'':12}" + "".join(f"{k:>7}" for k in self.BUSES) + "    mix")
        kw = {k: kweight(np.asarray(v, float)) for k, v in self.b.items()}; kw["mix"] = kweight(mix)
        for s, a, b in zip(SECTIONS, ed, ed[1:]):
            print(f"{s:12}" + "".join(f"{-.691 + 10 * np.log10((v[int(a * SR):int(b * SR)] ** 2).mean(0).sum() + 1e-9):7.1f}" for v in kw.values()))


# ------------------------------------------------------------------------------------------------------ mastering
def kweight(x):
    """BS.1770 K-weighting (coefficients for 48 kHz)."""
    x = lfilter([1.53512485958697, -2.69169618940638, 1.19839281085285], [1, -1.69065929318241, .73248077421585], x, axis=0)
    return lfilter([1, -2, 1], [1, -1.99004745483398, .99007225036621], x, axis=0)


def block_loudness(x, win=.4, hop=.1):
    p = np.concatenate([np.zeros((1, 2)), np.cumsum(kweight(x) ** 2, 0)])
    s = np.arange(0, len(x) - int(win * SR) + 1, int(hop * SR))
    return -.691 + 10 * np.log10(((p[s + int(win * SR)] - p[s]) / int(win * SR)).sum(1) + 1e-12)


def integrated_lufs(x):
    """BS.1770-4: 400 ms blocks, 75 % overlap, absolute gate -70 LUFS, relative gate -10 LU."""
    mean = lambda v: 10 * np.log10(np.mean(10 ** (v / 10)))
    l = block_loudness(x); l = l[l > -70]
    return mean(l[l > mean(l) - 10])


def true_peak(x):
    return np.abs(resample_poly(x, 4, 1, axis=0)).max()


def follow(level_db, att, rel):
    """Gain computer smoothing on 1 ms steps."""
    a, r, y, out = np.exp(-.001 / att), np.exp(-.001 / rel), 0.0, np.empty(len(level_db))
    for i, v in enumerate(level_db):
        k = a if v < y else r
        y = v + (y - v) * k; out[i] = y
    return out


def apply_gain(x, g_db, H=48):
    return x * db(np.interp(np.arange(len(x)), np.arange(len(g_db)) * H + H / 2, g_db))[:, None]


def glue(x, thr=-20.0, ratio=1.7, H=48):
    """Slow stereo-linked bus compressor. It listens above 90 Hz, so that the sub does not pump the mix."""
    d = filt(x, "high", 90); m = len(x) // H
    lv = 10 * np.log10(uniform_filter1d((d[:m * H] ** 2).reshape(m, -1).mean(1), 12) + 1e-10)
    over = np.clip(lv - thr + 3, 0, None); over = np.where(over < 6, over ** 2 / 12, over - 3)
    return apply_gain(x, follow(-over * (1 - 1 / ratio), .025, .22))


def limiter(x, ceiling, H=48):
    """Look-ahead limiter on the 4x oversampled peak."""
    m = int(np.ceil(len(x) / H))
    up = np.abs(resample_poly(x, 4, 1, axis=0)).max(1); up = np.concatenate([up, np.zeros(m * H * 4 - len(up))])
    pk = 20 * np.log10(up.reshape(m, -1).max(1) + 1e-9)
    need = minimum_filter1d(np.minimum(0, ceiling - pk), 5)
    g = np.minimum(follow(need, 1e-5, .09), 0)
    return apply_gain(x, uniform_filter1d(np.minimum(g, need), 3))


def soft_clip(x, knee=.72):
    """Linear up to the knee, then rounds towards 1; four times oversampled against aliasing."""
    u = resample_poly(x, 4, 1, axis=0); a = np.abs(u)
    u = np.where(a > knee, np.sign(u) * (knee + (1 - knee) * np.tanh((a - knee) / (1 - knee))), u)
    return resample_poly(u, 1, 4, axis=0)[:len(x)]


def envelope_db(x, H=480):
    """Peak per 10 ms in dB."""
    m = len(x) // H
    return 20 * np.log10(np.abs(x[:m * H]).reshape(m, -1).max(1) + 1e-6)


def master(x, trace=None):
    """trace: optional dict that receives the gain reduction (dB) of the glue compressor and of clip + limiter."""
    x = filt(x, "high", 26)
    mid, side = x.mean(1), (x[:, 0] - x[:, 1]) / 2
    side = 1.45 * filt(side, "high", 140)                         # mono below 140 Hz, wider above
    x = np.stack([mid + side, mid - side], 1)
    x = x * db(-17 - integrated_lufs(x))
    g = glue(x)
    if trace is not None: trace["glue"] = envelope_db(g) - envelope_db(x)
    x = g
    x = peak_eq(peak_eq(x, 280, -1.5, .8), 9000, 2.5, .5)
    x = filt(x, "low", 17500, 1)
    pre = db(TARGET_LUFS - integrated_lufs(x))
    for _ in range(5):                                            # drive until the limited signal hits the target
        y = limiter(soft_clip(x * pre), CEILING_DB)
        e = TARGET_LUFS - integrated_lufs(y)
        if abs(e) < .05: break
        pre *= db(e)
    if trace is not None: trace["limit"] = envelope_db(y) - envelope_db(x * pre)
    return y


def write_wav(path, x, bits=16):
    x = x + (rng.random(x.shape) - rng.random(x.shape)) / 2 ** (bits - 1) * (np.abs(x).max(1, keepdims=True) > 1e-6)   # TPDF dither
    full = 2 ** (bits - 1) - 1
    i = np.clip(np.round(x * full), -full, full).astype("<i4")
    raw = i.astype("<i2").tobytes() if bits == 16 else i.view(np.uint8).reshape(-1, 4)[:, :3].tobytes()
    with wave.open(path, "wb") as w:
        w.setnchannels(2); w.setsampwidth(bits // 8); w.setframerate(SR); w.writeframes(raw)


def main():
    ap = argparse.ArgumentParser(description="Planet Harvest trailer score")
    ap.add_argument("out"); ap.add_argument("--cues"); ap.add_argument("--bits", type=int, choices=(16, 24), default=16)
    ap.add_argument("--balance", action="store_true", help="print the level of every bus per section")
    a = ap.parse_args()
    s = Score(load_cues(a.cues)); s.compose()
    trace = {}
    y = master(s.mixdown(a.balance), trace)
    if a.balance:
        ed = [s.c[k] for k in SECTIONS] + [s.c["end"]]
        print("gain reduction at the peaks, mean / most (dB)")
        for k, t0, t1 in zip(SECTIONS, ed, ed[1:]):
            print(f"{k:12}" + "   ".join(f"{q} {v[int(t0 * 100):int(t1 * 100)].mean():5.1f} /{v[int(t0 * 100):int(t1 * 100)].min():6.1f}" for q, v in trace.items()))
    f = int(2.2 * SR)                                             # last seconds fade to true zero
    y[-f:] *= (np.cos(np.linspace(0, np.pi / 2, f)) ** 2)[:, None]; y[-int(.02 * SR):] = 0
    write_wav(a.out, y, a.bits)
    print(f"{a.out}: {len(y) / SR:.2f} s, {integrated_lufs(y):.2f} LUFS, {20 * np.log10(true_peak(y)):.2f} dBTP")


if __name__ == "__main__":
    main()
