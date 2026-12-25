"""Planet Harvest · sound recipes: changing tools, dig shapes, refusals. All heard in 2D by the player who holds the tool.

Human tools open with a grip or latch (steel in rubber) and add half a second of their drive; alien tools open with a
touch of glass and add their field. The three dig shapes are one selector ring: count the clicks, feel the weight."""
from au_core import *
from rezepte.h_wechsel import *


# ------------------------------------------------------------------ slot and tools


def HotbarTick(v, rnd):
    """Tiny notch: a recorded switch cut to 20 ms, a small plastic mode, a breath of body so it is not a mouse click."""
    tick = hit("kenney_ui", ["switch13.wav", "switch6.wav"][v], 0.022, -5 + 2 * v)
    plastic = one(modal(0.05, [(1480 + 230 * v, 0.004, 1), (2350 + 420 * v, 0.003, 0.5)], strike=noise(0.001, rnd)))
    body = one(osc(glide(0.04, 560, 390 - 50 * v, curve=0.4), 0.04) * decay(0.04, 0.0045))
    return lowpass(mix((tick, -2), (plastic, -3), (body, -9)), 7000)


def DrawPick(v, rnd):
    """Hand drill: the grip slaps into the palm (recorded button plate, rubber thump), then the trigger is touched once:
    the brushed motor jumps to speed and drops off."""
    clack = hit("oga_metal_interactions", "metal_button_press1.wav", 0.12, -1)
    palm = one(osc(glide(0.08, 330, 190, curve=0.4), 0.08) * decay(0.08, 0.014))
    speed = line(0.27, [(0, 45), (0.07, 165), (0.13, 172), (0.27, 70)])
    blip = motor(speed, 0.27, rnd, teeth=9, whine=0.45, brush=0.35) * line(0.27, [(0, 0), (0.02, 0.8), (0.11, 1), (0.27, 0)], 1.0)
    return rest(lowpass(mix((clack, 0), (palm, -4), (blip, -7, 0.10)), 8000), 0.2, 1.8)


def DrawLaserPick(v, rnd):
    """Laser pick: a small latch snaps, a capacitor charges (tone climbing ever slower, as the voltage does), a faint
    glow of noise climbs with it, and a soft ready tone on D6 closes it."""
    latch = hit("kenney_rpg", "metalLatch.ogg", 0.09, -4)
    seat = one(modal(0.07, [(520, 0.010, 1), (910, 0.007, 0.6)], strike=noise(0.002, rnd)))
    t = times(0.30)
    climb = 480 + (1174.7 - 480) * (1 - np.exp(-t / 0.085)) / (1 - np.exp(-0.30 / 0.085))
    level = line(0.30, [(0, 0), (0.03, 0.35), (0.24, 1), (0.30, 0)])
    whine = one(partials(climb, 0.30, [1, 0.32, 0.12, 0.05]) * (1 + 0.12 * osc(100, 0.30)) * level)
    glow = one(sweep(noise(0.30, rnd), "band", climb * 2, q=5) * level)
    ready = warm(1174.7, 0.13, 0.022, 0.003, 0.12)
    return lowpass(mix((latch, -1), (seat, -5), (whine, -9, 0.05), (glow, -17, 0.05), (ready, -9, 0.31)), 7500)


def DrawDrillGlove(v, rnd):
    """Drill glove: finger servos zip shut in two short moves, the steel knuckles fall into each other one after the
    other, the last clack is the fist."""
    zip1 = motor(line(0.11, [(0, 95), (0.05, 190), (0.11, 150)]), 0.11, rnd, teeth=5, whine=0.8, brush=0.15) * adsr(0.11, 0.006, 0.1, 0.7, 0.03)
    zip2 = motor(line(0.13, [(0, 130), (0.09, 245), (0.13, 230)]), 0.13, rnd, teeth=5, whine=0.8, brush=0.15) * adsr(0.13, 0.006, 0.1, 0.8, 0.02)
    out = [(zip1, -8, 0.0), (zip2, -7, 0.135)]
    names = ["switch10.wav", "switch11.wav", "switch22.wav", "switch28.wav"]
    for k, name in enumerate(names):
        out.append((hit("kenney_ui", name, 0.05, -3 - k * 1.2), [-9, -8, -7, -6][k], [0.0, 0.125, 0.165, 0.2][k]))
    fist = hit("oga_metal_impact", "thud3.wav", 0.17, 1)
    bone = one(modal(0.12, [(310, 0.016, 1), (690, 0.012, 0.7), (1330, 0.007, 0.4)], strike=noise(0.002, rnd)))
    return lowpass(mix(*out, (fist, -1, 0.268), (bone, -4, 0.268)), 7500)


