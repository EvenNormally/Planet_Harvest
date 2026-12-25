"""Planet Harvest · sound recipes: buildings of the base.

One human industrial family: electric drives, steel sheet, hydraulics, water. Every running building is told apart by its
rhythm and its place in the spectrum, not by loudness:
  Workshop   broad fan air, low hum, a wrench now and then       Survey    fine high whirr, a soft data blip
  Teleporter pulsing ring chord                                  Depot     warm transformer hum, small servos
  Store      steady pouring rattle in a bin                      Silo      buzzing sheet metal
  Shore pump slow piston gait (4 strokes in 2 s)                 Float     light, quick putter (6 strokes in 2 s), hull slaps
  Tower      deep turbine and rushing pipe                       Hub       three whirring turbines, ticking governor
  Tank       water in a sphere                                   Dock      rollers of a conveyor, crane trolley
Tones are tuned near D major (D2 73.4, A2 110, B2 123.5, D3 146.8, F#3 185, A3 220 Hz) so that neighbours do not grate.
Loops are written as circles (h_gebaeude), so none of them has a seam. Loops follow the rigs: a rhythm fits the length exactly.
"""
from rezepte.h_gebaeude import *

BREAK, WATER, SFX1, SFX2 = "rubberduck_break/bfh1_", "rubberduck_water/", "rubberduck_100a/", "rubberduck_100b/sfx100v2_"

# ------------------------------------------------------------------ workshop, survey, teleporter, depot


def WorkshopLoop(v, rnd):
    """Fan air with a soft blade tone, transformer hum, three spurts of a hydraulic wrench of different length, heard
    through the hall. 5 s, so the wrench comes at an uneven, unhurried pace."""
    s = 5.0
    air_ = shaped_noise(s, rnd, [(50, -24), (140, -7), (380, 0), (900, -4), (2400, -12), (6000, -24), (16000, -46)]) * sway(s, rnd, 0.12)
    t = times(s)
    air_ *= 1 + 0.09 * np.sin(2 * np.pi * 3 * t)
    blades = tone(s, 146.8, [1, 0.6, 0.45, 0.2, 0.14, 0.06], rnd, 7, 2, 0.6) * (1 + 0.12 * np.sin(2 * np.pi * 3 * t + 1))
    hum = tone(s, 110, [0.25, 1, 0.3, 0.55, 0.12, 0.35, 0.05, 0.16], rnd, 1, 1, 0.25, 1)
    steel = [(410, 0.013, 1.0), (690, 0.012, 0.9), (1120, 0.009, 0.7), (1870, 0.006, 0.4), (2900, 0.003, 0.2)]

    def wrench(seconds, first, last):
        rate = glide(seconds, first, last)
        beats = np.nonzero(np.diff(np.floor(np.cumsum(rate) / SR)))[0] / SR
        blows = [(struck(rnd, 0.12, [(f * rnd.uniform(0.98, 1.02), h, a) for f, h, a in steel], 0.0025), rnd.uniform(-3, 0), at) for at in beats]
        motor = spin(glide(seconds, 62, 48), seconds, [(3, 0.8), (6, 1), (7, 0.7), (12, 0.45), (19, 0.2)], rnd, 0.6)
        return highpass(fit(blend((mix(*blows), -20), (fade(motor, 0.05, 0.08), -25)), seconds + 0.1), 260)
    tools = spread(s, [(wrench(0.62, 25, 17), 0.45, 0), (wrench(0.36, 24, 19), 2.2, -2.5), (wrench(0.85, 26, 15), 3.35, -1)])
    tools = around(tools, lambda y: reverb(lowpass(y, 3200), rnd, 0.8, 0.35, 0.4, keep_tail=False))
    return bed((air_, -21), (blades, -25.5), (hum, -26), (tools, -25.5))


def WorkshopGate(v, rnd):
    """Roller shutter: contactor clunk, chain motor running up, slats clattering over the drum at the motor's pace, the
    sheet booming along, a rubber-edged stop."""
    s = 1.85
    speed = line(s, [(0, 0), (0.22, 0.85), (0.5, 1), (1.42, 1), (1.6, 0.25), (1.66, 0)])
    slats, position = [], np.cumsum(speed) / SR * 17
    takes = [clip(BREAK + "metal_hit_06.ogg", -4), clip(BREAK + "metal_hit_04.ogg", 2), clip(SFX2 + "metal_02.ogg", -3, seconds=0.2),
             clip(SFX1 + "metal_02.ogg", -6), clip("oga_metal_interactions/metal_interactions/metal_button_press2.wav", 0, seconds=0.2)]
    for k, at in enumerate(np.nonzero(np.diff(np.floor(position)))[0] / SR):
        take = pitch(takes[int(rnd.integers(len(takes)))], rnd.uniform(-2, 2))
        slats.append((fade(take[:n_of(0.16)], 0, 0.09), rnd.uniform(-7, 0) - 5 * (k % 2), at + rnd.uniform(0, 0.012)))
    slats = body(mix(*slats), DUCT, 0.55, loop=False)
    chain = grains(source(BREAK + "metal_falling_03.ogg"), s, rnd, 0.04, 70, 4) * speed
    motor = spin(6 + 46 * speed, s, [(1, 0.4), (2, 0.8), (4, 1), (6, 0.5), (9, 0.6), (18, 0.25)], rnd, 0.8) * speed ** 0.5
    boom = shaped_noise(s, rnd, [(60, -20), (150, 0), (420, -3), (1100, -16), (4000, -40)]) * speed
    start = blend((struck(rnd, 0.25, [(190, 0.03, 1), (420, 0.02, 0.8), (980, 0.012, 0.5)], 0.003), -18), (clip(SFX1 + "slam_05.ogg", -2), -20))
    stop = blend((clip(SFX1 + "slam_03.ogg", -3), -17), (struck(rnd, 0.4, [(130, 0.05, 1), (260, 0.05, 0.8), (510, 0.035, 0.5), (930, 0.02, 0.3)], 0.006), -19))
    out = blend((slats, -15.5), (chain, -25), (motor, -25), (boom, -26), (start, -18), (stop, -16.5, 1.60))
    return highpass(fade(fit(hall(out, rnd, 0.6, 0.16), 2.15), 0, 0.12), 75)


