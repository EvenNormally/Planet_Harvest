"""Planet Harvest · helpers of the recipes for robots and drones: ring-shaped synthesis, rotors, servos, the robots' voice.

Everything named `ring_…` treats the signal as a ring of exactly its length: noise, filters and events run on over the seam,
so a loop made of these parts has no seam at all and needs no blending. Tones come from `turns` (phase in revolutions),
which bends any pitch curve just enough to close after a whole number of turns.
"""
from au_core import *
import au_core as au

TAU = 2 * np.pi

# ------------------------------------------------------------------ ring-shaped signals


def ring_filter(x, response):
    return np.fft.irfft(np.fft.rfft(x) * response(np.fft.rfftfreq(len(x), 1 / SR)), len(x))


def ring_low(x, hertz, order=2):
    return ring_filter(x, lambda f: np.prod([au._section("low", f, hertz, q) for q in au._butter_q(order)], axis=0))


def ring_high(x, hertz, order=2):
    return ring_filter(x, lambda f: np.prod([au._section("high", f, hertz, q) for q in au._butter_q(order)], axis=0))


def ring_band(x, hertz, q=1.0):
    return ring_filter(x, lambda f: au._section("band", f, hertz, q))


def ring_eq(x, points):
    """Free magnitude curve (see au_core.eq) on a ring."""
    hz = np.log([p[0] for p in points])
    return ring_filter(x, lambda f: db(np.interp(np.log(np.maximum(f, 1.0)), hz, [p[1] for p in points])))


def ring_place(seconds, events):
    """Events [(signal, gain_db, start_seconds), …] on a ring: what runs over the end goes on at the start."""
    n = n_of(seconds)
    out = np.zeros(n)
    for x, level, at in events:
        x = x[:n]
        start = int(round(at * SR)) % n
        head = min(len(x), n - start)
        out[start:start + head] += x[:head] * db(level)
        out[:len(x) - head] += x[head:] * db(level)
    return out


def ring_grains(x, seconds, rnd, grain=0.08, density=40.0, spread=2.0):
    """Granular bed (see au_core.grains) on a ring; grains are spread evenly with a little jitter, so it stays calm."""
    size = int(grain * SR)
    window = np.hanning(size)
    count = max(1, int(seconds * density))
    events = []
    for k in range(count):
        ratio = 2 ** (rnd.uniform(-spread, spread) / 12)
        need = int(size * ratio) + 2
        start = int(rnd.uniform(0, max(len(x) - need - 1, 1)))
        piece = np.interp(np.arange(size) * ratio, np.arange(min(need, len(x) - start)), x[start:start + need]) * window
        events.append((piece, 0, (k + rnd.uniform(-0.5, 0.5)) * seconds / count))
    return ring_place(seconds, events) / np.sqrt(max(density * grain, 1.0))


def drift(seconds, rnd, hertz=1.5):
    """A slow random movement on a ring, about -1 … 1, nothing faster than `hertz`."""
    t = times(seconds)
    top = max(1, int(hertz * seconds))
    out = sum(np.sin(TAU * k * t / seconds + rnd.uniform(0, TAU)) * rnd.uniform(0.5, 1.0) for k in range(1, top + 1))
    return out / np.abs(out).max()


def level(x, rms=0.2):
    """Brings a layer to a known strength, so the gains in a mix mean something."""
    return x * rms / max(np.sqrt(np.mean(x ** 2)), 1e-9)


# ------------------------------------------------------------------ tones by phase


def turns(freq, seconds, per=None):
    """Phase in revolutions of a tone (freq = number or curve). With `per` the end meets the start: the total is bent to a
    multiple of `per` turns (per = blades of a rotor keeps the single blades in place as well)."""
    f = au._arr(freq, n_of(seconds))
    cycles = np.concatenate([[0.0], np.cumsum(f)]) / SR
    if per:
        cycles *= max(1, round(cycles[-1] / per)) * per / cycles[-1]
    return cycles[:-1]


def series(phase, amounts, rnd=None, scatter=1.0):
    """Harmonics on a phase (in turns): amounts[k] for harmonic k+1 (numbers or curves). scatter 0 = all start together
    (a pulse, buzzy), 1 = random phases (smooth)."""
    out = np.zeros(len(phase))
    for k, amount in enumerate(amounts):
        start = rnd.uniform(0, 1) * scatter if rnd is not None else 0.0
        out += amount * np.sin(TAU * ((k + 1) * phase + start))
    return out


def falling(count, slope_db, bumps=None):
    """Levels of a harmonic series: slope_db per octave, bumps = {harmonic: dB}."""
    return [db(-slope_db * np.log2(k) + (bumps or {}).get(k, 0.0)) for k in range(1, count + 1)]


# ------------------------------------------------------------------ rotors


