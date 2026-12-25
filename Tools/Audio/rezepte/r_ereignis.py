"""Planet Harvest · sound recipes: the big events. A ruin dug free, a find on the seabed, and the end of the game.

One key for all of it, D major: the ruin's stacked fifths (D A E), the wet copy of them on the seabed, the heart's glass that falls
in the burst, and the last chord. What strains is written a semitone beside that key. Timing follows Planets/SiteReveal.cs
(RevealTimeline) and Progression/FinaleSequence.cs; the numbers are repeated here because the kit must not read the game."""
from au_core import *
from rezepte.h_ereignis import *

# RevealTimeline (seconds)
DUST_END, LINES_START, LINE_SECONDS, PART_START, PART_SECONDS = 3.4, 0.9, 1.0, 3.1, 2.6

BREAK = "rubberduck_break/bfh1_%s.ogg"
BANG = "rubberduck_bang/%s.ogg"
CAVE = "oga_cave_in/cave_in_-_starninjas.ogg"
PEBBLES = [BREAK % ("rock_falling_%02d" % k) for k in (1, 2, 3, 4, 5, 6, 8, 9)] + ["rubberduck_100b/sfx100v2_stones_%02d.ogg" % k for k in (1, 2, 3)]
ROCKS = [BREAK % name for name in ("rock_breaking_01", "rock_breaking_02", "rock_falling_01", "rock_falling_02", "hit_01", "hit_06", "misc_03")] \
    + ["oga_impact/qubodupImpact/qubodupImpactStone.flac"]


def _pieces(paths, start_db=-30.0):
    return [piece(path, start_db) for path in paths]


def _glue(x, threshold=-16.0, ratio=2.2, release=0.18, ceiling=-1.0):
    """Holds the layers of a big sound together: its peaks come down, its body comes up."""
    return limit(compress(normalize(x, 0), threshold, ratio, 0.008, release, 3.0), ceiling)


def _press(x, low, high, split=160.0):
    """Makes a sound as large as the file allows: weight below `split` and everything above are held by a limiter of their own, so
    a blow does not duck the rest; low and high = decibels pushed into it. The finale is meant to be loud, and a clip cannot be turned
    up past its peak."""
    x = normalize(x, 0)
    under = lowpass(x, split, order=4)
    over = x - under
    top = max(np.max(np.abs(under)), np.max(np.abs(over)))
    under, over = under / top * db(low), over / top * db(high)
    over = np.tanh(limit(over, -1.0, release=0.06) * 1.1)
    return limit(limit(under, -4.0, release=0.12) + over, -1.0, release=0.09)


def _wander(seconds, rnd, per_second, low, high):
    """A value that strolls between low and high (smooth, `per_second` new targets a second): gusts, swaying pitches."""
    count = max(4, int(seconds * per_second) + 3)
    marks = rnd.uniform(low, high, count)
    at = times(seconds) / seconds * (count - 2)
    k = at.astype(int)
    return marks[k] + (marks[k + 1] - marks[k]) * smooth(at - k)


def _drop(seconds, start, end, fall, half, push=2.0):
    """A blow: a sine that falls from start to end (half the way every `fall` seconds) and dies with `half`; push = saturation,
    which gives it the overtones a small speaker needs."""
    t = times(seconds)
    x = osc(end + (start - end) * 0.5 ** (t / fall), seconds, phase=0.12) * 0.5 ** (t / half)
    return drive(x, push)


def _sand(seconds, rnd, flow):
    """Dry earth running: thousands of grains, each a tick; `flow` = share of the full stream over time (array)."""
    fine = bandpass(clicks(seconds, rnd, 5200 * flow, 0.7), 3600, q=0.6)
    coarse = bandpass(clicks(seconds, rnd, 900 * flow, 1.4), 1500, q=0.8)
    body = shaped_noise(seconds, rnd, [(150, -24), (500, -8), (1200, 0), (3200, -4), (7000, -14), (15000, -34)])
    body *= flow * _wander(seconds, rnd, 14, 0.5, 1.0)
    return normalize(fine, 0) * 0.5 + normalize(coarse, 0) * 0.6 + body * 1.1


# ------------------------------------------------------------------ the ruin


