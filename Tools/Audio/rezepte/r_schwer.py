"""Planet Harvest · sound recipes: the four heavy vehicles, their digging tools, and the workshop's assembly hall.

Size is told by slow rates, low fundamentals with rich middle harmonics, mechanical detail and long resonances, not by
loudness. Idle and Run of a vehicle are built as one family:

    borer      Idle 18 ignitions/s (12 cylinders, 180 rpm), Run 27/s: at the lowest Run pitch (0.67) the two meet
    excavator  Idle transformer hum 110 Hz, Run traction drive 82.5 Hz (a fourth below), 2.5 track links/s
    crawler    Idle and Run on the same crystals (D3, A3, D4), Run with 4 leg moves/s
    Leviathan  Idle and Swim on the same throat (27.5 beats/s) and the same turbine (73.4 Hz)

Loops are seamless by construction (see h_schwer.py).
"""
from au_core import *
from rezepte.h_schwer import *


# ================================================================== giant tunnel borer


def _drill_engine(seconds, rate, rnd, load, uneven):
    """The borer's power plant at a steady speed: diesel, the generator it drives (4th harmonic of the ignitions), the
    turbocharger, the radiator fan. Everything scales with the ignition rate, so Idle and Run are one engine."""
    at, hard = firing_order(seconds, rate, 12, rnd, uneven)
    engine = diesel(seconds, at, hard, rnd, load)
    t = times(seconds)
    pulse = 1 + 0.22 * np.sin(2 * np.pi * rate * t + 0.4) + 0.1 * np.sin(2 * np.pi * rate / 6 * t)
    generator = tone(flat(seconds, rate * 4), [0.5, 1.0, 0.65, 0.8, 0.35, 0.45, 0.2, 0.22, 0.1, 0.12], rnd) * pulse
    turbo = whistle(whole(flat(seconds, rate * 62) * (1 + 0.006 * drift(seconds, rnd, 5))), rnd)
    fan = hiss(seconds, rnd, [(60, -8), (180, 0), (500, -4), (1500, -12), (5000, -26)])
    fan *= 1 + 0.35 * np.sin(2 * np.pi * snap(rate / 2, seconds) * t) ** 3
    rumble = hiss(seconds, rnd, [(30, -4), (55, 0), (120, -6), (300, -24)])
    return engine, generator, turbo, fan, rumble


def _drill_idle(rnd):
    engine, generator, turbo, fan, rumble = _drill_engine(4.0, 18.0, rnd, 0.12, 0.42)
    return mix((la(engine, -16), 0), (la(generator, -29), 0), (la(turbo, -38), 0), (la(fan, -32), 0), (lr(rumble, -31), 0))


def DrillIdle(v, rnd):
    """A twelve-cylinder diesel the size of a house ticking over at 180 rpm: 18 separate ignitions a second with the lope
    of uneven cylinders (1.5 a second), stack resonance, knock and valve gear; under it the generator's hum on 72 Hz, a
    faint turbo, the radiator fan."""
    return finish_loop(_drill_idle(rnd), rnd, 0.12, 0.9, 0.3, 1.5)


def DrillRun(v, rnd):
    """The same engine under load at 27 ignitions a second, brighter, the turbo up; two crawler tracks laying down four
    links a second, steel plate on stone."""
    engine, generator, turbo, fan, rumble = _drill_engine(4.0, 27.0, rnd, 0.65, 0.2)
    track = crawler_track(4.0, 16, rnd, -6, 56)
    out = mix((la(engine, -17), 0), (la(generator, -29), 0), (la(turbo, -35), 0), (la(fan, -35), 0), (lr(rumble, -31), 0),
              (la(track, -13), 0))
    return finish_loop(out, rnd, 0.09, 0.8, 0.35, 1.3)


def DrillAuger(v, rnd):
    """A screw eight metres wide turning once in two seconds: rock milled between the flights (granular bed of cave-in and
    breaking rock, lowered), the judder of the cutters catching and letting go about 17 times a second in the screw's steel,
    three surges a turn, single boulders cracking, the planetary gear's growl at 156 Hz."""
    seconds = 4.0
    t = times(seconds)
    turn = np.clip(0.5 + 0.5 * np.sin(2 * np.pi * 1.5 * t + 0.6 * np.sin(2 * np.pi * 0.5 * t)), 0, 1) ** 1.3
    turn = np.clip(0.12 + 0.88 * turn * (1 + 0.25 * drift(seconds, rnd, 5)), 0, 1)
    stone = rocks()
    mill = gravel(stone, seconds, rnd, 0.13, 60, -13, -4, flow=turn, uneven=0.9, bite=0.06)
    grit = gravel(stone, seconds, rnd, 0.05, 80, -4, 2, flow=turn, uneven=0.9, bite=0.05)
    judder = groan(17.0 * (1 + 0.16 * drift(seconds, rnd, 4)), rnd,
                   [(104, 5, 0.7), (158, 6, 1.0), (241, 6, 1.1), (367, 7, 1.1), (560, 7, 0.9), (850, 7, 0.6), (1290, 6, 0.35), (1900, 6, 0.16)],
                   rough=0.6) * turn
    roar = hiss(seconds, rnd, [(50, -10), (110, -3), (260, 0), (700, -3), (1800, -13), (5000, -32)]) * turn
    boulders = np.zeros(len(t))
    for k in range(10):
        crack = at_once(pitch(stone[3 + rnd.integers(len(stone) - 3)], rnd.uniform(-11, -5)))
        at, hard = (k + rnd.uniform(-0.35, 0.35)) * seconds / 10, rnd.uniform(0.3, 1.0)
        put(boulders, la(fade(cut(crack, 0, 0.7), 0.0005, 0.3), -14), at, hard)
        put(boulders, lr(thud(rnd, rnd.uniform(52, 74), 0.4, 1.7, 0.05), -20), at, hard)
    gear = tone(flat(seconds, 156.0), [0.6, 1.0, 0.7, 0.35, 0.25, 0.12], rnd) * (0.6 + 0.4 * turn)
    out = mix((la(mill, -16), 0), (la(grit, -23), 0), (la(judder, -17), 0), (la(roar, -25), 0), (boulders, 0),
              (la(gear, -30), 0), (lr(cyc(roar, lambda y: lowpass(y, 90)), -28), 0))
    return finish_loop(out, rnd, 0.16, 1.2, 0.35, 1.6)


def DrillStart(v, rnd):
    """Solenoid slams, the starter drags twelve big pistons over their compressions (the whine sags at each), the first
    cylinders catch, the engine races and shakes, then falls into the idle (18 a second)."""
    seconds = 2.35
    t = times(seconds)
    out = np.zeros(len(t))
    put(out, la(clunk(rnd, 0.7, 0.5), -16), 0.0, loop=False)
    put(out, la(clack(rnd, 1000, 0.25), -21), 0.0, loop=False)
    spin = line(seconds, [(0.0, 0.0), (0.12, 0.55), (0.75, 1.0), (0.95, 1.05), (1.05, 0.0)])
    squeeze = np.cumsum(5.0 + 4.0 * np.clip(t / 0.8, 0, 1)) / SR
    drag = 1 - 0.2 * np.clip(np.sin(2 * np.pi * squeeze), 0, 1) ** 2
    starter = tone(230 * (0.35 + 0.65 * spin) * drag, [0.7, 1.0, 0.8, 0.5, 0.4, 0.2, 0.14, 0.08], rnd)
    starter = drive(starter, 1.4) * np.clip(spin, 0, 1) ** 0.5 * (0.35 + 0.65 * np.clip(np.sin(2 * np.pi * squeeze), 0, 1))
    puffing = hiss(seconds, rnd, [(80, 0), (300, -2), (900, -10), (3000, -26)])[:len(t)] * np.clip(np.sin(2 * np.pi * squeeze), 0, 1) ** 2
    puffing *= np.clip(spin, 0, 1)
    rate = line(seconds, [(0.0, 0.01), (0.55, 0.01), (0.6, 9), (0.85, 14), (1.05, 31), (1.25, 30), (1.65, 19), (1.85, 18), (3, 18)])
    at, hard = firing_curve(rate, 12, rnd, 0.42)
    hard = hard * np.interp(at, [0.55, 0.7, 1.0, 1.15, 1.7], [0.5, 0.8, 1.25, 1.3, 1.0])
    engine = diesel(seconds, at, hard, rnd, 0.4, loop=False)
    generator = tone(rate * 4 + 0.1, [0.5, 1.0, 0.65, 0.8, 0.35, 0.45, 0.2, 0.22], rnd) * line(seconds, [(0.9, 0), (1.2, 1.3), (1.8, 1)])
    turbo = whistle(line(seconds, [(0.0, 200), (0.9, 300), (1.35, 1500), (1.8, 1116)]), rnd) * line(seconds, [(0.9, 0), (1.35, 1.6), (1.9, 1)])
    shake = np.zeros(len(t))
    for when, level in ((0.98, 1.0), (1.09, 0.8), (1.21, 0.6), (1.34, 0.4), (1.48, 0.25)):
        put(shake, thud(rnd, 52, 0.4, 1.5, 0.05) + 0.5 * fit(struck(STEEL, rnd, 0.4, 0.006), 0.4), when, level, loop=False)
    out = mix(out, (la(starter, -21), 0), (la(puffing, -21), 0), (la(engine, -14), 0), (la(generator, -28), 0), (la(turbo, -38), 0),
              (lr(shake, -26), 0))
    return finish_shot(fit(out, seconds), rnd, 0.14, 0.9, 0.3, 1.6, end=seconds, out=0.55)


