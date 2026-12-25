"""Planet Harvest · sound recipes: hover bike, hover hauler, drift collector and what all vehicles share.

Engine model of the game: Idle plays whenever the vehicle is on, Run is added with speed and its pitch follows speed
(built for 0.7 … 1.6), Boost is added on top. One family of notes for all of it: the bike's shaft turns at 73.5 Hz (D2),
the hauler's at half of that, the collector sings D major. Loops are 4 s (boost and unloading 3.5 s) and circular, see h_fahrzeuge.py.
"""
from au_core import *
from rezepte import h_fahrzeuge as h

LOOP = 4.0


def _spool(seconds, points, curve=1.0):
    """Speed curve through (time, share of idle speed) points, corners rounded: a rotor has inertia."""
    raw = line(seconds, points, curve)
    k = n_of(0.09)
    smooth = np.convolve(np.pad(raw, k, mode="edge"), np.hanning(k) / np.hanning(k).sum(), mode="same")
    return smooth[k:-k]


# ------------------------------------------------------------------ hover bike


def BikeIdle(v, rnd):
    """Lift field (D4 A4 D5 A5, slowly beating) over a small turbine: shaft hum on 73.5 Hz, eleven-blade tone at 808 Hz,
    intake air, a faint gearbox tick 12 times a second. Speed and level wander a little."""
    return h.bike(LOOP, rnd)


def BikeRun(v, rnd):
    """The same turbine at twice the shaft speed (147 Hz, D3). Layers: shaft growl, blade tones 7 and 11 (1029, 1617 Hz)
    half tone half air, the lift field an octave up (D5 A5 D6), air tearing past in gusts, buffeting below."""
    shaft = h.turns(LOOP, 2 * h.BASE, 0.010, rnd, 0.5, 7.0)
    step = 1 / (2 * h.BASE * LOOP)
    growl = h.tones(shaft, {1: -4, 2: 0, 3: -1, 4: -3, 5: -6, 6: -7, 8: -12, 9: -13}, rnd, 0.3, 9.0)
    growl = np.tanh(h.level(growl, 0.4) * 1.8) * (0.8 + 0.2 * h.pulse(shaft, 0.5, 2))
    sing = h.tones(shaft, {7: 0, 6: -10, 8: -10, 11: -5, 10: -15, 12: -15, 14: -12, 18: -18}, rnd, 0.5, 14.0)
    sing = sing * h.swell(LOOP, rnd, 2.5, 1, 12)
    lift = h.tones(shaft, {4: 0, 4 + 4 * step: -2, 6: -4, 6 + 7 * step: -6, 8: -8, 8 + 9 * step: -10}, rnd, 0.15, 5.0)
    rush = h.air(LOOP, rnd, [(120, -26), (400, -7), (900, 0), (1800, -1), (3500, -6), (7000, -15), (14000, -30)], 4.5, 3, 20)
    tear = h.air(LOOP, rnd, [(800, -40), (2200, -8), (4000, 0), (6500, -4), (12000, -20)], 7.0, 6, 32)
    buffet = h.air(LOOP, rnd, [(40, -20), (110, 0), (260, -3), (600, -18), (1500, -40)], 5.0, 4, 16)
    return mix((h.level(growl), -4), (h.level(sing), -5), (h.level(lift), -6), (h.level(rush), -1), (h.level(tear), -13),
               (h.level(buffet), -9))


def BikeBoost(v, rnd):
    """Afterburner: a skewed roar with crackle centred on 700 Hz, a deeper body, the nozzle howling on D (294, 588, 882 Hz)
    as narrow noise, hot hiss on top; the flame flutters 9 to 30 times a second."""
    seconds = 3.5
    fire = h.roar(seconds, rnd, [(80, -16), (250, -3), (600, 0), (1300, -3), (3000, -9), (7000, -20), (15000, -40)], 0.22, 3.5, 9, 30)
    body = h.roar(seconds, rnd, [(50, -14), (110, -1), (220, 0), (450, -8), (1000, -26)], 0.15, 4.0, 4, 14)
    nozzle = h.turns(seconds, h.BASE, 0.02, rnd, 1, 9)
    howl = h.tones(nozzle, {4: 0, 6: -6, 8: -3, 12: -8, 16: -15}, rnd, 0.8, 11.0)
    hiss = h.air(seconds, rnd, [(1000, -36), (2800, -5), (5000, 0), (9000, -8), (16000, -26)], 3.5, 8, 40)
    return mix((h.level(fire), 0), (h.level(body), -4), (h.level(howl), -5), (h.level(hiss), -17))