def SiteFreed(v, rnd):
    """Six seconds on the timeline of the picture. 0-3.4 s: earth and pebbles run off the hull. 0.9, 1.9, 2.9 s: a water line
    lights up, each a glass bell a fifth above the last (D4 A4 E5) whose glow swells for the 0.7 s the line grows, over a drone that gains
    a step every time. 3.1 s: the moving part comes out: a dull blow and the wide deep chord (D major with the ninth)."""
    seconds = 6.0
    t = times(seconds)
    flow = line(seconds, [(0, 0.75), (0.25, 1), (1.6, 0.62), (2.6, 0.30), (DUST_END, 0.05), (4.1, 0)])
    slide = pitch(cut(source(CAVE), 0.34, 4.0), -4)
    slide = lowpass(fit(slide, seconds), 2300) * flow
    pebbles = scatter(_pieces(PEBBLES), seconds, rnd, moments(4.0, rnd, lambda u: 22 * np.interp(u, [0, 1.5, 3.4, 4.0], [1, 0.6, 0.12, 0.05])),
                      (-9, 1), lambda u: (-22 - 2 * u, -4 - 2.5 * u), 6000)
    earth = mix((normalize(slide, 0), -9), (normalize(_sand(seconds, rnd, flow), 0), -13), (pebbles, -12))

    tones = np.zeros(len(t))
    drone = np.zeros(len(t))
    for k, name in enumerate(("D4", "A4", "E5")):
        start = LINES_START + k * LINE_SECONDS
        rest = seconds - start
        s = times(rest)
        f = note(name)
        struck = glass(f, rest, rnd, half=0.50, bright=0.85, soft=0.005) + 0.45 * glass(f / 2, rest, rnd, half=0.6, bright=0.5, soft=0.02)
        glow = smooth(s / 0.7) * 0.5 ** (np.maximum(s - 0.7, 0) / 0.45)
        line_ = sum(a * osc(f * r, rest) for r, a in ((1, 0.5), (1.005, 0.5), (2.003, 0.35), (1.5, 0.12)))
        light = sweep(noise(rest, rnd, "pink"), "band", f * (1.5 + 2.5 * smooth(s / 0.7)), q=2.5) * 2.2
        tone = struck * 0.9 + (line_ * 0.55 + light * 0.4) * glow
        at = int(start * SR)
        tones[at:at + len(tone)] += tone[:len(t) - at] * (0.72 + 0.16 * k)
        drone += smooth((t - start) / 0.6) / 3
    hum = sum(a * osc(note("D2") * r, seconds) for r, a in ((1, 0.8), (1.004, 0.8), (2, 0.7), (3.0, 0.45), (4.01, 0.3), (6, 0.12)))
    hum *= drone * smooth((3.6 - t) / 0.5)

    rest = seconds - PART_START
    s = times(rest)
    swell = smooth(s / 0.16) * (0.45 + 0.55 * 0.5 ** (s / 0.7)) * smooth((rest - s) / 1.5)
    chord = np.zeros(len(s))
    for name, g in (("D2", 0.8), ("A2", 0.8), ("D3", 0.9), ("A3", 0.8), ("D4", 0.75), ("F#4", 0.75), ("A4", 0.5), ("E5", 0.30)):
        chord += g * ensemble(note(name), rest, rnd, swell, voices=4, cents=7, cutoff=700 + 900 * 0.5 ** (s / 0.8), steep=1.15, vibrato=2, count=12)
    bells = sum(g * glass(note(name), rest, rnd, half=0.75, bright=0.6, soft=0.01) for name, g in (("D4", 1), ("F#4", 0.8), ("A4", 0.7), ("D5", 0.5)))
    blow = mix((_drop(1.4, 120, 48, 0.05, 0.16, 2.5), -3), (lowpass(pitch(piece(BREAK % "hit_02"), -4), 900), -5), (lowpass(pitch(piece(BREAK % "wood_hit_02"), -5), 1200), -8))
    rumble = shaped_noise(rest, rnd, [(30, -4), (90, 0), (260, -5), (700, -18), (2000, -40)]) * swell * _wander(rest, rnd, 9, 0.5, 1)
    x = mix((earth, -2), (normalize(tones, 0), -5), (normalize(hum, 0), -17), (normalize(chord, 0), -4, PART_START), (normalize(bells, 0), -11, PART_START),
            (blow, -7, PART_START), (rumble, -9, PART_START))
    x = room(x, rnd, 1.6, 0.20, bright=0.35, size=2.0, predelay=0.025)
    return exact(_glue(fit(x, seconds), -14, 1.8), seconds, rnd, release=0.6)


def _stone(rnd, low=1.0):
    """How a block of several tons answers a jolt: a few deep, short, uneven modes and a crumb of noise."""
    modes = [(83, 0.050, 1.0), (131, 0.042, 0.9), (217, 0.030, 0.85), (304, 0.024, 0.7), (471, 0.016, 0.6), (718, 0.010, 0.45), (1120, 0.006, 0.3), (1730, 0.004, 0.2)]
    return modal(0.3, [(f * low * rnd.uniform(0.96, 1.04), h, a) for f, h, a in modes], strike=noise(0.004, rnd))


def SiteMove(v, rnd):
    """A part of the ruin moves for 2.6 s the way the picture moves it: fast out, slower and slower, home. It breaks loose with a
    crack; block grinds on block in stick-slip (jolts whose rate follows the speed, exciting the stone, with the rub of recorded rock
    between them); hidden stone cogs knock slower and slower; at 2.15 s it drops into its lock, dust trickles after."""
    seconds = 2.85
    t = times(seconds)
    x = np.clip(t / PART_SECONDS, 0, 1)
    way = 1 - np.exp(-5 * x) * (1 - x) * np.cos(5 * x)
    speed = np.abs(np.gradient(way)) * SR * PART_SECONDS / 6
    speed = np.convolve(np.pad(speed, 2000, mode="edge"), np.hanning(4001) / np.hanning(4001).sum(), mode="same")[2000:-2000]
    speed = np.maximum(np.sqrt(np.clip(speed, 0, 1)), 0.42) * smooth((2.16 - t) / 0.06)
    # jolts
    rate = 3 + 38 * speed
    beat = np.cumsum(rate * _wander(seconds, rnd, 11, 0.75, 1.25)) / SR
    jolts = np.zeros(len(t))
    at = np.nonzero(np.diff(np.floor(beat)))[0]
    jolts[at] = rnd.uniform(0.35, 1.0, len(at))
    grind = convolve(jolts * speed, _stone(rnd))[:len(t)]
    between = 1 - (beat % 1.0) ** 0.6
    rub = shaped_noise(seconds, rnd, [(80, -10), (190, 0), (420, -3), (900, -6), (2400, -10), (5200, -20), (12000, -44)])
    rub = bell(bell(rub, 310, 7, q=4), 820, 6, q=4) * speed * (0.2 + 0.8 * between)
    rock = grains(pitch(cut(source(CAVE), 0.5, 3.6), -9), seconds, rnd, grain=0.14, density=36, spread=2.0) * speed * (0.25 + 0.75 * between)
    # cogs, further apart as it slows
    knock = [piece(BREAK % "wood_hit_02"), piece("oga_impact/qubodupImpact/qubodupImpactStone.flac"), piece(BREAK % "hit_08")]
    cogs = scatter(knock, seconds, rnd, [0.17, 0.33, 0.52, 0.75, 1.04, 1.40, 1.80], (-9, -6), (-5, -1), 1700)
    crack = mix((heard(pitch(piece(BREAK % "rock_breaking_01", seconds=0.5), -5), -14), 0), (heard(pitch(piece(BANG % "bang_09", seconds=0.8), -7), -17), 0), (_drop(0.7, 130, 52, 0.04, 0.09), -9))
    lock = mix((_drop(0.6, 125, 56, 0.04, 0.070, 3.0), -8), heard(_stone(rnd, 1.1), -13), heard(lowpass(pitch(piece(BREAK % "hit_06"), -5), 2200), -14),
               heard(lowpass(pitch(piece(BREAK % "metal_hit_05"), -7), 1800), -20))
    dust = scatter(_pieces(PEBBLES), seconds, rnd, moments(seconds, rnd, lambda u: 16 if u < 1.0 else 5 if u < 2.1 else 24 if u < 2.45 else 7), (-6, 2), (-20, -6), 5500)
    spell = sum(a * osc(note("D3") * r * (1 + 0.004 * np.sin(2 * np.pi * 3 * t)), seconds) for r, a in ((1, 0.7), (1.005, 0.7), (1.5, 0.5), (2.76, 0.25), (4.05, 0.12)))
    out = mix(heard(grind, -18), heard(rub, -25), heard(rock, -23), heard(cogs, -22), heard(crack, -12), (heard(lowpass(lock, 2000), -22), 0, 2.03), (heard(lock, -9), 0, 2.15),
              heard(dust, -29), heard(spell * speed, -32))
    out = room(out, rnd, 1.1, 0.20, bright=0.25, size=1.8, predelay=0.02)
    return fade(_press(highpass(fit(out, 3.02), 32), 0, 3), 0, 0.45)


