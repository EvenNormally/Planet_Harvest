"""Planet Harvest · sound recipes: actions. What the player does with material and devices: unloading, containers,
stores, capsules, switching machines, the firing lever, climbing into vehicles.

Families: Unload* and *Load/Fill/Store share the same stones (h_aktion.pour); DeviceSwitchOn/Off are one relay played
up and down; FireLever runs into FireArmed (same steel, same D) and FireRefused is that lever not moving."""
import numpy as np
from au_core import *
from rezepte.h_aktion import *

INTAKE = [(238, 0.030, 0.8), (412, 0.026, 1.0), (655, 0.020, 0.8), (1040, 0.014, 0.6), (1730, 0.010, 0.4), (2650, 0.006, 0.3)]
BIN = [(131, 0.075, 0.7), (214, 0.080, 1.0), (347, 0.062, 1.0), (528, 0.050, 0.8), (811, 0.036, 0.6), (1290, 0.022, 0.45), (2140, 0.013, 0.3)]
FUNNEL = [(395, 0.034, 0.9), (640, 0.036, 1.0), (985, 0.028, 0.8), (1510, 0.018, 0.6), (2380, 0.012, 0.4)]


def UnloadLoop(v, rnd):
    """Material running out of the backpack into an intake: a dense stream of recorded stones, sparse bigger lumps, the
    sheet metal of the intake answering, and the rush of fines. Stones wrap around the end, noise is periodic."""
    seconds = 2.4
    t = times(seconds)
    swell = 1 + 0.25 * np.sin(2 * np.pi * 2 * t / seconds + 1) + 0.15 * np.sin(2 * np.pi * 5 * t / seconds)
    stream = pour(seconds, rnd, pebbles(STONES_A + STONES_B), 150 * swell, (-4, 6), wrap=True)
    lumps = pour(seconds, rnd, pebbles(STONES_A, 0.08), 11, (-11, -5), wrap=True)
    sheet = around(mix((stream, 0), (lumps, -2)), lambda x: vessel(x, rnd, INTAKE)[:len(x)])
    rush = shaped_noise(seconds, rnd, [(150, -26), (500, -9), (1600, -2), (3800, 0), (7000, -9), (13000, -24)]) * swell
    out = mix((stream, 0), (lumps, -5), (sheet, -10), (top(rush), -10))
    return around(out, lambda x: shelf(compress(top(x), -14, 2.5), 3200, -4))


def UnloadDone(v, rnd):
    """The last stones trickle out, then the intake flap latches softly: rubber seal, small steel tongue."""
    seconds = 0.3 if v == 0 else 0.26
    rattle = pour(seconds, rnd, pebbles(STONES_A if v == 0 else STONES_B), [95, 55, 26, 12, 5], (-7, 4))
    sheet = vessel(rattle, rnd, INTAKE)
    at = 0.235 if v == 0 else 0.2
    seal = thud(0.16, 128 + 14 * v, rnd, 0.026, 1.5)
    tongue = take(HB + "switch_01.ogg" if v == 0 else HA + "switch_01.ogg", 0.12, -4 + v)
    return end(small_room(crisp(mix((rattle, 0), (sheet, -9), (seal, -7, at), (tongue, -5, at + 0.01)), 3), rnd, 0.25, 0.1), 0.62)


def SaleChime(v, rnd):
    """Instant sale: two soft bars of a small wooden-metal chime, rising (A-D, A-E), and a pinch of glittering grains as if
    the material turned into light. Tiny on purpose: it is heard at every sale."""
    second = D6 if v == 0 else E6
    first = mallet(A5, 0.2, rnd, 0.045)
    then = mallet(second, 0.36, rnd, 0.075)
    halo = glass(second, 0.3, 0.05, 0.15, 0.01)
    dust = np.zeros(n_of(0.24))
    for _ in range(9):
        grain = glass(rnd.choice([D6, E6, FS6, A6]) * 2, 0.03, 0.006, 0.1)
        at = n_of(rnd.uniform(0.0, 0.2))
        dust[at:at + len(grain)] += grain * rnd.uniform(0.3, 1)
    gap = 0.066 + 0.01 * v
    return end(small_room(mix((first, -4), (then, 0, gap), (halo, -12, gap), (top(dust), -17, gap)), rnd, 0.35, 0.12), 0.55)


