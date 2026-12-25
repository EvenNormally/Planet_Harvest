"""Planet Harvest · sound recipes: tools that run (group `lauf`).

Every running machine is one function of its speed over time (`_turbine`, `_rotors`, `_arc` …). Start, loop, load and
stop call the same function, so they share pitch and colour. Numbers the game code should know are the constants below.
"""
from rezepte.h_lauf import *

ROCK = ["rubberduck_break/bfh1_rock_falling_%02d.ogg" % k for k in (1, 2, 3, 5, 6, 8, 9)] + \
       ["rubberduck_break/bfh1_rock_breaking_%02d.ogg" % k for k in (1, 2, 3)]
STONES = ["rubberduck_100b/sfx100v2_stones_%02d.ogg" % k for k in (1, 2, 3)]
SPARKS = ["oga_electricity/crackleelectricityloop.wav", "rubberduck_loops/weird_01.ogg"]

SUCTION_SHAFT = 110.0    # Hz, turbine shaft (A2); first stage 9 blades = 990 Hz (B5), second 12 blades = 1320 Hz (E6)
ROTOR_A, ROTOR_B = 24.5, 25.25   # Hz, turns per second; 6 teeth each: 147 and 151.5 Hz, beating at 4.5 Hz
PLASMA_HUM = 110.0       # Hz (A2)
GRAPPLE_TONE, GRAPPLE_PULSE = 220 / 3, 4.0   # Hz (D2) and pulses per second
LASH_BUZZ = 146.8        # Hz (D3), arc re-ignitions per second
STICK_HUM = 73.4         # Hz (D2)
HAND_OVER = 0.50         # s into SuctionStart and RotorStart when the machine runs at loop speed: fade the loop in here
LASH_HAND_OVER = 0.24    # s, the same for LashStart
COLLAPSE = 0.15          # s from the start of Implosion to its thud


def _files(paths):
    """Resolves names whatever folder and ending the pack uses."""
    out = []
    for path in paths:
        pack, stem = path.split("/")[0], os.path.splitext(os.path.basename(path))[0]
        out.append(next(f for f in listing(pack) if os.path.splitext(os.path.basename(f))[0] == stem))
    return out


def _spool(seconds, first, tau, late=0.0):
    """Speed of a machine spinning up: from `first` towards 1, reaching it at HAND_OVER."""
    t = np.maximum(times(seconds) - late, 0)
    rise = 1 - np.exp(-t / tau)
    return first + (1 - first) * np.minimum(rise / (1 - np.exp(-(HAND_OVER - late) / tau)), 1.0)


def _relay(rnd, bright=1.0):
    """Contactor and trigger of a heavy hand tool: two contacts, a dull knock of the housing."""
    knock = modal(0.09, [(182, 0.012, 1.0), (415, 0.008, 0.6), (930, 0.005, 0.35), (2150, 0.003, 0.2 * bright)],
                  strike=noise(0.003, rnd))
    second = modal(0.05, [(640, 0.005, 0.5), (1900, 0.003, 0.4 * bright), (3300, 0.002, 0.2 * bright)], strike=noise(0.002, rnd))
    return normalize(mix((normalize(knock), 0), (normalize(second), -7, 0.013)), 0)


# ------------------------------------------------------------------ suction trunk


def _turbine(speed, rnd, air_power=2.4, whine=1.6):
    """Two-stage suction turbine behind a ribbed hose. Shaft orders and motor hum, blade tones 9 and 12 per turn with
    their side bands, air noise whose spectrum moves with the speed, the hose's own resonances, turbulence."""
    seconds = len(speed) / SR
    sway = 1 + 0.0035 * wander(seconds, rnd, 5)
    rate = snap(SUCTION_SHAFT, seconds) * speed * sway if np.ptp(speed) > 0 else steady(SUCTION_SHAFT, seconds, rnd, 0.0035, 5)
    angle = turns(rate)
    shaft = orders(angle, {1: 1.0, 2: 0.85, 3: 0.5, 4: 0.42, 5: 0.2, 6: 0.22, 7: 0.1, 8: 0.08}, rnd)
    blades = orders(angle, {9: 1.0, 8: 0.16, 10: 0.2, 18: 0.32, 17: 0.07, 19: 0.08, 27: 0.1}, rnd)
    blades += 0.65 * orders(angle, {12: 1.0, 11: 0.2, 13: 0.17, 24: 0.25, 36: 0.07}, rnd)
    blades *= 1 + 0.16 * wander(seconds, rnd, 9, 1)
    brushes = high(noise(seconds, rnd), 2500) * pulse(22 * angle, 4)
    gust = 1 + 0.13 * wander(seconds, rnd, 14, 1) + 0.09 * wander(seconds, rnd, 3)
    hose = lambda f: 0.42 + tube(92.0, 0.72, 2600)(f) * 1.6 + resonances([(610, 9, 0.9), (1130, 11, 0.6), (1720, 10, 0.35)])(f)
    rush = flow(speed, rnd, [(50, -26), (160, -11), (420, -3), (900, 0), (2200, -4), (4500, -11), (9000, -22), (18000, -42)],
                air_power, hose) * gust
    hiss = flow(speed, rnd, [(1200, -30), (3000, -4), (5200, 0), (8000, -7), (16000, -30)], air_power + 0.6) * gust
    buffet = flow(speed, rnd, [(30, -20), (70, 0), (180, -3), (400, -18), (1000, -40)], 1.5) * (1 + 0.3 * wander(seconds, rnd, 8))
    return mix((unit(rush) * _level(rush), 0), (hiss, -15), (buffet, -8), (shaft * speed, -14.5),
               (blades * speed ** whine, -3.5), (unit(brushes) * speed, -24))


def _level(x):
    return np.sqrt(np.mean(x ** 2))


