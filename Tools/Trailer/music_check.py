"""Measures the trailer score, because nobody in this pipeline can listen to it.

    music_check.py OUT.wav [--cues cues.json]

Prints duration, loudness (own BS.1770 meter), true peak, crest factor, stereo and spectral balance per section, checks
the assertions, and writes OUT_spectrogram.png and OUT_loudness.png next to the WAV. Exit code 1 if a check fails.
Use the same cues file as for the render.
"""
import argparse, os, sys, wave
import numpy as np
from PIL import Image, ImageDraw
from scipy.signal import butter, sosfiltfilt, stft, resample_poly, bilinear, lfilter

sys.dont_write_bytecode = True                       # no __pycache__ in the repository
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from music import SECTIONS, TARGET_LUFS, load_cues          # cue table only; the meter below is independent

OCTAVES = [31.5, 63, 125, 250, 500, 1000, 2000, 4000, 8000, 16000]


def read_wav(path):
    with wave.open(path, "rb") as w:
        sr, ch, wd, n = w.getframerate(), w.getnchannels(), w.getsampwidth(), w.getnframes()
        raw = np.frombuffer(w.readframes(n), np.uint8)
    if wd == 2:
        x = raw.view("<i2") / 32768
    else:
        b = raw.reshape(-1, 3).astype(np.int32); v = b[:, 0] | b[:, 1] << 8 | b[:, 2] << 16
        x = np.where(v >= 1 << 23, v - (1 << 24), v) / (1 << 23)
    return x.reshape(-1, ch), sr, wd * 8


def kweight(x, sr):
    """BS.1770 weighting from its analogue prototype (shelf +4 dB at 1682 Hz, high-pass at 38 Hz)."""
    w, q, vh = 2 * sr * np.tan(np.pi * 1681.9744509555319 / sr), .7071752369554196, 10 ** (3.99984385397 / 20)
    vb = vh ** .4996667741545416
    b, a = bilinear([vh, vb * w / q, w * w], [1, w / q, w * w], sr); x = lfilter(b, a, x, axis=0)
    w, q = 2 * sr * np.tan(np.pi * 38.13547087602444 / sr), .5003270373238773
    b, a = bilinear([1, 0, 0], [1, w / q, w * w], sr)
    return lfilter(b / b[0], a, x, axis=0)            # the standard leaves the high-pass numerator at 1, -2, 1


def lufs(p):
    """p: mean square per channel."""
    return -.691 + 10 * np.log10(np.sum(p, -1) + 1e-12)


def windows(k, sr, win, hop):
    c = np.concatenate([np.zeros((1, k.shape[1])), np.cumsum(k ** 2, 0)])
    s = np.arange(0, len(k) - int(win * sr) + 1, int(hop * sr))
    return s / sr, lufs((c[s + int(win * sr)] - c[s]) / int(win * sr))


def integrated(k, sr):
    l = windows(k, sr, .4, .1)[1]; l = l[l > -70]
    if not len(l): return -99.0
    m = lambda v: 10 * np.log10(np.mean(10 ** (v / 10)))
    return m(l[l > m(l) - 10])


def onset(x, sr, t, reach=.06):
    """Time and strength (dB) of the sharpest broadband rise near t; analysed in three zero-phase bands."""
    pad = .25; a = max(0, int((t - pad) * sr)); seg = x[a:int((t + pad) * sr)].mean(1)
    lead = int(pad * sr) - (int(t * sr) - a)
    seg = np.concatenate([np.zeros(lead), seg])
    hop = sr // 2000; score = 0
    for (lo, hi), w in (((35, 250), .016), ((250, 2000), .008), ((2000, 9000), .006)):
        y = sosfiltfilt(butter(2, [lo / (sr / 2), hi / (sr / 2)], "band", output="sos"), seg) ** 2
        c = np.concatenate([[0], np.cumsum(y)]); n = int(w * sr); i = np.arange(int(.05 * sr), len(seg) - int(.05 * sr), hop)
        rise = 10 * np.log10((c[i + n] - c[i] + n * 1e-9) / (c[i] - c[i - n] + n * 1e-9))
        score = score + np.clip(rise, 0, 30) / 3
    tm = i / sr - pad; ok = np.abs(tm) <= reach; k = np.argmax(np.where(ok, score, -1))
    return tm[k], score[k]


def rms_db(x): return 10 * np.log10(np.mean(x ** 2) + 1e-12)


# ------------------------------------------------------------------------------------------------------- pictures
def colour(v):
    """0..1 -> dark blue, violet, orange, pale yellow (monotonic in lightness)."""
    stops = np.array([[8, 10, 26], [60, 28, 100], [170, 50, 95], [240, 130, 50], [255, 240, 190]], float)
    p = np.clip(v, 0, 1) * 4; i = np.minimum(p.astype(int), 3); f = (p - i)[..., None]
    return (stops[i] * (1 - f) + stops[i + 1] * f).astype(np.uint8)


