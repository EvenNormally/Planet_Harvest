"""Planet Harvest · sound recipes: shared parts of footsteps and body sounds (used by r_schritte and r_koerper).

One pair of boots walks on every surface: `boot` is the same sole everywhere (a recorded heel plus the thump of the leg's
weight), the surfaces differ by hardness and by what lies on top. A step presses twice, heel first and the ball of the
foot a little later; `pressure` is that course, and loose material crunches along it.
"""
from au_core import *

RPG = "kenney_rpg/OGG/"
SAND = ["fantozzi_steps/Fantozzi-footsteps/flac/Fantozzi-Sand%s.flac" % k for k in ("L1", "L2", "R3", "R1", "R2")]
STONE = ["fantozzi_steps/Fantozzi-footsteps/flac/Fantozzi-Stone%s.flac" % k for k in ("L1", "R1", "L2", "R2", "R3", "L3")]
HEEL = [RPG + "footstep%02d.ogg" % k for k in (0, 1, 8, 7, 2, 5, 6)]


def blend(*layers):
    """Mix by ear, not by amplitude: a layer is (signal, loudness[, start seconds]); each is brought to that loudness (dB,
    au_core.loudness) first, so recordings of any level can be balanced against synthesis."""
    parts = []
    for layer in layers:
        x, level = layer[0], layer[1]
        parts.append((x, level - loudness(x), layer[2] if len(layer) > 2 else 0.0))
    return mix(*parts)


def strike(path, seconds, semitones=0.0, before=0.0012, out=0.5, within=None):
    """One hit out of a recording: starts at the onset of its hardest blow (looked for in `within` = (from, to) seconds)
    and fades out over the last `out` share of `seconds`."""
    x = source(path)
    if within:
        x = cut(x, *within)
    env = follow(x, 0.0005, 0.008)
    top = int(np.argmax(env))
    low = np.nonzero(env[:top + 1] < env[top] * 0.12)[0]
    start = max((low[-1] if len(low) else 0) - int(before * SR), 0)
    x = x[start:start + int(seconds * SR * 2 ** (semitones / 12)) + 2]
    x = pitch(x, semitones) if semitones else x
    return fade(x, 0.0008, len(x) / SR * out)


def even(x, amount=0.85, release=0.03):
    """Takes the course of loudness out of a recording and keeps its texture, so a new course can be laid over it."""
    env = follow(x, 0.002, release)
    return x / (env / env.max() + 0.03) ** amount


def texture(paths, seconds, rnd, grain=0.05, density=70.0, spread=1.5):
    """Endless steady material (sand, gravel, water) from short recordings: evened out, then laid as overlapping grains."""
    bed = concat(*[(lambda y: y / np.sqrt(np.mean(y ** 2)))(even(trim(source(p), -40))) for p in paths])
    # The first grains only fade in: start later, where the bed is full.
    full = grains(pad(bed, 0, 0.05), seconds + 2 * grain, rnd, grain, density, spread)
    return even(fit(cut(full, 1.5 * grain), seconds), 0.7, 0.05)


def pressure(seconds, toe_at=0.085, toe=0.45, heel_half=0.016, toe_half=0.024, toe_rise=0.014):
    """How hard the sole presses: the heel at once, then the ball of the foot, softer and slower."""
    t = times(seconds)
    heel = np.clip(t / 0.0012, 0, 1) * 0.5 ** (t / heel_half)
    u = t - toe_at
    ball = np.where(u > 0, np.clip(u / toe_rise, 0, 1) * 0.5 ** (np.maximum(u - toe_rise, 0) / toe_half), 0) * toe
    return np.maximum(heel, ball)


def grit(seconds, rnd, per_second, low=2200, high=7500):
    """Single grains cracking under the sole; per_second may follow the pressure."""
    dust = clicks(seconds, rnd, per_second, sharp=1.6)
    return bandpass(dust, low, q=1.1) + 0.7 * bandpass(np.roll(dust, 23), high, q=1.4)


def boot(v, rnd, hard=0.6, toe_at=0.085, toe=-9.0, seconds=0.24):
    """The boot itself. hard 0 (mud) … 1 (steel): a recorded heel, the thump of the weight, the shell of the boot, and
    the ball of the foot after `toe_at` seconds."""
    tune = rnd.uniform(-1.2, 1.2)
    top = 500 * (12 ** hard)
    heel = lowpass(strike(HEEL[v % len(HEEL)], 0.075, tune - 2, out=0.7), top)
    ball = lowpass(strike(HEEL[(v + 3) % len(HEEL)], 0.055, tune + 1, out=0.7), top * 0.7)
    low = rnd.uniform(88, 104)
    thump = osc(glide(0.12, low * 2.1, low, curve=0.35), 0.12) * decay(0.12, 0.016) * fade(np.ones(n_of(0.12)), 0.0012, 0.04)
    shell = modal(0.09, [(rnd.uniform(215, 250), 0.011, 1.0), (rnd.uniform(370, 430), 0.008, 0.7), (rnd.uniform(640, 760), 0.005, 0.5 * hard)],
                  strike=noise(0.003, rnd))
    out = blend((heel, -20), (thump, -35), (fade(shell, 0, 0.03), -23), (ball, -20 + toe, toe_at))
    return fit(out, seconds)


def plate(seconds, rnd, modes, hold=1.0, strike_ms=2.0):
    """A struck plate or stone: modes (hertz, half-life, level) whose shares change with the spot that was hit."""
    spot = [(f * rnd.uniform(0.992, 1.008), h * hold, a * rnd.uniform(0.45, 1.0)) for f, h, a in modes]
    return fade(modal(seconds, spot, strike=noise(strike_ms / 1000, rnd)), 0, seconds * 0.4)


def bubble(rnd, hertz, half=0.014, rise=0.35):
    """An air bubble: a sine that dies fast and climbs as the bubble nears the surface (small bubble = high)."""
    t = times(half * 8)
    return osc(hertz * (1 + rise * (t / t[-1]) ** 0.7), half * 8) * decay(half * 8, half) * np.clip(t / 0.002, 0, 1)