def FindDiscovered(v, rnd):
    """The seabed's answer to the freed ruin: the same three fifths (D4 A4 E5), but quicker, dull and swaying like a bell under water,
    in a swarm of bubbles that rises with them; the last tone opens into a small soft chord. No blow, no earth."""
    seconds = 3.6
    t = times(seconds)
    tones = np.zeros(len(t))
    for start, name, half, g in ((0.0, "D4", 0.55, 0.85), (0.42, "A4", 0.55, 0.9), (0.84, "E5", 0.6, 0.9), (1.30, "D4", 0.9, 0.5), (1.32, "F#4", 0.9, 0.6), (1.34, "A4", 0.9, 0.5), (1.36, "D5", 0.8, 0.45)):
        rest = seconds - start
        tone = glass(note(name), rest, rnd, half=half, bright=0.75, soft=0.012 if start < 1 else 0.10, beat=5, wobble=16, wobble_hz=rnd.uniform(3.6, 4.6))
        at = int(start * SR)
        tones[at:at + len(tone)] += g * tone[:len(t) - at]
    tones = chorus(normalize(tones, 0), 3, 0.9, 3.0, 0.7, wide=False)
    # a bubble is a tiny bell whose pitch climbs as it rises
    bubbles = np.zeros(len(t))
    for at in moments(seconds - 0.5, rnd, lambda u: 26 * np.interp(u, [0, 0.9, 1.6, 3.1], [1.0, 0.9, 0.4, 0.12])):
        length = rnd.uniform(0.035, 0.10)
        s = times(length)
        f = rnd.uniform(420, 1500) * (1 + rnd.uniform(0.3, 0.9) * s / length)
        blip = osc(f, length) * smooth(s / 0.004) * 0.5 ** (s / (length * 0.25)) * smooth((length - s) / 0.01) * rnd.uniform(0.15, 1.0) ** 1.5
        k = int(at * SR)
        bubbles[k:k + len(blip)] += blip[:len(t) - k]
    swarm = pitch(cut(source("rubberduck_water/loop_bubbles_02.ogg"), 1.0, 5.0), 3)
    swarm = fit(lowpass(swarm, 2600), seconds) * line(seconds, [(0, 0.8), (0.4, 1), (1.4, 0.45), (3.0, 0)])
    gulp = piece("rubberduck_water/bubble_01.ogg")
    water = shaped_noise(seconds, rnd, [(90, -12), (260, 0), (600, -6), (1500, -18), (4000, -40)]) * line(seconds, [(0, 0.7), (0.5, 1), (2.0, 0.4), (3.5, 0)]) * _wander(seconds, rnd, 3, 0.4, 1)
    under = ensemble(note("D3"), seconds, rnd, smooth((t - 0.9) / 0.8) * smooth((3.4 - t) / 1.6), voices=3, cutoff=500, vibrato=3, count=8)
    x = mix(heard(tones, -15), heard(bubbles, -17), heard(swarm, -22), heard(gulp, -22), heard(water, -33), heard(under, -33))
    x = lowpass(x, 5200)
    x = room(x, rnd, 1.9, 0.34, bright=0.22, size=1.6, predelay=0.03)
    return fade(fit(x, 4.0), 0, 0.9)


# ------------------------------------------------------------------ the finale


def FinaleClank(v, rnd):
    """A clamp the size of a house closes on the planet's heart. Steel on rock: a bite of crushed stone, the jaw's plate and arm ringing in
    uneven modes (recorded hits an octave down on top of them), the blow into the ground, and a big dark hall answering."""
    seconds = 1.45
    strike = noise(0.006, rnd)
    jaw = modal(seconds, [(97, 0.17, 1.0), (188, 0.16, 0.9), (293, 0.15, 0.85), (431, 0.12, 0.7), (604, 0.10, 0.6), (703, 0.085, 0.5), (1013, 0.06, 0.38), (1487, 0.040, 0.28),
                          (2210, 0.022, 0.18), (3170, 0.012, 0.10)], strike=strike)
    jaw = jaw * (1 + 0.25 * np.sin(2 * np.pi * 11 * times(seconds)))
    plate = pitch(piece("oga_metal_impact/bong1.wav", -25, 1.0, 0.4), -10)
    hit = pitch(piece("rubberduck_100b/sfx100v2_metal_hit_01.ogg"), -6)
    slam = pitch(piece("oga_metal_impact/thud3.wav"), -7)
    crush = scatter(_pieces([ROCKS[0], ROCKS[1], ROCKS[2]]), 0.8, rnd, [0.0, 0.012, 0.04, 0.09, 0.15, 0.24], (-10, -5), (-9, -1), 3800)
    jaw = jaw * (0.35 + 0.65 * decay(seconds, 0.05))              # the bite first, then the ring
    x = mix(heard(jaw, -13), heard(plate, -22), heard(hit, -14), heard(slam, -13), heard(crush, -16), (_drop(0.9, 160, 54, 0.040, 0.065, 4.0), -7))
    x = room(highpass(x, 34), rnd, 1.5, 0.20, bright=0.38, size=2.4, predelay=0.03)
    return fade(_press(fit(x, 1.6), 0, 5), 0, 0.5)