def BikeStart(v, rnd):
    """Switch clack, turbine spooling from a fifth of its speed up to idle in 0.9 s with a small overshoot; at 0.5 s the
    lift field catches (a soft whomp, the chord swings in). Ends as BikeIdle and fades out under it."""
    seconds = 1.38
    speed = _spool(seconds, [(0, 0.20), (0.12, 0.26), (0.5, 0.72), (0.86, 1.06), (1.08, 1.0)])
    catch = line(seconds, [(0.40, 0.0), (0.56, 1.15), (0.68, 0.72), (0.82, 1.08), (0.98, 1.0)])
    engine = h.bike(seconds, rnd, speed, catch)
    engine = fade(engine * line(seconds, [(0, 1.5), (0.5, 1.15), (0.9, 1.0)]), 0.004, 0.0)
    engine *= line(seconds, [(1.0, 1.0), (1.36, 0.0)]) ** 1.3
    clack = mix((h.knock(0.1, rnd, [(420, 0.012, 1), (1130, 0.007, 0.6), (2450, 0.004, 0.3)], 2.5, 5000), 0),
                (h.piece("rubberduck_100a/metal_03.ogg", 0, 0.12, 0.08), -9))
    whomp = h.drop(0.3, 190, 96, 0.05, 0.055, 0.012)
    puff = bandpass(noise(0.3, rnd), 520, 0.8) * line(0.3, [(0, 0), (0.05, 1), (0.3, 0)], 1.4)
    igniter = h.scatter(seconds, [h.knock(0.02, rnd, [(2900, 0.002, 1), (4300, 0.0015, 0.5)], 0.6, 9000)], rnd,
                        0.05 + np.arange(9) * 0.034, (-6, 0), 0.6, False)[:n_of(seconds)]
    return mix((engine, 0), (clack, -10), (whomp, -11, 0.47), (h.level(puff), -11, 0.45), (igniter, -25))


def BikeStop(v, rnd):
    """Idle from the first sample; the lift field lets go, the turbine winds down, at 0.8 s the bike settles on its skids:
    two soft rubber-and-steel touches, a little grit."""
    seconds = 1.38
    speed = _spool(seconds, [(0, 1.0), (0.08, 1.0), (0.45, 0.66), (0.9, 0.34), (1.38, 0.16)])
    drop_ = line(seconds, [(0.05, 1.0), (0.30, 0.75), (0.62, 0.22), (0.80, 0.0)])
    engine = h.bike(seconds, rnd, speed, drop_) * line(seconds, [(0.6, 1.0), (1.32, 0.0)], 0.8)
    sigh = bandpass(noise(0.6, rnd), 700, 0.7) * line(0.6, [(0, 0), (0.25, 1), (0.6, 0)])
    first = mix((h.drop(0.2, 150, 82, 0.02, 0.026), 0),
                (h.knock(0.2, rnd, [(236, 0.03, 1), (412, 0.022, 0.7), (735, 0.014, 0.5), (1320, 0.008, 0.25)], 5, 2600), -3),
                (lowpass(h.piece("rubberduck_100a/metal_07.ogg", 0, 0.3, 0.15), 3500), -9))
    second = mix((h.drop(0.16, 165, 92, 0.02, 0.02), 0),
                 (h.knock(0.2, rnd, [(262, 0.026, 1), (470, 0.02, 0.6), (905, 0.012, 0.4)], 5, 2600), -3))
    grit = h.piece("tinyworlds_steps/gravel.ogg", 0.05, 0.3, 0.2)
    return mix((engine, 0), (h.level(sigh), -14, 0.12), (first, -5, 0.80), (second, -10, 0.93), (highpass(grit, 900), -20, 0.80))


# ------------------------------------------------------------------ hover hauler


def HaulerIdle(v, rnd):
    """Heavy lift field (D3 A3 D4 A4, beating every one to four seconds) over a big slow turbine: shaft hum on 36.75 Hz
    with most of its strength between 110 and 500 Hz, seven-blade fan at 257 Hz beating the air 4.5 times a second,
    a low rumble in the frame."""
    return h.hauler(LOOP, rnd)


def _rattle(seconds, rnd, per_second):
    """Cargo frame: bars, chain and lashings knocking against each other in small bursts, none of them standing out."""
    bars = [h.knock(0.16, rnd, [(f * r, 0.016 / r ** 0.6, a) for r, a in ((1, 1), (1.72, 0.7), (2.61, 0.6), (3.9, 0.35))], 1.5, 6500)
            for f in (410, 505, 620, 760)]
    links = [h.piece("oga_wood_metal/wood_and_metal_vol.2/metal%d.aif" % k, 0, 0.14, 0.1) for k in (2, 5, 8)]
    links += [h.piece("rubberduck_100a/metal_%02d.ogg" % k, 0, 0.2, 0.12) for k in (3, 6)]
    bars, links = [[x / np.sqrt(np.sum(x ** 2)) for x in group] for group in (bars, links)]
    shake = np.clip(0.45 + 0.75 * h.wander(seconds, rnd, 0.5, 4.0), 0, 1)
    one = h.scatter(seconds, bars, rnd, h.often(seconds, rnd, per_second * 1.6, shake), (-10, 0), 2.5)
    two = h.scatter(seconds, links, rnd, h.often(seconds, rnd, per_second, shake), (-10, 0), 3.0)
    both = np.tanh((h.level(one) + h.level(two) * db(-3)) * 1.2)        # no single clang may stand out: the loop would show
    return h.turn_eq(both, [(150, -12), (400, 0), (2200, 0), (5000, -9), (12000, -24)])


