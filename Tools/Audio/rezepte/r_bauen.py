"""Planet Harvest · sound recipes: building. Build mode is a hologram, what it places is steel.

Hologram (Build*, LinkPick, LogisticsView, DemolishMode, PlaceInvalid): glassy ticks and air, light, never a key press.
Steel (Place*, MoveLift, Demolish, Upgrade): recorded hits over synthetic weight, then the device's own current.
Beam (Link*): the tractor beam as an energy zip, up when it connects, down when it lets go."""
import numpy as np
from au_core import *
from rezepte.h_aktion import *


def BuildOpen(v, rnd):
    """The blueprint unfolds: paper-light rustle (recording, only its highs), air rising, four glass notes D-A-D-F# opening
    one after the other so close that they are one gesture."""
    sheet = highpass(take(HA + "paper_01.ogg", 0.3, 2), 1800)
    rise = air(0.32, rnd, 700, 4200, 0.09, 1.0)
    notes = [(glass(f, 0.3 - 0.02 * k, 0.05, 0.22), -5 + k, 0.034 * k) for k, f in enumerate((D5, A5, D6, FS6))]
    return end(small_room(mix((top(sheet), -14), (rise, -13), (tick(3200, rnd), -12), *notes), rnd, 0.35, 0.16, 0.7), 0.48, 0.16)


def BuildClose(v, rnd):
    """The hologram folds: the same notes falling and drawn together, air closing downwards, a small soft tap as it is gone."""
    sheet = highpass(take(HA + "paper_04.ogg", 0.2, 1, onset=-12), 1800)
    fall = air(0.24, rnd, 3600, 600, 0.015, 1.0)
    notes = [(glass(f, 0.2, 0.032, 0.2), -2 - k, 0.03 * k) for k, f in enumerate((D6, A5, D5))]
    tap = thud(0.07, 230, rnd, 0.01, 1.4)
    return end(small_room(mix((top(sheet), -16), (fall, -13), (tick(2600, rnd), -13), *notes, (tap, -11, 0.15)), rnd, 0.25, 0.12, 0.6), 0.4, 0.14)


def BuildPick(v, rnd):
    """A point of light tapped: glass tick with its beating partner, a grain of air."""
    f = (A6, FS6)[v]
    puff = air(0.05, rnd, 3000, 5200, 0.004, 1.2)
    return end(small_room(mix((glass(f, 0.12, 0.014, 0.18, 0.0008), 0), (glass(f * 0.667, 0.1, 0.011, 0.1), -8), (tick(3800, rnd, 0.0012), -7), (puff, -17)),
                          rnd, 0.12, 0.1, 0.7), 0.16, 0.05)


def BuildRotate(v, rnd):
    """One notch of a ratchet made of light: two tiny contacts 22 ms apart, the second lower and duller."""
    f = (1480, 1320)[v]
    lead = mix((tick(3400 - 300 * v, rnd, 0.0012, 2.2), 0), (glass(f, 0.05, 0.007, 0.3, 0.0006), -4))
    after = mix((tick(1900, rnd, 0.0016, 2.0), 0), (glass(f * 0.75, 0.06, 0.009, 0.2, 0.0006), -3))
    return end(small_room(mix((lead, 0), (after, -4, 0.022 + 0.003 * v)), rnd, 0.1, 0.08, 0.6), 0.13, 0.05)


def BuildSnap(v, rnd):
    """Magnetic click: the pull (a chirp falling within 9 ms), the stop, a glass edge that rings briefly."""
    pull = osc(glide(0.016, 2400, 420, 0.5), 0.016) * line(0.016, [(0, 0.3), (0.009, 1), (0.016, 0)])
    stop = mix((tick(2100, rnd, 0.002, 1.8), 0), (plate(0.08, 760, rnd, 0.01, 0.7), -3), (thud(0.05, 260, rnd, 0.008), -5))
    edge = glass(A5 * 2, 0.11, 0.016, 0.2)
    return end(small_room(mix((top(pull), -5), (stop, 0, 0.011), (edge, -8, 0.013)), rnd, 0.12, 0.1, 0.6), 0.17, 0.06)


