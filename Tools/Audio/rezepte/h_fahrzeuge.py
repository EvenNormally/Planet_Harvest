"""Planet Harvest · sound recipes, helpers for vehicles: engines whose every part hangs on one rotation speed.

Everything here is circular: noise comes from the spectrum of exactly n samples, slow wander has only whole cycles in the
signal, rotor phases gain a whole number of turns. So a loop has no seam to hide. The same functions make the one-shots
(start, stop): there the speed is a curve, and the ends are faded by the recipe.

The three engine functions (`bike`, `hauler`, `glider`) are called by Idle, Start and Stop with the same levels, which is
what makes the three sounds one machine.
"""
import numpy as np
from au_core import SR, db, fade, lowpass, modal, n_of, noise, pitch, shaped_noise, source, times, trim

BASE = 73.5             # Hz, D2: the shaft of the bike; the hauler turns at half of it. × 4 s = 294 whole turns


# ------------------------------------------------------------------ slow life


def wander(seconds, rnd, low=0.25, high=3.0):
    """Smooth random curve with only whole cycles in `seconds`, no mean, peak 1: unsteady speed, swelling, flutter."""
    n = n_of(seconds)
    f = np.fft.rfftfreq(n, 1 / SR)
    spectrum = np.zeros(len(f), dtype=complex)
    band = (f >= low * 0.999) & (f <= high) & (f > 0)
    k = int(band.sum())
    spectrum[band] = (rnd.standard_normal(k) + 1j * rnd.standard_normal(k)) / np.sqrt(np.maximum(f[band], low) / low)
    out = np.fft.irfft(spectrum, n)
    return out / max(np.abs(out).max(), 1e-12)


def swell(seconds, rnd, depth_db, low=0.25, high=3.0):
    """Gain curve that breathes by about ±depth_db."""
    return db(depth_db * wander(seconds, rnd, low, high))


def turns(seconds, hertz, unsteady=0.0, rnd=None, low=0.25, high=4.0):
    """Rotor angle in turns. A fixed speed is snapped to whole turns; `unsteady` (share) lets it drift and come back."""
    n = n_of(seconds)
    if np.isscalar(hertz):
        hertz = max(1, round(hertz * seconds)) / seconds
        speed = np.full(n, hertz)
        phase = np.arange(n) * (hertz / SR)
    else:
        speed = np.asarray(hertz, dtype=float)
        phase = np.concatenate([[0.0], np.cumsum(speed[:-1])]) / SR
    if unsteady:
        drift = wander(seconds, rnd, low, high) * unsteady * speed / SR
        phase = phase + np.cumsum(drift - drift.mean())
    return phase


# ------------------------------------------------------------------ tones that breathe


def _band_noise(n, rnd, width):
    """Complex noise of `width` Hz around zero, RMS 1: moves a tone's level and phase at random."""
    f = np.abs(np.fft.fftfreq(n, 1 / SR))
    spectrum = np.where(f <= width * 4, rnd.standard_normal(n) + 1j * rnd.standard_normal(n), 0) * np.exp(-(f / width) ** 2)
    out = np.fft.ifft(spectrum)
    return out / max(np.sqrt(np.mean(np.abs(out) ** 2)), 1e-12)


def tone(phase, order, rnd, breath=0.25, width=6.0):
    """The tone at `order` × the rotor's speed. `breath` 0 = pure sine, 1 = only air singing at that pitch (narrow noise,
    `width` Hz): a turbine's tone is somewhere in between, which is why it does not sound like an organ."""
    angle = 2 * np.pi * (order * phase + rnd.random())
    out = (1 - breath) * np.sin(angle)
    if breath:
        air = _band_noise(len(phase), rnd, width)
        out = out + breath * (air.real * np.cos(angle) + air.imag * np.sin(angle))
    return out


def tones(phase, levels, rnd, breath=0.25, width=6.0):
    """Sum of tones: levels = {order: decibel}."""
    out = np.zeros(len(phase))
    for order, level in levels.items():
        out += db(level) * tone(phase, order, rnd, breath, width)
    return out