def SurveyLoop(v, rnd):
    """Fine drive of the scanner head (two turns in 4 s), a breath of air that follows the turning antenna, one soft
    three-note data blip per turn and its faint answer half a turn later."""
    s = 4.0
    t = times(s)
    drive_ = tone(s, 220, [0.5, 1, 0.35, 0.5, 0.12, 0.22, 0.05, 0.1], rnd, 5, 2, 0.5) * (1 + 0.15 * np.sin(2 * np.pi * 0.5 * t))
    gear = around(noise(s, rnd), lambda y: bandpass(y, 1650, 2.2)) * (1 + 0.35 * np.sin(2 * np.pi * 11 * t)) * (1 + 0.2 * np.sin(2 * np.pi * 0.5 * t + 2))
    centre = 750 * 2 ** (0.75 * np.sin(2 * np.pi * 0.5 * t))
    breath = around(shaped_noise(s, rnd, [(100, -20), (300, -3), (900, 0), (3000, -8), (9000, -26)]),
                    lambda y: sweep(y, "band", np.tile(centre, 3), 1.1)) * (1 + 0.4 * np.sin(2 * np.pi * 0.5 * t))

    def blip(notes):
        parts = []
        for k, hertz in enumerate(notes):
            x = fm(hertz, 2.0, decay(0.09, 0.012) * 0.9, 0.09) * adsr(0.09, 0.006, 0.08, 0.0, 0.02, 1.6)
            parts.append((x, -2 * k, 0.062 * k))
        return mix(*parts)
    ask, answer = blip([1174.7, 1318.5, 1174.7]), blip([880.0, 1174.7])
    data = spread(s, [(ask, 0.45, 0), (answer, 1.45, -9), (ask, 2.45, 0), (answer, 3.45, -9)])
    data = around(data, lambda y: reverb(lowpass(y, 4200), rnd, 0.5, 0.3, 0.6, keep_tail=False))
    return bed((drive_, -26), (gear, -27), (breath, -23), (data, -33))


def TeleporterLoop(v, rnd):
    """Charged ring: open D chord of slightly split partials, swelling five times in 2.5 s while its brightness opens,
    a glassy overtone, ionised air, a few very small sparks."""
    s = 2.5
    t = times(s)
    beat = 0.5 - 0.5 * np.cos(2 * np.pi * 2 * t)
    swell = 0.5 + 0.5 * beat ** 1.5
    ring_ = tone(s, 146.8, [1, 0.5, 0.35, 0.3, 0.12, 0.12, 0.05], rnd, 3, 1, 0.35, 1) + 0.8 * tone(s, 220, [1, 0.45, 0.25, 0.2, 0.08, 0.06], rnd, 3, 2, 0.5, 2) \
        + 0.45 * tone(s, 370, [1, 0.35, 0.2, 0.08], rnd, 3, 1, 0.7, 2)
    ring_ = around(ring_, lambda y: sweep(y, "low", np.tile(650 + 2200 * beat, 3), 0.9)) * swell
    glass = (tone(s, 1177, [1, 0.0, 0.2], rnd, 6, 1, 0.9, 2) + 0.6 * tone(s, 1766, [1], rnd, 6, 2, 0.9, 3)) * (0.35 + 0.65 * np.roll(beat, n_of(0.1)))
    ions = shaped_noise(s, rnd, [(200, -26), (800, -7), (2200, 0), (5000, -8), (14000, -30)]) * (0.4 + 0.6 * np.roll(beat, n_of(0.06)) ** 2)
    sparks = rain([source("oga_electricity/snaploop.wav")], s, rnd, 0.05, 16, 5)
    sparks = around(sparks, lambda y: lowpass(highpass(y, 900), 5200))
    return bed((ring_, -20), (glass, -32), (ions, -28), (sparks, -37))


def DepotLoop(v, rnd):
    """Charging racks: warm transformer hum with its even harmonics, many small fans, three short servo moves of a robot
    being turned in its cradle, a relay with each of them."""
    s = 5.0
    hum = tone(s, 123.5, [0.2, 1, 0.22, 0.75, 0.1, 0.5, 0.06, 0.28, 0.03, 0.14], rnd, 1, 1, 0.45, 1) * sway(s, rnd, 0.12)
    fans = shaped_noise(s, rnd, [(100, -28), (350, -8), (1000, 0), (2100, -4), (4500, -13), (12000, -36)]) * sway(s, rnd, 0.1, (2, 3, 5))
    fan_tone = tone(s, 493, [1, 0.4, 0.15], rnd, 9, 2, 0.9, 3) + tone(s, 554, [0.7, 0.3], rnd, 9, 3, 0.9, 4)

    def servo(seconds, low, high, back):
        n = n_of(seconds)
        shape = np.sin(np.linspace(0, np.pi, n)) ** 0.5
        revs = low + (high - low) * shape * (1 + back * np.linspace(-1, 1, n))
        x = spin(revs, seconds, [(1, 0.7), (2, 1), (3, 0.45), (5, 0.35), (8, 0.2)], rnd, 0.6) * np.sin(np.linspace(0, np.pi, n)) ** 0.7
        relay = struck(rnd, 0.05, [(900, 0.006, 1), (1700, 0.004, 0.6)], 0.001)
        return blend((x, -20), (relay, -28))
    moves = spread(s, [(servo(0.42, 90, 210, 0.1), 0.6, 0), (servo(0.7, 80, 165, -0.15), 2.05, -2), (servo(0.3, 100, 240, 0.0), 3.75, -1.5)])
    moves = around(moves, lambda y: reverb(lowpass(y, 2800), rnd, 0.6, 0.3, 0.45, keep_tail=False))
    return bed((hum, -22.5), (fans, -24), (fan_tone, -33), (moves, -29.5))


# ------------------------------------------------------------------ hangar


def HangarRoof(v, rnd):
    """Heavy roof panels: brake released, geared motor under load, wheels rumbling on their rails, a long groan of the
    frame, the two panels stopping one after the other."""
    s = 2.0
    speed = line(s, [(0, 0), (0.3, 0.8), (0.6, 1), (1.55, 1), (1.8, 0.2), (1.9, 0)])
    motor = spin(5 + 34 * speed, s, [(2, 0.5), (4, 1), (6, 0.6), (8, 0.5), (13, 0.5), (26, 0.18)], rnd, 0.6) * speed ** 0.6
    wheels = grains(source("rubberduck_loops/rolling.ogg"), s, rnd, 0.14, 26, 3) * speed
    rail = body(grains(source(SFX2 + "misc_24.ogg"), s, rnd, 0.09, 24, 4) * speed, BIN, 0.5, loop=False)[:n_of(s)]
    groan_f = 118 * 2 ** (0.18 * np.sin(2 * np.pi * 0.9 * times(s) + 0.5) + 0.03 * np.interp(times(s), times(s)[::2205], rnd.standard_normal(len(times(s)[::2205]))))
    groan = around(osc(groan_f, s, "saw"), lambda y: bandpass(y, 520, 1.4) + 0.6 * bandpass(y, 960, 3)) * line(s, [(0.2, 0), (0.7, 1), (1.1, 0.4), (1.5, 0.8), (1.85, 0)])
    brake = blend((clip(SFX1 + "slam_06.ogg", -2), -18), (air(0.25, rnd, 4200, 1800), -23))

    def panel(low):
        return blend((clip(SFX1 + "slam_03.ogg", low, seconds=0.5), -17),
                     (struck(rnd, 0.6, [(98, 0.09, 1), (171, 0.08, 1), (287, 0.06, 0.8), (466, 0.04, 0.55), (795, 0.025, 0.3)], 0.007), -18.5))
    out = blend((motor, -22.5), (wheels, -22.5), (rail, -21), (groan, -25.5), (brake, -18.5), (panel(-5), -17, 1.62), (panel(-2), -16, 1.86))
    return fade(fit(hall(out, rnd, 0.9, 0.2, 0.4, 1.2), 2.55), 0, 0.2)