def DrawSuctionTrunk(v, rnd):
    """Suction trunk: the ribs of the hose clatter past each other (a slowing row of knocks in a plastic tube), then the
    mouth takes one gulp of air: noise through the tube, its resonance swallowed downwards, closed by a soft plop."""
    rattle = np.zeros(n_of(0.24))
    at, gap = 0.0, 0.013
    while at < 0.2:
        size = rnd.uniform(0.55, 1.0) * (1 - 2.2 * at)
        knock = modal(0.035, [(rnd.uniform(560, 660), 0.005, 1), (rnd.uniform(1150, 1450), 0.004, 0.8),
                              (rnd.uniform(2300, 2900), 0.002, 0.5)], strike=noise(0.001, rnd))
        i = int(at * SR)
        k = min(len(knock), len(rattle) - i)
        rattle[i:i + k] += one(knock)[:k] * size
        at, gap = at + gap, gap * 1.13
    tube = one(fit(comb(rattle, 185, 0.6, 0.5), 0.3))
    t = 0.27
    throat = line(t, [(0, 420), (0.10, 1050), (0.20, 520), (0.27, 230)])
    air = sweep(noise(t, rnd, "pink"), "band", throat, q=2.6) + 0.5 * sweep(noise(t, rnd), "band", throat * 2.7, q=2.5)
    air = one(air * line(t, [(0, 0), (0.05, 0.35), (0.14, 1), (0.21, 0.8), (0.27, 0)]))
    plop = hit("rubberduck_100a", "plop_02.ogg", 0.09, -7)
    grip = one(osc(glide(0.05, 300, 200), 0.05) * decay(0.05, 0.010))
    return rest(lowpass(mix((grip, -7), (tube, -2), (air, -1, 0.14), (plop, -4, 0.375)), 6500), 0.14, 2.0)


def DrawPlasmaDrill(v, rnd):
    """Plasma drill: a heavy latch (recorded steel plates, tuned down, housing thump), then the plasma catches: a short
    'fwip', a fizz of crackling gas over a buzzing arc that settles."""
    latch = hit("oga_metal_interactions", "metal_button_press2.wav", 0.2, -5)
    second = hit("kenney_ui", "switch22.wav", 0.07, -9)
    house = one(modal(0.18, [(176, 0.028, 1), (292, 0.022, 0.8), (515, 0.013, 0.5)], strike=noise(0.003, rnd)))
    t = 0.36
    catch = line(t, [(0, 0), (0.02, 0.5), (0.05, 1), (0.13, 0.62), (0.24, 0.35), (0.36, 0)])
    fizz = sweep(noise(t, rnd), "band", line(t, [(0, 900), (0.05, 3300), (0.36, 2100)]), q=0.9)
    fizz = one(fizz * (0.55 + 0.45 * osc(110, t, "saw")) * catch)
    spit = one(bandpass(clicks(t, rnd, 420, 2.0), 2900, q=0.9) * catch)
    arc = one(lowpass(osc(glide(t, 82, 110, 0.3), t, "saw"), 1400) * catch)
    return highpass(lowpass(mix((latch, 0), (house, -3), (second, -8, 0.055), (fizz, -2, 0.13), (spit, -4, 0.13), (arc, -13, 0.13)), 8000), 95)


