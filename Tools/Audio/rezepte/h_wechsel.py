"""Planet Harvest · helpers of the `wechsel` recipes: cutting one hit out of a recording, a detent click, warm and glassy tones."""
from au_core import *

RPG, KEYS, METAL, IMPACT, HUNDRED = ("kenney_rpg/OGG/", "kenney_ui/", "oga_metal_interactions/metal_interactions/",
                                     "oga_metal_impact/", "rubberduck_100a/")
_paths = {}


def find(pack, name):
    """Path of a recording by pack and bare file name (packs differ in their folders)."""
    if pack not in _paths:
        _paths[pack] = {f.rsplit("/", 1)[1]: f for f in listing(pack)}
    return _paths[pack][name]


def one(x):
    """Peak at 1, so the gains in a mix say how loud a layer really is."""
    return x / max(np.max(np.abs(x)), 1e-9)


def onset(x, share=0.12):
    """Second at which the loudest hit of a recording begins."""
    k = 44
    level = np.abs(x[:len(x) // k * k]).reshape(-1, k).max(axis=1)
    i = int(np.argmax(level))
    while i > 0 and level[max(i - 3, 0):i].max() > share * level[int(np.argmax(level))]:
        i -= 1
    return max(i * k / SR - 0.0005, 0.0)


def hit(pack, name, seconds, semitones=0.0, start=None, fall=0.6):
    """One hit from a recording: from its loudest onset (or `start`), re-pitched, `seconds` long, the last part faded."""
    x = source(find(pack, name))
    x = cut(x, onset(x) if start is None else start)
    if semitones:
        x = pitch(x, semitones)
    x = x[:n_of(seconds)]
    return one(fade(x, 0.0004, len(x) / SR * fall))


def warm(hertz, seconds, half_life, attack=0.004, bright=0.18, rnd=None):
    """Soft instrument tone of human equipment: sine with a little 2nd and 3rd harmonic that die before it, like a small
    speaker behind rubber."""
    n = n_of(seconds)
    f = _curve(hertz, n)
    phase = 2 * np.pi * np.cumsum(f) / SR
    t = times(seconds)
    out = np.sin(phase) + bright * np.sin(2 * phase + 0.4) * 0.5 ** (t / half_life) + bright * 0.7 * np.sin(3 * phase) * 0.5 ** (2 * t / half_life)
    env = np.clip(t / attack, 0, 1) * 0.5 ** (t / half_life)
    return one(fade(out * env, 0, min(0.02, seconds / 3)))


def _curve(value, n):
    if np.isscalar(value):
        return np.full(n, float(value))
    return np.interp(np.linspace(0, 1, n), np.linspace(0, 1, len(value)), value)


def detent(size, rnd, file, seconds=0.13):
    """One step of a steel selector ring. size 0 = small and tight … 1 = wide and heavy. The pawl rides up (tiny scrape),
    drops into the notch (recorded switch), the ring answers (modes) and the housing thumps."""
    tone = 1175.0 * 2 ** (-size)                      # D6 … D5: the ring's lowest mode
    snap_ = hit("kenney_ui", file, 0.05 + 0.03 * size, -2 - 7 * size)
    ringing = one(modal(seconds, [(tone, 0.010 + 0.010 * size, 1), (tone * 1.62, 0.007 + 0.005 * size, 0.6),
                                  (tone * 2.71, 0.004 + 0.003 * size, 0.4)], strike=noise(0.0015, rnd)))
    low = 400.0 * 2 ** (-1.05 * size)
    thump = one(osc(glide(seconds, low * 1.5, low, curve=0.3), seconds) * decay(seconds, 0.008 + 0.012 * size))
    ride = one(bandpass(noise(0.007, rnd), 2600 - 1100 * size, q=1.2) * np.linspace(0.3, 1, n_of(0.007)))
    return lowpass(mix((ride, -20), (snap_, -2 + 2.5 * size, 0.006), (ringing, -7, 0.006), (thump, -7 + 5 * size, 0.006)), 8500 - 3500 * size)


def motor(speed, seconds, rnd, teeth=9, whine=0.4, brush=0.3):
    """Small brushed motor with a gearbox: harmonics of the shaft, the tooth contact above them, brush noise chopped by
    the turning commutator. speed = shaft in hertz over time."""
    f = _curve(speed, n_of(seconds))
    shaft = partials(f, seconds, [0.6, 1, 0.55, 0.7, 0.3, 0.35, 0.15, 0.2], detune=4, rnd=rnd)
    mesh = partials(f * teeth, seconds, [1, 0.35, 0.12], detune=6, rnd=rnd) * (1 + 0.35 * osc(f, seconds))
    chop = 0.5 + 0.5 * osc(f * 3, seconds)
    hiss = bandpass(noise(seconds, rnd), 2600, q=0.8) * chop
    return one(drive(mix((one(shaft), 0), (one(mesh), float(to_db(whine))), (one(hiss), float(to_db(brush)))), 1.4))


def rest(x, seconds, bend=2.5):
    """Lets the last `seconds` die away like a real decay (concave), so nothing stops short."""
    k = min(n_of(seconds), len(x))
    out = x.copy()
    out[-k:] *= np.linspace(1, 0, k) ** bend
    return out
