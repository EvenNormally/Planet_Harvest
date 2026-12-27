"""Planet Harvest · sound recipes: emotes and what the crew does to each other. Gloves and suit cloth are recordings (CC0),
the voice is the whistle of the two station robots (r_station._whistle): no human voice, no breath."""
from rezepte.h_koerper import *
from rezepte.h_ereignis import note, smooth, glass as chime
from rezepte.h_aktion import around
from rezepte.r_station import _whistle

CLOTH = [RPG + "cloth%d.ogg" % k for k in (2, 4, 1, 3)]
LEATHER = [RPG + "handleSmallLeather2.ogg", RPG + "handleSmallLeather.ogg"]


def _speaker(x):
    """The helmet's small speaker: every whistle of the crew comes out of it."""
    return lowpass(bell_eq(highpass(x, 380)), 5200, order=4)


def bell_eq(x):
    return eq(x, [(200, -4), (900, 3), (1500, 0), (2300, 3), (4000, 0), (8000, -6)])


def _clap(rnd, tone, hard=0.5):
    """Two padded gloves meet: the air pressed out between the palms (a short hump of noise around `tone`), the dull body of
    the padding, a flick of cloth. hard 0 … 1 brightens it."""
    seconds = 0.2
    t = times(seconds)
    air = noise(seconds, rnd) * np.minimum(t / 0.0012, 1)
    palm = bandpass(air * decay(seconds, 0.010), tone, q=1.3) + 0.55 * bandpass(air * decay(seconds, 0.006), tone * 2.3, q=1.1)
    pad_ = osc(glide(seconds, 330, 165, 0.35), seconds) * decay(seconds, 0.014) * np.minimum(t / 0.0015, 1)
    skin = highpass(air * decay(seconds, 0.0035), 2200)
    cloth = highpass(strike(CLOTH[rnd.integers(4)], 0.12, rnd.uniform(1, 4), out=0.7), 300)
    x = blend((palm, -18), (fade(pad_, 0, 0.05), -30), (skin, -32 + 8 * hard), (cloth, -31))
    return fade(lowpass(x, 3800 + 3200 * hard), 0, 0.08)


def EmoteClap(v, rnd):
    """Applause of one small figure: a steady four, a quick three with a last one, an unhurried three."""
    beats = [(0.0, 0.25, 0.50, 0.77), (0.0, 0.19, 0.38, 0.70), (0.0, 0.31, 0.62)][v]
    tone = (880, 960, 810)[v]
    x = silence(0.01)
    for k, at in enumerate(beats):
        level = (0, -1.5, -0.5, 0.5)[k] + rnd.uniform(-0.8, 0.8)
        x = mix(x, (_clap(rnd, tone * rnd.uniform(0.94, 1.07), rnd.uniform(0.3, 0.6)), level, at + (rnd.uniform(-0.008, 0.008) if k else 0)))
    return fade(reverb(x, rnd, 0.28, 0.10, bright=0.35, size=0.5), 0, 0.06)


def EmoteHighFive(v, rnd):
    """One full smack with weight behind it; the spark that jumps between the gloves rings as a small glass chord."""
    smack = _clap(rnd, (760, 840)[v], 0.95)
    second = _clap(rnd, (1080, 1180)[v], 0.6)
    weight = osc(glide(0.16, 230, 98, 0.35), 0.16) * decay(0.16, 0.022) * np.minimum(times(0.16) / 0.001, 1)
    ping = silence(0.6)
    for k, name in enumerate([("D6", "A6", "F#7"), ("E6", "B6", "E7")][v]):
        ping = mix(ping, (chime(note(name), 0.55, rnd, half=0.075 - 0.012 * k, bright=0.7, soft=0.002), -3.0 * k, 0.026 * k))
    dust = spark(0.35, rnd, glide(0.35, 170, 12), 2600, 6200) * decay(0.35, 0.06)
    x = blend((smack, -14), (second, -21, 0.005), (fade(weight, 0, 0.05), -29), (ping, -18, 0.018), (dust, -29, 0.012))
    return fade(fit(reverb(x, rnd, 0.35, 0.12, bright=0.5, size=0.6), 0.75), 0, 0.2)


