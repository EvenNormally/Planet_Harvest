"""Planet Harvest · sound recipes: parts of the body sounds. Gas (suit thrusters), water, the lift's tone, alien glass."""
from rezepte.h_schritte import *

WATER = "rubberduck_water/"


def sway(seconds, rnd, per_second, depth):
    """A slowly wandering factor around 1 (turbulence)."""
    n = max(int(seconds * per_second) + 2, 3)
    return 1 + depth * np.interp(times(seconds), np.linspace(0, seconds, n), np.clip(rnd.standard_normal(n), -1.8, 1.8) / 1.8)


# ------------------------------------------------------------------ gas

def jet(seconds, rnd):
    """Gas from the suit's nozzles: hiss (soft hump around 2.5 kHz), the roar of its turbulence (140 to 600 Hz), a trace
    of recorded compressed air, and two faint nozzle whistles. The one timbre of all thruster sounds."""
    n = n_of(seconds)
    hiss = shaped_noise(seconds, rnd, [(150, -34), (500, -14), (1300, -4), (2600, 0), (4500, -4), (8000, -12), (15000, -26)])
    hiss = hiss * sway(seconds, rnd, 45, 0.22)
    roar = shaped_noise(seconds, rnd, [(60, -22), (140, -4), (260, 0), (480, -3), (900, -14), (2000, -34)])
    roar = drive(roar * sway(seconds, rnd, 28, 0.45), 2.2)
    air = grains(cut(source("rubberduck_100b/sfx100v2_air_01.ogg"), 0.15, 1.5), seconds + 0.3, rnd, 0.16, 30, 1)
    air = eq(cut(air, 0.2)[:n], [(200, -10), (1500, 0), (5000, -4), (10000, -16)])
    whistle = bandpass(noise(seconds, rnd), 590, q=14) + 0.6 * bandpass(noise(seconds, rnd), 885, q=16)
    return blend((hiss, -21), (roar, -26), (fit(air, seconds), -26), (whistle, -32))


def valve(rnd, hertz=1500, closing=False):
    """The solenoid of the gas valve: a small metal click with a body, softer when it closes."""
    tick = plate(0.05, rnd, [(hertz, 0.004, 1.0), (hertz * 1.72, 0.003, 0.7), (hertz * 0.46, 0.0045, 0.8)], 1.0, 1.0)
    seat = osc(glide(0.05, 330 if closing else 420, 170, 0.4), 0.05) * decay(0.05, 0.007)
    return lowpass(blend((tick, -24), (fade(seat, 0.0008, 0.02), -28)), 4200 if closing else 7000)


# ------------------------------------------------------------------ water

def bubbles(seconds, rnd, count, low, high, course=None, half=(0.008, 0.022)):
    """`count` bubbles between low and high hertz; big ones ring longer. course = (time share → density) as two or more
    weights over the length."""
    out = np.zeros(n_of(seconds))
    weights = np.interp(np.linspace(0, 1, 200), np.linspace(0, 1, len(course)), course) if course else np.ones(200)
    for _ in range(count):
        share = rnd.random()
        hertz = low * (high / low) ** share
        one = bubble(rnd, hertz, half[1] + (half[0] - half[1]) * share, rnd.uniform(0.15, 0.6)) * rnd.uniform(0.25, 1) * (1 - 0.5 * share)
        at = int(rnd.choice(200, p=weights / weights.sum()) / 200 * len(out))
        end = min(at + len(one), len(out))
        out[at:end] += one[:end - at]
    return out


def water(k, seconds, rnd, grain=0.12, density=34, spread=2.0):
    """Moving water without a rhythm of its own, from a recorded loop (1 trickling, 2 full stream, 3 fine)."""
    return texture([WATER + "loop_water_0%d.ogg" % k], seconds, rnd, grain, density, spread)


# ------------------------------------------------------------------ alien glass and the gravity lift

# The lift's chord: D A D with a high E and F#; every tone twice, a quarter or half hertz apart (slow beating). In a loop
# of four seconds every one of these frequencies has whole periods.
LIFT = [(146.75, 0.55), (147.0, 0.25), (220.0, 0.7), (220.5, 0.32), (293.5, 0.8), (294.0, 0.4), (440.0, 0.6), (440.75, 0.33),
        (587.25, 0.5), (588.0, 0.3), (739.75, 0.3), (740.5, 0.2)]
SHIMMER = [(1174.5, 0.5), (1318.5, 0.42), (1479.75, 0.38), (1760.0, 0.32), (2217.25, 0.18), (2637.0, 0.14)]


def lift(seconds, bend=None, bright=1.0):
    """The gravity lift's tone, loopable at four seconds. bend = pitch in semitones over the length (array or None)."""
    t = times(seconds)
    ratio = np.ones(len(t)) if bend is None else 2 ** (np.asarray(bend) / 12)
    run = np.concatenate([[0.0], np.cumsum(ratio[:-1])]) / SR
    warm, glass = np.zeros(len(t)), np.zeros(len(t))
    for k, (hertz, level) in enumerate(LIFT):
        warm += level * (np.sin(2 * np.pi * hertz * run + 1.7 * k) + 0.18 * np.sin(4 * np.pi * hertz * run + k))
    for k, (hertz, level) in enumerate(SHIMMER):
        swell = 0.5 + 0.5 * np.sin(2 * np.pi * (0.25 * (1 + k % 3)) * t + 2.4 * k)
        wobble = 0.35 * np.sin(2 * np.pi * (5.0 + 0.25 * k) * t + k)
        glass += level * swell ** 1.5 * np.sin(2 * np.pi * hertz * run + wobble + 0.9 * k)
    return warm / 3.0 + bright * glass / 2.2


def bell(seconds, rnd, hertz, half=0.18, bright=0.6):
    """Alien glass bell: slightly stretched partials in detuned pairs, softly struck."""
    t = times(seconds)
    out = np.zeros(len(t))
    for k, (ratio, level, life) in enumerate([(1.0, 1.0, 1.0), (2.01, 0.45, 0.7), (2.76, 0.3 * bright, 0.5), (4.07, 0.22 * bright, 0.35), (5.43, 0.12 * bright, 0.22)]):
        for side in (-1, 1):
            f = hertz * ratio * 2 ** (side * 5 / 1200)
            if f < 12000:
                out += level * np.sin(2 * np.pi * f * t + rnd.uniform(0, 6.28)) * 0.5 ** (t / (half * life))
    return fade(out, 0.004, min(0.05, seconds / 4))


def spark(seconds, rnd, rate, low=1800, high=5200):
    """Settling charge: tiny glassy ticks, rate per second (number or course)."""
    dust = clicks(seconds, rnd, rate, 1.4)
    return bandpass(dust, low, q=6) + 0.8 * bandpass(np.roll(dust, 61), high, q=5) + 0.5 * bandpass(dust, (low * high) ** 0.5, q=9)