def DrillStop(v, rnd):
    """From the idle: the fuel is cut, the ignitions come slower and weaker, the last two rock the whole machine on its
    mounts, the turbo coasts down, a tank breathes out, hot steel ticks as it cools."""
    seconds = 2.35
    rate = line(seconds, [(0.0, 18), (0.18, 18), (0.6, 12), (1.0, 6), (1.2, 3.2), (1.3, 0.01)])
    at, hard = firing_curve(rate, 12, rnd, 0.42)
    at, hard = np.concatenate([[0.002], at]), np.concatenate([[0.9], hard])
    hard = hard * np.interp(at, [0.0, 0.2, 1.0, 1.3], [1.0, 0.95, 0.6, 0.5])
    engine = diesel(seconds, at, hard, rnd, 0.12, loop=False)
    fall = line(seconds, [(0.0, 1.0), (0.18, 1.0), (1.35, 0.12)], 0.8)
    generator = tone(72 * fall, [0.5, 1.0, 0.65, 0.8, 0.35, 0.45, 0.2, 0.22], rnd) * line(seconds, [(0.0, 1), (0.18, 1), (1.2, 0)])
    turbo = whistle(1116 * fall ** 0.6, rnd) * line(seconds, [(0, 1), (0.3, 1), (1.5, 0)])
    rock = np.zeros(n_of(seconds))
    for when, level in ((1.02, 0.6), (1.24, 1.0), (1.42, 0.45)):
        put(rock, thud(rnd, 48, 0.5, 1.6, 0.07) + 0.35 * struck(STEEL, rnd, 0.5, 0.008), when, level, loop=False)
    vent = hiss(0.7, rnd, [(300, -20), (1200, -4), (3000, 0), (7000, -8), (14000, -26)]) * adsr(0.7, 0.03, 0.6, 0.0, 0.05, 2.0)
    ticks = np.zeros(n_of(seconds))
    for when, hertz, level in ((1.5, 2100, 0.7), (1.68, 1650, 1.0), (1.79, 2380, 0.5), (1.97, 1840, 0.7), (2.12, 1420, 0.45)):
        put(ticks, struck([(hertz, 0.018, 1), (hertz * 1.71, 0.01, 0.5), (hertz * 0.46, 0.02, 0.5)], rnd, 0.16, 0.001), when, level, loop=False)
    out = mix((la(engine, -15), 0), (la(generator, -28), 0), (la(turbo, -39), 0), (lr(rock, -26), 0), (la(vent, -26), 0, 1.3), (la(ticks, -25), 0))
    return finish_shot(fit(out, seconds), rnd, 0.16, 1.0, 0.35, 1.5, end=seconds, out=0.3)


# ================================================================== bucket-wheel excavator


HUM = [0.55, 0.8, 0.7, 0.85, 0.5, 0.6, 0.34, 0.4, 0.2, 0.24, 0.13, 0.16, 0.08, 0.1]


def _hum(seconds, rnd, level, hertz=110.0, loop=True):
    """Transformer: the core's hum (twice the mains frequency and its harmonics), sheets of iron buzzing against each
    other on each crest. `level` = curve or number."""
    f = flat(seconds, hertz) if np.isscalar(hertz) else hertz
    core = tone(f, HUM, rnd)
    crest = np.clip(tone(f, [1.0, 0.3]), 0, None) ** 6
    sheets = hiss(seconds, rnd, [(300, -20), (900, -2), (1800, 0), (4000, -10), (9000, -30)])[:len(f)] * crest
    return (core * 0.5 + sheets * 1.8) * level


def _wheel_idle(seconds, rnd):
    t = times(seconds)
    beat = 1 + 0.12 * np.sin(2 * np.pi * 0.75 * t) + 0.06 * np.sin(2 * np.pi * 2.0 * t + 1)
    hum = _hum(seconds, rnd, beat)
    set_ = tone(flat(seconds, 27.5), [0.5, 0.8, 1.0, 0.3, 0.75, 0.5, 0.3, 0.2, 0.3, 0.16, 0.12, 0.1], rnd)
    blades = 1 + 0.4 * np.sin(2 * np.pi * 13.75 * t) + 0.2 * np.sin(2 * np.pi * 27.5 * t)
    fan = hiss(seconds, rnd, [(80, -14), (240, -2), (700, 0), (2000, -7), (6000, -20)]) * blades
    inverter = tone(flat(seconds, 880.0), [1.0, 0.25, 0.3], rnd) * (1 + 0.3 * drift(seconds, rnd, 6))
    return hum, set_, fan, inverter


def _wheel_mix(parts):
    hum, set_, fan, inverter = parts
    return mix((la(hum, -17), 0), (la(set_, -27), 0), (la(fan, -24), 0), (la(inverter, -34), 0))


def WheelIdle(v, rnd):
    """A power station on crawlers, standing: transformer hum on 110 Hz with buzzing core sheets, the converter set
    turning at 27.5 Hz below it, fans pushing air through the machine house, a breath of inverter tone."""
    return finish_loop(_wheel_mix(_wheel_idle(4.0, rnd)), rnd, 0.12, 0.9, 0.35, 1.4)


def WheelRun(v, rnd):
    """Crawling: traction motors on 82.5 Hz with their gears' whine, and the tracks of a machine weighing thousands of
    tons: 2.5 links a second, each a long low clank with stone crushed under it, pins creaking as they bend."""
    seconds = 4.0
    t = times(seconds)
    track = crawler_track(seconds, 10, rnd, -8, 50, ground=0.6)
    labour = 1 + 0.18 * np.sin(2 * np.pi * 2.5 * t + 0.6) + 0.08 * drift(seconds, rnd, 6)
    motor = tone(flat(seconds, 82.5), [0.7, 1.0, 0.7, 0.8, 0.4, 0.45, 0.2, 0.2, 0.1, 0.1], rnd) * labour
    gears = tone(whole(flat(seconds, 412.5) * (1 + 0.004 * np.sin(2 * np.pi * 2.5 * t))), [1.0, 0.45, 0.25, 0.1], rnd) * labour
    teeth = hiss(seconds, rnd, [(200, -12), (500, 0), (1400, -3), (4000, -18)]) * (0.4 + np.clip(np.sin(2 * np.pi * 41.25 * t), 0, 1) ** 2) * labour
    creak = np.zeros(len(t))
    for k in range(5):
        length = rnd.uniform(0.25, 0.5)
        rate = glide(length, rnd.uniform(70, 110), rnd.uniform(45, 65))
        pin = groan(rate, rnd, [(310, 9, 1), (540, 10, 1), (870, 11, 0.7), (1350, 10, 0.35)], loop=False)
        put(creak, pin * np.sin(np.linspace(0, np.pi, len(pin))) ** 1.5, (2 * k + rnd.uniform(0.2, 0.8)) * 0.4, rnd.uniform(0.5, 1.0))
    out = mix((la(track, -14), 0), (la(motor, -24), 0), (la(gears, -34), 0), (la(teeth, -30), 0), (la(creak, -24), 0))
    return finish_loop(out, rnd, 0.12, 1.1, 0.35)


