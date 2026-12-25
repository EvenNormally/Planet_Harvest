"""Planet Harvest · sound kit: the tools every recipe shares. Runs in Blender's Python (numpy; `aud` only to read files).

A signal is a numpy float64 array at SR: mono (n,) or stereo (n, 2), nominal range -1 … 1 (recipes need not normalise,
build_klaenge.finish does). Frequencies and times may be a number or an array of one value per sample. Static filters work
on the spectrum of the whole signal with analogue prototypes: exact, stable at any cutoff, no warping near Nyquist.

Random numbers come only from the `rnd` a recipe is given (numpy Generator, seeded per id and variant), so a build repeats.
"""
import json
import os
import numpy as np

SR = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
SOURCES = os.path.join(HERE, "quellen")

# ------------------------------------------------------------------ basics


def n_of(seconds):
    return max(1, int(round(seconds * SR)))


def times(seconds):
    """Time of every sample (s)."""
    return np.arange(n_of(seconds)) / SR


def silence(seconds, stereo=False):
    return np.zeros((n_of(seconds), 2) if stereo else n_of(seconds))


def db(value):
    """Decibel → factor."""
    return 10.0 ** (value / 20.0)


def to_db(factor):
    return 20.0 * np.log10(np.maximum(np.abs(factor), 1e-12))


def gain(x, decibel):
    return x * db(decibel)


def mono(x):
    return x if x.ndim == 1 else x.mean(axis=1)


def stereo(left, right=None):
    """Two mono signals (or one, doubled) → stereo; the shorter is padded."""
    right = left if right is None else right
    n = max(len(left), len(right))
    out = np.zeros((n, 2))
    out[:len(left), 0] = left
    out[:len(right), 1] = right
    return out


def pan(x, position):
    """Mono → stereo, position -1 (left) … 1 (right), equal power. `position` may be an array."""
    angle = (np.clip(_arr(position, len(x)), -1, 1) + 1) * np.pi / 4
    return np.stack([x * np.cos(angle), x * np.sin(angle)], axis=1)


def pad(x, seconds_before=0.0, seconds_after=0.0):
    shape = lambda k: (k, 2) if x.ndim == 2 else (k,)
    return np.concatenate([np.zeros(shape(int(seconds_before * SR))), x, np.zeros(shape(int(seconds_after * SR)))])


def cut(x, start=0.0, end=None):
    return x[int(start * SR): None if end is None else int(end * SR)]


def fit(x, seconds):
    """Exactly this long: cut or padded with silence."""
    n = n_of(seconds)
    if len(x) >= n:
        return x[:n]
    return np.concatenate([x, np.zeros((n - len(x),) + x.shape[1:])])


def mix(*layers):
    """Sum of layers. A layer is a signal or (signal, gain_db) or (signal, gain_db, start_seconds). Mono and stereo may mix."""
    parts, n, wide = [], 0, False
    for layer in layers:
        if isinstance(layer, np.ndarray):
            layer = (layer,)
        x = layer[0] * db(layer[1] if len(layer) > 1 else 0.0)
        at = int(round((layer[2] if len(layer) > 2 else 0.0) * SR))
        parts.append((x, at))
        n = max(n, at + len(x))
        wide = wide or x.ndim == 2
    out = np.zeros((n, 2) if wide else n)
    for x, at in parts:
        if wide and x.ndim == 1:
            x = np.stack([x, x], axis=1)
        out[at:at + len(x)] += x
    return out


def concat(*parts):
    return np.concatenate(parts)


def _arr(value, n):
    if np.isscalar(value):
        return np.full(n, float(value))
    value = np.asarray(value, dtype=float)
    if len(value) == n:
        return value
    return np.interp(np.linspace(0, 1, n), np.linspace(0, 1, len(value)), value)


# ------------------------------------------------------------------ envelopes


