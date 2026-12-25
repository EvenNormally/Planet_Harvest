"""Planet Harvest · sound recipes: voices and helpers of the interface group.

Two worlds: the hardware of the field device (rubber keys, detents, sliding plates: recordings of switches shaped by
synthesis) and one small set of instruments for every musical cue (felt mallet, glass bell, soft brass, pad, drum),
all in D major pentatonic. Layers are balanced by heard loudness: at(layer, dB, start).
"""
from au_core import *

UI = "kenney_ui/"
KEYS = {"C": -9, "D": -7, "E": -5, "F#": -3, "G": -2, "A": 0, "B": 2}


def hz(note):
    """'F#4' → hertz (A4 = 440)."""
    return 440.0 * 2 ** ((KEYS[note[:-1]] + 12 * (int(note[-1]) - 4)) / 12)


def at(x, level=0.0, start=0.0):
    """A layer for mix() whose heard loudness is `level` dB relative to the other layers, whatever its own scale."""
    return (x * db(level - 20.0 - loudness(x)), 0.0, start)


def close(x, seconds, tail=0.4, top=10000):
    """Common finish: air taken off the top, a fixed length, the last share `tail` of it faded out."""
    return fade(fit(lowpass(x, top), seconds), 0, seconds * tail)


# ------------------------------------------------------------------ hardware


def hit(path, seconds=0.05, semitones=0.0, low=300, high=5500):
    """The main impact of a recorded switch: found by its peak, cut from its onset, re-pitched, band-limited, faded."""
    x = source(path)
    if semitones:
        x = pitch(x, semitones)
    x = lowpass(highpass(x, low), high)
    level = np.abs(x)
    top = int(np.argmax(level))
    back = max(top - int(0.008 * SR), 0)
    first = back + int(np.nonzero(level[back:top + 1] > level[top] * 0.12)[0][0])
    return fade(fit(x[max(first - 20, 0):], seconds), 0.0004, seconds * 0.6)


def rubber(tone, rnd, half_life=0.010, seconds=0.07):
    """Finger on a silicone key: a damped low thump that sags in pitch, with the dull noise of the skin of the key."""
    body = osc(glide(seconds, tone * 1.5, tone, curve=0.4), seconds) + 0.35 * osc(glide(seconds, tone * 3.1, tone * 2.1, curve=0.4), seconds)
    skin = bandpass(noise(seconds, rnd), tone * 3.2, q=0.9) * decay(seconds, half_life * 0.5)
    return fade(body * decay(seconds, half_life) + skin * 0.7, 0.0008, seconds * 0.4)


def case(rnd, seconds=0.08, size=1.0, ring=0.010):
    """The plastic housing answering a click: a few short modes excited by a noise tick."""
    modes = [(430 / size, ring, 1.0), (790 / size, ring * 0.8, 0.7), (1340 / size, ring * 0.55, 0.45), (2280 / size, ring * 0.35, 0.25)]
    modes = [(f * rnd.uniform(0.97, 1.03), h, a) for f, h, a in modes]
    return fade(modal(seconds, modes, strike=noise(0.002, rnd)), 0, seconds * 0.4)