def BuildLevel(v, rnd):
    """One step of a scale: the same glass note twice, 48 ms apart, the first only a hint. Same pitch, so it says neither
    up nor down."""
    hint = mix((glass(D6, 0.07, 0.010, 0.25), 0), (tick(3000, rnd, 0.0012), -7))
    step = mix((glass(D6, 0.13, 0.02, 0.25), 0), (glass(D5, 0.1, 0.015, 0.1), -7), (tick(2400, rnd, 0.0015), -8))
    return end(small_room(mix((hint, -6), (step, 0, 0.048)), rnd, 0.12, 0.1, 0.6), 0.19, 0.06)


def PlaceSmall(v, rnd):
    """Mast, hopper or robot set down: the steel foot strikes the ground (recorded hit, weight, grit), two bolts shoot home,
    then a short warm blip: it has current."""
    foot = take((HA + "metal_01.ogg", RD + "metal_hit_05.ogg", HA + "metal_06.ogg")[v], 0.3, (-1, 1, -2)[v])
    frame = plate(0.25, (262, 305, 228)[v], rnd, 0.034, 0.65)
    weight = thud(0.2, (108, 118, 98)[v], rnd, 0.034)
    grit = pour(0.14, rnd, pebbles(STONES_A if v != 1 else STONES_B), [130, 60, 15], (-4, 4))
    first, second = ((0.13, 0.205), (0.12, 0.185), (0.15, 0.235))[v]
    bolts = [(mix((take((HB + "switch_01.ogg", HA + "switch_01.ogg", RPG + "metalLatch.ogg")[(v + k) % 3], 0.08, -4 + 2 * k), 0),
                   (plate(0.08, 540 + 90 * k, rnd, 0.012, 0.7), -6), (thud(0.05, 190, rnd, 0.009), -6)), -5 - k, at)
             for k, at in enumerate((first, second))]
    low, high = ((D5, A5), (A4, D5), (D5, FS5))[v]
    seconds = 0.24
    f = line(seconds, [(0, low), (0.045, low), (0.075, high), (seconds, high)])
    blip = partials(f, seconds, [1, 0.35, 0.15, 0.06]) * line(seconds, [(0, 0), (0.008, 0.8), (0.08, 1), (seconds, 0)], 0.6)
    out = crisp(mix((foot, 0), (frame, -5), (weight, -5), (grit, -9, 0.006), *bolts), 4, 1100)
    return end(small_room(mix((top(out), 0), (top(blip), -13, second + 0.075)), rnd, 0.3, 0.14, 0.5), 0.72, 0.14)


