"""Planet Harvest · sound recipes: the space station. A clean, quiet interior: pneumatics, small servos, soft signals in D major.
Everything stands in the same small metal room (_cabin), so the ids sound like one place."""
from au_core import *
from rezepte.h_ereignis import *

STEAM = "oga_steam/steam hisses - Marker #%d.wav"


def _cabin(x, rnd, wet=0.12, seconds=0.35, most=None):
    """Small padded metal room: short, not bright. most = the length the sound may have; the room's tail is let down to it."""
    x = room(x, rnd, seconds, wet, bright=0.45, size=0.5, predelay=0.006)
    return x if most is None or len(x) <= n_of(most) else fade(fit(x, most), 0, 0.10)


def _air(rnd, marker, seconds, low, high, fast=1.6):
    """Compressed air from a recorded steam valve: played faster (smaller valve), cut, held in a soft band."""
    x = cut(trim(source(STEAM % marker), -30), 0.02, 0.02 + seconds * fast)
    x = resample(x, fast)
    return normalize(highpass(lowpass(fit(x, seconds), high, order=4), low), 0.0)


def _slide(seconds, rnd, travel, low, high):
    """The leaf on its rail while it moves (smoothstep over `travel` seconds): air pushed aside, a linear motor, roller rumble."""
    t = times(seconds)
    u = np.clip(t / travel, 0, 1)
    speed = 4 * u * (1 - u)
    rush = sweep(noise(seconds, rnd, "pink"), "band", low + (high - low) * speed, q=0.9) * speed ** 1.2
    f = 92 + 88 * speed
    phase = np.cumsum(f) / SR
    motor = sum(a * np.sin(2 * np.pi * h * phase + h) for h, a in ((2, 0.6), (3, 0.35), (4, 0.4), (6, 0.2), (9, 0.08))) * speed
    roller = bandpass(clicks(seconds, rnd, 420 * speed, 0.6), 900, q=1.2) * speed
    return mix((rush, 4), (motor, -15), (roller, 6))


def StationDoorOpen(v, rnd):
    """Bolt lets go with a puff of air, the leaves slide apart in 0.45 s (rush and motor swell and fall with the speed),
    a soft rubber stop at the end."""
    seconds = 0.56
    travel = 0.43 + 0.02 * v
    puff = _air(rnd, 1 + 2 * v, 0.20, 500, 5200) * decay(0.20, 0.032)
    bolt = piece("kenney_rpg/OGG/metalLatch.ogg", seconds=0.09)
    bolt = lowpass(pitch(bolt, -5 - 2 * v), 4200)
    slide = _slide(seconds, rnd, travel, 420 + 60 * v, 1500 + 250 * v)
    stop = modal(0.13, [(118, 0.022, 1.0), (236 + 14 * v, 0.016, 0.7), (520, 0.008, 0.35)], strike=noise(0.006, rnd, "pink"))
    x = mix((puff, -5), (bolt, -12), (normalize(slide, 0), -5, 0.012), (normalize(stop, 0), -8, travel - 0.012))
    return _cabin(x, rnd, most=0.60)


def StationDoorClose(v, rnd):
    """The same leaves coming together: slide first, then they meet (rubber lips, a dull steel body) and the seal presses out
    a last short breath of air."""
    seconds = 0.58
    travel = 0.39 + 0.02 * v
    slide = _slide(seconds, rnd, travel, 460 + 40 * v, 1300 + 200 * v)
    grip = piece("kenney_rpg/OGG/metalClick.ogg", seconds=0.06)
    meet = modal(0.17, [(96 + 6 * v, 0.030, 1.0), (192, 0.024, 0.8), (318 + 20 * v, 0.016, 0.55), (690, 0.007, 0.25)], strike=noise(0.008, rnd, "pink"))
    steel = lowpass(piece("oga_metal_impact/thud%d.wav" % (2 + v), seconds=0.14), 1600)
    seal = _air(rnd, 2 + 2 * v, 0.15, 700, 4200) * decay(0.15, 0.028)
    x = mix((normalize(slide, 0), -6), (lowpass(pitch(grip, -4), 3500), -14), (drive(normalize(meet, 0), 1.6), -4, travel - 0.01),
            (pitch(steel, -5), -10, travel - 0.008), (seal, -9, travel + 0.02))
    return _cabin(x, rnd, most=0.62)