def UnloadEmpty(v, rnd):
    """Nothing in it: a knuckle on an empty steel box. The box's air (a short low note), three wall modes, a dull contact."""
    cavity = modal(0.2, [(236, 0.017, 1.0), (377, 0.013, 0.7), (590, 0.008, 0.4)], strike=noise(0.004, rnd) * decay(0.004, 0.001))
    wall = plate(0.16, 520, rnd, 0.016, 0.45)
    hit = take(HA + "metal_03.ogg", 0.16, 1)
    return end(small_room(mix((top(cavity), 0), (wall, -5), (hit, -4), (tick(1800, rnd), -7)), rnd, 0.2, 0.1), 0.3)


def ContainerLoad(v, rnd):
    """A load dropped into a stage container: the first lumps strike the floor of the big bin, the rest pours after them,
    the walls ring with every stone, a few late ones settle."""
    stones = pebbles((STONES_A if v == 0 else STONES_B) + [RD + "rock_breaking_01.ogg"], 0.07)
    fall = pour(0.55, rnd, stones, [150, 190, 130, 60, 26, 10], (-9, 4))
    lumps = pour(0.3, rnd, stones, [40, 26, 8], (-14, -7))
    walls = vessel(mix((fall, 0), (lumps, 0)), rnd, BIN, 0.4)
    floor = take(HA + ("metal_07.ogg" if v == 0 else "metal_09.ogg"), 0.4, -2 + v)
    drop = thud(0.3, 88 + 8 * v, rnd, 0.05)
    debris = take(RD + ("falling_05.ogg" if v == 0 else "falling_04.ogg"), 0.6, -2, skip=0.05 + 0.1 * v)
    out = mix((fall, 0, 0.008), (walls, -4, 0.008), (highpass(floor, 110), -6), (drop, -8), (debris, -8))
    return end(small_room(crisp(out, 3), rnd, 0.4, 0.14, 0.4), 0.88, 0.2)


def ContainerFull(v, rnd):
    """The lid falls shut (recorded door, weight, the rim's ring), a latch, then the ready signal: two warm notes rising D-A."""
    lid = take(HA + "slam_03.ogg", 0.34, -1)
    rim = plate(0.3, 236, rnd, 0.05, 0.5)
    weight = thud(0.22, 92, rnd, 0.036)
    latch = take(HA + "switch_02.ogg", 0.1, -5)
    ready = mix((warm(D5, 0.2, 0.06), -1), (warm(A5, 0.34, 0.085), 0, 0.125))
    return end(small_room(crisp(mix((highpass(lid, 90), -1), (rim, -7), (weight, -6), (latch, -5, 0.1), (ready, -7, 0.2)), 4), rnd, 0.35, 0.14), 0.78)


def HopperFill(v, rnd):
    """Gravel by hand into a funnel: a quick gush over thin sloping sheet, thinning out as the last stones circle down
    towards the neck, where the cone answers higher."""
    stones = pebbles(STONES_B if v == 0 else STONES_A)
    seconds = 0.5 + 0.06 * v
    gush = pour(seconds, rnd, stones, [170, 210, 120, 60, 34, 18, 8] if v == 0 else [120, 200, 170, 80, 36, 24, 8], (-6, 5))
    cone = vessel(gush, rnd, [(f * (1 + 0.07 * v), h, a) for f, h, a in FUNNEL])
    cone = mix((lowpass(cone, 1500) * line(len(cone) / SR, [(0, 1), (0.3, 0.3)]), 0),
               (highpass(cone, 900) * line(len(cone) / SR, [(0, 0.4), (0.25, 1)]), 0))
    fines = air(0.3, rnd, 2600, 4200, 0.012, 0.7)
    base = thud(0.14, 150, rnd, 0.022, 1.4)
    return end(small_room(mix((gush, 0), (top(cone), -4), (fines, -17), (base, -8)), rnd, 0.25, 0.1), 0.75, 0.15)


