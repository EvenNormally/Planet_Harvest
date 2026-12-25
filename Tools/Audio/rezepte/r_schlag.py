"""Planet Harvest · sound recipes: tool hits, impacts by material, scanner, dynamite, plants, breaking ground.

A hit is mostly the tool (motor, zap, punch: 150 Hz – 3 kHz, tonal), an impact mostly the material (crack, crumble, clink:
short, noisy). The game plays both at once; each is dense enough to stand alone at the loudness of its class.
Recordings (CC0) carry everything that is stone, earth, wood, leaves or slime; alien tools and the scanner are synthesis."""
from rezepte.h_schlag import *


# ------------------------------------------------------------------ human tools


def _drill(seconds, spin, gear, rnd, rough=1.0):
    """Drill motor under load. spin = chuck turns per second over time; two cutting edges bite per turn, the motor runs
    `gear` times faster, its gear teeth whine above it. Returns (grunt, whine, bite noise)."""
    turn = np.cumsum(spin) / SR
    bite = (0.5 + 0.5 * np.cos(2 * np.pi * (2 * turn + 0.08 * np.sin(2 * np.pi * turn)))) ** 2
    motor = spin * gear
    grunt = osc(motor, seconds, "saw") * 0.8 + osc(motor * 2.01, seconds, "square", width=0.35) * 0.35
    grunt = drive(grunt * (0.55 + 0.45 * bite), 2.2)
    grunt = eq(grunt, [(90, -10), (220, 0), (650, 2), (1400, -3), (2800, -9), (7000, -26)])
    whine = osc(motor * 6.0, seconds) + 0.45 * osc(motor * 9.03, seconds) + 0.2 * osc(motor * 12.05, seconds)
    whine = whine * (0.7 + 0.3 * bite)
    chew = shaped_noise(seconds, rnd, [(200, -20), (700, -5), (1800, 0), (3600, -3), (8000, -16), (16000, -34)])
    return grunt, whine, chew * (0.15 + bite * rough)


def HitPick(v, rnd):
    """One burst of the hand drill: chuck clack, motor grunt that bogs down in the rock, gear whine, the two cutting edges
    chewing, a few recorded grains of stone thrown out."""
    seconds = (0.27, 0.27, 0.30, 0.26)[v]
    top = (25, 28, 23, 26.5)[v]
    dip = (0.09, 0.07, 0.12, 0.05)[v]
    spin = line(seconds, [(0, top * 0.72), (0.025, top), (dip + 0.02, top * 0.80), (seconds * 0.7, top * 0.92), (seconds, top * 0.55)])
    grunt, whine, chew = _drill(seconds, spin, (8.2, 7.6, 8.8, 8.0)[v], rnd)
    shape = line(seconds, ([(0, 0), (0.004, 1), (0.06, 0.7), (0.15, 0.42), (seconds * 0.86, 0)],
                           [(0, 0), (0.004, 1), (0.05, 0.45), (0.085, 0.3), (0.095, 0.85), (0.15, 0.4), (seconds * 0.86, 0)],
                           [(0, 0), (0.004, 0.95), (0.09, 0.8), (0.14, 0.5), (0.22, 0.3), (seconds * 0.86, 0)],
                           [(0, 0), (0.004, 1), (0.035, 0.5), (0.06, 0.72), (0.12, 0.38), (seconds * 0.8, 0)])[v]) ** 1.25
    clack = rec(DUCK % ("hit_02", "tools_02", "hit_01", "metal_02")[v], -5, 0.05)
    grit = scatter(seconds, rnd, pieces(STONES, rnd, 6, (0.02, 0.05)), moments(rnd, 7, 0.01, seconds * 0.6), (-3, 5))
    out = stack((grunt * shape, 0), (whine * shape, -15), (chew * shape, (-3, -2, -4, -1)[v]), (clack, -2), (grit, -10),
                (thump(0.1, 230, 105, 0.018), 0))
    return dense(close(out, seconds, 0.14), -19)


def HitLaserPick(v, rnd):
    """Laser pick: a zap (FM tone falling two octaves within 60 ms), the capacitor's soft thump, then the rock spalling:
    a recorded crack and a trace of hot sizzle."""
    top, low = ((2300, 430), (2600, 390), (2050, 470), (2450, 350))[v]
    n = 0.16
    tone = glide(n, top, low, curve=(0.42, 0.5, 0.38, 0.46)[v])
    zap = fm(tone, (1.41, 1.5, 2.01, 1.26)[v], line(n, [(0, 1.8), (0.05, 0.7), (n, 0.1)]), n) * decay(n, 0.021)
    second = osc(tone * 1.013, n, "tri") * decay(n, 0.016)
    air = sweep(noise(0.12, rnd), "band", glide(0.12, 6500, 1400), q=1.6) * decay(0.12, 0.012)
    crack = rec((BFH % "rock_hit_01", DUCK % "hit_02", BFH % "rock_breaking_02", BFH % "hit_03")[v], (-3, -2, -4, 1)[v], (0.13, 0.11, 0.07, 0.13)[v])
    snap_ = burst(0.03, 0.0025, rnd, [(300, -14), (1200, 0), (4000, -2), (9000, -12)])
    fizz = arc(0.24, rnd, 160) * decay(0.24, 0.05)
    chips = scatter(0.3, rnd, pieces(STONES, rnd, 5, (0.02, 0.04)), moments(rnd, 5, 0.03, 0.18), (0, 6), (-14, 0), lambda s: -50 * s)
    out = stack((lowpass(zap + 0.5 * second, 6500), 0), (air, -10), (thump(0.12, 260, 120, 0.022), -3), (snap_, -4),
                (crack, -2, 0.006), (fizz, -17, 0.01), (chips, -17))
    return dense(ending(out, 0.06), -19)


def HitDrillGlove(v, rnd):
    """Drill glove: the punch (recorded blow and a falling thump), a short fast rotary burst in the fist, the servo that
    drives the arm forward and lets it spring back."""
    seconds = (0.30, 0.27, 0.33, 0.29)[v]
    spin = line(seconds, [(0, 38), (0.03, 52 + 3 * v), (0.12, 41), (seconds, 20)])
    grunt, whine, chew = _drill(seconds, spin, (4.4, 4.9, 4.1, 4.6)[v], rnd, 0.8)
    shape = line(seconds, [(0, 0.2), (0.012, 1), (0.10, 0.75), (seconds * 0.75, 0.25), (seconds, 0)])
    punch = rec((BFH % "hit_08", BFH % "hit_06", DUCK2 % "hit_01", BFH % "metal_hit_05")[v], (-2, 0, -1, 2)[v], 0.18)
    servo_f = line(seconds, [(0, 520), (0.045, 980 + 60 * v), (0.13, 760), (seconds, 430)])
    servo = lowpass(osc(servo_f, seconds, "tri") + 0.4 * osc(servo_f * 2.02, seconds), 3000) * shape
    valve = burst(0.12, 0.02, rnd, [(600, -20), (2500, -2), (5000, 0), (10000, -14)])
    grit = scatter(seconds, rnd, pieces(STONES, rnd, 5, (0.02, 0.05)), moments(rnd, 6, 0.012, 0.2), (-6, 2))
    out = stack((punch, 3), (thump(0.16, 230, 88, 0.032, 2.0), 2), (grunt * shape, -4), (whine * shape, -20), (chew * shape, -8),
                (servo, -14), (valve, -17, 0.09), (grit, -11))
    return dense(ending(out, 0.06), -18.5)