def StationFanLoop(v, rnd):
    """Ceiling fan: air through the grille (the bed), the pass of six slow blades as a soft whirr whose harmonics fit the
    loop, one turn slightly stronger than the next, a faint motor hum."""
    seconds = 3.0
    turn = snap(7.0, seconds)
    t = times(seconds)
    bed = loopable(shaped_noise(seconds + 0.5, rnd, [(60, -16), (180, -4), (420, 0), (900, -5), (2200, -14), (5000, -28), (12000, -50)]), 0.5)
    blade = np.cos(2 * np.pi * 6 * turn * t)
    bed = bed * (1 + 0.16 * blade + 0.07 * np.sin(2 * np.pi * turn * t + 0.7))
    whirr = sum(a * np.sin(2 * np.pi * h * 6 * turn * t + p) for h, a, p in
                ((2, 0.5, 0.3), (3, 0.6, 1.9), (4, 0.8, 4.0), (5, 0.6, 0.9), (6, 0.45, 2.7), (8, 0.25, 5.1), (10, 0.12, 1.2)))
    whirr = whirr * (1 + 0.12 * np.sin(2 * np.pi * turn * t))
    hum = partials(snap(100, seconds), seconds, [0.5, 1.0, 0.25, 0.4, 0, 0.15], rnd=rnd)
    return mix((bed, 0), (whirr, -21), (hum, -30))


def StationShutter(v, rnd):
    """The petals of the cupola fold open: the latch ring turns free, three geared motors (one deep and carrying, two small ones
    a moment behind it) run up, hold and slow down again, the hinges purr along, and the petals come to rest one after another
    in their rubber stops, the last and lowest one with the frame of the cupola under it."""
    seconds = 3.05
    t = times(seconds)
    x = np.zeros(len(t))
    for k, (low, high, start, end) in enumerate([(46, 92, 0.05, 2.55), (68, 137, 0.13, 2.62), (91, 184, 0.22, 2.70)]):
        x += normalize(servo(seconds, rnd, low, high, start, end, teeth=11 + 2 * k, rough=0.45), 0) * db([-3, -7, -11][k])
    u = np.clip((t - 0.08) / 2.55, 0, 1)
    speed = np.clip(np.minimum(u / 0.22, (1 - u) / 0.30), 0, 1)
    speed = speed * speed * (3 - 2 * speed)
    hinge = sweep(noise(seconds, rnd, "pink"), "band", 260 + 520 * speed, q=1.1) * speed * (1 + 0.25 * np.sin(2 * np.pi * 9 * t))
    ring_ = modal(0.12, [(310, 0.014, 1), (560, 0.012, 0.7), (1130, 0.007, 0.4), (1920, 0.004, 0.2)], strike=noise(0.003, rnd))

    def rest(tone):
        return normalize(modal(0.28, [(tone, 0.040, 1.0), (tone * 1.96, 0.030, 0.9), (tone * 3.3, 0.018, 0.6), (tone * 6.1, 0.008, 0.2)],
                               strike=noise(0.009, rnd, "pink")), 0)

    x = mix((shelf(lowpass(normalize(x, 0), 4200), 420, 6), -11), (normalize(hinge, 0), -16), (normalize(ring_, 0), -9),
            (rest(196), -11, 2.50), (rest(174), -9, 2.58), (drive(rest(110), 1.5), -3, 2.67),
            (normalize(lowpass(ring_, 1500), 0), -15, 2.70))
    return _cabin(x, rnd, 0.18, 0.6, most=3.2)


