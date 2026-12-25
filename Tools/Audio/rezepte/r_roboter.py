"""Planet Harvest · sound recipes: mining robots, their boxes, and the three kinds of drone.

Loops are rings (h_roboter): noise, filters and events run over the seam, tones close after whole turns. They are written for
playback between 0.6 and 1.8 times their pitch. Fundamentals sit on D and A so that machines side by side agree:
  precision robot 147 Hz (D3), servos 440 … 740 Hz · sweeper 110 Hz (A2), 12 track links a second
  giant 36.75 Hz (D1) firing, hydraulic pump 294 Hz (D4) · tool head 110 Hz, 15 cutters a second
  box fan 220 Hz (A3), lid motor 330 Hz · mining drone 294 Hz (D4) · collector 220 Hz (A3) · courier 147 Hz (D3)
Dock and launch run from and to 220 Hz. The robots' signals share one voice (h_roboter.voice), D major pentatonic.
"""
from rezepte.h_roboter import *

D3, A3, D4, FIS4, A4, B4, D5, FIS5, A5, B5 = (
    146.83, 220.0, 293.66, 369.99, 440.0, 493.88, 587.33, 739.99, 880.0, 987.77)

STEPS = "oga_metal_steps/metal_steps_%02d.wav"
STEAM = "oga_steam/steam hisses - Marker #%d.wav"
ROCKFALL = "oga_cave_in/cave_in_-_starninjas.ogg"


def hit(path, longest=0.3, semitones=0.0, threshold=-30, out=0.06):
    """A recorded hit, cut to its transient, re-pitched, with a clean end."""
    x = pitch(trim(source(path), threshold, 0.001), semitones)
    x = x[:n_of(longest)]
    return fade(x / np.abs(x).max(), 0.0005, min(out, len(x) / SR * 0.6))


# ------------------------------------------------------------------ robots: loops


def RobotPrecisionLoop(v, rnd):
    """Small walker, 3.2 s: eight leg movements (two tripods in turn, A4 and B4), each a pair of geared servos, hip and a
    quicker knee a fifth higher; the standing legs push on with a slow rough whine at A3; under them the drive's electric
    hum (147 Hz and harmonics), a faint converter tone, and gear and cable rustle."""
    seconds, moves = 3.2, 8
    legs = []
    for k in range(moves):
        at = k * seconds / moves + rnd.uniform(-0.012, 0.012)
        top = (A4, B4)[k % 2] * 2 ** (rnd.uniform(-0.35, 0.35) / 12)
        hip = servo(0.27 + rnd.uniform(-0.02, 0.02), top * 0.45, top, rnd)
        knee = servo(0.15, top * 0.8, top * 1.5, rnd, 0.035, 0.05, 0.03, 0.55)
        legs += [(hip, rnd.uniform(-1.5, 0), at), (knee, rnd.uniform(-7, -5), at + 0.10)]
    legs = ring_place(seconds, legs)
    stance_phase = turns(A3 * (1 + 0.02 * drift(seconds, rnd, 2.5)), seconds, 1)
    stance = series(stance_phase, (0.8, 1, 0.5, 0.6, 0.3, 0.25, 0.12), rnd) * (1 - 0.45 * (0.5 + 0.5 * np.sin(TAU * stance_phase / 7)))
    drive_ = series(turns(D3 * (1 + 0.004 * drift(seconds, rnd, 1.2)), seconds, 1), falling(9, 5.0, {2: 3, 4: 3, 6: 2}), rnd)
    converter = series(turns(A5 * (1 + 0.002 * drift(seconds, rnd, 1.0)), seconds, 1), [1, 0.2], rnd)
    rustle = shaped_noise(seconds, rnd, [(300, -24), (900, -8), (2200, 0), (4200, -6), (9000, -26), (16000, -46)])
    rustle *= 0.65 + 0.35 * drift(seconds, rnd, 5.0)
    out = mix((level(legs), 0), (level(stance), -6.5), (level(drive_), -7), (level(converter), -25), (level(rustle), -14))
    return ring_eq(out, [(60, -12), (150, 0), (2500, 0), (5000, -5), (10000, -16)])