def SuctionLoop(v, rnd):
    """Strong steady air rush through a ribbed hose over a two-stage turbine whine; 4 s = 440 shaft turns."""
    return drive(_turbine(np.ones(n_of(4.0)), rnd) * 0.2, 1.2)


def SuctionStart(v, rnd):
    """Relay knock, the motor's torque growl, then the same turbine from a quarter speed to full speed; the air follows
    the speed. From HAND_OVER on it stands at loop pitch and leaves."""
    seconds = 0.74
    speed = _spool(seconds, 0.24, 0.17)
    run = _turbine(speed, rnd)
    growl = drive(orders(turns(100 * speed ** 0.5), {1: 1, 2: 0.8, 3: 0.6, 4: 0.5, 6: 0.3, 8: 0.2}, rnd), 1.5) * decay(seconds, 0.07)
    out = mix((run, 0), (growl, -4), (_relay(rnd), 7))
    return hand_over(drive(out * 0.2, 1.2), seconds - HAND_OVER)


def SuctionStop(v, rnd):
    """The switch lets go, the air falls away at once, the turbine winds down behind it and dulls."""
    seconds = 0.8
    t = times(seconds)
    speed = 0.18 + 0.82 * np.exp(-(t / 0.40) ** 1.25)
    run = _turbine(speed, rnd, 2.7, 1.0) * np.interp(t, [0, 0.45, 0.72, 0.8], [1, 0.75, 0.06, 0])
    sigh = flow(np.exp(-t / 0.3), rnd, [(200, -14), (700, 0), (1800, -5), (5000, -25)], 1.5, tube(92.0, 0.8, 2000)) * np.exp(-t / 0.16)
    out = mix((run, 0), (sigh, -5), (_relay(rnd, 0.6), -4))
    return drive(out * 0.2, 1.2)


def SuctionLoad(v, rnd):
    """Rock being swallowed: recorded stones, each knocking along the ribs of the hose several times (hollow tube
    resonance), a stream of grit hissing past, now and then a lump that thuds. 3.6 s, so it never lines up with the loop."""
    seconds = 3.6
    clips = pieces(_files(ROCK + STONES), 0.07)
    crowd = np.exp(0.55 * wander(seconds, rnd, 5))
    rattle = scatter(seconds, rnd, clips, 34, (-7, 5), (-16, 0), crowd, bounces=(2, 6), hop=(0.014, 0.04), loss=-3.5)
    lumps = scatter(seconds, rnd, clips, 5, (-17, -10), (-7, 0), crowd, bounces=(1, 3), hop=(0.04, 0.08), loss=-5)
    hollow = resonances([(265, 5, 1.2), (560, 7, 1.0), (890, 7, 0.8), (1420, 6, 0.6), (2300, 5, 0.4)], 0.22)
    grit = scatter(seconds, rnd, [high(c, 1500) for c in clips], 260, (0, 14), (-20, -4), crowd)
    stream = around(noise(seconds, rnd), curve([(300, -30), (1200, -6), (2600, 0), (5000, -5), (11000, -26)])) * crowd
    stream *= 1 + 0.5 * wander(seconds, rnd, 40, 8, 0.2)
    out = mix((unit(around(rattle, hollow)), 0), (unit(around(lumps, hollow)), -4), (unit(low(grit, 6500)), -9), (unit(stream), -13))
    return ringed(lambda y: limit(y, -1), ringed(lambda y: compress(y, -14, 3, 0.002, 0.05), out * 0.3) * 2.2)


# ------------------------------------------------------------------ twin rotor drill


def _rotors(speed_a, speed_b, rnd, whoosh_power=2.0):
    """Two counter-rotating cutter heads of 6 teeth on one gearbox. Each: all orders of its rotation (no two teeth are
    alike), tooth passing with harmonics, gear mesh 24 and 48 per turn, wind cut by the teeth. Where teeth of both heads
    meet, the wind is chopped by both: the 4.5 Hz beat. The housing's resonances hold everything together."""
    seconds = len(speed_a) / SR
    still = np.ptp(speed_a) == 0
    parts, teeth, shake = [], [], wander(seconds, rnd, 5)
    for hertz, speed in ((ROTOR_A, speed_a), (ROTOR_B, speed_b)):
        sway = 1 + 0.0016 * shake + 0.0012 * wander(seconds, rnd, 4)
        rate = steady(hertz, seconds) * sway if still else hertz * speed * sway
        if still:   # the sway must not leave a broken turn at the seam
            rate *= snap(hertz, seconds) / rate.mean()
        angle = turns(rate)
        alive = {k: 0.30 * rnd.uniform(0.2, 1) / k ** 0.35 for k in range(1, 42)}
        cut_ = {6 * k: 1.0 / k ** 0.75 for k in range(1, 15)}
        gears = {24: 1.0, 23: 0.25, 25: 0.22, 48: 0.75, 47: 0.22, 49: 0.24, 72: 0.22, 96: 0.12}
        parts.append((orders(angle, alive, rnd) + orders(angle, cut_, rnd), orders(angle, gears, rnd), speed))
        teeth.append(pulse(6 * angle, 2.5))
    speed = 0.5 * (speed_a + speed_b)
    buzz = sum(p[0] * p[2] for p in parts)
    whine = sum(p[1] * p[2] ** 1.5 for p in parts) * (1 + 0.15 * wander(seconds, rnd, 8, 1))
    wind = flow(speed, rnd, [(80, -24), (250, -6), (700, 0), (1600, -3), (3500, -12), (9000, -32)], whoosh_power)
    wind *= 0.10 + 0.4 * (teeth[0] + teeth[1]) + 2.8 * teeth[0] * teeth[1]
    housing = resonances([(210, 3.5, 0.9), (430, 4, 1.0), (790, 5, 0.9), (1380, 5, 0.7), (2450, 4, 0.4)], 0.35)
    body = around(drive(buzz * 0.35, 1.6), housing)
    return mix((body / 0.45, 0), (whine * 0.30, 1.5), (wind, -7.5), (high(wind, 2500), -7.5))


