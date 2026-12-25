"""Planet Harvest · sound recipes: the player's body. Jump and landing, suit thrusters, swimming, gravity lift, teleport.
No voice and no breath anywhere. Recordings are CC0; gas and alien technology are synthesis."""
from rezepte.h_koerper import *

CLOTH = [RPG + "cloth%d.ogg" % k for k in (2, 4, 1, 3)]
ROCKS = ["rubberduck_break/bfh1_rock_falling_0%d.ogg" % k for k in (2, 4, 8, 1, 3)]


def JumpUp(v, rnd):
    """Push-off: suit cloth snapping taut, straps and gear shifting, the soles scraping off the ground."""
    seconds = 0.32
    cloth = highpass(strike(CLOTH[v], 0.28, rnd.uniform(1, 3), out=0.6), 180)
    straps = strike(RPG + ("handleSmallLeather2.ogg", "clothBelt2.ogg", "handleSmallLeather.ogg")[v], 0.2, rnd.uniform(-1, 2), out=0.7)
    course = line(0.16, [(0, 0), (0.003, 1), (0.05, 0.6), (0.16, 0)])
    scrape = sweep(texture([SAND[v], STONE[v]], 0.16, rnd, 0.04, 100), "band", glide(0.16, 900, 2600), q=0.8) * course
    swish = sweep(noise(seconds, rnd, "pink"), "band", glide(seconds, 500, 1500), q=1.2) * line(seconds, [(0, 0), (0.07, 1), (0.3, 0)], 1.4)
    buckle = plate(0.08, rnd, [(2350, 0.008, 1), (3480, 0.006, 0.7)])
    return fade(blend((cloth, -23), (straps, -26, 0.02), (scrape, -23), (swish, -28), (boot(v, rnd, 0.3, 0.05, toe=-20), -29),
                      (buckle, -38, rnd.uniform(0.06, 0.1))), 0, 0.06)


def JumpAir(v, rnd):
    """Air jump: the valve snaps, a puff of the suit's gas, and a soft tone that kicks upwards (D to A)."""
    seconds = 0.42
    puff = jet(seconds, rnd) * line(seconds, [(0, 0), (0.004, 1), (0.05, 0.75), (0.16, 0.2), (0.38, 0)])
    puff = sweep(puff, "low", glide(seconds, 7000, 1200, 0.6))
    start = (293.66, 329.63)[v]
    rise = osc(glide(0.3, start, start * 1.5, 0.35), 0.3, "tri") + 0.4 * osc(glide(0.3, start * 2.005, start * 3.01, 0.35), 0.3)
    rise = lowpass(rise, 2400) * line(0.3, [(0, 0), (0.008, 1), (0.08, 0.6), (0.29, 0)], 1.2) ** 1.5
    thump = osc(glide(0.12, 260, 110, 0.4), 0.12) * decay(0.12, 0.018)
    return blend((puff, -20), (rise, -28), (fade(thump, 0.001, 0.04), -35), (valve(rnd, 1500 + 200 * v), -28))


def LandSoft(v, rnd):
    """Small landing: both boots, one a moment after the other, the knees taking it (cloth), a little gear rattle."""
    second = (0.028, 0.040, 0.022)[v]
    grit_ = texture([SAND[v], STONE[v + 1]], 0.2, rnd, 0.045, 90) * pressure(0.2, 0.05, 0.4, 0.018, 0.022)
    cloth = highpass(strike(CLOTH[(v + 1) % 4], 0.24, rnd.uniform(-1, 1), out=0.7), 200)
    rattle = strike(RPG + ("beltHandle1.ogg", "metalClick.ogg", "beltHandle2.ogg")[v], 0.12, -9, out=0.7)
    drop = osc(glide(0.16, 190, 78, 0.4), 0.16) * decay(0.16, 0.022)
    return blend((boot(v, rnd, 0.75, 0.07, toe=-14), -23), (boot(v + 2, rnd, 0.7, 0.08, toe=-14), -25, second), (fade(drop, 0.001, 0.05), -34),
                 (grit_, -22), (cloth, -25, 0.03), (lowpass(rattle, 5000), -33, 0.06))