def slide(rnd, seconds, start, end, peak=0.4, grit=0.35):
    """A plate moving in its guide: band noise whose centre wanders, roughened by the ribs it passes."""
    band = sweep(noise(seconds, rnd, "pink"), "band", glide(seconds, start, end), q=1.1)
    ribs = np.interp(np.arange(len(band)), np.arange(0, len(band) + 200, 200), 1 + grit * rnd.uniform(-1, 1, len(band) // 200 + 2)[:len(np.arange(0, len(band) + 200, 200))])
    swell = line(seconds, [(0, 0.12), (seconds * peak, 1), (seconds, 0)], curve=1.4)
    return fade(band * ribs * swell, 0.002, seconds * 0.2)


# ------------------------------------------------------------------ instruments


def _bar(f, seconds, modes, rnd, cents):
    out = np.zeros(n_of(seconds))
    t = times(seconds)
    for ratio, half, amount in modes:
        for side in (-1, 1):
            fk = f * ratio * 2 ** (side * cents / 2400)
            if fk < 14000:
                out += amount * 0.5 * np.sin(2 * np.pi * fk * t + rnd.uniform(0, 0.6)) * 0.5 ** (t / half)
    return out


def mallet(note, rnd, seconds=0.9, ring=1.0, hard=0.5, scoop=0.0):
    """Felt mallet on a tuned bar with a resonator: strong fundamental, tuned octave and double octave that die sooner,
    the thud of the felt. ring scales the decay (0.2 = damped with the hand), hard the overtones of the stroke, scoop
    (share of the pitch) lets the note rise into place within a few hundredths of a second, like a drop of water."""
    f = hz(note)
    r = ring * (440 / f) ** 0.4
    x = _bar(f, seconds, [(1, 0.17 * r, 1.0), (2.0, 0.10 * r, 0.30), (3.0, 0.05 * r, 0.10), (4.0, 0.055 * r, 0.30 * hard),
                          (9.2, 0.016 * r, 0.10 * hard)], rnd, 2.5)
    if scoop:
        x = resample(np.concatenate([x, np.zeros(200)]), 1 - scoop * np.exp(-times(seconds) / 0.014))
    x = fade(x, 0.003)
    felt = bandpass(noise(0.05, rnd), min(f * 2.6, 2600), q=0.8) * decay(0.05, 0.005)
    knock = modal(0.06, [(310, 0.007, 1), (560, 0.005, 0.6)])
    return mix(x, (felt, -14 + 8 * hard), (knock, -20 + 6 * hard))


def glass(note, rnd, seconds=1.2, ring=1.0, cents=5.0):
    """Small glass bell: slightly stretched partials, two of each a few cents apart, so it shimmers."""
    f = hz(note)
    r = ring * (880 / f) ** 0.4
    x = _bar(f, seconds, [(1, 0.20 * r, 1.0), (2.004, 0.13 * r, 0.42), (3.01, 0.08 * r, 0.20), (4.2, 0.05 * r, 0.16),
                          (5.45, 0.03 * r, 0.10), (8.1, 0.012 * r, 0.05)], rnd, cents)
    return fade(x, 0.0015)


def brass(note, rnd, seconds, attack=0.045, release=0.2, bright=1.0, players=3, hold=0.75):
    """Soft horn section: harmonics that open with the level (the louder, the brighter), lips scooping into the note,
    late vibrato, players a few cents apart."""
    f = hz(note)
    t = times(seconds)
    env = line(seconds, [(0, 0), (attack, 1), (attack + 0.12, 0.82), (max(seconds - release, attack + 0.13), hold), (seconds, 0)], curve=0.8)
    env = lowpass(np.concatenate([np.zeros(200), env]), 60)[200:].clip(0, None)
    out = np.zeros(len(t))
    for _ in range(players):
        cents = rnd.uniform(-4, 4) - 45 * np.exp(-t / 0.022) + 7 * np.clip((t - 0.35) / 0.4, 0, 1) * np.sin(2 * np.pi * (5.1 + rnd.uniform(-0.3, 0.3)) * t + rnd.uniform(0, 6))
        cycles = np.cumsum(f * 2 ** (cents / 1200)) / SR + rnd.uniform(0, 0.05)  # in step at the attack, drifting apart later
        for k in range(1, 15):
            if f * k > 6500:
                break
            out += k ** -0.75 / (1 + (f * k / (1500 * bright)) ** 2) * env ** (1 + 0.32 * (k - 1)) * np.sin(2 * np.pi * k * cycles)
    breath = bandpass(noise(seconds, rnd), min(f * 4, 2500), q=0.7) * env ** 2
    return fade(out / players + breath * 0.05, 0.001, 0.02)


def pad(notes, rnd, seconds, envelope, dark=1.7):
    """Warm string-like bed: a few soft harmonics per note, three detuned voices each; envelope = (time, level) points."""
    t = times(seconds)
    out = np.zeros(len(t))
    for note in notes:
        for cents in (-7, 0.8, 8):
            f = hz(note) * 2 ** ((cents + rnd.uniform(-1, 1)) / 1200)
            for k in range(1, 9):
                out += k ** -dark * np.sin(2 * np.pi * (f * k * t + rnd.random()))
    env = line(seconds, envelope)
    return fade(out * env, 0.004, 0.02) / (3 * len(notes))


def drum(note, rnd, seconds=0.9, ring=1.0):
    """Big soft drum tuned to `note` (its lowest weight an octave below): membrane modes sagging into pitch, felt beater, a little saturation so that small
    speakers get the overtones."""
    f = hz(note)
    t = times(seconds)
    bend = 1 + 0.30 * np.exp(-t / 0.016)
    cycles = np.cumsum(f * bend) / SR
    x = sum(a * np.sin(2 * np.pi * r * cycles) * 0.5 ** (t / (h * ring)) for r, h, a in
            [(0.5, 0.12, 0.45), (1, 0.13, 1), (1.5, 0.10, 0.8), (1.99, 0.08, 0.6), (2.44, 0.05, 0.4), (2.9, 0.04, 0.3), (4.1, 0.025, 0.2)])
    skin = lowpass(noise(0.12, rnd), 1500) * decay(0.12, 0.012)
    return fade(mix((drive(x * 0.8, 2.2), 0), (skin, 3)), 0.0015, 0.1)


def air(rnd, seconds, start, end, envelope, q=0.9):
    """Breath of air: band noise with a moving centre."""
    return sweep(noise(seconds, rnd, "pink"), "band", glide(seconds, start, end), q=q) * line(seconds, envelope)


def sparkle(rnd, seconds, count, notes=("D6", "E6", "F#6", "A6", "B6", "D7"), fall=0.35, order=None):
    """Tiny glass bells scattered in time, thinning out and getting quieter. order='up' lets them climb."""
    out = np.zeros(n_of(seconds + 0.4))
    when = np.sort(rnd.uniform(0, 1, count) ** 1.4) * seconds
    for i, start in enumerate(when):
        note = notes[int(i / count * len(notes))] if order == "up" else notes[rnd.integers(len(notes))]
        bell_ = glass(note, rnd, 0.3, ring=0.45)
        k = int(start * SR)
        out[k:k + len(bell_)] += bell_ * rnd.uniform(0.5, 1) * 0.5 ** (start / fall)
    return out


def room(x, rnd, seconds=0.8, wet=0.16, bright=0.45):
    """The one small hall all cues share; without hard early reflections, which would sound like clicks."""
    return reverb(x, rnd, seconds, wet, bright, predelay=0.014, early=0.0, size=2.0)