def StoreIn(v, rnd):
    """Material put away: a soft sack-like drop with a few stones shifting in it, and the lid's click."""
    drop = take(RPG + ("bookPlace3.ogg" if v == 0 else "bookPlace1.ogg"), 0.2, -2, onset=-14)
    weight = thud(0.14, 118 + 12 * v, rnd, 0.024, 1.4)
    stones = pour(0.13, rnd, pebbles(STONES_A if v == 0 else STONES_B), [130, 80, 25], (-7, 2))
    click = take(HB + ("switch_02.ogg" if v == 0 else "switch_01.ogg"), 0.08, -3)
    return end(small_room(crisp(mix((weight, -7), (drop, -2), (stones, -3), (click, -2, 0.15 + 0.015 * v)), 4), rnd, 0.22, 0.1), 0.45)


def StoreOut(v, rnd):
    """A scoop through loose material (stones dragged faster and faster, the scoop's edge scraping), then the click."""
    stones = pour(0.17, rnd, pebbles(STONES_B if v == 0 else STONES_A), [70, 130, 190, 120], (-4, 5))
    scrape = air(0.18, rnd, 1100, 3000, 0.02, 1.1)
    edge = take(RPG + ("drawKnife3.ogg" if v == 0 else "handleSmallLeather2.ogg"), 0.18, -4, onset=-16)
    click = take(HB + ("switch_01.ogg" if v == 0 else "switch_02.ogg"), 0.08, -1)
    body = thud(0.09, 165, rnd, 0.014, 1.3)
    at = 0.175 + 0.015 * v
    return end(small_room(mix((stones, -2), (scrape, -10), (edge, -9), (click, -1, at), (body, -9, at)), rnd, 0.22, 0.1), 0.45)


def CapsulePickup(v, rnd):
    """Salvage capsule jumps to the glove: magnet snap (steel on steel, a dull stop), then a short blip sliding up a fifth."""
    snap_hit = take("oga_metal_impact/" + ("clink3.wav" if v == 0 else "clink2.wav"), 0.12, -5 + 2 * v)
    stop = thud(0.08, 210, rnd, 0.012, 1.8)
    pull = air(0.07, rnd, 900, 3200, 0.05, 1.5)
    low = (D5, E5)[v]
    seconds = 0.26
    f = line(seconds, [(0, low), (0.03, low), (0.1, low * 1.498), (seconds, low * 1.498)])
    blip = partials(f, seconds, [1, 0.3, 0.12, 0.05]) * line(seconds, [(0, 0), (0.006, 0.8), (0.1, 1), (seconds, 0)], 0.6)
    shine = glass(low * 1.498 * 2, 0.2, 0.035, 0.2, 0.004)
    return end(small_room(mix((snap_hit, -4), (stop, -4), (pull, -16), (top(blip), -8, 0.055), (shine, -18, 0.13)), rnd, 0.25, 0.12), 0.5)


def CapsuleDrop(v, rnd):
    """A light metal canister lands and bounces: each hop shorter and weaker, each hit another recorded clink over the
    canister's own three modes, ground under the first."""
    files = ["clink1_0.wav", "clink3.wav", "clink2.wav"]
    hops = [(0, 0, 0), (0.125, -7, 1.5), (0.205, -13, 2.5), (0.25, -18, 3)] if v == 0 else [(0, 0, 0), (0.095, -5, -1), (0.175, -11, 1), (0.222, -16, 2), (0.248, -20, 2)]
    layers = [(thud(0.1, 170 - 20 * v, rnd, 0.016, 1.5), -11), (take(HB + "stones_01.ogg", 0.07, -3), -9)]
    for k, (at, level, shift) in enumerate(hops):
        layers.append((take("oga_metal_impact/" + files[(k + v) % 3], 0.14, -4 + shift), level, at))
        layers.append((plate(0.15, (610, 545)[v], rnd, 0.022, 0.6), level - 6, at))
    return end(small_room(crisp(mix(*layers), 1), rnd, 0.22, 0.1), 0.48)