def LandHard(v, rnd):
    """Long fall: a heavy blow into the ground (recorded impact, driven low thud), the gear on the back clattering after
    it, dirt and a few stones (recorded falling rock) thrown up and falling back."""
    seconds = 0.72
    drop = drive(osc(glide(0.3, 230, 62, 0.35), 0.3) * decay(0.3, 0.038) + 0.3 * bandpass(noise(0.3, rnd), 190, q=1) * decay(0.3, 0.03), 2.4)
    blow = strike(("oga_impact/qubodupImpact/qubodupImpactStone.flac", "oga_impact/qubodupImpact/qubodupImpactMeat02.flac",
                   "rubberduck_100b/sfx100v2_hit_01.ogg")[v], 0.3, rnd.uniform(-3, -1), out=0.7)
    burst = texture([SAND[v], "tinyworlds_steps/gravel.ogg", STONE[v]], 0.4, rnd, 0.05, 90) * decay(0.4, 0.05)
    gear = strike(("rubberduck_break/bfh1_metal_hit_03.ogg", "rubberduck_100a/metal_06.ogg", "rubberduck_break/bfh1_metal_hit_02.ogg")[v], 0.3, -3, out=0.8)
    straps = strike(RPG + ("clothBelt2.ogg", "handleSmallLeather2.ogg", "clothBelt.ogg")[v], 0.3, -2, out=0.8)
    stones = blend((strike(ROCKS[v], 0.42, rnd.uniform(-3, 0), out=0.7), -22), (strike(ROCKS[v + 2], 0.4, rnd.uniform(-5, -3), out=0.7), -24, 0.07))
    fallback = line(0.52, [(0, 0), (0.05, 1), (0.2, 0.55), (0.5, 0)]) ** 1.3
    crumble = highpass(texture(["rubberduck_break/bfh1_falling_04.ogg", ROCKS[v]], 0.52, rnd, 0.05, 45, 3), 500) * fallback
    dry = blend((boot(v, rnd, 0.8, 0.05, toe=-10), -23), (boot(v + 3, rnd, 0.6, 0.06, toe=-12), -25, 0.018), (fade(drop, 0.001, 0.1), -29),
                (blow, -23), (burst, -21), (lowpass(gear, 4500), -26, 0.05), (straps, -28, 0.07), (stones, -24, 0.15), (crumble, -27, 0.13))
    return fade(fit(reverb(dry, rnd, 0.35, 0.12, 0.3), seconds), 0, 0.1)


def Dash(v, rnd):
    """Side dash (0.22 s in the game): the thrusters bark, air rushes past (a band that climbs and falls), cloth flutters."""
    seconds = 0.40
    top = (1500, 1750, 1300)[v]
    centre = line(seconds, [(0, 500), (0.09, top), (0.38, 420)])
    course = line(seconds, [(0, 0), (0.006, 0.5), (0.07, 1), (0.16, 0.55), (0.38, 0)]) ** 1.4
    rush = sweep(noise(seconds, rnd, "pink"), "band", centre, q=1.5) * course
    air = sweep(noise(seconds, rnd), "band", centre * 2.3, q=1.2) * course
    push = jet(seconds, rnd) * line(seconds, [(0, 0), (0.003, 1), (0.07, 0.7), (0.24, 0)]) ** 1.3
    flutter = highpass(strike(CLOTH[(v + 2) % 4], 0.24, 2, out=0.7), 250)
    return blend((rush, -21), (air, -27), (push, -23), (flutter, -30, 0.02), (valve(rnd, 1350 + 120 * v), -30))


# ------------------------------------------------------------------ suit thrusters: start, loop, stop, empty