# ------------------------------------------------------------------ alien tools


def HitFork(v, rnd):
    """Resonance fork: steel struck (clang mode, short), two tines a few hertz apart ringing on D, glassy upper partials,
    and the rock's answer: a low shudder of rumble and loose stones, trembling at the rate of the beating."""
    seconds = (1.0, 0.9, 1.1)[v]
    t = times(seconds)
    beat = (9.0, 11.5, 7.5)[v]
    root = 293.66
    tines = modal(seconds, [(root - beat / 2, 0.20, 1.0), (root + beat / 2, 0.19, 0.85), (root * 2 + 3, 0.13, (0.5, 0.25, 0.6)[v]),
                            (root * 2.76, 0.09, (0.30, 0.5, 0.2)[v]), (root * 2.76 + beat, 0.085, 0.28)])
    clang = modal(0.5, [(root * 5.40, 0.045, 0.6), (root * 5.40 + 14, 0.04, 0.5), (root * 6.27, 0.035, (0.7, 0.4, 0.5)[v]),
                        (root * 8.93, 0.018, 0.3), (root * 11.3, 0.012, 0.15)], strike=noise(0.002, rnd))
    knock = rec("oga_metal_impact/" + ("clink2.wav", "clink1_0.wav", "thud2.wav")[v], -5, 0.12)
    shake = (0.5 + 0.5 * np.cos(2 * np.pi * beat * 2 * t)) ** 1.5
    rumble = shaped_noise(seconds, rnd, [(50, -10), (110, 0), (260, -1), (600, -9), (1500, -24)])
    rumble = drive(rumble * 3, 1.5) * shake * line(seconds, [(0, 0.5), (0.06, 1), (0.35, 0.5), (seconds, 0)])
    loose = scatter(seconds, rnd, pieces(STONES, rnd, 10), moments(rnd, 26, 0.03, seconds * 0.7, 1.4), (-9, -1), (-16, 0),
                    lambda s: -14 * s) * (0.3 + 0.7 * shake)
    out = stack((tines, 0), (clang, -8), (knock, -8), (rumble, -5), (loose, -13), (thump(0.15, 180, 90, 0.03), -5))
    return dense(ending(out, 0.25), -20)


def SplitterArm(v, rnd):
    """First point of the phase splitter: one soft glass ping on D6 and a shimmer that is held for a moment, then lets go."""
    seconds = 0.46
    ping = bell_tone(seconds, 1174.7, 0.055, rnd, 9, levels=(1, 0.3, 0.22, 0.06))
    held = sum(osc(f, seconds, phase=rnd.random()) * a for f, a in ((880, 0.5), (884.5, 0.5), (1760, 0.25), (1771, 0.25), (2349, 0.10)))
    held = tremolo(held, 13, 0.4) * line(seconds, [(0, 0), (0.05, 1), (0.28, 0.75), (seconds, 0)])
    breath = bandpass(noise(seconds, rnd), 3200, 1.2) * line(seconds, [(0, 0.2), (0.04, 1), (0.3, 0.4), (seconds, 0)])
    glass = lowpass(rec(DUCK % "glass_02", 0, 0.08), 6000)
    return dense(ending(stack((ping, 0), (held, -9), (breath, -24), (glass, -11), (thump(0.06, 420, 293, 0.012), -8)), 0.12), -22)


def HitSplitter(v, rnd):
    """The cut: two detuned glass tones falling into one, a thin slicing noise running ahead of them, and where they meet
    a dull closing knock with a few splinters."""
    seconds, meet = (0.72, 0.66)[v], (0.20, 0.17)[v]
    upper = line(seconds, [(0, (1480, 1760)[v]), (meet, 590), (seconds, 584)], 0.7)
    lower = line(seconds, [(0, (1175, 1320)[v]), (meet, 584), (seconds, 578)], 0.8)
    env = line(seconds, [(0, 0), (0.004, 1), (meet, 0.8), (meet + 0.10, 0.25), (seconds, 0)])
    tones = (fm(upper, 2.76, 0.5 * env, seconds) + fm(lower, 2.0, 0.6 * env, seconds)) * env
    slice_ = sweep(noise(seconds, rnd), "band", line(seconds, [(0, 7000), (meet, 1500), (seconds, 900)]), 2.5)
    slice_ *= line(seconds, [(0, 0.6), (0.03, 1), (meet, 0.6), (meet + 0.08, 0.08), (seconds, 0)])
    blade = rec("kenney_rpg/OGG/knifeSlice2.ogg", (-3, -1)[v], 0.22, out=0.1)
    shut = stack((thump(0.2, 240, 110, 0.035), 0), (rec(BFH % ("rock_breaking_03", "rock_hit_01")[v], -4, 0.12), -4))
    glass = bell_tone(seconds - meet, 1174.7, 0.08, rnd, 12, (0.5, 1, 1.5, 2.76), (0.4, 1, 0.5, 0.3))
    splinter = scatter(seconds, rnd, pieces([BFH % "glass_hit_01", DUCK % "glass_01"], rnd, 5), moments(rnd, 9, meet, seconds * 0.8), (-8, -2))
    out = stack((lowpass(tones, 7000), 0), (slice_, -9), (blade, -12), (shut, 0, meet), (glass, -5, meet), (splinter, -13))
    return dense(close(reverb(out, rnd, 0.4, 0.12, 0.8), seconds + 0.1, 0.2), -20)


def GrappleMark(v, rnd):
    """Marking a block: a small magnetic latch (tock) and a blip that leans upwards; second take a third higher."""
    n = 0.14
    low, high = ((440, 587), (494, 659))[v]
    blip = fm(glide(n, low, high, 0.5), 2.0, line(n, [(0, 1.2), (0.05, 0.2), (n, 0)]), n) * adsr(n, 0.003, 0.09, 0, 0.02, 2.2)
    hum = osc(glide(n, 150, 196), n, "tri") * adsr(n, 0.002, 0.085, 0, 0.02, 2.5)
    latch = lowpass(rec(DUCK % ("switch_01", "switch_02")[v], -4, 0.06), 5000)
    return dense(ending(stack((blip, 0), (hum, -4), (latch, -7)), 0.04), -23)


def HitGrapple(v, rnd):
    """Gravity grapple let go: a deep beating thrum that winds up and snaps upwards, and the block tearing out of the
    ground with it (recorded rock, dirt), air rushing in behind."""
    seconds, snap_at = (0.85, 0.78)[v], (0.17, 0.21)[v]
    f = line(seconds, [(0, 98), (snap_at * 0.8, 116), (snap_at + 0.06, (392, 440)[v]), (seconds, (294, 330)[v])], 1.2)
    env = line(seconds, [(0, 0.0), (0.006, 0.7), (snap_at * 0.8, 0.6), (snap_at, 1), (snap_at + 0.14, 0.32), (seconds, 0)])
    pulse = 1 - 0.45 * (0.5 + 0.5 * osc(line(seconds, [(0, 18), (snap_at + 0.1, 46), (seconds, 30)]), seconds))
    thrum = (osc(f, seconds, "saw") + osc(f * 1.012, seconds, "saw") + 0.8 * osc(f * 0.5, seconds, "tri")) * env * pulse
    thrum = sweep(drive(thrum, 1.5), "low", line(seconds, [(0, 700), (snap_at + 0.1, 3200), (seconds, 600)]), 1.1)
    tear = rec(BFH % ("rock_breaking_01", "breaking_02")[v], -5, 0.45, out=0.2)
    clods = scatter(seconds, rnd, pieces(STONES, rnd, 9), moments(rnd, 22, 0.02, seconds * 0.8, 1.3), (-10, 0), (-14, 0), lambda s: -10 * s)
    rush = sweep(noise(seconds, rnd, "pink"), "band", line(seconds, [(0, 350), (snap_at + 0.1, 2200), (seconds, 1200)]), 0.9)
    rush *= line(seconds, [(0, 0.1), (snap_at, 0.7), (snap_at + 0.07, 1), (seconds, 0)])
    pop = thump(0.16, 320, 120, 0.03)
    out = stack((thrum, 0), (tear, 0), (clods, -8), (rush, -9), (pop, 3, snap_at), (rec(BFH % "rock_breaking_03", -4, 0.1), 0, snap_at),
                (thump(0.2, 170, 80, 0.05), 1))
    return dense(ending(out, 0.25), -19)


