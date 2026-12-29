"""Planet Harvest · sound recipes: ambience. Fourteen beds the game mixes from where the player is, the head crossing the
water, single gusts.

How they fit together: wind beds are air only (AmbWindOpen low and round, AmbWindHigh thin); life beds have little air of
their own and many small, soft, irregular events, so wind + life sounds like one place. The beds have different lengths, so
two of them together do not repeat as a pair. No event stands out: what you could recognise, you would count.
Everything runs on a ring (h_umgebung), there are no seams. Notes come from D major pentatonic, loosely tuned.
"""
from au_core import *
from rezepte.h_umgebung import *

NOTE = {"D3": 146.8, "E3": 164.8, "Fs3": 185.0, "A3": 220.0, "B3": 246.9, "D4": 293.7, "E4": 329.6, "Fs4": 370.0, "A4": 440.0,
        "B4": 493.9, "D5": 587.3, "E5": 659.3, "Fs5": 740.0, "A5": 880.0, "B5": 987.8, "D6": 1174.7, "E6": 1318.5, "Fs6": 1480.0,
        "A6": 1760.0, "B6": 1975.5, "D7": 2349.3, "E7": 2637.0, "Fs7": 2960.0, "A7": 3520.0}
LEAVES = ["tinyworlds_steps/leaves01.ogg", "tinyworlds_steps/leaves02.ogg"]
GRASS = ["fantozzi_steps/Fantozzi-footsteps/flac/Fantozzi-Sand%s%d.flac" % (side, k) for side in "LR" for k in (1, 2, 3)]
SURF = ["oga_beach_waves/wave_0%d_cc0-18363__jasinski__alkaibeach.flac" % k for k in (1, 2, 3, 4)]
RIPPLE = ["oga_water_waves/wave_0%d_cc0-11505__transitking__wavesound.flac" % k for k in (1, 2, 3, 4)]


def _together(files, low=None):
    """Several short recordings end to end (each trimmed), as food for `carpet`."""
    parts = [trim(take(f), -34) for f in files]
    out = np.concatenate([p / max(np.sqrt(np.mean(p ** 2)), 1e-9) for p in parts])
    return highpass(out, low, 4) if low else out


# ------------------------------------------------------------------ wind


def AmbWindOpen(v, rnd):
    """Wind over open ground: ten bands of noise under one slow gust (a round body at 150–600 Hz, air above that opens
    with the gust), and dry grass far down in it, recorded steps in grass and sand scattered to a carpet."""
    L = 16
    gust = gusts(L, rnd, 2 / L, 0.4, 0.5)
    air = wind(L, rnd, [(40, -16), (100, -5), (220, 0), (500, -2), (1000, -7), (2000, -13), (4000, -21), (8000, -32), (16000, -46)],
               gust, strength=0.36, wide=0.8, restless=0.24)
    grass = carpet(_together(GRASS, 1800), L, rnd, 0.14, 45, 4, level=np.exp(0.7 * np.roll(gust, int(0.4 * SR))))
    return mix((air, 0), (ring_band(grass, 1800, 7000), -21))


def AmbWindHigh(v, rnd):
    """Wind over bare rock: less body, more edge; four faint whistles where it breaks at the stone, each noise around a
    pitch that rises and falls with its own gust, never a clean tone, never all at once."""
    L = 15
    gust = gusts(L, rnd, 2 / L, 0.5, 0.4)
    air = wind(L, rnd, [(40, -30), (120, -14), (300, -3), (700, 0), (1400, -3), (2800, -9), (5000, -16), (9000, -27), (16000, -42)],
               gust, strength=0.36, wide=0.85, restless=0.26)
    out = [(air, 0)]
    for hertz, sway, width, level in ((520, 0.13, 75, -13), (790, 0.16, 95, -14), (1130, 0.15, 130, -16), (1640, 0.12, 190, -19)):
        own = unit(0.6 * gust + 0.8 * drift(L, rnd, 1 / L, 0.5, 0.6))
        out.append((whistle(L, rnd, hertz, sway, width, own, 0.9), level))
    return mix(*out)


def AmbGust(v, rnd):
    """One gust passing from one side to the other: swells, brightens, falls. 1: broad, over the plain; 2: through grass
    (recorded steps in grass, scattered); 3: thinner, with a breath of whistle over an edge."""
    seconds = (3.4, 3.0, 3.8)[v]
    n = n_of(seconds)
    top = (0.46, 0.38, 0.52)[v]
    u = np.linspace(0, 1, n)
    swell = np.sin(np.pi * u ** (np.log(0.5) / np.log(top))) ** 2
    points = ([(60, -12), (150, -2), (350, 0), (900, -5), (2000, -12), (5000, -22), (12000, -38)],
              [(60, -20), (180, -5), (450, 0), (1200, -4), (3000, -9), (6000, -16), (12000, -30)],
              [(60, -30), (200, -10), (500, -1), (1100, 0), (2500, -6), (6000, -17), (12000, -32)])[v]
    air = wind(seconds, rnd, points, 3.0 * swell - 1.4, strength=0.55, wide=0.8, restless=0.22)
    out = [(air, 0)]
    if v == 1:
        grass = carpet(_together(GRASS + LEAVES, 1500), seconds, rnd, 0.12, 70, 4)
        out.append((ring_band(grass, 1500, 8000), -9))
    if v == 2:
        out.append((whistle(seconds, rnd, 690, 0.10, 90, 2.4 * swell - 1.2, 0.8), -9))
        out.append((whistle(seconds, rnd, 1010, 0.12, 130, 2.4 * swell - 1.3, 0.9), -13))
    out = mix(*out)
    ears = []
    for c in range(2):
        late = (0.05 if (c == 0) == (v != 1) else -0.05)
        w = np.clip(u - late * (1 - u) * u * 4, 0, 1)
        ears.append(np.sin(np.pi * w ** (np.log(0.5) / np.log(top))) ** 2.2)
    level = np.stack(ears, axis=1)
    level = level + db(-27) * np.clip((1 - u) / 0.3, 0, 1)[:, None] ** 2
    return onset(out * level)