def RotorLoop(v, rnd):
    """Twin rotor running free: 147 and 151.5 Hz tooth passing (beat 4.5 Hz), gears at 588 and 1176 Hz, chopped wind.
    4 s = 98 and 101 turns."""
    one = np.ones(n_of(4.0))
    return drive(_rotors(one, one, rnd) * 0.2, 1.2)


def RotorStart(v, rnd):
    """Trigger and gear lash clack, both heads spin up, the second a little behind, so the beat is fast at first and
    calms into the loop's. From HAND_OVER on they run at loop speed and leave."""
    seconds = 0.74
    run = _rotors(_spool(seconds, 0.2, 0.15), _spool(seconds, 0.13, 0.19, 0.03), rnd)
    lash = modal(0.12, [(430, 0.016, 1), (790, 0.012, 0.8), (1380, 0.008, 0.6), (2450, 0.005, 0.4)], strike=noise(0.003, rnd))
    out = mix((run, 0), (_relay(rnd), 6), (normalize(lash), 0, 0.034), (normalize(lash), -7, 0.058))
    return hand_over(drive(out * 0.2, 1.2), seconds - HAND_OVER)


def RotorStop(v, rnd):
    """Trigger release, the heads run down apart from each other, the last teeth can be counted, a gear clack ends it."""
    seconds = 0.8
    t = times(seconds)
    slow = lambda tau: 0.1 + 0.9 * np.exp(-(t / tau) ** 1.25)
    run = _rotors(slow(0.34), slow(0.40), rnd) * np.interp(t, [0, 0.5, 0.74, 0.8], [1, 0.85, 0.1, 0])
    lash = modal(0.1, [(380, 0.014, 1), (730, 0.010, 0.7), (1290, 0.006, 0.4)], strike=noise(0.003, rnd))
    out = mix((run, 0), (_relay(rnd, 0.6), -3), (normalize(lash), -12, 0.60))
    return drive(out * 0.2, 1.2)


def RotorLoad(v, rnd):
    """Teeth biting rock at the rate they pass (147 and 152 Hz), every bite of another size and answered by the rock;
    a grinding bed that catches and slips; recorded chips flying off against the housing. 3.6 s."""
    seconds = 3.6
    clips = pieces(_files(ROCK + STONES), 0.09)
    slip = np.exp(0.5 * wander(seconds, rnd, 9))
    rock = resonances([(240, 3, 1.0), (520, 3.5, 1.1), (980, 3.5, 0.9), (1750, 3, 0.7), (3100, 3, 0.35)], 0.15)
    bites = np.zeros(n_of(seconds))
    for hertz in (ROTOR_A, ROTOR_B):
        impulses = train(6 * turns(steady(hertz, seconds)), rnd, 0.85)
        for _ in range(3):   # three kinds of contact, shared out among the teeth
            grain = noise(0.02, rnd) * decay(0.02, rnd.uniform(0.0018, 0.004))
            bites += struck(impulses * (rnd.random(len(impulses)) < 0.5), grain)
    bites = low(around(bites, rock), 6500) * slip
    grind = around(noise(seconds, rnd), lambda f: rock(f) * curve([(150, -14), (500, 0), (2500, -4), (7000, -22)])(f))
    grind *= slip * (1 + 0.45 * wander(seconds, rnd, 60, 12, 0.1))
    crunch = scatter(seconds, rnd, [unit(high(c, 150)) for c in clips], 30, (-9, 0), (-12, 0), slip, bounces=(1, 2))
    chips = scatter(seconds, rnd, clips, 22, (0, 7), (-16, -2), slip, bounces=(1, 4), hop=(0.02, 0.06))
    out = mix((unit(bites), 0), (unit(grind), -5), (unit(low(crunch, 4500)), -1), (unit(low(chips, 6500)), -9))
    return ringed(lambda y: limit(y, -1), ringed(lambda y: compress(y, -14, 3, 0.002, 0.05), out * 0.28) * 2.2)


# ------------------------------------------------------------------ plasma drill


def PlasmaChargeLoop(v, rnd):
    """Coil under tension: transformer hum at 110 Hz with a second coil 3 Hz off, an inverter whine at 1650 Hz with side
    bands, tones that climb for ever (Risset, a fifth per round), plasma hiss pumped by the hum, crackle. The climb stays
    a climb at every pitch the game bends it to (0.8 … 1.6)."""
    seconds = 3.0
    angle = turns(steady(PLASMA_HUM, seconds, rnd, 0.002, 5))
    second = turns(steady(PLASMA_HUM + 3, seconds))
    coil = {1: 0.7, 2: 1.0, 3: 0.55, 4: 0.7, 5: 0.32, 6: 0.42, 7: 0.2, 8: 0.26, 10: 0.17, 12: 0.12, 14: 0.08, 16: 0.06}
    hum = drive((orders(angle, coil, rnd) + 0.6 * orders(second, coil, rnd)) * 0.35, 2.0)
    shiver = 1 + 0.35 * np.sin(2 * np.pi * turns(steady(11, seconds, rnd, 0.08, 3)))
    whine = orders(angle, {15: 1.0, 13: 0.3, 14: 0.2, 16: 0.22, 17: 0.3, 30: 0.12}, rnd) * shiver
    climb = endless_rise(seconds, rnd, 97, 1.5, 9, 700, 1.25, side=0.35) * (0.75 + 0.25 * shiver)
    hiss = around(noise(seconds, rnd), curve([(700, -26), (1800, -4), (3200, 0), (5500, -5), (12000, -30)]))
    hiss *= (0.25 + pulse(2 * angle, 3)) * np.exp(0.35 * wander(seconds, rnd, 10))
    sparks = [low(high(p, 700), 5500) for p in pieces(_files(SPARKS), 0.03, gap=0.012)]
    live = np.exp(0.9 * wander(seconds, rnd, 7))
    crack = crackle(seconds, rnd, 55, live, (1100, 4800)) + 1.1 * scatter(seconds, rnd, sparks, 12, (-9, 0), (-14, 0), live)
    out = mix((unit(hum), 0), (unit(whine), -15), (unit(climb), -3.5), (unit(hiss), -12), (unit(low(crack, 7000)), -7.5))
    return ringed(lambda y: limit(y, -1), out * 0.24)