def FinaleBeat(v, rnd):
    """One beat of a heart of rock: lub (deep, long) and dub 0.2 s later (shorter, tighter). Each a falling blow, saturated so that its
    overtones speak on small speakers, a soft thump of flesh-like noise around 200-500 Hz, and a glint of the glass inside it."""
    seconds = 0.72

    def thud(start, end, half, tight, colour):
        n = 0.45
        t = times(n)
        blow = _drop(n, start, end, 0.022, half, 3.2) * smooth(t / 0.004)
        skin = bandpass(noise(n, rnd, "pink"), 230 * tight, q=0.9) * 0.5 ** (t / (half * 0.55)) * smooth(t / 0.003)
        knock = modal(n, [(158 * tight, half * 0.7, 1), (262 * tight, half * 0.5, 0.7), (417 * tight, half * 0.32, 0.45), (690 * tight, half * 0.18, 0.2)], strike=noise(0.007, rnd, "pink"))
        inside = glass(note(colour), n, rnd, half=0.07, bright=0.4, soft=0.012)
        return mix((blow, -5), heard(skin, -22), heard(knock, -18), heard(inside, -36))
    x = mix((thud(125, 54, 0.042, 1.0, "D4"), 0), (thud(145, 66, 0.030, 1.25, "A4"), -3.0, 0.20))
    x = room(lowpass(highpass(x, 36), 3200), rnd, 0.55, 0.09, bright=0.15, size=1.5, predelay=0.015)
    return fade(_press(fit(x, 0.78), 1, 4), 0, 0.22)


def FinaleStorm(v, rnd):
    """Eight seconds: the heart is torn out of the planet and sucked up into the barrel. A crack as it comes loose; wind in three howling
    formants and recorded storm that climb with it; rock tearing ever faster, then thinning as it narrows into the barrel; from 4 s the
    barrel itself sounds (an organ pipe of breath gliding up, its rings passing quicker and quicker, splinters ringing on its wall); at
    7.4 s it is swallowed: a gulp, and the air falls shut."""
    seconds, gulp_at = 8.0, 7.38
    t = times(seconds)
    u = np.clip(t / gulp_at, 0, 1)
    shut = smooth((gulp_at + 0.05 - t) / 0.10)
    swell = (0.22 + 0.78 * u ** 1.5) * shut
    # wind
    gust = lambda: _wander(seconds, rnd, 1.6, 0.45, 1.0)
    howl = np.zeros(len(t))
    for low, high, q, g in ((230, 760, 5, 1.0), (430, 1650, 6, 0.8), (820, 3300, 6, 0.45)):
        centre = low * (high / low) ** (u ** 1.6) * 2 ** (_wander(seconds, rnd, 1.3, -0.22, 0.22))
        howl += g * normalize(sweep(noise(seconds, rnd, "pink"), "band", centre, q=q, steps=48), 0) * gust()
    storm = grains(cut(source("oga_space_winds/space-wind.mp3"), 28.9, 35.8), seconds, rnd, grain=0.5, density=16, spread=1.5, jitter=0.35)
    storm = sweep(storm, "low", 700 + 5200 * u ** 2, q=0.8)
    deep = grains(cut(source("oga_space_winds/space-wind.mp3"), 19.8, 23.4), seconds, rnd, grain=0.5, density=14, spread=2)
    # rock
    tear = lambda s: np.interp(s, [0, 0.5, 1.5, 4.5, 6.0, 7.3], [10, 5, 7, 17, 13, 2])
    rocks = scatter(_pieces(ROCKS), seconds, rnd, moments(7.2, rnd, tear), (-13, -3), lambda s: (-16 + s, -5 + 0.7 * s), 3400)
    bed = grains(pitch(cut(source(CAVE), 0.4, 3.9), -6), seconds, rnd, grain=0.3, density=20, spread=2.5) * line(seconds, [(0, 0.5), (1, 0.4), (5, 1), (6.3, 0.7), (7.3, 0.15), (8, 0)])
    loose = mix((pitch(piece(BREAK % "rock_breaking_01", seconds=0.6), -8), -2), (pitch(piece(BANG % "bang_06"), -9), -4), (_drop(1.2, 110, 40, 0.06, 0.16, 2.5), -3))
    # the barrel
    f = note("D3") * 2 ** (2.0 * u ** 2.2 + _wander(seconds, rnd, 2.5, -0.03, 0.03))
    inside = smooth((t - 3.6) / 2.2)
    pipe = np.zeros(len(t))
    for h, g in ((1, 1.0), (2, 0.7), (3, 0.6), (4, 0.3), (5, 0.25)):
        breath = normalize(sweep(noise(seconds, rnd), "band", f * h, q=24, steps=72), 0)
        pipe += g * (breath + 0.22 * osc(f * h, seconds, phase=0.1 * h))
    rings = np.cumsum(np.interp(t, [0, 4, 6, gulp_at, seconds], [2, 3.5, 8, 19, 19])) / SR
    passing = 0.45 + 0.55 * (0.5 + 0.5 * np.cos(2 * np.pi * rings)) ** 1.5
    splinter = [pitch(piece(path), -7) for path in ("oga_metal_impact/clink1_0.wav", "oga_metal_impact/thud2.wav", BREAK % "metal_hit_02", BREAK % "metal_falling_03")]
    pings = scatter(splinter, seconds, rnd, moments(7.3, rnd, lambda s: np.interp(s, [0, 3.8, 5.0, 7.3], [0, 0, 7, 15])), (-5, 4), lambda s: (-18, -6), 4200)
    sub = drive(osc(28 * (74 / 28) ** u, seconds) + 0.5 * osc(56 * (74 / 28) ** u, seconds), 2.5)
    # swallowed
    gulp = mix((_drop(0.6, 190, 52, 0.05, 0.085, 3.0), -1), (lowpass(pitch(piece("oga_metal_impact/thud3.wav"), -9), 2200), -5), (lowpass(pitch(piece(BREAK % "hit_02"), -3), 700), -5))
    dry = mix(heard(howl * swell, -14), heard(shelf(storm, 1800, 5) * swell, -14), heard(deep * swell, -26), heard(rocks * shut, -14), heard(bed * shut, -18),
              heard(pipe * inside * passing * swell, -12), heard(pings * shut, -18), (normalize(sub * swell, 0), -20))
    dry = shelf(shelf(fit(dry, seconds), 120, -8, high=False), 1700, 3)         # the weight belongs to the crack and the gulp, not to the wind
    dry = mix(dry, heard(loose, -14), (heard(gulp, -12), 0, gulp_at))
    x = room(dry, rnd, 1.3, 0.16, bright=0.3, size=2.2, predelay=0.03)
    return exact(_press(highpass(fit(x, seconds), 32), 1, 4), seconds, rnd, release=0.40)