def EmotePoint(v, rnd):
    """"There!": a short low syllable, a longer one above it."""
    first, second = [("A5", "E6"), ("F#5", "D6")][v]
    x = mix((_whistle([(0, first), (0.075, first)], rnd, 0, 15, 0.45), -2),
            (_whistle([(0, second), (0.05, second), (0.15 + 0.02 * v, second)], rnd, 0.12, 24, 0.40), 0, 0.095 + 0.01 * v))
    return fade(fit(reverb(_speaker(x), rnd, 0.22, 0.09, bright=0.4, size=0.4), 0.38), 0, 0.09)


def EmoteShrug(v, rnd):
    """"Hm?": the whistle sags, hangs for a moment, and its end tips up again like a question."""
    line_ = [[(0, "B5"), (0.05, "B5"), (0.20, "E5"), (0.28, "E5"), (0.38, "G5")],
             [(0, "A5"), (0.04, "A5"), (0.17, "D5"), (0.27, "D5"), (0.35, "E5")]][v]
    x = _whistle(line_, rnd, 0.10, 11, 0.5) * line(line_[-1][0], [(0, 0.85), (0.05, 1), (0.22, 0.6), (line_[-1][0], 0.75)])
    return fade(fit(reverb(_speaker(x), rnd, 0.22, 0.09, bright=0.4, size=0.4), 0.50), 0, 0.10)


def EmoteDance(v, rnd):
    """Two bars at 112 beats a minute, played around the seam: whatever rings past the end comes in again at the start.
    Bass pulse in D minor pentatonic with an off-beat hop, clicks for hats, a snap on two and four, a whistled hook."""
    beat = 23625                                                 # samples: 44100 * 60 / 112
    n = 8 * beat
    out = np.zeros(n)

    def put(x, level, at):
        index = (int(round(at * beat)) + np.arange(len(x))) % n
        np.add.at(out, index, x * db(level))

    def bass(name, seconds):
        f = note(name)
        t = times(seconds)
        x = partials(f, seconds, [1.0, 0.7, 0.42, 0.24, 0.12, 0.06]) * (0.35 + 0.65 * decay(seconds, 0.07))
        return x * smooth(t / 0.006) * smooth((seconds - t) / 0.05) * 0.5

    def hat(hertz, half):
        x = bandpass(noise(0.07, rnd) * decay(0.07, half), hertz, q=1.6) * np.minimum(times(0.07) / 0.0006, 1)
        return normalize(x * line(0.07, [(0, 1), (0.05, 1), (0.07, 0)]), 0)

    kick = 1.5 * osc(glide(0.18, 420, 105, 0.3), 0.18) * decay(0.18, 0.035) * smooth(times(0.18) / 0.002) * smooth((0.18 - times(0.18)) / 0.05)
    for at in (0, 2, 3.5, 4, 6):
        put(kick, 0 if at != 3.5 else -5, at)
    for at, name, long in ((0, "D3", 0.34), (1.0, "D3", 0.16), (1.5, "F3", 0.20), (2.5, "G3", 0.22), (3.0, "F3", 0.16), (3.5, "D3", 0.18),
                           (4, "D3", 0.34), (5.0, "D3", 0.16), (5.5, "F3", 0.20), (6.5, "A3", 0.20), (7.0, "G3", 0.16), (7.5, "C3", 0.20)):
        put(bass(name, long), -5, at)
    for k in range(16):
        put(hat(4200 if k % 2 else 3300, 0.010 if k % 2 else 0.005), -2 if k % 2 else -6, k / 2)
    for at in (1, 3, 5, 7, 7.75):
        snap_ = _clap(rnd, 1500, 0.7)
        put(snap_ / np.abs(snap_).max(), -2 if at != 7.75 else -8, at)
    for at, points, level in ((0.0, [(0, "D5"), (0.13, "D5")], -10), (0.75, [(0, "F5"), (0.11, "F5")], -12), (1.5, [(0, "A5"), (0.16, "A5")], -10),
                              (2.5, [(0, "G5"), (0.10, "G5"), (0.20, "F5")], -11),
                              (4.0, [(0, "D5"), (0.13, "D5")], -10), (4.75, [(0, "F5"), (0.11, "F5")], -12), (5.5, [(0, "A5"), (0.05, "A5"), (0.18, "C6")], -10),
                              (6.5, [(0, "A5"), (0.14, "A5")], -11), (7.0, [(0, "G5"), (0.12, "G5")], -12)):
        put(_whistle(points, rnd, 0, 15, 0.35), level, at)
    radio = around(out, lambda x: lowpass(highpass(x, 130), 5400))
    radio = drive(radio / np.abs(radio).max(), 1.6)
    return around(radio, lambda x: eq(x, [(100, -8), (180, 0), (700, 1), (1600, 3), (3000, 2), (6000, -3), (12000, -18)]))