def PlasmaShot(v, rnd):
    """Discharge: spark crack and the thump of the air it throws aside; a searing tear (falling noise with a rasp over a
    falling FM tone); a short saturated roar that closes; molten rock sizzling and spitting after it. The recorded shot
    under it and all pitches differ per variant."""
    seconds = 1.15
    t = times(seconds)
    base = [1.0, 0.88, 1.14][v]
    crack = highpass(noise(0.05, rnd), 1200) * decay(0.05, 0.003) + 0.8 * lowpass(noise(0.05, rnd), 3000) * decay(0.05, 0.007)
    thump = drive(osc((62 + 190 * np.exp(-t / 0.03)) * base, seconds) * 0.5 ** (t / 0.05), 3.0)
    fall = (210 + 2100 * np.exp(-t / 0.06)) * base
    rasp = 1 + 0.6 * osc(glide(seconds, 125 * base, 60), seconds, "tri")
    sear = sweep(noise(seconds, rnd), "band", (700 + 4200 * np.exp(-t / 0.07)) * base, 1.1) * rasp * 0.5 ** (t / 0.055)
    tear = fm(fall, [1.41, 1.5, 1.33][v], 2.6 * np.exp(-t / 0.10) + 0.5, seconds, 0.5) * 0.5 ** (t / 0.05)
    tear += 0.5 * osc(fall * 1.012, seconds, "saw") * 0.5 ** (t / 0.04)
    flutter = 1 + 0.4 * osc(glide(seconds, 74 * base, 38), seconds) + 0.3 * wander(seconds, rnd, 40, 6, 0.2)
    roar = sweep(noise(seconds, rnd, "pink"), "low", 420 + 4200 * np.exp(-t / 0.17), 0.9) * flutter
    roar = highpass(drive(unit(roar) * 0.5, 2.2) * 0.5 ** (t / 0.085), 110)
    shot = trim(source(_files(["rubberduck_bang/cannon_03", "rubberduck_bang/bang_05", "rubberduck_bang/cannon_05"])[v]), -26, 0.0)
    shot = highpass(fade(fit(resample(shot, [0.92, 0.85, 1.0][v]), 0.6), 0, 0.35), 120)
    dying = np.clip((t - 0.04) / 0.1, 0, 1) * 0.5 ** (t / 0.24)
    sizzle = around(noise(seconds, rnd), curve([(900, -30), (2200, -5), (3800, 0), (6500, -8), (13000, -32)]))
    sizzle *= dying * np.exp(0.25 * wander(seconds, rnd, 30, 4, 0.1))
    spit = crackle(seconds, rnd, 110, dying + 0.02, (1100, 4800), closed=False, heavy=1.5) * 0.5 ** (t / 0.35)
    out = mix((normalize(crack), 0), (normalize(thump), -5), (normalize(sear), -3), (normalize(tear), -7), (roar, -4),
              (normalize(shot), -8), (unit(sizzle), -24), (normalize(spit), -12))
    out = reverb(out, rnd, 0.6, 0.12, 0.4)
    return lowpass(fade(fit(limit(drive(out * 0.42, 1.2), -1), seconds), 0, 0.3), 11000)


# ------------------------------------------------------------------ gravity grapple


def GrappleChargeLoop(v, rnd):
    """Alien engine gathering gravity: twelve pulses in 3 s. Each pulse opens a formant over glassy, slightly stretched
    partials of D2 (every partial a pair that beats), draws a breath of air inwards before it, and sits on a deep thrum;
    above it glass tones climb for ever. Pitch range 0.8 … 1.6 (pulses 3.2 … 6.4 per second)."""
    seconds = 3.0
    t = times(seconds)
    phase = (t * GRAPPLE_PULSE) % 1.0
    off = lambda at: (phase - at + 0.5) % 1.0 - 0.5   # distance to a point of the pulse, across its ends
    swing = 1 + 0.10 * wander(seconds, rnd, 3)
    centre = 130 * (1 + 7.5 * np.exp(-(off(0.22) / 0.16) ** 2) * swing)   # where the formant stands, Hz
    swell = 0.28 + 0.72 * np.exp(-(off(0.24) / 0.19) ** 2)
    tone = np.zeros(len(t))
    for k, ratio in enumerate((1, 2.004, 3.02, 4.07, 5.19, 6.33, 7.6, 9.1, 10.9, 13.2, 16.1)):
        f = GRAPPLE_TONE * ratio
        for shift, level in ((0.0, 1.0), ((0.34, 0.67, 1.0)[k % 3], 0.75)):
            hertz = snap(f + shift, seconds)
            near = np.exp(-(np.log2(hertz / centre) / 0.85) ** 2)
            tone += level * near * np.sin(2 * np.pi * (hertz * t + rnd.random())) / (1 + 0.1 * k)
    thrum = drive(orders(turns(steady(GRAPPLE_TONE, seconds)), {1: 1, 2: 0.7, 3: 0.35, 4: 0.2}, rnd) * swell, 1.8)
    breath = around(noise(seconds, rnd), curve([(150, -20), (420, 0), (1100, -4), (3000, -20), (8000, -45)]))
    draw = (phase + 0.78) % 1.0
    breath *= draw ** 5 * np.clip((1 - draw) / 0.04, 0, 1) + 0.08   # swells up to the pulse, then snaps shut
    climb = endless_rise(seconds, rnd, 110, 1.5, 9, 620, 1.1, side=0.2) * (0.35 + 0.65 * swell)
    shimmer = endless_rise(seconds, rnd, 113, 1.5, 9, 1500, 0.8) * (0.35 + 0.65 * swell)
    out = mix((unit(tone * swell), 0), (unit(thrum), -5), (unit(breath), -10), (unit(climb), -8), (unit(shimmer), -14))
    return ringed(lambda y: limit(y, -1), drive(out * 0.24, 1.3))