# ------------------------------------------------------------------ life


def AmbMeadow(v, rnd):
    """Meadow: grass moving in waves (recorded steps in grass, scattered), a far choir of tiny purring creatures that
    never stops and never stands out, and six nearer ones that answer each other: soft tones with a glassy partial,
    beaten 14–30 times a second, low (700–1900 Hz) and slow against any cricket."""
    L = 15
    gust = gusts(L, rnd, 1 / L, 0.4, 0.5)
    grass = calm(carpet(_together(GRASS + LEAVES, 1200), L, rnd, 0.16, 170, 5, level=np.exp(0.7 * gust), scatter=1.0))
    blades = wind(L, rnd, [(600, -30), (1500, -8), (3000, 0), (6000, -4), (12000, -20)], gust, 0.5, 0.85, 0.35)
    grass = curve(mix((unit(grass), 0), (blades, -3)), [(600, -14), (1500, 0), (2600, 0), (5000, -8), (12000, -26)])
    air = wide_noise(L, rnd, [(80, -20), (200, -4), (500, 0), (1200, -6), (3000, -16), (9000, -34)], 0.8)
    far = silence(L, True)
    for at in spread(L, rnd, 110, 1.0):
        hertz = rnd.choice([NOTE[k] for k in ("D6", "E6", "Fs6", "A6", "B6", "D7")]) * 2 ** rnd.uniform(-0.05, 0.05)
        place(far, chirr(rnd, hertz, rnd.uniform(0.3, 0.9), rnd.uniform(16, 34), rnd.uniform(-0.1, 0.1), 0.15), at,
              rnd.uniform(-7, 0), rnd.uniform(-0.9, 0.9))
    purrs = unit(room(far, rnd, 1.6, 0.35))
    near = silence(L, True)
    singers = [("A5", 21, 0.55, -0.6, 6), ("D6", 27, 0.40, 0.5, 6), ("Fs5", 15, 0.80, 0.15, 4), ("E6", 30, 0.30, -0.25, 7),
               ("B5", 18, 0.65, 0.8, 5), ("A6", 25, 0.35, -0.85, 5)]
    for note, rate, length, side, calls in singers:
        size = rnd.uniform(-3, 0)
        for at in spread(L, rnd, calls, 0.95):
            for k in range(rnd.integers(1, 4)):
                hertz = NOTE[note] * 2 ** rnd.uniform(-0.04, 0.04) * (1 + 0.03 * k)
                place(near, chirr(rnd, hertz, length * rnd.uniform(0.6, 1.25), rate, rnd.uniform(0.05, 0.16) * rnd.choice([-1, 1]), 0.22),
                      at + k * length * 1.15, size + rnd.uniform(-5, 0) - 2 * k, side)
    near = ring_band(near, 300, 4200)
    return mix((unit(grass), -5.5), (air, -10), (purrs, -9), (unit(mix((near, 0), (room(near, rnd, 0.9, 0.4), -5))), -2))