def GrappleFizzle(v, rnd):
    """Released too early: the thrum sags, stutters and turns into a fizz of small discharges."""
    seconds = 0.45
    f = glide(seconds, 208, 62, 0.8)
    stutter = np.where(osc(line(seconds, [(0, 34), (seconds, 13)]), seconds) > line(seconds, [(0, -1.2), (seconds, 0.6)]), 1.0, 0.12)
    env = line(seconds, [(0, 0), (0.006, 1), (0.16, 0.7), (seconds, 0)])
    thrum = (osc(f, seconds, "saw") + osc(f * 1.02, seconds, "saw")) * env * lowpass(stutter, 300)
    thrum = sweep(drive(thrum, 1.4), "low", glide(seconds, 2200, 350), 1.0)
    whine = osc(glide(seconds, 880, 262), seconds, "tri") * env ** 2
    fizz = arc(seconds, rnd, 75) * line(seconds, [(0, 0.05), (0.12, 0.8), (0.22, 1), (seconds, 0)])
    return dense(ending(stack((thrum, 0), (whine, -13), (fizz, -8)), 0.12), -20)


def HitLash(v, rnd):
    """Plasma lash: the whip's crack (a two-millisecond shock and its echo off the ground, with a recorded shot for body),
    a plasma tone falling away behind it, and the arc sizzling out on the rock."""
    seconds = (0.58, 0.50, 0.64)[v]
    shock = burst(0.05, 0.004, rnd, [(200, -12), (900, 0), (3000, 0), (7000, -7), (15000, -22)])
    echo_ = lowpass(burst(0.06, 0.008, rnd, [(200, -6), (900, 0), (3000, -6), (9000, -24)]), 3500)
    shot = rec("rubberduck_bang/" + ("shot_01.ogg", "shot_03.ogg", "shot_02.ogg")[v], (-3, -1, -4)[v], 0.2)
    f = glide(0.3, (1250, 1500, 1050)[v], (170, 200, 150)[v], 0.45)
    tail = fm(f, 1.007, 2.2 * decay(0.3, 0.08), 0.3, feedback=0.6) * decay(0.3, 0.05)
    sizzle = arc(seconds, rnd, (120, 145, 100)[v]) * line(seconds, [(0, 0.3), (0.03, 1), (0.2, 0.55), (seconds, 0)], 0.8)
    spit = grains(highpass(source("oga_electricity/snaploop.wav"), 700), seconds, rnd, 0.03, 60, 4) * decay(seconds, 0.11)
    out = stack((shock, 0), (echo_, -8, (0.021, 0.027, 0.018)[v]), (shot, -2, 0.001), (lowpass(tail, 5000), -4), (sizzle, -11),
                (spit, -13), (thump(0.12, 300, 110, 0.025), -4))
    return dense(ending(shelf(out, 6000, -3), 0.2), -19)


def SwarmOut(v, rnd):
    """Nanites released: the canister's cap pops (recorded plop and latch, a breath of gas), then hundreds of tiny legs:
    three streams of short chirps that quicken and climb, over a wing-like buzz."""
    seconds = (0.78, 0.68)[v]
    pop = stack((rec(DUCK % ("plop_02", "plop_01")[v], (-3, -5)[v], 0.09), 0), (rec("kenney_rpg/OGG/metalLatch.ogg", (-3, -1)[v], 0.09), -7),
                (thump(0.1, 330, 140, 0.02), -2))
    gas = burst(0.22, 0.035, rnd, [(500, -18), (2000, -3), (5000, 0), (12000, -12)])
    chitter = np.zeros(n_of(seconds))
    for voice in range(3):
        at = 0.05 + 0.02 * voice
        while at < seconds - 0.03:
            u = at / seconds
            f = (1150 + 380 * voice) * 2 ** (0.75 * u + rnd.uniform(-0.12, 0.12))
            k = 0.011
            chirp = fm(glide(k, f, f * 1.35), 1.5, 0.9, k) * np.hanning(n_of(k)) * rnd.uniform(0.3, 1) * np.sin(np.pi * min(u * 1.05 + 0.12, 1)) ** 0.8
            i = int(at * SR)
            chitter[i:i + len(chirp)] += chirp[:len(chitter) - i]
            at += rnd.uniform(0.6, 1.4) / (26 + 50 * u)
    wing = osc(glide(seconds, 165, 330), seconds, "saw") + osc(glide(seconds, 172, 349), seconds, "saw")
    wing = eq(wing, [(150, -8), (500, 0), (1500, -2), (4000, -14), (9000, -30)]) * line(seconds, [(0, 0), (0.12, 0.5), (seconds * 0.7, 1), (seconds, 0)])
    wing = tremolo(wing, 31, 0.5)
    return dense(ending(stack((pop, 1), (gas, -13), (chitter, -4), (wing, -12)), 0.12), -20)


# ------------------------------------------------------------------ impacts by material


def ImpactSoil(v, rnd):
    """Earth: a dull recorded blow, a low thump without ring, soft crumbs (sand steps, slowed down) falling behind it."""
    blow = lowpass(rec((BFH % "hit_08", "kenney_rpg/OGG/footstep08.ogg", DUCK2 % "hit_01")[v], (-3, -2, -4)[v], 0.16), 1900)
    crumb = rec("fantozzi_steps/Fantozzi-footsteps/flac/Fantozzi-Sand%s.flac" % ("L2", "R3", "L1")[v], -4, 0.26, out=0.18)
    crumb = eq(crumb, [(150, -6), (500, 0), (2000, 0), (5000, -9), (12000, -26)]) * decay(len(crumb) / SR, 0.05)[:len(crumb)]
    clod = scatter(0.28, rnd, pieces(["tinyworlds_steps/gravel.ogg", BFH % "rock_falling_02"], rnd, 5), moments(rnd, 7, 0.02, 0.17), (-10, -4))
    out = stack((blow, 0), (thump(0.13, 190, 92, 0.022), -1), (crumb, -5), (lowpass(clod, 2200), -12))
    return dense(ending(out, 0.1), -20)