# ------------------------------------------------------------------ plasma lash


def _arc(seconds, rnd, power, rate=None, closed=True, restless=0.62):
    """A held electric arc of alien make: it goes out and strikes again about 147 times a second, never evenly (buzz),
    fries the air between (hiss), spits (crackle, partly recorded), and its channel sings in glassy, wandering tones.
    `power` = level over time, `rate` = strikes per second over time."""
    n = n_of(seconds)
    mood = wander(seconds, rnd, 14, 0, 0.2)
    burst = np.exp(restless * mood) * power
    if rate is None:
        rate = steady(LASH_BUZZ, seconds) * (1 + 0.08 * wander(seconds, rnd, 18, 0, 0.3) + 0.03 * mood)
        rate *= snap(LASH_BUZZ, seconds) / rate.mean()
    angle = turns(rate)
    strikes = train(angle, rnd, 0.6, closed)
    grain = noise(0.012, rnd) * decay(0.012, 0.0016) + 0.15 * osc(1150, 0.012) * decay(0.012, 0.001)
    buzz = around(struck(strikes, grain), resonances([(480, 2, 0.9), (1150, 1.5, 0.8), (2600, 1.5, 0.8), (4300, 3, 0.35)], 0.06)) * burst
    growl = drive(orders(angle, {1: 0.8, 2: 1, 3: 0.75, 4: 0.6, 5: 0.45, 6: 0.32, 7: 0.25, 8: 0.2}, rnd) * 0.4, 2.2) * burst
    fry = around(noise(seconds, rnd), curve([(800, -28), (2000, -5), (3400, 0), (6000, -6), (12000, -28)]))
    fry *= burst * (0.35 + pulse(angle, 2))
    sparks = [low(high(p, 800), 6500) for p in pieces(_files(SPARKS), 0.03, gap=0.012)]
    spit = crackle(seconds, rnd, 130, burst ** 2, (1300, 5600), closed=closed)
    spit += 1.2 * scatter(seconds, rnd, sparks, 26, (-8, 2), (-16, 0), burst ** 2, closed=closed)
    glide_ = 1 + 0.028 * wander(seconds, rnd, 5) + 0.010 * wander(seconds, rnd, 16, 6, 0.1)
    song = np.zeros(n)
    for ratio, level in ((1, 1.0), (1.007, 0.6), (2.76, 0.55), (4.07, 0.3), (5.4, 0.18)):
        hertz = 588 * ratio * glide_
        hertz *= snap(588 * ratio, seconds) / hertz.mean() if closed else 1.0
        song += level * np.sin(2 * np.pi * turns(hertz) + 1.2 * np.sin(2 * np.pi * angle))
    song *= np.exp(0.5 * wander(seconds, rnd, 9)) * power
    return mix((unit(buzz), 0), (unit(growl), -7), (unit(fry), -9), (unit(low(spit, 6000)), -5), (unit(song), -5.5))


def LashLoop(v, rnd):
    """The lash held: restless arc, buzzing at 147 Hz with bursts, spitting and singing. 3 s."""
    out = _arc(3.0, rnd, np.ones(n_of(3.0)))
    return ringed(lambda y: limit(y, -1), ringed(lambda y: compress(y, -10, 2, 0.002, 0.05), out * 0.26) * 1.4)


def LashStart(v, rnd):
    """Ignition: one hard snap with a recorded electric hit, a zap falling into the arc's pitch, and the arc itself
    flaring up, strikes gathering from 60 to 147 per second; hands over to the loop."""
    seconds = 0.47
    t = times(seconds)
    power = np.minimum(t / 0.004, 1) * (0.75 + 1.2 * np.exp(-t / 0.05))
    arc = _arc(seconds, rnd, power, LASH_BUZZ * (1 - 0.6 * np.exp(-t / 0.06)), False, 0.3)
    snap_ = highpass(noise(0.03, rnd), 700) * decay(0.03, 0.0022) + modal(0.03, [(1900, 0.003, 0.5), (3300, 0.002, 0.4)])
    hit = lowpass(trim(source("oga_electricity/groundhit.wav"), -40), 7000)
    fall = 600 + 3000 * np.exp(-t / 0.022)
    zap = fm(fall, 2.76, 1.6, seconds, 0.3) * 0.5 ** (t / 0.028)
    knock = osc(150 + 260 * np.exp(-t / 0.012), seconds) * 0.5 ** (t / 0.03)
    out = mix((arc * 0.17, 0), (normalize(snap_), -1), (normalize(hit), -6), (normalize(zap), -5), (normalize(knock), -4))
    return hand_over(limit(drive(out, 1.2), -1), seconds - LASH_HAND_OVER)


# ------------------------------------------------------------------ nanite swarm