def HangarClamp(v, rnd):
    """Two jaws: the first bites, the second a tenth of a second later and heavier, a latch tick and a short breath of
    the pneumatic cylinder."""
    first, second, gap = [("metal_hit_06.ogg", "metal_hit_02.ogg", 0.105), ("metal_hit_04.ogg", "metal_hit_03.ogg", 0.13)][v]
    jaw = [(265, 0.035, 0.9), (415, 0.03, 1), (690, 0.022, 0.8), (1180, 0.014, 0.6), (2010, 0.008, 0.35)]
    a = blend((clip(BREAK + first, -2 - v, seconds=0.2), -18), (struck(rnd, 0.2, [(f * (1.16 + 0.1 * v), h * 0.8, l) for f, h, l in jaw], 0.002), -20))
    b = blend((clip(BREAK + second, -3 + 2 * v, seconds=0.3), -17), (struck(rnd, 0.32, [(f * (0.94 - 0.07 * v), h, l) for f, h, l in jaw], 0.003), -18))
    latch = clip("kenney_rpg/OGG/metalLatch.ogg", -5 + 2 * v, seconds=0.08)
    out = blend((a, -19), (b, -16, gap), (latch, -26, gap + 0.045), (air(0.18, rnd, 4500, 2000), -28, gap + 0.02))
    return fade(fit(hall(out, rnd, 0.35, 0.12), 0.48), 0, 0.12)


# ------------------------------------------------------------------ stores: buffer, silo, great store, merger, sorter


def StoreFlowLoop(v, rnd):
    """Bulk material falling on bulk material inside a steel bin: a dense gravel texture (recorded rubble, cut to
    grains), small stones ticking on the wall, the dull boom of the bin. Spectrum broad and even, so 0.7× … 1.4× only
    makes it a bigger or a smaller bin."""
    s = 2.5
    rubble = [source(BREAK + f) for f in ("falling_04.ogg", "falling_05.ogg", "breaking_03.ogg", "misc_07.ogg")]
    pour = even(rain(rubble, s, rnd, 0.08, 55, 3, None, 4), s, 0.8, 0.08)
    pour = body(pour, BIN, 0.5)
    pour = around(pour, lambda y: eq(y, [(60, -18), (160, -3), (400, 1), (1500, 0), (3500, -5), (8000, -15), (16000, -30)]))
    ticks = pebbles(s, rnd, 60, BIN, 14)
    boom = shaped_noise(s, rnd, [(60, -24), (130, -4), (240, 0), (420, -5), (900, -20), (3000, -50)]) * sway(s, rnd, 0.2, (2, 3, 5))
    return even(bed((pour, -20.5), (ticks, -23.5), (boom, -29)), s, 0.5)


def SorterHead(v, rnd):
    """Servo swings the head (a tenth of a second up, a tenth down), the flap falls onto its seat and bounces once."""
    turn = [0.17, 0.21][v]
    n = n_of(turn)
    revs = 45 + [150, 118][v] * np.sin(np.linspace(0, np.pi, n)) ** 0.8
    swing = spin(revs, turn, [(1, 0.6), (2, 1), (3, 0.5), (4, 0.4), (7, 0.3)], rnd, 1.0) * np.sin(np.linspace(0.12, np.pi - 0.05, n)) ** 0.6
    flap = [(318, 0.028, 0.9), (505, 0.024, 1), (812, 0.018, 0.8), (1370, 0.011, 0.5), (2240, 0.006, 0.3)]
    flap = [(f * [1.0, 0.86][v], h, a) for f, h, a in flap]
    clack = blend((struck(rnd, 0.2, flap, 0.002), -18), (clip(SFX1 + ["hit_03.ogg", "metal_10.ogg"][v], [1, 3][v], seconds=0.18), -19))
    bounce = struck(rnd, 0.1, [(f * 1.04, h * 0.6, a) for f, h, a in flap], 0.0015)
    out = blend((lowpass(swing, 3600), -22), (clack, -16.5, turn - 0.015), (bounce, -25, turn + [0.06, 0.075][v]))
    return fade(fit(hall(out, rnd, 0.3, 0.1), turn + 0.26), 0, 0.1)


def MergerFlap(v, rnd):
    """Sheet flap thrown over by a small air cylinder: clack at once, the puff of its exhaust, one rattle."""
    flap = [(352, 0.022, 0.9), (561, 0.020, 1), (940, 0.014, 0.75), (1520, 0.009, 0.5), (2600, 0.005, 0.25)]
    flap = [(f * [1.0, 1.13][v], h, a) for f, h, a in flap]
    clack = blend((struck(rnd, 0.18, flap, 0.0018), -18), (clip(BREAK + ["hit_08.ogg", "metal_hit_05.ogg"][v], [3, 5][v], seconds=0.16), -19))
    puff = air(0.2, rnd, [5200, 4300][v], [2000, 1700][v], 0.005, [0.032, 0.042][v])
    rattle = struck(rnd, 0.08, [(f * 1.07, h * 0.5, a) for f, h, a in flap], 0.001)
    out = blend((clack, -17), (puff, -22.5, 0.018), (rattle, -27, [0.052, 0.068][v]))
    return fade(fit(hall(out, rnd, 0.25, 0.08), 0.32), 0, 0.1)


def SiloLoop(v, rnd):
    """Vibration motor (55 turns per second) bolted to the cone: every turn shakes the sheet, unevenly, so the buzz has
    a body; the discharge rotor passes four times in 3 s and lets a little material slide."""
    s = 3.0
    n = n_of(s)
    train = np.zeros(n)
    for k in range(int(55 * s)):
        train[int(k * SR / 55 + rnd.uniform(-9, 9)) % n] += 1 + 0.35 * rnd.standard_normal()
        train[int((k + 0.42) * SR / 55 + rnd.uniform(-20, 20)) % n] -= 0.45 + 0.3 * rnd.standard_normal()
    sheet = [(196, 0.012, 0.8), (311, 0.012, 1), (467, 0.010, 0.95), (702, 0.008, 0.8), (1040, 0.006, 0.55), (1620, 0.004, 0.35), (2500, 0.003, 0.18)]
    buzz = np.fft.irfft(np.fft.rfft(train) * np.fft.rfft(modal(0.15, sheet), n), n) * sway(s, rnd, 0.22, (2, 3, 7))
    hum = tone(s, 110, [0.6, 1, 0.7, 0.35, 0.2, 0.1], rnd, 6, 2, 0.6)
    t = times(s)
    rotor = 0.5 + 0.5 * np.cos(2 * np.pi * 4 * t / s)
    slide = rain([source(BREAK + "falling_04.ogg"), source(BREAK + "falling_05.ogg")], s, rnd, 0.11, 40, 3, 0.35 + 0.65 * rotor)
    slide = around(body(slide, BIN, 0.4), lambda y: lowpass(highpass(y, 250), 4200))
    scrape = shaped_noise(s, rnd, [(150, -20), (420, 0), (1000, -4), (2600, -18), (8000, -40)]) * (0.3 + 0.7 * rotor ** 2)
    return bed((buzz, -22), (hum, -25), (slide, -25.5), (scrape, -28))