def DrawTwinRotor(v, rnd):
    """Twin rotor drill: a lock, then two rotors spin up side by side. They never quite agree, so they beat; each chops
    the air at its own rate and both settle to a slow turn."""
    lock = hit("oga_metal_interactions", "metal_button_press1.wav", 0.12, -6)
    t = 0.47
    level = line(t, [(0, 0), (0.05, 0.4), (0.2, 1), (0.3, 0.8), (0.47, 0)])
    rotors = []
    for k, (top, late, teeth) in enumerate([(118, 0.17, 7), (131, 0.21, 6)]):
        speed = line(t, [(0, 34), (late, top), (0.3, top * 0.93), (t, top * 0.5)])
        rotor = motor(speed, t, rnd, teeth=teeth, whine=0.5, brush=0.1)
        chop = np.clip(osc(speed / 4, t, phase=0.3 * k), 0, 1) ** 1.5
        wind = one(sweep(noise(t, rnd), "band", 500 + speed * 7, q=1.0) * chop)
        rotors.append(mix((rotor * (0.65 + 0.35 * chop), 0), (wind, -4)) * level)
    settle = hit("kenney_ui", "switch11.wav", 0.06, -8)
    return rest(lowpass(mix((lock, 0), (one(rotors[0]), -5, 0.05), (one(rotors[1]), -5, 0.05), (settle, -12, 0.38)), 7000), 0.22, 1.6)


def DrawResonanceFork(v, rnd):
    """Resonance fork: a felt-soft touch and the two prongs ring on D5, a few hertz apart so the note breathes. The high
    clang mode of a real fork (6.27 times) is there for a moment only, a strange fifth hangs above."""
    t = 0.6
    ringing = modal(t, [(587.3, 0.105, 1), (591.6, 0.100, 0.45), (884.0, 0.075, 0.33), (1181.0, 0.055, 0.28),
                        (1770.0, 0.040, 0.14), (587.3 * 6.27, 0.012, 0.16)])
    ringing = one(ringing * np.clip(times(t) / 0.004, 0, 1))
    touch = one(bandpass(noise(0.02, rnd), 1500, q=1.0) * decay(0.02, 0.003))
    hum = one(osc(293.9, t) * decay(t, 0.07) * np.clip(times(t) / 0.02, 0, 1))
    return mix((ringing, 0), (touch, -14), (hum, -11))


def DrawPlasmaLash(v, rnd):
    """Plasma lash: a coil springs open (short dispersive chirps, each turn quicker and higher than the last, over a
    recorded steel spring), sparks jump between the turns, a detuned glassy tone lights up behind it."""
    out, at, gap = [], 0.0, 0.066
    for k in range(8):
        length = 0.10
        top = 1500 + 230 * k
        chirp = osc(glide(length, top, top * 0.34, curve=0.45), length) + 0.5 * osc(glide(length, top * 1.53, top * 0.5, curve=0.4), length)
        out.append((one(chirp * decay(length, 0.008)), -11 + 0.6 * k, at))
        at, gap = at + gap, gap * 0.84
    t = 0.5
    level = line(t, [(0, 0.25), (0.22, 0.6), (0.33, 1), (0.5, 0)])
    sparks = one(bandpass(clicks(t, rnd, line(t, [(0, 60), (0.33, 420), (0.5, 60)]), 2.0), 3000, q=0.7) * level)
    crackle = hit("oga_electricity", "crackleelectricityloop.wav", 0.34, -14, start=0.02)
    crackle = one(eq(crackle, [(200, -20), (800, 0), (3500, 0), (7000, -14)]))
    spring = hit("rubberduck_100a", "spring_04.ogg", 0.34, 3)
    tail = 0.24
    light = one(osc(740, tail) + 0.8 * osc(747, tail) + 0.4 * osc(1193, tail)) * line(tail, [(0, 0), (0.05, 1), (tail, 0)], 1.0)
    return rest(lowpass(mix(*out, (spring, -7), (sparks, -1), (crackle, -9, 0.05), (light, -11, 0.26)), 8000), 0.2, 1.8)