def ThrustStart(v, rnd):
    """The valve snaps open, the gas bursts out brighter than it burns, and settles into the timbre of ThrustLoop."""
    seconds = 0.48
    gas = jet(seconds, rnd)
    bright = sweep(gas, "low", glide(seconds, 15000, 9500, 0.5)) * line(seconds, [(0, 0), (0.012, 1.0), (0.06, 1.25), (0.16, 0.85), (0.30, 0.8), (0.47, 0)])
    thump = osc(glide(0.16, 240, 95, 0.4), 0.16) * decay(0.16, 0.024)
    return blend((bright, -19), (fade(thump, 0.001, 0.05), -35), (valve(rnd), -25))


def ThrustLoop(v, rnd):
    """Steady burn, 3 s: the suit's jet alone, evened out so nothing in it repeats noticeably."""
    return loopable(even(jet(3.4, rnd), 0.5, 0.4), 0.4)


def ThrustStop(v, rnd):
    """The gas collapses (its band falls as the pressure goes), then the valve shuts with a soft click."""
    seconds = 0.5
    gas = sweep(jet(seconds, rnd), "low", glide(seconds, 9500, 350, 0.8)) * line(seconds, [(0, 0), (0.002, 1), (0.05, 0.75), (0.16, 0.25), (0.45, 0)]) ** 1.2
    return blend((gas, -21), (valve(rnd, 1150, closing=True), -32, 0.13), (valve(rnd, 900, closing=True), -39, 0.175))


def ThrustEmpty(v, rnd):
    """No fuel: three weak spurts, each shorter, thinner and further apart, then the valve clicks dry."""
    seconds = 0.46
    gas = jet(seconds, rnd)
    course = np.zeros(len(gas))
    t = times(seconds)
    for at, level, half in ((0.0, 1.0, 0.020), (0.085, 0.65, 0.014), (0.185, 0.35, 0.010)):
        u = t - at
        course += np.where(u > 0, np.clip(u / 0.004, 0, 1) * 0.5 ** (np.maximum(u, 0) / half), 0) * level
    gas = sweep(gas, "band", glide(seconds, 1900, 700), q=0.6) * course
    leak = bandpass(noise(0.26, rnd), 2400, q=1.2) * line(0.26, [(0, 0), (0.05, 0.7), (0.09, 1), (0.25, 0)]) ** 1.5
    return blend((gas, -21), (valve(rnd, 1300), -29), (valve(rnd, 1250), -29, 0.27), (valve(rnd, 1050, closing=True), -36, 0.315), (leak, -38, 0.2))


# ------------------------------------------------------------------ water


def SwimStroke(v, rnd):
    """Arm stroke: the hand goes in (small splash), pulls (a stream of water swelling, its band rising), the swirl behind
    it leaves bubbles."""
    seconds = (0.80, 0.72, 0.84, 0.76)[v]
    hand = strike((WATER + "splash_14.ogg", "rubberduck_100a/splash_02.ogg", WATER + "splash_12.ogg", WATER + "splash_02.ogg")[v], 0.3, rnd.uniform(-5, -2), out=0.8)
    hand = eq(hand, [(200, 0), (1500, 0), (4000, -5), (9000, -16)])
    course = line(seconds, [(0, 0.15), (0.12, 0.5), (0.27, 1), (0.42, 0.6), (seconds * 0.95, 0)]) ** 1.4
    pull = sweep(water(2 if v % 2 else 3, seconds, rnd), "band", line(seconds, [(0, 450), (0.3, 1500 + 150 * v), (seconds, 600)]), q=0.7) * course
    body = sweep(water(2, seconds, rnd), "band", glide(seconds, 280, 480), q=1.0) * course
    foam = bubbles(seconds, rnd, 16, 380, 1500, (0.2, 0.6, 1, 0.7, 0.2, 0))
    return fade(blend((hand, -23), (pull, -23), (body, -29), (foam, -31)), 0, 0.12)


def SwimTread(v, rnd):
    """Treading water: two gentle laps against the suit, a few low bubbles, no splash."""
    seconds = (1.05, 0.95, 1.10)[v]
    second = seconds * (0.50, 0.46, 0.54)[v]
    course = line(seconds, [(0, 0.15), (0.14, 1), (0.32, 0.25), (second, 0.2), (second + 0.13, 0.75), (seconds * 0.96, 0)]) ** 1.3
    lap = sweep(water((3, 1, 2)[v], seconds, rnd), "band", 500 + 700 * course, q=0.8) * course
    deep = sweep(water(2, seconds, rnd), "band", 260 + 160 * course, q=1.2) * course
    drops = bubbles(seconds, rnd, 12, 320, 1000, (0.4, 1, 0.5, 0.8, 0.4, 0, 0))
    return fade(blend((lap, -23), (deep, -28), (drops, -31)), 0, 0.12)