def UplinkLoop(v, rnd):
    """The backpack's uplink: a warm hum on D breathing ten times per loop, small glassy data grains on a sixteenth grid
    (D major pentatonic, never the same twice within the loop), air drawn upwards with each pulse. All periods fit 2.4 s."""
    seconds, pulses, steps = 2.4, 10, 40
    t = times(seconds)
    n = len(t)
    beat = (t * pulses / seconds) % 1.0
    pulse = 0.68 + 0.32 * np.cos(2 * np.pi * (beat - 0.25))
    base = snap(D4, seconds)
    hum = np.zeros(n)
    for ratio, a in ((0.5, 0.55), (1, 1.0), (1.5, 0.45), (2, 0.4), (3, 0.2), (4, 0.09)):
        for spread in (-1, 1):
            hum += a * np.sin(2 * np.pi * snap(base * ratio + spread * 0.42, seconds) * t + rnd.uniform(0, 6.28))
    hum *= pulse
    data = np.zeros(n)
    for k in range(steps):
        if rnd.random() < 0.72:
            grain = glass(rnd.choice([D5, E5, FS5, A5, B5, D6, E6]) * 2, 0.07, 0.013, 0.15, 0.003) * rnd.uniform(0.25, 1.0)
            at = (n_of(k * seconds / steps) + np.arange(len(grain))) % n
            data[at] += grain
    draw = shaped_noise(seconds, rnd, [(300, -30), (900, -8), (2200, 0), (5000, -8), (10000, -30)]) * (0.15 + 0.85 * beat * (1 - beat ** 6))
    return mix((top(hum), 0), (top(data), -5), (top(draw), -12))


def DeviceOpen(v, rnd):
    """A device's panel unlocks: two-part catch (rubber, then the steel tongue), a small servo slides the cover up."""
    catch = take(HB + "misc_30.ogg", 0.07, -2)
    rubber = thud(0.07, 185, rnd, 0.011, 1.4)
    slide = servo(0.2, 175, 262, rnd, 9, 0.6)
    stop = take(HA + "switch_01.ogg", 0.05, 2)
    return end(small_room(crisp(mix((catch, 0), (rubber, -5), (slide, -10, 0.03), (stop, -11, 0.215)), 3), rnd, 0.18, 0.08), 0.36)


def _relay(rnd, shift):
    """The relay of both switch sounds: armature strikes, bounces once, coil can rings dully."""
    clack = take(HB + "switch_01.ogg", 0.09, -3 + shift)
    bounce = take(HB + "switch_02.ogg", 0.05, 1 + shift)
    can = plate(0.12, 390, rnd, 0.018, 0.5)
    return crisp(mix((clack, 0), (bounce, -6, 0.021), (can, -8), (thud(0.08, 190, rnd, 0.013, 1.6), -6)), 4)


def DeviceSwitchOn(v, rnd):
    """Relay clack, then current: a hum climbs from A to D and opens, a warm D on top says it runs."""
    seconds = 0.3
    f = line(seconds, [(0, A3), (0.1, D4), (seconds, D4)])
    rise = partials(f, seconds, [1, 0.6, 0.45, 0.3, 0.2, 0.12]) * line(seconds, [(0, 0), (0.05, 0.7), (0.12, 1), (seconds, 0)], 0.7)
    rise = sweep(rise, "low", glide(seconds, 500, 2600, 0.6), 0.8, 16)
    return end(small_room(mix((_relay(rnd, 1), 0), (top(rise), -9, 0.03), (warm(D5, 0.25, 0.06), -11, 0.12)), rnd, 0.22, 0.1), 0.48)


def DeviceSwitchOff(v, rnd):
    """The same relay opening, then the hum sags from D down through A and closes: spinning out, no signal."""
    seconds = 0.36
    f = line(seconds, [(0, D4), (0.05, D4), (0.2, A3), (seconds, D3)])
    sag = partials(f, seconds, [1, 0.6, 0.45, 0.3, 0.2, 0.12]) * line(seconds, [(0, 0), (0.012, 1), (seconds, 0)], 0.8)
    sag = sweep(sag, "low", glide(seconds, 2200, 350, 0.7), 0.8, 16)
    sigh = air(0.26, rnd, 1900, 600, 0.02, 1.0)
    return end(small_room(mix((_relay(rnd, -2), 0), (top(sag), -8, 0.02), (sigh, -15, 0.03)), rnd, 0.22, 0.1), 0.48)


