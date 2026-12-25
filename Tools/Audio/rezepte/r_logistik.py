"""Planet Harvest · sound recipes: tractor-beam chains, ports and containers of the orbital cannon.

The beam is the game's conveyor and sounds everywhere: breath tuned to an open D chord rather than a tone, so that ten
of them add up to more air and not to a drone. Everything that happens to a chain is made of the same notes: the packet
plucks one of them, the jam lets them stutter and sink, the break lets them fall. Ports and containers are steel.
"""
from rezepte.h_gebaeude import *

BREAK, SFX1, SFX2 = "rubberduck_break/bfh1_", "rubberduck_100a/", "rubberduck_100b/sfx100v2_"


def BeamHum(v, rnd):
    """Bands of noise only a few hertz wide on D3 A3 D4 F#4 A4 D5 A5, each breathing by itself (no phase to beat against
    the neighbour's), a little open air above whose brightness wanders once per loop, a trace of a real tone."""
    s = 3.5
    notes = [(146.8, -9, 5), (220.0, -3, 6), (293.7, 0, 6), (370.0, -7, 7), (440.0, -3, 8), (587.3, -5, 10), (880.0, -11, 14), (1174.7, -17, 18)]
    breath = 0
    for hertz, level, width in notes:
        band = around(noise(s, rnd), lambda y: bandpass(y, hertz, hertz / width)) + around(noise(s, rnd), lambda y: bandpass(y, hertz * 1.004, hertz / width))
        breath = breath + band / np.sqrt(np.mean(band ** 2)) * db(level) * sway(s, rnd, 0.2, (1, 2))
    breath = even(breath, s, 0.55, 0.25)
    t = times(s)
    centre = 1500 * 2 ** (0.6 * np.sin(2 * np.pi * t / s))
    open_air = around(shaped_noise(s, rnd, [(200, -24), (700, -4), (1500, 0), (3500, -7), (9000, -22), (16000, -40)]),
                      lambda y: sweep(y, "band", np.tile(centre, 3), 0.9))
    trace = tone(s, 293.7, [1, 0.35, 0.12], rnd, 6, 1, 0.6, 2) + 0.6 * tone(s, 440, [1, 0.2], rnd, 6, 2, 0.6, 2)
    return bed((breath, -20), (open_air, -26.5), (trace, -29))


def BeamPacket(v, rnd):
    """A grain of the beam plucked: D5, E5, F#5 or A5. Round tone with a glassy overtone that is gone at once, a puff of
    the air it pushes, a hair of upward bend as it passes the ring of the mast."""
    hertz = [587.33, 659.26, 739.99, 880.0][v]
    s = 0.2
    t = times(s)
    bend = hertz * 2 ** (-0.05 * np.exp(-t / 0.012))
    long = [0.030, 0.027, 0.025, 0.022][v]
    core = osc(bend, s) * 0.5 ** (t / long) + 0.36 * osc(bend * 2.004, s) * 0.5 ** (t / (long * 0.5))
    glass = osc(bend * [3.93, 4.12, 3.84, 3.71][v], s) * 0.5 ** (t / 0.007)
    soft = 1 - np.exp(-t / 0.0022)
    puff = bandpass(noise(s, rnd), hertz * [1.9, 1.6, 2.1, 1.5][v], 1.5) * 0.5 ** (t / [0.014, 0.018, 0.012, 0.016][v]) * soft
    out = blend((core * soft, -20), (glass * soft, -33), (puff, -25.5))
    return fade(fit(reverb(out, rnd, 0.3, 0.12, 0.5, 0.006), 0.21), 0, 0.08)