def AmbForest(v, rnd):
    """Deep forest, calm (#577): mostly quiet. Leaves (recorded, scattered) stir only while a gust passes, over a breath of
    dark air. Nine far events in 32 seconds take turns in one timetable, so no two ever sound together: wood that creaks
    under the load (door creaks slowed down to trunks, stick-slip knocking on wooden modes) and three kinds of animals:
    soft swoops that open upwards and sink back, a falling question (both with a glassy partial no throat on Earth has),
    a recorded creature re-pitched and dulled by distance. The room is short enough to fall silent before the next one."""
    L = 32
    gust = gusts(L, rnd, 2 / L, 0.25, 0.5)
    leaves = calm(carpet(_together(LEAVES, 700), L, rnd, 0.2, 50, 5, level=np.exp(1.2 * gust), scatter=1.0), 0.02, 0.3)
    leaves = curve(leaves, [(400, -16), (1000, -1), (2000, 0), (4500, -9), (12000, -28)])
    canopy = wind(L, rnd, [(60, -18), (160, -4), (350, 0), (800, -6), (2000, -16), (5000, -30), (12000, -48)], gust, 0.45, 0.8, 0.2)
    far = silence(L, True)
    trunk = [(178, 0.03, 0.8), (297, 0.022, 1.0), (468, 0.016, 0.7), (735, 0.011, 0.45), (1130, 0.007, 0.25)]
    turns = ("swoop", "door", "question", "creature", "trunk", "swoop", "question", "trunk", "creature")
    creatures = iter((("oga_alien_animals/Alien animals/alien 6.wav", -3), ("oga_alien_animals/Alien animals/alien 7.wav", -8)))
    for kind, at in zip(turns, spread(L, rnd, len(turns), 0.45)):
        side, level = rnd.uniform(-0.9, 0.9), rnd.uniform(-6, 0)
        if kind in ("door", "trunk"):
            if kind == "door":
                wood = lowpass(pitch(trim(source("kenney_rpg/OGG/creak1.ogg"), -30), -8), 1500, 4)
            else:
                wood = creak(rnd, rnd.uniform(0.5, 1.0), (rnd.uniform(9, 16), rnd.uniform(20, 38)), trunk)
            wood = fade(even(highpass(wood, 150, 4)), min(0.15, len(wood) / SR / 3), 0.2)
            place(far, wood, at, level - 5, side)
        elif kind == "swoop":
            base = NOTE["A4"] * 2 ** rnd.uniform(-0.1, 0.1)
            for j, (first, last, length) in enumerate(((0.72, 0.98, 0.55), (1.06, 0.80, 0.8))):
                u = np.linspace(0, 1, n_of(length))
                track = base * (first + (last - first) * u ** 0.7) * (1 + 0.012 * np.sin(2 * np.pi * 7 * length * u))
                call = voice(track, rnd, [(430, 220, 1.0), (1100, 260, 0.25)], 1.3, 0.15, 0.2, 0.22)
                place(far, even(call * np.sin(np.pi * u) ** 1.2), at + 0.62 * j, level - 1.5 * j, side)
        elif kind == "question":
            u = np.linspace(0, 1, n_of(rnd.uniform(0.8, 1.2)))
            call = voice(NOTE["D5"] * 2 ** (rnd.uniform(-0.1, 0.1) + 0.22 * np.sin(np.pi * u ** 0.6) - 0.42 * u), rnd,
                         [(620, 260, 1.0), (1500, 300, 0.3)], 1.2, 0.18, 0.15, 0.15)
            place(far, even(call * np.sin(np.pi * u ** 0.7) ** 1.3), at, level, side)
        else:
            name, tune = next(creatures)
            place(far, even(fade(trim(pitch(source(name), tune), -30), 0.05, 0.12)), at, level, side)
    far = ring_band(far, 160, 1700, 1)
    distant = unit(mix((far, -4), (room(far, rnd, 1.5, 0.25, 1.4), -3)))
    return mix((unit(leaves), -10), (canopy, -13), (distant, 0))


def AmbMushroom(v, rnd):
    """Mushroom forest: a slow breath through hollow stalks (noise around five low notes, each swelling on its own),
    spore caps that pop softly (a bubble tone with a puff of dust), drops falling from the caps. A soft, damp room.
    Few events on purpose (#577)."""
    L = 24
    out = []
    breath = [drift(L, rnd, 1 / L, 0.28, 0.5) for _ in range(5)]
    for k, (note, width, level) in enumerate((("D3", 45, -12), ("A3", 60, -6), ("D4", 75, -6), ("E4", 85, -9), ("A4", 100, -11))):
        out.append((whistle(L, rnd, NOTE[note], 0.02, width, breath[k], 0.75), level))
        out.append((whistle(L, rnd, NOTE[note] * (1 + 0.004 * (k - 2)), 0.008, 2.5, breath[k], 0.9), level - 6))
        hollow = wide_noise(L, rnd, [(100, -40), (NOTE[note] * 2.1, -8), (NOTE[note] * 3.2, 0), (NOTE[note] * 5, -10), (9000, -50)], 0.8)
        out.append((unit(hollow * np.exp(0.8 * np.roll(breath[k], int(0.2 * SR)))[:, None]), level - 5))
    damp = silence(L, True)
    for at in spread(L, rnd, 11, 0.6):
        side, size = rnd.uniform(-0.9, 0.9), rnd.uniform(-9, 0)
        for j in range(rnd.integers(1, 4)):
            hertz = rnd.uniform(210, 560)
            puff = bandpass(noise(0.16, rnd), rnd.uniform(900, 2200), q=0.9) * decay(0.16, rnd.uniform(0.012, 0.03))
            pop = mix((bubble(hertz, 0.13, 0.8, 1.4), 0), (fade(puff, 0.002, 0.05), -5, 0.004))
            place(damp, lowpass(pop, 3500), at + 0.13 * j * rnd.uniform(0.7, 1.6), size - 2.5 * j, side)
    for at in spread(L, rnd, 9, 0.7):
        place(damp, drip(rnd, rnd.uniform(800, 1900)), at, rnd.uniform(-13, -6), rnd.uniform(-1, 1))
    out.append((unit(mix((damp, 0), (room(damp, rnd, 1.3, 0.4), -8))), 7))
    dust = wide_noise(L, rnd, [(500, -40), (1500, -10), (3500, 0), (6000, -5), (12000, -25)], 0.85)
    out.append((dust * np.exp(0.6 * breath[1])[:, None], -15))
    return mix(*out)


