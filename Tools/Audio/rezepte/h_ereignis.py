"""Planet Harvest · sound recipes: what the station and the big events share (used by r_station.py and r_ereignis.py).

Voices: glass() is the alien bell (glassy, a little detuned), ensemble() the warm human chord, servo() a small geared motor.
Matter: piece() cuts one clean hit out of a recording, scatter() throws many of them over time.
Shape: exact() gives a sound its contract length, still() a floor that keeps finish() from trimming it.
"""
from au_core import *

# Ratio, level and half-life share of the partials of a struck glass vessel (inharmonic, the upper ones die first).
GLASS = [(1.0, 1.0, 1.0), (2.004, 0.42, 0.62), (2.76, 0.26, 0.42), (4.09, 0.15, 0.30), (5.43, 0.09, 0.22), (7.2, 0.05, 0.14)]


def note(name):
    """'D4', 'F#5' → hertz (A4 = 440)."""
    steps = {"C": -9, "C#": -8, "D": -7, "Eb": -6, "E": -5, "F": -4, "F#": -3, "G": -2, "G#": -1, "A": 0, "Bb": 1, "B": 2}
    return 440.0 * 2 ** ((steps[name[:-1]] + 12 * (int(name[-1]) - 4)) / 12)


def glass(hertz, seconds, rnd, half=0.6, bright=1.0, soft=0.004, beat=3.5, wobble=0.0, wobble_hz=5.0):
    """Alien bell. Every partial is a pair a few cents apart, so the tone breathes. half = half-life of the lowest partial,
    soft = attack (s), bright < 1 dulls the upper partials, wobble = pitch sway in cents (water)."""
    t = times(seconds)
    sway = 2 ** (wobble * np.sin(2 * np.pi * wobble_hz * t + rnd.uniform(0, 6.28)) / 1200) if wobble else np.ones(len(t))
    cycles = np.cumsum(sway) / SR
    out = np.zeros(len(t))
    for ratio, level, share in GLASS:
        f = hertz * ratio
        if f > 14000:
            continue
        for side in (-1, 1):
            shift = 2 ** (side * (beat + rnd.uniform(0, 1.5)) / 1200)
            out += 0.5 * level * bright ** np.log2(ratio) * np.sin(2 * np.pi * f * shift * cycles + rnd.uniform(0, 6.28)) \
                * 0.5 ** (t / (half * share))
    return out * (1 - np.exp(-t / soft)) * smooth((seconds - t) / (0.15 * seconds))


def ensemble(hertz, seconds, rnd, level, voices=5, cents=8.0, cutoff=1500.0, steep=1.0, vibrato=6.0, count=16, rate=5.1):
    """Warm chord voice (strings, soft brass): several players, each a harmonic series with its own drift and a vibrato that
    sets in late. `cutoff` (number or array, hertz) is where the overtones fade: raise it and the sound opens like brass."""
    n, t = n_of(seconds), times(seconds)
    cut_at = _wide(cutoff, n)
    base = _wide(hertz, n)
    late = np.clip(t / 1.2 - 0.35, 0, 1)
    out = np.zeros(n)
    for k in range(voices):
        shift = cents * ((k / max(voices - 1, 1)) * 2 - 1) + rnd.uniform(-1.5, 1.5)
        drift = 2.5 * np.sin(2 * np.pi * rnd.uniform(0.11, 0.33) * t + rnd.uniform(0, 6.28))
        shake = vibrato * late * np.sin(2 * np.pi * rate * rnd.uniform(0.93, 1.07) * t + rnd.uniform(0, 6.28))
        f = base * 2 ** ((shift + drift + shake) / 1200)
        phase = 2 * np.pi * np.cumsum(f) / SR
        swell = 1 + 0.12 * np.sin(2 * np.pi * rnd.uniform(0.2, 0.6) * t + rnd.uniform(0, 6.28))
        voice = np.zeros(n)
        for h in range(1, count + 1):
            if h * base.min() > 9000:
                break
            voice += h ** -steep * np.exp(-(h - 1) * base / cut_at) * np.sin(h * phase + rnd.uniform(0, 6.28))
        out += voice * swell
    return out * _wide(level, n) / np.sqrt(voices)