def pulse(phase, order=1.0, sharp=3.0):
    """0 … 1 bump once per turn (× order): what a blade or an unbalanced shaft does to the level."""
    return (0.5 + 0.5 * np.cos(2 * np.pi * order * phase)) ** sharp


# ------------------------------------------------------------------ air and roar


def air(seconds, rnd, points, flutter=0.0, low=4.0, high=22.0):
    """Moving air: noise with a drawn spectrum whose level flutters (turbulence)."""
    out = shaped_noise(seconds, rnd, points)
    return out * db(flutter * wander(seconds, rnd, low, high)) if flutter else out


def roar(seconds, rnd, points, skew=0.25, flutter=3.0, low=5.0, high=30.0):
    """Combustion roar: noise bent so that its pressure peaks point one way (skew 0.1 … 0.3: the crackle of an
    afterburner, more is static), level fluttering with the flame. The drawn spectrum is restored after the bending."""
    x = shaped_noise(seconds, rnd, points) * 4
    x = x * db(flutter * wander(seconds, rnd, low, high))
    x = 4 * np.tanh((x + skew * x * x) / 4)
    top = points[-1][0]
    x = turn_eq(x, [(20, 0), (points[-2][0], 0), (top, points[-1][1] / 2), (20000, points[-1][1])])
    return 0.25 * (x - x.mean()) / x.std()


def turn_eq(x, points):
    """EQ on the signal as a circle (a loop stays a loop): points = [(hertz, decibel), …]."""
    f = np.maximum(np.fft.rfftfreq(len(x), 1 / SR), 1.0)
    curve = db(np.interp(np.log(f), np.log([max(p[0], 1.0) for p in points]), [p[1] for p in points]))
    return np.fft.irfft(np.fft.rfft(x) * curve, len(x))


# ------------------------------------------------------------------ scattered pieces


def scatter(seconds, pieces, rnd, starts, level_db=(-10.0, 0.0), spread=2.0, circle=True):
    """Puts pieces (short recordings or struck modes) at the given times, each re-pitched by up to ±spread semitones and
    at a random level. With `circle` what rings over the end continues at the start."""
    n = n_of(seconds)
    longest = max(len(p) for p in pieces) * 3
    out = np.zeros(n + (0 if circle else longest))
    for start in starts:
        piece = pieces[int(rnd.integers(len(pieces)))]
        piece = pitch(piece, rnd.uniform(-spread, spread)) * db(rnd.uniform(*level_db))
        at = int(start * SR)
        if circle:
            np.add.at(out, (at + np.arange(len(piece))) % n, piece)
        elif at < len(out):
            part = piece[:len(out) - at]
            out[at:at + len(part)] += part
    return out


def often(seconds, rnd, per_second, density=None):
    """Random times: about `per_second`; `density` (curve 0 … 1 over the signal) thins them out."""
    at = np.sort(rnd.uniform(0, seconds, int(round(per_second * seconds))))
    if density is None:
        return at
    chance = np.interp(at / seconds, np.linspace(0, 1, len(density)), density)
    return at[rnd.random(len(at)) < chance]


def piece(path, start=0.0, length=None, out=0.03, threshold=-36.0):
    """A cut from a recording: trimmed, level 1, soft end."""
    x = trim(source(path), threshold)
    x = x[int(start * SR): None if length is None else int((start + length) * SR)]
    x = fade(x, 0.0008, min(out, len(x) / SR / 2))
    return x / max(np.abs(x).max(), 1e-9)


def level(x, rms=0.25):
    """Same average level for every layer, so that the decibels in a recipe mean something."""
    return x * rms / max(np.sqrt(np.mean(x ** 2)), 1e-12)


# ------------------------------------------------------------------ the engines


def _speeds(seconds, speed):
    """Speed curve and how loud tones and air are at that speed (air grows faster than tone)."""
    s = np.full(n_of(seconds), 1.0) if speed is None else np.asarray(speed, dtype=float)
    return s, np.clip(s, 0, 1.2) ** 1.2, np.clip(s, 0, 1.2) ** 2.2