def BayArms(v, rnd):
    """Two robot arms reach in: shoulders (deep), elbows, then the quick wrists, each geared motor with its own travel, an air
    brake letting go first and a small clack where every joint stops; the last one locks."""
    seconds = 1.35
    moves = [(62, 118, 0.02, 0.92), (74, 139, 0.10, 1.00), (128, 247, 0.26, 1.06), (117, 220, 0.34, 0.98), (233, 440, 0.62, 1.12)]
    x = np.zeros(n_of(seconds))
    for k, (low, high, start, end) in enumerate(moves):
        arm = servo(seconds, rnd, low, high, start, end, teeth=11 + 2 * k, rough=0.6)
        x += normalize(arm, 0) * db([-5, -6, -5, -6, -8][k])
    brake = _air(rnd, 3, 0.18, 600, 4500) * decay(0.18, 0.030)
    clack = piece("kenney_rpg/OGG/metalLatch.ogg", seconds=0.1)
    lock = piece("oga_metal_impact/thud2.wav", seconds=0.2)
    x = mix((lowpass(normalize(x, 0), 5000), -5), (brake, -9), (pitch(clack, -6), -18, 0.93), (pitch(clack, -3), -17, 1.0), (pitch(clack, 0), -20, 1.06),
            (pitch(lock, -4), -8, 1.115),
            (normalize(modal(0.2, [(155, 0.03, 1), (310, 0.02, .6)], strike=noise(0.005, rnd)), 0), -9, 1.115))
    return _cabin(x, rnd, 0.16, 0.45, most=1.6)


def BayScan(v, rnd):
    """The scan frame runs up the finished thing and down again: a glassy pair of tones and a thin sheet of filtered air follow
    its height, small ticks of data on the way, a soft confirming tap at the end."""
    seconds, run = 0.95, 0.74
    t = times(seconds)
    height = np.sin(np.clip(t / run, 0, 1) * np.pi)
    level = smooth(t / 0.03) * smooth((run + 0.05 - t) / 0.12)
    f = note("D4") * 2 ** (height * 19 / 12)                    # D4 up to A5
    tone = sum(a * osc(f * r, seconds) for r, a in ((1, 0.8), (1.006, 0.8), (2.01, 0.3), (3.02, 0.1)))
    tone *= 1 - 0.30 * (0.5 + 0.5 * np.sin(2 * np.pi * 27 * t))
    sheet = sweep(noise(seconds, rnd, "pink"), "band", f * 3.0, q=3.0)
    ticks = np.zeros(len(t))
    for k in range(9):
        at = 0.05 + 0.078 * k
        h = np.sin(at / run * np.pi)
        tick = glass(note(["D5", "E5", "F#5", "A5", "B5", "D6"][min(int(h * 6), 5)]) * 2, 0.06, rnd, half=0.010, soft=0.001)
        ticks[int(at * SR):int(at * SR) + len(tick)] += tick * rnd.uniform(0.6, 1.0)
    tap = glass(note("D5"), 0.2, rnd, half=0.045, bright=0.6, soft=0.002) + 0.6 * glass(note("A5"), 0.2, rnd, half=0.04, bright=0.5, soft=0.002)
    hum = partials(note("D3"), seconds, [0.6, 1, 0.5, 0.25], rnd=rnd)
    x = mix((tone * level, -8), (sheet * level, 0), (ticks, -15), (hum * level, -30), (tap, -9, run))
    return _cabin(x, rnd, 0.18, 0.45, most=1.15)


