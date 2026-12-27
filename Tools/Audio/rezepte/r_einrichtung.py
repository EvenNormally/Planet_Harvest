"""Planet Harvest · sound recipes: furniture of a player's base. Trampoline, doors and gates of the building kit, and the two
games tables (air hockey, table football). The tables are small, near and dry; their flourishes play on toy bars in D major."""
import rezepte.h_ui as ui
from rezepte.h_koerper import *
from rezepte.h_ereignis import smooth
from rezepte.h_aktion import around

SPRING = "rubberduck_100a/spring_0%d.ogg"
IRON = "oga_metal_impact/%s.wav"


def _taps(seconds, rnd, when, make):
    """Puts a freshly made small hit at every (time, level) of `when`."""
    out = np.zeros(n_of(seconds))
    for at, level in when:
        x = make() * db(level)
        k = int(at * SR)
        x = x[:len(out) - k]
        out[k:k + len(x)] += x
    return out


# ------------------------------------------------------------------ trampoline


def TrampolineBounce(v, rnd):
    """The mat gives (a dull thump), its tone is flung up and swings itself out; around it the steel springs jingle."""
    seconds = 0.8
    t = times(seconds)
    base = (138, 152, 126)[v]
    swing = (8.5, 9.6, 7.8)[v]
    semis = 12 * smooth(t / 0.16) - 6 * np.exp(-t / 0.03) + 4.2 * np.exp(-t / 0.20) * np.sin(2 * np.pi * swing * t)
    phase = 2 * np.pi * np.cumsum(base * 2 ** (semis / 12)) / SR
    bend = np.exp(-t / 0.18)
    tone = np.sin(phase) + 0.55 * np.sin(2 * phase + 0.8 * bend * np.sin(phase)) + 0.35 * bend * np.sin(3 * phase) + 0.22 * bend * np.sin(5 * phase)
    tone = tone * smooth(t / 0.008) * decay(seconds, 0.12)
    mat = osc(glide(0.2, 170, 72, 0.4), 0.2) * decay(0.2, 0.030) * np.minimum(times(0.2) / 0.0015, 1)
    slap = lowpass(noise(0.1, rnd, "pink") * decay(0.1, 0.010), 1500)
    jingle = highpass(strike(SPRING % (6, 4, 6)[v], 0.5, (-1, 1, 3)[v], out=0.6), 900)
    wires = modal(0.6, [(f * rnd.uniform(0.97, 1.03), h, a) for f, h, a in ((1420, 0.07, 1), (2130, 0.06, 0.8), (2790, 0.05, 0.6), (3650, 0.035, 0.5))],
                  strike=clicks(0.09, rnd, 420) * decay(0.09, 0.03))
    x = blend((fade(tone, 0, 0.25), -18), (fade(mat, 0, 0.06), -31), (slap, -28), (jingle, -22, 0.006), (fade(wires, 0, 0.2), -25, 0.01))
    return fade(fit(reverb(x, rnd, 0.3, 0.08, bright=0.4, size=0.6), 0.85), 0, 0.2)


# ------------------------------------------------------------------ doors


def _rail(seconds, travel, rnd, start=1500.0):
    """The leaf on its rail: rollers rumble in the hollow steel with the speed, tick over the joints, the bearings hiss."""
    t = times(seconds)
    u = np.clip(t / travel, 0, 1)
    speed = np.minimum(smooth(u / 0.30), smooth((1 - u) / 0.22))
    roll = shaped_noise(seconds, rnd, [(70, -18), (160, -4), (330, 0), (700, -3), (1500, -12), (4000, -30)])
    way = np.cumsum(speed) / SR
    roll = roll * (1 + 0.45 * np.sin(2 * np.pi * 52 * way)) * speed
    hiss = sweep(noise(seconds, rnd, "pink"), "band", start * (0.6 + 0.8 * speed), q=1.2) * speed ** 1.5
    joints = np.zeros(len(t))
    for k in range(1, 5):
        at = int(np.searchsorted(way, k * way[-1] / 5))
        tick = plate(0.05, rnd, [(640, 0.006, 1), (1310, 0.004, 0.8), (2480, 0.003, 0.5)]) * rnd.uniform(0.6, 1)
        joints[at:at + len(tick)] += tick[:len(joints) - at]
    return blend((roll, -20), (hiss, -26), (joints, -24))