def WheelDig(v, rnd):
    """Six buckets in 4.8 s (1.25 a second). Each one: the lip strikes, scrapes up through the rock with a rising,
    stuttering rasp, then drops its load on the belt. Below run the belt on its rollers and the wheel's drive."""
    seconds, buckets = 4.8, 6
    t = times(seconds)
    step = seconds / buckets
    stone = rocks()
    strike, scrape, load, low = (np.zeros(len(t)) for _ in range(4))
    for k in range(buckets):
        at = k * step + rnd.uniform(-0.03, 0.03)
        hard = rnd.uniform(0.75, 1.0)
        crack = at_once(pitch(stone[3 + rnd.integers(len(stone) - 3)], rnd.uniform(-9, -5)))
        put(strike, fade(cut(crack, 0, 0.5), 0.0005, 0.25), at, hard)
        put(strike, fit(clunk(rnd, 1.15, 0.8), 0.8), at, 0.8 * hard)
        put(low, thud(rnd, 54, 0.6, 1.6, 0.07), at, hard)
        # the scrape: chatter of the teeth on rock, faster and brighter as the bucket rises, over crushed stone
        length = 0.46
        swell = line(length, [(0, 0.1), (0.12, 0.55), (0.34, 1.0), (length, 0.0)])
        chatter = groan(glide(length, 24, 52) * (1 + 0.1 * drift(length, rnd, 5, False)), rnd,
                        [(180, 5, 0.7), (330, 6, 1.0), (560, 7, 1.0), (930, 7, 0.8), (1500, 7, 0.5), (2300, 6, 0.25)], False, 0.8)
        rasp = hiss(length, rnd, [(200, -12), (700, 0), (1800, -2), (4500, -12), (9000, -28)])
        rasp = sweep(rasp, "band", glide(length, 480, 1500), 0.8, 12) * (0.5 + np.abs(drift(length, rnd, 20, False)))
        put(scrape, (la(chatter, -16) + la(rasp, -18)) * swell, at + 0.05, hard)
        put(scrape, la(gravel(stone, length, rnd, 0.09, 80, -9, -1, loop=False), -17) * swell, at + 0.05, hard)
        # the load falls on the belt of the boom
        fall = gravel(stone, 0.36, rnd, 0.06, 90, -6, 1, flow=np.linspace(1, 0.05, 40) ** 1.5, loop=False, uneven=0.9, bite=0.05)
        put(load, fall, at + 0.47, rnd.uniform(0.7, 1.0))
        put(low, thud(rnd, 70, 0.4, 1.4, 0.05), at + 0.5, 0.35)
    rollers = 1 + 0.35 * np.sin(2 * np.pi * 8.75 * t) + 0.25 * np.sin(2 * np.pi * 12.5 * t + 1)
    belt = hiss(seconds, rnd, [(50, -4), (120, 0), (350, -3), (900, -9), (2500, -22), (7000, -38)]) * rollers
    motor = tone(flat(seconds, 82.5), [0.8, 1.0, 0.7, 0.7, 0.35, 0.35, 0.15, 0.15], rnd) * (1 + 0.15 * np.sin(2 * np.pi * 1.25 * t + 2))
    out = mix((la(strike, -14), 0), (la(scrape, -13), 0), (la(load, -21), 0), (lr(low, -27), 0), (la(belt, -29), 0), (la(motor, -31), 0))
    return finish_loop(out, rnd, 0.13, 1.2, 0.35)


def WheelSlew(v, rnd):
    """The boom swings round: a slow pinion walking round the slewing ring (6 teeth a second, each a dull knock), its
    motor at 110 Hz, and the steel of the boom groaning as its load shifts, two long groans in the loop."""
    seconds = 4.0
    t = times(seconds)
    teeth = np.zeros(len(t))
    for k in range(24):
        knock = struck([(118, 0.05, 1.0), (207, 0.045, 1.0), (346, 0.035, 0.8), (590, 0.02, 0.5), (980, 0.012, 0.3), (1650, 0.008, 0.15)],
                       rnd, 0.35, 0.007, 0.05, (100, 2600))
        put(teeth, knock, k * seconds / 24 + rnd.uniform(-0.006, 0.006), rnd.uniform(0.6, 1.0))
    motor = tone(flat(seconds, 110.0), [0.5, 1.0, 0.8, 0.6, 0.45, 0.3, 0.2, 0.15, 0.1], rnd) * (1 + 0.2 * np.sin(2 * np.pi * 6 * t))
    mesh = tone(flat(seconds, 660.0), [1.0, 0.4, 0.15], rnd) * (1 + 0.3 * np.sin(2 * np.pi * 6 * t + 1))
    steel = np.zeros(len(t))
    for at, length, low, high, size, level in ((0.25, 1.75, 74, 124, 1.0, 1.0), (2.25, 1.5, 131, 78, 0.86, 0.85)):
        bend = glide(length, low, high) * (1 + 0.08 * drift(length, rnd, 7, False))
        voice = groan(bend, rnd, [(h / size, q * 1.4, a) for h, q, a in BEAM], False, 0.45)
        put(steel, voice * np.sin(np.linspace(0, np.pi, len(voice))) ** 1.3, at, level)
    grind = hiss(seconds, rnd, [(60, -4), (150, 0), (500, -4), (1500, -14), (5000, -32)]) * (1 + 0.4 * np.sin(2 * np.pi * 6 * t + 2))
    out = mix((la(teeth, -19), 0), (la(motor, -29), 0), (la(mesh, -36), 0), (la(steel, -14), 0), (la(grind, -29), 0))
    return finish_loop(out, rnd, 0.2, 1.6, 0.4)


def WheelStart(v, rnd):
    """Two circuit breakers slam in, the transformer takes the inrush with a growl, converters and fans wind up to the
    idle's pitches (27.5, 110, 880 Hz)."""
    seconds = 2.35
    t = times(seconds)
    slam = np.zeros(len(t))
    for when, size, level in ((0.0, 0.62, 1.0), (0.42, 0.8, 0.9)):
        put(slam, la(clunk(rnd, size, 0.6), -14), when, level, loop=False)
        put(slam, la(clack(rnd, 1500, 0.2), -24), when, level, loop=False)
        spark = clicks(0.09, rnd, 900, 1.5) * decay(0.09, 0.015)
        put(slam, la(bandpass(spark, 3200, 1.0), -28), when + 0.004, level, loop=False)
    inrush = line(seconds, [(0.0, 0.0), (0.012, 2.0), (0.4, 0.75), (0.42, 0.75), (0.432, 2.3), (1.0, 1.05), (3.0, 1.0)])
    hum = drive(_hum(seconds, rnd, inrush, loop=False), 1.2)
    up = line(seconds, [(0.0, 0.06), (0.42, 0.12), (1.75, 1.0)], 0.75)
    set_ = tone(27.5 * up, [0.5, 0.8, 1.0, 0.3, 0.75, 0.5, 0.3, 0.2, 0.3, 0.16, 0.12, 0.1], rnd) * np.clip(up * 1.1, 0, 1)
    rise = tone(220 * up ** 0.9, [0.3, 1.0, 0.5, 0.35, 0.15, 0.1], rnd) * line(seconds, [(0.1, 0), (0.6, 1.0), (1.4, 0.9), (1.9, 0.12)])
    inverter = tone(880 * up ** 0.8, [1.0, 0.25, 0.2], rnd) * line(seconds, [(0.42, 0), (0.9, 1.6), (1.8, 0.5)])
    fan = hiss(seconds, rnd, [(80, -10), (240, 0), (700, -3), (2000, -11), (6000, -24)])
    fan = sweep(fan, "low", 200 + 5000 * up, 0.7, 12) * np.clip(up, 0, 1) ** 1.3 * (1 + 0.4 * np.sin(2 * np.pi * np.cumsum(13.75 * up) / SR))
    out = mix((slam, 3), (la(hum, -17), 0), (la(set_, -28), 0), (la(rise, -21), 0), (la(inverter, -29), 0), (la(fan, -23), 0))
    return finish_shot(fit(out, seconds), rnd, 0.14, 1.1, 0.4, 1.2, end=seconds, out=0.55)


def WheelStop(v, rnd):
    """From the idle: the breaker drops out, the hum is gone at once, converters and fans run down for a long time, a
    brake falls in at the end."""
    seconds = 2.35
    t = times(seconds)
    down = line(seconds, [(0.0, 1.0), (0.14, 1.0), (1.9, 0.1)], 0.7)
    hum = _hum(seconds, rnd, line(seconds, [(0.0, 1.0), (0.14, 1.0), (0.17, 0.25), (0.5, 0.0)]), loop=False)
    set_ = tone(27.5 * down, [0.5, 0.8, 1.0, 0.3, 0.75, 0.5, 0.3, 0.2, 0.3, 0.16, 0.12, 0.1], rnd) * down ** 0.7
    fall = tone(220 * down, [0.3, 1.0, 0.5, 0.35, 0.15, 0.1], rnd) * line(seconds, [(0.1, 0.1), (0.3, 1.0), (1.2, 0.7), (1.9, 0.0)])
    inverter = tone(880 * down, [1.0, 0.25, 0.2], rnd) * line(seconds, [(0.0, 0.6), (0.14, 1.0), (1.3, 0.0)])
    fan = hiss(seconds, rnd, [(80, -10), (240, 0), (700, -3), (2000, -11), (6000, -24)])
    fan = sweep(fan, "low", 150 + 5000 * down, 0.7, 12) * down * (1 + 0.4 * np.sin(2 * np.pi * np.cumsum(13.75 * down) / SR))
    parts = np.zeros(len(t))
    put(parts, la(clunk(rnd, 0.7, 0.6), -15), 0.13, loop=False)
    put(parts, la(clack(rnd, 1300, 0.2), -23), 0.13, loop=False)
    put(parts, la(clunk(rnd, 1.1, 0.6), -26), 1.62, loop=False)
    out = mix((parts, 3), (la(hum, -17), 0), (la(set_, -29), 0), (la(fall, -21), 0), (la(inverter, -30), 0), (la(fan, -23), 0))
    return finish_shot(fit(out, seconds), rnd, 0.14, 1.1, 0.4, 1.2, end=seconds, out=0.45)


# ================================================================== crystal crawler (alien)


D3, A3, D4, FS4, A4, D5 = 146.83, 220.0, 293.66, 369.99, 440.0, 587.33