def DrawGravityGrapple(v, rnd):
    """Gravity grapple: a field swells (low harmonics that throb faster and faster, a hollow air column with it) and
    pulls the claw home: a round magnetic clunk with a low ring."""
    t = 0.34
    level = line(t, [(0, 0.22), (0.30, 1), (0.34, 0)], 1.4)
    f = glide(t, 73.4, 110, curve=1.6)
    thrum = partials(f, t, [0.7, 1, 0.9, 0.6, 0.45, 0.3, 0.18, 0.1], detune=9, rnd=rnd) + 0.5 * partials(f * 1.013, t, [0, 1, 0.8, 0.5, 0.3])
    throb = 0.55 + 0.45 * osc(glide(t, 13, 34), t, phase=0.25)
    thrum = one(drive(one(thrum), 1.6) * throb * level)
    hollow = one(sweep(noise(t, rnd, "pink"), "band", glide(t, 330, 900), q=4) * throb * level)
    glass = one(modal(0.12, [(932, 0.016, 1), (1497, 0.012, 0.6)]))
    clunk = hit("oga_metal_impact", "thud2.wav", 0.2, -6)
    magnet = one(modal(0.2, [(147, 0.030, 1), (221, 0.026, 0.9), (398, 0.020, 0.6), (745, 0.010, 0.35)], strike=noise(0.002, rnd)))
    return lowpass(mix((glass, -13), (thrum, -3), (hollow, -11), (clunk, -2, 0.325), (magnet, -1, 0.325)), 6500)


def DrawPhaseSplitter(v, rnd):
    """Phase splitter: two glass tones, each split into a pair that has drifted apart and flickers from one tone to the
    other. The pairs run together, a tiny snap, and the clean chord (F#5 and D6) rings on."""
    t = 0.30
    apart = line(t, [(0, 1.0), (0.1, 0.8), (t, 0.0)])
    level = line(t, [(0, 0.45), (0.22, 1), (0.3, 0.75)])
    flicker = 0.5 + 0.5 * osc(glide(t, 17, 42), t)
    tones = []
    for hertz, gate in ((740.0, flicker), (1174.7, 1 - flicker)):
        pair = osc(hertz * 2 ** (apart * 1.1 / 12), t) + osc(hertz * 2 ** (-apart * 1.3 / 12), t, phase=0.2)
        pair += 0.22 * osc(hertz * 2.76 * 2 ** (apart * 0.7 / 12), t)
        tones.append(pair * (0.25 + 0.75 * gate) * level)
    shimmer = one(tones[0] + 0.8 * tones[1])
    ice = one(bandpass(clicks(t, rnd, 260, 2.0), 3300, q=1.6) * level)
    snap_ = hit("kenney_ui", "switch12.wav", 0.03, -5)
    clean = one(modal(0.27, [(740.0, 0.045, 1), (1174.7, 0.038, 0.8), (740.0 * 2.76, 0.014, 0.25), (1174.7 * 2.76, 0.008, 0.12)]))
    return lowpass(mix((shimmer, -5), (ice, -19), (snap_, -7, 0.296), (clean, -1, 0.298)), 8500)


