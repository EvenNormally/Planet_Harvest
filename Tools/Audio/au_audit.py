"""Planet Harvest · sound kit: finishing a recipe's signal, measuring it, and the audit that gates --install.

finish()  brings every sound to the same technical state (no rumble or DC, clean ends, peak at PEAK).
measure() describes it in numbers (the sheet and the game's mix use them).
audit()   lists what is wrong; an empty list lets the file into the project.
"""
import numpy as np
import au_core as au

SR = au.SR
PEAK = -3.0


def finish(x, entry):
    """Recipe output → file content. Loops are treated as periodic (their seam is kept), single sounds get clean ends."""
    x = np.asarray(x, dtype=float)
    if not np.all(np.isfinite(x)):
        raise ValueError("signal has NaN or infinite samples")
    if x.ndim == 2 and x.shape[1] == 1:
        x = x[:, 0]
    loop = entry["a"] == "L"
    if loop:
        spectrum = np.fft.rfft(x, axis=0)
        f = np.fft.rfftfreq(len(x), 1 / SR)
        keep = (f / 22.0) ** 2 / np.sqrt(1 + (f / 22.0) ** 4)
        x = np.fft.irfft(spectrum * (keep if x.ndim == 1 else keep[:, None]), len(x), axis=0)
    else:
        x = au.highpass(x, 22.0)
        level = np.abs(au.mono(x))
        top = level.max()
        if top > 1e-9:
            loud = np.nonzero(level > top * au.db(-50))[0]
            quiet = np.nonzero(level > top * au.db(-66))[0]
            x = x[max(loud[0] - int(0.001 * SR), 0): min(quiet[-1] + int(0.012 * SR), len(x))]
        x = au.fade(x, 0.0006, min(0.010, len(x) / SR / 4))
    return au.normalize(x, PEAK)


def measure(x, entry):
    """Numbers that describe a finished sound."""
    m = au.mono(x)
    level = np.abs(m)
    top = max(level.max(), 1e-12)
    env = au.follow(m, 0.001, 0.02)
    peak_at = int(np.argmax(env))
    loud = np.nonzero(level > top * au.db(-40))[0]
    lead = loud[0] / SR if len(loud) else 0.0
    start = np.nonzero(env > env.max() * 0.1)[0]
    high = np.nonzero(env > env.max() * 0.9)[0]
    attack = (high[0] - start[0]) / SR if len(start) and len(high) else 0.0
    after = np.nonzero(env[peak_at:] < env.max() * au.db(-30))[0]
    fall = after[0] / SR if len(after) else (len(m) - peak_at) / SR
    spectrum = np.abs(np.fft.rfft(m)) ** 2
    f = np.fft.rfftfreq(len(m), 1 / SR)
    total = max(spectrum.sum(), 1e-20)
    bands = [(0, 120), (120, 500), (500, 2000), (2000, 6000), (6000, 22050)]
    return {
        "sekunden": round(len(m) / SR, 4),
        "spitze": round(au.peak_db(x), 2),
        "rms": round(au.rms_db(x), 2),
        "laut": round(au.loudness(x), 2),
        "vorlauf_ms": round(float(lead) * 1000, 1),
        "anstieg_ms": round(float(attack) * 1000, 1),
        "abfall_ms": round(float(fall) * 1000, 1),
        "schwerpunkt_hz": int(round(float((spectrum * f).sum() / total))),
        "baender": [round(float(10 * np.log10(max(spectrum[(f >= a) & (f < b)].sum() / total, 1e-9))), 1) for a, b in bands],
    }


def _frames(m, seconds=0.010):
    k = int(seconds * SR)
    usable = len(m) // k * k
    return 10 * np.log10(np.maximum((m[:usable].reshape(-1, k) ** 2).mean(axis=1), 1e-12))