def frame(W, H, title, c, dur, x0, x1, y0, y1):
    im = Image.new("RGB", (W, H), (16, 18, 24)); d = ImageDraw.Draw(im); d.text((x0, 8), title, fill=(235, 235, 235))
    return im, d


def sections_overlay(d, c, px, y0, y1, hits):
    for i, s in enumerate(SECTIONS):
        d.line([(px(c[s]), y0), (px(c[s]), y1)], fill=(150, 160, 180)); d.text((px(c[s]) + 3, y0 - 13 - 11 * (i % 2)), s, fill=(220, 220, 225))
    for t in hits: d.polygon([(px(t) - 4, y1 + 1), (px(t) + 4, y1 + 1), (px(t), y1 - 7)], fill=(255, 210, 80))
    for t in range(0, int(c["end"]) + 1, 5): d.text((px(t) - 6, y1 + 6), str(t), fill=(170, 170, 175))


def draw_spectrogram(x, sr, c, hits, path):
    W, H, x0, x1, y0, y1 = 1900, 760, 50, 1880, 50, 730
    f, t, z = stft(x.mean(1), sr, nperseg=8192, noverlap=8192 - 2048); p = 20 * np.log10(np.abs(z) + 1e-7)
    fy = np.geomspace(20000, 25, y1 - y0); ix = np.clip(np.searchsorted(t, np.linspace(0, c["end"], x1 - x0)), 0, len(t) - 1)
    img = p[np.clip(np.round(fy / f[1]).astype(int), 1, len(f) - 1)][:, ix] + 3 * np.log2(fy / 1000)[:, None]   # +3 dB/oct tilt
    im, d = frame(W, H, "Spectrogram (mid, +3 dB/oct tilt, -95..-25 dB)", c, c["end"], x0, x1, y0, y1)
    im.paste(Image.fromarray(colour((img + 95) / 70)), (x0, y0))
    px = lambda s: x0 + s / c["end"] * (x1 - x0); sections_overlay(d, c, px, y0, y1, hits)
    for q in (30, 60, 125, 250, 500, 1000, 2000, 4000, 8000, 16000):
        d.text((6, np.argmin(np.abs(fy - q)) + y0 - 5), f"{q if q < 1000 else str(q // 1000) + 'k'}", fill=(200, 200, 200))
    im.save(path)


def draw_loudness(k, x, sr, c, hits, path):
    W, H, x0, x1, y0, y1 = 1900, 620, 50, 1880, 50, 590
    im, d = frame(W, H, "Loudness: momentary 400 ms (blue), short-term 3 s (yellow), waveform peak (grey)", c, c["end"], x0, x1, y0, y1)
    px = lambda s: x0 + s / c["end"] * (x1 - x0); py = lambda l: y0 + (np.clip(l, -50, 0) / -50) * (y1 - y0)
    for l in range(-50, 1, 10): d.line([(x0, py(l)), (x1, py(l))], fill=(45, 48, 58)); d.text((14, py(l) - 6), str(l), fill=(190, 190, 190))
    d.line([(x0, py(TARGET_LUFS)), (x1, py(TARGET_LUFS))], fill=(80, 130, 80))
    e = np.linspace(0, len(x), x1 - x0 + 1).astype(int); pk = [np.abs(x[a:b]).max() if b > a else 0 for a, b in zip(e, e[1:])]
    for i, v in enumerate(pk): d.line([(x0 + i, y1), (x0 + i, py(20 * np.log10(v + 1e-9)))], fill=(38, 41, 50))
    sections_overlay(d, c, px, y0, y1, hits)
    for win, col in ((.4, (90, 170, 255)), (3.0, (255, 200, 70))):
        t, l = windows(k, sr, win, .05); d.line([(px(a + win / 2), py(b)) for a, b in zip(t, l)], fill=col, width=2)
    im.save(path)