def RobotSweeperLoop(v, rnd):
    """Tracked machine, 3 s: the left track lays 36 links in that time, the right one 34 (whole numbers, so both close the
    ring), every link a short recorded metal step on the sprocket and a click of its pin; the roller bed is a granulated rolling
    recording; below, the traction motor's drone at 110 Hz with its gear whine."""
    seconds = 3.0
    links = []
    for side, count in enumerate((36, 34)):
        for k in range(count):
            clack = hit(STEPS % rnd.integers(1, 26), 0.11, rnd.uniform(-1, 5) + side * 1.5, out=0.05)
            at = (k + rnd.uniform(-0.07, 0.07)) * seconds / count + side * 0.031
            links.append((clack, rnd.uniform(-5, 0) - (0 if k % 2 else 2.5), at))      # every other link is louder
    links = ring_place(seconds, links)
    pins = ring_place(seconds, [(modal(0.05, [(1700 * d, 0.006, 1), (2630 * d, 0.004, 0.6), (3900 * d, 0.003, 0.25)],
                                       strike=noise(0.002, rnd)), rnd.uniform(-8, 0), (k + 0.4) * seconds / 36)
                                for k in range(36) for d in [rnd.uniform(0.9, 1.12)]])
    rolling = ring_grains(source("rubberduck_loops/rolling.ogg"), seconds, rnd, 0.16, 36, 2)
    phase = turns(110.0 * (1 + 0.005 * drift(seconds, rnd, 1.5)), seconds, 1)
    motor = series(phase, falling(14, 4.0, {2: 3, 3: 2, 5: 2}), rnd, 0.6)
    motor += 0.5 * series(turns(110.0 * 1.006, seconds, 1), falling(8, 5.0, {2: 3}), rnd, 0.6)
    gear = series(phase * 7, [1, 0.35, 0.12], rnd) * (1 + 0.25 * np.sin(TAU * phase / 11))
    clatter = drive(level(mix((level(links), 0), (level(pins), -12)), 0.2), 2.2)
    out = mix((level(clatter), 0), (level(ring_high(rolling, 120)), -5), (level(motor), -1), (level(gear), -16))
    return ring_eq(out, [(50, -10), (110, -2), (300, 0), (3000, 0), (6000, -7), (12000, -20)])


def RobotGiantLoop(v, rnd):
    """Giant walker, 4 s: 147 firings of a slow engine (36.75 a second, every third one stronger), each kicking the steel
    body's resonances between 74 and 900 Hz so it is heard on small speakers too; the hydraulic pump's whine at 294 Hz
    sags under four long strokes, and oil hisses through the valves with each of them (steam recordings, dulled)."""
    seconds, firings = 4.0, 147
    beats = []
    for k in range(firings):
        weight = (1.0, 0.72, 0.82)[k % 3] * rnd.uniform(0.88, 1.08)
        kick = noise(0.012, rnd) * decay(0.012, 0.003) + 0.9 * decay(0.012, 0.0025)
        beats.append((kick * weight, 0, (k + 0.5) * seconds / firings))
    beats = ring_place(seconds, beats)
    body = sum(ring_band(beats, f, q) * db(g) for f, q, g in
               ((74, 3.0, 2), (147, 4.0, 5), (232, 4.5, 5), (345, 5.0, 4.5), (540, 5.0, 4), (880, 4.0, 1), (1500, 2.0, -4)))
    body = drive(level(body, 0.35), 1.8)
    strokes = [(0.10, 0.75, 1.0), (1.14, 0.62, 0.7), (2.08, 0.80, 0.9), (3.12, 0.60, 0.75)]
    load = np.zeros(n_of(seconds))
    hiss = []
    for number, (at, length, force) in enumerate(strokes):
        bow = np.sin(np.pi * np.linspace(0, 1, n_of(length)) ** 0.8) ** 1.3 * force
        load += ring_place(seconds, [(bow, 0, at)])
        valve = trim(source(STEAM % (1 + number % 3)), -30)
        valve = pitch(valve, -9 - rnd.uniform(0, 3))[:n_of(length + 0.25)]
        valve = fade(lowpass(highpass(valve, 500), 3600), 0.12, 0.35)
        hiss.append((level(valve), to_db(force), at + 0.05))
    hiss = ring_place(seconds, hiss)
    pump_phase = turns(D4 * (1 - 0.045 * load + 0.004 * drift(seconds, rnd, 1.5)), seconds, 1)
    pump = series(pump_phase, falling(8, 5.5, {2: 3, 3: 2, 5: 2}), rnd) * (0.38 + 0.62 * load) * (1 + 0.12 * np.sin(TAU * pump_phase / 9))
    oil = shaped_noise(seconds, rnd, [(150, -20), (500, -3), (1100, 0), (2400, -5), (6000, -22), (14000, -45)]) * (0.25 + 0.75 * load)
    out = mix((level(body), 0), (level(pump), -6.5), (level(oil), -12), (level(hiss), -15))
    return ring_eq(out, [(30, -9), (60, -4), (120, -1), (250, 0), (5000, -2), (10000, -14)])