def _chitter(rnd, height=1.0):
    """One nanite at work: a short run of glassy ticks, hurrying or slowing a little."""
    count, gap = rnd.integers(3, 10), rnd.uniform(0.011, 0.026)
    hertz, bend = rnd.choice([1175, 1480, 1760, 1976, 2350, 2960]) * rnd.uniform(0.97, 1.03) * height, rnd.uniform(0.96, 1.05)
    drift = rnd.uniform(0.88, 1.12)
    out, at = np.zeros(n_of(0.45)), 0.0
    for k in range(count):
        life = rnd.uniform(0.0022, 0.005)
        tick = modal(life * 8, [(hertz, life, 1.0), (hertz * 2.76, life * 0.5, 0.35), (hertz * 0.51, life * 0.8, 0.4)])
        tick = fade(tick, 0.0004, life)
        place(out, tick * np.sin(np.pi * (k + 0.8) / (count + 0.6)) ** 0.7 * rnd.uniform(0.6, 1), int(at * SR), False)
        hertz *= bend
        gap *= drift
        at += gap
    return trim(out, -50)


def _swarm(seconds, rnd, density, closed=True, height=None, busy=1.0):
    """The swarm: chittering, the fizz of rock turned to dust, small recorded crumbs, and the hum of thousands of tiny
    drives (a cloud of tones around D4, all drifting)."""
    voices = [_chitter(rnd) for _ in range(70)]
    near = scatter(seconds, rnd, voices, 30 * busy, (-3, 3), (-12, 0), density, closed)
    far = scatter(seconds, rnd, voices, 70 * busy, (2, 7), (-14, -3), density, closed)
    fizz = crackle(seconds, rnd, 1500, density, (1600, 5200), (0.0003, 0.0009), closed, 1.4)
    dust = around(noise(seconds, rnd), curve([(500, -20), (1500, -4), (3000, 0), (5500, -7), (12000, -32)]))
    dust *= density * (1 + 0.5 * wander(seconds, rnd, 45, 8, 0.1))
    crumbs = scatter(seconds, rnd, [unit(high(c, 420)) for c in pieces(_files(ROCK), 0.05)], 90 * busy, (-7, 3), (-14, 0), density, closed)
    drives = np.zeros(n_of(seconds))
    for _ in range(16):
        hertz = 294 * 2 ** rnd.normal(0, 0.09)
        rate = steady(hertz, seconds) * (1 + 0.02 * wander(seconds, rnd, 6))
        rate *= snap(hertz, seconds) / rate.mean() if closed else 1.0
        drives += orders(turns(rate if height is None else rate * height), {1: 1, 2: 0.8, 3: 0.5, 4: 0.35, 6: 0.15}, rnd) \
            * np.exp(0.6 * wander(seconds, rnd, 8))
    return [(unit(near), 0), (unit(low(far, 7000)), -7), (unit(low(fizz, 7000)), -6), (unit(dust), -13),
            (unit(low(crumbs, 4500)), -3), (unit(drives * density), -5)]


def NaniteLoop(v, rnd):
    """Swarm eating rock, 4 s: the density breathes, nothing repeats within the loop."""
    density = np.exp(0.38 * wander(4.0, rnd, 2.5))
    out = mix(*_swarm(4.0, rnd, density))
    return ringed(lambda y: limit(y, -1), ringed(lambda y: compress(y, -10, 2, 0.002, 0.06), out * 0.26) * 1.4)


def NaniteDone(v, rnd):
    """The chitter thins out and sinks, then one soft glassy tick (A5 with D6) and a tiny knock close the job."""
    seconds, at = 0.8, 0.46
    t = times(seconds)
    density = np.clip(1 - t / 0.47, 0, 1) ** 2.0 + 1e-4
    swarm = mix(*_swarm(seconds, rnd, density, closed=False, height=1 - 0.35 * np.clip(t / 0.44, 0, 1), busy=0.42))
    swarm *= np.clip((0.50 - t) / 0.22, 0, 1)
    tick = modal(0.3, [(880, 0.034, 1.0), (883.5, 0.03, 0.5), (1175, 0.026, 0.6), (2430, 0.010, 0.22), (4760, 0.004, 0.08)])
    knock = modal(0.08, [(294, 0.012, 1.0), (587, 0.007, 0.4)], strike=noise(0.002, rnd))
    out = mix((swarm * 0.3, 0), (fade(normalize(tick), 0.0012, 0.05), -4, at), (normalize(knock), -9, at))
    return fade(fit(reverb(limit(out, -1), rnd, 0.4, 0.10, 0.6), 0.8), 0, 0.12)


# ------------------------------------------------------------------ singularity


def SingularityThrow(v, rnd):
    """Launch: a deep thump whose pitch falls through the low mids (saturated, so small speakers carry it) with a hollow
    knock and a recorded muffled hit; then the air whistles inwards after it: glassy tones and a breath that rise, swell
    and snap shut."""
    seconds = 0.68
    t = times(seconds)
    thump = highpass(drive(osc([64, 57][v] + [210, 250][v] * np.exp(-t / 0.03), seconds) * 0.5 ** (t / 0.042), 4.0), 70)
    second = drive(osc([220, 196][v] + 420 * np.exp(-t / 0.016), seconds) * 0.5 ** (t / 0.026), 2.0)
    hit = highpass(trim(source(_files(["rubberduck_100a/hit_03", "rubberduck_break/bfh1_hit_06"])[v]), -26, 0.0), 120)
    puff = lowpass(noise(0.14, rnd), 2200) * decay(0.14, 0.016)
    shut = [0.45, 0.50][v]
    u = np.clip(t / shut, 0, 1)
    swell = np.where(t < shut, 0.05 + 0.95 * u ** 2.2, np.exp(-(t - shut) / 0.012))
    climb = [440, 370][v] * ([3.0, 3.6][v] ** (u ** 1.5))
    whistle = sum(a * np.sin(2 * np.pi * turns(climb * r) + 0.5 * np.sin(2 * np.pi * turns(climb * r * 0.5)))
                  for r, a in ((1, 1.0), (1.011, 0.7), (1.503, 0.4), (2.76, 0.18)))
    breath = sweep(noise(seconds, rnd), "band", climb * 1.1, 1.8)
    out = mix((normalize(thump), -4), (normalize(second), -4), (normalize(hit), -4), (normalize(puff), -4),
              (normalize(whistle * swell), -11), (normalize(breath * swell), -7))
    return fade(fit(reverb(limit(drive(out, 1.4), -1), rnd, 0.5, 0.12, 0.35), seconds), 0, 0.09)