def HaulerRun(v, rnd):
    """Turbine under load at twice the shaft speed (73.5 Hz, D2). Layers: a saturated shaft growl, five-blade tone on
    367.5 Hz with side bands, lift field (D4 A4), a labouring throb 9 times a second, heavy wash of air, rumble,
    the cargo frame rattling."""
    shaft = h.turns(LOOP, h.BASE, 0.012, rnd, 0.25, 5.0)
    step = 1 / (h.BASE * LOOP)
    throb = h.pulse(shaft, 36 / (h.BASE * LOOP), 1.3)
    growl = h.tones(shaft, {1: -5, 2: 0, 3: -1, 4: -2, 5: -4, 6: -5, 7: -7, 8: -8, 9: -10, 11: -12, 13: -15}, rnd, 0.3, 7.0)
    growl = np.tanh(h.level(growl, 0.45) * 2.4) * (0.7 + 0.3 * throb)
    blades = h.tones(shaft, {5: 0, 4: -9, 6: -9, 10: -4, 9: -13, 11: -13, 15: -9, 20: -15}, rnd, 0.5, 11.0) * h.swell(LOOP, rnd, 2, 1, 8)
    lift = h.tones(shaft, {4: 0, 4 + 2 * step: -2, 6: -3, 6 + 3 * step: -5, 8: -6, 8 + 5 * step: -8, 12: -13}, rnd, 0.15, 3.0)
    wash = h.air(LOOP, rnd, [(80, -16), (200, -4), (480, 0), (1000, -2), (2200, -8), (5000, -19), (12000, -36)], 3.5, 3, 15)
    rumble = h.air(LOOP, rnd, [(35, -14), (70, 0), (150, -1), (300, -14), (700, -40)], 4.0, 3, 12)
    return mix((h.level(growl), 0), (h.level(blades), -7), (h.level(lift), -8), (h.level(wash * (0.75 + 0.25 * throb)), -3),
               (h.level(rumble), -6), (h.level(_rattle(LOOP, rnd, 9)), -6))


def HaulerBoost(v, rnd):
    """Heavy thrust: a skewed roar centred on 300 Hz, a pressure layer below it, the duct howling on D and A (147, 220,
    294, 441 Hz) as narrow noise, a rough mid layer so small speakers have something to say; slow heavy flutter."""
    seconds = 3.5
    fire = h.roar(seconds, rnd, [(50, -14), (140, -3), (320, 0), (700, -4), (1600, -11), (4000, -22), (12000, -42)], 0.22, 3.5, 5, 20)
    press = h.roar(seconds, rnd, [(30, -12), (65, 0), (130, -1), (260, -14), (600, -40)], 0.12, 4.0, 3, 10)
    rough = h.roar(seconds, rnd, [(300, -24), (800, -3), (1400, 0), (2600, -6), (6000, -22)], 0.28, 5.0, 12, 45)
    duct = h.turns(seconds, h.BASE, 0.018, rnd, 0.6, 6)
    howl = h.tones(duct, {2: 0, 3: -2, 4: -1, 6: -5, 8: -9, 10: -13}, rnd, 0.8, 8.0)
    return mix((h.level(fire), 0), (h.level(press), -5), (h.level(rough), -8), (h.level(howl), -6))


def HaulerStart(v, rnd):
    """Relay clunk, the starter motor whirring up (a coarse gear whine), the big turbine following from a sixth of its
    speed to idle in 1.15 s; at 0.65 s the lift field takes the weight with a deep whomp and the frame clatters once."""
    seconds = 1.58
    speed = _spool(seconds, [(0, 0.17), (0.15, 0.22), (0.65, 0.62), (1.05, 1.03), (1.25, 1.0)])
    catch = line(seconds, [(0.52, 0.0), (0.74, 1.15), (0.90, 0.78), (1.06, 1.05), (1.2, 1.0)])
    engine = h.hauler(seconds, rnd, speed, catch) * line(seconds, [(0, 1.5), (0.6, 1.2), (1.1, 1.0)])
    engine *= line(seconds, [(1.2, 1.0), (1.56, 0.0)]) ** 1.3
    gear = _spool(0.95, [(0, 0.35), (0.25, 0.8), (0.95, 1.25)])
    starter = h.tones(h.turns(0.95, 92 * gear), {2: -6, 3: -3, 5: 0, 7: -4, 10: -8, 15: -14}, rnd, 0.35, 20.0)
    starter = h.level(starter) * line(0.95, [(0, 0.0), (0.05, 1), (0.5, 0.8), (0.95, 0.0)])
    clunk = mix((h.drop(0.22, 150, 70, 0.02, 0.03), 0), (h.piece("rubberduck_100a/metal_09.ogg", 0, 0.3, 0.2), -3),
                (h.knock(0.2, rnd, [(310, 0.02, 1), (690, 0.012, 0.7), (1480, 0.007, 0.4)], 3, 4000), -4))
    whomp = mix((h.drop(0.5, 130, 62, 0.07, 0.09, 0.02), 0), (h.drop(0.4, 260, 147, 0.06, 0.06, 0.02), -7))
    puff = bandpass(noise(0.45, rnd), 340, 0.7) * line(0.45, [(0, 0), (0.08, 1), (0.45, 0)], 1.4)
    clatter = fit(_rattle(1.0, rnd, 14), 0.4) * line(0.4, [(0, 1), (0.4, 0)])
    return mix((engine, 0), (clunk, -6), (starter, -13, 0.04), (whomp, -8, 0.62), (h.level(puff), -11, 0.60), (h.level(clatter), -19, 0.68))