def AmbMarsh(v, rnd):
    """Marsh and tentacle jungle: recorded bubbling slowed down and scattered, single big bubbles in clusters, throaty
    pulses of three hidden animals (12–34 knocks a second on wet formants), thick air, and a faint glow: two glassy
    notes that come and go. Few events on purpose (#577)."""
    L = 24
    slow = drift(L, rnd, 1 / L, 0.3, 0.6)
    air = wide_noise(L, rnd, [(60, -14), (140, -2), (300, 0), (700, -7), (1600, -17), (5000, -34), (12000, -52)], 0.75)
    air = air * np.exp(0.2 * slow)[:, None]
    brew = pitch(source("rubberduck_water/loop_bubbles_02.ogg"), -7)
    brew = carpet(highpass(brew, 120), L, rnd, 0.5, 5, 3, level=np.exp(0.4 * drift(L, rnd, 1 / L, 0.4, 0.6)))
    deep = carpet(take("oga_swamp/bubbling_2.ogg", 4.0, 10.5), L, rnd, 0.6, 4, 2)
    wet = silence(L, True)
    for at in spread(L, rnd, 10, 0.6):
        side, size, base = rnd.uniform(-0.9, 0.9), rnd.uniform(-8, 0), rnd.uniform(190, 480)
        for j in range(rnd.integers(2, 7)):
            place(wet, bubble(base * rnd.uniform(0.8, 1.6), 0.13, 1.0, 1.5), at + rnd.uniform(0, 0.5), size + rnd.uniform(-7, 0),
                  np.clip(side + rnd.uniform(-0.15, 0.15), -1, 1))
    for at in spread(L, rnd, 18, 0.8):
        place(wet, bubble(rnd.uniform(800, 2300), 0.12, 1.0, 1.8), at, rnd.uniform(-16, -7), rnd.uniform(-1, 1))
    throats = [(16, 24, [(290, 0.016, 1.0), (520, 0.010, 0.6), (1050, 0.006, 0.2)], -0.65, 0.55, 2),
               (22, 34, [(430, 0.012, 1.0), (760, 0.008, 0.6), (1420, 0.005, 0.25)], 0.55, 0.38, 3),
               (12, 18, [(215, 0.022, 1.0), (390, 0.013, 0.7), (840, 0.007, 0.2)], 0.1, 0.75, 2)]
    for low, high, modes, side, length, calls in throats:
        for at in spread(L, rnd, calls, 0.95):
            tune = 2 ** rnd.uniform(-0.12, 0.12)
            croak = creak(rnd, length * rnd.uniform(0.6, 1.3), (low * tune, high * tune), [(hz * tune, t, a) for hz, t, a in modes])
            place(wet, lowpass(croak / np.abs(croak).max(), 2200), at, rnd.uniform(-12, -6), side)
    wet = unit(mix((wet, 0), (room(wet, rnd, 1.1, 0.25), -6)))
    glow = mix((whistle(L, rnd, NOTE["D6"], 0.004, 2.5, drift(L, rnd, 1 / L, 0.3, 0.5), 0.8), 0),
               (whistle(L, rnd, NOTE["A6"] * 1.004, 0.004, 3, drift(L, rnd, 1 / L, 0.3, 0.5), 0.8), -4))
    return mix((air, -12), (brew, -10), (deep, -14), (wet, 0), (glow, -26))


def AmbCrystal(v, rnd):
    """Crystal steppe: thin wind, and what it does to thousands of crystals: many tiny, soft glass taps (each a pair of
    slightly detuned bars with inharmonic partials), denser while the gust lasts, in a wide bright room; behind them a
    few crystals that sing, noise a few hertz wide."""
    L = 16
    gust = gusts(L, rnd, 1 / L, 0.4, 0.5)
    air = wind(L, rnd, [(60, -34), (200, -16), (500, -5), (1100, 0), (2500, -5), (5000, -11), (9000, -20), (16000, -36)], gust, 0.32, 0.85, 0.22)
    glass = silence(L, True)
    notes = [NOTE[k] for k in ("A5", "D6", "E6", "Fs6", "A6", "B6", "D7", "E7", "Fs7", "A7")]
    for at in rnd.uniform(0, L, 420):
        blow = gust[int(at * SR) % len(gust)]
        if rnd.random() > 0.12 + 0.4 * np.clip(0.5 + 0.45 * blow, 0, 1.4):
            continue
        hertz = rnd.choice(notes) * 2 ** rnd.uniform(-0.03, 0.03)
        ring_ = rnd.uniform(0.05, 0.22) * (1500 / hertz) ** 0.4
        bar = [(hertz, ring_, 1.0), (hertz * 1.0045, ring_ * 0.9, 0.6), (hertz * 2.756, ring_ * 0.35, 0.22), (hertz * 1.51, ring_ * 0.6, 0.15)]
        tap = fade(modal(min(ring_ * 7, 1.4), bar), rnd.uniform(0.0015, 0.004), 0.05)
        place(glass, tap, at, rnd.uniform(-15, -3) - 4 * np.log2(max(hertz / 1500, 1)), rnd.uniform(-1, 1))
    glass = ring_band(glass, 500, 6500)
    glass = unit(mix((glass, 0), (room(glass, rnd, 2.2, 0.7), -4)))
    song = []
    for note, level in (("D5", 0), ("A5", -2), ("E6", -5), ("A6", -9), ("D7", -12)):
        song.append((whistle(L, rnd, NOTE[note] * 2 ** rnd.uniform(-0.01, 0.01), 0.003, 2.5, drift(L, rnd, 1 / L, 0.3, 0.5), 0.9), level))
    return mix((air, -4), (glass, -3), (unit(mix(*song)), -14))


# ------------------------------------------------------------------ water