def line(seconds, points, curve=1.0):
    """Envelope through (time, value) points, linear in between; curve > 1 bends every segment towards its start value
    (slow start), < 1 towards its end (fast start). Before the first and after the last point the value holds."""
    t = times(seconds)
    ts = np.array([p[0] for p in points], dtype=float)
    vs = np.array([p[1] for p in points], dtype=float)
    if curve == 1.0:
        return np.interp(t, ts, vs)
    out = np.full(len(t), vs[-1])
    out[t < ts[0]] = vs[0]
    for i in range(len(ts) - 1):
        m = (t >= ts[i]) & (t < ts[i + 1])
        u = (t[m] - ts[i]) / max(ts[i + 1] - ts[i], 1e-9)
        out[m] = vs[i] + (vs[i + 1] - vs[i]) * u ** curve
    return out


def glide(seconds, start, end, curve=1.0, log=True):
    """A value moving from start to end (a pitch sweep by default: equal steps in octaves)."""
    u = np.linspace(0, 1, n_of(seconds)) ** curve
    if log and start > 0 and end > 0:
        return start * (end / start) ** u
    return start + (end - start) * u


def decay(seconds, half_life):
    """Exponential fall: half the level every `half_life` seconds."""
    return 0.5 ** (times(seconds) / half_life)


def adsr(seconds, attack=0.005, fall=0.08, sustain=0.0, release=0.05, shape=2.0):
    """Attack to 1, fall to `sustain`, hold, release over the last `release` seconds. shape > 1 makes the falls concave."""
    n = n_of(seconds)
    t = np.arange(n) / SR
    out = np.full(n, float(sustain))
    a = t < attack
    out[a] = t[a] / max(attack, 1e-9)
    d = (t >= attack) & (t < attack + fall)
    out[d] = sustain + (1 - sustain) * (1 - (t[d] - attack) / max(fall, 1e-9)) ** shape
    r = t > seconds - release
    out[r] *= np.clip((seconds - t[r]) / max(release, 1e-9), 0, 1) ** shape
    return out


def fade(x, seconds_in=0.0, seconds_out=0.0):
    """Raised-cosine fades at both ends."""
    out = x.copy()
    for seconds, head in ((seconds_in, True), (seconds_out, False)):
        k = min(int(seconds * SR), len(out))
        if k < 1:
            continue
        ramp = 0.5 - 0.5 * np.cos(np.linspace(0, np.pi, k))
        if out.ndim == 2:
            ramp = ramp[:, None]
        if head:
            out[:k] *= ramp
        else:
            out[-k:] *= ramp[::-1]
    return out