# ------------------------------------------------------------------ pumps


def _stroke(rnd, scale, contact, long=1.0):
    """The blow of a piston turning round: cylinder and frame, soft contact, body in the low mids."""
    frame = [(88, 0.05, 0.8), (143, 0.045, 1), (222, 0.038, 1), (347, 0.028, 0.8), (540, 0.018, 0.5), (905, 0.010, 0.28)]
    return struck(rnd, 0.4 * long, [(f * scale * rnd.uniform(0.99, 1.01), h * long, a) for f, h, a in frame], contact, -14, 2600)


def _clack(rnd, scale):
    """A valve disc falling onto its seat, under water: short, bright but round."""
    return struck(rnd, 0.12, [(640 * scale, 0.012, 1), (1010 * scale, 0.010, 0.9), (1660 * scale, 0.007, 0.6), (2650 * scale, 0.004, 0.3)], 0.0014, -9, 4200)


def PumpShoreLoop(v, rnd):
    """Two-cylinder piston pump, exactly four strokes in 2 s: thump of the piston, suction valve and delivery valve
    clacking a quarter and a half stroke later, water surging through the pipe with every stroke, the geared motor
    labouring against it, the flywheel's breath once per turn (two strokes)."""
    s, strokes = 2.0, 4
    beat = s / strokes
    t = times(s)
    events, valves, at = [], [], 0.13  # the first stroke falls inside the loop, not on its seam
    for k in range(strokes):
        second = k % 2
        events.append((_stroke(rnd, [1.0, 0.9][second], 0.009), at + k * beat, rnd.uniform(-0.6, 0)))
        events.append((lowpass(clip(BREAK + "metal_hit_05.ogg", [-1, -3][second], seconds=0.25), 1800), at + k * beat + 0.004, -8))
        valves.append((_clack(rnd, [1.0, 1.12][second]), at + (k + 0.24) * beat, rnd.uniform(-1, 0)))
        valves.append((_clack(rnd, [0.8, 0.86][second]), at + (k + 0.52) * beat, rnd.uniform(-3.5, -2.5)))
    thump, valves = spread(s, events), spread(s, valves)
    turn = (t - at) / beat
    push = np.clip(np.sin(2 * np.pi * (turn - 0.06)), 0, 1) ** 1.3
    water = turned(WATER + "loop_water_02.ogg", s, 0.5, -3) + 0.8 * turned(SFX2 + "loop_water_02.ogg", s, 1.0, 0)
    water = body(water, [(230, 0.03, 1), (410, 0.026, 1), (690, 0.02, 0.8), (1120, 0.014, 0.6), (1900, 0.008, 0.4)], 0.4)
    water = around(water, lambda y: sweep(y, "low", np.tile(1300 + 3000 * push, 3), 0.8)) * (0.35 + 0.65 * push)
    motor = tone(s, 110, [0.35, 0.8, 1, 0.75, 0.4, 0.5, 0.2, 0.22, 0.1, 0.1], rnd, 3, 4, 0.35, 1) * (1 + 0.28 * np.sin(2 * np.pi * (turn - 0.1)))
    wheel = shaped_noise(s, rnd, [(100, -20), (260, 0), (700, -4), (1800, -16), (6000, -36)]) * (0.55 + 0.45 * np.cos(2 * np.pi * (turn / 2 - 0.2)))
    return bed((thump, -22.5), (valves, -25), (water, -20.5), (motor, -23.5), (wheel, -29))


def PumpFloatLoop(v, rnd):
    """Light membrane pump on pontoons, exactly six strokes in 2 s: a quick round putter with small valves, a small
    motor, waves slopping under and against the hollow hulls (slow swell, no single big slap)."""
    s, strokes = 2.0, 6
    beat = s / strokes
    t = times(s)
    putter, at = [], 0.09
    for k in range(strokes):
        putter.append((_stroke(rnd, [1.95, 1.75][k % 2], 0.004, 0.45), at + k * beat, rnd.uniform(-0.8, 0)))
        putter.append((_clack(rnd, [1.3, 1.45][k % 2]), at + (k + 0.45) * beat, -8 + rnd.uniform(-1, 0)))
    putter = spread(s, putter)
    motor = tone(s, 185, [0.5, 1, 0.55, 0.45, 0.2, 0.2, 0.08], rnd, 5, 2, 0.5, 1) * (1 + 0.2 * np.sin(2 * np.pi * ((t - at) / beat - 0.1)))
    spurt = shaped_noise(s, rnd, [(150, -26), (500, -4), (1300, 0), (3000, -5), (8000, -18), (16000, -36)]) \
        * (0.25 + 0.75 * np.clip(np.sin(2 * np.pi * ((t - at) / beat - 0.08)), 0, 1) ** 1.5)
    hull = [(204, 0.05, 1), (317, 0.045, 0.9), (455, 0.032, 0.7), (690, 0.02, 0.4), (1080, 0.012, 0.25)]
    slaps = [clip(WATER + f, p, seconds=0.35) for f, p in (("splash_09.ogg", -5), ("splash_10.ogg", -4), ("slime_16.ogg", -5), ("bubble_02.ogg", -3))]
    slop = spread(s, [(slaps[0], 0.13, -2), (slaps[2], 0.52, -6), (slaps[1], 0.86, -3), (slaps[3], 1.18, -7), (slaps[1], 1.47, -4), (slaps[0], 1.80, -5)])
    slop = body(slop, hull, 0.6)
    lap = turned(WATER + "loop_water_01.ogg", s, 0.3, -2) * (0.6 + 0.4 * np.cos(2 * np.pi * (t / s * 2 - 0.1)))
    lap = around(body(even(lap, s, 0.5), hull, 0.35), lambda y: lowpass(y, 4500))
    return bed((putter, -23), (motor, -25), (spurt, -27), (slop, -27), (lap, -24))