def _groan(rnd, start, end, seconds, low=1.0):
    """Steel under load: it slips in jerks (a pulse train that speeds up or slows down), and every jerk rings the frame."""
    n = seconds + 0.3
    t = times(seconds)
    f = start * (end / start) ** (t / seconds) * 2 ** (_wander(seconds, rnd, 6, -0.12, 0.12))
    beat = np.cumsum(f) / SR
    pulses = np.zeros(n_of(n))
    at = np.nonzero(np.diff(np.floor(beat)))[0]
    pulses[at] = rnd.uniform(0.6, 1, len(at)) * np.sin(np.pi * at / len(t)) ** 0.7
    frame = modal(0.35, [(f0 * low, h, a) for f0, h, a in ((213, 0.05, 1), (348, 0.045, 0.9), (561, 0.035, 0.9), (917, 0.024, 0.6), (1430, 0.015, 0.35), (2260, 0.008, 0.15))])
    return normalize(convolve(pulses, frame)[:len(pulses)], 0)


def FinaleStrain(v, rnd):
    """Seven seconds, over the cannon's own charge hum: the same climb (36 to 230 Hz), overdriven and rubbing against itself a semitone off,
    beating faster and faster; a cluster (D Eb Ab Bb Eb) that bends upwards; the frame groans, rivets go, arcs crackle, steam finds a way
    out. At 3.9 s and 5.5 s something gives and everything lurches up a step. At 6.88 s it lets go: a held gap before the shot."""
    seconds, end = 7.0, 6.88
    t = times(seconds)
    u = t / seconds
    yields = (3.9, 5.5)
    lurch = sum(smooth((t - at) / 0.05) * (1 + 0.8 * 0.5 ** (np.maximum(t - at, 0) / 0.12)) for at in yields)     # semitones
    choke = smooth((end + 0.012 - t) / 0.024)
    # the charge, far past its limit
    f = 36 * (230 / 36) ** u * 2 ** (0.35 * lurch / 12)
    slow = 3 + 13 * u ** 2
    raw = sum(a * osc(f * h, seconds, phase=0.13 * h) for h, a in ((1, 1.0), (2, 0.7), (3, 0.5), (4, 0.35), (6, 0.3)))
    raw += (0.25 + 0.55 * u) * sum(a * osc(f * h * 2 ** (1 / 12), seconds, phase=0.2 * h) for h, a in ((2, 0.7), (3, 0.6), (5, 0.4)))
    push = 1.2 + 6.5 * u ** 1.5
    charge = np.tanh(raw * 0.5 * push) / np.tanh(push)
    charge = sweep(charge, "low", np.minimum(700 + 3900 * u ** 1.4, 4500), q=1.0) * tremolo(np.ones(len(t)), slow, 0.25 + 0.3 * u)
    # the cluster
    pulse = tremolo(np.ones(len(t)), slow * 1.5, 0.35 + 0.2 * u)
    bend = 2 ** (1.15 * u ** 2.2 + lurch / 12)
    level = smooth(t / 0.9) * (0.24 + 0.76 * u ** 1.6) * pulse
    cluster = sum(g * ensemble(146.8 * 2 ** (semis / 12) * bend, seconds, rnd, level, voices=3, cents=13, cutoff=600 + 1700 * u ** 2, vibrato=14, rate=6.3, count=12)
                  for semis, g in ((0, 1.0), (1, 0.8), (6, 0.8), (8, 0.6), (13, 0.55)))
    # what holds it together
    frame = np.zeros(len(t))
    for at, a, b, length, low, g in ((0.7, 22, 34, 1.0, 0.8, 0.5), (2.1, 30, 52, 0.9, 1.0, 0.65), (3.2, 60, 34, 0.7, 0.9, 0.7), (4.25, 38, 80, 0.8, 1.1, 0.8), (5.0, 85, 48, 0.55, 1.0, 0.8),
                                      (5.7, 50, 120, 0.75, 1.15, 1.0), (6.25, 70, 150, 0.6, 1.3, 1.0)):
        cry = _groan(rnd, a, b, length, low) * g
        k = int(at * SR)
        frame[k:k + len(cry)] += cry[:len(t) - k]
    rivet = [pitch(piece(path), -4) for path in ("oga_metal_impact/clink3.wav", "oga_metal_impact/clink1_0.wav", BREAK % "metal_hit_04", BREAK % "metal_hit_06")]
    rivets = scatter(rivet, seconds, rnd, moments(end, rnd, lambda s: np.interp(s, [0, 1.5, 4, 6.9], [0, 0.6, 3, 11])), (-6, 3), lambda s: (-14, -3), 4500)
    arcs = np.zeros(len(t))
    snaps = normalize(source("oga_electricity/snaploop.wav"), 0)
    for at in moments(end - 0.1, rnd, lambda s: np.interp(s, [0, 1, 4, 6.8], [0.5, 1.2, 4, 11])):
        length = rnd.uniform(0.05, 0.22)
        own = clicks(length, rnd, 900, 1.5) * decay(length, length * 0.4)
        k0 = int(rnd.uniform(0.1, 4.5) * SR)
        burst = normalize(bandpass(own, rnd.uniform(1400, 2600), q=0.8), 0) + 0.8 * snaps[k0:k0 + len(own)] * decay(length, length * 0.4)
        k = int(at * SR)
        arcs[k:k + len(burst)] += fade(burst, 0.001, 0.02)[:len(t) - k] * rnd.uniform(0.3, 1) * (0.4 + 0.6 * at / end)
    steam = stretch(trim(source("oga_steam/steam hisses - Marker #1.wav")), 2.6, rnd)
    steam = lowpass(highpass(fit(np.concatenate([np.zeros(n_of(3.9)), steam]), seconds), 700), 5200) * smooth((t - 3.9) / 0.05)
    rise = sweep(noise(seconds, rnd, "pink"), "band", 300 * (3000 / 300) ** np.clip((t - 4.6) / 2.2, 0, 1), q=1.6) * np.clip((t - 4.6) / 2.3, 0, 1) ** 2
    give = np.zeros(len(t))
    for at in yields:
        bang = mix((_drop(0.7, 170, 62, 0.04, 0.07, 3), -11), (pitch(piece("rubberduck_100b/sfx100v2_metal_hit_01.ogg"), -4), -3), (pitch(piece(BANG % "shot_01"), -6), -5))
        k = int(at * SR)
        give[k:k + len(bang)] += bang[:len(t) - k]
    grow = 0.42 + 0.58 * u ** 1.3
    dry = mix(heard(charge * grow, -14), heard(cluster, -13), heard(frame * (0.4 + 0.6 * u), -15), heard(rivets, -15), heard(arcs, -15), heard(steam, -21),
              heard(rise, -17), heard(give, -11))
    dry = _press(highpass(fit(dry, seconds), 34), 3, 8) * choke
    x = fit(room(dry, rnd, 0.9, 0.12, bright=0.3, size=1.8, predelay=0.02), seconds)
    after = 0.5 ** (np.maximum(t - end, 0) / 0.011)
    return exact(lowpass(x * after, 6500), seconds, rnd, release=0.06, floor=-50)