def EmoteSit(v, rnd):
    """The suit folds (cloth, a strap), weight comes to rest on the seat, and a small falling whistle: ah, that is better."""
    down = 0.24 + 0.05 * v
    fold = highpass(strike(CLOTH[v], 0.34, rnd.uniform(-1, 1), out=0.5), 160)
    strap = strike(LEATHER[v], 0.2, rnd.uniform(-2, 1), out=0.7)
    rub = sweep(noise(0.36, rnd, "pink"), "band", glide(0.36, 1500, 600), q=0.9) * line(0.36, [(0, 0.15), (0.05, 0.8), (0.2, 1), (0.36, 0)], 1.2)
    rest = lowpass(strike(RPG + "dropLeather.ogg", 0.22, -2 + v, out=0.7), 1400)
    seat = osc(glide(0.16, 190, 92, 0.35), 0.16) * decay(0.16, 0.022) * smooth(times(0.16) / 0.003)
    settle = highpass(strike(CLOTH[v + 2], 0.2, 2, out=0.7), 300)
    sigh_line = [[(0, "D6"), (0.05, "E6"), (0.16, "B5"), (0.36, "A5")], [(0, "B5"), (0.06, "D6"), (0.18, "A5"), (0.38, "F#5")]][v]
    long = sigh_line[-1][0]
    sigh = _speaker(_whistle(sigh_line, rnd, 0.08, 9, 0.25)) * line(long, [(0, 0.5), (0.06, 1), (long, 0.15)])
    x = blend((fold, -21), (strap, -27, 0.03), (rub, -27), (rest, -25, down), (fade(seat, 0, 0.05), -31, down), (settle, -29, down + 0.06),
              (sigh, -23, down + 0.17))
    return fade(fit(reverb(highpass(x, 85), rnd, 0.25, 0.08, bright=0.35, size=0.5), 1.0), 0, 0.12)


def CrewNudge(v, rnd):
    """A padded elbow: dull bump, a rustle, and a rubber squeak that wobbles itself out, boing."""
    seconds = 0.42
    t = times(seconds)
    bump = osc(glide(0.14, 260, 118, 0.35), 0.14) * decay(0.14, 0.020) * np.minimum(times(0.14) / 0.0015, 1)
    pad_ = lowpass(noise(0.08, rnd, "pink") * decay(0.08, 0.010), 900)
    rustle = highpass(strike(CLOTH[1 + v], 0.16, 1, out=0.7), 250)
    base = (415, 350)[v]
    f = base * 2 ** ((5.0 * smooth(t / 0.10) + 5.5 * np.exp(-t / 0.12) * np.sin(2 * np.pi * (15.5 - 1.5 * v) * t)) / 12)
    phase = 2 * np.pi * np.cumsum(f) / SR
    boing = (np.sin(phase + 0.9 * np.exp(-t / 0.08) * np.sin(2 * phase)) + 0.25 * np.sin(3 * phase)) * smooth(t / 0.010) * decay(seconds, 0.080)
    x = blend((fade(bump, 0, 0.05), -26), (pad_, -26), (rustle, -28), (fade(boing, 0, 0.1), -19, 0.018))
    return fade(fit(lowpass(x, 5500), 0.44), 0, 0.08)