def KitDoorOpen(v, rnd):
    """The latch lets go, the leaf runs up, rolls, and is caught by a rubber stop."""
    travel = 0.40 + 0.03 * v
    latch = lowpass(strike(RPG + "metalLatch.ogg", 0.07, -5 - 2 * v, out=0.7), 4500)
    stop = modal(0.14, [(124 + 8 * v, 0.022, 1), (262, 0.015, 0.7), (540, 0.007, 0.4)], strike=noise(0.006, rnd, "pink"))
    x = blend((_rail(0.5, travel, rnd, 1500 + 200 * v), -20), (latch, -24), (fade(stop, 0, 0.05), -36, travel - 0.03))
    return fade(fit(reverb(x, rnd, 0.25, 0.09, bright=0.4, size=0.5), 0.60), 0, 0.09)


def KitDoorClose(v, rnd):
    """The leaf rolls back, meets the frame, and the latch falls in: a full clack with a steel body."""
    travel = 0.35 + 0.03 * v
    body = modal(0.2, [(112 + 9 * v, 0.030, 1), (218, 0.024, 0.8), (436, 0.014, 0.6), (905, 0.007, 0.35)], strike=noise(0.005, rnd, "pink"))
    latch = lowpass(strike(RPG + "metalLatch.ogg", 0.10, -3 - 2 * v, out=0.7), 6000)
    bolt = plate(0.09, rnd, [(720, 0.010, 1), (1560, 0.007, 0.8), (2900, 0.004, 0.5)])
    x = blend((_rail(0.46, travel, rnd, 1350 + 200 * v), -22), (drive(normalize(fade(body, 0, 0.06), 0), 1.5), -22, travel - 0.02), (bolt, -18, travel + 0.004),
              (latch, -18, travel + 0.022))
    return fade(fit(reverb(x, rnd, 0.25, 0.09, bright=0.45, size=0.5), 0.66), 0, 0.10)


def _groan(v, rnd, seconds):
    """Dry hinges: a recorded creak brought down to the weight of a gate."""
    x = pitch(source(RPG + ("creak1.ogg", "creak2.ogg")[v]), -9 - 2 * v)
    x = trim(x, -26)
    return lowpass(fade(fit(x, seconds), 0.03, seconds * 0.4), 2400)


def _sheet(seconds, rnd, size=1.0, half=0.16):
    """Big thin sheet of metal, struck: many crowded low modes, the upper ones gone quickly."""
    modes = []
    for k in range(26):
        f = 88 / size * (1 + 0.62 * k) * rnd.uniform(0.95, 1.05)
        modes.append((f, half / (1 + 0.09 * k), rnd.uniform(0.4, 1) / (1 + 0.02 * k)))
    return fade(modal(seconds, modes, strike=noise(0.004, rnd)), 0, seconds * 0.4)


def _hum(x, tones):
    """Noise through the first modes of a big sheet (narrow bands)."""
    return sum(bandpass(x, f, q=9) for f in tones)


def KitGateOpen(v, rnd):
    """The bar is lifted, two leaves swing out: hinges groan a little, the sheets wobble in the draught and knock at the end."""
    seconds = 0.95
    t = times(seconds)
    bar = lowpass(strike("rubberduck_100a/metal_0%d.ogg" % (3, 6)[v], 0.16, -2, out=0.7), 3500)
    swing = smooth(t / 0.18) * smooth((0.74 - t) / 0.30)
    wobble = _hum(noise(seconds, rnd, "pink"), (92, 141, 208, 297, 410)) * (1 + 0.7 * np.sin(2 * np.pi * (10.5 + v) * t)) * swing
    draught = sweep(noise(seconds, rnd, "pink"), "band", 320 + 500 * swing, q=0.8) * swing
    knock = _sheet(0.3, rnd, 1.0, 0.05)
    x = blend((bar, -20), (_groan(v, rnd, 0.55), -20, 0.06), (wobble, -26), (draught, -28), (lowpass(knock, 1800), -22, 0.66))
    return fade(fit(reverb(x, rnd, 0.45, 0.12, bright=0.4, size=0.8), 1.0), 0, 0.2)