def DrawNaniteSwarm(v, rnd):
    """Nanite canister: the lid clicks open, hundreds of tiny legs and voices chitter (chirps of a few milliseconds in
    bursts, coloured by the can), the lid clicks shut."""
    t = 0.36
    swarm = np.zeros(n_of(t) + n_of(0.03))
    at = 0.0
    while at < t - 0.02:
        length = rnd.uniform(0.005, 0.013)
        start = rnd.uniform(1500, 3900)
        voice = osc(glide(length, start, start * rnd.uniform(0.75, 1.5)), length) * np.hanning(n_of(length))
        i = int(at * SR)
        swarm[i:i + len(voice)] += voice * rnd.uniform(0.25, 1.0) * (0.45 + 0.55 * np.sin(2 * np.pi * 11 * at) ** 2)
        at += rnd.exponential(0.0042)
    swarm = swarm[:n_of(t)] * line(t, [(0, 0.3), (0.12, 1), (0.28, 0.9), (t, 0.1)])
    legs = bandpass(clicks(t, rnd, 700, 1.5), 2300, q=1.2) * line(t, [(0, 0.3), (0.12, 1), (0.28, 0.9), (t, 0.1)])
    can = one(bandpass(swarm, 1250, q=2.5) + 0.8 * bandpass(one(legs), 640, q=3))
    lid = hit("kenney_ui", "switch30.wav", 0.06, -4)
    shut = hit("kenney_rpg", "metalLatch.ogg", 0.13, -6)
    tin = one(modal(0.12, [(640, 0.013, 1), (1250, 0.010, 0.7), (2110, 0.006, 0.4)], strike=noise(0.002, rnd)))
    return lowpass(mix((lid, -5), (one(swarm), -2, 0.03), (one(legs), -9, 0.03), (can, -4, 0.03), (shut, -5, 0.385), (tin, -5, 0.385)), 8500)


def DrawSingularity(v, rnd):
    """Singularity launcher: everything is pulled inwards (air and a detuned chord, swelling while they sink, cut off as
    if swallowed), a beat of nothing, then the breech locks: two heavy steel parts and a short room."""
    t = 0.33
    level = line(t, [(0, 0.16), (0.29, 1), (0.33, 0)], 1.5)
    f = glide(t, 392, 82, curve=1.5)
    sink = one(drive(partials(f, t, [1, 0.6, 0.4, 0.28, 0.2, 0.12], detune=12, rnd=rnd) + 0.7 * osc(f * 1.52, t), 1.3) * level)
    air = one(sweep(noise(t, rnd, "pink"), "band", glide(t, 2600, 330, curve=1.3), q=1.6) * level)
    breech = hit("oga_metal_interactions", "metal_button_press2.wav", 0.17, -7)
    bolt = hit("oga_metal_impact", "thud3.wav", 0.15, -7)
    mass = one(modal(0.2, [(131, 0.026, 1), (208, 0.024, 0.9), (356, 0.018, 0.7), (610, 0.011, 0.4)], strike=noise(0.003, rnd)))
    lock = mix((breech, -2), (mass, -2), (bolt, -5, 0.05))
    lock = fade(cut(reverb(lock, rnd, 0.3, 0.16, 0.4), 0, 0.245), 0, 0.1)
    return lowpass(mix((sink, -6), (air, -5), (one(lock), 0, 0.355)), 6500)


def DrawScanner(v, rnd):
    """Scanner: rubber key, then the instrument wakes: three soft chirps climbing D5, A5, D6, each sliding into its note,
    with the faint flutter of its data line."""
    key = one(osc(glide(0.05, 300, 190, 0.4), 0.05) * decay(0.05, 0.009))
    tick = hit("kenney_ui", "switch23.wav", 0.04, -6)
    out = [(key, -2), (tick, -3)]
    for k, hertz in enumerate((587.3, 880.0, 1174.7)):
        length = [0.09, 0.09, 0.2][k]
        slide = hertz * (1 - 0.16 * np.exp(-times(length) / 0.010))
        out.append((warm(slide, length, [0.03, 0.03, 0.038][k], 0.005, 0.22), [-7, -6, -4][k], 0.05 + 0.075 * k))
    t = 0.24
    data = one(bandpass(osc(1760, t) * (osc(71, t, "square") > 0) * (rnd.random(n_of(t)) * 0.3 + 0.7), 1760, q=3) * line(t, [(0, 0.3), (0.12, 1), (t, 0)]))
    return rest(lowpass(mix(*out, (data, -12, 0.05)), 6000), 0.16)