# ----------------------------------------------------------------------------------------------------------- main
def main():
    ap = argparse.ArgumentParser(); ap.add_argument("wav"); ap.add_argument("--cues"); a = ap.parse_args()
    c = load_cues(a.cues); x, sr, bits = read_wav(a.wav); k = kweight(x, sr); fails = []

    def check(ok, text):
        print(("  ok    " if ok else "  FAIL  ") + text)
        if not ok: fails.append(text)

    # meter self-test: a 997 Hz sine at 0 dBFS in one channel must read -3.01 LUFS
    s = np.zeros((sr * 3, 2)); s[:, 0] = np.sin(2 * np.pi * 997 * np.arange(sr * 3) / sr); ref = integrated(kweight(s, sr), sr)
    I = integrated(k, sr); pk = 20 * np.log10(np.abs(x).max()); tp = 20 * np.log10(np.abs(resample_poly(x, 4, 1, axis=0)).max())
    dc = x.mean(0)
    print(f"{a.wav}: {len(x) / sr:.3f} s, {sr} Hz, {bits} bit, {x.shape[1]} ch   (meter self-test {ref:.2f}, must be -3.01)")
    print(f"integrated {I:.2f} LUFS | sample peak {pk:.2f} dBFS | true peak {tp:.2f} dBTP | crest {pk - rms_db(x):.1f} dB | DC {dc[0]:+.1e} {dc[1]:+.1e}")
    _, sec = windows(k, sr, 1.0, 1.0)
    print("\nloudness per second (LUFS, 1 s windows)")
    for i in range(0, len(sec), 10): print(f"  {i:3d} s " + "".join(f"{v:7.1f}" for v in sec[i:i + 10]))

    ed = [c[s] for s in SECTIONS] + [c["end"]]; L = {}
    print("\nsection       from    to   LUFS  crest  corr  mono-loss | octave bands, dB relative to the section's total\n" + " " * 58 + "".join(f"{o:>7g}" for o in OCTAVES))
    corr, harsh = {}, {}
    for s, t0, t1 in zip(SECTIONS, ed, ed[1:]):
        g = x[int(t0 * sr):int(t1 * sr)]; kg = k[int(t0 * sr):int(t1 * sr)]; L[s] = lufs((kg ** 2).mean(0))
        corr[s] = np.corrcoef(g.T)[0, 1]; mono = lufs(np.repeat((kg.mean(1, keepdims=True) ** 2).mean(0), 2)) - L[s]
        F = (np.abs(np.fft.rfft(g, axis=0)) ** 2).sum(1); fr = np.fft.rfftfreq(len(g), 1 / sr)
        bands = [10 * np.log10(F[(fr >= o / 2 ** .5) & (fr < o * 2 ** .5)].sum() / F.sum() + 1e-9) for o in OCTAVES]
        harsh[s] = 10 * np.log10(F[(fr > 2500) & (fr < 5000)].sum() / F.sum() + 1e-9)
        print(f"{s:12}{t0:6.1f}{t1:6.1f}{L[s]:7.1f}{20 * np.log10(np.abs(g).max()) - rms_db(g):7.1f}{corr[s]:6.2f}{mono:9.1f}  | " + "".join(f"{b:7.1f}" for b in bands))

    hits = [c["friends"], c["drop"], c["dynamite"], c["implosion"], c["machines"], *c["machine_cuts"], c["race"], c["automation"],
            c["timelapse"], c["cannon"], c["blast"], c["finale"], c["finale_hit"], c["logo"]]
    print("\nchecks")
    check(abs(ref + 3.01) < .05, "loudness meter reads the reference tone correctly")
    check(abs(len(x) / sr - c["end"]) < .001, "duration equals the end cue")
    check(np.abs(x).max() < 1 and tp <= -1.0, f"no clipping, true peak {tp:.2f} <= -1 dBTP")
    check(abs(I - TARGET_LUFS) <= 1, f"integrated {I:.2f} within 1 LU of {TARGET_LUFS}")
    check(np.abs(dc).max() < 1e-3, "no DC offset")
    for h in ("implosion", "blast"):
        q = x[int((c[h] - c["hush"]) * sr):int(c[h] * sr)]; m = max(rms_db(q[i:i + sr // 100]) for i in range(0, len(q) - sr // 100, sr // 200))
        check(m < -40, f"silence {c[h] - c['hush']:.2f}-{c[h]:.2f} s: loudest 10 ms {m:.1f} dBFS < -40")
    for h in hits:
        dt, st = onset(x, sr, h); check(abs(dt) <= .010 and st > 3, f"hit {h:5.2f} s: onset {dt * 1000:+5.1f} ms, rise {st:4.1f} dB")
    check(L["drop"] > L["friends"] + 3, f"drop {L['drop']:.1f} > friends {L['friends']:.1f}")
    check(L["automation"] >= L["drop"], f"automation {L['automation']:.1f} >= drop {L['drop']:.1f}")
    check(L["discover"] < L["automation"] - 6, f"discover {L['discover']:.1f} at least 6 LU below automation")
    check(L["blast"] == max(L.values()), f"blast {L['blast']:.1f} is the loudest section")
    t, st1 = windows(k, sr, 1.0, .05); pt = t[np.argmax(st1)]
    check(c["blast"] - .05 <= pt < c["finale"], f"loudest second starts at {pt:.2f} s, inside blast")
    check(min(corr.values()) > .2, f"mono-compatible: lowest correlation {min(corr.values()):.2f}")
    w = max(harsh, key=harsh.get); check(harsh[w] < -13, f"no harshness: 2.5-5 kHz at most {harsh[w]:.1f} dB of a section ({w})")
    check(rms_db(x[-int(.05 * sr):]) < -70, "silent at the end")
    base = os.path.splitext(a.wav)[0]
    draw_spectrogram(x, sr, c, hits, base + "_spectrogram.png"); draw_loudness(k, x, sr, c, hits, base + "_loudness.png")
    print(f"\n{base}_spectrogram.png\n{base}_loudness.png\n" + (f"{len(fails)} CHECK(S) FAILED" if fails else "all checks passed"))
    sys.exit(bool(fails))


if __name__ == "__main__":
    main()