def BayFlash(v, rnd):
    """Upgrade done. A discharge (snap of an arc and a falling whoomp), on it the power chord D-A-D with its third on top: a wall
    of detuned saws that opens like brass, and glass sparks (D6 F#6 A6) flying off in the first quarter second."""
    seconds = 1.15
    t = times(seconds)
    snap_ = normalize(bandpass(noise(0.08, rnd), 2400, q=0.7) * decay(0.08, 0.009), 0)
    whoomp = osc(110 * 2 ** (1.6 * np.exp(-t * 16)) * 0.67, seconds) * decay(seconds, 0.07)
    flash = sweep(noise(seconds, rnd, "pink"), "band", 500 + 3800 * np.exp(-t * 5), q=0.9) * decay(seconds, 0.075) * smooth(t / 0.004)
    level = smooth(t / 0.006) * (0.26 + 0.74 * 0.5 ** (t / 0.17)) * smooth((seconds - t) / 0.5)
    opens = 1100 + 5200 * 0.5 ** (t / 0.18)
    chord = np.zeros(len(t))
    for name, gain_ in (("D3", 0.55), ("A3", 0.7), ("D4", 0.9), ("A4", 0.75), ("D5", 0.65), ("F#5", 0.6)):
        chord += gain_ * ensemble(note(name), seconds, rnd, level, voices=4, cents=9, cutoff=opens, vibrato=3)
    chord = drive(normalize(chord, 0) * 1.0, 1.6)
    sparks = np.zeros(len(t))
    for k, name in enumerate(("D6", "F#6", "A6", "D7", "A6", "F#6")):
        at = int((0.02 + 0.055 * k) * SR)
        ping = glass(note(name), 0.7, rnd, half=0.10, bright=0.5, soft=0.002)
        sparks[at:at + len(ping)] += ping[:len(sparks) - at] * 0.8 ** k
    x = mix((snap_, -4), (whoomp, -7), (normalize(flash, 0), -6), (chord, -3), (sparks, -9))
    return fit(_cabin(x, rnd, 0.24, 0.8), 1.28) * line(1.28, [(0, 1), (0.9, 1), (1.28, 0)])


def ToolWallBar(v, rnd):
    """The bar in front of a tool swings away: a fingertip-size servo, a catch that opens at once and a latch at the end."""
    seconds = 0.42
    swing = servo(seconds, rnd, [150, 165][v], [330, 294][v], 0.015, 0.31 + 0.03 * v, teeth=13, rough=0.3)
    catch = pitch(piece("kenney_rpg/OGG/metalClick.ogg", seconds=0.05), -2 - 2 * v)
    latch = pitch(piece("kenney_rpg/OGG/metalLatch.ogg", seconds=0.11), -7 + 2 * v)
    body = modal(0.09, [(210 + 25 * v, 0.014, 1), (455, 0.009, 0.6), (980 + 60 * v, 0.005, 0.3)], strike=noise(0.004, rnd))
    x = mix((lowpass(normalize(swing, 0), 4500), -10), (catch, -9), (latch, -7, 0.31 + 0.03 * v), (normalize(body, 0), -5, 0.31 + 0.03 * v))
    return _cabin(lowpass(x, 7500), rnd, 0.10, 0.3, most=0.58)


def ToolWallTake(v, rnd):
    """The magnets let go (a round pluck that drops in pitch, two steel faces parting), the tool comes free and rings softly on
    A5 and D6 while it lifts, a breath of air under it."""
    seconds = 0.58
    t = times(seconds)
    pluck = osc(165 * 2 ** (0.9 * np.exp(-t * 38)), seconds) * decay(seconds, 0.034)
    pluck = drive(pluck, 1.8) + 0.4 * osc(330 * 2 ** (0.7 * np.exp(-t * 45)), seconds) * decay(seconds, 0.022)
    part = pitch(piece("oga_metal_impact/clink2.wav", seconds=0.12), -9)
    ringing = glass(note("A5"), seconds, rnd, half=0.11, bright=0.35, soft=0.006) + 0.7 * pad(glass(note("D6"), seconds - 0.05, rnd, half=0.12, bright=0.3, soft=0.010), 0.05)[:len(t)]
    under = glass(note("D5"), seconds, rnd, half=0.09, bright=0.4, soft=0.008)
    lift = sweep(noise(seconds, rnd, "pink"), "band", np.linspace(500, 1700, len(t)), q=1.2) * smooth(t / 0.05) * decay(seconds, 0.09)
    x = mix((pluck, -6), (lowpass(part, 5000), -9), (ringing, -9), (under, -11), (lift, -1))
    return _cabin(x, rnd, 0.16, 0.4, most=0.62)