def DrawDynamite(v, rnd):
    """Charge: the canisters of the bundle knock together (three hollow tins, the strap creaks along), then the safety
    clip snaps on."""
    out = []
    for at, level, tone in ((0.0, -3, 410), (0.052, -7, 505), (0.088, -5, 440), (0.142, -9, 530)):
        tin = modal(0.1, [(tone, 0.014, 1), (tone * 1.83, 0.010, 0.7), (tone * 3.1, 0.006, 0.45), (tone * 4.7, 0.003, 0.3)], strike=noise(0.002, rnd))
        out.append((one(tin), level, at))
    chink = hit("rubberduck_100a", "tools_02.ogg", 0.16, -5)
    strap = hit("kenney_rpg", "handleSmallLeather2.ogg", 0.2, -2, start=0.06)
    clip = hit("kenney_rpg", "beltHandle1.ogg", 0.1, -9)
    spring = one(modal(0.09, [(1320, 0.010, 1), (2140, 0.007, 0.6), (3050, 0.004, 0.3)], strike=noise(0.0015, rnd)))
    return lowpass(mix(*out, (chink, -8), (strap, -13), (clip, -3, 0.245), (spring, -5, 0.245)), 7500)


def DrawBlueprint(v, rnd):
    """Build tool: a sheet unrolls (two paper recordings, the second as a rustle under it) and the projection flickers
    on: a quiet fifth, A5 and E6, gated irregularly until it stands."""
    flick = hit("kenney_rpg", "bookFlip2.ogg", 0.26, -3)
    rustle = hit("rubberduck_100a", "paper_03.ogg", 0.3, -4, start=0.1)
    roll = one(sweep(noise(0.26, rnd), "band", glide(0.26, 900, 2300), q=1.2) * (0.6 + 0.4 * osc(glide(0.26, 28, 60), 0.26)) * line(0.26, [(0, 0.5), (0.1, 1), (0.26, 0)]))
    t = 0.28
    gate = np.repeat(rnd.choice([0.12, 0.5, 1.0], int(np.ceil(t / 0.017))), n_of(0.017))[:n_of(t)]
    gate = lowpass(np.where(times(t) > 0.15, 1.0, fit(gate, t)), 220)
    holo = (osc(880, t) + 0.7 * osc(884.5, t) + 0.55 * osc(1318.5, t) + 0.15 * osc(2637, t)) * gate * line(t, [(0, 0.3), (0.14, 1), (t, 0)])
    return rest(lowpass(mix((one(flick), -3), (rustle, -7), (roll, -9), (one(holo), -10, 0.12)), 7500), 0.17, 1.6)


def ToolHolster(v, rnd):
    """Tool put away: it drops into its rubber cradle (dull clack, thump), the strap and cloth follow."""
    clack = lowpass(hit("oga_metal_interactions", "metal_button_press1.wav", 0.11, -5), 3200)
    cradle = one(osc(glide(0.1, 270, 165, 0.4), 0.1) * decay(0.1, 0.018))
    cloth = highpass(hit("kenney_rpg", "cloth4.ogg", 0.28, 0, start=0.06, fall=0.7), 180)
    leather = hit("kenney_rpg", "handleSmallLeather2.ogg", 0.2, -3, start=0.07)
    return lowpass(mix((clack, -1), (cradle, -3), (cloth, -6, 0.02), (leather, -8, 0.05)), 5500)


# ------------------------------------------------------------------ selector


def DigMode1(v, rnd):
    """Narrow profile: ONE step of the selector ring, small, high (ring on D6) and tight."""
    return detent(0.0, rnd, "switch26.wav", 0.11)


def DigMode2(v, rnd):
    """Medium profile: TWO steps, a tenth of a second apart, half an octave lower and rounder."""
    return mix((detent(0.52, rnd, "switch30.wav", 0.13), -2.5), (detent(0.58, rnd, "switch28.wav", 0.15), 0, 0.10))


def DigMode3(v, rnd):
    """Wide profile: THREE steps, an octave lower (ring towards D5), each heavier than the one before; the last one seats
    with a steel thud."""
    seat = hit("oga_metal_impact", "thud2.wav", 0.12, -5)
    return mix((detent(0.92, rnd, "switch22.wav", 0.12), -4), (detent(1.0, rnd, "switch23.wav", 0.12), -2.5, 0.093),
               (detent(1.12, rnd, "switch25.wav", 0.16), 0, 0.186), (seat, -9, 0.192))