def _tooth(rnd, k, shift=0.0):
    """One tooth of the firing lever's ratchet: heavy pawl on steel."""
    pawl = take(HA + ("tools_02.ogg", "metal_03.ogg", "hit_01.ogg")[k % 3], 0.09, -6 + shift)
    return top(mix((pawl, 0), (plate(0.1, 330 * 2 ** (shift / 12), rnd, 0.018, 0.75), -3), (thud(0.07, 165 * 2 ** (shift / 12), rnd, 0.012, 1.7), -4),
                   (tick(2300, rnd, 0.0025), -5)))


def FireLever(v, rnd):
    """The cannon's lever pulled for 0.8 s: the grip unlocks with a clunk, nine heavy ratchet teeth, first quick, then
    slower as the spring tightens, each a little higher; under them the spring winding up and a drone climbing from D to
    A. The pull stops just before 0.8 s: FireArmed belongs there."""
    layers = [(take(HA + "metal_01.ogg", 0.2, -5), -4), (thud(0.16, 95, rnd, 0.03), -3)]
    at, step = 0.075, 0.062
    for k in range(9):
        layers.append((_tooth(rnd, k, 0.55 * k), -5 + 0.5 * k, at))
        at += step
        step *= 1.07
    seconds = 0.86
    f = glide(seconds, D3 / 2, A3 / 2, 1.3)
    drone = partials(f, seconds, [0.6, 1, 0.8, 0.65, 0.5, 0.4, 0.3, 0.22, 0.15, 0.1], 6, rnd)
    drone = sweep(drone, "low", glide(seconds, 260, 1900, 1.2), 1.1, 24)
    shape = line(seconds, [(0, 0), (0.08, 0.25), (0.74, 1), (0.8, 0.8), (seconds, 0)])
    spring = comb(bandpass(noise(seconds, rnd), 900, 0.7), 210, 0.93, 0.35, tail=0.0)
    spring = sweep(spring, "band", glide(seconds, 600, 1900), 1.6, 24)
    layers += [(top(drone * shape), -13), (top(spring * shape), -13)]
    return end(small_room(crisp(mix(*layers), 3), rnd, 0.3, 0.12, 0.6), 0.97, 0.1)


def FireArmed(v, rnd):
    """The lever drops into its lock: a mass of steel (three recorded hits, thud, frame ringing) and at
    once the arming tone, low brass-like fifth D-A swelling and letting go. The heaviest sound a hand makes in the game."""
    lock = take(HA + "metal_09.ogg", 0.5, -4)
    bolt = take(RD + "metal_hit_04.ogg", 0.35, -3)
    teeth = take(HA + "metal_06.ogg", 0.3, 0)
    frame = plate(0.6, 196, rnd, 0.075, 0.8)
    weight = thud(0.4, 62, rnd, 0.075, 2.2, 0.4, 3.0)
    seconds = 0.68
    tone = partials(np.full(n_of(seconds), D4 / 2), seconds, [0.7, 1, 0.7, 0.55, 0.4, 0.25, 0.15], 5, rnd)
    tone += 0.8 * partials(np.full(n_of(seconds), A3), seconds, [1, 0.6, 0.45, 0.25, 0.15], 5, rnd)
    tone = sweep(tone, "low", line(seconds, [(0, 350), (0.16, 2300), (seconds, 500)]), 0.8, 24)
    tone *= line(seconds, [(0, 0), (0.12, 1), (0.3, 0.75), (seconds, 0)])
    signal = mix((warm(A4, 0.3, 0.08), -3), (warm(D5, 0.4, 0.1), 0, 0.11))
    out = crisp(mix((lock, -4), (bolt, 0, 0.004), (teeth, -3, 0.03), (frame, -4), (weight, -5), (top(tone), -13, 0.04), (signal, -14, 0.1)), 4, 700)
    return end(small_room(out, rnd, 0.6, 0.2, 0.5), 0.92, 0.25)