def PumpTowerLoop(v, rnd):
    """Slow big turbine: a deep harmonic drone whose upper partials carry it on small speakers, blades passing 1.6 times
    a second, water rushing up a long steel pipe (recorded water through the pipe's resonances), bubbles deep below."""
    s = 5.0
    t = times(s)
    turn = 1 + 0.22 * np.sin(2 * np.pi * 8 * t / s)
    drone = tone(s, 73.4, [0.25, 0.6, 1, 0.95, 0.6, 0.5, 0.22, 0.3, 0.1, 0.14, 0.05, 0.08], rnd, 4, 2, 0.7, 1) * turn
    pipe = [(98 * k * (1 + 0.003 * k), 0.09 / k ** 0.6, 1 / k ** 0.35) for k in range(1, 12)]
    rush = turned(SFX2 + "loop_water_02.ogg", s, 0.5, -4, 0.8) + 0.9 * turned(WATER + "loop_water_02.ogg", s, 0.2, -7, 0.8)
    rush = body(even(around(rush, lambda y: highpass(y, 85)), s, 0.6), pipe, 0.55)
    rush = around(rush, lambda y: sweep(y, "low", np.tile(1500 * 2 ** (0.5 * np.sin(2 * np.pi * 8 * t / s - 0.8) + 0.25 * np.sin(2 * np.pi * t / s)), 3), 0.9))
    blades = shaped_noise(s, rnd, [(60, -18), (170, 0), (380, -2), (900, -12), (3000, -34)]) * (0.45 + 0.55 * (0.5 + 0.5 * np.sin(2 * np.pi * 8 * t / s - 0.5)) ** 2)
    deep = even(turned(WATER + "loop_bubbles_02.ogg", s, 0.4, -9, 0.6), s, 0.6)
    deep = around(deep, lambda y: reverb(lowpass(y, 1400), rnd, 0.9, 0.5, 0.3, keep_tail=False))
    return bed((drone, -22), (rush, -21), (blades, -26), (deep, -31))


def PumpHubLoop(v, rnd):
    """Heart of the water net: three turbines a little apart in pitch, a flywheel whirring twice a second, the governor's
    pawl ticking four times a second (tick, tock), water running in the headers behind."""
    s = 4.0
    t = times(s)
    amounts = [0.6, 1, 0.5, 0.45, 0.16, 0.2, 0.08, 0.08]
    turbines = tone(s, 147.5, amounts, rnd, 6, 1, 0.5, 1) * sway(s, rnd, 0.15) + 0.8 * tone(s, 186, amounts, rnd, 7, 2, 0.5, 1) * sway(s, rnd, 0.2) \
        + 0.7 * tone(s, 221, amounts, rnd, 5, 1, 0.5, 1) * sway(s, rnd, 0.2)
    whine = (tone(s, 885, [1, 0.3], rnd, 8, 1, 0.8, 3) + 0.8 * tone(s, 1116, [1, 0.25], rnd, 8, 2, 0.8, 3)) * sway(s, rnd, 0.3)
    whirr = shaped_noise(s, rnd, [(120, -20), (330, -2), (800, 0), (1900, -9), (6000, -28), (15000, -50)]) * (0.55 + 0.45 * np.sin(2 * np.pi * 2 * t))
    ticks = []
    for k in range(16):
        f = [1.0, 0.84][k % 2]
        ticks.append((struck(rnd, 0.06, [(1240 * f, 0.007, 1), (1980 * f, 0.005, 0.7), (3150 * f, 0.003, 0.35)], 0.0009, -8, 5200), k * 0.25 + 0.06, [0, -2][k % 2] + rnd.uniform(-1, 0)))
    ticks = around(spread(s, ticks), lambda y: reverb(y, rnd, 0.4, 0.2, 0.5, keep_tail=False))
    water = around(turned(SFX2 + "loop_water_03.ogg", s, 1.5, -2, 0.7), lambda y: lowpass(y, 2200))
    return bed((turbines, -21.5), (whine, -34), (whirr, -25), (ticks, -31.5), (even(water, s, 0.8), -27))


def _oil(seconds, rnd, level, revs=26.0, load=0.12):
    """Hydraulic power: nine-piston pump whine that sinks under load, and oil hissing through the valves. level = 0 … 1."""
    n = n_of(seconds)
    level = np.interp(np.linspace(0, 1, n), np.linspace(0, 1, len(level)), level)
    pump = spin(revs * (1 - load * level) * (0.55 + 0.45 * np.minimum(level * 3, 1)), seconds,
                [(4.5, 0.4), (9, 1), (18, 0.6), (27, 0.35), (36, 0.15), (45, 0.08)], rnd)
    pump *= np.minimum(level * 2.2, 1) ** 0.8
    oil = shaped_noise(seconds, rnd, [(120, -24), (380, -5), (900, 0), (1900, -2), (3800, -9), (9000, -28)])
    oil = sweep(oil, "low", 700 + 3300 * level, 0.9) * level
    return blend((pump, -22), (oil, -21))


def PumpLegs(v, rnd):
    """The rig's 2.4 s: valve block opens, rams swing the stilts down (fastest in the middle, as the animation is), hinge
    groaning, feet going into the water at two thirds, both locks falling in at the end."""
    s = 2.4
    u = np.linspace(0, 1, n_of(s))
    level = np.clip(np.sin(np.pi * u) ** 0.6 * 1.05, 0, 1)
    oil = _oil(s, rnd, level)
    hinge = pitch(source("kenney_rpg/OGG/creak1.ogg"), -13)
    hinge = lowpass(fade(trim(hinge, -30), 0.05, 0.1), 1500)
    frame = shaped_noise(s, rnd, [(70, -14), (170, 0), (420, -4), (1000, -18), (4000, -45)]) * level * (1 + 0.3 * np.sin(2 * np.pi * 7 * times(s)))
    start = blend((struck(rnd, 0.25, [(240, 0.03, 1), (430, 0.024, 0.9), (870, 0.014, 0.6), (1600, 0.007, 0.3)], 0.002), -18), (clip("kenney_rpg/OGG/metalLatch.ogg", -6), -22))
    splash = lowpass(clip(WATER + "splash_02.ogg", -5, seconds=0.6), 3200)
    gurgle = clip(WATER + "bubble_01.ogg", -6, seconds=0.6)

    def lock(low):
        return blend((struck(rnd, 0.4, [(f * low, h, a) for f, h, a in [(156, 0.05, 0.9), (251, 0.05, 1), (402, 0.035, 0.8), (690, 0.022, 0.55), (1240, 0.012, 0.35)]], 0.003), -17),
                     (clip(BREAK + "metal_hit_02.ogg", -4 * low, seconds=0.3), -18))
    out = blend((oil, -20.5), (frame, -26), (hinge, -29, 0.75), (start, -18.5), (splash, -26, 1.42), (gurgle, -28, 1.6), (lock(1.0), -17.5, 2.20), (lock(1.17), -19, 2.29))
    return fade(fit(hall(out, rnd, 0.5, 0.12), 2.62), 0, 0.16)