def WaterEnter(v, rnd):
    """Feet first: the slap of the surface, the splash thrown up, the hole closing above (a low gulp), bubbles rising."""
    seconds = 1.12
    slap = strike((WATER + "splash_08.ogg", WATER + "splash_07.ogg", "oga_splashes/ezwa-water_splash/water_splash-03.flac")[v], 0.55, rnd.uniform(-5, -3), out=0.8)
    crown = strike(("rubberduck_100a/splash_01.ogg", "rubberduck_100a/splash_02.ogg", WATER + "splash_13.ogg")[v], 0.6, rnd.uniform(-4, -2), out=0.8)
    plunge = drive(osc(glide(0.25, 260, 85, 0.4), 0.25) * decay(0.25, 0.03), 1.6)
    gulp = osc(line(0.24, [(0, 150), (0.24, (330, 290, 370)[v])]), 0.24) * line(0.24, [(0, 0), (0.05, 1), (0.23, 0)]) ** 1.5
    course = line(seconds, [(0, 0), (0.04, 1), (0.3, 0.6), (1.1, 0)]) ** 1.5
    wash = sweep(water(2, seconds, rnd), "band", glide(seconds, 1300, 450), q=0.6) * course
    rising = bubbles(seconds, rnd, 34, 260, 1300, (0, 0.6, 1, 0.8, 0.5, 0.25, 0.05))
    return fade(blend((slap, -21), (crown, -24, 0.03), (fade(plunge, 0.001, 0.08), -33), (gulp, -34, 0.13), (wash, -23), (rising, -29)), 0, 0.2)


def WaterLeave(v, rnd):
    """Out of the water: it streams off the suit, thins out, and single drops fall back into it."""
    seconds = 1.15
    course = line(seconds, [(0, 0.5), (0.05, 1), (0.25, 0.7), (0.6, 0.22), (1.1, 0)]) ** 1.5
    stream = sweep(water(2 - v, seconds, rnd), "band", glide(seconds, 1100, 2400), q=0.6) * course
    patter = texture([WATER + "loop_rain.ogg"], seconds, rnd, 0.06, 40, 3) * course ** 0.8
    patter = eq(patter, [(400, -10), (1500, 0), (4000, -2), (9000, -14)])
    swirl = strike((WATER + "splash_11.ogg", WATER + "splash_05.ogg")[v], 0.5, -4, out=0.8)
    drops = bubbles(seconds, rnd, 24, 650, 2300, (0.3, 0.8, 1, 0.9, 0.7, 0.4, 0.1), half=(0.007, 0.018))
    return fade(blend((stream, -23), (patter, -26), (swirl, -26), (drops, -28)), 0, 0.15)


# ------------------------------------------------------------------ gravity lift: start, loop, end


def LiftStart(v, rnd):
    """The field takes hold: a touch of glass, then the lift's chord swells up a fifth into its own pitch."""
    seconds = 0.85
    bend = line(seconds, [(0, -7), (0.45, 0)], 0.6)
    tone = lift(seconds, bend, 1.0) * line(seconds, [(0, 0), (0.02, 0.22), (0.42, 1), (0.60, 0.85), (0.83, 0)], 1.2) ** 1.7
    tone = sweep(tone, "low", line(seconds, [(0, 700), (0.45, 5000)]))
    air = sweep(noise(seconds, rnd, "pink"), "band", glide(seconds, 400, 2200), q=1.8) * line(seconds, [(0, 0), (0.01, 0.4), (0.38, 1), (0.8, 0)])
    return blend((tone, -21), (air, -31), (bell(0.5, rnd, 587.33, 0.09), -30))