def DeskWake(v, rnd):
    """A console wakes: a relay tick, the panel's light coming up as a soft swell of air, a chirp that runs D5-A5 and settles on
    D6 (round, FM, no beep)."""
    seconds = 0.46
    t = times(seconds)
    tick = modal(0.05, [(820, 0.006, 1), (1900, 0.003, 0.5)], strike=noise(0.002, rnd))
    glow = sweep(noise(seconds, rnd, "pink"), "band", np.linspace(400, 1800, len(t)), q=1.0) * smooth(t / 0.12) * smooth((0.34 - t) / 0.2)
    x = mix((normalize(tick, 0), -13), (glow, -10))
    for name, at, half, gain_ in (("D5", 0.03, 0.035, -5), ("A5", 0.105, 0.040, -5), ("D6", 0.18, 0.065, -6)):
        f = note(name) * (1 - 0.10 * np.exp(-times(0.27) * 70))
        blip = fm(f, 2.0, 0.55 * decay(0.27, 0.04), 0.27) * decay(0.27, half) * smooth(times(0.27) / 0.008)
        warm = osc(f / 2, 0.27) * decay(0.27, half) * smooth(times(0.27) / 0.008)
        x = mix(x, (fade(blip, 0, 0.08), gain_, at), (fade(warm, 0, 0.08), gain_ - 5, at))
    return _cabin(x, rnd, 0.10, 0.3, most=0.58)


def CargoArrived(v, rnd):
    """A container docks: clamps meet (recorded steel, a deep hull body, a short breath of air), then two cheerful notes a
    fourth apart, A5 up to D6, on a soft struck bar with its octave below."""
    seconds = 1.25
    hull = modal(0.45, [(74, 0.075, 1.0), (148, 0.060, 0.9), (231, 0.040, 0.7), (367, 0.026, 0.45), (610, 0.014, 0.25)], strike=noise(0.010, rnd, "pink"))
    steel = lowpass(pitch(piece("oga_metal_impact/thud3.wav", seconds=0.3), -6), 2600)
    clamp = pitch(piece("rubberduck_break/bfh1_metal_hit_05.ogg", seconds=0.25), -2)
    air = _air(rnd, 1, 0.3, 500, 4000) * decay(0.3, 0.045)
    x = mix((drive(normalize(hull, 0), 1.5), -3), (steel, -4), (lowpass(clamp, 3500), -6, 0.035), (air, -15, 0.06))
    for name, at, half, gain_ in (("A5", 0.27, 0.075, -10), ("D6", 0.43, 0.150, -9)):
        length = seconds - at
        t = times(length)
        bar = sum(a * np.sin(2 * np.pi * note(name) * r * t) * 0.5 ** (t / (half * h)) for r, a, h in ((0.5, 0.65, 1.3), (1, 1, 1), (2, 0.16, 0.5), (3.98, 0.10, 0.18)))
        bar *= smooth(t / 0.004) * (1 + 0.12 * np.sin(2 * np.pi * 5.5 * t))
        mallet = bandpass(noise(0.012, rnd), 1800, q=1.0) * decay(0.012, 0.002)
        x = mix(x, (bar, gain_, at), (mallet, gain_ - 8, at))
    return fit(room(x, rnd, 0.7, 0.2, bright=0.45, size=0.8), seconds) * line(seconds, [(0, 1), (0.95, 1), (seconds, 0)])