def RobotToolLoop(v, rnd):
    """Drill head on rock, 3 s: rock breaking (a granulated rockfall and single stones) beaten by 15 cutters a second, the
    head's gear growl at 110 Hz with chatter, and the drill string ringing dully in the noise."""
    seconds, rate = 3.0, 15
    t = times(seconds)
    bite_phase = rate * t + 0.10 * drift(seconds, rnd, 3.0)
    bite = 0.42 + 0.58 * (0.5 + 0.5 * np.cos(TAU * bite_phase)) ** 1.6
    uneven = 0.8 + 0.2 * drift(seconds, rnd, 7.0)
    rock = ring_grains(source(ROCKFALL), seconds, rnd, 0.07, 90, 4) * bite * uneven
    stones = ring_place(seconds, [(hit("rubberduck_100b/sfx100v2_stones_0%d.ogg" % rnd.integers(1, 4), 0.09, rnd.uniform(-9, -3)),
                                   rnd.uniform(-10, 0), k * seconds / 40 + rnd.uniform(-0.02, 0.02)) for k in range(40)])
    grit = shaped_noise(seconds, rnd, [(250, -22), (900, -4), (2200, 0), (4500, -7), (9000, -24), (16000, -45)]) * bite ** 1.5
    phase = turns(110.0 * (1 + 0.012 * drift(seconds, rnd, 4.0)), seconds, 1)
    growl = series(phase, falling(16, 3.5, {2: 2, 3: 3, 4: 2}), rnd, 0.5) * (0.6 + 0.4 * bite) * (1 + 0.2 * drift(seconds, rnd, 12.0))
    pipe = noise(seconds, rnd, "pink") * bite
    pipe = ring_band(pipe, 415, 9) + 0.8 * ring_band(pipe, 690, 10) + 0.6 * ring_band(pipe, 1130, 10)
    rock, stones = drive(level(rock), 1.6), drive(level(stones), 1.6)
    out = mix((level(rock), 0), (level(stones), -7), (level(grit), -8), (level(drive(growl, 1.5)), -4), (level(pipe), -8))
    return ring_eq(out, [(60, -14), (130, -3), (300, 0), (3500, 0), (7000, -9), (14000, -24)])


def RobotBoxLoop(v, rnd):
    """The box beside a robot, 2.4 s: a small five-blade fan (220 Hz, mostly air) in a tin case, and the lid's geared motor
    (330 Hz) breathing slowly up and down twice, with a trace of case buzz."""
    seconds = 2.4
    tone, chop = rotors(A3, seconds, rnd, 1, 0, 5, falling(6, 7.0, {2: 1}), 1.0, 0.10, 0.003)
    air = shaped_noise(seconds, rnd, [(120, -20), (350, -4), (800, 0), (1700, -5), (3500, -15), (9000, -36), (16000, -54)])
    air *= 0.8 + 0.2 * chop
    air = air + 0.6 * ring_band(air, 640, 5) + 0.4 * ring_band(air, 1420, 6)
    sway = 0.5 - 0.5 * np.cos(TAU * 2 * times(seconds) / seconds)
    lid_phase = turns(330.0 * (1 + 0.05 * (sway - 0.5)), seconds, 1)
    lid = series(lid_phase, (1, 0.4, 0.45, 0.15, 0.15), rnd) * (0.35 + 0.65 * sway) * (1 - 0.3 * (0.5 + 0.5 * np.sin(TAU * lid_phase / 9)))
    buzz = ring_band(np.maximum(series(turns(110.0, seconds, 1), [1]), 0) ** 6 * noise(seconds, rnd), 1900, 2.5)
    return mix((level(air), 0), (level(tone), -5), (level(lid), -5), (level(buzz), -19))