def ImpactStone(v, rnd):
    """Rock: a hard recorded crack, the block's own short stony modes (dead within 10 ms), small chips skittering off."""
    crack = rec((BFH % "rock_hit_01", BFH % "rock_falling_08", BFH % "rock_breaking_02")[v], (-4, -2, -5)[v], 0.09)
    snap_ = rec((DUCK % "hit_02", BFH % "hit_03", DUCK % "hit_01")[v], (0, 2, -1)[v], 0.12)
    base = (620, 710, 560)[v]
    modes = [(base * r * rnd.uniform(0.96, 1.04), h, a) for r, h, a in ((1, 0.009, 1), (1.7, 0.007, 0.9), (2.9, 0.005, 0.7), (4.3, 0.003, 0.5), (6.1, 0.002, 0.3))]
    body = modal(0.08, modes, strike=noise(0.0015, rnd))
    chips = scatter(0.3, rnd, pieces(STONES, rnd, 7, (0.02, 0.05)), moments(rnd, 9, 0.025, 0.2, 1.3), (-2, 6), (-14, 0), lambda s: -45 * s)
    out = stack((crack, 0), (snap_, -3), (body, -2), (chips, -11), (thump(0.08, 240, 130, 0.014), -5))
    return dense(ending(shelf(out, 6000, -3), 0.07), -20)


def ImpactOre(v, rnd):
    """Metallic ore: the stone crack, and in it a dense clink: many close, uneven metal modes that ring for a tenth of a
    second, plus a recorded steel tap."""
    crack = rec((BFH % "rock_breaking_02", BFH % "rock_hit_01", BFH % "rock_falling_08")[v], -4, 0.09)
    base = (1175, 988, 1320)[v]
    modes = [(base * r * rnd.uniform(0.985, 1.015), 0.050 / r ** 0.6, a)
             for r, a in ((0.52, 0.5), (1, 1), (1.19, 0.7), (1.63, 0.8), (2.02, 0.5), (2.61, 0.6), (3.34, 0.35), (4.2, 0.2))]
    clink = modal(0.32, modes, strike=noise(0.0012, rnd))
    tap = rec("oga_wood_metal/wood_and_metal_vol.2/" + ("metal4.aif", "metal7.aif", "metal5.aif")[v], (-7, -5, -9)[v], 0.2, out=0.15)
    chips = scatter(0.3, rnd, pieces(STONES, rnd, 6, (0.02, 0.05)), moments(rnd, 6, 0.03, 0.22, 1.3), (-2, 5), (-14, 0))
    out = stack((crack, 0), (clink, -3), (tap, -9), (chips, -14), (thump(0.09, 230, 120, 0.016), -4))
    return dense(ending(shelf(out, 6000, -4), 0.12), -20)


def ImpactCrystal(v, rnd):
    """Crystal: a glass tick (recorded, pitched down so it does not pierce), a few clear modes, splinters tinkling."""
    tick = rec((BFH % "glass_hit_01", DUCK2 % "glass_04", BFH % "glass_breaking_05")[v], (-6, -4, -7)[v], 0.16, out=0.12)
    base = (1760, 1976, 1480)[v]
    ring_ = modal(0.36, [(base * r * rnd.uniform(0.99, 1.01), 0.045 / r ** 0.5, a) for r, a in ((1, 1), (1.51, 0.6), (2.32, 0.5), (3.1, 0.25))],
                  strike=noise(0.001, rnd))
    splinter = scatter(0.36, rnd, pieces([BFH % "glass_falling_02", BFH % "glass_breaking_04", DUCK % "glass_01"], rnd, 7, (0.03, 0.07)),
                       moments(rnd, 9, 0.03, 0.27, 1.2), (-8, -1), (-14, 0), lambda s: -20 * s)
    stone = rec((BFH % "rock_hit_01", BFH % "rock_falling_04", BFH % "rock_breaking_03")[v], -5, 0.07)
    out = stack((tick, 0), (ring_, -4), (splinter, -9), (stone, -5), (thump(0.07, 420, 220, 0.012), -6))
    return dense(ending(shelf(out, 5500, -5), 0.12), -20)


def ImpactRegolith(v, rnd):
    """Moon dust: a gritty crunch (sand steps, squeezed short), hard little grains in it, a dry puff of dust, no ring."""
    names = ("R2", "L3", "R1")
    crunch = rec("fantozzi_steps/Fantozzi-footsteps/flac/Fantozzi-Sand%s.flac" % names[v], (1, -1, -2)[v], 0.17, threshold=-9)
    crunch = crunch * decay(len(crunch) / SR, 0.035)[:len(crunch)]
    grit = clicks(0.26, rnd, 900 * decay(0.26, 0.04), 1.5)
    grit = eq(bandpass(grit * decay(0.26, 0.05), (2300, 1900, 2700)[v], 0.8), [(300, -10), (1000, 0), (4000, 0), (12000, -18)])
    puff = shaped_noise(0.3, rnd, [(150, -12), (500, 0), (1200, -3), (3500, -14), (9000, -30)]) * line(0.3, [(0, 0.2), (0.03, 1), (0.3, 0)], 0.6)
    blow = lowpass(rec((BFH % "hit_08", DUCK2 % "hit_02", BFH % "hit_06")[v], -1, 0.1), 2500)
    out = stack((crunch, 0), (grit, -4), (puff, -11), (blow, 0), (thump(0.08, 200, 115, 0.014), -4))
    return dense(ending(out, 0.12), -20)


def ImpactBiomass(v, rnd):
    """Biomass: a soft fleshy blow and wet recorded slime closing around it; a small bubble pops at the end."""
    wet = rec("rubberduck_water/" + ("slime_04.ogg", "slime_16.ogg", "slime_09.ogg")[v], (-1, 1, 0)[v], 0.24, out=0.14, threshold=-10)
    squish = rec("rubberduck_water/" + ("slime_12.ogg", "slime_02.ogg", "slime_08.ogg")[v], (-4, -3, -5)[v], 0.2, out=0.12, threshold=-10)
    meat = lowpass(rec("oga_impact/qubodupImpact/qubodupImpactMeat0%d.flac" % (1 + v % 2), (-2, 0, 2)[v], 0.15, threshold=-9), 2600)
    f = (330, 280, 390)[v]
    bubble = osc(glide(0.05, f, f * 2.1, 1.4), 0.05) * adsr(0.05, 0.004, 0.045, 0, 0.01)
    out = stack((wet, 0), (squish, -7, 0.015), (meat, 1), (thump(0.1, 190, 100, 0.02), 1), (bubble, -10, (0.12, 0.14, 0.10)[v]))
    shape = line(len(out) / SR, [(0, 1), (0.05, 0.9), (0.12, 0.45), (0.2, 0.12), (len(out) / SR, 0)])[:len(out)]
    return dense(ending(shelf(out, 5000, -5) * shape, 0.09), -20)


def ImpactHeart(v, rnd):
    """The planet's heart: a deep knock on something huge and hollow (modes on D), and a warm overtone waking up in it."""
    seconds = 0.6
    root = (146.83, 110.0)[v]
    knock = modal(seconds, [(root, 0.07, 1), (root * 1.52, 0.05, 0.6), (root * 2.31, 0.035, 0.5), (root * 3.7, 0.018, 0.4), (root * 6.1, 0.008, 0.3)],
                  strike=noise(0.003, rnd))
    voice = sum(osc(f * s, seconds, phase=rnd.random()) * a for f, a in ((root * 2, 1), (root * 3, 0.8), (root * 5, 0.28), (root * 8, 0.08)) for s in (0.997, 1.004))
    voice *= line(seconds, [(0, 0), (0.05, 1), (seconds, 0)], 0.55)
    stone = rec((BFH % "rock_breaking_03", BFH % "rock_hit_01")[v], -8, 0.12)
    gong = lowpass(rec(DUCK % ("gong_02", "metal_10")[v], (-5, -3)[v], 0.4, out=0.3), 1600)
    out = stack((knock, 0), (voice, -6), (stone, -3), (gong, -10), (thump(0.2, 200, root * 0.5, 0.045), -3))
    return dense(close(reverb(out, rnd, 0.6, 0.12, 0.3), 0.65, 0.25), -20)