def _crystals(seconds, rnd, strain=0.0):
    """The crawler's body: four grown crystals (D3, A3, D4, faintly A4) kept singing, and a slow deep pulse in the rock under it."""
    body = bowed(D3, seconds, rnd, (0.45, 0.8, 0.6, 0.4, 0.2), 0.3, 2)
    fifth = bowed(A3, seconds, rnd, (0.5, 0.6, 0.4, 0.22, 0.1), 0.5, 3)
    top = bowed(D4, seconds, rnd, (0.6, 0.45, 0.28, 0.14, 0.05), 0.6, 2)
    top = top + 0.5 * bowed(A4, seconds, rnd, (0.35, 0.5, 0.4, 0.2, 0.06), 0.7, 3)
    f = flat(seconds, snap(D3 / 2, seconds))
    deep = fm(f, 2.0, 1.1 + 0.4 * drift(seconds, rnd, 3) + strain, seconds) + 0.5 * osc(snap(D3 * 0.75, seconds), seconds)
    return body, fifth, top, deep


def _ticking(seconds, rnd, count, level=1.0):
    """Small crystals settling: glassy ticks, close together or far apart, never in a beat."""
    out = np.zeros(n_of(seconds))
    for _ in range(count):
        hertz = rnd.choice([1175, 1480, 1760, 2349, 2960]) * rnd.uniform(0.985, 1.015)
        put(out, crystal(hertz, 0.3, rnd, 0.035, (1.0, 0.45, 0.12, 0.0, 0.0), 0.0008, 5), rnd.uniform(0, seconds), level * rnd.uniform(0.2, 1.0) ** 1.5)
    return out


def CrawlerIdle(v, rnd):
    """Standing: crystals humming on D3, A3 and D4, each mode a slightly detuned pair that breathes, a deep pulse on D2
    beneath, small glassy ticks as the body settles."""
    seconds = 4.0
    body, fifth, top, deep = _crystals(seconds, rnd)
    ticks = _ticking(seconds, rnd, 15)
    out = mix((la(body, -18), 0), (la(fifth, -20), 0), (la(top, -22), 0), (la(deep, -32), 0), (la(ticks, -19), 0))
    return finish_loop(out, rnd, 0.26, 1.8, 0.75, 1.1)


def CrawlerRun(v, rnd):
    """Walking: the same crystals under strain (a rough shiver of 18 Hz, brighter), and six legs moving in turn, four
    moves a second: each a glassy glide up into the lift and down into the reach, with a hiss of dust off the claw."""
    seconds, moves = 3.0, 12
    t = times(seconds)
    body, fifth, top, deep = _crystals(seconds, rnd, 0.8)
    shiver = 1 + 0.4 * np.sin(2 * np.pi * 18 * t) * (0.6 + 0.4 * drift(seconds, rnd, 4))
    legs = np.zeros(len(t))
    for k in range(moves):
        length = rnd.uniform(0.26, 0.34)
        low = [220, 247, 294, 247, 220, 330][k % 6] * rnd.uniform(0.98, 1.02)
        bend = low * (1 + 0.55 * np.sin(np.linspace(0, np.pi, n_of(length))) ** 1.4)
        move = fm(bend, 2.32, 1.5 * np.sin(np.linspace(0, np.pi, len(bend))) + 0.3, length)
        move = move + 0.4 * np.sin(2 * np.pi * np.cumsum(bend * 4.25) / SR)
        dust = sweep(noise(length, rnd), "band", bend * 4.5, 2.5, 10) * 2.0
        shape = np.sin(np.linspace(0, np.pi, len(bend))) ** 1.2
        at = k * seconds / moves + rnd.uniform(-0.02, 0.02)
        put(legs, (move * 0.5 + dust * 0.55) * shape, at, rnd.uniform(0.7, 1.0))
        put(legs, crystal(low * 5.3, 0.2, rnd, 0.025, (1, 0.4, 0.1, 0, 0)), at + length * 0.92, 0.3)
    out = mix((la(body * shiver, -19), 0), (la(fifth * shiver, -21), 0), (la(top * shiver, -22), 0), (la(deep, -29), 0), (la(legs, -15), 0))
    return finish_loop(out, rnd, 0.18, 1.3, 0.7, 1.2)


def CrawlerStep(v, rnd):
    """One claw set down: the crystal tip clicks on stone (recorded glass, lowered, and a ringing mode), the weight of the
    body follows, grit cracks under it."""
    names = (MORE % "glass_01", BREAK % "glass_hit_01", MORE % "glass_04", THINGS % "glass_02")
    tip = at_once(pitch(take(names[v]), (-7, -11, -9, -6)[v]))
    tip = lowpass(fade(cut(tip, 0, 0.16), 0, 0.12), 7000)
    ring_ = crystal((587, 659, 740, 554)[v] * rnd.uniform(0.99, 1.01), 0.4, rnd, 0.045, (0.9, 1.0, 0.5, 0.2, 0.05), 0.001, 4)
    weight = thud(rnd, (88, 98, 82, 93)[v], 0.35, 1.8, 0.035, 0.5)
    knock = struck([(236, 0.02, 1), (411, 0.016, 0.8), (690, 0.01, 0.5)], rnd, 0.2, 0.004, 0.06, (100, 2500))
    grit = gravel(rocks(), 0.16, rnd, 0.03, 130, -4, 4, flow=np.linspace(1, 0.05, 30), loop=False)
    out = mix((la(tip, -15), 0), (la(ring_, -18), 0), (lr(fit(weight, 0.35), -24), 0), (la(knock, -22), 0), (la(grit, -25), 0, 0.006))
    return finish_shot(out, rnd, 0.1, 0.4, 0.7, 1.5, end=0.42, out=0.16)


def _rising(seconds, start, ratio, voices, rnd, amounts, centre, width):
    """Tones that rise for ever: `voices` copies, each `ratio` times higher than the last, all climb by one such step per
    loop, fading in below and out above. The end of the loop is the start of the next one, exactly."""
    n = n_of(seconds)
    long = start * ratio ** (np.arange(n * voices) / n)
    loud = np.exp(-0.5 * (np.log2(long / centre) / width) ** 2)
    edge = np.clip(np.minimum(np.arange(len(long)) / n, (len(long) - np.arange(len(long))) / n), 0, 1)
    return (tone(long, amounts, rnd) * loud * edge).reshape(voices, n).sum(axis=0)


def CrawlerCharge(v, rnd):
    """Charging: crystal modes that climb for ever without arriving (each voice hands over to the next one, a fifth lower),
    over a held D that quivers twelve times a second, with sparks crackling along the body. The game bends the whole."""
    seconds = 3.0
    t = times(seconds)
    climb = _rising(seconds, 110.0, 1.5, 7, rnd, [1.0, 0.0, 0.18], 520, 0.85)
    glass = _rising(seconds, 110.0 * 2.32, 1.5, 6, rnd, [1.0], 1250, 0.7)
    quiver = 0.62 + 0.38 * np.sin(2 * np.pi * 12 * t + 0.8 * np.sin(2 * np.pi * t / 3))
    held = bowed(D3, seconds, rnd, (0.5, 0.8, 0.6, 0.35, 0.15), 0.2, 5) * quiver
    deep = fm(flat(seconds, snap(D3 / 2, seconds)), 2.0, 1.6, seconds) * (0.7 + 0.3 * quiver)
    sparks = np.zeros(len(t))
    for _ in range(46):
        put(sparks, crystal(rnd.uniform(1500, 3400), 0.12, rnd, 0.012, (1, 0.5, 0.1, 0, 0), 0.0006, 8), rnd.uniform(0, seconds), rnd.uniform(0.1, 1.0) ** 2)
    air = cyc_sweep(hiss(seconds, rnd, [(300, -8), (1000, 0), (3000, -4), (8000, -20)]), "band", 900 + 500 * np.sin(2 * np.pi * t / 3), 1.4) * quiver
    out = mix((la(climb * (0.4 + 0.6 * quiver), -18), 0), (la(glass * (0.4 + 0.6 * quiver), -20), 0), (la(held, -18), 0), (la(deep, -29), 0), (la(sparks, -24), 0),
              (la(air, -26), 0))
    return finish_loop(out, rnd, 0.16, 1.3, 0.75, 1.2)


