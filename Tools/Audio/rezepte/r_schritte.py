"""Planet Harvest · sound recipes: footsteps. One pair of heavy boots (h_schritte.boot) on nine surfaces. Heel first, the
ball of the foot 70 to 100 ms later; loose material is recorded (CC0), evened out and pressed along that course."""
from rezepte.h_schritte import *

WET = ["rubberduck_100b/sfx100v2_footstep_wet_0%d.ogg" % k for k in (1, 2, 3)]
CRUNCH = ["rubberduck_100b/sfx100v2_footstep_0%d.ogg" % k for k in (1, 2)]
TOE = [0.082, 0.094, 0.074, 0.088, 0.100]


def StepRegolith(v, rnd):
    """Dry dust and grit: recorded sand steps pressed by heel and ball, fine grains cracking, the boot muffled below."""
    seconds = 0.30
    press = pressure(seconds, TOE[v], rnd.uniform(0.38, 0.55), heel_half=0.021, toe_half=0.030)
    sand = texture([SAND[v], SAND[(v + 1) % 5]], seconds, rnd, 0.045, 90) * press
    sand = eq(sand, [(150, -8), (500, 0), (1600, 2), (4500, 0), (9000, -8), (16000, -16)])
    fine = grit(seconds, rnd, 60 + 1500 * press, 2600, 6500) * press ** 0.5
    return blend((boot(v, rnd, 0.15, TOE[v]), -30), (sand, -21), (fine, -28))


def StepStone(v, rnd):
    """Solid rock: hard heel, the short dead answer of the stone, a recorded step on stone as grit under the sole."""
    seconds = 0.24
    press = pressure(seconds, TOE[v], 0.35, heel_half=0.011, toe_half=0.017)
    rock = plate(0.06, rnd, [(820, 0.006, 1.0), (1370, 0.005, 0.8), (2250, 0.004, 0.6), (3400, 0.003, 0.35)])
    tap = strike("tinyworlds_steps/stone01.ogg", 0.05, rnd.uniform(-2, 3))
    dust = texture([STONE[v], STONE[(v + 2) % 6]], seconds, rnd, 0.04, 90) * press
    out = blend((boot(v, rnd, 0.9, TOE[v]), -26), (rock, -23), (highpass(tap, 500), -25), (highpass(dust, 900), -25))
    return shelf(out, 6000, -3)


def StepSoil(v, rnd):
    """Earth: the weight sinks in (dull thud, no tap), a few crumbs give way under heel and ball."""
    seconds = 0.28
    press = pressure(seconds, TOE[v], 0.5, heel_half=0.022, toe_half=0.03)
    earth = texture(["tinyworlds_steps/mud02.ogg", "tinyworlds_steps/gravel.ogg", SAND[v]], seconds, rnd, 0.05, 60) * press
    earth = eq(earth, [(120, -6), (350, 2), (900, 0), (2500, -8), (6000, -20), (12000, -34)])
    push = bandpass(noise(0.12, rnd, "pink"), rnd.uniform(240, 310), q=1.2) * decay(0.12, 0.018)
    crumbs = grit(seconds, rnd, 20 + 260 * press, 1400, 3200) * press ** 0.4
    return blend((boot(v + 2, rnd, 0.05, TOE[v], toe=-7), -25), (push, -26), (earth, -23), (crumbs, -32))


def StepOre(v, rnd):
    """Metal in the rock: the stone step, plus a dense tick (short inharmonic modes, damped by the mass) and a recorded
    knock on metal."""
    seconds = 0.24
    press = pressure(seconds, TOE[v], 0.35, heel_half=0.010, toe_half=0.016)
    modes = [(1240, 0.013, 0.7), (1985, 0.016, 1.0), (3110, 0.013, 0.7), (4380, 0.009, 0.35)]
    tick = plate(0.14, rnd, modes)
    tick2 = plate(0.10, rnd, modes)
    knock = strike("oga_metal_steps/metal_steps_%02d.wav" % (7, 14, 21, 25, 19)[v], 0.06, rnd.uniform(2, 5))
    dust = texture([STONE[(v + 1) % 6], STONE[(v + 4) % 6]], seconds, rnd, 0.04, 90) * press
    return blend((boot(v + 1, rnd, 0.9, TOE[v]), -27), (highpass(knock, 450), -25), (tick, -23), (tick2, -33, TOE[v]), (highpass(dust, 1100), -29))


def StepCrystal(v, rnd):
    """Quartz: hard tap, a glassy clink (recorded glass, lowered, with a few clear modes) that dies in a tenth of a
    second, tiny splinters under the ball of the foot."""
    seconds = 0.32
    glass = ["rubberduck_100b/sfx100v2_glass_04.ogg", "rubberduck_break/bfh1_glass_hit_01.ogg", "rubberduck_break/bfh1_glass_hit_02.ogg",
             "rubberduck_100a/glass_04.ogg", "rubberduck_100b/sfx100v2_glass_06.ogg"][v]
    clink = lowpass(strike(glass, 0.14, rnd.uniform(-8, -5), out=0.8), 7000)
    base = (1760, 1865, 1660, 1975, 1720)[v]
    tone = plate(0.24, rnd, [(base, 0.026, 0.9), (base * 1.51, 0.022, 0.8), (base * 2.13, 0.017, 0.5), (base * 2.87, 0.012, 0.3)])
    small = plate(0.12, rnd, [(base * 1.34, 0.014, 0.8), (base * 2.41, 0.011, 0.6)])
    press = pressure(seconds, TOE[v], 0.8, heel_half=0.012, toe_half=0.022)
    splinters = grit(seconds, rnd, 20 + 300 * press, 3200, 6200) * press ** 0.4
    return blend((boot(v + 3, rnd, 0.9, TOE[v]), -28), (clink, -24), (tone, -24), (small, -33, TOE[v]), (splinters, -34))