def HaulerStop(v, rnd):
    """Idle from the first sample; the field sags, the turbine winds down, at 0.95 s four tonnes sit down: a deep double
    thud with hull resonance, the frame rattles once, air leaves the struts."""
    seconds = 1.58
    speed = _spool(seconds, [(0, 1.0), (0.1, 1.0), (0.6, 0.66), (1.1, 0.40), (1.58, 0.22)])
    sag = line(seconds, [(0.05, 1.0), (0.4, 0.8), (0.8, 0.3), (0.98, 0.0)])
    engine = h.hauler(seconds, rnd, speed, sag) * line(seconds, [(0.75, 1.0), (1.50, 0.0)], 0.8)
    hull = [(118, 0.05, 1), (187, 0.045, 0.9), (296, 0.035, 0.8), (455, 0.025, 0.6), (820, 0.015, 0.35), (1390, 0.009, 0.2)]
    seat = mix((h.drop(0.4, 120, 54, 0.03, 0.05), 0), (h.knock(0.4, rnd, hull, 7, 2200), -2),
               (lowpass(h.piece("rubberduck_100a/metal_08.ogg", 0, 0.45, 0.3), 3000), -5))
    again = mix((h.drop(0.3, 130, 62, 0.03, 0.035), 0), (h.knock(0.3, rnd, [(f * 1.09, d * 0.8, a) for f, d, a in hull], 7, 2000), -3))
    rattle = fit(_rattle(1.0, rnd, 16), 0.35) * line(0.35, [(0, 1), (0.35, 0)])
    vent = h.air(0.5, rnd, [(400, -30), (1400, -3), (2600, 0), (5000, -8), (10000, -26)]) * line(0.5, [(0, 0), (0.05, 1), (0.5, 0)], 0.7)
    return mix((engine, 0), (seat, -2, 0.95), (again, -8, 1.10), (h.level(rattle), -17, 0.97), (h.level(vent), -17, 1.0))


# ------------------------------------------------------------------ alien drift collector


def CollectorIdle(v, rnd):
    """Five bowed-glass voices on D4 A4 D5 E5 F#5, each a slightly detuned pair, rising and falling in turn; breath on the
    same notes and a thin veil of air. Nothing turns, nothing burns."""
    return h.glider(LOOP, rnd)


def CollectorRun(v, rnd):
    """The song without its third, so it stays consonant with itself while the pitch moves: D4 A4 D5 A5 D6 in pairs that
    beat 1.5 to 4 times a second, stronger upper partials, a shimmer six times a second, narrow breath, air hiss."""
    root = h.turns(LOOP, 293.75, 0.0035, rnd, 2, 7)
    step = 1 / (293.75 * LOOP)
    fifth = 440.0 / 293.75
    notes = {1: (-5, 6), fifth: (-3, 7), 2: (0, 9), 2 * fifth: (-4, 11), 4: (-9, 14)}
    song = np.zeros(n_of(LOOP))
    breath = np.zeros(n_of(LOOP))
    for k, (ratio, (decibel, apart)) in enumerate(notes.items()):
        ratio = round(ratio * 293.75 * LOOP) * step
        life = h.swell(LOOP, rnd, 2.5, 0.25, 1.5) * tremolo(np.ones(n_of(LOOP)), 6.0, 0.22, phase=0.21 * k)
        pair = h.tones(root, {ratio: 0, ratio + apart * step: -3, 2 * ratio: -9, 3 * ratio: -15,
                              round(4.01 * ratio / step) * step: -21}, rnd, 0.10, 4.0)
        song += db(decibel) * pair * life
        breath += db(decibel) * h.tone(root, ratio, rnd, 1.0, 26.0) * life
    hiss = h.air(LOOP, rnd, [(700, -34), (1800, -8), (3600, 0), (6500, -3), (12000, -18)], 4.0, 2, 14)
    glide_ = h.air(LOOP, rnd, [(150, -20), (420, 0), (900, -2), (1800, -12), (4000, -30)], 3.5, 1, 9)
    return mix((h.level(h.turn_eq(song, [(250, -2), (700, 1), (1500, 0), (3000, -5), (7000, -16)])), 0), (h.level(breath), -10),
               (h.level(hiss), -15), (h.level(glide_), -13))


def _bowl(rnd, hertz, seconds=0.7, half_life=0.11):
    """A small glass bowl touched with a soft mallet: slightly inharmonic, each partial a beating pair."""
    modes = []
    for ratio, a, d in ((1, 1, 1), (2.76, 0.32, 0.5), (5.3, 0.12, 0.25)):
        modes += [(hertz * ratio, half_life * d, a), (hertz * ratio * 1.004, half_life * d, a * 0.7)]
    return h.knock(seconds, rnd, modes, 3, 5000)