def AmbShoreSea(v, rnd):
    """Sea: four waves of different size and distance, made from recorded beach waves laid out over 5–7 s each; every wave
    gets a low push when it breaks, foam that fizzes out while the water draws back, and pebbles rolling after it
    (recorded gravel). Behind them the surf that never stops."""
    L = 16
    out = silence(L, True)
    surf = wide_noise(L, rnd, [(40, -12), (90, -3), (200, 0), (500, -4), (1200, -9), (3000, -18), (8000, -32), (16000, -48)], 0.8)
    surf = surf * np.exp(0.22 * drift(L, rnd, 1 / L, 0.4, 0.6))[:, None]
    gravel = _together(["tinyworlds_steps/gravel.ogg"], 900)
    for k, (at, seconds, level, side) in enumerate(((0.0, 6.6, 0, -0.3), (4.5, 5.6, -3.5, 0.45), (8.1, 6.4, -1, 0.1), (12.6, 5.4, -4, -0.5))):
        body = flow(take(SURF[k], 0, (None, None, None, 2.35)[k]), seconds, rnd, 0.22, 0.28, (0.86, 0.94, 0.8, 1.0)[k])
        second = fade(flow(take((RIPPLE[2], SURF[2], RIPPLE[1], SURF[0])[k]), seconds * 0.8, rnd, 0.2, 0.25, 0.9), 1.0, 1.8)
        body = mix((body / np.sqrt(np.mean(body ** 2)), 0), (highpass(second, 160) / np.sqrt(np.mean(second ** 2)), -8, seconds * 0.12))
        body = body[:n_of(seconds)]
        crest = (np.argmax(follow(body, 0.3, 0.6)) + 1) / SR
        t = times(seconds)
        push = lowpass(noise(seconds, rnd), 170, 4) * np.exp(-((t - crest) / 0.55) ** 2)
        run = np.clip((t - crest + 0.5) / 0.8, 0, 1) * np.exp(-np.clip(t - crest - 0.3, 0, None) / 1.1)
        foam = np.stack([shaped_noise(seconds, rnd, [(900, -30), (2500, -5), (4500, 0), (8000, -6), (16000, -24)]) for _ in range(2)], axis=1)
        fizz = np.stack([bandpass(clicks(seconds, rnd, 900 * run, 1.5), 4200, q=0.8) for _ in range(2)], axis=1)
        roll = np.clip((t - crest - 0.5) / 0.7, 0, 1) * np.exp(-np.clip(t - crest - 1.2, 0, None) / 0.7)
        stones = carpet(gravel, seconds, rnd, 0.06, 90, 5)
        wave = mix((body, 0), (push * 4, -4), (foam * 4 * run[:, None], -14), (fizz / max(np.std(fizz), 1e-9) * 0.5, -12),
                   (stones * roll[:, None], -13))
        wave = fade(wave, 1.2, 1.8)
        wave = wave * np.array([np.cos((side + 1) * np.pi / 4), np.sin((side + 1) * np.pi / 4)]) * 1.2 * 0.6 + wave[:, ::-1] * 0.25
        place(out, wave, at, level)
    out = curve(unit(out), [(40, -14), (90, -5), (200, 0), (4000, 0), (7000, -3), (14000, -10)])
    return mix((out, 0), (surf, -9))


def AmbShoreLake(v, rnd):
    """Lake: small laps against the bank, each cut from recorded wavelets, no two alike and never in step; a gurgle of
    bubbles caught under the edge; a thin wash from a recorded brook, dulled, that ties them together."""
    L = 13
    laps, wet = silence(L, True), silence(L, True)
    for k, at in enumerate(spread(L, rnd, 10, 0.8)):
        raw = highpass(take(RIPPLE[(1, 2, 3, 1, 0, 2, 1, 3, 2, 3)[k]]), 190, 4)
        length = min(len(raw) / SR, rnd.uniform(1.3, 2.4))
        start = rnd.uniform(0, max(len(raw) / SR - length, 0.01))
        lap = flow(cut(raw, start, start + length), length * rnd.uniform(1.0, 1.5), rnd, 0.14, 0.12, rnd.uniform(0.85, 1.2))
        lap = fade(lap / np.sqrt(np.mean(lap ** 2)), 0.35 * len(lap) / SR, 0.55 * len(lap) / SR)
        side = (-0.5, 0.35, -0.1, 0.6, -0.35, 0.1, -0.6, 0.45, 0.2, -0.2)[k]
        place(laps, lap * np.array([np.cos((side + 1) * np.pi / 4), np.sin((side + 1) * np.pi / 4)]) * 1.3, at, rnd.uniform(-5, 0))
        for _ in range(rnd.integers(3, 9)):
            place(wet, bubble(rnd.uniform(330, 1200), 0.15, 1.0, 1.4), at + rnd.uniform(0.2, 1.3), rnd.uniform(-10, 0),
                  np.clip(side + rnd.uniform(-0.3, 0.3), -1, 1))
    sway = np.exp(0.25 * drift(L, rnd, 1 / L, 0.5, 0.6))
    brook = calm(carpet(source("rubberduck_water/loop_water_02.ogg"), L, rnd, 0.4, 20, 3, level=sway, scatter=0.9))
    wash = mix((unit(brook), 0), (wide_noise(L, rnd, [(150, -8), (400, 0), (2000, -8), (8000, -26)], 0.8) * sway[:, None], -4))
    wash = unit(curve(wash, [(150, -10), (400, 0), (1200, -4), (3000, -10), (8000, -22)]))
    laps = curve(unit(laps), [(150, -8), (300, 0), (3000, 0), (6000, -5), (14000, -14)])
    wet = unit(mix((wet, 0), (room(wet, rnd, 0.6, 0.5), -8)))
    return mix((laps, 0), (wet, -10), (wash, -6))