def PumpTelescope(v, rnd):
    """The rig's 5 s: brake off, winch running evenly, three steel sections sliding out one after the other, each a tone
    lower than the last because the pipe grows, rollers ticking along, a lock ringing through the pipe at the end of
    each section (1.62, 3.26, 4.78 s)."""
    s, locks, notes = 4.8, (1.62, 3.26, 4.78), (208.0, 175.0, 147.0)
    speed = line(s, [(0, 0), (0.18, 1), (4.7, 1), (4.8, 0)])
    winch = spin(8 + 34 * speed, s, [(4, 0.6), (5, 0.3), (8, 1), (12, 0.7), (16, 0.4), (24, 0.25)], rnd, 0.6) * speed
    layers, begin_ = [(winch, -28)], 0.0
    drag = [source("rubberduck_loops/rolling.ogg"), source(SFX2 + "misc_32.ogg"), source(SFX2 + "misc_24.ogg")]
    for k, (end, note) in enumerate(zip(locks, notes)):
        long = end - begin_
        env = line(long, [(0, 0), (0.12, 0.9), (long * 0.6, 1), (long - 0.06, 0.8), (long, 0)])
        scrape = grains(drag[k], long, rnd, 0.12, 34, 2.5)
        scrape = scrape / max(np.sqrt(np.mean(scrape ** 2)), 1e-9) * 0.25 + shaped_noise(long, rnd, [(150, -16), (500, 0), (1500, -3), (3500, -12), (9000, -30)])
        scrape = body(scrape * env * (1 + 0.22 * np.sin(2 * np.pi * (3.1 + 0.4 * k) * times(long))), tube(note, 0.05), 0.6, loop=False)
        layers.append((lowpass(scrape, 5200), -21, begin_))
        for at in np.arange(begin_ + 0.2, end - 0.1, 0.171 + 0.012 * k):
            layers.append((struck(rnd, 0.08, [(note * m, 0.010, 1 / (i + 1) ** 0.5) for i, m in enumerate((2.02, 3.1, 5.2, 8.3))], 0.0012), -28 + rnd.uniform(-2, 1), at))
        ring_ = struck(rnd, 0.75, [(f, h, a) for f, h, a in tube(note, 0.10)], 0.003)
        knock = clip(BREAK + ["metal_hit_04.ogg", "metal_hit_02.ogg", "metal_hit_05.ogg"][k], [-2, -4, -2][k], seconds=0.35)
        layers += [(ring_, -17.5 + 0.6 * k, end - 0.01), (knock, -16.5 + 0.6 * k, end - 0.01)]
        begin_ = end
    start = blend((struck(rnd, 0.25, [(230, 0.03, 1), (410, 0.024, 0.9), (930, 0.012, 0.5)], 0.002), -18), (clip(SFX1 + "slam_05.ogg", -3), -20))
    return fade(fit(hall(blend(*layers, (start, -19.5)), rnd, 0.8, 0.16, 0.45, 1.1), 5.25), 0, 0.25)


def TankLoop(v, rnd):
    """Water falling into water inside a steel sphere: a full recorded stream through the sphere's long low resonances,
    the surface sloshing to and fro (twice in 3.5 s), gurgles."""
    s = 3.5
    t = times(s)
    slosh = np.sin(2 * np.pi * 2 * t / s)
    stream = turned(SFX1 + "toilet_01.ogg", s, 1.2, -2, 0.7) + 0.8 * turned(SFX2 + "loop_water_01.ogg", s, 0.8, -1, 0.7)
    stream = around(stream, lambda y: highpass(y, 105))
    stream = body(even(stream, s, 0.8, 0.1), SPHERE, 0.4)
    stream = around(stream, lambda y: sweep(y, "low", np.tile(4300 * 2 ** (0.4 * slosh), 3), 0.75)) * (1 + 0.18 * slosh)
    gurgle = rain([source(WATER + "loop_bubbles_1.ogg"), source(WATER + "loop_bubbles_02.ogg")], s, rnd, 0.22, 12, 4)
    gurgle = body(even(gurgle, s, 0.5), SPHERE, 0.4) * (1 - 0.35 * slosh)
    wash = shaped_noise(s, rnd, [(90, -16), (220, 0), (520, -3), (1300, -14), (4000, -34)]) * (0.55 + 0.45 * np.sin(2 * np.pi * 2 * t / s + 1.4))
    wet = around(bed((stream, -20), (gurgle, -25.5), (wash, -26)), lambda y: reverb(y, rnd, 1.1, 0.3, 0.35, keep_tail=False))
    return wet


def TankValve(v, rnd):
    """Hand wheel: two dry turns of the spindle (rubbed steel, a low squeak rather than a whistle), then the water comes
    with a rush through the opening valve and settles."""
    def squeak(seconds, low, high):
        n = n_of(seconds)
        f = glide(seconds, low, high, 0.7) * (1 + 0.012 * np.interp(np.arange(n), np.arange(0, n + 400, 400), rnd.standard_normal(len(np.arange(0, n + 400, 400)))))
        rub = partials(f, seconds, [1, 0.55, 0.5, 0.25, 0.2, 0.1]) * (0.6 + 0.4 * np.sin(2 * np.pi * np.cumsum(np.full(n, 31.0)) / SR))
        return lowpass(rub, 2600) * np.sin(np.linspace(0, np.pi, n)) ** 0.8
    s = 1.15
    rub = bandpass(noise(0.6, rnd), 900, 0.9) * line(0.6, [(0, 0.4), (0.03, 1), (0.2, 0.7), (0.25, 0.1), (0.29, 1), (0.5, 0.6), (0.56, 0)])
    creak = lowpass(clip("kenney_rpg/OGG/creak3.ogg", -9, seconds=0.32), 2000)
    level = line(s, [(0, 0), (0.24, 0.02), (0.42, 0.5), (0.62, 1), (0.8, 0.7), (1.15, 0)])
    rush = cut(pitch(source(SFX2 + "loop_water_02.ogg"), -1), 1.0, 1.0 + s) + 0.5 * cut(source(WATER + "loop_water_02.ogg"), 0.5, 0.5 + s)
    rush = sweep(body(rush, SPHERE, 0.3, loop=False)[:n_of(s)], "low", 500 + 4200 * level, 1.0) * level
    grip = struck(rnd, 0.12, [(380, 0.014, 1), (720, 0.010, 0.8), (1340, 0.007, 0.5)], 0.002)
    out = blend((grip, -24), (rub, -26), (squeak(0.2, 520, 610), -25.5, 0.01), (squeak(0.24, 560, 700), -25, 0.27), (creak, -27, 0.26), (rush, -17))
    return fade(hall(out, rnd, 0.6, 0.15, 0.4), 0, 0.3)[:n_of(1.28)]