def CollectorStart(v, rnd):
    """A glass touch on D5 and A5, then the voices of the idle swell in one after the other from below (a semitone and a half
    flat, gliding into tune), breath first. Ends as CollectorIdle and fades out under it."""
    seconds = 1.38
    levels = [line(seconds, [(0.0 + 0.10 * k, 0.05 if k < 2 else 0.0), (0.38 + 0.13 * k, 1.0)], 0.8) for k in range(5)]
    bend = 2 ** (line(seconds, [(0, -1.5), (0.8, 0.0)], 0.6) / 12)
    song = h.glider(seconds, rnd, levels, bend) * line(seconds, [(1.0, 1.0), (1.36, 0.0)]) ** 1.3
    inhale = sweep(noise(0.8, rnd), "band", glide(0.8, 600, 2600), 2.2) * line(0.8, [(0, 0.05), (0.42, 1), (0.8, 0)], 1.3)
    return mix((song, 0), (_bowl(rnd, 587.5), -12), (_bowl(rnd, 881.0), -17, 0.07), (h.level(inhale), -15))


def CollectorStop(v, rnd):
    """CollectorIdle from the first sample; the upper voices leave first, the rest sinks by three semitones and thins to
    the low D, a last glass touch and a breath out."""
    seconds = 1.38
    levels = [line(seconds, [(0.03, 1.0), (1.32 - 0.19 * k, 0.0)], 0.9) for k in range(5)]
    bend = 2 ** (line(seconds, [(0.05, 0.0), (1.3, -3.0)], 1.5) / 12)
    song = h.glider(seconds, rnd, levels, bend) * line(seconds, [(0.9, 1.0), (1.36, 0.0)])
    exhale = sweep(noise(1.0, rnd), "band", glide(1.0, 2200, 500), 2.0) * line(1.0, [(0, 0), (0.25, 1), (1.0, 0)], 0.8)
    return mix((song, 0), (_bowl(rnd, 440.0), -15, 0.10), (_bowl(rnd, 293.7), -13, 0.30), (h.level(exhale), -17, 0.1))


def CollectorGulp(v, rnd):
    """Suction gulp: air rushing into a narrowing throat (a noise band climbing in 0.16 s), cut off by the gulp itself
    (two bubbles whose pitch falls, then jumps up), a glass bowl answering on A or D."""
    suck_time = (0.17, 0.21)[v]
    climb = glide(suck_time, (420, 330)[v], (1900, 1500)[v], 1.6)
    suck = sweep(noise(suck_time, rnd), "band", climb, 3.0) * line(suck_time, [(0, 0.5), (suck_time * 0.85, 1), (suck_time, 0)], 1.3)
    throat = osc(climb * 0.5, suck_time) * line(suck_time, [(0, 0.1), (suck_time * 0.85, 1), (suck_time, 0)], 2)

    def bubble(length, low, high, top):
        f = concat(glide(length * 0.35, top, low), glide(length * 0.65, low, high, 1.4))
        x = np.sin(2 * np.pi * np.cumsum(f) / SR) + 0.25 * np.sin(4 * np.pi * np.cumsum(f) / SR)
        return x * np.interp(np.linspace(0, 1, len(f)), [0, 0.08, 0.4, 1], [0, 1, 0.7, 0]) ** 1.5
    one, two = bubble(0.13, (230, 200)[v], (560, 640)[v], (420, 380)[v]), bubble(0.085, (340, 310)[v], (820, 720)[v], (480, 450)[v])
    lip = lowpass(noise(0.03, rnd), 1800) * decay(0.03, 0.006)
    ring_ = _bowl(rnd, (881.0, 1174.0)[v], 0.36, 0.05)
    at = suck_time - 0.02
    out = mix((h.level(suck), 1), (h.level(throat), -9), (one, -1, at), (lip, 0, at), (two, -5, at + (0.10, 0.12)[v]),
              (ring_, -15, at + 0.03))
    return fit(reverb(out, rnd, 0.25, 0.12, 0.7), 0.58) * line(0.58, [(0.4, 1), (0.57, 0)])


# ------------------------------------------------------------------ all vehicles