# ------------------------------------------------------------------ robots: feet


def RobotStepLight(v, rnd):
    """Foot of the small walker: the rubber-shod metal tip ticks (the first contact of a recorded metal step), the thin leg
    rings for a few milliseconds, a short soft thud goes into the ground, grains of grit settle."""
    tick = hit(STEPS % (1, 14, 13)[v], 0.030, (6, 7, 4)[v], out=0.014)
    tone = (205, 232, 188)[v]
    thud = osc(glide(0.06, tone * 2.2, tone, 0.3), 0.06) * decay(0.06, 0.0085)
    d = (1.0, 1.09, 0.93)[v]
    leg = modal(0.12, [(1180 * d, 0.013, 1), (1930 * d, 0.009, 0.7), (3080 * d, 0.005, 0.4)], strike=noise(0.002, rnd))
    grit = fade(hit("rubberduck_100b/sfx100v2_stones_0%d.ogg" % (v + 1), 0.13, (-6, -4, -7)[v]), 0.004, 0.09)
    out = mix((tick, 0), (thud, -7), (leg / np.abs(leg).max(), -9), (grit, -15, 0.012))
    return fade(shelf(lowpass(out, 6500), 2800, -3), 0, 0.05)


def RobotStepHeavy(v, rnd):
    """Foot of the giant: the sole slams (a recorded slam, low), the ground gives (a thump falling from 100 to 47 Hz, with
    a harder one at 200 Hz and the sole plate's knock around 450 Hz above it for small speakers), stones crunch, and right
    after it the leg's hydraulics let off a dull hiss as they take the load."""
    slam = hit("rubberduck_100a/slam_0%d.ogg" % (3, 1, 7)[v], 0.36, (-4, -7, -5)[v], out=0.2)
    steel = hit(("rubberduck_100a/metal_09.ogg", "rubberduck_100a/metal_07.ogg", "rubberduck_100a/metal_03.ogg")[v], 0.3, (-4, -2, -5)[v], out=0.2)
    ground = hit("oga_impact/qubodupImpact/qubodupImpactStone.flac", 0.25, (-3, -5, -1)[v], out=0.12)
    low = osc(glide(0.34, 100 + 8 * v, 47, 0.4), 0.34) * decay(0.34, 0.050)
    mid = osc(glide(0.16, 360, 195 + 14 * v, 0.4), 0.16) * decay(0.16, 0.026)
    d = (1.0, 1.12, 0.91)[v]
    plate = modal(0.2, [(440 * d, 0.024, 1), (705 * d, 0.017, 0.8), (1130 * d, 0.011, 0.5), (1720 * d, 0.007, 0.3)], strike=noise(0.004, rnd))
    crunch = trim(source(ROCKFALL), -40)
    at = (0.6, 1.5, 2.4)[v]
    crunch = fade(pitch(cut(crunch, at, at + 0.2), -3), 0.006, 0.16)
    hiss = pitch(trim(source(STEAM % (v + 1)), -30), -8)[:n_of(0.38)]
    hiss = fade(lowpass(highpass(hiss, 900), 4600), 0.05, 0.27)
    out = mix((slam, 0), (steel, -5), (ground, -3), (drive(low, 1.8), -7), (drive(mid, 2.0), -4),
              (plate / np.abs(plate).max(), -4), (crunch / np.abs(crunch).max(), -8, 0.01))
    blow = 0.25 + 0.75 * 0.5 ** (np.maximum(times(len(out) / SR) - 0.015, 0) / 0.045)      # the hit leads, its rattle follows
    out = mix((level(out * blow), 0), (level(hiss), -11, 0.075))
    out = reverb(out, rnd, 0.35, 0.16, 0.3)
    return fade(fit(shelf(out, 6000, -4), 0.52), 0, 0.2)