# ------------------------------------------------------------------ docks


def CourierLoad(v, rnd):
    """Drone at its dock: two clamps bite, a second of material rattling through the hose into the hold, the valve shuts
    and the line lets off its pressure. The two takes differ in material, pace and clamps."""
    long = [0.95, 0.8][v]
    clamp = [(330, 0.024, 1), (540, 0.02, 0.9), (930, 0.013, 0.6), (1650, 0.007, 0.35)]
    grab = blend((clip(BREAK + ["metal_hit_06.ogg", "metal_hit_03.ogg"][v], [-1, 1][v], seconds=0.2), -18), (struck(rnd, 0.2, [(f * [1, 1.1][v], h, a) for f, h, a in clamp], 0.002), -20))
    shut = blend((clip(SFX2 + ["metal_hit_01.ogg", "door_04.ogg"][v], [1, -4][v], seconds=0.25), -18), (struck(rnd, 0.2, [(f * [0.85, 0.92][v], h, a) for f, h, a in clamp], 0.002), -20))
    stones = [source(BREAK + f) for f in [("falling_04.ogg", "misc_07.ogg", "rock_falling_01.ogg"), ("falling_05.ogg", "breaking_03.ogg", "rock_breaking_01.ogg")][v]]
    env = line(long, [(0, 0), (0.12, 0.8), (0.3, 1), (long - 0.25, 0.85), (long, 0)])
    pour = sum(grains(x, long, rnd, 0.09, 26, 3) / np.sqrt(np.mean(x ** 2)) for x in stones) * env
    pour = lowpass(body(pour, DUCT, 0.55, loop=False), 5200)
    suck = sweep(noise(long, rnd), "band", line(long, [(0, 500), (0.3, 1100), (long, 650)]), 1.4) * env
    vent = air(0.5, rnd, 5200, 1700, 0.01, [0.09, 0.12][v])
    at = 0.2 + long
    out = blend((grab, -18.5), (grab, -21, [0.085, 0.11][v]), (pour, -18.5, 0.17), (suck, -26, 0.17), (shut, -19, at - 0.03), (vent, -20.5, at + 0.02))
    return fade(fit(hall(out, rnd, 0.5, 0.13), at + 0.6), 0, 0.2)


def DockLoop(v, rnd):
    """Cargo dock at work: conveyor rollers clicking eight times a second under a rubber belt, its geared motor, the crane
    trolley humming to and fro above (two slow swells in 4 s), chains swinging a little."""
    s = 4.0
    t = times(s)
    rollers = []
    for k in range(32):
        f = (1.0, 1.09, 0.93, 1.03)[k % 4] * rnd.uniform(0.985, 1.015)
        rollers.append((struck(rnd, 0.09, [(355 * f, 0.013, 1), (590 * f, 0.011, 0.8), (1010 * f, 0.007, 0.5), (1720 * f, 0.004, 0.25)], 0.0022, -8, 3400), k * 0.125 + rnd.uniform(-0.004, 0.004), rnd.uniform(-3, 0)))
    rollers = around(spread(s, rollers), lambda y: reverb(y, rnd, 0.35, 0.18, 0.4, keep_tail=False))
    belt = shaped_noise(s, rnd, [(80, -22), (220, -2), (600, 0), (1500, -7), (4000, -20), (12000, -44)]) * (1 + 0.22 * np.sin(2 * np.pi * 8 * t)) * sway(s, rnd, 0.12)
    motor = tone(s, 92.5, [0.3, 0.7, 1, 0.8, 0.45, 0.5, 0.25, 0.25, 0.1, 0.12], rnd, 4, 2, 0.5, 1)
    trolley = tone(s, 277.5, [0.7, 1, 0.45, 0.3, 0.1], rnd, 45, 2, 0.5, 1) * (0.25 + 0.75 * (0.5 + 0.5 * np.sin(2 * np.pi * 2 * t / s)))
    chain = even(rain([source(BREAK + "metal_falling_03.ogg"), source("kenney_rpg/OGG/handleCoins2.ogg")], s, rnd, 0.07, 26, 5), s, 0.5)
    chain = around(chain, lambda y: lowpass(y, 3600))
    return bed((rollers, -25), (belt, -23), (motor, -23.5), (trolley, -28.5), (chain, -36))


def DockLump(v, rnd):
    """One lump falls into the hold: a dull stone on stones, the hold answering low, two crumbs after it."""
    path = [BREAK + "rock_falling_02.ogg", "oga_impact/qubodupImpact/qubodupImpactStone.flac", BREAK + "hit_08.ogg"][v]
    stone = lowpass(clip(path, [-1, 3, 0][v], seconds=0.16), 3800)
    hold = struck(rnd, 0.2, [(f * [1, 0.9, 1.12][v], h, a) for f, h, a in [(152, 0.028, 0.8), (236, 0.026, 1), (388, 0.02, 0.9), (640, 0.013, 0.6), (1080, 0.008, 0.35)]], 0.004, -8, 2400)
    crumb = clip(BREAK + ["rock_falling_08.ogg", "rock_falling_04.ogg", "rock_falling_06.ogg"][v], [-3, -4, -5][v], seconds=0.12)
    out = blend((stone, -19), (hold, -17.5), (lowpass(crumb, 3500), -28, [0.05, 0.065, 0.045][v]))
    return fade(fit(out, [0.24, 0.26, 0.22][v]), 0, 0.08)


def DockSignal(v, rnd):
    """Two-tone horn of the yard, friendly: D4 then F#4, two reeds a little apart, the bell of the horn opening with the
    breath, felt over it, the yard around it."""
    def horn(hertz, seconds):
        env = adsr(seconds, 0.022, 0.12, 0.72, 0.09, 1.4)
        reeds = partials(hertz, seconds, [1, 0.75, 0.55, 0.36, 0.24, 0.15, 0.09, 0.05]) + partials(hertz * 1.0045, seconds, [0.8, 0.6, 0.45, 0.3, 0.2, 0.1])
        breath = bandpass(noise(seconds, rnd), hertz * 3, 1.2) * env
        x = sweep(reeds, "low", 700 + 1700 * env, 0.8) * env
        return blend((bell(x, 850, 4, 1.2), -18), (breath, -36))
    out = blend((horn(293.66, 0.23), -18.5), (horn(369.99, 0.36), -17.5, 0.2))
    return fade(fit(hall(out, rnd, 0.7, 0.16, 0.4, 1.1), 0.82), 0, 0.2)


# ------------------------------------------------------------------ doors, lamps, levelling