def LiftLoop(v, rnd):
    """Riding: the chord D A D with every tone doubled a fraction of a hertz apart, glass shimmering above in slow waves,
    a breath of air. Four seconds, all tones and waves with whole periods."""
    seconds = 4.0
    air = loopable(bandpass(noise(seconds + 0.5, rnd, "pink"), 1300, q=1.2) * sway(seconds + 0.5, rnd, 3, 0.3), 0.5)
    return blend((lift(seconds), -20), (air, -36))


def LiftEnd(v, rnd):
    """The field lets go: the chord sinks a fifth and closes, both boots are set down softly."""
    seconds = 0.72
    tone = lift(seconds, line(seconds, [(0, 0), (0.6, -7)], 1.3), 0.8)
    tone = tone * line(seconds, [(0, 0), (0.012, 0.9), (0.1, 1), (0.45, 0.35), (0.68, 0)], 1.1) ** 1.3
    tone = sweep(tone, "low", glide(seconds, 5000, 500))
    air = sweep(noise(0.5, rnd, "pink"), "band", glide(0.5, 1800, 350), q=1.6) * line(0.5, [(0, 0), (0.01, 0.8), (0.48, 0)])
    return blend((tone, -21), (air, -31), (boot(1, rnd, 0.3, 0.06, toe=-12), -27, 0.36), (boot(4, rnd, 0.3, 0.06, toe=-14), -30, 0.395))


# ------------------------------------------------------------------ teleport


def TeleportOut(v, rnd):
    """Departure: detuned glass tones climb two octaves faster and faster while sparks gather; the charge snaps, the air
    falls into the gap (a short pop), a thin ring stays behind."""
    snap_at = 0.92
    t = times(snap_at)
    u = t / snap_at
    climb = 24 * u ** 1.9
    tone = np.zeros(len(t))
    for k, (hertz, level) in enumerate([(220, 1), (221.6, 0.8), (331, 0.7), (440, 0.55), (443, 0.45), (622, 0.35), (884, 0.25), (1187, 0.18)]):
        f = hertz * 2 ** (climb / 12) * (1 + 0.004 * np.sin(2 * np.pi * (5 + k) * t))
        tone += level * np.sin(2 * np.pi * np.cumsum(f) / SR + k)
    flicker = 1 - 0.45 * u * (0.5 + 0.5 * np.sin(2 * np.pi * np.cumsum(9 + 22 * u ** 2) / SR))
    course = (0.20 + 0.8 * u ** 1.4) * np.clip(t / 0.008, 0, 1) * np.clip((snap_at - t) / 0.006, 0, 1)
    sparks = spark(snap_at, rnd, 15 + 420 * u ** 2, 2100, 4700) * course
    rush = sweep(noise(snap_at, rnd, "pink"), "band", 350 * 11 ** u, q=1.6) * course ** 1.3
    crack = highpass(noise(0.05, rnd), 900) * decay(0.05, 0.0035)
    pop = osc(glide(0.16, 520, 95, 0.35), 0.16) * decay(0.16, 0.02)
    suck = lowpass(noise(0.2, rnd, "pink"), 1400) * decay(0.2, 0.022)
    dry = blend((tone * flicker * course, -19), (sparks, -26), (rush, -25), (crack, -26, snap_at), (fade(pop, 0.001, 0.05), -26, snap_at),
                (suck, -28, snap_at), (bell(0.4, rnd, 1174.7, 0.05), -36, snap_at + 0.01), (bell(0.5, rnd, 587.3, 0.1), -36))
    return fade(fit(reverb(lowpass(dry, 9000), rnd, 0.6, 0.18, 0.6), 1.45), 0, 0.3)