def BeamJam(v, rnd):
    """The flow bunches up: the beam's chord stutters slower and slower and sinks, lumps knock together, then a low
    double hum a semitone apart says that nothing moves. Rough, not loud."""
    layers, at = [], 0.0
    for k in range(5):
        long = 0.05 + 0.012 * k
        f = 2 ** (-(0.12 * k + 0.03 * k * k))
        x = sum(a * osc(glide(long, h * f, h * f * 0.93), long, "tri") for h, a in ((293.7, 1), (440, 0.7), (587.3, 0.4)))
        x = x + 0.7 * bandpass(noise(long, rnd), 1300 * f, 1.5)
        layers.append((lowpass(x, 3200) * np.sin(np.linspace(0, np.pi, n_of(long))) ** 0.5, -20 - 0.4 * k, at))
        if k in (0, 1, 3):
            layers.append((lowpass(clip(BREAK + ("rock_falling_02.ogg", "hit_08.ogg", "", "rock_falling_08.ogg")[k], -3, seconds=0.12), 2800), -23, at + 0.004))
        at += long + 0.018 + 0.016 * k
    long = 0.42
    hum = partials(116.5, long, [0.5, 1, 0.8, 0.55, 0.4, 0.3, 0.2, 0.12]) + partials(123.5, long, [0.5, 1, 0.8, 0.5, 0.35, 0.25, 0.15, 0.1])
    hum = lowpass(hum, 1100) * adsr(long, 0.02, 0.1, 0.75, 0.3, 1.8)
    out = blend(*layers, (hum, -18.5, at - 0.03))
    return fade(fit(hall(out, rnd, 0.4, 0.12), 0.87), 0, 0.2)


def BeamBreak(v, rnd):
    """The line snaps: a dry crack at the mast's ring, the beam's note whipping down two octaves, a shower of small
    sparks that thins out, a breath of air closing the gap."""
    crack = blend((highpass(noise(0.012, rnd) * decay(0.012, 0.0022), 500), -18), (struck(rnd, 0.22, [(690, 0.016, 1), (1130, 0.016, 0.9), (1870, 0.012, 0.6), (2960, 0.008, 0.35)], 0.001), -19))
    fall = glide(0.24, 1174.7, 220, 0.55)
    whip = (osc(fall, 0.24) + 0.5 * osc(fall * 1.507, 0.24) + 0.3 * osc(fall * 2.02, 0.24, "tri")) * decay(0.24, 0.06)
    n = n_of(0.5)
    sparks = clicks(0.5, rnd, np.linspace(260, 10, n), 1.6)
    sparks = bandpass(sparks, 3100, 1.1) + 0.7 * bandpass(sparks, 1500, 2)
    arc = clip("oga_electricity/groundhit.wav", -7, seconds=0.35)
    out = blend((crack, -18), (whip, -16.5, 0.003), (sparks * decay(0.5, 0.13), -24, 0.01), (lowpass(arc, 5500), -24, 0.004), (air(0.3, rnd, 3000, 900, 0.03, 0.05), -28, 0.03))
    return fade(fit(hall(lowpass(out, 9000), rnd, 0.5, 0.16, 0.5), 0.66), 0, 0.2)


def PortFlow(v, rnd):
    """Material shot into a sheet-steel duct: tighter and brighter than the stores, single lumps rapping on the wall, the
    duct singing dully, the draught behind it."""
    s = 2.5
    rubble = [source(BREAK + f) for f in ("falling_01.ogg", "breaking_01.ogg", "rock_breaking_01.ogg", "misc_06.ogg", "falling_05.ogg")]
    pour = even(rain(rubble, s, rnd, 0.07, 60, 4, None, 5), s, 0.8, 0.08)
    pour = around(body(pour, DUCT, 0.6), lambda y: eq(y, [(80, -20), (250, -4), (600, 0), (2000, -1), (4000, -7), (9000, -18), (16000, -34)]))
    knocks = pebbles(s, rnd, 46, DUCT, 11)
    draught = shaped_noise(s, rnd, [(90, -22), (200, -3), (392, 0), (800, -8), (1800, -20), (6000, -44)]) * sway(s, rnd, 0.15, (2, 3, 5))
    return even(bed((pour, -20.5), (knocks, -23), (draught, -27)), s, 0.6)