def CrawlerPulse(v, rnd):
    """The discharge: glass bursts, a wall of sound rolls out (a resonance falling from the middle into the deep), big
    crystals ring in a cloud of modes, rock turns to sand and trickles away in a long room."""
    seconds = 1.7
    burst = np.zeros(n_of(seconds))
    for name, lower, level in (((BREAK % "glass_breaking_06", -9, 1.0), (BREAK % "glass_breaking_01", -14, 0.9), (THINGS % "glass_04", -12, 0.7)),
                               ((BREAK % "glass_breaking_02", -10, 1.0), (MORE % "glass_03", -13, 0.8), (BREAK % "glass_breaking_01", -10, 0.9)))[v]:
        put(burst, lowpass(fade(cut(pitch(take(name), lower), 0, 0.6), 0, 0.45), 6000), 0.0, level, loop=False)
    top, length = (1900, 1500)[v], 1.2
    wave = hiss(length, rnd, [(60, 0), (300, 0), (1500, -3), (5000, -12), (12000, -30)])
    wave = sweep(wave, "low", glide(length, 7000, 160, 0.55), 0.9, 24) * line(length, [(0, 0), (0.003, 1), (0.06, 0.6), (0.2, 0.18), (0.5, 0.05), (length, 0)])
    fall = glide(length, top, (74, 82)[v], 0.38)
    zap = fm(fall, 2.32, glide(length, 2.6, 0.4), length) * line(length, [(0, 0), (0.003, 1), (0.16, 0.6), (0.7, 0.12), (length, 0)])
    boom = np.sin(2 * np.pi * np.cumsum(glide(1.0, 190, 41, 0.35)) / SR) * line(1.0, [(0, 0), (0.004, 1), (0.25, 0.7), (1.0, 0)], 1.0)
    boom = drive(boom, 2.5)
    chord = np.zeros(n_of(seconds))
    for hertz, level in (((D3, 1), (A3, 0.8), (D4, 0.7), (FS4, 0.5), (A4, 0.4)), ((D3 * 1.5, 1), (D4, 0.9), (A4, 0.6), (D5, 0.35), (D3, 0.7)))[v]:
        put(chord, crystal(hertz * rnd.uniform(0.994, 1.006), 1.4, rnd, 0.34, (0.9, 0.9, 0.5, 0.2, 0.06), 0.002, 3), rnd.uniform(0, 0.012), level, loop=False)
    stone = rocks()
    dust = gravel(stone, 1.3, rnd, 0.07, 150, -8, 3, flow=np.linspace(1, 0.0, 60) ** 1.3, loop=False)
    shards = np.zeros(n_of(seconds))
    for _ in range(26):
        at = rnd.random() ** 1.6 * 1.1 + 0.03
        put(shards, crystal(rnd.uniform(1300, 3600), 0.25, rnd, 0.03, (1, 0.5, 0.15, 0, 0), 0.0008, 6), at, (1 - at / 1.3) * rnd.uniform(0.2, 1.0), loop=False)
    out = mix((la(burst, -10), 0), (la(wave, -9), 0), (la(zap, -13), 0), (lr(boom, -18), 0), (la(chord, -11), 0), (la(dust, -23), 0, 0.03),
              (la(shards, -17), 0))
    return finish_shot(fit(out, seconds), rnd, 0.2, 1.6, 0.7, 1.9, ceiling=-3.5, end=1.68, out=0.6)


def _crawler_awake(seconds, rnd, notes, level):
    """Crystals beginning (or ceasing) to sing one after the other; notes = [(hertz, start, swell, end)]."""
    out = np.zeros(n_of(seconds))
    for hertz, start, swell, end in notes:
        t = times(seconds)
        shape = np.clip((t - start) / swell, 0, 1) ** 1.5 * np.clip((end - t) / max(end - start - swell, 0.05), 0, 1) ** 1.3
        voice = bowed(hertz, seconds, rnd, (0.5, 0.75, 0.55, 0.33, 0.15), 0.1, 2) * shape
        out += voice
    return out * level


def CrawlerStart(v, rnd):
    """Waking: five crystals are touched one after the other, climbing (D4, A4, D5, F#5, A5), and behind them the idle's
    own voices D3, A3 and D4 begin to sing, with the deep pulse below; it ends on the idle's hum."""
    seconds = 1.5
    t = times(seconds)
    rings = np.zeros(len(t))
    for when, hertz, level in ((0.0, D3 * 2, 0.7), (0.17, A3 * 2, 0.7), (0.33, D5, 0.75), (0.47, FS4 * 2, 0.6), (0.6, A4 * 2, 0.45)):
        put(rings, crystal(hertz, 0.9, rnd, 0.17, (1.0, 0.5, 0.2, 0.05, 0), 0.0012, 3), when, level, loop=False)
    sing = _crawler_awake(seconds, rnd, ((D3, 0.0, 0.7, 2.4), (A3, 0.15, 0.6, 2.4), (D4, 0.3, 0.5, 2.2)), 1.0)
    deep = fm(glide(seconds, 49, D3 / 2, 0.4), 2.0, 1.2, seconds) * np.clip(t / 0.8, 0, 1)
    air = sweep(noise(seconds, rnd), "band", glide(seconds, 500, 2400), 2.0, 12) * np.sin(np.linspace(0, np.pi, len(t))) ** 2
    out = mix((la(rings, -17), 0), (la(sing, -18), 0), (la(deep, -34), 0), (la(air, -28), 0))
    return finish_shot(fit(out, seconds), rnd, 0.3, 1.4, 0.8, 1.2, end=1.5, out=0.4)


def CrawlerStop(v, rnd):
    """Resting: from the idle's hum the voices sink a little and go out from the top down, three small rings falling, a
    last tick."""
    seconds = 1.5
    t = times(seconds)
    sink = bowed(D3, seconds, rnd, (0.45, 0.8, 0.6, 0.4, 0.2), 0.1, 2) * np.clip(1 - t / 1.35, 0, 1) ** 1.2
    sink += 0.7 * bowed(A3, seconds, rnd, (0.5, 0.6, 0.4, 0.22, 0.1), 0.1, 3) * np.clip(1 - t / 0.9, 0, 1) ** 1.3
    sink += 0.5 * bowed(D4, seconds, rnd, (0.6, 0.35, 0.14, 0.05), 0.1, 2) * np.clip(1 - t / 0.55, 0, 1) ** 1.3
    sink = fit(resample(sink, glide(seconds, 1.0, 0.86, 1.6)), seconds)
    rings = np.zeros(len(t))
    for when, hertz, level in ((0.06, A4 * 2, 0.5), (0.24, D5, 0.6), (0.46, A4, 0.6), (0.74, D4, 0.55)):
        put(rings, crystal(hertz, 0.8, rnd, 0.15, (1.0, 0.5, 0.2, 0.05, 0), 0.0015, 3), when, level, loop=False)
    deep = fm(glide(seconds, D3 / 2, 46, 1.5), 2.0, 1.1, seconds) * np.clip(1 - t / 1.2, 0, 1)
    out = mix((la(sink, -17), 0), (la(rings, -18), 0), (la(deep, -31), 0))
    return finish_shot(fit(out, seconds), rnd, 0.3, 1.3, 0.75, 1.2, end=1.5, out=0.4)


# ================================================================== Leviathan (alien, half machine, half creature)


ANIMAL = "oga_alien_animals/Alien animals/alien %d.wav"


def _beast(number, lower):
    """An animal's voice an octave and more down: no longer an animal, but alive."""
    x = pitch(take(ANIMAL % number, -34), lower)
    return lowpass(highpass(x, 45), 2400)


def _turbine(seconds, rnd, freq=None, pulse=None):
    """The machine half: a slow alien turbine on D2 with its fifth and a few glassy overtones, slightly out of tune."""
    f = flat(seconds, snap(D3 / 2, seconds)) if freq is None else freq
    g = f * (1 + 1.0 / (seconds * f.mean())) if freq is None else f * 1.006
    core = tone(f, [1.0, 0.8, 0.55, 0.5, 0.26, 0.24, 0.1, 0.12], rnd) + tone(g, [0.7, 0.5, 0.5, 0.3, 0.2, 0.12], rnd)
    glass = np.sin(2 * np.pi * np.cumsum(whole(f * 9.28) if freq is None else f * 9.28) / SR) * 0.12
    return (core + glass) * (1 if pulse is None else pulse)


def LeviathanIdle(v, rnd):
    """At rest: one breath in five seconds, drawn in through a throat the size of a tunnel and let out again, the folds
    beating 27.5 times a second; inside, an alien turbine on D2 and a heart that is also a valve, beating twice."""
    seconds = 5.0
    t = times(seconds)
    drawn = np.clip(np.sin(np.pi * np.clip((t - 0.1) / 2.1, 0, 1)), 0, 1) ** 1.2
    let = np.clip(np.sin(np.pi * np.clip((t - 2.4) / 2.5, 0, 1) ** 0.75), 0, 1) ** 1.2
    opened = 0.15 + 0.55 * drawn + 0.35 * let
    rate = 27.5 * (1 + 0.10 * drawn - 0.06 * let)
    voice = throat(rate, opened, rnd, True, 0.2) * (0.3 + 0.55 * drawn + 0.9 * let)
    inward = cyc_sweep(hiss(seconds, rnd, [(100, -14), (400, 0), (1500, -3), (5000, -18), (12000, -40)]), "band", 420 + 950 * drawn, 1.1) * drawn
    outward = cyc_sweep(hiss(seconds, rnd, [(60, -8), (200, 0), (700, -3), (2500, -16), (8000, -40)]), "band", 230 + 420 * let, 0.9) * let
    turbine = _turbine(seconds, rnd, pulse=1 + 0.15 * np.sin(2 * np.pi * 0.4 * t))
    heart = np.zeros(len(t))
    for when in (0.55, 3.05):
        for later, level, hertz in ((0.0, 1.0, 52), (0.34, 0.7, 61)):
            put(heart, thud(rnd, hertz, 0.6, 1.3, 0.09, 0.5), when + later, level)
            put(heart, struck([(172, 0.05, 1.0), (289, 0.04, 0.7), (455, 0.03, 0.5), (770, 0.015, 0.2)], rnd, 0.4, 0.012, 0.03, (80, 1200)), when + later, 0.4 * level)
    moan = np.zeros(len(t))
    put(moan, _beast(5, -14), 2.7, 1.0)
    put(moan, _beast(3, -9), 0.5, 0.45)
    bed = hiss(seconds, rnd, [(32, -4), (60, 0), (130, -3), (320, -12), (1000, -30)]) * (0.7 + 0.3 * let)
    out = mix((la(voice, -17), 0), (la(inward, -24), 0), (la(outward, -21), 0), (la(turbine, -27), 0), (lr(heart, -31), 0), (la(moan, -24), 0),
              (lr(bed, -35), 0))
    return finish_loop(cyc(out, lambda y: shelf(y, 130, -7, high=False)), rnd, 0.26, 2.2, 0.35, 1.3)