def TeleportIn(v, rnd):
    """Arrival: air and glass rush inwards (rising, 0.36 s), meet in a soft blow, and out of it rings a warm D major chime
    (D A D F#) while the last charge crackles away."""
    meet = 0.36
    u = times(meet) / meet
    course = (0.12 + 0.88 * u ** 1.8) * np.clip(times(meet) / 0.005, 0, 1) * np.clip((meet - times(meet)) / 0.008, 0, 1)
    rush = sweep(noise(meet, rnd, "pink"), "band", 300 * 12 ** u, q=1.4) * course
    glass = sum(a * np.sin(2 * np.pi * np.cumsum(f * 2 ** (u * 1.0 - 1)) / SR) for f, a in ((587, 1), (591, 0.8), (883, 0.6), (1481, 0.35))) * course
    blow = osc(glide(0.2, 240, 90, 0.4), 0.2) * decay(0.2, 0.03)
    chime = blend((bell(1.0, rnd, 293.66, 0.17, 0.4), -30), (bell(1.0, rnd, 440.0, 0.17, 0.5), -28, 0.018),
                  (bell(1.0, rnd, 587.33, 0.16, 0.7), -25, 0.036), (bell(1.0, rnd, 739.99, 0.14, 0.7), -27, 0.054))
    settle = spark(0.8, rnd, line(0.8, [(0, 260), (0.7, 6)], 0.5), 1900, 4300) * line(0.8, [(0, 1), (0.75, 0.15), (0.8, 0)])
    dry = blend((rush, -24), (glass, -28), (fade(blow, 0.002, 0.06), -28, meet - 0.004), (chime, -21, meet), (settle, -31, meet + 0.03))
    return fade(fit(reverb(lowpass(dry, 9000), rnd, 0.7, 0.18, 0.6), 1.5), 0, 0.35)


def PadShow(v, rnd):
    """A jump seen from outside, on the beats of TeleportPadRules (1.6 s): a flash, three rings rising at 0.05, 0.15 and
    0.24 s (D, A, D upwards), a column of light humming in the lift's timbre until the rings sink one after the other from
    0.96 s and the hum closes."""
    seconds = 1.62
    column = line(seconds, [(0, 0), (0.03, 0.05), (0.19, 1), (0.96, 0.9), (1.5, 0)], 1.1)
    hum = tremolo(lift(seconds, None, 0.9), 9.375, 0.22) * column
    air = sweep(noise(seconds, rnd, "pink"), "band", line(seconds, [(0, 500), (0.4, 1700), (1.0, 1500), (1.5, 400)]), q=1.4) * column
    layers = [(hum, -28), (air, -30), (spark(0.85, rnd, 70, 1900, 4100) * line(0.85, [(0, 0), (0.05, 1), (0.8, 0)]), -35)]
    whoom = sweep(noise(0.4, rnd, "pink"), "band", glide(0.4, 1700, 260), q=1.2) * decay(0.4, 0.045)
    layers.append((fade(whoom, 0.002, 0.1), -26))
    for k, hertz in enumerate((293.66, 440.0, 587.33)):
        at = 0.05 + 0.096 * k
        turn = sweep(noise(0.36, rnd), "band", glide(0.36, hertz * 1.5, hertz * 4.5), q=5) * line(0.36, [(0, 0), (0.02, 1), (0.34, 0)]) ** 1.5
        layers += [(bell(0.6, rnd, hertz, 0.10, 0.5), -22 + k * 0.5, at), (turn, -28, at)]
        down = 0.96 + 0.096 * k
        layers.append((bell(0.45, rnd, (587.33, 440.0, 293.66)[k], 0.07, 0.3), -29, down))
    return fade(fit(lowpass(blend(*layers), 9000), seconds), 0, 0.12)


# ------------------------------------------------------------------ shocks and small things


def Knockback(v, rnd):
    """Shoved by a blast: a dull blow against the padded suit, the pressure wave rushing past, cloth beating."""
    seconds = 0.46
    blow = lowpass(strike(("oga_impact/qubodupImpact/qubodupImpactMeat01.flac", "oga_impact/qubodupImpact/qubodupImpactMeat02.flac")[v], 0.25, -2, out=0.8), 2600)
    thud = drive(osc(glide(0.22, 210, 75, 0.4), 0.22) * decay(0.22, 0.03), 2)
    pad_ = strike(RPG + ("dropLeather.ogg", "bookPlace1.ogg")[v], 0.2, -2, out=0.8)
    course = line(seconds, [(0, 0), (0.004, 0.7), (0.05, 1), (0.2, 0.35), (0.43, 0)]) ** 1.4
    rush = sweep(noise(seconds, rnd, "pink"), "band", glide(seconds, (1900, 1600)[v], 300, 0.7), q=0.9) * course
    cloth = highpass(strike(CLOTH[v], 0.3, 0, out=0.8), 200)
    return blend((blow, -22), (fade(thud, 0.001, 0.08), -32), (pad_, -24), (rush, -20), (cloth, -26, 0.04))