def KitGateClose(v, rnd):
    """A push lets the leaves go, they swing in and meet, the second a moment after the first, then the bar drops."""
    seconds, meet = 0.40, 0.30 + 0.03 * v
    t = times(seconds)
    swing = smooth(t / 0.16) * smooth((meet + 0.04 - t) / 0.06)
    draught = sweep(noise(seconds, rnd, "pink"), "band", 300 + 700 * smooth(t / meet), q=0.8) * swing
    wobble = _hum(noise(seconds, rnd, "pink"), (97, 150, 221, 305)) * swing
    first = blend((_sheet(0.6, rnd, 1.0, 0.13), -17), (pitch(strike(IRON % "thud2", 0.3, 0, out=0.7), -4), -20))
    second = blend((_sheet(0.6, rnd, 0.86, 0.12), -17), (pitch(strike(IRON % "thud3", 0.3, 0, out=0.7), -3), -20))
    bar = lowpass(strike("rubberduck_100a/metal_0%d.ogg" % (9, 7)[v], 0.22, -1, out=0.7), 3000)
    push = lowpass(strike(RPG + "metalClick.ogg", 0.05, -6 - v, out=0.7), 3500)
    x = blend((push, -27), (draught, -32), (wobble, -34), (_groan(v, rnd, 0.28), -30, 0.02), (first, -17, meet), (second, -18.5, meet + 0.045 + 0.02 * v),
              (bar, -23, meet + 0.21))
    return fade(fit(reverb(lowpass(x, 6500), rnd, 0.5, 0.14, bright=0.45, size=0.9), 1.1), 0, 0.3)


# ------------------------------------------------------------------ games tables


def _knock(rnd, modes, seconds=0.12, tick=0.0012, spread=0.05, hold=1.0):
    """Small hard thing against a small hard thing: a handful of very short modes; the spot that was hit changes their shares."""
    spot = [(f * rnd.uniform(1 - spread, 1 + spread), h * hold, a * rnd.uniform(0.55, 1)) for f, h, a in modes]
    return fade(modal(seconds, spot, strike=noise(tick, rnd)), 0, seconds * 0.4)


def _board(rnd, hertz=190, half=0.012, seconds=0.1):
    """The table's hollow box answering from below."""
    return fade(modal(seconds, [(hertz * rnd.uniform(0.95, 1.05), half, 1), (hertz * 1.83, half * 0.7, 0.6), (hertz * 2.9, half * 0.4, 0.3)],
                      strike=noise(0.003, rnd, "pink")), 0, 0.04)


def HockeyMallet(v, rnd):
    """Hard plastic on hard plastic: a bright clack, the mallet's hollow cap below it, a trace of the table."""
    clack = _knock(rnd, [(1780, 0.0065, 1), (2650, 0.005, 0.9), (3900, 0.0035, 0.7), (5600, 0.0025, 0.5)])
    cap = _knock(rnd, [(760, 0.009, 1), (1190, 0.007, 0.7)])
    x = blend((clack, -18), (cap, -25), (_board(rnd, 210), -37))
    return lowpass(x, 9000)


def HockeyWall(v, rnd):
    """The puck off the rail: shorter, duller, more table."""
    tock = _knock(rnd, [(860, 0.0055, 1), (1420, 0.004, 0.8), (2250, 0.0026, 0.45)], 0.09)
    return lowpass(blend((tock, -19), (_board(rnd, 235, 0.009), -26)), 4200)


def HockeyAir(v, rnd):
    """Hundreds of small holes breathe evenly; the blower hums under the table with a whole number of periods."""
    seconds = 3.2
    air = loopable(shaped_noise(seconds + 0.6, rnd, [(100, -24), (300, -12), (900, -3), (2200, 0), (4500, -3), (8000, -10), (15000, -26)]), 0.6)
    box = loopable(shaped_noise(seconds + 0.6, rnd, [(60, -14), (140, -2), (260, 0), (500, -8), (1200, -26)]), 0.6)
    hum = partials(snap(118, seconds), seconds, [0.8, 1.0, 0.45, 0.5, 0.2, 0.22, 0.08], rnd=rnd)
    fan = partials(snap(826, seconds), seconds, [1.0, 0.3], rnd=rnd) * (1 + 0.2 * np.sin(2 * np.pi * snap(2.5, seconds) * times(seconds)))
    return blend((air, -22), (box, -33), (hum, -31), (fan, -39))


def FoosballKick(v, rnd):
    """The figure's foot meets the ball, tack; the steel rod shivers in its bearings for a tenth of a second."""
    tack = _knock(rnd, [(1150, 0.006, 1), (1980, 0.0045, 0.9), (3100, 0.003, 0.6)], 0.1)
    beats = [(0.022 + rnd.uniform(0, 0.006), -3), (0.052 + rnd.uniform(-0.006, 0.008), -7), (0.088 + rnd.uniform(-0.01, 0.01), -10), (0.125 + rnd.uniform(-0.01, 0.015), -15)]
    rattle = _taps(0.22, rnd, beats, lambda: _knock(rnd, [(1650, 0.010, 1), (2740, 0.008, 0.8), (4350, 0.005, 0.5)], 0.06, 0.0008, 0.03))
    x = blend((tack, -18), (_board(rnd, 175), -27), (rattle, -20.5))
    return fade(lowpass(x, 7500), 0, 0.05)