def MastSink(v, rnd):
    """The ground gives way: the mast's tube groans as it takes the load (stick and slip, falling), earth crumbles, the
    foot sits down with a thud and the tube trembles after it."""
    long = 0.62
    n = n_of(long)
    wander = np.interp(np.arange(n), np.arange(0, n + 900, 900), rnd.standard_normal(len(np.arange(0, n + 900, 900))))
    f = glide(long, 172, 104, 1.3) * 2 ** (0.035 * wander)
    slip = partials(f, long, [0.5, 1, 0.9, 0.7, 0.55, 0.45, 0.3, 0.25, 0.15, 0.1]) * (0.65 + 0.35 * np.sign(np.sin(2 * np.pi * np.cumsum(glide(long, 34, 17)) / SR)))
    groan = lowpass(body(slip, tube(147, 0.06), 0.45, loop=False), 2400)[:n] * line(long, [(0, 0.3), (0.05, 0.9), (0.3, 1), (0.52, 0.6), (0.62, 0)])
    creak = lowpass(fade(cut(pitch(source(SFX1 + "door_01.ogg"), -9), 1.2, 1.2 + long), 0.02, 0.2), 1900)
    earth = grains(source(BREAK + "falling_04.ogg"), 0.9, rnd, 0.07, 40, 4) * line(0.9, [(0, 0.4), (0.4, 0.7), (0.62, 1), (0.9, 0)])
    foot = blend((struck(rnd, 0.45, [(82, 0.05, 0.8), (138, 0.05, 1), (226, 0.04, 0.9), (372, 0.024, 0.6), (640, 0.013, 0.3)], 0.008, -8, 1500), -17),
                 (clip(SFX1 + "slam_03.ogg", -4, seconds=0.4), -19))
    shiver = struck(rnd, 0.4, tube(294, 0.06), 0.003)
    out = blend((groan, -18.5), (creak, -22), (lowpass(earth, 3600), -22.5), (foot, -16.5, 0.6), (shiver, -26, 0.615))
    return fade(fit(hall(out, rnd, 0.6, 0.14, 0.4), 1.2), 0, 0.2)


def ContainerFillLoop(v, rnd):
    """Bulk material pouring into a closed steel vessel several metres tall, heard through its wall: the pour is dark and
    far inside, the vessel answers long and low, only the grains that hit the wall itself are bright."""
    s = 3.0
    rubble = [source(BREAK + f) for f in ("falling_04.ogg", "falling_05.ogg", "misc_07.ogg")] + [source("oga_cave_in/cave_in_-_starninjas.ogg")]
    pour = even(rain(rubble, s, rnd, 0.15, 60, 3, None, 4), s, 0.8, 0.1)
    pour = around(body(pour, VESSEL, 0.6), lambda y: reverb(eq(y, [(60, -14), (140, -3), (300, -1), (900, 1), (1800, -4), (4000, -15), (9000, -34)]), rnd, 1.7, 0.45, 0.35, 0.02, 0.4, 1.6, keep_tail=False))
    wall = around(pebbles(s, rnd, 40, VESSEL[3:], 14), lambda y: reverb(y, rnd, 1.2, 0.25, 0.5, keep_tail=False))
    ticks = pebbles(s, rnd, 18, [(1420, 0.010, 1), (2160, 0.007, 0.7), (3050, 0.004, 0.4)], 14)
    boom = shaped_noise(s, rnd, [(50, -18), (95, -2), (170, 0), (290, -6), (700, -24), (3000, -50)]) * sway(s, rnd, 0.2, (2, 3, 5))
    return bed((pour, -20), (wall, -24), (ticks, -28), (boom, -29)) * sway(s, rnd, 0.06)


STEEL_LID = [(148, 0.09, 0.8), (229, 0.09, 1), (351, 0.07, 0.95), (512, 0.05, 0.75), (774, 0.033, 0.5), (1180, 0.02, 0.3), (1890, 0.01, 0.16)]