def VehicleLand(v, rnd):
    """Tonnes of steel come down. Layers: a recorded bang and a recorded metal thud (lowered), a falling low body
    (110 to 46 Hz), hull resonances from 90 to 900 Hz with a hard first contact, ground crushed under it, 50 ms later the struts hitting their stops (clank and a push of
    oil), loose parts and stones settling, a little room."""
    bang = h.piece("rubberduck_bang/bang_%02d.ogg" % (9, 6, 7)[v], 0, 0.8, 0.4)
    thud = h.piece(("oga_metal_impact/thud2.wav", "oga_impact/qubodupImpact/qubodupImpactMetal.flac", "oga_metal_impact/thud3.wav")[v], 0, 0.4, 0.2)
    metal = h.piece("rubberduck_100a/metal_%02d.ogg" % (8, 4, 9)[v], 0, 0.6, 0.3)
    base = (92, 84, 99)[v]
    hull = [(base * r, 0.075 / r ** 0.55, a) for r, a in ((1, 1), (1.62, 0.9), (2.41, 0.9), (3.37, 0.7), (4.9, 0.55), (7.3, 0.35), (10.4, 0.2))]
    body = h.knock(0.7, rnd, hull, 8, 1800)
    low = h.drop(0.6, (112, 104, 120)[v], (47, 44, 50)[v], 0.045, 0.075)
    stop_ = mix((h.knock(0.3, rnd, [(f * (1, 1.12, 0.93)[v], d, a) for f, d, a in
                                    ((265, 0.04, 1), (540, 0.03, 0.8), (980, 0.02, 0.7), (1730, 0.012, 0.4), (2600, 0.008, 0.2))], 3, 5000), 0),
                (pitch(h.piece("rubberduck_break/bfh1_metal_hit_%02d.ogg" % (2, 4, 3)[v], 0, 0.35, 0.2), -3), -2))
    oil = h.air(0.35, rnd, [(200, -20), (700, 0), (1500, -3), (4000, -16), (10000, -34)]) * line(0.35, [(0, 0), (0.03, 1), (0.35, 0)], 0.6)
    loose = [h.piece("rubberduck_break/bfh1_rock_falling_%02d.ogg" % k, 0, 0.12, 0.08) for k in (2, 4, 8)] + \
            [h.piece("rubberduck_100a/metal_03.ogg", 0, 0.15, 0.1)]
    settle = h.scatter(0.6, loose, rnd, 0.6 * rnd.random(16) ** 1.5, (-16, 0), 3, False)
    late = (0.050, 0.062, 0.044)[v]
    crush_ = h.air(0.3, rnd, [(150, -16), (380, 0), (900, -1), (2000, -7), (5000, -20), (12000, -40)], 5, 25, 90) * decay(0.3, 0.035)
    first = h.knock(0.12, rnd, [(f, d, a) for f, d, a in ((330, 0.018, 1), (610, 0.013, 1), (1120, 0.009, 0.8), (2050, 0.005, 0.5))], 1.6, 7000)
    out = mix((low, -6), (first, 0), (drive(body, 2.2), -2), (bang, 0), (pitch(thud, -4), -3), (lowpass(metal, 5000), -5, 0.008),
              (h.level(crush_), -4), (stop_, -4, late), (h.level(oil), -10, late), (h.level(settle), -22, 0.12))
    out = reverb(shelf(out, 6000, -4), rnd, 0.7, 0.14, 0.4)
    return fit(out, 1.05) * line(1.05, [(0.55, 1), (1.04, 0)], 0.8)


def SuspensionThump(v, rnd):
    """A strut takes a bump: a soft low thump, the rubber bush (dull knock at 200 to 600 Hz), a recorded wooden knock
    dulled into it, then 70 ms of oil pressed through a valve. Short and quiet by nature, no metal ring."""
    tone_ = (104, 92, 116, 98)[v]
    thump = h.drop(0.2, tone_ * 1.7, tone_, 0.016, (0.026, 0.032, 0.022, 0.029)[v], 0.003)
    bush = h.knock(0.2, rnd, [(tone_ * r, d, a) for r, d, a in ((2.1, 0.022, 1), (3.4, 0.017, 1.0), (5.3, 0.011, 0.8), (8.6, 0.007, 0.5))], 5, 2000)
    wood = lowpass(h.piece("rubberduck_break/bfh1_wood_hit_%02d.ogg" % (1, 3, 1, 3)[v], 0, 0.2, 0.12), 1600)
    wood = pitch(wood, (-2, 0, 2, -4)[v])
    length = (0.10, 0.13, 0.08, 0.15)[v]
    oil = sweep(noise(length, rnd), "band", glide(length, (1500, 1200, 1700, 1000)[v], (650, 520, 800, 1300)[v]), 1.6)
    oil = oil * np.sin(np.pi * np.linspace(0, 1, len(oil)) ** 0.6) ** 1.2
    oil *= 1 + 0.5 * h.wander(length, rnd, 20, 90)
    return mix((thump, -2), (bush, -1), (wood, -2), (h.level(oil), -8, 0.018))