def FinaleDrift(v, rnd):
    """Six and a half seconds of almost nothing. One breath drawn in and held; a thin glass tone (A5 against E6, each beating slowly against
    itself) over a far fifth, D4-A4, so small speakers have something to hold; the heart still beats, three times, muffled, each later
    than the last; single glints of light. At 5.85 s even that stops, before it bursts."""
    seconds, stop = 6.5, 5.85
    t = times(seconds)
    held = smooth((stop + 0.10 - t) / 0.22)
    rise = 0.05 + 0.95 * smooth(t / 1.7)
    thin = np.zeros(len(t))
    for f, g, slow in ((note("A5"), 0.75, 0.31), (note("E6"), 0.50, 0.23), (note("A6"), 0.10, 0.4)):
        sway = 2 ** (2.5 * np.sin(2 * np.pi * 0.17 * t + f) / 1200)
        phase = 2 * np.pi * np.cumsum(f * sway) / SR
        thin += g * (np.sin(phase) + 0.8 * np.sin(phase + 2 * np.pi * slow * t)) * (0.75 + 0.25 * np.sin(2 * np.pi * 0.21 * t + f))
    far = ensemble(note("D4"), seconds, rnd, rise, voices=3, cents=5, cutoff=420, vibrato=2, count=6) + 0.8 * ensemble(note("A4"), seconds, rnd, rise, voices=3, cents=5, cutoff=420, vibrato=2, count=5)
    breath = sweep(noise(seconds, rnd, "pink"), "band", np.interp(t, [0, 1.35, 1.7, seconds], [520, 1250, 1500, 1500]), q=1.3)
    breath *= np.interp(t, [0, 0.05, 1.15, 1.45, 1.62, seconds], [0.10, 0.18, 1.0, 0.85, 0, 0])
    void = shaped_noise(seconds, rnd, [(40, -14), (140, -3), (300, 0), (700, -12), (2000, -30), (6000, -55)]) * _wander(seconds, rnd, 0.7, 0.4, 1.0)
    beats = np.zeros(len(t))
    for at, g in ((1.0, 1.0), (2.65, 0.8), (4.7, 0.6)):
        for lag, start, low, h, a in ((0, 118, 56, 0.075, 1.0), (0.24, 128, 62, 0.055, 0.65)):
            thud = lowpass(_drop(0.5, start, low, 0.03, h, 2.8), 520) * smooth(times(0.5) / 0.008)
            k = int((at + lag) * SR)
            beats[k:k + len(thud)] += g * a * thud
    glints = np.zeros(len(t))
    for at, name in ((0.55, "D7"), (1.9, "A6"), (2.25, "F#7"), (3.4, "E7"), (3.9, "D7"), (5.05, "A7"), (5.3, "F#7")):
        ping = glass(note(name), 1.0, rnd, half=0.16, bright=0.3, soft=0.006)
        k = int(at * SR)
        glints[k:k + len(ping)] += ping[:len(t) - k] * rnd.uniform(0.5, 1)
    dry = mix(heard(thin * rise, -15), heard(far, -25), heard(breath, -17), heard(void * rise, -34), heard(beats, -33), heard(glints, -29))
    x = fit(room(dry, rnd, 2.4, 0.30, bright=0.5, size=2.5, predelay=0.04), seconds) * held
    first = normalize(sweep(noise(0.6, rnd, "pink"), "low", 900, q=0.7), 0) * decay(0.6, 0.12)
    return exact(mix(x, heard(first, -30)), seconds, rnd, release=0.05, floor=-52)