def AmbUnderwater(v, rnd):
    """Under water: a wide, slow rumble of moving water and strings of bubbles that climb past the ears. The game dulls
    everything above 650 Hz here, so all of it lives between 90 and 600 Hz."""
    L = 10
    swell = drift(L, rnd, 1 / L, 0.4, 0.5)
    rumble = wide_noise(L, rnd, [(35, -12), (80, -2), (160, 0), (320, -3), (600, -10), (1200, -22), (3000, -40), (9000, -60)], 0.7, 160)
    rumble = rumble * np.exp(0.25 * swell)[:, None]
    out = [(rumble, 0)]
    for hertz, width, level in ((185, 45, -7), (262, 60, -8), (395, 80, -11)):
        out.append((whistle(L, rnd, hertz, 0.08, width, drift(L, rnd, 1 / L, 0.6, 0.5), 0.6), level))
    rise = silence(L, True)
    for at in spread(L, rnd, 8, 0.9):
        side, base, size = rnd.uniform(-0.8, 0.8), rnd.uniform(170, 330), rnd.uniform(-6, 0)
        count, step = rnd.integers(4, 10), rnd.uniform(0.07, 0.15)
        for j in range(count):
            place(rise, bubble(base * (1 + 0.09 * j) * rnd.uniform(0.85, 1.25), 0.13, 1.0, 1.9), at + j * step * rnd.uniform(0.6, 1.4),
                  size - 9 * j / count + rnd.uniform(-4, 0), np.clip(side + 0.04 * j, -1, 1))
    gulp = pitch(source("rubberduck_water/loop_bubbles_1.ogg"), -14)
    gulp = carpet(gulp, L, rnd, 0.7, 5, 2)
    rise = ring_band(rise, 100, 900)
    out += [(unit(mix((rise, 0), (room(rise, rnd, 1.2, 0.05), -4))), -2), (unit(ring_band(gulp, 120, 700)), -8)]
    return mix(*out)


def SplashIn(v, rnd):
    """The head goes under: the slap of the surface (recorded splashes), the push of water closing overhead, the sound
    going dull within a quarter of a second, and bubbles torn down that climb back up."""
    seconds = (1.05, 0.9)[v]
    slap = trim(source(("rubberduck_water/splash_08.ogg", "rubberduck_water/splash_14.ogg")[v]), -26, 0.001)
    slap = pitch(slap / np.abs(slap).max(), (-3, -5)[v])
    second = trim(source(("rubberduck_water/splash_07.ogg", "rubberduck_water/splash_03.ogg")[v]), -26, 0.001)
    second = pitch(second / np.abs(second).max(), (-6, -2)[v])
    burst = shaped_noise(0.5, rnd, [(150, -8), (500, 0), (1500, -3), (5000, -10), (14000, -24)]) * adsr(0.5, 0.004, 0.45, 0, 0.05, 2.5)
    above = fit(mix((slap, 0), (second, -5, 0.015), (burst, -4)), seconds)
    above = sweep(above, "low", line(seconds, [(0, 9000), (0.05, 7000), (0.24, 700), (seconds, 420)]), 0.8)
    push = bandpass(noise(0.34, rnd), (230, 280)[v], q=1.3) * adsr(0.34, 0.004, 0.32, 0, 0.02, 2.0)
    push = mix((push, 6), (osc(glide(0.34, (240, 280)[v], (120, 140)[v], 0.6), 0.34) * adsr(0.34, 0.012, 0.32, 0, 0.02, 2.5), -14))
    under = silence(seconds)
    gulps = concat(*[lowpass(pitch(source(f), s), 900) for f, s in (("rubberduck_water/bubble_02.ogg", -6 - 2 * v), ("rubberduck_water/bubble_01.ogg", -9 + 3 * v))])
    trail = mix((under, 0), (gulps[:n_of(seconds - 0.14)] / np.abs(gulps).max(), -7, 0.12))
    for j in range(16):
        at = 0.10 + (seconds - 0.35) * rnd.random() ** 1.3
        trail = mix((trail, 0), (bubble(rnd.uniform(230, 760) * (1 + 0.4 * at), 0.14, 1.0, 1.6), -9 - 9 * at + rnd.uniform(-5, 0), at))
    out = mix((above, 0), (push, -3, 0.003), (trail, 1))[:n_of(seconds)]
    return fade(out * line(seconds, [(0, 1), (0.5, 0.8), (seconds, 0.25)]), 0, 0.3)


def SplashOut(v, rnd):
    """The head comes up: dull for a blink, then the surface breaks open bright (recorded splashes), water runs off and
    the last of it drips back."""
    seconds = (0.95, 0.85)[v]
    first = trim(source(("rubberduck_water/splash_05.ogg", "rubberduck_water/splash_12.ogg")[v]), -26, 0.001)
    run = trim(source(("rubberduck_water/splash_11.ogg", "rubberduck_water/splash_15.ogg")[v]), -30, 0.001)
    first, run = pitch(first / np.abs(first).max(), (-2, -4)[v]), pitch(run / np.abs(run).max(), (-3, -5)[v])
    sheet = shaped_noise(0.7, rnd, [(200, -14), (600, -3), (1800, 0), (5000, -7), (14000, -22)]) * line(0.7, [(0, 0.85), (0.04, 1), (0.22, 0.4), (0.7, 0)])
    pour = highpass(clicks(0.7, rnd, line(0.7, [(0, 1300), (0.7, 160)]), 0.5), 700)
    pour = mix(*[(bandpass(pour * (rnd.random(len(pour)) < 0.45), hz, q=5), 0) for hz in (1250, 1800, 2500, 3400)]) * line(0.7, [(0, 0.6), (0.1, 1), (0.7, 0.1)])
    above = fit(mix((first, 0), (run, -4, 0.09), (sheet, -5), (pour / max(np.std(pour), 1e-9) * 0.13, 0)), seconds)
    above = sweep(above, "low", line(seconds, [(0, 1500), (0.045, 7000), (seconds, 4500)]), 0.8)
    heave = bandpass(noise(0.2, rnd), (330, 400)[v], q=1.2) * adsr(0.2, 0.003, 0.18, 0, 0.02, 1.8)
    gulp = pitch(trim(source("rubberduck_water/bubble_02.ogg"), -30), (-4, 0)[v])
    out = mix((above, 0), (heave, 6), (gulp / np.abs(gulp).max(), -11))
    for j in range(9):
        at = 0.22 + (seconds - 0.45) * j / 9 + rnd.uniform(0, 0.06)
        out = mix((out, 0), (drip(rnd, rnd.uniform(850, 2100)), -13 - 8 * j / 9 + rnd.uniform(-3, 0), at))
    return fade(highpass(out[:n_of(seconds)], 90), 0, 0.25)