def PlaceLarge(v, rnd):
    """A building of up to sixteen metres comes down. Ground: deep thud, earth and stones pressed aside. Frame: two recorded
    slabs of steel and long low panel modes. Then the feet settle hydraulically (a hiss sinking, a cylinder groaning
    down), dust drifts, and at the end the building's current rises to a warm D."""
    hit = take((RD + "metal_hit_04.ogg", HA + "slam_07.ogg", RD + "metal_hit_03.ogg")[v], 0.45, (-5, -4, -6)[v])
    slab = take((HA + "metal_08.ogg", HA + "metal_04.ogg", HA + "metal_09.ogg")[v], 0.6, (-3, -5, -4)[v])
    frame = plate(0.8, (118, 131, 105)[v], rnd, 0.095, 0.85)
    weight = thud(0.6, (56, 62, 51)[v], rnd, 0.1, 1.9, 0.8, 2.4)
    stones = pour(0.5, rnd, pebbles((STONES_A, STONES_B, STONES_A)[v], 0.07), [170, 110, 50, 25, 10], (-9, 3))
    dust = shaped_noise(1.0, rnd, [(150, -14), (500, -3), (1200, 0), (3500, -8), (9000, -26)]) * line(1.0, [(0, 0), (0.05, 1), (0.25, 0.5), (1.0, 0)])
    settle = (0.27, 0.23, 0.31)[v]
    hiss = highpass(take("oga_steam/steam hisses - Marker #%d.wav" % (v + 1), 0.42, -9, out=0.3), 700)
    hiss = lowpass(hiss, 5200)
    length = 0.34
    f = glide(length, (178, 196, 165)[v], (112, 121, 100)[v], 0.8)
    groan = partials(f, length, [0.6, 1, 0.8, 0.6, 0.4, 0.3, 0.2, 0.1], 8, rnd) * (0.8 + 0.2 * osc(27, length)) * line(length, [(0, 0), (0.03, 1), (0.24, 0.8), (length, 0)])
    stop = mix((take(HA + "metal_03.ogg", 0.2, -3), 0), (plate(0.25, 210, rnd, 0.035, 0.6), -4), (thud(0.14, 100, rnd, 0.025), -4))
    seconds = 0.75
    f = line(seconds, [(0, D3 / 2), (0.32, D3), (seconds, D3)], 0.8)
    power = partials(f, seconds, [0.5, 1, 0.75, 0.6, 0.42, 0.32, 0.22, 0.15], 4, rnd)
    power = sweep(power, "low", glide(seconds, 300, 2400, 0.6), 0.9, 20) * line(seconds, [(0, 0), (0.3, 1), (0.42, 0.8), (seconds, 0)])
    ready = mix((warm(D5, 0.32, 0.08), 0), (warm(A5, 0.28, 0.07), -5, 0.012))
    impact = crisp(mix((hit, 0), (slab, -3, 0.008), (frame, -5), (weight, -3), (stones, -8, 0.015)), 5, 700)
    out = mix((top(impact), 0), (top(dust), -21, 0.03), (hiss, -13, settle), (top(groan), -15, settle), (stop, -9, settle + length - 0.03),
              (top(power), (-15, -14, -17)[v], settle + length + 0.02), (ready, -16, settle + length + 0.33))
    return end(small_room(out, rnd, 0.8, 0.2, 0.4), (1.4, 1.36, 1.45)[v], 0.25)


def PlacePart(v, rnd):
    """A plate or wall jumps into the 4 m grid: the magnets pull (a few ms of falling hum), one edge touches, then the panel
    lies flush, big sheet steel answering low and dense, damped at once by its neighbours. Four panels: other size,
    other recorded clack, other gap between the two contacts."""
    size = (205, 240, 182, 262)[v]
    gap = (0.019, 0.027, 0.014, 0.034)[v]
    edge = mix((take((HB + "switch_01.ogg", RD + "metal_hit_06.ogg", HB + "switch_02.ogg", HA + "hit_01.ogg")[v], 0.06, -2), 0),
               (tick(2400 + 200 * v, rnd, 0.002), -5))
    clack = take((RD + "metal_hit_05.ogg", HA + "metal_03.ogg", RD + "metal_hit_02.ogg", HA + "metal_06.ogg")[v], 0.24, (0, -1, -2, 1)[v])
    panel = plate(0.34, size, rnd, 0.042, 0.8)
    sheet = plate(0.2, size * 3.1, rnd, 0.02, 0.7)
    weight = thud(0.14, size * 0.55, rnd, 0.024)
    pull = osc(glide(0.03, 620, 190, 0.6), 0.03, "tri") * line(0.03, [(0, 0.2), (0.02, 1), (0.03, 0)])
    out = mix((edge, -4), (pull, -13), (clack, 0, gap), (panel, -4, gap), (sheet, -10, gap), (weight, -5, gap))
    return end(small_room(crisp(out, 3, 1200), rnd, 0.28, 0.13, 0.5), 0.46, 0.14)