def ToolOption(v, rnd):
    """The tool's own option: one middle step of the ring and a short warm A5 that answers it."""
    return lowpass(mix((detent(0.35, rnd, "switch27.wav", 0.12), 0), (warm(glide(0.03, 740, 880, 0.5).tolist() + [880.0] * 4000, 0.15, 0.028, 0.004, 0.2), -6, 0.055)), 7000)


def ScanFilter(v, rnd):
    """Scanner filter: key tick and two soft data tones, F#5 then A5, their surface roughened by a fast flutter."""
    out = [(hit("kenney_ui", "switch11.wav", 0.03, -5), -4)]
    for k, hertz in enumerate((740.0, 880.0)):
        length = [0.07, 0.14][k]
        tone = warm(hertz, length, [0.022, 0.026][k], 0.004, 0.3)
        flutter = 1 - 0.35 * (osc(94, length) > 0)
        out.append((one(lowpass(tone * flutter, 4000)), [-2, 0][k], 0.004 + 0.075 * k))
    breath = one(bandpass(noise(0.16, rnd), 2200, q=2) * line(0.16, [(0, 0.5), (0.08, 1), (0.16, 0)]))
    return rest(lowpass(mix(*out, (breath, -20)), 5500), 0.12)


# ------------------------------------------------------------------ refusals


def RefusePackFull(v, rnd):
    """Backpack full: a push against a stuffed bag (recorded leather and book thump, no ring) and a low double buzz of
    the pack's gauge, second one lower (A3, F#3)."""
    bag = lowpass(hit("kenney_rpg", "bookPlace2.ogg", 0.18, -4), 1800)
    cloth = hit("kenney_rpg", "cloth2.ogg", 0.2, -2, start=0.06)
    out = [(bag, 0), (lowpass(cloth, 2500), -9)]
    for k, hertz in enumerate((220.0, 185.0)):
        length = [0.085, 0.17][k]
        buzz = osc(hertz, length, "square", width=0.32) + 0.5 * osc(hertz * 1.006, length, "saw")
        buzz = lowpass(buzz, 950, order=4) * adsr(length, 0.008, 0.2, 0.75, [0.05, 0.12][k])
        out.append((one(buzz), -8, 0.10 + 0.115 * k))
    rattle = one(bandpass(noise(0.25, rnd), 1300, q=2) * np.clip(osc(185, 0.25), 0, 1) ** 4 * line(0.25, [(0, 0.6), (0.1, 1), (0.25, 0)]))
    return lowpass(mix(*out, (rattle, -24, 0.10)), 3000)


def RefuseRecharging(v, rnd):
    """Tool not ready: the trigger falls on nothing. A dry recorded switch without its brightness, a hollow little
    housing, no ring."""
    click = lowpass(hit("kenney_ui", ["switch24.wav", "switch38.wav"][v], 0.05, -6 - v), 3600)
    hollow = one(modal(0.08, [(430 + 45 * v, 0.008, 1), (815 - 60 * v, 0.006, 0.7), (1390, 0.003, 0.4)], strike=noise(0.002, rnd)))
    back = lowpass(hit("kenney_ui", ["switch38.wav", "switch24.wav"][v], 0.035, -8), 2800)
    return mix((click, -2), (hollow, -3), (back, -13, 0.042 + 0.008 * v))