def SingularityStick(v, rnd):
    """It bites into rock: a heavy muffled clamp (recorded slam and rock hit, dulled, over a struck body), three glassy
    claws locking in quick succession, dust trickling, and the low hum of D2 waking up with a slow beat (2.2 Hz), then
    sinking under the rock."""
    seconds = 0.8
    t = times(seconds)
    slam = highpass(lowpass(trim(source(_files(["rubberduck_100a/slam_02"])[0]), -26, 0.0), 1900), 90)
    stone = lowpass(trim(source(_files(["rubberduck_break/bfh1_rock_breaking_01"])[0]), -26, 0.0), 3200)
    body = modal(0.35, [(98, 0.030, 0.7), (163, 0.030, 0.9), (252, 0.026, 1.0), (397, 0.02, 0.9), (640, 0.013, 0.6), (1010, 0.008, 0.35)],
                 strike=lowpass(noise(0.004, rnd), 2600))
    body = drive(normalize(body, 0), 2.0)
    claws = np.zeros(n_of(0.3))
    for at, tone in ((0.030, 740), (0.058, 880), (0.082, 1175)):
        claw = modal(0.09, [(tone, 0.011, 1.0), (tone * 2.76, 0.005, 0.4), (tone * 0.5, 0.014, 0.6)], strike=noise(0.002, rnd))
        place(claws, normalize(claw), int(at * SR), False)
    wake = np.clip((t - 0.06) / 0.18, 0, 1) ** 1.5 * np.clip((0.8 - t) / 0.42, 0, 1) ** 1.6
    chord = {1: 0.4, 2: 0.8, 3: 1.0, 4: 0.8, 5: 0.5, 6: 0.4, 7: 0.3, 9: 0.2, 11: 0.1}
    hum = sum(orders(turns(np.full(len(t), f)), chord, rnd) for f in (STICK_HUM, STICK_HUM + 2.2))
    hum = drive(hum * wake * 0.4, 1.8)
    trickle = scatter(seconds, rnd, pieces(_files(ROCK), 0.05), 40, (-6, 4), (-18, 0), np.exp(-t / 0.12), closed=False)
    out = mix((normalize(slam), -5), (normalize(stone), -4), (normalize(body), -3), (normalize(claws), -7), (normalize(hum), -10),
              (normalize(lowpass(trickle, 5000)), -13, 0.05))
    return fade(fit(limit(drive(out, 1.4), -1), seconds), 0, 0.1)


def SingularityPull(v, rnd):
    """The 1.2 s in which rock is dragged in; everything rises to the very end and is cut off by the collapse: a roar whose
    spectrum opens from 250 Hz to 3.6 kHz, throbbing faster and faster (5 to 34 per second), a chord of glassy tones bent
    upwards, stones played backwards (they rush in instead of flying off), a growling floor."""
    top = 1.2
    seconds = top + 0.13
    t = times(seconds)
    u = np.clip(t / top, 0, 1)
    end = np.where(t < top, 1.0, np.exp(-(t - top) / 0.003))
    grow = db(-21 + 21 * u ** 1.1) * end
    throb = turns(5 * (34 / 5) ** (u ** 1.3))
    beat = 1 - (0.62 - 0.27 * u) * (0.5 + 0.5 * np.cos(2 * np.pi * (throb + 0.5)))
    raw = noise(seconds, rnd, "pink")
    level = lambda x: x / np.sqrt(np.maximum(lowpass(x ** 2, 3.0), 1e-9))   # even course: only `grow` makes it louder
    roar = sweep(raw, "low", 320 * (3600 / 320) ** (u ** 1.25), 1.2) + 0.8 * sweep(raw, "band", 240 * (1900 / 240) ** (u ** 1.2), 2.2)
    roar = drive(level(pad(roar, 0.3, 0.3))[int(0.3 * SR):][:len(t)] * 0.45, 1.6) * beat
    bend = 1 + 2.4 * u ** 2.0
    glass = np.zeros(len(t))
    for ratio, amount in ((1, 1.0), (1.008, 0.7), (1.5, 0.7), (2.02, 0.6), (3.03, 0.4), (4.17, 0.25), (5.43, 0.12)):
        glass += amount * np.sin(2 * np.pi * turns(147 * ratio * bend) + 0.8 * u * np.sin(2 * np.pi * throb))
    glass *= 0.5 + 0.5 * beat
    clips = [fade(reverse(c), 0.01, 0.0008) for c in pieces(_files(ROCK + STONES), 0.13)]
    stones = scatter(seconds, rnd, clips, 80, (-9, 2), (-14, -3), 0.3 + u, closed=False)
    stones += 0.9 * scatter(seconds, rnd, clips, 40, (-14, -7), (-10, -2), 0.3 + u, closed=False)
    floor = drive(orders(turns(55 * bend ** 0.6), {1: 1, 2: 0.8, 3: 0.6, 4: 0.4, 6: 0.2}, rnd) * 0.5, 2.0) * beat
    out = mix((unit(roar) * grow, 0), (unit(glass) * grow, -5), (unit(lowpass(stones, 6000)) * grow, -4), (unit(floor) * grow, -7))
    return fade(fit(reverb(limit(out * 0.18, -1, release=0.03), rnd, 0.35, 0.05, 0.4), seconds), 0, 0.05)