def PlaceInvalid(v, rnd):
    """Not here: two short low buzzes, the second a step lower; hologram timbre (two detuned reeds) behind a soft filter,
    each with a dull touch."""
    layers = []
    for at, f, level in ((0, 208, 0), (0.105, 185, -1)):
        reed = partials(f, 0.085, [0.7, 1, 0.8, 0.55, 0.4, 0.25, 0.15]) + partials(f * 1.021, 0.085, [0.7, 1, 0.8, 0.55, 0.4, 0.25])
        reed = lowpass(reed, 1300) * line(0.085, [(0, 0), (0.006, 1), (0.05, 0.75), (0.085, 0)])
        layers += [(top(reed), level, at), (thud(0.05, 210, rnd, 0.008), level - 9, at), (tick(1500, rnd), level - 16, at)]
    return end(small_room(mix(*layers), rnd, 0.15, 0.08, 0.4), 0.3, 0.08)


def MoveLift(v, rnd):
    """A building is taken up: two latches let go, the foot leaves the ground with a small scrape, and a hover hum climbs from
    D to A, fluttering faster as it takes the weight, air drawn up with it."""
    latch = mix((take(HA + "metal_06.ogg", 0.16, 2), 0), (plate(0.14, 420, rnd, 0.02, 0.7), -5), (thud(0.1, 140, rnd, 0.018), -5))
    second = take(HB + "switch_01.ogg", 0.08, -3)
    scrape = pour(0.16, rnd, pebbles(STONES_B), [60, 110, 40], (-3, 5))
    seconds = 0.5
    f = line(seconds, [(0, D3), (0.3, A3), (seconds, A3)], 0.8)
    hum = partials(f, seconds, [0.7, 1, 0.6, 0.5, 0.3, 0.2, 0.1], 7, rnd) + 0.5 * partials(f * 1.006, seconds, [0.7, 1, 0.6, 0.4])
    hum *= (0.78 + 0.22 * osc(glide(seconds, 11, 24), seconds)) * line(seconds, [(0, 0), (0.22, 1), (0.3, 0.9), (seconds, 0)])
    hum = sweep(hum, "low", glide(seconds, 450, 2300, 0.7), 0.9, 20)
    draw = air(0.42, rnd, 500, 2600, 0.2, 0.9)
    return end(small_room(mix((crisp(latch, 3), 0), (second, -5, 0.052), (scrape, -12, 0.03), (top(hum), -6, 0.04), (draw, -14, 0.05)), rnd, 0.3, 0.12, 0.5), 0.6, 0.12)


def Demolish(v, rnd):
    """The reverse of placing: an impact wrench loosens the bolts (short bursts of blows, higher as they come free), the frame
    drops apart (recorded falling metal and debris over the panel's modes), single parts clatter after it."""
    layers = []
    at = 0.0
    for burst, blows in enumerate(((5, 4), (4, 5), (7,))[v]):
        for k in range(blows):
            blow = mix((take((HA + "hit_01.ogg", RD + "metal_hit_06.ogg", HA + "hit_02.ogg")[v], 0.045, -3 + 2 * burst + 0.5 * k), 0),
                       (plate(0.05, 640 + 110 * burst + 30 * k, rnd, 0.008, 0.8), -4))
            layers.append((blow, -7 + rnd.uniform(-1.5, 1), at))
            at += 0.0255 + rnd.uniform(-0.002, 0.002)
        at += 0.035
    fall = at + 0.01
    parts = take(RD + ("metal_falling_02.ogg", "metal_falling_01.ogg", "metal_falling_03.ogg")[v], 0.7, (-3, -2, -5)[v], onset=-12)
    crash = take((RD + "breaking_02.ogg", HA + "metal_04.ogg", RD + "breaking_03.ogg")[v], 0.5, -2, onset=-14)
    panel = plate(0.5, (150, 172, 134)[v], rnd, 0.06, 0.85)
    weight = thud(0.3, (84, 92, 78)[v], rnd, 0.05)
    rubble = pour(0.5, rnd, pebbles(STONES_A if v else STONES_B), [120, 90, 45, 25, 10], (-8, 3))
    layers += [(parts, 0, fall), (crash, -2, fall), (panel, -6, fall), (weight, -5, fall), (rubble, -9, fall + 0.02)]
    for k in range(3):
        file = ("clink1_0.wav", "clink2.wav", "clink3.wav")[(k + v) % 3]
        when = fall + 0.2 + 0.1 * k + rnd.uniform(-0.03, 0.03)
        layers += [(take("oga_metal_impact/" + file, 0.13, -7 + rnd.uniform(-2, 2)), -9 - 3 * k, when),
                   (plate(0.12, rnd.uniform(420, 700), rnd, 0.018, 0.7), -12 - 3 * k, when)]
    return end(small_room(shelf(mix(*layers), 3500, -3), rnd, 0.4, 0.15, 0.45), 1.12, 0.22)