# ------------------------------------------------------------------ field scanner (played in 2D, D major pentatonic)


def _ping(seconds, hertz, half_life, rnd, soft=0.004):
    """The instrument's voice: a rounded sine with a glassy octave and a short knock of the case."""
    tone = bell_tone(seconds, hertz, half_life, rnd, 4, (1, 2.0, 3.0, 4.2), (1, 0.32, 0.10, 0.05))
    knock = lowpass(noise(0.02, rnd), 1800) * decay(0.02, 0.003)
    return fade(mix((tone, 0), (knock, -12)), soft)


def ScanPing(v, rnd):
    """The pulse going out: a ping on A5 that slides to D5 while a band of air opens upwards, thinning echoes behind it."""
    seconds = 0.75
    f = line(seconds, [(0, 880), (0.09, 600), (0.2, 587.3), (seconds, 587.3)], 0.6)
    sweep_ = (osc(f, seconds) + 0.6 * osc(f * 1.005, seconds) + 0.25 * osc(f * 2.0, seconds) + 0.08 * osc(f * 3.01, seconds)) * decay(seconds, 0.085)
    air = sweep(noise(seconds, rnd), "band", glide(seconds, 700, 6000, 0.7), 1.8) * line(seconds, [(0, 0.1), (0.1, 1), (0.35, 0.4), (seconds, 0)])
    out = stack((fade(sweep_, 0.003), 0), (_ping(0.4, 1174.7, 0.05, rnd), -10), (air, -20), (thump(0.08, 300, 220, 0.02), -10))
    out = echo(out, 0.135, 0.42, 0.34, 4, 0.35)
    return close(reverb(out, rnd, 0.8, 0.14, 0.6), 1.1, 0.6)


def ScanFound(v, rnd):
    """Ore found: two rising notes (A5, D6), the second brighter and longer, with a glint of glass on top."""
    first = _ping(0.35, 880, 0.045, rnd)
    second = _ping(0.55, 1174.7, 0.085, rnd)
    glint = bell_tone(0.4, 2349.3, 0.05, rnd, 8, (1, 1.5, 2.0), (1, 0.4, 0.2))
    out = stack((first, -2), (second, 0, 0.105), (glint, -17, 0.115), (thump(0.05, 440, 330, 0.012), -10))
    return close(reverb(out, rnd, 0.5, 0.12, 0.7), 0.75, 0.25)


def ScanEmpty(v, rnd):
    """Nothing there: one dull, slightly sagging D4, as if the pulse came back through wet earth."""
    seconds = 0.42
    f = line(seconds, [(0, 311), (0.08, 293.7), (seconds, 277)])
    tone = (osc(f, seconds) + 0.35 * osc(f * 2, seconds) + 0.18 * osc(f * 3, seconds) + 0.3 * osc(f * 1.006, seconds)) * decay(seconds, 0.06)
    dull = burst(0.1, 0.014, rnd, [(150, -4), (400, 0), (900, -8), (2500, -28)])
    return ending(stack((fade(tone, 0.004), 0), (dull, -8), (lowpass(rec(DUCK % "plop_01", -7, 0.08), 1500), -12)), 0.15)


def SonarPing(v, rnd):
    """Bearing towards the ore: a round A4 ping with a hollow, tube-like body and one clear answer from the direction."""
    seconds = 0.8
    tone = _ping(seconds, 440, 0.095, rnd)
    tube = comb(burst(0.02, 0.004, rnd, [(200, -6), (800, 0), (3000, -12)]), 220, 0.93, 0.35, 0.5)
    fifth = bell_tone(seconds, 659.3, 0.05, rnd, 4, (1, 2), (1, 0.2))
    out = stack((tone, 0), (tube, -12), (fifth, -11))
    back = lowpass(out, 1600)
    out = mix((out, 0), (back, -13, 0.21))
    return close(reverb(out, rnd, 0.7, 0.13, 0.45), 0.95, 0.35)


# ------------------------------------------------------------------ dynamite


def DynamiteThrow(v, rnd):
    """The arm swings: sleeve cloth (recorded) and air whistling past, its pitch following the speed of the hand."""
    seconds, top = (0.36, 0.31)[v], (0.12, 0.09)[v]
    path = line(seconds, [(0, 380), (top, (1500, 1800)[v]), (seconds, 420)], 0.9)
    speed = line(seconds, [(0, 0.12), (top, 1), (seconds, 0)], 1.4)
    air = sweep(noise(seconds, rnd, "pink"), "band", path, 1.6) * speed
    hiss = sweep(noise(seconds, rnd), "band", path * 2.7, 1.2) * speed ** 2
    cloth = rec("kenney_rpg/OGG/" + ("cloth2.ogg", "cloth4.ogg")[v], (3, 2)[v], 0.3, out=0.2)
    grip = lowpass(rec("kenney_rpg/OGG/handleSmallLeather2.ogg", -2, 0.08), 3000)
    return ending(stack((air, 0), (hiss, -9), (cloth, -6), (grip, -8)), 0.2)


def DynamiteStick(v, rnd):
    """The charge claps onto rock: magnet plate (steel modes damped by the stone), recorded latch, a dull knock, grit."""
    base = (780, 690)[v]
    plate = modal(0.2, [(base * r, 0.016 / r ** 0.5, a) for r, a in ((1, 1), (1.58, 0.8), (2.44, 0.6), (3.9, 0.35), (5.2, 0.2))], strike=noise(0.0015, rnd))
    latch = rec(("kenney_rpg/OGG/metalLatch.ogg", BFH % "metal_hit_06")[v], (-2, -1)[v], 0.12)
    hum = osc(glide(0.12, 260, 147), 0.12, "tri") * decay(0.12, 0.03)
    grit = scatter(0.22, rnd, pieces(STONES, rnd, 5, (0.02, 0.04)), moments(rnd, 5, 0.02, 0.12), (-2, 4), (-14, 0), lambda s: -60 * s)
    out = stack((plate, 0), (latch, -2), (thump(0.1, 260, 120, 0.018), 0), (hum, -9), (grit, -13), (plate * 0.5, -9, (0.028, 0.034)[v]))
    return dense(ending(out, 0.11), -20)


def DynamiteBeep(v, rnd):
    """Fuse: a small piezo in a plastic case. Its square-wave B5 is rounded by the case, with a tick where it switches on."""
    n = 0.085
    env = line(n, [(0, 0), (0.0025, 1), (0.055, 0.85), (n, 0)])
    piezo = osc(987.8, n, "square", width=0.4) * env
    piezo = eq(piezo, [(500, -6), (988, 0), (2000, 0), (3000, -5), (5000, -14), (9000, -34)])
    case = modal(n, [(410, 0.012, 1), (655, 0.008, 0.5)], strike=noise(0.002, rnd))
    return ending(stack((piezo, 0), (case, -10), (burst(0.01, 0.0015, rnd, [(800, -4), (2500, 0), (7000, -14)]), -16)), 0.02)