def Implosion(v, rnd):
    """Collapse: the last air is gulped in (70 ms) and it goes dead silent; at COLLAPSE the thud: a sub falling to 32 Hz,
    its saturated upper body from 420 down to 90 Hz (what a laptop plays of it), a crack of rock, a shock wave whose
    spectrum closes, recorded bangs under it, stones and a cave-in raining down, a dark glassy ring sinking, and the room
    answering."""
    seconds = 1.95
    t = times(seconds)
    after = np.maximum(t - COLLAPSE, 0)
    on = (t >= COLLAPSE).astype(float)
    g = times(0.07)
    gulp = sweep(noise(0.07, rnd), "band", 300 * (2600 / 300) ** (g / 0.07), 1.0) * (0.2 + 0.8 * (g / 0.07) ** 2)
    gulp = fade(gulp + 0.12 * osc(glide(0.07, 220, 900), 0.07) * (0.1 + (g / 0.07) ** 2), 0.0005, 0.004)

    falling = lambda to, over, tau: np.sin(2 * np.pi * turns((to + over * np.exp(-after / tau)) * on)) * on
    sub = falling([34, 31][v], [115, 150][v], 0.05) * 0.5 ** (after / 0.16)
    upper = falling([92, 84][v], [330, 280][v], 0.04) * 0.5 ** (after / 0.11)
    knee = falling([210, 185][v], [520, 610][v], 0.03) * 0.5 ** (after / 0.055)
    body = drive(upper * 0.8 + knee * 0.8, 3.5) + 0.7 * drive(sub, 2.0)
    crack = lowpass(noise(0.2, rnd), 5200) * decay(0.2, 0.010) + 0.6 * bandpass(noise(0.2, rnd), 1400, 1.2) * decay(0.2, 0.03)
    shock = sweep(noise(seconds, rnd, "pink"), "low", 300 + 4300 * np.exp(-after / 0.18), 0.8)
    shock = highpass(drive(unit(shock) * 0.6, 2.2), 130) * on * 0.5 ** (after / 0.13)
    shock *= 1 + 0.3 * wander(seconds, rnd, 30, 5, 0.2)
    bangs = _files([["rubberduck_bang/cannon_02", "rubberduck_bang/bang_05"], ["rubberduck_bang/bang_03", "rubberduck_bang/cannon_01"]][v])
    bangs = [normalize(highpass(resample(trim(source(b), -26, 0.0), pace), 110)) for b, pace in zip(bangs, (0.78, 0.7))]
    bang = mix((bangs[0], 0), (bangs[1], -2))
    rain = times(1.7)
    cave = trim(source(_files(["oga_cave_in/cave_in_-_starninjas"])[0]), -30)
    cave = fit(resample(cut(cave, [0.2, 1.7][v]), 0.72), 1.7)
    cave = lowpass(cave, 2800) * 0.5 ** (rain / 0.33) * np.minimum(rain / 0.06, 1)
    stones = scatter(1.7, rnd, pieces(_files(ROCK + STONES), 0.1), 38, (-12, 1), (-16, 0), np.exp(-rain / 0.35), closed=False)
    ringing = np.zeros(len(t))
    for ratio, level, life in ((2, 1.0, 0.26), (2.02, 0.7, 0.24), (3.03, 0.8, 0.2), (4.17, 0.7, 0.17), (6.33, 0.45, 0.12), (9.1, 0.25, 0.08)):
        ringing += level * np.sin(2 * np.pi * turns(73.4 * ratio * (0.82 + 0.18 * np.exp(-after / 0.4)))) * 0.5 ** (after / life) * on
    blast = mix((normalize(body), -1), (normalize(crack), -1, COLLAPSE), (normalize(shock), 4), (normalize(bang), -1, COLLAPSE),
                (normalize(cave), -9, COLLAPSE + 0.03), (normalize(lowpass(stones, 5000)), -12, COLLAPSE + 0.12),
                (normalize(ringing), -10))
    blast = drive(fit(blast, seconds) * 0.8, 2.6)
    room = fit(reverb(highpass(blast, 160), rnd, 1.3, 1.0, 0.35, 0.02, 0.4, 1.6), seconds) - 0.5 * highpass(blast, 160)
    blast = blast + 0.12 * room
    quiet = np.interp(t, [0, COLLAPSE - 0.001, COLLAPSE], [0, 0, 1])   # the room must not leak into the silence
    out = mix((limit(normalize(blast, 3) * quiet, -1, release=0.04), 0), (normalize(gulp), -8))
    return fade(fit(out, seconds), 0, 0.5)


def SingularityTrigger(v, rnd):
    """Remote trigger: a rubberised key with a firm switch behind it (press and release tick), then the transmitter's
    short glassy whine that climbs a fifth and is gone."""
    seconds = 0.33
    t = times(seconds)
    press = modal(0.06, [(310, 0.008, 1.0), (690, 0.006, 0.7), (1650, 0.0035, 0.5), (3100, 0.002, 0.25)], strike=noise(0.002, rnd))
    release = modal(0.04, [(820, 0.004, 0.7), (2100, 0.0025, 0.5)], strike=noise(0.0015, rnd))
    climb = 880 * 1.5 ** np.clip((t - 0.03) / 0.17, 0, 1)
    shape = np.clip((t - 0.025) / 0.05, 0, 1) * np.where(t < 0.2, 1, 0.5 ** ((t - 0.2) / 0.022))
    whine = (np.sin(2 * np.pi * turns(climb)) + 0.6 * np.sin(2 * np.pi * turns(climb * 1.009))
             + 0.22 * np.sin(2 * np.pi * turns(climb * 2.76)) + 0.35 * np.sin(2 * np.pi * turns(climb * 0.5))) * shape
    air = bandpass(noise(seconds, rnd), 2400, 1.5) * shape
    return fade(mix((normalize(press), 0), (normalize(release), -9, 0.075), (normalize(whine), -10), (normalize(air), -24)), 0, 0.04)