def FoosballBounce(v, rnd):
    """The small ball off the wooden rail: tock."""
    tock = _knock(rnd, [(980, 0.008, 1), (1730, 0.0055, 0.6), (2600, 0.003, 0.3)], 0.1, 0.0016, 0.07)
    return lowpass(blend((tock, -19), (_board(rnd, 260, 0.010), -27)), 4000)


def FoosballRoll(v, rnd):
    """A hard ball rolling: the board's grain under it as a dense patter in the wood's tone, and its own slightly uneven turn."""
    seconds = 3.0
    t = times(seconds)
    patter = around(clicks(seconds, rnd, 900, 1.5), lambda x: bandpass(x, 640, q=1.6) + 0.7 * bandpass(x, 1250, q=1.8) + 0.35 * bandpass(x, 2500, q=1.4))
    bed = loopable(shaped_noise(seconds + 0.5, rnd, [(80, -16), (180, -3), (380, 0), (800, -5), (1800, -14), (5000, -34)]), 0.5)
    turn = snap(7.3, seconds)
    course = 1 + 0.22 * np.sin(2 * np.pi * turn * t) + 0.10 * np.sin(2 * np.pi * 2 * turn * t + 1.1) + 0.08 * np.sin(2 * np.pi * t / seconds * 2)
    return blend((patter, -21), (bed, -23)) * course


def _tumble(rnd, times_levels, seconds):
    """Down the chute: knocks on hollow wood, closer and closer, then the ball lies still."""
    hits = _taps(seconds, rnd, times_levels, lambda: blend((_knock(rnd, [(620, 0.012, 1), (1080, 0.008, 0.7), (1900, 0.004, 0.4)], 0.12, 0.002, 0.09), -19),
                                                            (_board(rnd, 150, 0.020, 0.14), -23)))
    return hits


def TableGoal(v, rnd):
    """It drops: a clack at the edge, the tumble down the chute, and three quick notes upwards on toy bars and a small horn."""
    hits = [[(0, 0), (0.095, -2), (0.17, -4), (0.225, -7), (0.265, -9), (0.295, -12)],
            [(0, 0), (0.11, -1), (0.185, -5), (0.25, -6), (0.29, -10), (0.32, -13)]][v]
    fall = _tumble(rnd, hits, 0.5)
    roll = lowpass(shaped_noise(0.36, rnd, [(90, -10), (220, 0), (600, -6), (1500, -20)]), 1500) * line(0.36, [(0, 0.2), (0.08, 1), (0.36, 0)])
    names = [("A4", "D5", "F#5"), ("D5", "F#5", "A5")][v]
    x = mix(ui.at(fall, -4), ui.at(roll, -10))
    for k, name in enumerate(names):
        start = 0.36 + 0.105 * k
        last = k == 2
        x = mix(x, ui.at(ui.mallet(name, rnd, 0.55, 0.9 if last else 0.5, 0.8), (-3, -1, 2)[k], start),
                ui.at(ui.brass(name, rnd, 0.34 if last else 0.12, 0.018, 0.16 if last else 0.05, 0.9), (-7, -5, -2)[k], start))
    x = mix(x, ui.at(ui.sparkle(rnd, 0.3, 6), -14, 0.58))
    return ui.close(ui.room(x, rnd, 0.4, 0.10), 1.3, 0.35, 9000)


def TableWin(v, rnd):
    """Ta-ta-ta taa, ta-taa: a pocket fanfare on toy bars with two small horns, a soft drum under the long notes, sparks at the end."""
    x = silence(0.02)
    song = [(0.00, ("D5",), 0.10), (0.12, ("D5",), 0.10), (0.24, ("D5",), 0.10), (0.36, ("F#5", "A4"), 0.26), (0.66, ("E5", "A4"), 0.12), (0.80, ("A5", "D5", "F#5"), 0.75)]
    for start, names, long in song:
        for k, name in enumerate(names):
            last = start > 0.7
            x = mix(x, ui.at(ui.mallet(name, rnd, 0.9 if last else 0.4, 1.3 if last else 0.6, 0.8), -2 - 3 * k, start),
                    ui.at(ui.brass(name, rnd, long, 0.02, 0.45 if last else 0.05, 0.9), -4 - 3 * k, start))
    for start, level in ((0.0, -18), (0.36, -16), (0.80, -13)):
        x = mix(x, ui.at(ui.drum("D3", rnd, 0.5, 0.6), level, start))
    x = mix(x, ui.at(ui.sparkle(rnd, 0.6, 12, order="up"), -11, 0.84))
    return ui.close(ui.room(x, rnd, 0.6, 0.14), 1.95, 0.45, 9000)