def _debris(seconds, rnd, count, start, lean=1.6, deep=-6):
    """Stones thrown up and raining down: big ones first and low, small ones later, soil trickling between them."""
    big = scatter(seconds, rnd, pieces(STONES, rnd, 14, (0.05, 0.12)), moments(rnd, count // 3, start, seconds * 0.75, lean), (deep - 6, deep + 2),
                  (-12, 0), lambda s: -7 * s)
    small = scatter(seconds, rnd, pieces(STONES, rnd, 20, (0.02, 0.06)), moments(rnd, count, start, seconds * 0.92, lean), (-4, 5), (-18, -4),
                    lambda s: -6 * s)
    return mix((big, 0), (small, 0))


def Explosion(v, rnd):
    """Dynamite in rock: a hard crack (shock and recorded shots), a boom that falls from 170 to 50 Hz with saturated mids,
    the roar of thrown rock darkening as it slows, recorded cannon for body, stones raining down, two outdoor echoes."""
    seconds = (2.0, 1.8, 2.2)[v]
    shock = burst(0.12, 0.010, rnd, [(80, -6), (400, 0), (2500, 0), (6000, -6), (14000, -20)])
    shot = rec(("rubberduck_bang/shot_01.ogg", "rubberduck_bang/cannon_03.ogg", DUCK % "shot_02")[v], (-5, -3, -6)[v], 0.3)
    boom = thump(0.9, (175, 160, 190)[v], (52, 48, 55)[v], 0.12, 3.5, 0.45)
    body = drive(shaped_noise(1.0, rnd, [(40, -8), (90, 0), (220, 0), (600, -7), (1800, -20)]) * 3, 2) * decay(1.0, 0.13)
    roar = sweep(shaped_noise(1.3, rnd, [(150, -4), (600, 0), (2500, -4), (8000, -16)]), "low", glide(1.3, 6500, 350, 0.6), 0.8) * decay(1.3, 0.15)
    gun = rec("rubberduck_bang/" + ("cannon_02.ogg", "bang_06.ogg", "cannon_01.ogg")[v], (-5, -6, -4)[v], 1.2, out=0.6)
    rock = rec(BFH % ("breaking_03", "misc_07", "rock_breaking_01")[v], -6, 0.6, out=0.3)
    rain = _debris(seconds, rnd, (70, 60, 80)[v], 0.16)
    dirt = grains(source("tinyworlds_steps/gravel.ogg"), seconds, rnd, 0.06, 40, 5) * line(seconds, [(0, 0), (0.25, 1), (seconds * 0.9, 0)])
    blast = stack((shock, 1), (shot, -1), (boom, 1), (body, 0), (roar, -2), (gun, -2), (rock, -5, 0.015))
    far_wall = lowpass(blast, 700)
    out = mix((dense(blast, -11, 9), 0), (far_wall, -15, 0.19), (far_wall, -20, 0.37))
    out = stack((out, 0), (rain, -11), (dirt, -21))
    return dense(close(reverb(out, rnd, 1.1, 0.10, 0.25, 0.03), seconds + 0.15, 0.6), -13)


def ExplosionFar(v, rnd):
    """The same blast from hundreds of metres: no crack, the boom arrives rounded, then rolls back from the hills in
    several slower swells (synthesis over a recorded cannon and distant thunder)."""
    seconds = (2.6, 2.3)[v]
    boom = thump(1.0, (150, 135)[v], (58, 54)[v], 0.15, 3.0, 0.5)
    gun = rec("rubberduck_bang/" + ("cannon_01.ogg", "bang_09.ogg")[v], (-7, -8)[v], 1.2, out=0.6)
    t = times(seconds)
    swell = sum(a * np.exp(-np.maximum(t - at, 0) / 0.13) * np.clip((t - at) / (0.02 + 0.07 * at), 0, 1)
                for at, a in (((0, 1), (0.30, 0.7), (0.68, 0.5), (1.15, 0.3)), ((0, 1), (0.38, 0.75), (0.82, 0.42), (1.25, 0.22)))[v])
    roll = shaped_noise(seconds, rnd, [(45, -8), (90, 0), (260, 0), (600, -8), (1400, -24), (4000, -50)]) * swell
    thunder = rec(DUCK2 % "thunder_01", (2, 4)[v], seconds, start=(0.1, 0.9)[v], out=1.0) * line(seconds, [(0, 0.3), (0.2, 1), (seconds, 0)])[:n_of(seconds)]
    blow = burst(0.3, 0.03, rnd, [(80, -4), (250, 0), (700, -3), (1500, -16), (4000, -40)])
    out = stack((boom, 2), (gun, 0), (roll, 2), (thunder, -13), (blow, 1))
    out = eq(reverb(out, rnd, 1.6, 0.12, 0.12, 0.04), [(60, -4), (120, -1), (300, 1), (600, 2), (1100, -6), (3000, -28), (8000, -60)])
    return dense(close(out, seconds, 0.9), -17, 8)


# ------------------------------------------------------------------ plants


def ChopWood(v, rnd):
    """Blade into a trunk: the recorded bite, the trunk's hollow answer (low wooden modes), torn fibres."""
    bite = rec(("kenney_rpg/OGG/chop.ogg", "oga_wood_metal/wood_and_metal_vol.2/wood16.aif", BFH % "wood_hit_01",
                "oga_wood_metal/wood_and_metal_vol.2/wood15.aif")[v], (-5, -3, 2, -2)[v], 0.16)
    base = (215, 240, 196, 228)[v]
    trunk = modal(0.2, [(base, 0.022, 1), (base * 2.1, 0.015, 0.7), (base * 3.6, 0.010, 0.5), (base * 5.9, 0.006, 0.3)], strike=noise(0.003, rnd))
    fibre = rec(BFH % ("wood_breaking_02", "wood_breaking_04", "wood_breaking_02", "wood_breaking_03")[v], (-3, -2, -6, -1)[v], 0.15, threshold=-8)
    edge = burst(0.04, 0.004, rnd, [(500, -8), (1800, 0), (4500, -4), (10000, -18)])
    out = stack((bite, 0), (trunk, -1), (fibre, -7, 0.006), (edge, -7))
    return dense(ending(out, 0.08), -20)


def ChopSoft(v, rnd):
    """Blade through a soft stalk: a short slice, wet flesh (recorded slime), leaves brushing."""
    slice_ = rec("kenney_rpg/OGG/knifeSlice2.ogg", (-5, -2, -7)[v], 0.09, start=(0, 0.02, 0.01)[v], out=0.06)
    wet = rec("rubberduck_water/" + ("slime_16.ogg", "slime_12.ogg", "slime_04.ogg")[v], (3, -3, 4)[v], 0.17, out=0.1, threshold=-9)
    leaf = rec("tinyworlds_steps/leaves0%d.ogg" % (1 + v % 2), (-2, 0, 2)[v], 0.2, out=0.14, threshold=-10)
    stalk = modal(0.1, [((310, 350, 280)[v], 0.012, 1), ((720, 810, 640)[v], 0.007, 0.5)], strike=noise(0.003, rnd))
    out = stack((slice_, -3), (wet, -1, 0.004), (leaf, -9), (stalk, 1), (thump(0.07, 210, 130, 0.014), -2))
    return dense(ending(shelf(out, 5000, -5), 0.08), -20)


def _creak(seconds, rnd, rate, modes):
    """Wood under load: fibres stick and slip; every slip knocks the trunk's modes. rate = slips per second over time."""
    n = n_of(seconds)
    rate = np.interp(np.linspace(0, 1, n), np.linspace(0, 1, len(rate)), rate)
    knocks, at = np.zeros(n), 0
    while at < n:
        knocks[at] = rnd.uniform(0.5, 1.0) * rnd.choice([-1, 1], p=[0.2, 0.8])
        at += max(int(SR / rate[at] * rnd.uniform(0.75, 1.3)), 20)
    return convolve(knocks, modal(0.12, modes, strike=noise(0.002, rnd)))[:n]


def TreeCrack(v, rnd):
    """The trunk gives way: one big crack, fibres tearing in quickening bursts, and the long creak of the stem bending
    (stick-slip through wooden modes, over a recorded creak played an octave lower)."""
    seconds = (1.10, 1.0)[v]
    first = stack((rec(BFH % "wood_breaking_02", -6, 0.2), 0), (rec("oga_wood_metal/wood_and_metal_vol.2/wood16.aif", -8, 0.25), -1),
                  (rec(BFH % ("wood_hit_03", "wood_hit_01")[v], -3, 0.25), -3), (burst(0.06, 0.006, rnd, [(300, -4), (1500, 0), (5000, -6), (12000, -22)]), -3))
    modes = [((235, 262)[v], 0.018, 1), ((415, 450)[v], 0.014, 0.9), (790, 0.010, 0.8), (1340, 0.007, 0.6), (2300, 0.004, 0.35)]
    creak = _creak(seconds, rnd, ((30, 22, 38, 55, 34, 20), (26, 45, 30, 62, 40, 18))[v], modes)
    creak = resample(concat(creak, creak[:n_of(0.2)]), line(seconds, [(0, 0.82), (0.3, 0.95), (0.55, 1.22), (0.75, 1.0), (seconds, 0.78)]))
    creak = fit(creak, seconds) * line(seconds, [(0, 0.1), (0.15, 0.6), (seconds * 0.6, 1), (seconds, 0)])
    old = rec("kenney_rpg/OGG/creak%d.ogg" % (1 + v), -13, seconds, out=0.3, threshold=-24) * 1.0
    snaps = scatter(seconds, rnd, pieces(TWIGS, rnd, 16, (0.03, 0.09)), np.concatenate([moments(rnd, 16, 0.02, 0.35, 1.5), moments(rnd, 22, 0.35, seconds * 0.88, 0.8)]),
                    (-9, 1), (-14, 0))
    second = rec(BFH % ("wood_breaking_03", "wood_breaking_04")[v], -5, 0.3, threshold=-9)
    out = stack((first, 4), (creak, -6), (old, -12, 0.05), (snaps, -3), (second, -3, (0.52, 0.42)[v]), (thump(0.2, 170, 80, 0.04), 0))
    return dense(close(reverb(out, rnd, 0.6, 0.08, 0.3), seconds + 0.08, 0.25), -20)


def TreeImpact(v, rnd):
    """A tree lands: the trunk's heavy thud and a smaller bounce, branches snapping under it, the crown's leaves crashing
    down as one broad rustle that settles."""
    seconds = (1.3, 1.45, 1.2)[v]
    bounce = (0.27, 0.33, 0.23)[v]
    thud = stack((rec(BFH % ("hit_02", "hit_07", "hit_06")[v], (-2, -3, -5)[v], 0.4, out=0.2), 0), (thump(0.4, (150, 135, 165)[v], (58, 54, 62)[v], 0.07, 3), 0),
                 (rec(DUCK % ("slam_03", "slam_04", "slam_02")[v], (-4, -3, -4)[v], 0.4, out=0.2), -2),
                 (burst(0.3, 0.035, rnd, [(100, -2), (350, 0), (1200, -5), (4000, -16), (10000, -34)]), -2))
    trunk = modal(0.3, [(185, 0.03, 1), (330, 0.022, 0.8), (610, 0.014, 0.6), (1050, 0.008, 0.4)], strike=noise(0.004, rnd))
    branch = scatter(seconds, rnd, pieces(TWIGS, rnd, 18, (0.03, 0.1)), moments(rnd, 38, 0.0, seconds * 0.65, 1.8), (-9, 2), (-14, 0), lambda s: -10 * s)
    crash = rec(BFH % ("wood_breaking_03", "wood_falling_02", "wood_breaking_04")[v], -4, 0.4, out=0.2, threshold=-9)
    leaf = concat(source("tinyworlds_steps/leaves01.ogg"), source("tinyworlds_steps/leaves02.ogg"))
    rustle = grains(leaf, seconds, rnd, 0.07, 90, 5) * line(seconds, [(0, 0.5), (0.05, 1), (0.3, 0.55), (seconds, 0)], 0.8)
    air = shaped_noise(seconds, rnd, [(200, -10), (700, 0), (2500, -3), (6000, -12), (14000, -30)]) * line(seconds, [(0, 0.4), (0.06, 1), (0.3, 0.3), (seconds, 0)], 0.7)
    out = stack((thud, 4), (trunk, 0), (thud, -5, bounce), (branch, -3), (crash, -4, 0.01), (rustle, -9), (air, -15))
    return dense(close(reverb(out, rnd, 0.7, 0.07, 0.25), seconds + 0.05, 0.45), -15, 10)


def BushPop(v, rnd):
    """A small plant comes out: the root lets go with a soft pop, leaves flick past, a few twigs."""
    seconds = (0.34, 0.30, 0.37)[v]
    pop = lowpass(rec(DUCK % ("plop_01", "plop_02", "plop_01")[v], (-4, -1, 0)[v], 0.07), 3000)
    leaf = concat(source("tinyworlds_steps/leaves0%d.ogg" % (1 + v % 2)), source(DUCK % ("paper_01", "paper_03", "paper_01")[v]))
    rustle = grains(leaf, seconds, rnd, 0.035, 110, 4) * line(seconds, [(0, 0.7), (0.03, 1), (0.14, 0.45), (seconds, 0)], 0.8)
    twig = scatter(seconds, rnd, pieces(TWIGS, rnd, 5, (0.02, 0.04)), moments(rnd, 5, 0.0, seconds * 0.6), (-3, 5))
    root = rec("fantozzi_steps/Fantozzi-footsteps/flac/Fantozzi-Sand%s.flac" % ("L3", "R3", "L2")[v], -5, 0.12, threshold=-9)
    out = stack((pop, 0), (thump(0.07, 260, 140, 0.014), -3), (shelf(rustle, 5000, -5), -1), (twig, -9), (lowpass(root, 2500), -8))
    return dense(ending(out, 0.12), -21)


# ------------------------------------------------------------------ the ground breaks into lumps (pitch 0.5 … 1.7 in the game)


def BreakRubble(v, rnd):
    """Stones tumbling: a first slab letting go, then lumps knocking against each other, smaller and rarer until they lie."""
    seconds = (0.62, 0.55, 0.68)[v]
    slab = rec(BFH % ("rock_breaking_01", "breaking_02", "rock_falling_02")[v], (-5, -4, -3)[v], 0.3, out=0.18)
    big = scatter(seconds, rnd, pieces(STONES, rnd, 10, (0.05, 0.1)), moments(rnd, 13, 0.0, seconds * 0.75, 1.3), (-12, -4), (-10, 0), lambda s: -24 * s)
    small = scatter(seconds, rnd, pieces(STONES, rnd, 14, (0.02, 0.06)), moments(rnd, 30, 0.01, seconds * 0.9, 1.4), (-5, 4), (-16, -3), lambda s: -18 * s)
    knock = modal(0.12, [(190, 0.02, 1), (340, 0.014, 0.8), (620, 0.009, 0.5)], strike=noise(0.004, rnd))
    dust = shaped_noise(seconds, rnd, [(150, -10), (450, 0), (1500, -4), (5000, -16), (12000, -34)]) * line(seconds, [(0, 0.3), (0.05, 1), (seconds, 0)], 0.7)
    out = stack((slab, 0), (big, 0), (small, -5), (knock, -3), (dust, -14))
    return dense(ending(shelf(out, 6000, -3), 0.15), -20)


def BreakStream(v, rnd):
    """Rubble sucked away: air rushing faster into a pipe, pebbles rattling through it one after the other and up, the
    pipe's own resonance, a last gulp."""
    seconds = (0.60, 0.54, 0.66)[v]
    path = glide(seconds, (420, 480, 380)[v], (1700, 2000, 1500)[v], 0.8)
    env = line(seconds, [(0, 0.45), (0.05, 1), (seconds * 0.6, 0.85), (seconds, 0)])
    air = sweep(noise(seconds, rnd, "pink"), "band", path, 1.1) * env
    hiss = sweep(noise(seconds, rnd), "band", path * 3, 0.9) * env
    stones, events = np.zeros(n_of(seconds)), pieces(STONES, rnd, 16, (0.02, 0.05))
    for t in moments(rnd, 46, 0.0, seconds * 0.85, 1.0):
        x = pitch(events[rnd.integers(len(events))], -7 + 11 * t / seconds + rnd.uniform(-2, 2)) * rnd.uniform(0.25, 1)
        at = int(t * SR)
        x = x[:len(stones) - at]
        stones[at:at + len(x)] += x
    pipe = comb(stones * env, (165, 185, 147)[v], 0.62, 0.45, 0.05)[:n_of(seconds)]
    gulp = osc(glide(0.09, 260, 620, 1.2), 0.09) * np.hanning(n_of(0.09))
    out = stack((air, -2), (hiss, -14), (stones * env, -3), (pipe, -3), (gulp, -12, seconds * 0.78))
    return dense(ending(shelf(out, 6000, -3), 0.12), -20)


def BreakSizzle(v, rnd):
    """Hot rock bursting: a crack, frying hiss whose spatter thins out, glowing pops (short falling blips with a click),
    some crumbling stone underneath."""
    seconds = (0.62, 0.55, 0.68)[v]
    crack = rec(BFH % ("rock_breaking_02", "rock_hit_01", "rock_breaking_03")[v], -5, 0.12)
    fry = clicks(seconds, rnd, 2600 * decay(seconds, 0.16), 2.0)
    fry = eq(bandpass(fry, 3000, 0.5), [(400, -8), (1500, 0), (5000, -1), (10000, -12), (16000, -30)])
    hiss = shaped_noise(seconds, rnd, [(500, -16), (2000, -2), (4500, 0), (9000, -8), (16000, -28)])
    hiss *= decay(seconds, 0.13) * (0.6 + 0.4 * lowpass(noise(seconds, rnd), 40) / 0.02).clip(0.2, 1.6)
    pops = np.zeros(n_of(seconds + 0.05))
    for t in moments(rnd, 13, 0.0, seconds * 0.85, 1.3):
        f, k = rnd.uniform(380, 1300), rnd.uniform(0.012, 0.03)
        x = osc(glide(k, f * 1.8, f, 0.5), k) * decay(k, k * 0.25) + 0.4 * noise(k, rnd) * decay(k, 0.002)
        at = int(t * SR)
        pops[at:at + len(x)] += x * rnd.uniform(0.25, 1) * (1 - 0.6 * t / seconds)
    crumble = scatter(seconds, rnd, pieces(STONES, rnd, 10), moments(rnd, 14, 0.02, seconds * 0.8, 1.3), (-9, -1), (-14, 0), lambda s: -10 * s)
    out = stack((crack, 3), (fry, -5), (hiss, -9), (pops, -2), (crumble, -6), (thump(0.12, 210, 100, 0.022), -4))
    return dense(ending(out, 0.18), -20)


def BreakChime(v, rnd):
    """Rock dissolving into light: a soft stony tick, then a shower of tiny glass bells on the D major pentatonic, each a
    little off, thinning out and climbing, with recorded glass dust between them and a breath of air."""
    seconds = (0.75, 0.68, 0.82)[v]
    scale = np.array([880.0, 987.8, 1174.7, 1318.5, 1480.0, 1760.0, 1975.5, 2349.3, 2637.0, 2960.0, 3520.0])
    bells = np.zeros(n_of(seconds + 0.5))
    for k, t in enumerate(moments(rnd, 44, 0.0, seconds * 0.7, 1.3)):
        place = np.clip(t / (seconds * 0.7) * 5 + rnd.uniform(-2, 4.5), 0, len(scale) - 1)
        f = scale[int(place)] * 2 ** (rnd.uniform(-18, 18) / 1200)
        x = bell_tone(0.4, f, rnd.uniform(0.018, 0.05), rnd, 10, (1, 2.32, 3.9), (1, 0.3, 0.12))
        at = int(t * SR)
        bells[at:at + len(x)] += fade(x, 0.0015) * rnd.uniform(0.35, 1) * (1 - 0.6 * t / seconds)
    dust = scatter(seconds, rnd, pieces([BFH % "glass_falling_02", BFH % "glass_breaking_06", DUCK % "glass_05"], rnd, 12, (0.02, 0.06)),
                   moments(rnd, 26, 0.0, seconds * 0.8, 1.2), (-10, -2), (-16, 0), lambda s: -10 * s)
    air = sweep(noise(seconds, rnd), "band", glide(seconds, 900, 5000), 1.5) * line(seconds, [(0, 0.2), (0.12, 1), (seconds, 0)])
    tick = rec(BFH % ("rock_hit_01", "rock_breaking_03", "rock_falling_08")[v], -6, 0.08)
    out = stack((bells[:n_of(seconds)], 0), (dust, -8), (air, -17), (tick, -1), (thump(0.1, 330, 165, 0.02), -5))
    return dense(ending(shelf(out, 6000, -4), 0.25), -20)


def BreakGrind(v, rnd):
    """Machines chewing rock: recorded breaking stone an octave down, driven by the cutter teeth (24 blows a second), a low
    growl of the drum, lumps crunching through."""
    seconds = (0.70, 0.62, 0.78)[v]
    t = times(seconds)
    teeth = (22, 26, 19)[v]
    phase = (t * teeth * (1 + 0.05 * np.sin(2 * np.pi * 3 * t))) % 1
    bite = np.exp(-phase * 3.2)
    env = line(seconds, [(0, 1), (0.08, 0.85), (seconds * 0.6, 0.7), (seconds, 0)])
    bed = concat(*[unit(source(BFH % n)) for n in ("rock_breaking_01", "breaking_03", "rock_falling_01")])
    rock = grains(pitch(bed, -9), seconds, rnd, 0.06, 70, 3) * (0.25 + bite) * env
    growl = osc(teeth * 4, seconds, "saw") + osc(teeth * 6.02, seconds, "saw") + noise(seconds, rnd, "pink") * 1.5
    growl = eq(drive(growl * (0.4 + bite) * env, 3), [(50, -6), (100, 0), (400, 0), (1000, -6), (3000, -20), (8000, -40)])
    scrape = shaped_noise(seconds, rnd, [(300, -12), (900, 0), (2200, -2), (5000, -12), (12000, -30)]) * bite ** 2 * env
    lumps = scatter(seconds, rnd, pieces(STONES, rnd, 12, (0.04, 0.09)), moments(rnd, 24, 0.0, seconds * 0.85), (-13, -4), (-10, 0))
    out = stack((rock, 0), (growl, -4), (scrape, -8), (lumps, -2), (thump(0.2, 170, 80, 0.04), 1), (rec(BFH % "rock_breaking_01", -9, 0.2), 0))
    return dense(ending(out, 0.18), -19)