# ------------------------------------------------------------------ robots: signals


def spin(seconds, start, end, rnd, curve=1.0):
    """A small traction motor changing speed: harmonics on a gliding pitch, gear breath following it."""
    freq = glide(seconds, start, end, curve)
    phase = turns(freq, seconds)
    tone = series(phase, falling(7, 5.0, {2: 2, 3: 2}), rnd, 0.6) * (1 - 0.25 * (0.5 + 0.5 * np.sin(TAU * phase / 7)))
    air = sweep(noise(seconds, rnd), "band", freq * 5, 1.2, 12)
    speed = (freq / max(start, end)) ** 0.8
    return (level(tone) + level(air) * db(-9)) * speed


def RobotStart(v, rnd):
    """Set to work: the voice says yes (A4 slides to D5, then A5) while the drive runs up to 294 Hz beneath it."""
    say = voice(0.5, [(0.0, 0.10, D5, -4, -2), (0.115, 0.20, A5, -5, 0)], rnd)
    motor = fade(spin(0.55, 95, D4, rnd, 0.7), 0.02, 0.22)
    relay = hit("rubberduck_100a/switch_01.ogg", 0.05, -3)
    return mix((level(say), 0), (level(motor), -6, 0.02), (relay * 0.35, 0))


def RobotStop(v, rnd):
    """Stopped: the drive runs down from 294 Hz, the voice drops from A4 to D4, a brake pad settles."""
    motor = fade(spin(0.5, D4, 80, rnd, 0.9), 0.004, 0.25)
    say = voice(0.5, [(0.03, 0.12, A4, 2, -2), (0.17, 0.24, D4, 4, 0)], rnd, vowel=(500, 1200))
    brake = hit(STEPS % 9, 0.12, -4)
    return mix((level(say), 0), (level(motor), -6), (brake * 0.2, 0, 0.40))


def RobotFull(v, rnd):
    """Box full: a call in two tones like someone calling across a yard (A5, then F#5 held), the head nodding with each
    (a small servo), the tin box answering."""
    say = voice(0.7, [(0.0, 0.17, A5, -3, -1), (0.20, 0.38, FIS5, 1.5, 0)], rnd, vowel=(750, 1700))
    tin = modal(0.25, [(FIS4 * 1.5, 0.030, 1), (1370, 0.022, 0.5), (2210, 0.014, 0.25)], strike=noise(0.003, rnd))
    nod = servo(0.13, 180, 330, rnd, 0.04, 0.05)
    out = mix((level(say), 0), (level(nod), -10, 0.01), (level(nod), -11, 0.21), (tin / np.abs(tin).max() * 0.45, 0), (tin / np.abs(tin).max() * 0.28, 0, 0.20))
    return fade(fit(reverb(out, rnd, 0.3, 0.12, 0.6), 0.78), 0, 0.12)


def RobotFinished(v, rnd):
    """Job done: three rising tones (D5, F#5, A5), the last held and proud, the head lifting with them (small
    servo, rising too), a small ring of the case on each."""
    notes = [(0.0, 0.13, D5, -3, -2), (0.15, 0.13, FIS5, -3, -1.5), (0.30, 0.42, A5, -4, 0)]
    say = voice(0.8, notes, rnd)
    rings = mix(*[(modal(0.3, [(h * 2, 0.045, 1), (h * 3.01, 0.025, 0.4)], strike=noise(0.002, rnd)), g - 3, at)
                  for (at, _, h, _, g) in notes])
    nods = mix(*[(servo(length + 0.02, 200, top, rnd, 0.04, 0.05), 0, at) for at, length, top in ((0.0, 0.10, 294), (0.15, 0.10, 370), (0.30, 0.20, 440))])
    out = mix((level(say), 0), (level(nods), -10), (rings / np.abs(rings).max() * 0.24, 0))
    return fade(fit(reverb(out, rnd, 0.35, 0.14, 0.6), 0.95), 0, 0.15)