def VehicleBump(v, rnd):
    """Steel nose against rock: a dull recorded metal hit, bumper resonances between 150 and 1200 Hz that die quickly
    (rubber behind them), a low push, a short scrape and one loose part answering."""
    hit = h.piece(("rubberduck_100a/metal_07.ogg", "rubberduck_100a/metal_10.ogg")[v], 0, 0.35, 0.2)
    soft = h.piece(("kenney_scifi/Audio/impactMetal_000.ogg", "kenney_scifi/Audio/impactMetal_004.ogg")[v], 0, 0.3, 0.15)
    base = (158, 183)[v]
    nose = h.knock(0.35, rnd, [(base * r, 0.034 / r ** 0.5, a) for r, a in ((1, 0.8), (1.58, 1.0), (2.74, 1.0), (4.3, 0.8), (6.9, 0.5), (10.7, 0.25))], 3.5, 4000)
    push = h.drop(0.25, (135, 150)[v], (66, 74)[v], 0.02, 0.032)
    scrape = h.air(0.16, rnd, [(300, -20), (900, 0), (2200, -3), (5000, -14), (12000, -34)], 6, 30, 120) * line(0.16, [(0, 0.3), (0.03, 1), (0.16, 0)])
    loose = h.knock(0.1, rnd, [(640, 0.012, 1), (1130, 0.009, 0.7), (1890, 0.006, 0.4)], 2, 5000)
    return mix((push, -5), (nose, 0), (lowpass(hit, 5500), 0), (soft, -7), (h.level(scrape), -11, 0.015),
               (loose, -15, (0.085, 0.11)[v]), (loose, -21, (0.15, 0.19)[v]))


def VehicleStall(v, rnd):
    """The cutter bites and cannot turn: the motor is dragged from 118 down to 46 Hz, teeth catch and slip at a rate that
    falls from 30 to 9 a second (each slip a grind of stone and steel), then the clutch lets go with a dull clunk."""
    seconds = 0.86
    speed = line(seconds, [(0, 118), (0.12, 104), (0.60, 50), (0.68, 46)], 0.8)
    motor = h.tones(h.turns(seconds, speed, 0.02, rnd, 6, 30), {1: -5, 2: 0, 3: -2, 4: -3, 5: -5, 6: -6, 8: -9, 11: -12, 14: -16}, rnd, 0.25, 14.0)
    motor = np.tanh(h.level(motor, 0.5) * 2.2) * line(seconds, [(0, 0.8), (0.4, 1.0), (0.66, 0.8), (0.72, 0.0)])
    slip = h.turns(seconds, line(seconds, [(0, 30), (0.68, 9)]), 0.12, rnd, 4, 25)
    bite = (1 - slip % 1.0) ** 2.2
    stone = h.air(seconds, rnd, [(200, -18), (550, -2), (1300, 0), (2600, -4), (5000, -13), (11000, -30)], 5, 30, 140)
    steel = bandpass(noise(seconds, rnd), 830, 9) + 0.7 * bandpass(noise(seconds, rnd), 1370, 11) + 0.4 * bandpass(noise(seconds, rnd), 2210, 12)
    window = line(seconds, [(0, 0.7), (0.1, 1), (0.62, 0.9), (0.70, 0.0)])
    chips = [h.piece("rubberduck_break/bfh1_rock_falling_%02d.ogg" % k, 0, 0.1, 0.07) for k in (2, 4, 8)]
    crumbs = h.scatter(seconds, chips, rnd, rnd.uniform(0.02, 0.72, 16), (-14, 0), 3, False)
    clunk = mix((h.drop(0.2, 130, 62, 0.02, 0.025), 0), (h.knock(0.2, rnd, [(215, 0.022, 1), (390, 0.016, 0.8), (720, 0.01, 0.5)], 5, 2000), -2),
                (lowpass(h.piece("rubberduck_100a/metal_09.ogg", 0, 0.2, 0.12), 2600), -6))
    return fit(mix((h.level(motor), 1), (h.level(stone * (0.15 + 0.85 * bite)) * window, -1), (h.level(steel * bite) * window, -7),
                   (h.level(crumbs), -14), (clunk, -3, 0.665)), 0.9)


def _horn(rnd, seconds, notes):
    """Air horn of a field vehicle, two bells at once: a buzzing reed (many harmonics) in a bell that favours 500 to
    1800 Hz, a breath at the start, the pitch settling from slightly flat."""
    out = np.zeros(n_of(seconds))
    settle = 1 - 0.03 * np.exp(-times(seconds) / 0.018)
    for note in notes:
        phase = h.turns(seconds, note * settle, 0.0015, rnd, 5, 12)
        out += h.tones(phase, {k: -5.5 * np.log2(k) - (0 if k < 9 else 1.2 * (k - 8)) for k in range(1, 15)}, rnd, 0.04, 12)
    out = eq(np.tanh(h.level(out, 0.4) * 1.5), [(120, -12), (300, -2), (650, 2), (1200, 1), (2200, -5), (4500, -16), (9000, -32)])
    return h.level(out) * adsr(seconds, 0.016, 0.10, 0.82, min(0.09, seconds * 0.4), 1.4)


def VehicleFull(v, rnd):
    """Hold full: a soft two-tone horn, short D4 F#4 then longer F#4 A4 (it rises: good news, drive home), valve air at
    each start, a trace of open air behind it."""
    first, second = _horn(rnd, 0.21, (293.7, 370.0)), _horn(rnd, 0.40, (370.0, 440.0))
    valve = bandpass(noise(0.05, rnd), 1900, 1.0) * decay(0.05, 0.010)
    out = mix((first, 0), (second, 0.5, 0.25), (valve, -16), (valve[::-1], -22, 0.19), (valve, -16, 0.25))
    out = reverb(out, rnd, 0.5, 0.14, 0.45, 0.02)
    return fit(out, 0.9) * line(0.9, [(0.62, 1), (0.89, 0)])