def FinaleBurst(v, rnd):
    """The largest single event of the game. The flash: three cracks within a twentieth of a second. The blast: cannon recordings an octave
    down on a blow that falls from 150 to 24 Hz, all of it saturated. The roll: thunder and collapsing noise that darkens for five
    seconds, coming back from far off. And out of it the heart's glass: first shards, then a long rain of small bells in D that sinks from the
    seventh octave to the fourth while a held chord, the song it had inside, rises and lets go."""
    seconds = 9.2
    t = times(seconds)
    crack = np.zeros(n_of(0.6))
    for at, g in ((0.0, 1.0), (0.016, 0.7), (0.043, 0.85)):
        snap_ = highpass(noise(0.3, rnd), 900) * decay(0.3, 0.007) * 3 + pitch(fit(piece(BANG % "shot_01", seconds=0.3), 0.36), 2)[:n_of(0.3)]
        k = int(at * SR)
        crack[k:k + len(snap_)] += g * snap_
    crack = lowpass(crack, 9000)
    guns = mix((pitch(piece(BANG % "cannon_02", out=0.3), -10), 0, 0.03), (pitch(piece(BANG % "cannon_01", out=0.3), -8), -2, 0.05), (pitch(piece(BANG % "bang_09", out=0.3), -12), -1, 0.035),
               (pitch(piece(BANG % "bang_06", out=0.3), -7), -3, 0.06), (pitch(piece(BANG % "bang_07", out=0.3), -13), -3, 0.16),
               (shelf(pitch(piece(BANG % "bang_06", out=0.3), -2), 900, 8), -1, 0.025), (shelf(pitch(piece(BANG % "cannon_05", out=0.3), -4), 900, 6), -2, 0.045))
    blow = _drop(5.0, 150, 25, 0.20, 0.55, 4.0)
    fire = sweep(noise(seconds, rnd, "pink"), "low", 170 + 7000 * 0.5 ** (t / 0.34), q=0.8) * (0.5 ** (t / 0.40)) * smooth(t / 0.02)
    roll = shaped_noise(seconds, rnd, [(28, -10), (70, -2), (160, 0), (380, -3), (900, -11), (2200, -24), (6000, -46)])
    roll *= smooth(t / 0.15) * 0.5 ** (t / 1.25) * _wander(seconds, rnd, 5, 0.35, 1.0)
    thunder = pitch(source("rubberduck_100b/sfx100v2_thunder_01.ogg"), -3)
    thunder = drive(normalize(thunder, 0), 2.5) * line(len(thunder) / SR, [(0, 0), (0.4, 1), (4.5, 0.7), (len(thunder) / SR, 0)])
    # the glass of the heart
    shard = _pieces([BREAK % ("glass_breaking_%02d" % k) for k in (1, 3, 4, 5, 6)] + [BREAK % ("glass_falling_%02d" % k) for k in (1, 2, 4)])
    shards = scatter(shard, seconds, rnd, moments(4.0, rnd, lambda s: np.interp(s, [0, 0.1, 0.5, 2, 4], [6, 26, 20, 7, 1])), (-14, -5), lambda s: (-18 - 3 * s, -5 - 3 * s), 6000)
    scale = np.array([12 * np.log2(note(name) / 440) for name in ("D4", "E4", "F#4", "A4", "B4", "D5", "E5", "F#5", "A5", "B5", "D6", "E6", "F#6", "A6", "B6", "D7")])
    rain = np.zeros(len(t))
    for at in moments(8.4, rnd, lambda s: np.interp(s, [0, 0.3, 1.2, 4, 7, 8.4], [2, 16, 26, 17, 7, 2])):
        height = np.interp(at, [0, 1, 8.4], [36, 32, 0]) + rnd.normal(0, 6)
        semis = scale[np.argmin(np.abs(scale - np.clip(height, -7, 30)))]
        fall = 1 - 0.012 * rnd.random()
        ping = glass(440 * 2 ** (semis / 12) * fall, 1.1, rnd, half=np.interp(at, [0, 8], [0.09, 0.24]), bright=0.45, soft=0.004, beat=7)
        k = int(at * SR)
        rain[k:k + len(ping)] += ping[:len(t) - k] * rnd.uniform(0.25, 1.0) ** 1.4 * np.interp(at, [0, 1.0, 3, 6, 8.4], [0.8, 1.0, 0.9, 0.65, 0.35])
    song = np.zeros(len(t))
    level = smooth((t - 0.5) / 2.2) * smooth((9.2 - t) / 4.5)
    for name, g in (("D3", 0.9), ("A3", 0.9), ("D4", 0.8), ("F#4", 0.7), ("A4", 0.55), ("E5", 0.35)):
        song += g * ensemble(note(name), seconds, rnd, level, voices=4, cents=11, cutoff=650, steep=1.2, vibrato=4, count=10)
    blast = mix(heard(crack, -9), heard(guns, -8), (blow, -6), heard(fire, -7), heard(roll, -18), (heard(thunder, -21), 0, 0.45))
    far = lowpass(cut(blast, 0, 1.6), 900)
    blast = mix(blast, (fade(far, 0.03, 0.6), -11, 0.47), (fade(lowpass(far, 500), 0.05, 0.6), -13, 1.06), (fade(lowpass(far, 380), 0.05, 0.6), -17, 1.95))
    blast = fit(room(highpass(blast, 30), rnd, 2.6, 0.18, bright=0.35, size=3.0, predelay=0.04), seconds)
    blast = _press(shelf(blast, 700, 5), 1, 13) * line(seconds, [(0, 1), (0.45, 1), (1.4, 0.62), (2.6, 0.40), (4.5, 0.26), (seconds, 0.12)])
    base = loudness(blast)
    glassy = fit(room(mix(heard(shards, base - 12), heard(rain, base - 16), heard(song, base - 22)), rnd, 3.2, 0.32, bright=0.55, size=2.5, predelay=0.03), seconds)
    return fade(limit(mix(blast, glassy), -0.5, release=0.15), 0, 1.6)