def RobotDeploy(v, rnd):
    """Unfolding, 2.3 s: the transport latch springs open, the legs' two big servos swing out (E4) with a breath of oil
    pressure, the joints lock, the arm follows quicker and higher (B4), second lock, the head turns there and back in two
    short trims, then the voice wakes up: D5, A5, B5, A5."""
    latch = hit("kenney_rpg/OGG/metalLatch.ogg", 0.2, -5)
    clunk = hit("rubberduck_100a/slam_05.ogg", 0.25, -1)
    lock = hit("rubberduck_100a/metal_06.ogg", 0.25, -2, out=0.15)
    thump = osc(glide(0.14, 280, 160, 0.4), 0.14) * decay(0.14, 0.022)
    legs = mix((servo(0.47, 110, 330, rnd, 0.14, 0.11, 0.08, 0.5), 0), (servo(0.42, 118, 342, rnd, 0.14, 0.11, 0.08, 0.5), -3, 0.04))
    arm = servo(0.33, 200, 494, rnd, 0.09, 0.09, 0.06)
    head = servo(0.15, 300, 659, rnd, 0.04, 0.05)
    back = servo(0.12, 300, 587, rnd, 0.03, 0.05)
    oil = pitch(trim(source(STEAM % 2), -30), -7)[:n_of(0.45)]
    oil = fade(lowpass(highpass(oil, 700), 4500), 0.05, 0.3)
    say = voice(0.62, [(0.0, 0.10, D5, -5, -3), (0.12, 0.10, A5, -4, -1), (0.24, 0.10, B5, -2, -1), (0.35, 0.24, A5, 2, 0)], rnd)
    out = mix((latch, -2), (clunk, -6), (level(legs), -2, 0.07), (level(oil), -15, 0.10),
              (lock, -3, 0.60), (clunk, -8, 0.605), (thump, -6, 0.60), (level(arm), -3, 0.68),
              (lock, -5, 1.07), (clunk, -8, 1.075), (thump, -8, 1.07),
              (level(head), -5, 1.20), (level(back), -7, 1.39), (level(say), -1, 1.60))
    out = reverb(out, rnd, 0.4, 0.10, 0.5)
    return fade(fit(out, 2.35), 0, 0.15)


# ------------------------------------------------------------------ drones: loops


def DroneMiningLoop(v, rnd):
    """Four small two-blade rotors, 3 s: blade tone at 294 Hz, the rotors a few cents apart so they beat softly, harmonics
    falling early so nothing pierces; the blades chop a thin layer of air; far back the motors' own whine."""
    seconds = 3.0
    tone, chop = rotors(D4, seconds, rnd, 4, 7.0, 2, falling(14, 4.0, {1: -3, 2: 1.5, 3: 1.5}), 0.3, 0.16, 0.005)
    air = shaped_noise(seconds, rnd, [(250, -20), (700, -5), (1600, 0), (3200, -4), (6000, -14), (11000, -32), (16000, -50)])
    air *= 0.35 + 1.3 * chop
    whine = sum(series(turns(D4 * 3.5 * c * (1 + 0.003 * drift(seconds, rnd, 2)), seconds, 1), [1, 0.15], rnd) for c in (0.995, 1.004))
    out = mix((level(tone), 0), (level(air), -9), (level(whine), -22))
    return ring_eq(out, [(100, -14), (280, -1), (600, 0), (2600, 0), (4500, -7), (8000, -18)])