def VehicleUnloadLoop(v, rnd):
    """Ore sliding out of a steel hold. Layers: a dense bed cut from a recorded cave-in, single stones (recorded, 16 a
    second), their knocks on the chute (steel resonances), the rumble of the mass, dust. The flow surges gently."""
    seconds = 3.5
    slide = source("oga_cave_in/cave_in_-_starninjas.ogg")
    beds = []
    for _ in range(40):
        size = int(rnd.uniform(0.16, 0.34) * SR)
        start = int(rnd.uniform(0.25, 2.6) * SR)
        beds.append(slide[start:start + size] * np.hanning(size))
    flow = h.swell(seconds, rnd, 2.0, 0.3, 3.0)
    bed = h.scatter(seconds, beds, rnd, h.often(seconds, rnd, 48), (-6, 0), 4) * flow
    stones = [h.piece("rubberduck_break/bfh1_rock_falling_%02d.ogg" % k, 0, 0.14, 0.1) for k in (1, 2, 4, 5, 8)]
    stones += [h.piece("rubberduck_100b/sfx100v2_stones_%02d.ogg" % k, 0, 0.14, 0.1) for k in (1, 2, 3)]
    single = h.scatter(seconds, stones, rnd, h.often(seconds, rnd, 16), (-13, 0), 5)
    chute = [h.knock(0.3, rnd, [(f * r, 0.030 / r ** 0.7, a) for r, a in ((1, 1), (1.53, 0.8), (2.32, 0.7), (3.6, 0.4), (5.2, 0.2))], 3, 3500)
             for f in (232, 291, 347, 422)]
    knocks = h.scatter(seconds, chute, rnd, h.often(seconds, rnd, 13), (-16, 0), 2)
    mass = h.air(seconds, rnd, [(45, -16), (90, 0), (190, -2), (420, -14), (1000, -36)], 4, 3, 14)
    dust = h.air(seconds, rnd, [(900, -30), (2600, -4), (5000, 0), (9000, -7), (16000, -24)], 3, 2, 14) * flow
    return mix((h.level(bed), 0), (h.level(single), -7), (h.level(knocks), -8), (h.level(mass), -9), (h.level(dust), -16))


def PlantsCrushed(v, rnd):
    """Brush under a skid: three to five recorded twigs breaking in quick order, each led by a burst of tiny synthetic
    cracks (fibres giving way) and a sharp snap, a thicker recorded branch lower down, recorded leaves pressed flat, the
    soft push of the vehicle's weight, stems rustling after it."""
    leaves = mix((h.piece("tinyworlds_steps/leaves%02d.ogg" % (1, 2, 2)[v], 0, 0.42, 0.2), 0),
                 (pitch(h.piece("tinyworlds_steps/leaves%02d.ogg" % (2, 1, 2)[v], 0.03, 0.4, 0.2), (-4, -3, -6)[v]), -3, 0.05))
    twigs = [h.piece("rubberduck_break/bfh1_wood_breaking_%02d.ogg" % k, 0, 0.16, 0.1, -18) for k in ((2, 4), (3, 1), (4, 3))[v]]
    branch = pitch(h.piece("rubberduck_break/bfh1_wood_breaking_%02d.ogg" % (3, 4, 2)[v], 0, 0.2, 0.12, -18), (-9, -7, -10)[v])
    at = ((0.0, 0.055, 0.13, 0.21), (0.0, 0.09, 0.125, 0.19, 0.27), (0.0, 0.04, 0.17))[v]
    cracks = np.zeros(1)
    for k, start in enumerate(at):
        f = rnd.uniform(850, 1900)
        snap_ = h.knock(0.06, rnd, [(f, 0.006, 1), (f * 1.7, 0.004, 0.9), (f * 2.9, 0.003, 0.7), (f * 4.3, 0.002, 0.4)], 0.6, 12000)
        fibres = [h.knock(0.012, rnd, [(f * r, 0.0012, 1)], 0.4, 14000) for r in (1.6, 2.3, 3.4)]
        tear = h.scatter(0.035, fibres, rnd, rnd.uniform(0, 0.03, 9), (-12, 0), 4, False)
        cracks = mix(cracks, (highpass(twigs[k % 2], 180), -1 - 1.5 * k, start), (snap_, 0 - 1.5 * k, start), (tear, -8 - 1.5 * k, start + 0.004))
    push = lowpass(noise(0.2, rnd), 260) * line(0.2, [(0, 0.2), (0.03, 1), (0.2, 0)])
    rustle = h.air(0.45, rnd, [(500, -24), (1800, -4), (4000, 0), (8000, -8), (15000, -26)], 7, 12, 60) * line(0.45, [(0, 0.3), (0.08, 1), (0.45, 0)])
    out = mix((cracks, 0), (branch, -4, at[1]), (highpass(leaves, 160), -6), (h.level(push), -14), (h.level(rustle), -18))
    return fit(shelf(out, 6500, -4), 0.56) * line(0.56, [(0.32, 1), (0.55, 0)])