def FinaleWave(v, rnd):
    """The shock wave rolls over the planet: a low wall of wind that is far, here (1.1 s) and gone. While it comes everything rises (cut-off,
    pitch, level); at the front a dull pressure blow, the ground rattling, gusts tearing at it; then it sinks away behind you, slower than it
    came, and the last gravel settles."""
    seconds, front = 5.0, 1.1
    t = times(seconds)
    near = np.exp(-((t - front) ** 2) * np.where(t < front, 2.6, 0.55))
    after = np.where(t < front, 1.0, 0.86)                       # it moves away: everything a little lower
    after = np.convolve(np.pad(after, 6000, mode="edge"), np.hanning(12001) / np.hanning(12001).sum(), mode="same")[6000:-6000]
    wall = shaped_noise(seconds, rnd, [(30, -6), (80, 0), (220, 0), (500, -2), (1200, -5), (3000, -11), (7000, -24), (15000, -44)])
    wall = sweep(wall, "low", (170 + 3000 * near ** 1.6) * after, q=0.8) * near * _wander(seconds, rnd, 9, 0.65, 1)
    howl = np.zeros(len(t))
    for low, high, q, g in ((190, 480, 5, 1.0), (330, 900, 6, 0.7), (640, 1700, 6, 0.35)):
        centre = low * (high / low) ** near * after * 2 ** _wander(seconds, rnd, 2.2, -0.15, 0.15)
        howl += g * normalize(sweep(noise(seconds, rnd, "pink"), "band", centre, q=q, steps=40), 0) * _wander(seconds, rnd, 2.5, 0.4, 1)
    whoosh = source("oga_wind_whoosh/wind woosh loop.ogg")
    whoosh = fit(pitch(cut(whoosh, 1.7, 5.9), -3), seconds)
    tone = drive(osc((30 + 30 * near) * after, seconds) + 0.6 * osc((60 + 60 * near) * after, seconds) + 0.35 * osc((90 + 90 * near) * after, seconds), 2.2) * near
    blow = mix((_drop(1.5, 105, 38, 0.09, 0.20, 3.0), 0), (lowpass(pitch(piece(BANG % "cannon_02", out=0.3), -12), 1100), -3), (lowpass(pitch(piece(BREAK % "hit_02"), -7), 600), -4))
    rattle = scatter(_pieces(PEBBLES + ROCKS[:3]), seconds, rnd, moments(3.7, rnd, lambda s: 60 * np.interp(s, [0, 0.7, 1.1, 1.8, 3, 3.7], [0.02, 0.3, 1, 0.5, 0.12, 0.03])), (-10, 0),
                     lambda s: (-20, -4) if s < 2 else (-24, -9), 4500)
    x = mix(heard(wall, -12), heard(howl * near, -15), heard(whoosh * near, -19), (normalize(tone, 0), -17), (blow, -9, front - 0.05), heard(rattle, -17))
    x = room(x, rnd, 1.8, 0.16, bright=0.25, size=2.5, predelay=0.03)
    return fade(_press(highpass(fit(x, 5.3), 32), 2, 4), 0, 1.2)


def FinaleChord(v, rnd):
    """The afterglow. A wide chord of warm players: D and A deep, the ninth in the middle, and G where the third should be; at 1.9 s the G sinks to F sharp
    and it is home (the sad and the proud part). Above it one soft horn-like line, A4 - D5 - F sharp 5, never pushed, and a few last glints
    of the heart's glass, far away."""
    seconds = 7.3
    t = times(seconds)
    level = (0.12 + 0.88 * smooth(t / 0.9)) * (0.62 + 0.38 * smooth((3.4 - t) / 2.4)) * smooth((seconds - 0.1 - t) / 3.6)
    glow = 900 + 1200 * smooth(t / 1.6) * smooth((6.5 - t) / 4)
    chord = np.zeros(len(t))
    for name, g in (("D2", 0.75), ("A2", 0.85), ("D3", 0.85), ("A3", 0.8), ("E4", 0.55), ("A4", 0.35)):
        chord += g * ensemble(note(name), seconds, rnd, level, voices=5, cents=10, cutoff=glow, steep=1.1, vibrato=5, count=14)
    turn = smooth((t - 1.9) / 0.28)
    third = note("G4") * (note("F#4") / note("G4")) ** turn
    chord += 0.80 * ensemble(third, seconds, rnd, level, voices=5, cents=8, cutoff=glow * 1.1, steep=1.1, vibrato=6, count=12)
    chord += 0.40 * ensemble(third / 2, seconds, rnd, level, voices=4, cents=7, cutoff=glow, steep=1.1, vibrato=4, count=12)
    # the line above
    song = np.interp(t, [0, 0.95, 1.05, 3.05, 3.17, seconds], [note("A4"), note("A4"), note("D5"), note("D5"), note("F#5"), note("F#5")])
    solo_level = smooth((t - 0.12) / 0.5) * (0.8 + 0.2 * np.cos(2 * np.pi * 0.35 * t)) * smooth((seconds - 0.4 - t) / 3.0)
    solo = ensemble(song, seconds, rnd, solo_level, voices=2, cents=3, cutoff=900, steep=1.2, vibrato=11, rate=4.8, count=8)
    air = sweep(noise(seconds, rnd, "pink"), "band", 700 + 500 * smooth(t / 2), q=0.8) * level
    glints = np.zeros(len(t))
    for at, name, g in ((0.35, "D6", 0.7), (1.05, "A6", 0.6), (1.95, "F#6", 1.0), (2.6, "D7", 0.5), (3.2, "A6", 0.7), (4.1, "E6", 0.6), (4.9, "D6", 0.5)):
        ping = glass(note(name), 1.8, rnd, half=0.38, bright=0.35, soft=0.008)
        k = int(at * SR)
        glints[k:k + len(ping)] += g * ping[:len(t) - k]
    first = lowpass(noise(0.5, rnd, "pink"), 700) * decay(0.5, 0.1) * 0.3
    x = mix(heard(chord, -15), heard(solo, -18), heard(air, -40), heard(glints, -30), heard(first, -34))
    x = room(x, rnd, 2.8, 0.32, bright=0.4, size=2.6, predelay=0.035)
    return fade(fit(x, 7.6), 0, 2.0)