def RefuseTooHard(v, rnd):
    """Rock too hard: the bit strikes (recorded dull steel, damped modes), glances off and skids over the stone:
    scraping noise whose pitch falls, chattering as it hops, a few grains of grit."""
    clank = lowpass(hit("oga_metal_impact", ["thud2.wav", "thud3.wav"][v], 0.22, [-3, -5][v]), 4200)
    steel = one(modal(0.2, [([392, 352][v], 0.026, 1), ([871, 790][v], 0.020, 0.7), ([1460, 1575][v], 0.012, 0.45), (2480, 0.006, 0.2)], strike=noise(0.003, rnd)))
    t = [0.27, 0.31][v]
    hop = 0.35 + 0.65 * np.clip(osc(glide(t, [62, 48][v], [26, 24][v]), t, phase=0.1), 0, 1)
    level = line(t, [(0, 0.3), (0.03, 1), (t, 0)], 0.8)
    scrape = one(sweep(noise(t, rnd), "band", glide(t, [2500, 2100][v], [1000, 850][v]), q=1.8) * hop * level)
    grit = one(bandpass(clicks(t, rnd, 330, 1.6), 2600, q=1.0) * level)
    return lowpass(mix((clank, 0), (steel, -5), (scrape, -4, 0.045), (grit, -8, 0.05)), 5500)


def RefuseNothing(v, rnd):
    """Nothing in reach: a short push of air that sinks, a trace of sleeve, a soft muffled tap. No tone, no click."""
    t = 0.2
    air = one(sweep(noise(t, rnd, "pink"), "band", glide(t, 1250, 420, 0.8), q=1.3) * line(t, [(0, 0.25), (0.035, 1), (t, 0)], 0.8))
    sleeve = lowpass(hit("kenney_rpg", "cloth4.ogg", 0.18, 1, start=0.07), 3000)
    tap = one(osc(glide(0.05, 300, 210), 0.05) * adsr(0.05, 0.004, 0.045, 0, 0.01))
    return rest(mix((air, 0), (sleeve, -11), (tap, -8)), 0.15, 1.5)


def Overheat(v, rnd):
    """Charged tool overheats: the relief valve pops, steam rushes out (recorded hiss pulled down into the middle, plus
    turbulent noise), the charge whines down and stalls, hot metal ticks at the end."""
    t = 1.05
    pop = hit("oga_metal_impact", "thud3.wav", 0.12, -3)
    hiss = one(eq(hit("oga_steam", "steam hisses - Marker #1.wav", t, -13, start=0.03, fall=0.6), [(200, -14), (900, 0), (3500, -2), (8000, -14)]))
    rush = sweep(noise(t, rnd), "band", line(t, [(0, 2600), (0.12, 3000), (t, 1100)]), q=0.8)
    flow = line(t, [(0, 0.5), (0.03, 1), (0.25, 0.75), (0.7, 0.28), (t, 0)])
    rush = one(rush * flow * (1 + 0.3 * lowpass(one(noise(t, rnd)), 30) * 4))
    fall_ = glide(0.85, 1180, 196, curve=0.9)
    whine = partials(fall_, 0.85, [1, 0.45, 0.25, 0.14, 0.07], detune=5, rnd=rnd) + 0.45 * osc(fall_ * 1.007, 0.85)
    whine = one(whine * (1 - 0.25 * (0.5 + 0.5 * osc(glide(0.85, 38, 12), 0.85))) * line(0.85, [(0, 0.6), (0.05, 1), (0.5, 0.6), (0.85, 0)]))
    ticks = []
    for at in (0.52, 0.67, 0.74, 0.90):
        tone = rnd.uniform(1500, 2500)
        ticks.append((one(modal(0.06, [(tone, 0.006, 1), (tone * 1.6, 0.004, 0.5)], strike=noise(0.001, rnd))), -19 + rnd.uniform(-2, 1), at))
    return lowpass(mix((pop, 0), (hiss * flow, -7), (rush, -4), (whine, -7), *ticks), 7500)


def HoldCancel(v, rnd):
    """Hold cancelled: the key is let go (soft tick) and a warm tone steps down, A4 to E4, quickly and quietly."""
    key = lowpass(hit("kenney_ui", "switch38.wav", 0.035, -5), 4000)
    first, second = warm(440.0, 0.06, 0.022, 0.004, 0.35), warm(329.6, 0.15, 0.026, 0.004, 0.35)
    air = one(bandpass(noise(0.12, rnd), 1100, q=1.2) * decay(0.12, 0.02))
    return rest(lowpass(mix((key, -5), (first, -2), (second, 0, 0.06), (air, -18)), 4500), 0.13)