def FireRefused(v, rnd):
    """The lever is locked: it hits its stop and rattles in the play it has (four uneven hits, no ratchet), while a low
    soft buzz steps down."""
    layers = []
    for at, level, shift in ((0, 0, -2), (0.058, -5, 1), (0.102, -4, -1), (0.163, -9, 2)):
        layers.append((_tooth(rnd, int(at * 100), shift - 2), level, at))
    layers.append((take(HA + "tools_01.ogg", 0.22, -4, onset=-10), -12, 0.02))
    seconds = 0.36
    f = line(seconds, [(0, 138), (0.15, 138), (0.17, 116), (seconds, 116)])
    buzz = lowpass(partials(f, seconds, [0.8, 1, 0.8, 0.6, 0.45, 0.3, 0.2]), 950) * line(
        seconds, [(0, 0), (0.012, 1), (0.13, 0.9), (0.155, 0.15), (0.18, 0.9), (0.28, 0.7), (seconds, 0)])
    layers.append((top(buzz), -13, 0.03))
    return end(small_room(crisp(mix(*layers), 3), rnd, 0.25, 0.1), 0.55)


def VehicleMount(v, rnd):
    """Into the cab: the body drops into the seat (leather, foam, springs), the harness clicks, the hatch shuts with its seal."""
    seat = take(RPG + ("dropLeather.ogg" if v == 0 else "cloth4.ogg"), 0.3, -1, onset=-12)
    foam = thud(0.2, 104 + 10 * v, rnd, 0.034, 1.4, 0.6, 1.6)
    cloth = take(RPG + ("cloth2.ogg" if v == 0 else "cloth3.ogg"), 0.3, 3, onset=-16)
    harness = take(RPG + "metalLatch.ogg" if v == 0 else HB + "switch_02.ogg", 0.1, -3)
    buckle = take(RPG + "metalClick.ogg", 0.08, -4, onset=-8)
    hatch = take(HA + ("door_close_03.ogg" if v == 0 else "door_close_04.ogg"), 0.32, 0)
    seal = air(0.12, rnd, 2400, 900, 0.01, 0.8)
    click_at, hatch_at = ((0.205, 0.385), (0.17, 0.36))[v]
    out = mix((foam, -7), (seat, -2), (cloth, -8), (harness, -3, click_at), (buckle, -7, click_at + 0.035),
              (highpass(hatch, 80), -1, hatch_at), (thud(0.16, 112, rnd, 0.028), -9, hatch_at), (seal, -13, hatch_at + 0.01))
    return end(small_room(crisp(out, 5, 900), rnd, 0.28, 0.12, 0.4), 0.82, 0.12)


def VehicleDismount(v, rnd):
    """Out of the cab: the hatch's catch opens with a puff of air, then two boots land one after the other on the ground."""
    catch = take(HB + ("misc_36.ogg" if v == 0 else "misc_30.ogg"), 0.18, -2)
    frame = plate(0.2, 280 + 30 * v, rnd, 0.03, 0.5)
    puff = air(0.22, rnd, 900, 2600, 0.012, 0.7)
    boots = [take(RPG + "footstep0%d.ogg" % k, 0.2, -2) for k in ((1, 8) if v == 0 else (0, 7))]
    first, second = ((0.31, 0.385), (0.28, 0.375))[v]
    grit = pour(0.12, rnd, pebbles(STONES_B), [110, 60, 15], (-3, 5))
    out = mix((catch, -2), (thud(0.12, 150, rnd, 0.02), -9), (frame, -9), (puff, -10, 0.015),
              (boots[0], 0, first), (thud(0.16, 105, rnd, 0.026), -8, first), (boots[1], -3, second), (grit, -9, first + 0.01))
    return end(small_room(crisp(out, 5, 900), rnd, 0.25, 0.1, 0.4), 0.78, 0.12)


def CollectorCall(v, rnd):
    """Radio call to the drift collector: the transmitter keys (click, breath of carrier), three warm notes rising A-D-F#,
    each heard once more from far away, the last one held."""
    key = take(HB + "switch_01.ogg", 0.05, 2)
    carrier = air(0.5, rnd, 1500, 2300, 0.02, 1.2) * (0.7 + 0.3 * osc(31, 0.5))
    call = mix((warm(A4, 0.2, 0.07, 1.1, 0.008), -2), (warm(D5, 0.2, 0.07, 1.1, 0.008), -1, 0.13), (warm(FS5, 0.42, 0.12, 1.1, 0.008), 0, 0.26))
    far = lowpass(highpass(call, 500), 1900)
    out = mix((key, -13), (carrier, -25), (top(call), 0, 0.012), (top(far), -13, 0.182))
    return end(small_room(out, rnd, 0.5, 0.16), 0.98, 0.25)