def follow(x, attack=0.005, release=0.08):
    """Level of a signal over time (envelope follower), same length."""
    level = np.abs(mono(x))
    k = max(1, int(SR * 0.002))
    block = level[:len(level) // k * k].reshape(-1, k).max(axis=1)
    up, down = np.exp(-0.002 / max(attack, 1e-4)), np.exp(-0.002 / max(release, 1e-4))
    out, value = np.empty(len(block)), 0.0
    for i, v in enumerate(block):
        c = up if v > value else down
        value = v + (value - v) * c
        out[i] = value
    return np.interp(np.arange(len(level)), np.arange(len(block)) * k + k / 2, out)


# ------------------------------------------------------------------ oscillators and noise


def _phase(freq, seconds, start=0.0):
    f = _arr(freq, n_of(seconds))
    return start + np.concatenate([[0.0], np.cumsum(f[:-1])]) / SR, f / SR


def _blep(t, dt):
    out = np.zeros_like(t)
    m = t < dt
    u = t[m] / dt[m]
    out[m] = u + u - u * u - 1
    m = t > 1 - dt
    u = (t[m] - 1) / dt[m]
    out[m] = u * u + u + u + 1
    return out


def osc(freq, seconds, shape="sine", phase=0.0, width=0.5):
    """Oscillator: 'sine', 'tri', 'saw', 'square' (pulse of `width`). Saw and square are band-limited (PolyBLEP)."""
    cycles, dt = _phase(freq, seconds, phase)
    if shape == "sine":
        return np.sin(2 * np.pi * cycles)
    t = cycles % 1.0
    dt = np.clip(np.abs(dt), 1e-9, 0.49)
    if shape == "tri":
        return 4 * np.abs(t - 0.5) - 1
    saw = 2 * t - 1 - _blep(t, dt)
    if shape == "saw":
        return saw
    if shape == "square":
        t2 = (t + width) % 1.0
        return saw - (2 * t2 - 1 - _blep(t2, dt)) + (2 * width - 1)
    raise ValueError(shape)


def fm(carrier, ratio, index, seconds, feedback=0.0):
    """Two-operator FM: a sine at `carrier` whose phase is moved by a sine at carrier × ratio; index = depth (radians)."""
    cycles, _ = _phase(carrier, seconds)
    mod_cycles, _ = _phase(_arr(carrier, n_of(seconds)) * ratio, seconds)
    mod = np.sin(2 * np.pi * mod_cycles)
    if feedback:
        mod = np.sin(2 * np.pi * mod_cycles + feedback * mod)
    return np.sin(2 * np.pi * cycles + _arr(index, len(mod)) * mod)


def partials(freq, seconds, amounts, detune=0.0, rnd=None):
    """Sum of harmonics: amounts[k] is the level of harmonic k+1; detune (cents) spreads them when `rnd` is given."""
    f = _arr(freq, n_of(seconds))
    out = np.zeros(len(f))
    for k, amount in enumerate(amounts):
        if amount == 0:
            continue
        shift = 2 ** ((rnd.uniform(-detune, detune) if rnd is not None and detune else 0.0) / 1200)
        fk = f * (k + 1) * shift
        out += amount * np.where(fk < SR * 0.45, np.sin(2 * np.pi * np.cumsum(fk) / SR + (rnd.uniform(0, 6.28) if rnd is not None else 0)), 0)
    return out


def noise(seconds, rnd, color="white"):
    """'white', 'pink' (-3 dB/octave), 'brown' (-6 dB/octave), 'blue' (+3), 'violet' (+6). RMS about 0.25."""
    n = n_of(seconds)
    white = rnd.standard_normal(n)
    slope = {"white": 0.0, "pink": -0.5, "brown": -1.0, "blue": 0.5, "violet": 1.0}[color]
    if slope:
        spectrum = np.fft.rfft(white)
        f = np.fft.rfftfreq(n, 1 / SR)
        f[0] = f[1] if n > 1 else 1.0
        spectrum *= np.maximum(f, 20.0) ** slope
        white = np.fft.irfft(spectrum, n)
    return 0.25 * white / max(np.sqrt(np.mean(white ** 2)), 1e-12)


def shaped_noise(seconds, rnd, points):
    """Noise with a drawn spectrum: points = [(hertz, decibel), …], straight lines on a log frequency axis in between."""
    n = n_of(seconds)
    spectrum = np.fft.rfft(rnd.standard_normal(n))
    f = np.maximum(np.fft.rfftfreq(n, 1 / SR), 1.0)
    hz = np.log([max(p[0], 1.0) for p in points])
    spectrum *= db(np.interp(np.log(f), hz, [p[1] for p in points]))
    out = np.fft.irfft(spectrum, n)
    return 0.25 * out / max(np.sqrt(np.mean(out ** 2)), 1e-12)


def clicks(seconds, rnd, per_second, sharp=1.0):
    """Random single impulses (dust, crackle): about `per_second` of them (number or per-sample array), random size."""
    n = n_of(seconds)
    hit = rnd.random(n) < _arr(per_second, n) / SR
    return np.where(hit, rnd.uniform(-1, 1, n) * rnd.random(n) ** sharp, 0.0)


def modal(seconds, modes, strike=None):
    """Struck object: modes = [(hertz, half_life_seconds, level), …] ring as damped sines. With `strike` (a short signal,
    e.g. a noise burst) the modes are excited by it instead of an ideal tap, which sounds less synthetic."""
    t = times(seconds)
    out = np.zeros(len(t))
    for hertz, half_life, level in modes:
        if hertz < SR * 0.45:
            out += level * np.sin(2 * np.pi * hertz * t) * 0.5 ** (t / half_life)
    if strike is not None:
        out = convolve(strike, out)[:len(t)]
    return out


# ------------------------------------------------------------------ filters (spectrum of the whole signal)


def _spectral(x, response, tail=0.0):
    """Applies response(f) (complex, per frequency) to each channel; `tail` seconds of room for ringing are appended."""
    if x.ndim == 2:
        return np.stack([_spectral(x[:, c], response, tail) for c in range(x.shape[1])], axis=1)
    n = len(x) + int(tail * SR)
    size = 1 << int(np.ceil(np.log2(max(n + SR // 20, 2))))
    spectrum = np.fft.rfft(x, size)
    spectrum *= response(np.fft.rfftfreq(size, 1 / SR))
    return np.fft.irfft(spectrum, size)[:n]


def _section(kind, f, hertz, q):
    s = 1j * f / hertz
    den = s * s + s / q + 1
    if kind == "low":
        return 1 / den
    if kind == "high":
        return s * s / den
    if kind == "band":
        return (s / q) / den
    if kind == "notch":
        return (s * s + 1) / den
    raise ValueError(kind)


def _butter_q(order):
    pairs = order // 2
    return [1 / (2 * np.cos(np.pi * (2 * k + 1) / (2 * order))) for k in range(pairs)]


def lowpass(x, hertz, order=2, q=None):
    """Low-pass. order 2, 4, 6 … (12 dB/octave each pair, Butterworth); a `q` above 0.71 adds a resonant peak (order 2)."""
    qs = [q] if q else _butter_q(order)
    return _spectral(x, lambda f: np.prod([_section("low", f, hertz, k) for k in qs], axis=0))


def highpass(x, hertz, order=2, q=None):
    qs = [q] if q else _butter_q(order)
    return _spectral(x, lambda f: np.prod([_section("high", f, hertz, k) for k in qs], axis=0))


def bandpass(x, hertz, q=1.0, tail=0.0):
    """Band-pass around `hertz`; width = hertz / q. High q rings: give it `tail` seconds to ring out."""
    return _spectral(x, lambda f: _section("band", f, hertz, q), tail)


def notch(x, hertz, q=4.0):
    return _spectral(x, lambda f: _section("notch", f, hertz, q))


def bell(x, hertz, decibel, q=1.0):
    """Parametric EQ: raises or lowers the band around `hertz`."""
    return _spectral(x, lambda f: 1 + (db(decibel) - 1) * _section("band", f, hertz, q))


def shelf(x, hertz, decibel, high=True):
    """Shelving EQ: everything above (high) or below `hertz` moves by `decibel`."""
    g = db(decibel)

    def response(f):
        s = 1j * f / hertz
        return (g * s + 1) / (s + 1) if high else (s + g) / (s + 1)
    return _spectral(x, response)


def eq(x, points):
    """Free magnitude curve: points = [(hertz, decibel), …], straight on a log frequency axis (no phase change)."""
    hz = np.log([max(p[0], 1.0) for p in points])
    return _spectral(x, lambda f: db(np.interp(np.log(np.maximum(f, 1.0)), hz, [p[1] for p in points])))


def sweep(x, kind, hertz, q=0.71, steps=32):
    """Filter whose cutoff moves: kind 'low', 'high' or 'band', hertz = one value per sample (or two-point list etc.).
    Done by fading between `steps` fixed filters, so it is as stable as they are."""
    if x.ndim == 2:
        return np.stack([sweep(x[:, c], kind, hertz, q, steps) for c in range(2)], axis=1)
    hz = np.clip(_arr(hertz, len(x)), 15, SR * 0.45)
    low, high = hz.min(), hz.max()
    if high / low < 1.01:
        return _spectral(x, lambda f: _section(kind, f, low, q))
    centres = low * (high / low) ** (np.arange(steps) / (steps - 1))
    position = np.log(hz / low) / np.log(high / low) * (steps - 1)
    index = np.clip(position.astype(int), 0, steps - 2)
    share = position - index
    size = 1 << int(np.ceil(np.log2(len(x) + SR // 20)))
    spectrum = np.fft.rfft(x, size)
    f = np.fft.rfftfreq(size, 1 / SR)
    out = np.zeros(len(x))
    for k in range(steps):
        weight = np.where(index == k, 1 - share, 0) + np.where(index == k - 1, share, 0)
        if weight.any():
            out += weight * np.fft.irfft(spectrum * _section(kind, f, centres[k], q), size)[:len(x)]
    return out


def comb(x, hertz, feedback=0.9, damp=0.3, tail=None):
    """Feedback comb (a tube or string of that pitch): rings at `hertz` and its multiples; damp 0 … 1 dulls each round."""
    delay = SR / hertz
    rounds = np.log(0.001) / np.log(max(abs(feedback), 1e-3))
    tail = min(delay * rounds / SR, 6.0) if tail is None else tail

    def response(f):
        w = 2 * np.pi * f / SR
        loss = (1 - damp) + damp * np.exp(-1j * w)
        return 1 / (1 - feedback * loss * np.exp(-1j * w * delay))
    return _spectral(x, response, tail)


def convolve(a, b):
    n = len(a) + len(b) - 1
    size = 1 << int(np.ceil(np.log2(n)))
    return np.fft.irfft(np.fft.rfft(a, size) * np.fft.rfft(b, size), size)[:n]


# ------------------------------------------------------------------ effects


def drive(x, amount=2.0, bias=0.0):
    """Soft saturation (tanh). amount 1 = nearly clean, 10 = hard; bias adds even harmonics. Level stays comparable."""
    return (np.tanh(x * amount + bias) - np.tanh(bias)) / np.tanh(amount)


def fold(x, amount=2.0):
    """Wave folder: harsh, metallic overtones."""
    return np.sin(x * amount * np.pi / 2)


def crush(x, bits=8, rate=None):
    """Fewer bits and/or a lower sample rate (hold): retro grit."""
    out = np.round(x * (2 ** (bits - 1))) / (2 ** (bits - 1))
    if rate:
        step = max(1, int(SR / rate))
        out = np.repeat(out[::step], step, axis=0)[:len(x)]
    return out


def tremolo(x, hertz, depth=0.5, shape="sine", phase=0.0):
    wave = 0.5 + 0.5 * osc(hertz, len(x) / SR, shape, phase)
    wave = 1 - depth * (1 - wave[:len(x)])
    return x * (wave if x.ndim == 1 else wave[:, None])


def ring(x, hertz):
    """Ring modulation: bell-like, inharmonic."""
    wave = osc(hertz, len(x) / SR)[:len(x)]
    return x * (wave if x.ndim == 1 else wave[:, None])


def echo(x, seconds, feedback=0.4, wet=0.5, repeats=8, dull=0.0):
    """Repeats after `seconds`, each quieter by `feedback` and (dull > 0) darker. The signal grows by the echoes."""
    step = int(seconds * SR)
    out = np.concatenate([x, np.zeros((step * repeats,) + x.shape[1:])])
    voice = x
    for k in range(1, repeats + 1):
        if dull:
            voice = lowpass(voice, 12000 * (1 - dull) ** k + 300)
        out[step * k: step * k + len(x)] += voice[:len(x)] * wet * feedback ** (k - 1)
    return out


def vibrato_delay(x, hertz=0.8, depth_ms=4.0, base_ms=8.0, phase=0.0):
    """The signal through a delay that sways (basis of chorus and flanger). Mono in, mono out."""
    n = len(x)
    lag = (base_ms + depth_ms * np.sin(2 * np.pi * hertz * np.arange(n) / SR + phase)) * SR / 1000
    return np.interp(np.arange(n) - lag, np.arange(n), x, left=0.0)


def chorus(x, voices=3, hertz=0.7, depth_ms=3.5, wet=0.5, wide=True):
    """Several swaying copies: thicker, and stereo when `wide`."""
    source = mono(x)
    left, right = source * (1 - wet * 0.5), source * (1 - wet * 0.5)
    for k in range(voices):
        copy = vibrato_delay(source, hertz * (1 + 0.23 * k), depth_ms, 9 + 5 * k, phase=2.1 * k)
        side = (k % 2) * 2 - 1 if wide else 0
        left = left + copy * wet / voices * (1 - 0.6 * side)
        right = right + copy * wet / voices * (1 + 0.6 * side)
    return np.stack([left, right], axis=1) if wide else (left + right) / 2


def flanger(x, hertz=0.25, depth_ms=2.0, feedback=0.5, wet=0.6):
    source = mono(x)
    copy = vibrato_delay(source, hertz, depth_ms, depth_ms + 0.4)
    copy = copy + feedback * vibrato_delay(copy, hertz, depth_ms, depth_ms + 0.4, phase=0.7)
    return source * (1 - wet / 2) + copy * wet


def impulse(rnd, seconds=1.2, bright=0.5, early=0.3, size=1.0):
    """A room's answer to a click: early reflections, then decaying noise that gets darker. bright 0 (cave of mud) … 1 (steel hall)."""
    n = n_of(seconds)
    t = np.arange(n) / SR
    body = rnd.standard_normal(n) * 0.001 ** (t / seconds)
    dark = lowpass(body, 600 + 7000 * bright)
    air = highpass(body, 2500) * 0.001 ** (t / (seconds * (0.25 + 0.5 * bright)))
    out = dark + air * (0.3 + bright)
    out *= np.clip(t / (0.012 * size), 0, 1) ** 0.5
    for _ in range(int(6 + 10 * early)):
        at = int(rnd.uniform(0.004, 0.05 * size) * SR)
        if at < n:
            out[at] += rnd.choice([-1, 1]) * rnd.uniform(0.3, 1.0) * early * 12 * np.sqrt(np.mean(out ** 2))
    return out / np.sqrt(np.sum(out ** 2))


def reverb(x, rnd, seconds=1.2, wet=0.25, bright=0.5, predelay=0.012, early=0.3, size=1.0, wide=False, keep_tail=True):
    """Room. seconds = time to fall 60 dB, wet = share of the room, wide = stereo out (two different rooms).
    With keep_tail the result is longer than x by the room's ring."""
    if x.ndim == 2 or wide:
        left = reverb(mono(x) if x.ndim == 1 else x[:, 0], rnd, seconds, wet, bright, predelay, early, size, False, keep_tail)
        right = reverb(mono(x) if x.ndim == 1 else x[:, 1], rnd, seconds, wet, bright, predelay, early, size, False, keep_tail)
        return stereo(left, right)
    room = convolve(x, impulse(rnd, seconds, bright, early, size))
    lag = int(predelay * SR)
    n = len(x) + (len(room) - len(x) if keep_tail else 0) + lag
    out = np.zeros(n)
    out[:len(x)] = x * (1 - wet * 0.5)
    k = min(len(room), n - lag)
    out[lag:lag + k] += room[:k] * wet * 2.2
    return out if keep_tail else out[:len(x)]


def distance(x, metres, rnd=None):
    """Heard from far away: highs lost in the air, a little diffuse. Level is not reduced (the game does that)."""
    out = lowpass(x, max(18000 / (1 + metres / 60), 350))
    out = shelf(out, 250, min(metres / 150, 4), high=False)
    return reverb(out, rnd, 1.5, min(0.15 + metres / 1500, 0.5), 0.3) if rnd is not None else out


# ------------------------------------------------------------------ time and pitch


def resample(x, ratio):
    """Plays faster (ratio > 1: higher and shorter) or slower. ratio may be an array (pitch bend over time)."""
    if x.ndim == 2:
        return np.stack([resample(x[:, c], ratio) for c in range(2)], axis=1)
    if np.isscalar(ratio):
        if ratio > 1:
            x = lowpass(x, SR * 0.45 / ratio, order=6)
        return np.interp(np.arange(0, len(x) - 1, ratio), np.arange(len(x)), x)
    step = np.asarray(ratio, dtype=float)
    position = np.concatenate([[0.0], np.cumsum(step[:-1])])
    position = position[position < len(x) - 1]
    return np.interp(position, np.arange(len(x)), x)


def pitch(x, semitones):
    """Tape-style pitch shift (length changes with it)."""
    return resample(x, 2 ** (np.asarray(semitones) / 12) if not np.isscalar(semitones) else 2 ** (semitones / 12))


def reverse(x):
    return x[::-1].copy()


def grains(x, seconds, rnd, grain=0.09, density=24.0, spread=0.0, jitter=1.0, window=None):
    """Granular texture from a source: `density` grains per second of `grain` seconds, taken from random places
    (jitter 1 = anywhere, 0 = moving steadily through the source), each shifted by up to ±spread semitones.
    Makes long steady beds and loops out of short recordings."""
    source = mono(x)
    n, size = n_of(seconds), int(grain * SR)
    out = np.zeros(n + size * 3)
    count = int(seconds * density)
    shape = np.hanning(size) if window is None else window
    for k in range(count):
        ratio = 2 ** (rnd.uniform(-spread, spread) / 12)
        need = int(size * ratio) + 2
        if need >= len(source):
            continue
        steady = (k / max(count - 1, 1)) * (len(source) - need - 1)
        start = int((1 - jitter) * steady + jitter * rnd.uniform(0, len(source) - need - 1))
        piece = np.interp(np.arange(size) * ratio, np.arange(need), source[start:start + need]) * shape
        at = int(rnd.uniform(0, n))
        out[at:at + size] += piece
    return out[:n] / np.sqrt(max(density * grain, 1.0))


def stretch(x, factor, rnd, grain=0.07):
    """Longer or shorter without changing the pitch (overlap-add; fine for noises and textures, rough on clear tones)."""
    source = mono(x)
    size, hop = int(grain * SR), int(grain * SR / 4)
    n = int(len(source) * factor)
    out, weight, window = np.zeros(n + size), np.zeros(n + size), np.hanning(size)
    for at in range(0, n, hop):
        start = int(at / factor + rnd.uniform(-hop, hop) * 0.5)
        start = min(max(start, 0), len(source) - size - 1)
        if start < 0:
            break
        out[at:at + size] += source[start:start + size] * window
        weight[at:at + size] += window
    return (out / np.maximum(weight, 1e-3))[:n]


def trim(x, threshold_db=-50.0, keep_before=0.002, keep_after=0.02):
    """Cuts silence at both ends (below threshold relative to the peak)."""
    level = np.abs(mono(x))
    loud = np.nonzero(level > level.max() * db(threshold_db))[0]
    if len(loud) == 0:
        return x
    return x[max(loud[0] - int(keep_before * SR), 0): loud[-1] + int(keep_after * SR)]


# ------------------------------------------------------------------ loops


def loopable(x, blend=0.25):
    """Seamless loop: the last `blend` seconds are faded into the start (equal power). The result is shorter by `blend`.
    Write the source `blend` seconds longer than the loop you need. Steady textures loop well; a signal with a strict
    period should instead be written to a whole number of periods and needs no blend."""
    k = int(blend * SR)
    if k < 2 or len(x) <= 2 * k:
        return x
    n = len(x) - k
    out = x[:n].copy()
    u = np.linspace(0, 1, k)
    fade_in, fade_out = np.sin(u * np.pi / 2), np.cos(u * np.pi / 2)
    if x.ndim == 2:
        fade_in, fade_out = fade_in[:, None], fade_out[:, None]
    out[:k] = x[:k] * fade_in + x[n:n + k] * fade_out
    return out


def periods(hertz, seconds):
    """The length closest to `seconds` that holds a whole number of periods of `hertz` (for loops of steady tones)."""
    return max(1, round(seconds * hertz)) / hertz


def snap(hertz, seconds):
    """The frequency nearest to `hertz` that fits a whole number of periods into `seconds` (loop without a seam)."""
    return max(1, round(hertz * seconds)) / seconds


# ------------------------------------------------------------------ level


def peak_db(x):
    return float(to_db(np.max(np.abs(x)) if len(x) else 0.0))


def rms_db(x):
    return float(to_db(np.sqrt(np.mean(mono(x) ** 2)) if len(x) else 0.0))


def normalize(x, peak=-3.0):
    top = np.max(np.abs(x))
    return x if top < 1e-9 else x * (db(peak) / top)


def a_weighted(x):
    """The signal as the ear weights it (A curve)."""
    def response(f):
        f2 = np.maximum(f, 1e-3) ** 2
        ra = (12194.0 ** 2 * f2 ** 2) / ((f2 + 20.6 ** 2) * np.sqrt((f2 + 107.7 ** 2) * (f2 + 737.9 ** 2)) * (f2 + 12194.0 ** 2))
        return ra * 1.2589
    return _spectral(mono(x), response)


def loudness(x, window=0.125):
    """How loud it is heard, dB: the loudest `window` of the A-weighted signal (like a sound level meter on 'fast').
    The game's mix is computed from this number, so layers may be balanced by it."""
    weighted = a_weighted(x) ** 2
    k = min(int(window * SR), len(weighted))
    if len(weighted) < int(window * SR):
        return float(10 * np.log10(max(weighted.sum() / int(window * SR), 1e-12)))
    total = np.concatenate([[0.0], np.cumsum(weighted)])
    return float(10 * np.log10(max((total[k:] - total[:-k]).max() / k, 1e-12)))


def limit(x, ceiling=-1.0, lookahead=0.004, release=0.08):
    """Transparent peak limiter: holds everything under the ceiling without clipping."""
    top = db(ceiling)
    level = np.abs(x) if x.ndim == 1 else np.abs(x).max(axis=1)
    k = max(1, int(lookahead * SR))
    ahead = np.concatenate([level, np.zeros(k)])
    window = np.lib.stride_tricks.sliding_window_view(ahead, k + 1).max(axis=1)[:len(level)]
    need = np.minimum(1.0, top / np.maximum(window, 1e-9))
    smooth, value, c = np.empty(len(need)), 1.0, np.exp(-1 / (release * SR))
    for i in range(len(need)):
        value = need[i] if need[i] < value else need[i] + (value - need[i]) * c
        smooth[i] = value
    return x * (smooth if x.ndim == 1 else smooth[:, None])


def compress(x, threshold=-18.0, ratio=3.0, attack=0.005, release=0.12, makeup=0.0):
    """Evens out the level: what rises above the threshold rises only 1/ratio as much."""
    level = to_db(np.maximum(follow(x, attack, release), 1e-9))
    over = np.maximum(level - threshold, 0)
    change = db(-over * (1 - 1 / ratio) + makeup)
    return x * (change if x.ndim == 1 else change[:, None])


def widen(x, amount=0.3, rnd=None):
    """Mono → stereo with a little difference between the ears (short decorrelating delays). Stays mono-compatible."""
    source = mono(x)
    side = vibrato_delay(source, 0.13, 1.5, 11.0) - vibrato_delay(source, 0.17, 1.5, 17.0, phase=1.3)
    return np.stack([source + side * amount, source - side * amount], axis=1)


# ------------------------------------------------------------------ recordings


_used = []
_registry = None


def begin(name):
    """Called by the build before each recipe: forgets which sources the last one read."""
    _used.clear()


def used():
    return sorted(set(_used))


def registry():
    global _registry
    if _registry is None:
        with open(os.path.join(HERE, "quellen.json"), encoding="utf-8") as fh:
            _registry = json.load(fh)["pakete"]
    return _registry


def source(path, channel=None):
    """A recording from Tools/Audio/quellen, e.g. source('kenney_scifi/laserSmall_000.ogg'): mono float at SR.
    The pack (first folder) must be listed in quellen.json with licence CC0; the build notes every file a sound used.
    Never ship a recording as it is: cut, layer, filter, re-pitch it into the sound you need."""
    import aud
    pack = path.split("/")[0]
    if pack not in registry():
        raise KeyError(f"{pack}: not in quellen.json")
    full = os.path.join(SOURCES, *path.split("/"))
    if not os.path.isfile(full):
        raise FileNotFoundError(f"{full} (run fetch_quellen.py)")
    sound = aud.Sound.file(full)
    rate = sound.specs[0]
    data = np.asarray(sound.data(), dtype=float)
    data = data.mean(axis=1) if channel is None else data[:, channel]
    if int(rate) != SR:
        data = resample(data, rate / SR)
    _used.append(path)
    return data


def listing(pack):
    """File names of a source pack (relative, with the pack folder), sorted."""
    root = os.path.join(SOURCES, pack)
    found = []
    for folder, _, files in os.walk(root):
        for file in files:
            if file.lower().endswith((".ogg", ".wav", ".flac", ".mp3", ".aif", ".aiff")):
                found.append(os.path.relpath(os.path.join(folder, file), SOURCES).replace(os.sep, "/"))
    return sorted(found)