def _whistle(points, rnd, trill=0.0, trill_hz=19.0, bite=0.35):
    """One syllable of a small robot: a whistle gliding through (time, note) points, a little hoarse (FM by itself and by noise),
    spoken through a speaker the size of a coin. trill = depth of the warble in semitones."""
    seconds = points[-1][0]
    t = times(seconds)
    semis = np.interp(t, [p[0] for p in points], [12 * np.log2(note(p[1]) / 440) for p in points])
    k = max(3, int(0.018 * SR))                                  # rounded corners instead of a zigzag
    semis = np.convolve(np.pad(semis, k, mode="edge"), np.hanning(k) / np.hanning(k).sum(), mode="same")[k:-k]
    grain = lowpass(noise(seconds, rnd), 60) * 1.2
    f = 440 * 2 ** ((semis + trill * np.sin(2 * np.pi * trill_hz * t) + 0.35 * grain) / 12)
    phase = 2 * np.pi * np.cumsum(f) / SR
    x = np.sin(phase + bite * np.sin(phase)) + 0.30 * np.sin(phase / 2 + 0.5 * np.sin(phase))
    return x * smooth(t / 0.012) * smooth((seconds - t) / 0.035)


def CrewCheer(v, rnd):
    """The two little station robots are happy: one a fifth lower than the other, they whistle over each other, always upwards, with
    a warbled last syllable. Their servos wriggle and their feet patter on the deck."""
    if v == 0:
        low = [(0.0, [(0, "D5"), (0.05, "D5"), (0.15, "A5")], 0), (0.19, [(0, "F#5"), (0.05, "F#5"), (0.20, "D6")], 0),
               (0.62, [(0, "A5"), (0.07, "D6"), (0.17, "D6"), (0.30, "F#6")], 0.7)]
        high = [(0.36, [(0, "A5"), (0.07, "D6")], 0), (0.46, [(0, "B5"), (0.07, "E6")], 0), (0.56, [(0, "D6"), (0.09, "F#6")], 0),
                (0.72, [(0, "D6"), (0.10, "A6"), (0.32, "A6")], 0.9)]
    else:
        high = [(0.0, [(0, "D6"), (0.06, "F#6")], 0), (0.09, [(0, "D6"), (0.06, "F#6")], 0), (0.18, [(0, "E6"), (0.12, "A6"), (0.20, "F#6")], 0),
                (0.78, [(0, "F#6"), (0.06, "D6"), (0.17, "A6")], 0), (0.98, [(0, "F#6"), (0.05, "A6"), (0.20, "A6")], 0.8)]
        low = [(0.34, [(0, "D5"), (0.13, "B5"), (0.24, "A5")], 0.4), (0.60, [(0, "A5"), (0.06, "F#5"), (0.20, "D6"), (0.30, "D6")], 0.6),
               (0.95, [(0, "A5"), (0.12, "D6"), (0.24, "D6")], 0.8)]
    x = silence(1.3)
    for at, points, trill in low:
        x = mix(x, (_whistle(points, rnd, trill, 15, 0.55), -3, at))
    for at, points, trill in high:
        x = mix(x, (_whistle(points, rnd, trill, 21, 0.30), -6, at))
    x = bell(bell(highpass(x, 380), 950, 4, q=1.6), 2300, 3, q=2.0)
    x = lowpass(x, 5200, order=4)
    feet = [piece("rubberduck_break/bfh1_metal_hit_01.ogg", seconds=0.06), piece("kenney_rpg/OGG/metalClick.ogg", seconds=0.05)]
    patter = scatter(feet, 1.2, rnd, [0.02 + 0.118 * k + rnd.uniform(-0.012, 0.012) for k in range(9)], (-9, -5), (-8, 0), 3200)
    wriggle = np.zeros(n_of(1.3))
    for k in range(5):
        part = servo(0.2, rnd, 180, 300 + 40 * (k % 2), 0.0, 0.18, rough=0.3)
        at = int((0.05 + 0.21 * k) * SR)
        wriggle[at:at + len(part)] += part
    x = mix((normalize(x, 0), 0), (patter, -15), (lowpass(normalize(wriggle, 0), 3500), -21))
    return _cabin(x, rnd, 0.09, 0.3, most=1.45)