def StepBiomass(v, rnd):
    """Moss and living mass: gives way softly (squash with a falling band), a recorded wet press, the boot barely heard,
    the sole letting go with a faint smack."""
    seconds = 0.32
    toe = TOE[v] + 0.01
    press = pressure(seconds, toe, 0.5, heel_half=0.030, toe_half=0.030, toe_rise=0.02)
    wet = texture([WET[v % 3], "rubberduck_water/slime_%02d.ogg" % (3, 6, 13, 8, 9)[v]], seconds, rnd, 0.06, 55, 2) * press
    wet = eq(wet, [(150, -4), (600, 2), (1800, 0), (4500, -7), (9000, -18)])
    squash = sweep(noise(seconds, rnd, "pink"), "band", glide(seconds, 900, 260, 0.5), q=1.6) * pressure(seconds, toe, 0.5, 0.03, 0.03)
    smack = strike("rubberduck_water/slime_%02d.ogg" % (11, 13, 16, 7, 13)[v], 0.08, rnd.uniform(-4, 0))
    return blend((boot(v + 4, rnd, 0.0, toe, toe=-7), -30), (wet, -22), (squash, -26), (lowpass(smack, 4500), -34, toe + 0.03))


def StepDeck(v, rnd):
    """Deck plate: boot on sheet steel with air below. A recorded step and blow on metal, the plate's low modes ringing for a
    tenth of a second, the ball of the foot knocking it again elsewhere."""
    modes = [(196, 0.040, 0.5), (311, 0.044, 0.7), (437, 0.036, 0.8), (683, 0.032, 0.9), (1012, 0.025, 0.9), (1490, 0.019, 0.7),
             (2260, 0.013, 0.5), (3350, 0.009, 0.35)]
    ringing = plate(0.34, rnd, modes)
    again = plate(0.26, rnd, modes, 0.8)
    n = (10, 11, 7, 17, 21)[v]
    clank = strike("oga_metal_steps/metal_steps_%02d.wav" % n, 0.07, rnd.uniform(-3, 0))
    hall = strike("rubberduck_100a/metal_%02d.ogg" % (6, 9, 3, 10, 7)[v], 0.22, rnd.uniform(-2, 2), out=0.85)
    edge = highpass(strike("rubberduck_break/bfh1_metal_hit_0%d.ogg" % (4, 1, 6, 4, 6)[v], 0.05, rnd.uniform(-5, -2)), 1200)
    return blend((boot(v + 1, rnd, 0.9, TOE[v]), -29), (edge, -29), (ringing, -22), (again, -30, TOE[v]), (highpass(clank, 350), -23), (hall, -28))


def StepWade(v, rnd):
    """Shallow water: the boot breaks the surface (recorded splash), pushes a slosh aside, a few bubbles come up."""
    seconds = 0.48
    path = ["rubberduck_water/splash_08.ogg", "rubberduck_water/splash_02.ogg", "rubberduck_water/splash_14.ogg",
            "rubberduck_100a/splash_01.ogg", "rubberduck_water/splash_07.ogg"][v]
    hit = eq(strike(path, 0.34, rnd.uniform(-4, -1), out=0.7), [(200, 2), (900, 3), (3000, 0), (7000, -7), (14000, -16)])
    course = line(seconds, [(0, 0.3), (0.05, 0.8), (0.14, 1.0), (0.26, 0.45), (0.47, 0)])
    slosh = texture(["rubberduck_water/loop_water_0%d.ogg" % (1 + v % 3)], seconds, rnd, 0.09, 40, 2) * course
    slosh = sweep(slosh, "band", glide(seconds, 700, 1500), q=0.8)
    out = blend((boot(v, rnd, 0.0, 0.1), -32), (hit, -22), (slosh, -26))
    for _ in range(4):
        out = mix(out, (bubble(rnd, rnd.uniform(420, 1100)), rnd.uniform(-34, -27), rnd.uniform(0.07, 0.3)))
    return fade(fit(out, seconds + 0.05), 0, 0.12)


def StepScuff(v, rnd):
    """A boot sliding on gravel: recorded sand and gravel under steady pressure, stones rolling (clicks), the sole's rub
    getting duller as it slows."""
    seconds = (0.30, 0.26, 0.34)[v]
    slide = line(seconds, [(0, 0), (0.003, 1.0), (0.03, 0.95), (seconds * 0.5, 0.45), (seconds * 0.95, 0)]) ** 1.8
    slide = slide * (1 + 0.35 * np.interp(times(seconds), np.linspace(0, seconds, 14), rnd.uniform(-1, 1, 14)))
    gravel = texture([SAND[v], CRUNCH[v % 2], "tinyworlds_steps/gravel.ogg"], seconds, rnd, 0.04, 110, 2) * slide
    gravel = sweep(gravel, "band", glide(seconds, 2600, 1100), q=0.6)
    rub = sweep(noise(seconds, rnd, "pink"), "band", glide(seconds, 1100, 420), q=1.3) * slide
    stones = grit(seconds, rnd, 30 + 380 * slide, 1700, 4800) * slide ** 0.5
    return blend((gravel, -22), (rub, -28), (stones, -30), (boot(v, rnd, 0.1, 0.1, toe=-30), -31))