def _bolt(rnd, scale, heavy):
    """A locking bolt as thick as an arm shot into (or out of) its socket."""
    bolt = [(275 * scale, 0.03, 0.9), (431 * scale, 0.028, 1), (703 * scale, 0.02, 0.8), (1190 * scale, 0.012, 0.5), (2070 * scale, 0.006, 0.28)]
    return blend((struck(rnd, 0.28, bolt, 0.002), -18), (clip(BREAK + ("metal_hit_06.ogg", "metal_hit_02.ogg", "metal_hit_04.ogg")[heavy], -3 + heavy, seconds=0.22), -19))


def ContainerSeal(v, rnd):
    """The lid turns shut on its ring (drive and sliding steel), three bolts shoot home one after the other, the lid sits
    down on its seal, the pressure is let off, and the ready tone answers: D5 over A4, soft."""
    turn = 0.38
    n = n_of(turn)
    speed = np.sin(np.linspace(0.15, np.pi, n)) ** 0.6
    motor = spin(20 + 40 * speed, turn, [(4, 0.8), (6, 1), (8, 0.7), (14, 0.4), (21, 0.15)], rnd, 0.6) * speed
    rub = shaped_noise(turn, rnd, [(150, -16), (450, 0), (1300, -2), (3000, -9), (9000, -28)]) * speed
    rub = body(rub, STEEL_LID, 0.55, loop=False)[:n]
    bite = struck(rnd, 0.12, [(420, 0.014, 1), (770, 0.010, 0.7), (1500, 0.006, 0.35)], 0.0016)
    seat = blend((struck(rnd, 0.55, STEEL_LID, 0.005, -10, 2200), -17), (clip(SFX1 + "slam_03.ogg", -5, seconds=0.4), -19.5))
    ready = bell_tone(587.33, 0.55, rnd, 0.11, 0.005) + 0.7 * bell_tone(440.0, 0.55, rnd, 0.11, 0.005)
    out = blend((bite, -24), (motor, -24.5), (rub, -24.5), (_bolt(rnd, 1.08, 0), -19.5, 0.33), (_bolt(rnd, 1.0, 1), -18.5, 0.405), (_bolt(rnd, 0.93, 2), -17.5, 0.48),
                (seat, -17.5, 0.56), (air(0.4, rnd, 4800, 1500, 0.008, 0.075), -21.5, 0.6), (ready, -20.5, 0.74))
    return fade(fit(hall(out, rnd, 0.9, 0.15, 0.4, 1.2), 1.3), 0, 0.22)


def ContainerOpen(v, rnd):
    """The other way round: three bolts drawn in a quick row, the seal lets go with a sigh, the lid lifts on its rams and
    the empty vessel is heard opening beneath it."""
    lift = 0.46
    n = n_of(lift)
    speed = np.sin(np.linspace(0.05, np.pi, n)) ** 0.7
    rams = spin(24 + 9 * speed, lift, [(4.5, 0.4), (9, 1), (18, 0.55), (27, 0.3)], rnd) * speed
    mouth = shaped_noise(lift, rnd, [(80, -10), (200, 0), (500, -3), (1500, -9), (5000, -24)])
    mouth = body(sweep(mouth, "low", glide(lift, 450, 2600), 1.1) * speed, VESSEL, 0.6, loop=False)
    rest = struck(rnd, 0.35, STEEL_LID, 0.006, -14, 1600)
    out = blend((_bolt(rnd, 0.95, 2), -18.5), (_bolt(rnd, 1.02, 1), -19.5, 0.065), (_bolt(rnd, 1.1, 0), -20, 0.125), (air(0.35, rnd, 4600, 1500, 0.01, 0.07), -20.5, 0.15),
                (rams, -25, 0.2), (mouth, -21, 0.2), (rest, -23, 0.66))
    return fade(fit(hall(out, rnd, 0.8, 0.15, 0.4, 1.2), 0.97), 0, 0.2)