# ------------------------------------------------------------------ below and above


def AmbCave(v, rnd):
    """Underground: air standing in long passages (noise around three low notes over a recorded vault), drops in four
    places, each with a pitch of its own and seconds of echo, and far off the rock settling: a recorded collapse,
    slowed to a rumble."""
    L = 16
    vault = carpet(take("oga_dungeon/dungeon_ambient_1.ogg", 2.0, 20.0), L, rnd, 1.2, 5, 1.5)
    vault = curve(vault, [(60, -8), (120, 0), (250, -7), (400, 0), (900, 4), (4000, 0), (9000, -12)])
    out = [(vault, 0)]
    for note, width, level in (("D3", 30, -6), ("A3", 42, -6), ("E4", 55, -10)):
        out.append((whistle(L, rnd, NOTE[note], 0.02, width, drift(L, rnd, 1 / L, 0.25, 0.5), 0.7), level))
    hiss = wide_noise(L, rnd, [(100, -30), (300, -8), (700, 0), (1600, -5), (4000, -16), (12000, -40)], 0.85)
    out.append((hiss * np.exp(0.35 * drift(L, rnd, 1 / L, 0.3, 0.6))[:, None], -11))
    drops = silence(L, True)
    for hertz, side, count, level in ((1180, -0.7, 5, -2), (890, 0.55, 4, 0), (1560, 0.2, 4, -5), (1990, 0.9, 3, -7)):
        for at in spread(L, rnd, count, 0.95):
            place(drops, drip(rnd, hertz * 2 ** rnd.uniform(-0.09, 0.09)), at, level + rnd.uniform(-6, 0), side)
    grit = _together(["tinyworlds_steps/gravel.ogg"], 700)
    for at in spread(L, rnd, 3, 0.8):
        piece = fade(cut(grit, 0.1, 0.35), 0.02, 0.2) / np.abs(grit).max()
        place(drops, pitch(lowpass(piece, 3000), rnd.uniform(-7, -3)), at, -17, rnd.uniform(-0.9, 0.9))
    out.append((unit(mix((drops, -9), (room(drops, rnd, 4.6, 0.45, 2.5), 0))), -8))
    fall = pitch(source("oga_cave_in/cave_in_-_starninjas.ogg"), -13)
    settle = silence(L, True)
    for at, start, side in zip(spread(L, rnd, 3, 0.7), (0.3, 2.2, 1.2), (-0.5, 0.6, 0.0)):
        piece = lowpass(cut(fall, start, start + 3.4), 420, 4)
        place(settle, fade(piece, 1.3, 1.8), at, rnd.uniform(-4, 0), side)
    out.append((unit(room(settle, rnd, 3.0, 0.05, 2.5)), -7))
    return mix(*out)


def AmbDeep(v, rnd):
    """Near the planet's heart: five slow, warm swells of a chord in D (every note sways against two close companions, so it
    breathes and never stands still), the higher notes opening with each swell; molten rock moving under it: dark noise
    and fat, slow bubbles. One long dark room."""
    L = 16
    t = times(L)
    pulse = np.zeros(len(t))
    beats = 5
    for k in range(beats):
        at = (k + 0.5) * L / beats + rnd.uniform(-0.16, 0.16)
        x = (t - at + L / 2) % L - L / 2
        pulse += rnd.uniform(0.8, 1.0) * np.where(x < 0, np.exp(-(x / 0.62) ** 2), np.exp(-(np.abs(x) / 1.15) ** 1.6))
    out = []
    for hertz, level, opens in ((73.4, -7, 0.4), (110.0, -6, 0.45), (146.8, -3, 0.6), (220.0, -3, 0.75), (293.7, -4, 0.9),
                                (370.0, -8, 0.95), (440.0, -9, 1.0), (587.3, -14, 1.0)):
        tone = choir(L, rnd, hertz * 2 ** rnd.uniform(-0.004, 0.004), 0.3 + hertz / 700, 0.5)
        tone = tone * np.exp(0.15 * drift(L, rnd, 1 / L, 0.5, 0.6))[:, None]
        out.append((unit(tone * (1 - opens + opens * np.roll(pulse, int(hertz / 440 * 0.2 * SR)))[:, None]), level))
    magma = wide_noise(L, rnd, [(40, -12), (90, 0), (200, -2), (450, -7), (1000, -16), (3000, -34), (9000, -60)], 0.7, 160)
    magma = magma * (0.65 + 0.45 * pulse)[:, None] * np.exp(0.2 * drift(L, rnd, 0.2, 2.5, 0.7))[:, None]
    fat = silence(L, True)
    for at in spread(L, rnd, 15, 1.0):
        for j in range(rnd.integers(1, 4)):
            place(fat, lowpass(bubble(rnd.uniform(120, 300), 0.12, 1.0, 1.7), 1100), at + 0.16 * j * rnd.uniform(0.6, 1.5), rnd.uniform(-9, 0) - 2 * j, rnd.uniform(-0.7, 0.7))
    fat = unit(mix((fat, 0), (room(fat, rnd, 2.2, 0.05, 2.0), 0)))
    chord = mix(*out)
    chord = mix((chord, 0), (room(chord, rnd, 3.5, 0.1, 2.0), -4))
    return mix((unit(chord), 0), (unit(magma), -4), (fat, -10))