def rotors(freq, seconds, rnd, count=4, cents=9.0, blades=2, amounts=(1, 0.5, 0.3), scatter=0.4, uneven=0.12,
           restless=0.004, ring=True, strengths=(1.0, 0.75, 0.62, 0.5)):
    """Tone of several propellers: each a harmonic series on the blade-passing frequency `freq` (number or curve), a few
    cents apart (they beat; at most four), one blade a little stronger (the shaft's rate shows), the speed controller hunting slightly.
    Returns (tone, chop): chop is the summed passing of the blades, 0 … 1, to beat the air noise with."""
    out, chop = np.zeros(n_of(seconds)), np.zeros(n_of(seconds))
    places = (0.0, 1.55, -1.2, 2.6)      # uneven, and one rotor leads (strengths): they beat but never cancel
    for r in range(count):
        offset = 2 ** ((cents * places[r] + rnd.uniform(-0.2, 0.2) * cents) / 1200)
        hunting = drift(seconds, rnd, 2.0) if ring else 0.0
        phase = turns(au._arr(freq, n_of(seconds)) * offset * (1 + restless * hunting), seconds, blades if ring else None)
        phase = phase + rnd.uniform(0, 1)
        shaft = 1 + uneven * np.sin(TAU * phase / blades + rnd.uniform(0, 6))
        out += series(phase, amounts, rnd, scatter) * shaft * strengths[r]
        chop += (0.5 + 0.5 * np.cos(TAU * phase)) ** 2 * shaft * strengths[r]
    return out, chop / sum(strengths[:count])


# ------------------------------------------------------------------ servos


def servo(seconds, start, top, rnd, run_up=0.055, brake=0.075, sag=0.05, rough=0.4,
          amounts=(1, 0.42, 0.5, 0.2, 0.24, 0.12, 0.10, 0.05)):
    """One movement of a geared electric joint. The pitch is the motor's speed: it runs up from `start` to `top` within
    `run_up` seconds, holds with a little `sag` under the leg's weight, and brakes. The teeth roughen the whine (the wheel
    behind the motor turns 9 times slower), and gear noise at three times the pitch goes with it."""
    n = n_of(seconds)
    t = np.arange(n) / SR
    speed = np.clip(t / run_up, 0, 1) ** 0.7 * np.clip((seconds - t) / brake, 0, 1) ** 0.7
    hold = 1 - sag * np.sin(np.pi * t / seconds)
    phase = turns((start + (top - start) * speed) * hold, seconds)
    tone = series(phase, amounts, rnd, 0.5)
    teeth = 1 - rough * (0.5 + 0.5 * np.sin(TAU * phase / 9.0)) * (0.65 + 0.35 * np.sin(TAU * phase / 2.0))
    grit = bandpass(noise(seconds, rnd), top * 3.1, q=1.2) * (0.35 + 0.65 * (0.5 + 0.5 * np.sin(TAU * phase / 3.0)))
    return (tone * 0.3 * teeth + grit * 0.75) * speed ** 0.8 * np.clip(t / 0.006, 0, 1)


# ------------------------------------------------------------------ the robots' voice


def voice(seconds, notes, rnd, vowel=(700, 1900), warble=0.006):
    """The little voice of the robots, one speaker for all their signals. notes = [(start, length, hertz, scoop_semitones,
    level), …]: every note slides into its pitch from `scoop` below (or above) and opens like a mouth, a formant moving
    between the two `vowel` frequencies; a second reed a few cents beside it and a quick warble keep it alive. Played
    through a thumb-sized speaker in a tin case."""
    out = np.zeros(n_of(seconds))
    for start, length, hertz, scoop, loud in notes:
        t = times(length)
        slide = 2 ** (scoop * np.exp(-t / 0.022) / 12)
        shake = 1 + warble * np.sin(TAU * 27 * t + rnd.uniform(0, 6)) * np.clip(t / 0.05, 0, 1)
        gate = np.clip(t / 0.007, 0, 1) * (0.45 + 0.55 * 0.5 ** (t / (length * 0.45))) * np.clip((length - t) / (length * 0.4), 0, 1) ** 1.3
        mouth = vowel[0] * (vowel[1] / vowel[0]) ** (np.sin(np.pi * np.clip(t / length, 0, 1) ** 0.6))
        tone = np.zeros(len(t))
        for cents, share in ((0, 1.0), (7, 0.5)):
            phase = turns(hertz * slide * shake * 2 ** (cents / 1200), length)
            for k in range(1, 7):
                f = hertz * k
                amount = 0.8 / k ** 1.5 + 0.55 / k * np.exp(-(np.log2(f / mouth) / 0.55) ** 2)
                tone += share * amount * np.sin(TAU * k * phase)
        breath = bandpass(noise(length, rnd), 2600, q=1.2) * 0.10
        out = mix((out, 0), ((tone * 0.4 + breath) * gate * db(loud), 0, start))
    out = highpass(lowpass(out, 5200), 320)
    case = modal(0.05, [(1240, 0.007, 0.5), (2150, 0.005, 0.3), (3300, 0.003, 0.15)])
    return mix((out, 0), (convolve(out, case)[:len(out)] / 9, -9))