def DroneCollectorLoop(v, rnd):
    """Collection drone, 3 s: four mid-size three-blade rotors at 220 Hz with a slow buffet, and the cargo cage below them
    rattling in their vibration: small recorded metal ticks and the cage bars' dull ring, never quite regular."""
    seconds = 3.0
    tone, chop = rotors(A3, seconds, rnd, 4, 8.0, 3, falling(12, 5.5, {2: 2, 4: 1}), 0.6, 0.22, 0.006)
    buffet = 1 + 0.14 * np.sin(TAU * 5 * times(seconds) + 0.8 * drift(seconds, rnd, 2))
    air = shaped_noise(seconds, rnd, [(150, -16), (450, -2), (1100, 0), (2600, -6), (6000, -18), (12000, -38), (16000, -50)])
    air *= 0.5 + 1.0 * chop
    ticks, bars = [], []
    names = ["rubberduck_100b/sfx100v2_metal_06.ogg", "oga_wood_metal/wood_and_metal_vol.2/metal3.aif",
             "oga_wood_metal/wood_and_metal_vol.2/metal7.aif", "kenney_rpg/OGG/metalClick.ogg"]
    for k in range(42):
        at = (k + rnd.uniform(-0.33, 0.33)) * seconds / 42
        ticks.append((hit(names[rnd.integers(0, 4)], 0.055, rnd.uniform(-10, -4), out=0.04), rnd.uniform(-11, 0), at))
        d = rnd.choice([0.92, 1.0, 1.07, 1.21])
        bars.append((modal(0.07, [(610 * d, 0.012, 1), (980 * d, 0.009, 0.7), (1530 * d, 0.006, 0.4)], strike=noise(0.002, rnd)),
                     rnd.uniform(-9, 0), at + 0.002))
    ticks, bars = drive(level(ring_place(seconds, ticks)), 2.5), drive(level(ring_place(seconds, bars)), 1.8)
    out = mix((level(tone * buffet), 0), (level(air * buffet), -7), (level(ring_low(ticks, 4500)), -5.5), (level(bars), -5.5))
    return ring_eq(out, [(80, -12), (200, 0), (2500, 0), (5000, -6), (10000, -20)])


def DroneCourierLoop(v, rnd):
    """Courier drone, 3 s: two pairs of large ducted fans, blade tone at 147 Hz, close in pitch and evenly driven so the tone
    is steady; the ducts ring around 420 and 980 Hz; a broad stream of air carries it far."""
    seconds = 3.0
    tone, chop = rotors(D3, seconds, rnd, 4, 3.0, 6, falling(16, 4.5, {1: 0, 2: 2, 3: 2, 4: 1}), 1.0, 0.06, 0.002,
                        strengths=(1.0, 0.3, 0.2, 0.15))
    tone = tone + 0.6 * ring_band(tone, 430, 3) + 0.3 * ring_band(tone, 980, 3)
    air = shaped_noise(seconds, rnd, [(80, -18), (250, -3), (600, 0), (1400, -5), (3000, -12), (7000, -26), (14000, -46)])
    air = air + 0.8 * ring_band(air, 430, 4) + 0.5 * ring_band(air, 980, 4)
    air *= 0.75 + 0.5 * chop
    drive_ = series(turns(D3 * 9 * (1 + 0.001 * drift(seconds, rnd, 1)), seconds, 1), [1, 0.2], rnd)
    out = mix((level(tone), 0), (level(air), -2.5), (level(drive_), -25))
    return ring_eq(out, [(60, -12), (140, -1), (300, 0), (3000, 0), (6000, -7), (12000, -20)])