def Freed(v, rnd):
    """Dug out: rubble shifts and slides away (recorded falling rock over gravel), dust runs after it, and a short warm
    swell (D and A, no alien glass) says that the player is free."""
    seconds = 1.1
    fall = mix((strike("rubberduck_break/bfh1_rock_breaking_01.ogg", 0.6, -4, out=0.7), 0), (strike(ROCKS[3], 0.5, -3, out=0.7), -3, 0.13),
               (strike(ROCKS[0], 0.4, -2, out=0.7), -4, 0.30), (strike(ROCKS[2], 0.35, 0, out=0.7), -8, 0.47))
    course = line(seconds, [(0, 0), (0.01, 0.9), (0.2, 1), (0.5, 0.35), (1.0, 0)]) ** 1.3
    slide = sweep(texture(["tinyworlds_steps/gravel.ogg", SAND[0], SAND[2]], seconds, rnd, 0.06, 80, 3), "band", glide(seconds, 900, 2400), q=0.5) * course
    heavy = sweep(noise(seconds, rnd, "brown"), "band", glide(seconds, 260, 150), q=1) * course * sway(seconds, rnd, 18, 0.7)
    swell = sum(a * osc(f * (1 + 0.0015 * s), 0.8, "tri", 0.2 * k) for k, (f, a, s) in enumerate(
        ((293.66, 1, -1), (293.66, 0.9, 1), (440, 0.8, -1), (440, 0.7, 1), (587.33, 0.4, 0))))
    swell = lowpass(swell, 1900) * line(0.8, [(0, 0), (0.24, 1), (0.4, 0.75), (0.78, 0)]) ** 1.6
    return fade(blend((fall, -22), (slide, -25), (heavy, -30), (swell, -27, 0.28)), 0, 0.12)


def MushroomPop(v, rnd):
    """Rubbery cap: it bursts (a plop shooting upwards), the skin wobbles, a puff of spores, confetti fluttering down."""
    seconds = 0.5
    base = (300, 345, 265)[v]
    plop = osc(glide(0.10, base, base * 3.1, 0.55), 0.10) * line(0.10, [(0, 0), (0.002, 1), (0.03, 0.8), (0.095, 0)]) ** 1.3
    real = strike("rubberduck_100a/plop_0%d.ogg" % (1 + v % 2), 0.09, (-2, -3, 1)[v], out=0.6)
    t = times(0.34)
    skin = np.sin(2 * np.pi * np.cumsum(base * 0.85 * (1 + 0.28 * np.exp(-t * 9) * np.sin(2 * np.pi * (17 + 2 * v) * t))) / SR)
    skin = lowpass(drive(skin, 2.5, 0.3), 1800) * line(0.34, [(0, 0), (0.006, 1), (0.33, 0)]) ** 2.2
    puff = sweep(noise(0.3, rnd, "pink"), "band", glide(0.3, 2600, 700), q=0.8) * line(0.3, [(0, 0), (0.004, 1), (0.05, 0.6), (0.29, 0)]) ** 1.5
    paper = texture(["rubberduck_100a/paper_03.ogg", "rubberduck_100a/paper_01.ogg"], 0.42, rnd, 0.022, 40, 4) * line(0.42, [(0, 0), (0.08, 1), (0.41, 0)]) ** 1.5
    return fade(blend((plop, -22), (real, -25), (skin, -27, 0.02), (puff, -25), (lowpass(paper, 8000), -33, 0.05)), 0, 0.08)