def LeviathanSwim(v, rnd):
    """Swimming through the ground: rock parting before the maw and closing behind (two granular beds, near and deep), the
    body's wave passing once every two seconds, its folds growling, plates sliding over stone, a rumble that travels."""
    seconds = 4.0
    t = times(seconds)
    wave = 0.5 + 0.5 * np.sin(2 * np.pi * 0.5 * t + 0.7 * np.sin(2 * np.pi * 0.25 * t))
    late = np.roll(wave, n_of(0.7))
    stone = rocks()
    part = gravel(stone, seconds, rnd, 0.2, 70, -17, -8, flow=0.12 + 0.88 * wave)
    close = gravel(stone, seconds, rnd, 0.09, 70, -9, -2, flow=0.1 + 0.9 * np.roll(wave, n_of(0.35)))
    slide = groan(31.0 * (1 + 0.15 * drift(seconds, rnd, 4)), rnd, [(88, 4, 0.8), (150, 5, 1.0), (236, 6, 1.0), (390, 6, 0.8), (640, 6, 0.45), (1040, 6, 0.2)],
                  rough=0.7) * (0.25 + 0.75 * wave)
    voice = throat(27.5 * (1 + 0.12 * wave), 0.25 + 0.5 * wave, rnd, True, 0.35) * (0.3 + 0.7 * wave)
    rush = cyc_sweep(hiss(seconds, rnd, [(40, 0), (150, 0), (600, -5), (2000, -16), (6000, -34)]), "low", 300 + 900 * wave, 0.8) * (0.5 + 0.5 * wave)
    turbine = _turbine(seconds, rnd, pulse=0.8 + 0.2 * late)
    deep = hiss(seconds, rnd, [(30, -5), (52, 0), (100, -4), (220, -18)]) * (0.55 + 0.45 * late)
    falls = np.zeros(len(t))
    for k in range(7):
        lump = pitch(stone[3 + rnd.integers(len(stone) - 3)], rnd.uniform(-15, -10))
        put(falls, fade(cut(lump, 0, 0.9), 0.001, 0.4), rnd.uniform(0, seconds), rnd.uniform(0.3, 1.0))
    out = mix((la(part, -16), 0), (la(close, -20), 0), (la(slide, -21), 0), (la(voice, -19), 0), (la(rush, -24), 0), (la(turbine, -30), 0),
              (lr(deep, -28), 0), (la(falls, -17), 0))
    return finish_loop(out, rnd, 0.2, 1.8, 0.3, 1.4)


def LeviathanBite(v, rnd):
    """The maw shuts: plates of teeth slam together, the rock between them bursts (several breaks and a piece of a cave-in,
    far lowered), the ground jumps, the throat growls behind it, rubble rains down."""
    seconds = 1.7
    stone = rocks()
    crunch = np.zeros(n_of(seconds))
    bites = ((0.0, -11, 1.0), (0.045, -8, 0.7), (0.12, -13, 0.8), (0.21, -9, 0.5)) if v == 0 else ((0.0, -13, 1.0), (0.07, -10, 0.9), (0.15, -7, 0.5), (0.27, -12, 0.6))
    for (at, lower, level), k in zip(bites, ((3, 8, 9, 5), (9, 4, 8, 7))[v]):
        put(crunch, la(fade(at_once(pitch(stone[k], lower)), 0.0005, 0.3), -10), at, level, loop=False)
    cave = pitch(cut(stone[0], (0.25, 1.35)[v], (1.2, 2.3)[v]), (-9, -11)[v])
    cave = fade(fit(cave, 1.2), 0.001, 0.3) * line(1.2, [(0, 1), (0.12, 0.8), (0.3, 0.4), (1.2, 0.03)])
    grind = gravel(stone, 0.5, rnd, 0.06, 300, -12, -2, flow=np.linspace(1, 0.05, 40) ** 2, loop=False, uneven=0.8, bite=0.04)
    teeth = np.zeros(n_of(seconds))
    for at, size, level in ((0.0, (1.5, 1.7)[v], 1.0), ((0.055, 0.085)[v], (1.2, 1.35)[v], 0.7)):
        put(teeth, clunk(rnd, size, 0.9, 1.3), at, level, loop=False)
    ivory = crystal((196, 175)[v], 0.8, rnd, 0.1, (1.0, 0.8, 0.45, 0.2, 0.05), 0.003, 3)
    blow = drive(thud(rnd, (47, 43)[v], 1.0, 2.6, 0.13, 0.6), 1.8)
    growl = throat(glide(1.2, (46, 40)[v], 25), line(1.2, [(0, 0.9), (0.3, 0.6), (1.2, 0.1)]), rnd, False, 0.4) * line(1.2, [(0, 0), (0.05, 1), (0.4, 0.7), (1.2, 0)])
    rain = gravel(stone, 1.1, rnd, 0.07, 60, -8, 0, flow=np.linspace(0.9, 0.05, 40), loop=False)
    out = mix((la(crunch, -8), 0), (la(cave, -13), 0), (la(grind, -11), 0), (la(teeth, -9), 0), (la(ivory, -17), 0), (lr(blow, -21), 0),
              (la(growl, -17), 0), (la(rain, -22), 0, 0.35))
    out = shelf(out, 110, -4, high=False)
    return finish_shot(fit(out, seconds), rnd, 0.12, 1.6, 0.35, 4.4, ceiling=-3.5, end=1.68, out=0.55)


def LeviathanSwallow(v, rnd):
    """Rock goes down the gullet: five squeezes, each a wet, narrowing gulp (a resonance sliding down) with stones ground
    against each other in it, each further away and lower than the last, on one long growl."""
    seconds = 2.9
    stone = rocks()
    out = np.zeros(n_of(seconds))
    low = np.zeros(n_of(seconds))
    starts = (0.0, 0.5, 1.02, 1.56, 2.08)
    for k, at in enumerate(starts):
        length, far = 0.52, k / 4
        squeeze = np.sin(np.pi * np.linspace(0, 1, n_of(length)) ** (0.55 if k == 0 else 0.75)) ** 2
        if k == 0:
            squeeze = line(length, [(0, 0.55), (0.03, 0.9), (0.12, 1.0), (length, 0)])
        mouth = glide(length, 900 - 420 * far, 240 - 90 * far, 0.7)
        mash = gravel(stone, length, rnd, 0.08, 130, -13 - 3 * k, -5 - 2 * k, loop=False, uneven=0.7)
        mash = la(sweep(mash, "band", mouth, 1.0, 14) + 0.45 * lowpass(mash, 2600 * (1 - 0.6 * far)), -14)
        gulp = throat(glide(length, 44 - 4 * k, 26, 0.8), np.linspace(0.95, 0.05, n_of(length)) ** 1.2, rnd, False, 0.35)
        press = thud(rnd, 50 - 2 * k, 0.6, 1.9, 0.12, 0.6)
        put(out, (mash + la(gulp, -14)) * squeeze, at, db(-1.8 * k), loop=False)
        put(low, press, at + 0.05, db(-1.5 * k), loop=False)
    growl = throat(glide(seconds, 30, 24), line(seconds, [(0, 0.5), (0.4, 0.35), (seconds, 0.05)]), rnd, False, 0.3) * line(seconds, [(0, 0), (0.15, 1), (2.0, 0.6), (seconds, 0)])
    out = mix((la(out, -9), 0), (lr(low, -23), 0), (la(growl, -26), 0))
    return finish_shot(shelf(fit(out, seconds), 110, -4, high=False), rnd, 0.1, 1.7, 0.35, 4.6, ceiling=-3.5, end=2.95, out=0.6)