def bike(seconds, rnd, speed=None, field=None):
    """Hover bike at idle speed 1. Shaft 73.5 Hz (D2), eleven blades (808 Hz) with the shaft's side bands, a lift field on
    D4 A4 D5 A5 made of pairs that beat 0.5 to 1.75 times a second and its thin whine on D6 and A6, which sways on its
    own, intake air, the tick of the small gearbox."""
    s, loud, blow = _speeds(seconds, speed)
    still = speed is None
    field = np.ones(len(s)) if field is None else field
    shaft = turns(seconds, BASE if still else BASE * s, 0.017, rnd, 0.5, 5.0)
    step = 1 / (BASE * seconds) if still else 0.0034          # one more cycle per loop, in shaft orders
    lift = tones(shaft, {4: 0, 4 + 2 * step: -2, 6: -5, 6 + 3 * step: -7, 8: -5, 8 + 5 * step: -8, 12: -12,
                         12 + 7 * step: -14, 16: -17}, rnd, 0.12, 3.0)
    lift = np.tanh(level(lift, 0.4) * 1.6) * swell(seconds, rnd, 1.6, 0.5, 5.0)
    sway = turns(seconds, BASE if still else BASE * s, 0.009, rnd, 0.75, 3.0)
    whine = tones(sway, {16: 0, 16 + 9 * step: -4, 24: -6, 24 + 14 * step: -9}, rnd, 0.35, 7.0) * swell(seconds, rnd, 3, 0.5, 4)
    hum = tones(shaft, {1: -8, 2: -2, 3: 0, 4: -5, 5: -6, 6: -9, 7: -12, 9: -14}, rnd, 0.2, 5.0)
    blades = tones(shaft, {11: 0, 10: -9, 12: -8, 22: -13, 21: -18, 23: -18}, rnd, 0.5, 9.0) * swell(seconds, rnd, 2.5, 1, 9)
    intake = air(seconds, rnd, [(150, -30), (500, -8), (1100, 0), (2200, -3), (4500, -11), (9000, -24), (16000, -40)], 2.5)
    intake = intake * (0.72 + 0.28 * pulse(shaft, 1 / 6 if still else 0.1667, 2))
    gear = air(seconds, rnd, [(300, -30), (900, -5), (1700, 0), (3500, -8), (8000, -30)]) * pulse(shaft, 1 / 6, 26)
    gear = gear * swell(seconds, rnd, 5, 2, 12)
    return ((level(lift) + level(whine) * db(-13)) * field * np.minimum(loud * 1.3, 1) + level(hum) * db(-5) * loud
            + level(blades) * db(-11) * loud + level(intake) * db(-8) * blow + level(gear) * db(-17) * loud)


def hauler(seconds, rnd, speed=None, field=None):
    """Hover hauler at idle speed 1: the bike's machine an octave lower. Shaft 36.75 Hz (D1), a slow seven-blade fan
    (257 Hz) that beats the air 4.5 times a second, a heavy lift field on D3 A3 D4 A4 beating slower, a frame that hums."""
    s, loud, blow = _speeds(seconds, speed)
    still = speed is None
    field = np.ones(len(s)) if field is None else field
    root = BASE / 2
    shaft = turns(seconds, root if still else root * s, 0.010, rnd, 0.25, 3.0)
    step = 1 / (root * seconds) if still else 0.0068
    lift = tones(shaft, {4: 0, 4 + step: -1, 6: -4, 6 + 2 * step: -5, 8: -2, 8 + 3 * step: -4, 12: -6, 12 + 4 * step: -8,
                         16: -11, 16 + 5 * step: -12, 24: -17}, rnd, 0.12, 2.0)
    lift = np.tanh(level(lift, 0.45) * 2.0) * swell(seconds, rnd, 1.5, 0.25, 2.5)
    hum = tones(shaft, {1: -10, 2: -3, 3: -2, 4: -4, 5: 0, 6: -4, 8: -5, 9: -8, 10: -6, 13: -10, 15: -10}, rnd, 0.25, 4.0)
    beat = 0.35 + 0.65 * pulse(shaft, 18 / (root * seconds) if still else 0.1224, 1.4)
    fan = tones(shaft, {7: 0, 6: -8, 8: -8, 14: -6, 13: -13, 15: -13, 21: -12}, rnd, 0.45, 7.0) * beat
    wash = air(seconds, rnd, [(60, -20), (160, -4), (350, 0), (800, -3), (1800, -9), (4000, -20), (9000, -36)], 2.0, 3, 14) * beat
    frame = air(seconds, rnd, [(40, -20), (75, 0), (140, -3), (260, -18), (600, -40)], 2.0, 2, 9)
    return (level(lift) * field * np.minimum(loud * 1.3, 1) + level(hum * (0.6 + 0.4 * beat)) * db(-3) * loud + level(fan) * db(-6) * loud
            + level(wash) * db(-6) * blow + level(frame) * db(-9) * blow)


