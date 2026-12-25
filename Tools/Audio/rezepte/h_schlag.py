"""Planet Harvest · sound recipes: helpers of the group `schlag` (hits, impacts, breaking, explosions).

Layers are balanced by `stack`: every layer first gets the same short-time level, so its decibel number says how loud it
sits in the sound whatever the recording's own level was. `dense` brings the result to the loudness its class needs."""
from au_core import *

BFH = "rubberduck_break/bfh1_%s.ogg"
DUCK = "rubberduck_100a/%s.ogg"
DUCK2 = "rubberduck_100b/sfx100v2_%s.ogg"

# Recordings that are one or a few small stones: the pool for chips, debris and rubble.
STONES = [BFH % n for n in ("rock_falling_02", "rock_falling_04", "rock_falling_05", "rock_falling_06", "rock_falling_08",
                            "rock_falling_09", "rock_breaking_02", "rock_breaking_03", "rock_hit_01")] \
    + [DUCK2 % n for n in ("stones_01", "stones_02", "stones_03")]
TWIGS = [BFH % n for n in ("wood_breaking_01", "wood_breaking_02", "wood_breaking_03", "wood_breaking_04",
                           "wood_falling_01", "wood_falling_02", "hit_09", "hit_05")]


def unit(x, window=0.03):
    """Scales a signal so that its loudest 30 ms have RMS 0.2."""
    k = min(n_of(window), len(x))
    power = np.concatenate([[0.0], np.cumsum(mono(x) ** 2)])
    top = np.sqrt(max((power[k:] - power[:-k]).max(), 0) / n_of(window))
    return x * (0.2 / max(top, 1e-9))


def stack(*layers):
    """mix() with every layer brought to the same level first: (signal, decibel, start_seconds)."""
    return mix(*[(unit(l[0]),) + tuple(l[1:]) for l in layers])


def onset(x, threshold=-16.0):
    """Cuts a recording to where it really begins, so the sound sits on the frame of its event."""
    env = follow(x, 0.0005, 0.02)
    first = np.nonzero(env > env.max() * db(threshold))[0][0]
    return fade(x[max(first - int(0.0015 * SR), 0):], 0.0008)


def rec(path, semitones=0.0, length=None, start=0.0, out=0.05, threshold=-16.0):
    """A recording from its onset on: re-pitched, cut to `length`, faded out."""
    x = onset(source(path), threshold)
    if start:
        x = fade(cut(x, start), 0.002)
    if semitones:
        x = pitch(x, semitones)
    if length:
        x = x[:n_of(length)]
    return fade(x, 0, min(out, len(x) / SR * 0.7))


def pieces(paths, rnd, count, length=(0.03, 0.09)):
    """Single short events cut out of recordings: at the loud moments, each with a clean start and a fall."""
    found = []
    loaded = {p: source(p) for p in paths}
    for _ in range(count):
        x = loaded[paths[rnd.integers(len(paths))]]
        k = n_of(0.004)
        blocks = np.abs(x[:len(x) // k * k]).reshape(-1, k).max(axis=1)
        rise = np.nonzero((blocks[1:] > 2.2 * blocks[:-1]) & (blocks[1:] > blocks.max() * 0.12))[0]
        at = (rise[rnd.integers(len(rise))] if len(rise) else int(np.argmax(blocks))) * k
        size = n_of(rnd.uniform(*length))
        piece = x[at:at + size]
        if len(piece) < 200:
            continue
        piece = piece / max(np.abs(piece).max(), 1e-6)
        found.append(fade(piece * decay(len(piece) / SR, size / SR * 0.35)[:len(piece)], 0.0008, len(piece) / SR * 0.4))
    return found


def scatter(seconds, rnd, events, moments, semitones=(-4, 4), level=(-14, 0), size=None):
    """Places events at the given moments (s), each with its own pitch and level. size(t) → extra decibels over time."""
    out = np.zeros(n_of(seconds))
    for t in moments:
        x = pitch(events[rnd.integers(len(events))], rnd.uniform(*semitones))
        g = db(rnd.uniform(*level) + (size(t) if size else 0.0))
        at = int(t * SR)
        x = x[:max(len(out) - at, 0)]
        out[at:at + len(x)] += x * g
    return out


def moments(rnd, count, start, end, lean=1.0):
    """`count` random moments between start and end; lean > 1 crowds them at the start, < 1 at the end."""
    return np.sort(start + (end - start) * rnd.random(count) ** lean)


def burst(seconds, half_life, rnd, points):
    """Decaying noise with a drawn spectrum."""
    return shaped_noise(seconds, rnd, points) * decay(seconds, half_life)


def thump(seconds, top, low, half_life, amount=1.5, curve=0.35):
    """A blow into something heavy: a tone falling fast from `top` to `low` hertz, saturated so small speakers carry it."""
    return drive(osc(glide(seconds, top, low, curve=curve), seconds, phase=0.12) * decay(seconds, half_life), amount)


def arc(seconds, rnd, rate=110.0, points=((300, -18), (1500, -4), (4000, 0), (9000, -10), (16000, -30))):
    """Electric arc: noise that restrikes at an uneven rate, each strike dying within a few milliseconds."""
    n = n_of(seconds)
    env, at = np.zeros(n), 0
    while at < n:
        gap = int(SR / rate * rnd.uniform(0.35, 1.7))
        k = min(gap, n - at)
        env[at:at + k] = rnd.uniform(0.3, 1.0) * np.exp(-np.arange(k) / SR / 0.003)
        at += gap
    return shaped_noise(seconds, rnd, list(points)) * lowpass(env, 2500)


def bell_tone(seconds, hertz, half_life, rnd, detune=6.0, ratios=(1, 2.0, 2.76, 5.4), levels=(1, 0.28, 0.3, 0.12)):
    """Glassy alien tone: each partial is a pair a few cents apart (slow beating), high partials die first."""
    modes = []
    for ratio, level in zip(ratios, levels):
        for side in (-1, 1):
            shift = 2 ** (side * rnd.uniform(0.4, 1.0) * detune / 1200)
            modes.append((hertz * ratio * shift, half_life / ratio ** 0.7, level * 0.5))
    return modal(seconds, modes)


def ending(x, seconds):
    return fade(x, 0, seconds)


def dense(x, target, most=14.0):
    """Raises the average level under a fixed peak (soft clipping, like tape) until the loudness reaches `target` dB at the
    kit's peak of -3 dBFS, by `most` decibels at the utmost. Short transients are rounded, the body comes up."""
    x = normalize(highpass(x, 25), 0)
    y = x
    for step in np.arange(0, most + 0.1, 1.0):
        y = np.tanh(x * db(step)) if step else x
        if loudness(normalize(y, -3)) >= target:
            break
    return y


def close(x, seconds, fade_out):
    """Cuts to `seconds` and lets the end die away inside that length (for sounds whose room rings on longer)."""
    return fade(x[:n_of(seconds)], 0, fade_out)