def LeviathanStart(v, rnd):
    """Waking: a groan from the deep that climbs and opens (22 to 46 beats a second), two lowered animal voices inside it,
    the turbine winding up to D2, dust and stones shaken off the body."""
    seconds = 2.35
    t = times(seconds)
    rise = line(seconds, [(0, 22), (0.9, 40), (1.35, 46), (1.9, 30), (seconds, 27.5)])
    opened = line(seconds, [(0, 0.05), (1.2, 0.95), (1.8, 0.45), (seconds, 0.25)])
    voice = throat(rise, opened, rnd, False, 0.3) * line(seconds, [(0, 0.4), (0.15, 0.65), (1.1, 1.0), (1.7, 0.7), (seconds, 0.3)])
    beast = np.zeros(len(t))
    put(beast, _beast(4, -17), 0.05, 0.8, loop=False)
    put(beast, _beast(9, -12), 0.55, 1.0, loop=False)
    turbine = _turbine(seconds, rnd, D3 / 2 * line(seconds, [(0, 0.3), (1.7, 1.0)], 0.8)) * np.clip(t / 1.4, 0, 1)
    shaken = gravel(rocks(), 1.6, rnd, 0.07, 55, -9, 0, flow=np.linspace(1, 0.1, 40), loop=False)
    push_ = thud(rnd, 44, 0.8, 1.8, 0.14, 0.6)
    out = mix((la(voice, -15), 0), (la(beast, -19), 0), (la(turbine, -28), 0), (la(shaken, -19), 0, 0.0), (lr(push_, -26), 0))
    out = shelf(out, 130, -6, high=False)
    return finish_shot(fit(out, seconds), rnd, 0.24, 2.0, 0.35, 1.4, end=seconds, out=0.55)


def LeviathanStop(v, rnd):
    """Settling: a long groan that sinks and closes (36 to 18 beats a second), breath running out, the turbine coasting
    down, the body coming to rest on stone with a soft heavy thud."""
    seconds = 2.35
    t = times(seconds)
    fall = line(seconds, [(0, 27.5), (0.2, 36), (1.2, 26), (seconds, 17)])
    opened = line(seconds, [(0, 0.35), (0.25, 0.85), (1.3, 0.35), (seconds, 0.0)])
    voice = throat(fall, opened, rnd, False, 0.35) * line(seconds, [(0, 0.6), (0.25, 1.0), (1.2, 0.7), (2.1, 0.0)])
    beast = np.zeros(len(t))
    put(beast, reverse(_beast(9, -13)), 0.1, 1.0, loop=False)
    breath = sweep(hiss(seconds, rnd, [(80, -8), (300, 0), (1000, -4), (4000, -20)]), "band", glide(seconds, 900, 220), 1.0, 14) * line(seconds, [(0, 0), (0.4, 1), (2.0, 0)])
    turbine = _turbine(seconds, rnd, D3 / 2 * line(seconds, [(0, 1.0), (0.2, 1.0), (2.0, 0.25)])) * np.clip(1 - t / 1.9, 0, 1)
    rest = np.zeros(len(t))
    put(rest, thud(rnd, 45, 0.8, 1.7, 0.13, 0.7), 1.45, 1.0, loop=False)
    settle = gravel(rocks(), 0.7, rnd, 0.08, 55, -10, -2, flow=np.linspace(1, 0.05, 40), loop=False)
    out = mix((la(voice, -15), 0), (la(beast, -21), 0), (la(breath, -23), 0), (la(turbine, -28), 0), (lr(rest, -26), 0), (la(settle, -20), 0, 1.46))
    out = shelf(out, 130, -6, high=False)
    return finish_shot(fit(out, seconds), rnd, 0.24, 2.0, 0.35, 1.4, end=seconds, out=0.5)


# ================================================================== shared by all four: the tool


def HeavyArm(v, rnd):
    """The tool swings out: valve clacks, the pump takes the load and sings, oil rushes, the boom groans once, the arm runs
    against its stop with a heavy ring, then two locking pins drive home."""
    seconds = 2.9
    move = 1.75
    load = line(seconds, [(0, 0), (0.05, 0.6), (0.25, 1.0), (1.45, 0.9), (move, 1.15), (move + 0.03, 0.0)])
    speed = line(seconds, [(0, 150), (0.12, 215), (0.35, 262), (1.4, 294), (move, 236), (seconds, 120)])
    oil = hydraulics(speed, load, rnd)
    bend = groan(glide(1.2, 82, 128), rnd, BEAM, False, 0.45)
    parts = np.zeros(n_of(seconds))
    put(parts, la(clack(rnd, 760, 0.3), -22), 0.0, loop=False)
    put(parts, la(clunk(rnd, 0.6, 0.4), -23), 0.0, loop=False)
    put(parts, la(clunk(rnd, 1.25, 1.0, 1.4), -14), move, loop=False)
    for when, hertz, level in ((2.06, 1.0, -18), (2.32, 0.88, -16)):
        put(parts, la(clunk(rnd, 0.72 / hertz, 0.5, 1.0, ("slam_06", "slam_05")), level), when, loop=False)
        put(parts, la(clack(rnd, 1250 * hertz, 0.25), level - 4), when, loop=False)
    shape = np.sin(np.linspace(0, np.pi, len(bend))) ** 1.4
    out = mix((la(oil, -21), 0), (la(bend * shape, -23), 0, 0.35), (parts, 2))
    return finish_shot(fit(out, seconds), rnd, 0.13, 1.2, 0.4, 1.2, end=3.0, out=0.4)


def HeavyStow(v, rnd):
    """The tool comes home: two pins knocked out, the pump lowers the arm with a falling song, air is let off, the latch
    slams and its small hook follows."""
    seconds = 2.8
    begin_, stop = 0.28, 1.85
    load = line(seconds, [(0, 0), (begin_, 0), (begin_ + 0.08, 0.9), (1.5, 0.75), (stop, 0.5), (stop + 0.03, 0)])
    speed = line(seconds, [(0, 200), (begin_, 200), (0.5, 294), (1.3, 236), (stop, 165)])
    oil = hydraulics(speed, load, rnd)
    bend = groan(glide(0.9, 118, 76), rnd, BEAM, False, 0.45)
    parts = np.zeros(n_of(seconds))
    for when, level in ((0.0, -18), (0.17, -17)):
        put(parts, la(clunk(rnd, 0.7, 0.4, 0.8, ("slam_05", "slam_06")), level), when, loop=False)
        put(parts, la(clack(rnd, 1050, 0.25), level - 3), when, loop=False)
    vent = hiss(0.45, rnd, [(400, -20), (1500, -3), (3200, 0), (7000, -7), (14000, -24)]) * adsr(0.45, 0.01, 0.4, 0.0, 0.05, 2.2)
    put(parts, la(vent, -24), 1.6, loop=False)
    put(parts, la(clunk(rnd, 1.15, 0.9, 1.3), -14), stop + 0.02, loop=False)
    put(parts, la(clack(rnd, 820, 0.3), -19), stop + 0.16, loop=False)
    shape = np.sin(np.linspace(0, np.pi, len(bend))) ** 1.4
    out = mix((la(oil, -21), 0), (la(bend * shape, -24), 0, 0.6), (parts, 2))
    return finish_shot(fit(out, seconds), rnd, 0.13, 1.2, 0.4, 1.2, end=2.9, out=0.4)


# ================================================================== the workshop hall


def CraneLoop(v, rnd):
    """A gantry crane travelling through the hall: the trolley motor's gears whining on A3, steel wheels rolling on the
    rail (two joints a loop, ta-tack), the chain swinging and rattling link on link."""
    seconds = 4.0
    t = times(seconds)
    sway = whole(flat(seconds, 220.0) * (1 + 0.005 * np.sin(2 * np.pi * 0.5 * t)))
    motor = tone(sway, [0.25, 0.7, 0.8, 0.7, 0.4, 0.35, 0.2, 0.12], rnd) * (1 + 0.15 * np.sin(2 * np.pi * 9 * t))
    rolling = hiss(seconds, rnd, [(80, -8), (200, 0), (600, -2), (1500, -8), (4000, -24)]) * (1 + 0.3 * np.sin(2 * np.pi * 3 * t) + 0.2 * drift(seconds, rnd, 9))
    joints = np.zeros(len(t))
    for at in (0.7, 2.7):
        for later, level in ((0.0, 1.0), (0.15, 0.75)):
            put(joints, struck([(240, 0.04, 1), (415, 0.035, 0.9), (720, 0.03, 0.6), (1310, 0.02, 0.35), (2150, 0.012, 0.15)], rnd, 0.4, 0.004, 0.04), at + later, level)
    links = [pitch(take(name), -3) for name in (BREAK % "metal_falling_04", BREAK % "metal_falling_05", MORE % "metal_06", THINGS % "metal_02", THINGS % "metal_11")]
    swing = 0.25 + 0.75 * np.clip(np.sin(2 * np.pi * 0.5 * t + 0.5), 0, 1) ** 1.5
    chain = gravel(links, seconds, rnd, 0.06, 30, -6, 0, flow=swing, uneven=0.7, bite=0.04)
    out = mix((la(motor, -26), 0), (la(rolling, -23), 0), (la(joints, -16), 0), (la(cyc(chain, lambda y: lowpass(y, 5200)), -19), 0))
    return finish_loop(out, rnd, 0.18, 1.5, 0.6, 1.1)