def DemolishMode(v, rnd):
    """Careful: a low two-tone falling a fourth (D-A), hologram reeds with a slow rough beat, a dull touch at each onset."""
    layers = []
    for at, f, length in ((0, D4, 0.15), (0.15, A3, 0.26)):
        tone = partials(f, length, [0.8, 1, 0.6, 0.45, 0.25, 0.15]) + 0.8 * partials(f * 1.012, length, [0.8, 1, 0.6, 0.45, 0.25])
        tone = lowpass(tone, 1900) * line(length, [(0, 0), (0.008, 1), (length * 0.6, 0.7), (length, 0)])
        layers += [(top(tone), 0, at), (thud(0.06, 230, rnd, 0.01), -10, at), (glass(f * 4, 0.12, 0.02, 0.2), -15, at)]
    return end(small_room(mix(*layers), rnd, 0.25, 0.12, 0.4), 0.48, 0.12)


def Upgrade(v, rnd):
    """The building rebuilds itself: servos run up and brake (two, in different gears), new plating slides along its rail and
    clacks home, then three warm notes rise through D major with a trace of glass on the last."""
    first = servo(0.3, 118 + 14 * v, 236, rnd, 13, 0.7)
    second = servo(0.3, 157, 294 - 30 * v, rnd, 11, 0.7)
    slide = take((RPG + "drawKnife2.ogg", HB + "metal_01.ogg")[v], 0.36, (-7, -5)[v], onset=-14, out=0.1)
    rail = air(0.32, rnd, 700, 1900, 0.06, 1.0)
    home = mix((take((HA + "metal_06.ogg", RD + "metal_hit_05.ogg")[v], 0.25, 0), 0), (plate(0.3, 226 + 40 * v, rnd, 0.04, 0.75), -5), (thud(0.14, 120, rnd, 0.024), -5))
    start = take(HB + "switch_01.ogg", 0.08, -2)
    at = (0.56, 0.62)[v]
    notes = ((D5, FS5, A5), (A4, D5, FS5))[v]
    rise = [(warm(f, 0.24 + 0.1 * (k == 2), 0.06 + 0.04 * (k == 2)), -10 + k, at + 0.1 + 0.085 * k) for k, f in enumerate(notes)]
    out = mix((start, -4), (first, -8, 0.01), (second, -9, 0.2 + 0.05 * v), (slide, -7, at - 0.33), (rail, -17, at - 0.33), (crisp(home, 3), 0, at),
              *rise, (glass(notes[2] * 2, 0.3, 0.06, 0.2, 0.006), -20, at + 0.27))
    return end(small_room(out, rnd, 0.45, 0.15, 0.5), 1.3 + 0.05 * v, 0.22)


