"""Planet Harvest · sound recipes: the workbench of the groups `gebaeude` and `logistik`.

Loops here are written as circles: every noise, tone, event and room is periodic in the loop length, so there is no
seam to hide and nothing has to be cross-faded.
  noise   shaped_noise()/noise() of exactly the loop length is periodic by construction (it is made from its spectrum)
  tones   tone() puts every harmonic on the grid of the loop and lets it sway by a whole number of slow waves
  events  spread() wraps what runs over the end back to the start
  effects around() runs any filter or room over three turns of the loop and keeps the middle one

Levels: blend() balances layers by how loud they are heard (A-weighted), not by their peaks.
"""
from au_core import *

# ------------------------------------------------------------------ levels


def heard(x):
    """Average level as the ear weights it (dB); for steady layers."""
    return float(10 * np.log10(max(np.mean(a_weighted(x) ** 2), 1e-12)))


def blend(*layers):
    """Sum of (signal, level) or (signal, level, start): level = how loud the layer's loudest moment is heard, in dB."""
    return mix(*[(x[0], x[1] - loudness(x[0])) + tuple(x[2:]) for x in layers])


def bed(*layers):
    """The same for loops: (signal, level), level = the average level of the layer as it is heard. All equally long."""
    return sum(x * db(level - heard(x)) for x, level in layers)


# ------------------------------------------------------------------ circles (loops)


def around(x, effect):
    """effect(signal) → signal of the same or greater length, applied to the endless loop instead of to one turn."""
    n = len(x)
    return effect(np.tile(x, 3))[n: 2 * n]


def spread(seconds, events):
    """events = [(signal, start seconds, gain dB)] on a loop; tails that pass the end come in again at the start."""
    n = n_of(seconds)
    out = np.zeros(n)
    for x, start, decibel in events:
        index = (int(round(start * SR)) + np.arange(len(x))) % n
        np.add.at(out, index, x * db(decibel))
    return out


def sway(seconds, rnd, depth=0.2, waves=(1, 2, 3)):
    """Slow periodic drift around 1: a sum of whole waves per loop, never outside 1 ± depth."""
    t = np.arange(n_of(seconds)) / n_of(seconds)
    out = sum(np.sin(2 * np.pi * (w * t + rnd.random())) / (k + 1) ** 0.5 for k, w in enumerate(waves))
    return 1 + depth * out / np.abs(out).max()


def tone(seconds, hertz, amounts, rnd, sway_cents=4, waves=1, twin=0.0, spacing=2):
    """Steady harmonic tone for a loop: harmonic k+1 at amounts[k], all on the loop's grid. The whole tone sways by
    ±sway_cents; twin > 0 gives each harmonic a companion `spacing` grid steps away (slow life, a running machine)."""
    n = n_of(seconds)
    t = np.arange(n) / SR
    base = snap(hertz, seconds)
    wander = base * (2 ** (sway_cents / 1200) - 1) * seconds / (2 * np.pi * waves) * np.sin(2 * np.pi * (waves * t / seconds + rnd.random()))
    out = np.zeros(n)
    for k, amount in enumerate(amounts):
        if amount and base * (k + 1) < 16000:
            out += amount * np.sin(2 * np.pi * ((k + 1) * (base * t + wander) + rnd.random()))
            if twin:
                near = base * (k + 1) + spacing * (1 + k % 2) / seconds
                out += amount * twin * np.sin(2 * np.pi * (near * t + (k + 1) * wander + rnd.random()))
    return out


def pulse(seconds, count, attack=0.02, half_life=0.08, offsets=None):
    """Envelope of `count` pulses per loop (time after each pulse: a rise, then an exponential fall)."""
    beat = seconds / count
    phase = (np.arange(n_of(seconds)) / SR) % beat
    return np.clip(phase / attack, 0, 1) * 0.5 ** (np.maximum(phase - attack, 0) / half_life)