def _wide(value, n):
    if np.isscalar(value):
        return np.full(n, float(value))
    value = np.asarray(value, dtype=float)
    return value if len(value) == n else np.interp(np.linspace(0, 1, n), np.linspace(0, 1, len(value)), value)


def servo(seconds, rnd, low, high, start=0.0, end=None, teeth=11, rough=0.25):
    """Small geared motor that travels once: it speeds up, runs, slows down (hertz from low to high and back). Winding tone,
    gear mesh a few harmonics above it, brush noise, all following the speed."""
    end = seconds if end is None else end
    t = times(seconds)
    u = np.clip((t - start) / (end - start), 0, 1)
    speed = np.clip(np.minimum(u / 0.22, (1 - u) / 0.30), 0, 1)
    speed = speed * speed * (3 - 2 * speed)
    f = low + (high - low) * speed
    phase = np.cumsum(f) / SR
    tone = sum(a * np.sin(2 * np.pi * h * phase + rnd.uniform(0, 6.28)) for h, a in ((1, 0.55), (2, 0.8), (3, 0.35), (4, 0.4), (6, 0.18)))
    mesh = np.sin(2 * np.pi * teeth * 0.5 * phase + 0.9 * np.sin(2 * np.pi * phase)) * 0.22
    brush = sweep(noise(seconds, rnd, "pink"), "band", np.maximum(f * 7, 200), q=1.1) * rough * 3.0
    return (tone + mesh + brush * (1 + 0.6 * np.sin(2 * np.pi * phase))) * speed ** 0.7


def piece(path, start_db=-30.0, seconds=None, out=0.03):
    """One recording, cut to its sound: starts at its onset, optionally only the first `seconds`, end faded, peak at 1."""
    x = trim(source(path), start_db, 0.001, 0.02)
    if seconds:
        x = cut(x, 0, seconds)
    return normalize(fade(x, 0.0005, min(out, len(x) / SR / 2)), 0.0)


def scatter(pieces, seconds, rnd, when, semitones=(-6, 2), level=(-14, 0), dull=None):
    """Throws pieces over time: `when` = times (s). Each hit takes a random piece, pitch (range in semitones) and level (dB).
    level may be a function of the time that returns the pair."""
    out = np.zeros(n_of(seconds + 6))
    for at in when:
        x = pieces[rnd.integers(len(pieces))]
        x = pitch(x, rnd.uniform(*semitones))
        low, high = level(at) if callable(level) else level
        x = x * db(rnd.uniform(low, high))
        if dull:
            x = lowpass(x, dull * rnd.uniform(0.6, 1.5))
        k = int(at * SR)
        x = x[:len(out) - k]
        out[k:k + len(x)] += x
    return out[:n_of(seconds)]


def moments(seconds, rnd, density):
    """Random times (s) with `density` hits per second (number or function of the time)."""
    t = 0.0
    found = []
    top = density if np.isscalar(density) else max(density(u) for u in np.linspace(0, seconds, 200))
    while t < seconds:
        t += rnd.exponential(1 / max(top, 1e-6))
        if t < seconds and (np.isscalar(density) or rnd.random() < density(t) / top):
            found.append(t)
    return found


def heard(x, level):
    """Sets a layer by ear instead of by peak: its loudest eighth of a second is `level` dB (A-weighted, au_core.loudness).
    Not for sub-bass, which that measure hardly hears: balance blows and rumbles by peak."""
    return x * db(level - loudness(x))


def smooth(u):
    u = np.clip(u, 0, 1)
    return u * u * (3 - 2 * u)


def room(x, rnd, seconds, wet, bright=0.4, size=1.0, predelay=0.012):
    return reverb(x, rnd, seconds, wet, bright=bright, size=size, predelay=predelay)


def exact(x, seconds, rnd, release=0.25, floor=-56.0):
    """Contract length: the sound falls away over the last `release` seconds onto a breath of dark noise at `floor` dB (below
    the peak), which finish() neither hears as cut off nor trims."""
    x = fade(fit(x, seconds), 0, release)
    top = np.max(np.abs(x))
    air = lowpass(noise(seconds, rnd, "pink"), 1800, order=2)
    return x + air * (top * db(floor) / np.sqrt(np.mean(air ** 2)))