def LinkPick(v, rnd):
    """The link tool takes hold of a source: a glass blip sliding up a fourth, a spark of the beam at its start."""
    seconds = 0.13
    f = line(seconds, [(0, A5), (0.012, A5), (0.045, D6), (seconds, D6)])
    slide = (osc(f, seconds) + 0.7 * osc(f * 1.0065, seconds) + 0.22 * osc(f * 2.74, seconds)) * line(seconds, [(0, 0), (0.003, 0.8), (0.04, 1), (0.075, 0.35), (0.105, 0.08), (seconds, 0)])
    spark = air(0.07, rnd, 1800, 4600, 0.003, 2.0) * (0.6 + 0.4 * osc(110, 0.07, "tri"))
    return end(small_room(mix((top(slide), 0), (spark, -8), (tick(3000, rnd, 0.0015), -8)), rnd, 0.14, 0.1, 0.6), 0.19, 0.06)


def LinkSet(v, rnd):
    """The beam reaches out and holds: an energy zip upwards, a small snap where it connects, then glass D-A, the second
    note longer with the beam's flutter in it."""
    out = zip_(0.17, 190, 1250, rnd)
    snap_ = mix((tick(2600, rnd, 0.002), 0), (glass(A5, 0.06, 0.01, 0.5), -4), (thud(0.06, 240, rnd, 0.01), -4))
    hold = glass(A5, 0.3, 0.07, 0.22, 0.003) * (0.85 + 0.15 * osc(23, 0.3))
    body = warm(A4, 0.24, 0.06)
    return end(small_room(mix((out, -2), (snap_, -4, 0.155), (glass(D5, 0.16, 0.05, 0.25), -4, 0.17), (hold, -2, 0.255), (body, -12, 0.255)), rnd, 0.35, 0.15, 0.6), 0.58, 0.15)


def LinkUndo(v, rnd):
    """The beam lets go: the same zip falling, slower at the end, a few last sparks, a dull glass drop."""
    seconds = 0.32
    away = zip_(seconds, 1200, 150, rnd, 0.75)
    sparks = highpass(clicks(0.28, rnd, np.linspace(240, 20, 64)), 900)
    sparks = bandpass(sparks, 3000, 0.8)
    drop = mix((glass(D5, 0.14, 0.03, 0.2), 0), (thud(0.08, 180, rnd, 0.014), -3))
    return end(small_room(mix((away, 0), (top(sparks), -13, 0.05), (tick(2400, rnd, 0.002), -9), (drop, -11, 0.25)), rnd, 0.28, 0.13, 0.5), 0.5, 0.14)


def LogisticsView(v, rnd):
    """The overlay is drawn line by line: a narrow band of air sweeping across, chopped by the lines, a glass partial riding
    on it, faint grid ticks. Ends open, without up or down, because it plays for on and off."""
    seconds = 0.36
    f = concat(glide(seconds * 0.55, 900, 2600), glide(seconds * 0.45, 2600, 2000))
    f = np.interp(np.linspace(0, 1, n_of(seconds)), np.linspace(0, 1, len(f)), f)
    lines = 0.62 + 0.38 * osc(56, seconds, "tri")
    shape = line(seconds, [(0, 0), (0.03, 1), (0.2, 0.7), (seconds, 0)])
    scan = sweep(noise(seconds, rnd), "band", f, 3.5, 24) * lines * shape
    rider = (osc(f / 2, seconds) + 0.6 * osc(f / 2 * 1.0065, seconds) + 0.15 * osc(f * 1.37, seconds)) * shape * (0.8 + 0.2 * lines)
    ticks = [(glass(rnd.choice([A5, D6, E6]) * 2, 0.04, 0.007, 0.1), -17 - k, 0.036 * k) for k in range(7)]
    return end(small_room(mix((top(scan), -1), (top(rider), -8), (tick(2800, rnd, 0.0015), -10), *ticks), rnd, 0.25, 0.13, 0.6), 0.44, 0.12)