def rain(source_list, seconds, rnd, grain=0.12, density=20.0, spread_semitones=3.0, level=None, uneven=6.0):
    """Texture for a loop from recordings: grains of `grain` seconds, evenly strewn with jitter over the circle, each
    from a random place, shifted by up to ±spread_semitones and ±uneven/2 dB. `level` (array) weights by time."""
    n, size = n_of(seconds), int(grain * SR)
    count = max(1, int(round(seconds * density)))
    window = np.hanning(size)
    weight = np.ones(n) if level is None else level
    out = np.zeros(n)
    ready = [mono(s) / max(np.sqrt(np.mean(mono(s) ** 2)), 1e-9) for s in source_list]
    for k in range(count):
        take = ready[k % len(ready)]
        ratio = 2 ** (rnd.uniform(-spread_semitones, spread_semitones) / 12)
        need = int(size * ratio) + 2
        if need >= len(take):
            continue
        start = int(rnd.uniform(0, len(take) - need - 1))
        piece = np.interp(np.arange(size) * ratio, np.arange(need), take[start:start + need]) * window
        at = int((k + rnd.uniform(-0.5, 0.5)) / count * n)
        index = (at + np.arange(size)) % n
        np.add.at(out, index, piece * weight[(at + size // 2) % n] * db(rnd.uniform(-uneven / 2, uneven / 2)))
    return out / np.sqrt(max(density * grain, 1.0))


def pebbles(seconds, rnd, per_second, modes, size_db=14, bright=1.0, level=None):
    """Many small things striking sheet or steel, for a loop: each hit excites a random few of `modes`
    [(hertz, half_life, level)] with its own strength. Evenly strewn with jitter: busy, but no single blow stands out."""
    n = n_of(seconds)
    count = max(1, int(round(seconds * per_second)))
    trains = np.zeros((len(modes), n))
    for k in range(count):
        at = int((k + rnd.uniform(-0.8, 0.8)) / count * n) % n
        size = db(-rnd.random() * size_db) * (1 if level is None else level[at])
        hard = rnd.uniform(-0.5, 0.5)  # a small hard stone wakes the high modes, a big soft one the low ones
        for i in range(len(modes)):
            if rnd.random() < 0.6:
                trains[i, at] += rnd.choice([-1, 1]) * size * (0.4 + (i + 1) / len(modes)) ** hard
    out = np.zeros(n)
    for (hertz, half_life, amount), train in zip(modes, trains):
        rung = modal(min(half_life * 10, seconds), [(hertz * rnd.uniform(0.99, 1.01), half_life, amount)])
        out += np.fft.irfft(np.fft.rfft(train) * np.fft.rfft(rung, n), n)
    return out if bright == 1.0 else around(out, lambda y: shelf(y, 2500, to_db(bright)))


def body(x, modes, wet=0.5, loop=True):
    """The signal played inside a resonating thing: modes = [(hertz, half_life, level)]; wet 0 … 1."""
    answer = modal(max(m[1] for m in modes) * 9, modes)
    answer /= np.sqrt(np.sum(answer ** 2))
    if loop:
        n = len(x)
        if len(answer) > n:
            answer = answer[:n]
        rung = np.fft.irfft(np.fft.rfft(x) * np.fft.rfft(answer, n), n)
    else:
        rung = convolve(x, answer)
        x = np.concatenate([x, np.zeros(len(rung) - len(x))])
    rung *= np.sqrt(np.mean(x ** 2)) / max(np.sqrt(np.mean(rung ** 2)), 1e-9)
    return x * (1 - wet) + rung * wet


# ------------------------------------------------------------------ parts of single sounds


def clip(path, semitones=0.0, start=0.0, seconds=None, out=0.03, threshold=-26.0):
    """A cut of a recording that starts on its first hit (after `start`), re-pitched, faded out."""
    x = cut(source(path), start)
    x = trim(x, threshold, 0.0015, 0.05)
    if semitones:
        x = pitch(x, semitones)
    if seconds is not None:
        x = x[:n_of(seconds)]
    return normalize(fade(x, 0.0008, min(out, len(x) / SR / 2)), 0.0)


def struck(rnd, seconds, modes, contact=0.002, noise_db=-10, bright=5000):
    """A struck steel part: modes excited by a contact of `contact` seconds, plus the contact's own noise. Nothing below
    the lowest mode, so a quick row of blows does not pile up rumble."""
    tap = noise(contact * 4, rnd) * decay(contact * 4, contact)
    rung = normalize(modal(seconds, modes, strike=tap), 0.0)
    knock = normalize(lowpass(noise(min(seconds, contact * 12), rnd) * decay(min(seconds, contact * 12), contact * 1.4), bright), 0.0)
    return highpass(mix((rung, 0), (knock, noise_db)), min(m[0] for m in modes) * 0.6)


def spin(revs, seconds, orders, rnd, rough=0.0):
    """A rotating machine whose speed changes: revs = turns per second (array), orders = [(multiple, level)].
    rough = noise share that beats with the rotation."""
    n = n_of(seconds)
    turns = np.cumsum(np.interp(np.linspace(0, 1, n), np.linspace(0, 1, len(revs)), revs)) / SR
    speed = np.gradient(turns) * SR
    out = np.zeros(n)
    for multiple, level in orders:
        out += np.where(speed * multiple < 16000, level * np.sin(2 * np.pi * (turns * multiple + rnd.random())), 0)
    if rough:
        hiss = bandpass(noise(seconds, rnd), 1400, 0.6)
        out += rough * hiss * (0.6 + 0.4 * np.sin(2 * np.pi * turns * 3))
    return out


def air(seconds, rnd, start=5200, end=2400, attack=0.006, half_life=0.06):
    """Compressed air let go: a hiss whose brightness falls with the pressure, a little throat resonance."""
    hiss = noise(seconds, rnd)
    hiss = sweep(hiss, "low", glide(seconds, start, end), 0.8) + 0.5 * bandpass(noise(seconds, rnd), 1150, 1.6)
    return highpass(hiss, 420) * np.clip(times(seconds) / attack, 0, 1) * decay(seconds, half_life)


def bell_tone(hertz, seconds, rnd, half_life=0.08, soft=0.003):
    """The device tone of the base: a felt hammer on a small steel bar in a housing. Two bars a hair apart (warm, not a
    beep), overtones that are gone before the note, the felt itself."""
    t = times(seconds)
    bars = ((1, 1.0, 1.0), (1.0032, 0.55, 0.9), (2.003, 0.42, 0.5), (2.98, 0.2, 0.34), (4.21, 0.13, 0.2), (6.3, 0.07, 0.1))
    out = sum(level * np.sin(2 * np.pi * hertz * m * t + rnd.uniform(0, 1.5)) * 0.5 ** (t / (half_life * share)) for m, level, share in bars)
    felt = bandpass(noise(seconds, rnd), min(hertz * 2.4, 2200), 1.2) * decay(seconds, 0.007)
    return (out + 0.9 * felt) * (1 - np.exp(-t / soft)) * np.clip((seconds - t) / 0.03, 0, 1)


def hall(x, rnd, seconds=0.5, wet=0.14, bright=0.45, size=0.8):
    """The little room big steel needs."""
    return reverb(x, rnd, seconds, wet, bright, 0.008, 0.3, size)


# ------------------------------------------------------------------ materials (mode tables)

# A steel bin of two to three metres with bulk material in it: short, dull rings, no clear note.
BIN = [(168, 0.045, 1.0), (243, 0.040, 0.9), (331, 0.036, 0.9), (452, 0.030, 0.8), (618, 0.026, 0.75), (839, 0.021, 0.65),
       (1130, 0.017, 0.55), (1480, 0.013, 0.45), (2050, 0.010, 0.32), (2790, 0.007, 0.22)]
# A duct of thin sheet: tighter and brighter.
DUCT = [(214, 0.030, 0.6), (392, 0.034, 0.9), (587, 0.030, 1.0), (871, 0.026, 0.9), (1240, 0.020, 0.8), (1710, 0.015, 0.6),
        (2380, 0.011, 0.45), (3350, 0.008, 0.3)]
# A closed vessel several metres tall: low, long, far away.
VESSEL = [(86, 0.16, 0.7), (131, 0.15, 0.9), (187, 0.13, 1.0), (262, 0.11, 0.95), (349, 0.09, 0.85), (478, 0.07, 0.7),
          (655, 0.055, 0.55), (902, 0.040, 0.4), (1270, 0.028, 0.28), (1830, 0.018, 0.16)]
# A water-filled steel sphere.
SPHERE = [(112, 0.14, 0.7), (173, 0.13, 1.0), (246, 0.12, 1.0), (338, 0.10, 0.9), (447, 0.08, 0.75), (571, 0.065, 0.6),
          (742, 0.05, 0.45), (985, 0.035, 0.3), (1390, 0.02, 0.18)]

# A tall steel tube (telescopic pipe): harmonic but slightly stretched.
def tube(hertz, half_life=0.12):
    return [(hertz * k * (1 + 0.004 * k * k), half_life / (1 + 0.45 * (k - 1)), 1 / k ** 0.6) for k in range(1, 9)]


# ------------------------------------------------------------------ recordings as loop material


def turned(path, seconds, start=0.0, semitones=0.0, blend=0.5):
    """A stretch of a steady recording, re-pitched and closed to a loop of exactly `seconds`."""
    x = source(path)
    need = seconds + blend + 0.02
    x = cut(x, start)
    if semitones:
        x = pitch(x, semitones)
    if len(x) < need * SR:
        x = np.tile(loopable(x, min(blend, len(x) / SR / 3)), int(np.ceil(need * SR / (len(x) * 0.6))))
    x = loopable(x[:n_of(seconds) + int(blend * SR)], blend)
    return fit(x, seconds) / max(np.sqrt(np.mean(x ** 2)), 1e-9)


def even(x, seconds, strength=0.7, window=0.12):
    """Takes the biggest ups and downs out of a loop (periodic slow compressor), so that no spot gives the repeat away."""
    n = n_of(seconds)
    k = np.exp(-0.5 * ((np.minimum(np.arange(n), n - np.arange(n)) / SR) / (window / 2)) ** 2)
    level = np.sqrt(np.maximum(np.fft.irfft(np.fft.rfft(x ** 2) * np.fft.rfft(k / k.sum()), n), 1e-12))
    return x * (np.sqrt(np.mean(x ** 2)) / level) ** strength