def TurntableLoop(v, rnd):
    """The turntable carrying a vehicle: many rollers under a steel deck, a slow gear on 55 Hz with its teeth felt six
    times a second, a small motor, a recorded rolling bed lowered under all."""
    seconds = 4.0
    t = times(seconds)
    turning = 1 + 0.2 * np.sin(2 * np.pi * 6 * t) + 0.12 * drift(seconds, rnd, 7)
    gear = tone(flat(seconds, 55.0), [0.4, 0.8, 1.0, 0.9, 0.7, 0.55, 0.4, 0.3, 0.2, 0.18, 0.1, 0.1], rnd) * turning
    deck = hiss(seconds, rnd, [(50, -4), (130, 0), (350, -2), (900, -9), (2600, -24), (8000, -44)]) * turning
    recorded = gravel([pitch(take("rubberduck_loops/rolling.ogg"), -4)], seconds, rnd, 0.3, 26, -3, 1, uneven=0.25, bite=0.5)
    teeth = np.zeros(len(t))
    for k in range(24):
        put(teeth, struck([(150, 0.03, 0.8), (262, 0.03, 0.9), (438, 0.02, 0.9), (810, 0.014, 0.7), (1400, 0.01, 0.4), (2300, 0.006, 0.2)], rnd, 0.25, 0.006, 0.05, (100, 2500)),
            k * seconds / 24 + rnd.uniform(-0.005, 0.005), rnd.uniform(0.5, 1.0))
    motor = tone(flat(seconds, 330.0), [1.0, 0.4, 0.3, 0.1], rnd) * (1 + 0.15 * np.sin(2 * np.pi * 6 * t + 1))
    out = mix((la(gear, -24), 0), (la(deck, -23), 0), (la(recorded, -22), 0), (la(teeth, -16), 0), (la(motor, -30), 0))
    return finish_loop(out, rnd, 0.16, 1.4, 0.5, 1.1)


def WeldLoop(v, rnd):
    """An arc eating into steel: hundreds of tiny drops bursting (dense crackle whose rate wanders), the uneven buzz of the
    drops shorting the arc about a hundred times a second, shielding gas, now and then a fat spatter, the transformer."""
    seconds = 3.0
    t = times(seconds)
    feed = 0.6 + 0.4 * drift(seconds, rnd, 9)
    crackle = np.zeros(len(t))
    for _ in range(520):
        at = rnd.random()
        if rnd.random() > 0.35 + 0.65 * feed[int(at * (len(t) - 1))]:
            continue
        length = rnd.uniform(0.002, 0.009)
        pop = bandpass(noise(length, rnd), np.exp(rnd.uniform(np.log(700), np.log(4800))), 0.9) * decay(length, length * 0.22)
        put(crackle, pop, at * seconds, rnd.random() ** 1.6 + 0.1)
    rate = whole(104 * (1 + 0.16 * drift(seconds, rnd, 31)))
    phase = (np.concatenate([[0.0], np.cumsum(rate[:-1])]) / SR) % 1.0
    short = hiss(seconds, rnd, [(150, -6), (500, 0), (1600, -2), (4000, -10), (10000, -26)]) * np.exp(-phase * 7) * (0.4 + 0.6 * feed)
    gas = hiss(seconds, rnd, [(500, -24), (1800, -6), (3800, 0), (7000, -5), (14000, -22)]) * (0.85 + 0.15 * drift(seconds, rnd, 12))
    spatter = np.zeros(len(t))
    for _ in range(9):
        pop = struck([(rnd.uniform(500, 1100), 0.007, 1), (rnd.uniform(1400, 2600), 0.004, 0.7)], rnd, 0.06, 0.003, 0.1)
        put(spatter, pop, rnd.uniform(0, seconds), rnd.uniform(0.4, 1.0))
    recorded = pitch(take("oga_electricity/snaploop.wav"), -9)
    recorded = gravel([recorded], seconds, rnd, 0.12, 30, -3, 2, uneven=0.5)
    mains = tone(flat(seconds, 110.0), [0.6, 1.0, 0.5, 0.6, 0.2, 0.25, 0.1, 0.1], rnd) * (0.8 + 0.2 * feed)
    out = mix((la(crackle, -16), 0), (la(short, -21), 0), (la(gas, -30), 0), (la(spatter, -17), 0), (la(recorded, -26), 0), (la(mains, -35), 0))
    return finish_loop(cyc(out, lambda y: lowpass(y, 8500)), rnd, 0.13, 1.0, 0.6, 1.3)


def AssemblyArm(v, rnd):
    """A robot arm moves: the holding brake clicks off, the servo sings up and down with the speed of the joint (its gears
    a little out of tune above it), the arm stops, the brake and the weight of the arm close the move."""
    seconds, low, high = ((0.62, 150, 560), (0.46, 175, 470))[v]
    u = np.linspace(0, 1, n_of(seconds))
    speed = np.sin(np.pi * u ** (0.8, 1.15)[v]) ** 0.8
    if v == 1:                                                        # two joints: a short second push
        speed = np.maximum(speed, 0) * (0.72 + 0.28 * np.cos(2 * np.pi * 1.5 * u) ** 2)
    f = low + (high - low) * speed
    servo = tone(f, [0.6, 1.0, 0.5, 0.45, 0.2, 0.2, 0.1, 0.06], rnd)
    gears = tone(f * 3.07, [1.0, 0.3], rnd) * 0.25
    rasp = sweep(noise(seconds, rnd), "band", f * 4, 1.4, 14) * 1.3
    motion = (servo * 0.5 + gears + rasp * 0.6) * np.clip(speed * 1.6, 0, 1) ** 0.7
    out = mix((la(clack(rnd, 1100, 0.2), -25), 0), (la(motion, -18), 0, 0.012), (la(highpass(clunk(rnd, 0.5, 0.25, 0.7), 110), -20), 0, seconds - 0.015),
              (la(clack(rnd, 780, 0.25), -23), 0, seconds + 0.005))
    return finish_shot(out, rnd, 0.12, 0.6, 0.6, 1.2, end=seconds + 0.32, out=0.24)


def _horn(seconds, notes, rnd):
    """A chime of air horns: a reed on each note (scooping up into pitch as the pressure builds), its bell, a rush of air."""
    n = n_of(seconds)
    press = line(seconds, [(0, 0), (0.025, 0.8), (0.09, 1.0), (seconds - 0.07, 0.95), (seconds, 0.0)])
    scoop = 2 ** (-0.6 * np.exp(-times(seconds) / 0.022) / 12)
    out = np.zeros(n)
    for hertz, level in notes:
        reed = osc(hertz * scoop * 2 ** (rnd.uniform(-4, 4) / 1200), seconds, "saw") + 0.6 * osc(hertz * scoop * 1.003, seconds, "square", width=0.36)
        out += level * lowpass(reed, 900 + hertz * 3, 2)
    bell_ = bell(bell(out, 620, 5, 1.2), 1450, 4, 1.5)
    air = hiss(seconds, rnd, [(300, -16), (1200, 0), (3500, -6), (9000, -26)])[:n]
    return lowpass(bell_, 3400) * press + air * press * 0.12


def VehicleDelivered(v, rnd):
    """Finished: the hall gate's horn chime (D3, A3, D4, F#4) sounds twice, short and long; into the second blast the new
    machine powers up from D2 to D3, and two soft bells (A4, D5) rise on top of it."""
    seconds = 2.5
    t = times(seconds)
    chime = ((D3, 1.0), (A3, 0.85), (D4, 0.8), (FS4, 0.55))
    horn = np.zeros(len(t))
    put(horn, _horn(0.27, chime, rnd), 0.0, 0.95, loop=False)
    put(horn, _horn(0.72, chime, rnd), 0.46, 1.0, loop=False)
    climb = line(seconds, [(0, D3 / 2), (0.75, D3 / 2), (1.55, D3), (seconds, D3)], 0.8)
    power = tone(climb, [0.8, 1.0, 0.7, 0.75, 0.4, 0.42, 0.2, 0.22, 0.12, 0.1], rnd) * line(seconds, [(0.6, 0), (1.45, 1.0), (1.8, 0.8), (2.4, 0)])
    power = sweep(power, "low", np.clip(climb * 9, 300, 1600), 0.8, 14) * (1 + 0.12 * np.sin(2 * np.pi * np.cumsum(climb / 4) / SR))
    air = sweep(noise(seconds, rnd), "band", climb * 7, 1.4, 14) * line(seconds, [(0.7, 0), (1.5, 1), (2.0, 0)])
    bells = np.zeros(len(t))
    for when, hertz, level in ((1.32, A4, 0.8), (1.52, D5, 1.0)):
        put(bells, modal(0.95, [(hertz, 0.16, 1.0), (hertz * 2, 0.1, 0.35), (hertz * 3.01, 0.05, 0.12), (hertz / 2, 0.14, 0.4)], noise(0.004, rnd)), when, level, loop=False)
    out = mix((la(horn, -15), 0), (la(power, -19), 0), (la(air, -29), 0), (la(bells, -15), 0))
    return finish_shot(fit(out, seconds), rnd, 0.14, 1.3, 0.55, 1.2, end=2.6, out=0.5)