GLASS = ((1.0, 0.0), (2.0, -13.0), (3.0, -21.0), (4.01, -25.0), (5.43, -31.0))     # partials of a bowed glass, slightly off


def glider(seconds, rnd, levels=None, bend=None):
    """Alien drift collector at idle. Five glass voices, D4 A4 D5 E5 F#5: each a pair a little apart (beats 0.5 to 1.5 a
    second), with a vibrato of its own, rising and falling in turn and brighter when louder, so the chord seems to sing. Breath on the same
    notes, as from a bowed rim. levels = one gain curve per voice (start and stop); bend = pitch factor over time."""
    n = n_of(seconds)
    still = bend is None
    voices = ((293.75, 0.5, 0.0, 1), (440.0, 0.75, -2.0, 2), (587.5, 1.0, -5.0, 1), (659.25, 1.25, -11.0, 3), (740.0, 1.5, -9.0, 2))
    out, breath = np.zeros(n), np.zeros(n)
    t = np.arange(n) / SR
    for k, (hertz, apart, decibel, cycles) in enumerate(voices):
        gain_ = np.ones(n) if levels is None else levels[k]
        sing = 1 + 0.42 * np.sin(2 * np.pi * (cycles * t / (seconds if still else 4.0) + 0.19 * k + 0.55))
        for side in (0.0, apart):
            f = hertz + side
            phase = turns(seconds, f if still else f * bend, 0.0045, rnd, 4.0, 6.0)
            for i, (ratio, below) in enumerate(GLASS):
                order = round(ratio * f * seconds) / (f * seconds) if still else ratio
                out += db(decibel + below - (3 if side else 0)) * sing ** (1 + 0.7 * i) * gain_ * tone(phase, order, rnd, 0.06, 2.0)
            breath += db(decibel) * gain_ * sing * tone(phase, 2.0 if k < 2 else 1.0, rnd, 1.0, 14.0)
    veil = air(seconds, rnd, [(500, -40), (1500, -12), (3500, 0), (7000, -4), (13000, -20)], 2.0, 0.5, 5)
    shape = np.ones(n) if levels is None else np.mean(levels, axis=0)
    body = [(200, -4), (420, 0), (750, 2), (1100, 0), (2500, -2), (5000, -8), (12000, -20)]
    return turn_eq(level(out) + level(breath) * db(-13), body) + level(veil) * db(-27) * shape


# ------------------------------------------------------------------ things that are struck


def knock(seconds, rnd, modes, strike_ms=4.0, colour=2500.0):
    """Struck body: modes rung by a short, dull burst instead of an ideal tap."""
    burst = lowpass(noise(strike_ms / 1000, rnd), colour) * np.hanning(n_of(strike_ms / 1000))
    out = modal(seconds, modes, strike=burst)
    return out / max(np.abs(out).max(), 1e-9)


def drop(seconds, start, end, fall, half_life, attack=0.002):
    """Low body of an impact: a sine that falls from start to end Hz with time constant `fall`."""
    t = times(seconds)
    f = end + (start - end) * np.exp(-t / fall)
    out = np.sin(2 * np.pi * np.cumsum(f) / SR) * 0.5 ** (t / half_life)
    return out * np.clip(t / attack, 0, 1)