def audit(x, entry, numbers):
    """Findings for one finished file (list of texts, empty = fine)."""
    found = []
    loop = entry["a"] == "L"
    m = au.mono(x)
    wide = x.ndim == 2
    if wide != bool(entry.get("stereo", False)):
        found.append("Kanäle: Katalog verlangt " + ("stereo" if entry.get("stereo") else "mono"))
    low, high = entry["s"]
    seconds = len(m) / SR
    if "exakt" in entry:
        if abs(seconds - entry["exakt"]) > 0.002:
            found.append(f"Länge {seconds:.3f} s, verlangt genau {entry['exakt']} s")
    elif not low * 0.9 <= seconds <= high * 1.1:
        found.append(f"Länge {seconds:.2f} s außerhalb {low}–{high} s")
    if numbers["spitze"] > -0.9:
        found.append(f"Spitze {numbers['spitze']} dBFS zu hoch")
    if abs(m.mean()) > 0.004:
        found.append("Gleichanteil")
    if numbers["laut"] < -50:
        found.append(f"fast still (laut {numbers['laut']} dB)")
    if wide:
        both = np.sqrt(np.mean(x ** 2))
        if np.sqrt(np.mean(m ** 2)) < both * au.db(-6):
            found.append("stereo löscht sich in Mono aus")
    if loop:
        step = abs(float(m[0] - m[-1]))
        usual = float(np.percentile(np.abs(np.diff(m)), 99.5))
        if step > 1.5 * usual + 1e-3:
            found.append(f"Schleifennaht: Sprung {step:.4f} (üblich {usual:.4f})")
        turned = np.roll(m, len(m) // 2)
        frames = _frames(turned)
        jumps = np.abs(np.diff(frames))
        at = len(frames) // 2
        seam = float(jumps[max(at - 2, 0): at + 2].max()) if len(jumps) > 4 else 0.0
        allowed = max(6.0, float(np.percentile(jumps, 99)) + 3.0)
        if seam > allowed:
            found.append(f"Schleifennaht: Pegelsprung {seam:.1f} dB (erlaubt {allowed:.1f})")
    else:
        if numbers["vorlauf_ms"] > 12 and not entry.get("vorlauf"):
            found.append(f"Vorlauf {numbers['vorlauf_ms']} ms (Klang setzt zu spät ein)")
        k = int(0.03 * SR)
        if len(m) > 4 * k:
            tail = np.sqrt(np.mean(m[-2 * k:-k] ** 2))
            if tail > np.abs(m).max() * au.db(-30):
                found.append("Ende abgeschnitten (klingt nicht aus)")
    return found


def audit_variants(signals, numbers):
    """Findings across the variants of one sound: equally loud, but not the same sound twice."""
    found = []
    if len(signals) < 2:
        return found
    loud = [n["laut"] for n in numbers]
    if max(loud) - min(loud) > 2.5:
        found.append(f"Varianten verschieden laut ({min(loud)} … {max(loud)} dB)")
    for i in range(len(signals)):
        for j in range(i + 1, len(signals)):
            a, b = au.mono(signals[i]), au.mono(signals[j])
            n = min(len(a), len(b))
            size = 1 << int(np.ceil(np.log2(2 * n)))
            cross = np.fft.irfft(np.fft.rfft(a[:n], size) * np.conj(np.fft.rfft(b[:n], size)), size)
            score = np.abs(cross).max() / max(np.sqrt(np.sum(a[:n] ** 2) * np.sum(b[:n] ** 2)), 1e-12)
            if score > 0.97:
                found.append(f"Varianten {i + 1} und {j + 1} sind praktisch gleich ({score:.2f})")
    return found


def audit_raw(x, sources):
    """A recording must not be shipped as it is."""
    if len(sources) != 1:
        return []
    try:
        raw = au.trim(au.source(sources[0]))
    except Exception:
        return []
    a, b = au.mono(x), raw
    if abs(len(a) - len(b)) > 0.08 * max(len(a), len(b)):
        return []
    n = min(len(a), len(b))
    size = 1 << int(np.ceil(np.log2(2 * n)))
    cross = np.fft.irfft(np.fft.rfft(a[:n], size) * np.conj(np.fft.rfft(b[:n], size)), size)
    score = np.abs(cross).max() / max(np.sqrt(np.sum(a[:n] ** 2) * np.sum(b[:n] ** 2)), 1e-12)
    return [f"Aufnahme {sources[0]} praktisch roh übernommen ({score:.2f})"] if score > 0.97 else []