def DroneBeamLoop(v, rnd):
    """Cutting beam, 2.5 s: a thin humming thread (440 Hz with its strength in the 2nd to 5th harmonic, two reeds beating),
    fluttered 55 times a second, wrapped in fizz and fine recorded sparks, with rock searing quietly at its foot."""
    seconds = 2.5
    t = times(seconds)
    flutter = 1 - 0.35 * (0.5 + 0.5 * np.sin(TAU * (snap(55, seconds) * t + 0.15 * drift(seconds, rnd, 4))))
    thread = np.zeros(len(t))
    for ratio, share in ((1.0, 1.0), (1.0045, 0.8), (0.5, 0.25)):
        phase = turns(A4 * ratio * (1 + 0.003 * drift(seconds, rnd, 3)), seconds, 1)
        thread += share * series(phase, (0.45, 1.0, 0.8, 0.5, 0.42, 0.2, 0.14, 0.08), rnd)
    thread *= flutter
    sparkle = np.abs(noise(seconds, rnd))
    sparkle = ring_low(sparkle, 45)
    sparkle = np.clip(sparkle / sparkle.mean(), 0, 3) ** 1.6
    fizz = shaped_noise(seconds, rnd, [(500, -34), (1500, -12), (3000, 0), (5500, -2), (8000, -12), (13000, -32)]) * sparkle * (0.6 + 0.4 * flutter)
    snaps = ring_grains(source("oga_electricity/snaploop.wav"), seconds, rnd, 0.05, 45, 3)
    snaps = drive(level(ring_low(ring_high(snaps, 1200), 5200)), 2.5)
    sear = shaped_noise(seconds, rnd, [(200, -26), (500, -4), (900, 0), (1800, -8), (4000, -24), (12000, -50)]) * (0.8 + 0.2 * drift(seconds, rnd, 6))
    out = mix((level(thread), 0), (level(fizz), -6), (level(snaps), -11), (level(sear), -9))
    return ring_eq(out, [(150, -14), (400, 0), (3500, 0), (7000, -6), (12000, -20)])


# ------------------------------------------------------------------ drones: dock and launch


def _propellers(seconds, freq, rnd):
    """Rotors of any drone on the move between standstill and flight (freq = blade tone over time, 220 Hz in flight)."""
    tone, chop = rotors(freq, seconds, rnd, 4, 9.0, 3, falling(10, 5.0, {2: 2, 3: 1}), 0.6, 0.2, ring=False)
    air = noise(seconds, rnd, "pink") * (0.4 + 1.2 * chop)
    air = sweep(air, "band", freq * 4.5, 0.6, 12)
    speed = freq / 220.0
    return (level(tone) + level(air) * db(-5)) * speed ** 1.3


def DroneDock(v, rnd):
    """Docking: the rotors run down from their flight tone (220 Hz) and the dock's clamp closes: jaw, body, a small lock."""
    seconds = 0.62
    freq = 220.0 * (1 - (1 - (0.30, 0.34)[v]) * np.linspace(0, 1, n_of(seconds)) ** (0.8, 0.95)[v])
    blades = fade(_propellers(seconds, freq, rnd), 0.004, 0.40)
    at = (0.40, 0.37)[v]
    jaw = hit(("rubberduck_100a/slam_05.ogg", "rubberduck_100a/slam_04.ogg")[v], 0.24, (-2, 1)[v], out=0.16)
    steel = hit(("rubberduck_100a/metal_06.ogg", "rubberduck_100a/metal_03.ogg")[v], 0.24, (-1, 0)[v], out=0.18)
    body = osc(glide(0.13, 290, 165, 0.4), 0.13) * decay(0.13, 0.022)
    lock = hit("kenney_rpg/OGG/metalLatch.ogg", 0.10, (-5, -3)[v])
    out = mix((level(blades), 0), (jaw, 1, at), (steel, -3, at + 0.004), (body, -2, at), (lock, -8, at + (0.11, 0.14)[v]))
    return fade(fit(reverb(out, rnd, 0.25, 0.10, 0.5), 0.78), 0, 0.14)


def DroneLaunch(v, rnd):
    """Launch: the lock clicks and the clamp springs open at once, the rotors run up to their flight tone (220 Hz) and hand
    over to the loop."""
    seconds = 0.82
    freq = 220.0 * ((0.30, 0.26)[v] + (1 - (0.30, 0.26)[v]) * np.sin(np.pi / 2 * np.clip(np.linspace(0, 1.45, n_of(seconds)), 0, 1)) ** (0.9, 1.15)[v])
    blades = fade(_propellers(seconds, freq, rnd), 0.03, 0.27)
    lock = hit("kenney_rpg/OGG/metalLatch.ogg", 0.12, (-3, -5)[v])
    jaw = hit(("rubberduck_100a/slam_04.ogg", "rubberduck_100a/slam_05.ogg")[v], 0.2, (2, 1)[v], out=0.14)
    body = osc(glide(0.10, 200, 300, 0.6), 0.10) * decay(0.10, 0.020)
    return mix((level(blades), 0), (lock, -3), (jaw, -2), (body, -5))