def _slide(seconds, rnd, speed):
    """A door leaf on rollers: rubber lips brushing, rollers rumbling, brighter the faster it runs."""
    lips = shaped_noise(seconds, rnd, [(150, -14), (420, 0), (1100, -1), (2600, -7), (7000, -22), (15000, -40)])
    lips = sweep(lips, "low", 500 + 3800 * speed, 0.8) * speed
    rollers = lowpass(grains(source("rubberduck_loops/rolling.ogg"), seconds, rnd, 0.08, 40, 3), 1500) * speed
    return blend((lips, -20), (rollers, -22))


def DoorOpen(v, rnd):
    """Pneumatic sliding door: latch lets go, the cylinder takes air, the leaf runs back and rests softly in its buffer."""
    run = [0.5, 0.44][v]
    speed = np.clip(np.sin(np.linspace(0, np.pi, n_of(run)) ** [0.92, 1.0][v]), 0, 1) ** 0.8
    latch = blend((clip(SFX2 + ["door_04.ogg", "door_05.ogg"][v], [-3, -2][v], seconds=0.12), -20), (struck(rnd, 0.12, [(420, 0.014, 1), (760, 0.011, 0.8), (1450, 0.007, 0.4)], 0.0015), -21))
    buffer = struck(rnd, 0.22, [(128, 0.03, 0.8), (215, 0.028, 1), (360, 0.02, 0.7), (640, 0.01, 0.3)], 0.007, -12, 1400)
    out = blend((latch, -19.5), (air(0.4, rnd, [5000, 4400][v], 1900, 0.008, [0.07, 0.085][v]), -20.5, 0.012), (_slide(run, rnd, speed), -19.5, 0.05), (buffer, -24, run + 0.03))
    return fade(fit(hall(out, rnd, 0.4, 0.12), run + 0.36), 0, 0.15)


def DoorClose(v, rnd):
    """The same leaf shutting: valve tick, the run, the seal thumping into its frame, the pressure let off."""
    run = [0.42, 0.37][v]
    n = n_of(run)
    speed = np.interp(np.linspace(0, 1, n), [0, 0.2, 0.75, 0.93, 1], [0, 0.8, 1, 0.55, 0.0])
    tick = struck(rnd, 0.08, [(560, 0.010, 1), (980, 0.008, 0.7), (1800, 0.005, 0.35)], 0.0013)
    seal = blend((struck(rnd, 0.35, [(f * [1, 0.9][v], h, a) for f, h, a in [(104, 0.05, 0.8), (178, 0.045, 1), (292, 0.032, 0.9), (505, 0.018, 0.5), (900, 0.009, 0.25)]], 0.005, -11, 2000), -17),
                 (lowpass(clip(SFX1 + ["door_close_03.ogg", "door_close_04.ogg"][v], [0, -1][v], seconds=0.3), 2600), -18.5))
    out = blend((tick, -23), (air(0.2, rnd, 4500, 2000, 0.006, 0.04), -25), (_slide(run, rnd, speed), -20.5, 0.01), (seal, -16.5, run - 0.01), (air(0.3, rnd, 3800, 1500, 0.012, [0.05, 0.065][v]), -23.5, run + 0.03))
    return fade(fit(hall(out, rnd, 0.4, 0.12), run + 0.42), 0, 0.15)


def _lamp(rnd, notes, gap, warm):
    """Lamp of a building: relay tick, then two felt-soft device tones in the lamp's housing."""
    layers = [(struck(rnd, 0.05, [(820, 0.006, 1), (1540, 0.004, 0.6)], 0.001), -30)]
    for k, hertz in enumerate(notes):
        x = bell_tone(hertz, 0.36, rnd, 0.062 + 0.02 * k)
        x = x + warm * lowpass(osc(hertz / 2, 0.36, "tri"), 900) * adsr(0.36, 0.01, 0.3, 0, 0.05, 1.5)
        layers.append((x, -19 if k == 0 else -18, 0.006 + gap * k))
    return hall(blend(*layers), rnd, 0.45, 0.14, 0.5)


def LampFault(v, rnd):
    """Stopped: F#5 falling a fifth to B4, with a warm lower octave, slow."""
    return fade(fit(_lamp(rnd, [739.99, 493.88], 0.17, 0.35), 0.6), 0, 0.15)


def LampOk(v, rnd):
    """Working again: D5 rising a fifth to A5, quicker and lighter."""
    return fade(fit(_lamp(rnd, [587.33, 880.0], 0.11, 0.12), 0.5), 0, 0.15)


def LowerGlide(v, rnd):
    """A whole building let down on its rams for 3 s: valve opens, oil runs back with a sinking whine, the frame works
    twice, then the base settles into the ground: thud, gravel, sheets shaking once."""
    down = 2.62
    level = line(down, [(0, 0), (0.12, 0.75), (0.5, 0.9), (1.9, 0.85), (2.5, 0.35), (2.62, 0)])
    n = n_of(down)
    whine = spin(glide(down, 33, 17, 0.9), down, [(4.5, 0.4), (9, 1), (18, 0.55), (27, 0.3), (36, 0.12)], rnd) * level
    oil = sweep(shaped_noise(down, rnd, [(120, -24), (350, -4), (900, 0), (2000, -2), (4000, -10), (9000, -28)]), "low", 900 + 3000 * level, 0.9) * level
    shake = shaped_noise(down, rnd, [(60, -12), (150, 0), (380, -4), (900, -18), (4000, -44)]) * level * (1 + 0.35 * np.sin(2 * np.pi * np.cumsum(np.linspace(9, 5, n)) / SR))
    work = [lowpass(fade(trim(pitch(source(f"kenney_rpg/OGG/{f}.ogg"), p), -30), 0.05, 0.1), 1300) for f, p in (("creak1", -16), ("creak2", -14))]
    start = blend((struck(rnd, 0.2, [(250, 0.026, 1), (450, 0.02, 0.9), (880, 0.012, 0.5)], 0.002), -18), (clip("kenney_rpg/OGG/metalLatch.ogg", -7), -23))
    ground = blend((struck(rnd, 0.5, [(74, 0.06, 0.9), (126, 0.055, 1), (204, 0.042, 0.9), (330, 0.028, 0.6), (560, 0.014, 0.3)], 0.009, -8, 1500), -17),
                   (clip(SFX1 + "slam_03.ogg", -6, seconds=0.45), -19), (lowpass(clip(BREAK + "falling_05.ogg", -4, seconds=0.45), 3000), -23, 0.02))
    sheets = lowpass(clip(BREAK + "metal_falling_01.ogg", -5, 0.4, 0.3), 2600)
    out = blend((whine, -23), (oil, -21), (shake, -26), (work[0], -29, 0.55), (work[1], -30, 1.5), (start, -20), (ground, -15.5, down - 0.02), (sheets, -27, down + 0.05))
    return fade(fit(hall(out, rnd, 0.7, 0.15, 0.4, 1.1), 3.25), 0, 0.25)