def AmbStation(v, rnd):
    """Inside the station: air from the ducts (noise with the resonances of a metal channel, a fan far behind it), the
    soft hum of the supply in A, wavering; and now and then the hull: small thermal creaks and ticks in a long, dull
    corridor, five of them, none like the other."""
    L = 14
    air = wide_noise(L, rnd, [(45, -16), (100, -5), (200, 0), (450, -3), (900, -8), (1800, -14), (3500, -22), (7000, -34), (15000, -52)], 0.75)
    air = spectral(air, lambda f: 1 + sum(a / (1 + ((f - hz) / w) ** 2) for hz, w, a in ((186, 14, 0.7), (402, 26, 0.6), (655, 40, 0.45), (1240, 90, 0.3))))
    fan = 1 + 0.07 * np.sin(2 * np.pi * snap(19.3, L) * times(L)) * (1 + 0.4 * drift(L, rnd, 1 / L, 0.5, 0.6))
    air = air * (fan * np.exp(0.10 * drift(L, rnd, 1 / L, 0.5, 0.6)))[:, None]
    hum = []
    for hertz, level in ((110, 0), (220, -3), (330, -9), (440, -10), (660, -17)):
        hum.append((choir(L, rnd, hertz, 0.4, 0.4) * np.exp(0.2 * drift(L, rnd, 1 / L, 0.4, 0.5))[:, None], level))
    hull = silence(L, True)
    metal = [(212, 0.05, 0.7), (348, 0.06, 1.0), (571, 0.045, 0.7), (903, 0.03, 0.4), (1490, 0.02, 0.18)]
    for k, at in enumerate(spread(L, rnd, 5, 0.8)):
        tune = 2 ** rnd.uniform(-0.3, 0.25)
        body = [(hz * tune, h, a * rnd.uniform(0.5, 1.2)) for hz, h, a in metal]
        if k % 2:
            noise_ = modal(0.6, body, strike=noise(0.004, rnd) * decay(0.004, 0.001))
            noise_ = mix((noise_, 0), (noise_, -7, rnd.uniform(0.12, 0.3)))
        else:
            noise_ = creak(rnd, rnd.uniform(0.5, 0.9), (rnd.uniform(10, 16), rnd.uniform(24, 40)), body)
        place(hull, fade(even(lowpass(noise_, 1600)), 0.004, 0.1), at, rnd.uniform(-4, 0), rnd.uniform(-0.8, 0.8))
    hull = unit(mix((hull, -7), (room(hull, rnd, 2.4, 0.3, 2.0), 0)))
    return mix((unit(air), 0), (unit(mix(*hum)), -10), (hull, -8))


def AmbSpace(v, rnd):
    """High above: hardly anything. The suit: thin hum of its electronics (notes in A that sway against close
    companions, each fading in and out), its small fan; and the planet's radio murmuring in it: grains of static and long falling whistlers."""
    L = 13
    hum = []
    for hertz, level in ((220, -9), (330, -8), (440, -2), (659, -3), (880, -5), (1319, -10), (1760, -16)):
        hum.append((choir(L, rnd, hertz, 0.6, 0.5) * np.exp(0.6 * drift(L, rnd, 1 / L, 0.35, 0.4))[:, None], level))
    fan = wide_noise(L, rnd, [(80, -34), (250, -12), (600, -2), (1100, 0), (2200, -7), (5000, -18), (12000, -36)], 0.8)
    fan = fan * np.exp(0.12 * drift(L, rnd, 1 / L, 0.6, 0.6))[:, None]
    radio = silence(L, True)
    for at in spread(L, rnd, 7, 0.9):
        seconds = rnd.uniform(1.0, 2.0)
        n = n_of(seconds)
        u = np.linspace(0, 1, n)
        track = rnd.uniform(650, 900) * (1 + rnd.uniform(1.8, 3.2) * (1 - u) ** 2.2)
        air = lowpass(noise(seconds, rnd), 35)[:n]
        fall = np.sin(2 * np.pi * np.cumsum(track) / SR) * air / np.std(air) * np.sin(np.pi * u ** 0.7) ** 1.5
        place(radio, fall, at, rnd.uniform(-7, 0), rnd.uniform(-0.8, 0.8))
    radio = unit(room(radio, rnd, 1.8, 0.4))
    grain = np.stack([ring_band(clicks(L, rnd, 7 * np.exp(0.8 * drift(L, rnd, 1 / L, 0.5, 0.5)), 1.0), 1200, 3000, 3) for _ in range(2)], axis=1)
    return mix((unit(mix(*hum)), 0), (fan, -1), (radio, -10), (unit(grain), -24))
