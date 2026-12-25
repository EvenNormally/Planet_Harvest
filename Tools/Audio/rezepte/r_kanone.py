"""Planet Harvest · sound recipes: the orbital cannon (Audio/CannonVoice plays the firing sequence).

Bang, Rumble, Boom and Thunder sound together on big shots, so each keeps to its own place:
  Bang     the crack, the punch at 80 … 300 Hz, the echoes of both (0 … 3 s)
  Boom     the sub under 80 Hz with its overtones at 100 … 250 Hz, nothing above
  Rumble   the rolling 100 … 900 Hz of the climbing shell; comes up behind the crack
  Thunder  separate breaking rolls from 0.5 s on, 60 … 1500 Hz, long after the Bang is over
Everything here is steel the size of a tower, heard outdoors: long resonances, and echoes that are smeared and dull.
"""
from au_core import *
from rezepte.h_kanone import *

SCIFI, BANG, BREAK, WATER = "kenney_scifi/Audio/", "rubberduck_bang/", "rubberduck_break/bfh1_", "rubberduck_water/"
KNOCK, WAVES = "oga_metal_impact/", "oga_water_waves/"
# D major, A4 = 440 Hz
D2, A2, D3, FIS3, A3, D4, FIS4, A4, D5, FIS5, A5, D6 = (73.42, 110.0, 146.83, 185.0, 220.0, 293.66, 369.99, 440.0, 587.33,
                                                       739.99, 880.0, 1174.66)


# ------------------------------------------------------------------ firing sequence


def CannonHorn(v, rnd):
    """Two big air horns a third apart (D3, F#3). Each: a pressed reed (saw through a saturating throat), the formants
    of the bell, a scoop into the note and overtones that open with the pressure; air rushing through; the answer of the
    hills in the tail."""
    blow = 0.56
    seconds = 0.62
    press = line(seconds, [(0, 0), (0.022, 0.75), (0.07, 1), (blow - 0.05, 0.94), (blow, 0.0)], 0.8)
    voices = []
    for hertz, level in ((D3, 0.0), (FIS3, -1.5)):
        scoop = 1 - 0.055 * decay(seconds, 0.014) - 0.02 * (1 - np.clip(press * 1.6, 0, 1))
        reed = sum(osc(hertz * d * scoop, seconds, "saw", rnd.random()) for d in (0.9975, 1.0, 1.0032)) / 3
        reed = drive(reed + 0.25 * osc(hertz * scoop, seconds), 2.6, 0.25)
        throat = highpass(bell(bell(bell(reed, 560, 9, 1.2), 1150, 10, 1.4), 2100, 7, 1.6), 190)
        voices.append((sweep(throat, "low", 600 + 3000 * press, 0.8) * press, level))
    air = flow(seconds, rnd, [(200, -30), (700, -8), (1800, 0), (4500, -8), (11000, -28)]) * press ** 0.7
    horn = drive(top(highpass(mix((top(mix(*voices)), 0), (top(air), -24)), 110)), 1.8)
    out = terrain(top(horn), rnd, [(0.045, -13, 0.012, 2600), (0.13, -16, 0.03, 1500), (0.24, -21, 0.04, 950)])
    return fade(fit(out, 0.94), 0, 0.3)


def CannonBolt(v, rnd):
    """The breech block, tons of steel: it strikes the frame (blow, dull mass, plate modes), a tenth later the lock falls in
    behind it (smaller, brighter), and the hollow breech rings after both. Recorded metal hits, pitched down, give the
    contact its grain."""
    block = struck(0.7, rnd, steel(rnd, 124, 28, 0.085, 0.2), 0.0009)
    lock = struck(0.5, rnd, steel(rnd, 215, 26, 0.05, 0.1), 0.0004)
    mass = thud(0.45, 190, 74, 0.028, 0.045, 2.6)
    grain = top(pitch(trim(source(BREAK + "metal_hit_04.ogg"), -30), -5))
    grain2 = top(pitch(trim(source(BREAK + "metal_hit_02.ogg"), -30), -3))
    out = mix((mass, -5), (block, 0), (grain, -2), (lock, -4, 0.118), (grain2, -5, 0.112), (thud(0.3, 230, 100, 0.02, 0.03), -10, 0.115))
    out = eq(out, [(50, -9), (110, -3), (250, 0), (700, 3), (2200, 4), (6000, 1), (14000, -8)])
    out = reverb(drive(top(out), 3.6), rnd, 0.55, 0.22, 0.35, 0.006, 0.5, 1.6)
    return fade(fit(out, 0.72), 0, 0.3)


def CannonHum(v, rnd):
    """The charge, exactly 7 s, tighter all the way: a contactor falls in, then a coil hum that climbs from 36 to 230 Hz and
    beats 3 → 19 times a second, its overtones opening; the field singing two octaves and a fifth above it; discharges
    creeping along the barrel, ever denser; air drawn into the breech; the deck trembling in the last seconds. In the last
    tenth of a second everything is sucked away: the shot falls into that gap."""
    seconds = 7.0
    t = times(seconds)
    u = t / seconds
    base = 36 * (230 / 36) ** u
    beat = np.cumsum(3 + 16 * u ** 2) / SR
    pulse = 0.5 + 0.5 * np.cos(2 * np.pi * beat)
    depth = 0.30 + 0.35 * u
    open_ = 0.34 + 0.66 * u ** 1.3
    coil = np.zeros(len(t))
    phase = 2 * np.pi * np.cumsum(base) / SR
    for k in range(1, 17):
        level = k ** -0.75 * np.clip(open_ * 17 / k, 0, 1) ** 1.5
        coil += level * np.sin(k * phase + 0.5 * np.sin(phase * 0.5 + k)) * (1 if k % 2 else 0.8)
    coil = drive(coil * 0.42, 1.8) * (1 - depth * (1 - pulse))
    second = drive(np.sin(phase * 1.5 * 1.004) + 0.5 * np.sin(phase * 3.0 * 0.997), 1.5) * (1 - depth * pulse) * (0.3 + 0.7 * u)
    sing = fm(base * 6 * 1.003, 1.0, 0.4 + 0.8 * u, seconds) + 0.6 * np.sin(phase * 8 * 0.9985) + 0.35 * np.sin(phase * 9.02)
    sing *= u ** 1.6 * (1 - 0.5 * depth * (1 - pulse))
    snaps = clicks(seconds, rnd, 8 + 520 * u ** 2.4, 1.6)
    arcs = sweep(snaps, "band", glide(seconds, 900, 3400), 1.3) + 0.5 * bandpass(snaps, 1500, 5)
    arcs *= 0.35 + 0.65 * pulse
    air = sweep(noise(seconds, rnd, "pink"), "band", glide(seconds, 180, 2100, 1.2), 1.1) * u ** 1.8 * (0.75 + 0.25 * pulse)
    tremble = flow(seconds, rnd, [(25, -20), (50, 0), (110, -1), (240, -9), (600, -24)]) * buffet(seconds, rnd, 12, 0.35) * u ** 3
    relay = struck(0.6, rnd, steel(rnd, 170, 18, 0.05, 0.3), 0.0008)
    swell = 0.36 + 0.64 * u ** 1.3
    swell *= np.clip(t / 0.18, 0, 1) ** 0.7
    out = mix((top(coil) * swell, 0), (top(second) * swell, -5), (top(sing) * swell, -4), (top(arcs), -2), (top(air), -2),
              (top(tremble), -7))
    out = eq(out, [(30, -4), (70, 0), (300, 2), (900, 5), (3000, 5), (8000, -2)])
    out = drive(top(compress(top(out), -14, 1.6, 0.02, 0.2)), 2.2)
    out = top(out) * np.interp(t, [0, 6.90, 6.936, 7.0], [1, 1, 0.02, 0.011])
    out[:len(relay)] += relay * db(-15)
    return out


def CannonBang(v, rnd):
    """The shot. The shock of the shell (N-wave, its mirror off the deck), the blow of the muzzle blast (a falling punch and
    dense noise at 80 … 300 Hz), recorded cannon and blasts pitched down for grit, the barrel ringing like the steel tube it
    is, burning gas that dulls as it spreads; then the hills: six answers over three seconds, each longer and duller."""
    seconds = 2.6
    shock = mix((n_wave(3.4), 0), (-n_wave(4.2), -5, 0.011), (n_wave(3.0), -9, 0.027))
    split = highpass(noise(0.12, rnd), 1200) * decay(0.12, 0.007)
    crack = mix((top(shock), 0), (top(split), -5), (top(lowpass(split, 3500)), -8, 0.012))
    punch = thud(1.4, 270, 62, 0.055, 0.13, 3.2)
    blast = flow(seconds, rnd, [(30, -22), (75, -5), (130, 0), (300, -1), (700, -6), (2000, -13), (6000, -24), (15000, -38)])
    blast = sweep(blast, "low", 300 + 9000 * decay(seconds, 0.09)) * line(seconds, [(0, 0), (0.004, 1), (seconds, 1)])
    blast *= 0.75 * decay(seconds, 0.12) + 0.25 * decay(seconds, 0.42)
    gun = pitch(trim(source(BANG + "cannon_02.ogg"), -35, 0.0005), -5)
    grit = lowpass(pitch(trim(source(BANG + "bang_09.ogg"), -35, 0.0005), -3), 5000)
    crunch = pitch(trim(source(SCIFI + "explosionCrunch_002.ogg"), -40, 0.0005), -4)
    crunch = highpass(crunch, 110) * decay(len(crunch) / SR, 0.16)
    tube = struck(2.2, rnd, steel(rnd, 94, 22, 0.30, 0.3, 0.7, 1.15), 0.0015)
    shot = mix((crack, 1), (punch, -4), (top(blast), -1), (top(gun), -2), (top(grit), -4), (top(crunch), -5), (tube, -15))
    shot = eq(shot, [(30, -10), (60, -5), (110, 0), (250, 2), (700, 6), (2000, 8), (5000, 5), (12000, -3)])
    shot = mix((drive(top(shot), 4.0), 0), (top(split), -13), (top(shock), -10))
    out = terrain(shot, rnd, [(0.17, -13, 0.03, 2400), (0.34, -9, 0.05, 1700), (0.71, -11, 0.08, 1150), (1.24, -14, 0.13, 800),
                              (1.95, -17, 0.20, 560), (2.9, -21, 0.28, 420)])
    out = fit(out, 6.2) * line(6.2, [(0, 1), (3.6, 1), (6.2, 0)], 1.3)
    return limit(top(out, 4.5), -1.0, 0.0015, 0.09)


def CannonRumble(v, rnd):
    """The shell climbing away. A broad burning roar (100 … 900 Hz) that swells unevenly, dulls and sinks as the way grows;
    the crackle of its shock waves, dense at first and thinning out; the tearing of the air behind it, falling in pitch;
    stones rolling in the hills (recorded cave-in, far down). It comes up in 80 ms, behind the crack of the Bang."""
    seconds = 9.0
    u = times(seconds) / seconds
    roar = flow(seconds, rnd, [(28, -22), (60, -8), (110, -1), (220, 0), (450, -3), (900, -8), (2200, -17), (7000, -36)])
    roar = sweep(roar, "low", glide(seconds, 2600, 260, 0.75), 0.8)
    roar *= buffet(seconds, rnd, 11, 0.28) * buffet(seconds, rnd, 1.6, 0.30)
    snaps = np.abs(clicks(seconds, rnd, glide(seconds, 420, 12, 0.8), 1.4))
    crackle = highpass(convolve(snaps, n_wave(1.8))[:n_of(seconds)], 260)
    crackle = sweep(crackle, "low", glide(seconds, 4200, 500, 0.7)) * decay(seconds, 1.7) * buffet(seconds, rnd, 6, 0.4)
    tear = sweep(noise(seconds, rnd, "pink"), "band", glide(seconds, 1500, 240, 0.45), 1.6) * decay(seconds, 1.15)
    stones = grains(pitch(source("oga_cave_in/cave_in_-_starninjas.ogg"), -9), seconds, rnd, 0.35, 14, 2, 0.6)
    stones = eq(stones, [(60, -6), (160, 0), (500, -3), (1400, -16), (5000, -40)]) * line(seconds, [(0, 0.2), (1.2, 1), (4.5, 0.8), (9, 0.2)])
    out = mix((top(roar), 0), (top(crackle), -7), (top(tear), -9), (top(stones), -9))
    out *= line(seconds, [(0, 0.02), (0.08, 1)], 0.7) * (1 / (1 + (u * seconds / 2.6) ** 1.6)) * np.clip((1 - u) * 3.2, 0, 1)
    out = drive(top(compress(top(out), -10, 1.6, 0.01, 0.15)), 1.7)
    return terrain(out, rnd, [(0.42, -13, 0.12, 700)])[:n_of(9.4)] * line(9.4, [(0, 1), (8.6, 1), (9.4, 0)])


def CannonBoom(v, rnd):
    """The blow in the chest. A pressure wave falling from 120 to 29 Hz, saturated so that its overtones at 100 … 250 Hz
    carry it on small speakers; the ground answering 0.38 s later, softer; dull noise of moved air; a recorded deep
    explosion under it. Nothing above 500 Hz: that belongs to the Bang."""
    seconds = 4.8
    t = times(seconds)
    fall = 29 + 91 * np.exp(-t / 0.17)
    wave = osc(fall, seconds) + 0.8 * osc(fall * 2, seconds, phase=0.1) + 0.7 * osc(fall * 3, seconds, phase=0.2) + 0.45 * osc(fall * 5, seconds, phase=0.35) * decay(seconds, 0.5)
    wave = drive(wave * (0.72 * decay(seconds, 0.30) + 0.28 * decay(seconds, 0.75)), 3.6) * np.clip(t / 0.006, 0, 1)
    second = drive(osc(26 + 48 * np.exp(-t / 0.3), seconds) * decay(seconds, 0.36), 2.6) * np.clip(t / 0.05, 0, 1)
    second += 0.9 * drive(osc(3 * (26 + 48 * np.exp(-t / 0.3)), seconds) * decay(seconds, 0.3), 2.0) * np.clip(t / 0.05, 0, 1)
    air = flow(seconds, rnd, [(25, -14), (50, -4), (110, 0), (230, -1), (420, -14), (900, -40)])
    air *= (0.8 * decay(seconds, 0.2) + 0.2 * decay(seconds, 0.7)) * np.clip(t / 0.01, 0, 1) * buffet(seconds, rnd, 9, 0.25)
    deep = pitch(source(SCIFI + "lowFrequency_explosion_001.ogg"), -4)
    knock = thud(0.5, 330, 105, 0.03, 0.05, 2.5)
    out = mix((top(wave), 0), (top(second), -7, 0.38), (top(air), -2), (top(deep), -9), (knock, -5))
    out = eq(out, [(28, -5), (50, -3), (90, 1), (140, 3.5), (260, 4), (420, 1)])
    out = lowpass(drive(top(out), 1.8), 520, 4)
    return top(out) * line(len(out) / SR, [(0, 1), (3.6, 1), (4.9, 0)])


def CannonThunder(v, rnd):
    """Thunder that breaks again and again: seven claps, each made the way lightning makes it (hundreds of N-waves from a
    crooked channel, arriving in clumps), each further round the planet: longer, softer, duller. Between them the echo of
    the hills keeps rolling; a low roll leads in at once."""
    seconds = 11.0
    claps = [(0.42, 0.0, 1.0, 6500), (1.35, -2.5, 1.2, 4200), (2.15, -1.0, 1.5, 5000), (3.55, -4.5, 1.7, 2600),
             (4.9, -4.0, 1.9, 2900), (6.5, -8.0, 2.1, 1600), (7.9, -11.5, 2.2, 1100)]
    layers = [(clap(rnd, spread, bright, int(330 * spread + 160)), level, at) for at, level, spread, bright in claps]
    bed = flow(seconds, rnd, [(28, -20), (55, -3), (110, 0), (240, -4), (600, -15), (1500, -34)])
    bed *= buffet(seconds, rnd, 3.2, 0.45) * line(seconds, [(0, 0.35), (0.4, 0.5), (1.5, 1), (5, 0.7), (9, 0.2), (11, 0)])
    out = mix(*layers, (top(bed), -14))
    out = terrain(out, rnd, [(0.31, -14, 0.09, 1200), (0.83, -13, 0.20, 700)])
    out = eq(out, [(25, -14), (55, -6), (120, -1), (300, 3), (700, 8), (1800, 9), (4000, 4), (10000, -14)])
    out = drive(top(compress(top(out), -12, 1.5, 0.004, 0.25)), 2.0)
    return fit(out, seconds) * line(seconds, [(0, 1), (8.8, 1), (11, 0)])


def _brass(hertz, seconds, rnd, attack, release, players=3, bright=1.0, swell=None):
    """A section of brass on one note: overtones that open with the breath (that is what makes it brass), players a few
    cents and milliseconds apart, a scoop into the note, vibrato only once it stands."""
    t = times(seconds)
    out = np.zeros(len(t))
    for _ in range(players):
        late = rnd.uniform(0, 0.03)
        breath = np.clip((t - late) / (attack * rnd.uniform(0.85, 1.2)), 0, 1) ** 0.8
        breath *= (0.80 + 0.20 * decay(seconds, 0.35)) * np.clip((seconds - t) / release, 0, 1) ** 1.5
        if swell is not None:
            breath = breath * swell
        wobble = 1 + 0.0035 * np.sin(2 * np.pi * rnd.uniform(4.8, 5.6) * t + rnd.uniform(0, 6)) * np.clip((t - 0.6) / 0.8, 0, 1)
        f = hertz * 2 ** (rnd.uniform(-6, 6) / 1200) * wobble * (1 - 0.02 * np.exp(-np.maximum(t - late, 0) / 0.03))
        phase = 2 * np.pi * np.cumsum(f) / SR + rnd.uniform(0, 6)
        for k in range(1, 19):
            fk = hertz * k
            if fk > 6500:
                break
            body = 1 / (1 + (fk / (1250 * bright)) ** 1.7) + 0.25 * np.exp(-((fk - 1250) / 600) ** 2)
            out += body * breath ** (1 + 0.24 * (k - 1)) * np.sin(k * phase + rnd.uniform(0, 0.8))
    return out / players


def CannonFanfare(v, rnd):
    """Triumph, D major: a kettledrum on D and low brass on the deep fifth D–A, then the chord builds upward voice by voice
    (D F# A D F# A), and on the second drum stroke the trumpets reach the high D and the whole section leans into it. Soft
    cymbal under the arrival, a big outdoor hall round everything."""
    seconds = 4.9
    lean = line(seconds, [(0, 0.80), (1.25, 0.78), (1.75, 1.0), (3.0, 0.9), (seconds, 0.75)])
    parts = [(D2, 0.0, 0.0, 0.05, 2.4), (A2, 0.0, -2.0, 0.05, 1.7), (D3, 0.16, -2.5, 0.06, 1.2), (FIS3, 0.32, -5.0, 0.06, 1.0),
             (A3, 0.48, -4.5, 0.06, 1.0), (D4, 0.64, -5.0, 0.055, 0.95), (FIS4, 0.80, -7.0, 0.05, 0.9), (A4, 0.96, -7.5, 0.05, 0.9),
             (D5, 1.44, -8.5, 0.05, 0.85)]
    layers = []
    for hertz, at, level, attack, bright in parts:
        n = n_of(seconds - at)
        layers.append((_brass(hertz, seconds - at, rnd, attack, 1.35, 3, bright, lean[-n:]), level, at))
    brass = lowpass(top(mix(*layers)), 5200)
    drum = lambda: top(mix((modal(1.8, [(D2, 0.30, 1), (D2 * 1.5, 0.20, 0.7), (D2 * 1.98, 0.14, 0.5), (D2 * 2.44, 0.10, 0.35),
                                        (D2 * 3.2, 0.05, 0.3)]), 0),
                           (bandpass(noise(0.08, rnd), 420, 0.8) * decay(0.08, 0.012), -4)))
    cymbal = flow(3.4, rnd, [(1500, -30), (3500, -8), (6500, 0), (11000, -5), (17000, -20)])
    cymbal *= line(3.4, [(0, 0), (0.62, 0.7), (0.66, 1), (3.4, 0)], 2.2) * decay(3.4, 0.9)
    out = mix((brass, 0), (drum(), -5), (drum(), -5, 1.44), (top(cymbal), -27, 0.80))
    out = reverb(out, rnd, 1.9, 0.30, 0.45, 0.03, 0.3, 2.0)
    return fit(out, 6.3) * line(6.3, [(0, 1), (4.9, 1), (6.3, 0)])


# ------------------------------------------------------------------ water shot


def WaterGush(v, rnd):
    """Water breaks out of the barrel: the blow of the air it pushes out, a heavy slap (recorded splashes, pitched down),
    a wall of torn water whose hiss falls as the jet spreads, the barrel gurgling behind it, and the first drops coming
    down again."""
    seconds = 3.2
    t = times(seconds)
    blow = thud(0.9, 260, 68, 0.05, 0.065, 2.6)
    slap = top(pitch(cut(source(WATER + "splash_13.ogg"), 0.13), -6))
    slap2 = top(pitch(trim(source(WATER + "splash_08.ogg"), -30, 0.0005), -8))
    wash = top(pitch(cut(source(WAVES + "wave_03_cc0-11505__transitking__wavesound.flac"), 0.5), -4))
    wall = flow(seconds, rnd, [(70, -20), (180, -5), (450, 0), (1200, 0), (3000, -3), (7000, -10), (15000, -24)])
    wall = sweep(wall, "low", 900 + 8000 * decay(seconds, 0.55)) * buffet(seconds, rnd, 22, 0.30) * buffet(seconds, rnd, 5, 0.25)
    wall *= np.clip(t / 0.035, 0, 1) ** 0.6 * (0.6 * decay(seconds, 0.28) + 0.4 * decay(seconds, 0.75))
    pipe = comb(bandpass(noise(1.4, rnd, "pink"), 260, 0.7) * decay(1.4, 0.3) * buffet(1.4, rnd, 14, 0.6), 74, 0.90, 0.45, 0.8)
    gurgle = mix(*[(bubble(rnd.uniform(170, 900), rnd.uniform(0.012, 0.035), rnd.uniform(0.3, 1.0)), rnd.uniform(-16, 0),
                    0.03 + 2.2 * rnd.random() ** 1.6) for _ in range(90)])
    drops = grains(cut(source(WATER + "loop_water_03.ogg"), 0.1), seconds, rnd, 0.12, 40, 3) * line(seconds, [(0, 0), (0.7, 0.1), (1.5, 1), (3.2, 0.3)])
    out = mix((blow, -5), (slap, -2), (slap2, -3), (wash, -6, 0.04), (top(wall), 0), (top(pipe), -9), (top(gurgle), -11), (top(drops), -15))
    out = eq(out, [(30, -10), (70, -3), (160, 0), (500, 2), (2000, 3), (6000, 1), (14000, -5)])
    out = drive(top(out), 1.8)
    out = terrain(out, rnd, [(0.38, -16, 0.08, 1500)])
    return fit(out, 3.4) * line(3.4, [(0, 1), (2.3, 0.8), (3.4, 0)], 0.8)


def WaterRush(v, rnd):
    """The standing jet, exactly 4 s: the deep roar of the column, the body of tearing water and the hiss of its spray sway
    against each other (whole cycles per loop); recorded rushing water gives it grain, heavy gulps ride on it."""
    seconds = 4.0
    deep = flow(seconds, rnd, [(28, -24), (60, -4), (110, 0), (200, -3), (420, -18), (1000, -45)])
    deep *= sway(seconds, rnd, (3, 7, 13), 0.42)
    body = flow(seconds, rnd, [(90, -26), (260, -4), (520, 0), (1100, -1), (2200, -7), (5000, -22), (12000, -45)])
    body *= sway(seconds, rnd, (5, 11, 17, 29), 0.36) * sway(seconds, rnd, (61, 83, 107), 0.22)
    spray = flow(seconds, rnd, [(1000, -34), (2400, -6), (4500, 0), (8000, -5), (15000, -20)])
    spray *= sway(seconds, rnd, (4, 9, 14, 23), 0.40)
    rush = closed(pitch(cut(source(WATER + "loop_water_02.ogg"), 0.2), -3), seconds, 0.6)
    rush = around_eq(rush, [(60, -20), (150, -3), (400, 0), (2500, 0), (6000, -4), (14000, -14)])
    gulps = scatter(seconds, [(bubble(rnd.uniform(140, 620), rnd.uniform(0.015, 0.045), rnd.uniform(0.2, 0.9)), rnd.uniform(-15, 0),
                               rnd.uniform(0, seconds)) for _ in range(170)])
    out = mix((top(deep), -8), (top(body), 0), (top(spray), -8), (top(rush), -6), (top(gulps), -9))
    return drive(top(out), 1.4)


def RainLoop(v, rnd):
    """Rain on rock after the water shot, exactly 4 s: two recorded rains laid over each other, their low rumble and their
    hiss taken back; single drops near by, half of them ticks on stone, half plops in a puddle; a few heavy drips."""
    seconds = 4.0
    far = closed(cut(source("oga_rain/1.ogg"), 6.0), seconds, 0.8)
    near = closed(cut(source(WATER + "loop_rain.ogg"), 0.4), seconds, 0.8)
    far = around_eq(far, [(80, -40), (220, -14), (500, -5), (1200, 0), (5000, 0), (9000, -7), (16000, -18)])
    near = around_eq(near, [(80, -40), (250, -12), (900, -2), (4000, 0), (8000, -6), (16000, -20)])
    drops = []
    for _ in range(190):
        at, level = rnd.uniform(0, seconds), -22 * rnd.random() ** 0.6
        if rnd.random() < 0.55:
            tick = noise(0.02, rnd) * decay(0.02, rnd.uniform(0.0008, 0.002))
            drops.append((top(bandpass(tick, rnd.uniform(1300, 3600), 1.4)), level - 2, at))
        else:
            drops.append((bubble(rnd.uniform(850, 2600), rnd.uniform(0.003, 0.009), rnd.uniform(0.2, 0.9)), level - 5, at))
    heavy = [(bubble(rnd.uniform(420, 800), rnd.uniform(0.010, 0.018), 0.7), rnd.uniform(-10, -5), rnd.uniform(0, seconds)) for _ in range(9)]
    return mix((top(far), -3), (top(near), -4), (scatter(seconds, drops), -8), (scatter(seconds, heavy), -17))


# ------------------------------------------------------------------ loader arm


def LoaderMove(v, rnd):
    """The carriage of the loader arm on its ring rail, 3 s: gear mesh of the drive (D3 with sidebands of the wheel), a soft
    converter tone, the rumble of steel wheels with the flat spot of each turn, a rail joint crossed twice by both axles,
    flange rubbing now and then. Tones and rhythm fit the loop."""
    seconds = 3.0
    t = times(seconds)
    turn, mesh = 4.0, snap(146.8, seconds)
    load = sway(seconds, rnd, (1, 2, 5), 0.10)
    gear = np.zeros(len(t))
    for k, level in enumerate((1.0, 0.62, 0.5, 0.26, 0.2, 0.11, 0.08), 1):
        gear += level * np.sin(2 * np.pi * mesh * k * t + 0.35 * k * np.sin(2 * np.pi * turn * t + k) + rnd.uniform(0, 6))
        gear += level * 0.22 * (np.sin(2 * np.pi * (mesh * k + 3 * turn) * t) + np.sin(2 * np.pi * (mesh * k - 3 * turn) * t + 1))
    gear *= load * (0.86 + 0.14 * np.sin(2 * np.pi * turn * t))
    drive_ = np.sin(2 * np.pi * snap(587.3, seconds) * t + 0.5 * np.sin(2 * np.pi * 6 * t / seconds)) + 0.4 * np.sin(2 * np.pi * snap(1174, seconds) * t)
    rail = flow(seconds, rnd, [(35, -20), (80, -2), (170, 0), (380, -2), (800, -8), (1800, -17), (5000, -34)])
    rail *= (0.72 + 0.28 * np.cos(2 * np.pi * turn * t) ** 3) * sway(seconds, rnd, (2, 3, 7, 19), 0.22)
    plate = around_band(rail, 330, 9) + 0.8 * around_band(rail, 545, 11) + 0.6 * around_band(rail, 870, 12)
    joint = struck(0.6, rnd, steel(rnd, 132, 22, 0.055, 0.25), 0.0009)
    knock = top(pitch(trim(source(BREAK + "metal_hit_05.ogg"), -30), -4))
    joints = scatter(seconds, [(joint, 0, 0.40), (joint, -3, 0.545), (knock, -3, 0.402), (knock, -5, 0.547),
                               (joint, -2, 1.90), (joint, -4.5, 2.045), (knock, -4, 1.902), (knock, -7, 2.047)])
    rub = flow(seconds, rnd, [(700, -40), (1500, -6), (2300, 0), (3600, -10), (8000, -36)])
    rub *= np.clip(sway(seconds, rnd, (2, 3, 5), 0.9) - 1.0, 0, None) * sway(seconds, rnd, (71, 97, 131), 0.5)
    return mix((top(gear), -3), (drive_, -24), (top(rail), -5), (top(plate), -9), (top(joints), -1), (top(rub), -17))


def LoaderGrip(v, rnd):
    """The claw closes on a container: the first jaw touches (sharp, small), the second follows, then the hydraulics press
    both home with a heavy clunk that rings the hollow steel box; a breath of oil and air behind it."""
    first = struck(0.4, rnd, steel(rnd, 310, 22, 0.035, 0.1), 0.0004)
    tap = top(pitch(trim(source(KNOCK + "thud2.wav"), -30, 0.0005), -4))
    home = struck(0.7, rnd, steel(rnd, 132, 28, 0.075, 0.2), 0.0009)
    box = struck(0.7, rnd, [(196, 0.075, 1), (262, 0.06, 0.8), (349, 0.05, 0.7), (471, 0.045, 0.5), (662, 0.03, 0.35), (905, 0.025, 0.25), (1310, 0.02, 0.2)], 0.001)
    hit = top(pitch(trim(source(BREAK + "metal_hit_04.ogg"), -30, 0.0005), -4))
    mass = thud(0.35, 165, 72, 0.022, 0.04, 2.4)
    press = flow(0.36, rnd, [(250, -26), (800, -6), (1900, 0), (4000, -7), (10000, -28)])
    press *= line(0.36, [(0, 0), (0.05, 0.7), (0.11, 1), (0.13, 0.25), (0.36, 0)])
    out = mix((first, -3), (tap, -4), (first, -8, 0.046), (home, 0, 0.128), (box, -3, 0.128), (hit, -2, 0.126), (mass, -7, 0.128),
              (top(press), -17, 0.01), (tap, -12, 0.225))
    out = drive(top(eq(out, [(40, -10), (100, -3), (250, 0), (700, 3), (2500, 5), (9000, 1)])), 1.8)
    out = reverb(top(out), rnd, 0.6, 0.18, 0.35, 0.01, 0.4, 1.8)
    return fade(fit(out, 0.86), 0, 0.3)


def LoaderLift(v, rnd):
    """The hoist takes the load: the brake lets go, the motor strains (pitch dips as the weight comes on, then climbs from
    55 to 92 Hz, its overtones pressed out by the load), the pawl ticks ever faster over the ratchet, the ropes groan, and a
    soft stop at the top."""
    seconds = 1.5
    t = times(seconds)
    speed = line(seconds, [(0, 0.72), (0.10, 0.55), (0.40, 0.72), (1.15, 1.0), (1.36, 0.95), (1.5, 0.5)])
    speed = lowpass(np.r_[np.full(4000, speed[0]), speed], 12)[4000:]
    base = 92 * speed
    strain = line(seconds, [(0, 0.2), (0.04, 0.9), (0.3, 1.0), (1.1, 0.72), (1.36, 0.5), (1.5, 0)])
    phase = 2 * np.pi * np.cumsum(base) / SR
    motor = sum(k ** -0.7 * np.sin(k * phase + 0.35 * np.sin(phase / 6) + 1.3 * k) * strain ** (0.6 + 0.12 * k) for k in range(1, 15))
    motor = drive(motor * 0.4, 2.2) * (0.85 + 0.15 * np.sin(phase / 6))
    whine = (np.sin(9.03 * phase) + 0.6 * np.sin(12.05 * phase)) * strain
    ticks = np.zeros(len(t))
    steps = np.cumsum(7 + 9 * np.clip(speed - 0.5, 0, 1) / 0.5) / SR
    for i in np.nonzero(np.diff(np.floor(steps)) > 0)[0]:
        if i > 0.08 * SR and i < 1.38 * SR:
            pawl = struck(0.14, rnd, steel(rnd, 420, 14, 0.014, 0.1), 0.0004)
            k = min(len(pawl), len(ticks) - i)
            ticks[i:i + k] += pawl[:k] * rnd.uniform(0.6, 1.0)
    rope = groan(seconds, rnd, [(0, 46), (0.25, 38), (0.8, 52), (1.5, 44)], [265, 410, 655, 980, 1500], 0.35, 0.02)
    rope *= line(seconds, [(0, 0.1), (0.12, 1), (0.55, 0.7), (1.0, 0.35), (1.5, 0)])
    rumble = flow(seconds, rnd, [(40, -16), (90, 0), (260, -3), (700, -10), (2200, -24)]) * strain
    brake = struck(0.5, rnd, steel(rnd, 165, 24, 0.045, 0.2), 0.0007)
    stop = struck(0.5, rnd, steel(rnd, 140, 22, 0.05, 0.3), 0.0012)
    out = mix((top(motor), -2), (top(whine), -20), (top(ticks), -1), (rope, -5), (top(rumble), -11), (brake, -4), (stop, -5, 1.42),
              (thud(0.3, 150, 78, 0.03, 0.04), -9, 1.42))
    out = drive(top(eq(out, [(40, -16), (90, -7), (180, 0), (450, 4), (1200, 7), (4000, 8), (12000, 0)])), 1.6)
    out = reverb(out, rnd, 0.6, 0.16, 0.35, 0.01, 0.4, 1.8)
    return fade(fit(out, 2.05), 0, 0.4)


def LoaderDrop(v, rnd):
    """A container dropped into the breech: the claw snaps open, the hollow box strikes the mouth of the barrel, and then it
    falls away: blow after blow against the wall, each lower, duller and deeper in the tube, whose own tone (a pipe closed at
    the bottom) carries on after them."""
    claw = struck(0.3, rnd, steel(rnd, 330, 22, 0.03, 0.1), 0.0004)
    box = lambda f, s: struck(0.8, rnd, [(f * r, s * r ** -0.6, r ** -0.5) for r in (1, 1.36, 1.83, 2.41, 3.32, 4.55, 6.3, 8.9, 12.7)], 0.0009)
    hit = top(pitch(trim(source(BREAK + "metal_hit_05.ogg"), -30, 0.0005), -4))
    boomy = top(pitch(trim(source(SCIFI + "impactMetal_003.ogg"), -40, 0.0005), 3))
    strike_ = mix((box(168, 0.05), 0), (hit, -3), (boomy, -5), (thud(0.4, 190, 84, 0.03, 0.045), -8))
    blows, at, gap, level, cutoff, sink = [(top(strike_), 0.0, 0.0)], 0.0, 0.19, -4.5, 3600.0, 0.0
    for _ in range(4):
        at += gap
        sink -= 1.6
        blows.append((lowpass(top(pitch(mix((box(182, 0.032), 0), (hit, -3)), sink)), cutoff), level, at))
        gap, level, cutoff = gap * 0.97, level - 3.8, cutoff * 0.64
    dry = mix((claw, -7), *blows)
    dry = eq(dry, [(40, -12), (100, -4), (250, 0), (700, 4), (2500, 7), (9000, 2)])
    tube = lowpass(comb(lowpass(dry, 1500), 55, -0.88, 0.5, 0.9), 1300)
    out = mix((top(dry), 0), (top(tube), -13))
    out = reverb(drive(top(out), 1.5), rnd, 0.9, 0.17, 0.2, 0.02, 0.2, 2.0)
    return fade(fit(out, 1.28), 0, 0.5)


def OrbitArrival(v, rnd):
    """The stage has arrived, heard over the radio: two small tones (A5, D6) in the narrow band of a far receiver, a breath
    of carrier noise that opens and closes with them, and under it a soft D major chord that opens and fades in a wide room."""
    def ping(hertz, seconds, half_life):
        t = times(seconds)
        return (np.sin(2 * np.pi * hertz * t + 0.7 * np.exp(-t / 0.03) * np.sin(4 * np.pi * hertz * t)) + 0.16 * np.sin(2 * np.pi * 3 * hertz * t)
                * decay(seconds, half_life * 0.4)) * decay(seconds, half_life) * np.clip(t / 0.003, 0, 1)
    pings = mix((ping(A5, 0.4, 0.05), -2), (ping(D6, 0.7, 0.085), 0, 0.115))
    carrier = flow(0.42, rnd, [(300, -30), (800, -4), (1600, 0), (2800, -4), (4200, -34)]) * line(0.42, [(0, 0.5), (0.02, 1), (0.24, 0.6), (0.42, 0)])
    radio = highpass(lowpass(drive(mix((pings, 0), (top(carrier), -27)), 1.4), 3200, 4), 420)
    seconds = 1.1
    pad_ = np.zeros(n_of(seconds))
    for hertz, level in ((D4, 1.0), (FIS4, 0.7), (A4, 0.75), (D5, 0.42)):
        for cents in (-5, 4):
            f = hertz * 2 ** (cents / 1200)
            pad_ += level * (osc(f, seconds, phase=rnd.random()) + 0.18 * osc(2 * f, seconds, phase=rnd.random()))
    pad_ *= line(seconds, [(0, 0), (0.16, 1), (0.34, 0.8), (seconds, 0)], 1.3)
    out = reverb(mix((top(radio), 0), (top(pad_), -12, 0.05)), rnd, 0.9, 0.28, 0.5, 0.03, 0.1, 1.5)
    return fade(fit(out, 1.28), 0, 0.6)


# ------------------------------------------------------------------ platform and shaft


def PlatformSiren(v, rnd):
    """One sweep of a motor siren: a slotted rotor chops the air, two rows of slots (4 : 5, a major third) give the two tones.
    Pitch and loudness both follow the speed of the rotor, which runs up fast and sags when the current goes: D4 → A4. Air
    chopped into the same beat, the horn's formants, one soft answer from the hills."""
    seconds = 0.6
    t = times(seconds)
    speed = line(seconds, [(0, 0.62), (0.40, 1.0), (0.46, 1.0), (0.60, 0.86)])
    speed = lowpass(np.r_[np.full(6000, speed[0]), speed, np.full(6000, speed[-1])], 9)[6000:6000 + len(t)]
    phase = 2 * np.pi * np.cumsum(A4 * speed) / SR
    row = lambda ph: sum(level * np.sin(k * ph + 0.2 * k) for k, level in enumerate((1, 0.62, 0.42, 0.27, 0.17, 0.10, 0.06), 1))
    tone = row(phase) + 0.8 * row(phase * 1.25)
    chopped = noise(seconds, rnd, "pink") * np.clip(np.sin(phase), 0, 1) ** 2
    tone = drive(tone * 0.42, 1.7)
    out = mix((top(tone), 0), (top(bandpass(chopped, 1900, 0.8)), -19))
    out = bell(bell(out, 720, 4, 1.2), 1500, 3, 1.5) * (0.5 + 0.5 * np.clip((speed - 0.6) / 0.4, 0, 1) ** 0.8)
    out = sweep(highpass(out, 200), "low", 1600 + 2600 * np.clip((speed - 0.6) / 0.4, 0, 1))
    out *= line(seconds, [(0, 0), (0.025, 1), (0.47, 1), (0.585, 0)], 0.9)
    out = terrain(top(out), rnd, [(0.07, -15, 0.02, 1800)])
    return fade(fit(out, 0.70), 0, 0.2)


def PlatformSink(v, rnd):
    """The whole cannon sinks on its shaft, 4 s: twelve teeth of the rack take the load in turn (each a dull steel blow, none
    like the other), the drives hum at 49 Hz and its overtones, steel grinds on steel in waves, stones grumble (recorded
    cave-in, pitched down), and twice per loop the frame groans under the load. Everything is written on the circle."""
    seconds, teeth = 4.0, 12
    t = times(seconds)
    beat = seconds / teeth
    events = []
    for k in range(teeth):
        body = struck(0.9, rnd, steel(rnd, rnd.uniform(84, 96), 26, 0.10, 0.25), 0.0018)
        events.append((body, rnd.uniform(-4, 0), k * beat + rnd.uniform(-0.012, 0.012)))
        events.append((thud(0.4, 120, 52, 0.04, 0.06), rnd.uniform(-5, -2), k * beat))
        slack = struck(0.4, rnd, steel(rnd, rnd.uniform(230, 300), 18, 0.03, 0.2), 0.0006)
        events.append((slack, rnd.uniform(-16, -9), k * beat + beat * rnd.uniform(0.30, 0.42)))
    rack = scatter(seconds, events)
    hum_ = np.zeros(len(t))
    for k, level in enumerate((0.8, 1.0, 0.7, 0.75, 0.35, 0.42, 0.18, 0.22, 0.1, 0.12), 1):
        hum_ += level * np.sin(2 * np.pi * snap(49.0 * k, seconds) * t + rnd.uniform(0, 6) + 0.2 * np.sin(2 * np.pi * teeth / seconds * t))
    hum_ = drive(hum_ * 0.35, 1.8) * (0.85 + 0.15 * np.cos(2 * np.pi * t / beat))
    grind = flow(seconds, rnd, [(80, -20), (200, -3), (430, 0), (900, -3), (1900, -10), (5000, -28)])
    grind = around_band(grind, 290, 3) + 0.9 * around_band(grind, 520, 4) + 0.7 * around_band(grind, 940, 4) + 0.35 * grind
    grind *= sway(seconds, rnd, (3, 4, 7), 0.35) * sway(seconds, rnd, (89, 113, 151, 173), 0.45) * (0.8 + 0.2 * np.cos(2 * np.pi * (t / beat - 0.2)))
    stones = grains(pitch(source("oga_cave_in/cave_in_-_starninjas.ogg"), -10), seconds + 0.8, rnd, 0.3, 16, 2)
    stones = around_eq(loopable(stones, 0.8)[:n_of(seconds)], [(60, -8), (180, 0), (700, -2), (2000, -12), (6000, -30)])
    creaks = scatter(seconds, [
        (groan(1.3, rnd, [(0, 62), (0.5, 48), (1.3, 40)], [180, 295, 440, 715, 1130], 0.3, 0.035) * line(1.3, [(0, 0), (0.25, 1), (0.8, 0.7), (1.3, 0)]), 0, 0.75),
        (groan(1.0, rnd, [(0, 40), (0.6, 55), (1.0, 47)], [205, 330, 505, 810], 0.35, 0.035) * line(1.0, [(0, 0), (0.3, 1), (1.0, 0)]), -4, 2.9)])
    out = mix((top(rack), 0), (top(hum_), -9), (top(grind), -7), (top(stones), -11), (creaks, -8))
    out = around_eq(out, [(30, -14), (60, -8), (110, -3), (250, 1), (600, 5), (1500, 7), (4000, 6), (12000, -2)])
    return drive(top(out), 1.7)


def PlatformSettle(v, rnd):
    """The platform lands: hundreds of tons meet the ground (a falling blow, the dull burst of soil and air), the whole
    frame rings, plates and railings rattle, gravel is thrown and trickles down; then the steel takes up the load in two
    long groans, and the hills send the blow back."""
    blow = thud(1.3, 210, 52, 0.06, 0.11, 3.4)
    seconds = 2.3
    burst = flow(seconds, rnd, [(30, -16), (70, -2), (150, 0), (350, -2), (800, -8), (2500, -20), (8000, -38)])
    burst = sweep(burst, "low", 260 + 3600 * decay(seconds, 0.07)) * (0.8 * decay(seconds, 0.09) + 0.2 * decay(seconds, 0.35)) * np.clip(times(seconds) / 0.003, 0, 1)
    frame = struck(1.8, rnd, steel(rnd, 78, 36, 0.24, 0.2, 0.65), 0.0016)
    crunch = highpass(pitch(source(SCIFI + "explosionCrunch_002.ogg"), -6), 90)
    crunch = crunch * decay(len(crunch) / SR, 0.15)
    plates = top(pitch(source(BREAK + "metal_falling_02.ogg"), -6))
    rattle = mix(*[(struck(0.3, rnd, steel(rnd, rnd.uniform(260, 520), 14, 0.03, 0.2), 0.0005), rnd.uniform(-12, 0) - 14 * at, at)
                   for at in 0.05 + 0.75 * rnd.random(16) ** 1.7])
    gravel = pitch(source(BREAK + "rock_falling_01.ogg"), -4)
    load = groan(1.1, rnd, [(0, 74), (0.35, 60), (1.1, 41)], [150, 238, 372, 560, 905, 1400], 0.28, 0.045)
    load *= line(1.1, [(0, 0), (0.18, 1), (0.5, 0.75), (1.1, 0)])
    load2 = groan(0.8, rnd, [(0, 44), (0.4, 53), (0.8, 38)], [172, 270, 430, 690, 1050], 0.35, 0.04)
    load2 *= line(0.8, [(0, 0), (0.15, 1), (0.8, 0)])
    out = mix((blow, -4), (top(burst), 0), (frame, -3), (top(crunch), -2), (plates, -11, 0.05), (rattle, -12), (top(gravel), -15, 0.22))
    out = eq(out, [(30, -8), (60, -3), (120, 0), (300, 2), (800, 5), (2500, 6), (6000, 2), (12000, -6)])
    out = mix((drive(top(out), 2.6), 0), (load, -8, 0.42), (load2, -11, 1.35))
    out = terrain(out, rnd, [(0.28, -13, 0.06, 1200), (0.66, -17, 0.12, 700)])
    return fit(out, 2.65) * line(2.65, [(0, 1), (2.0, 1), (2.65, 0)])


def ShaftClamp(v, rnd):
    """Three clamps bite into the shaft one after another, the last one hardest. Each: the pawl slips over its tooth, then
    strikes home: contact, dull mass, and the long shaft that rings through all three."""
    shaft = steel(rnd, 97, 22, 0.16, 0.5, 0.7, 1.2)
    layers = []
    for at, level, sink in ((0.0, -4.5, 1.5), (0.235, -3.0, 0.0), (0.50, 0.0, -2.5)):
        jaw = struck(0.6, rnd, steel(rnd, 175 * 2 ** (sink / 12), 26, 0.055, 0.12), 0.0006)
        grain = top(pitch(trim(source(BREAK + ("metal_hit_02.ogg" if sink > 1 else "metal_hit_04.ogg")), -30, 0.0005), sink - 3))
        layers += [(jaw, level - 1, at), (grain, level - 4, at), (thud(0.35, 210, 84, 0.02, 0.035, 2.4), level - 8, at),
                   (struck(0.9, rnd, shaft, 0.0012), level - 6, at)]
        if at > 0:
            layers.append((struck(0.12, rnd, steel(rnd, 520, 14, 0.012, 0.1), 0.0004), level - 13, at - 0.055))
    out = eq(mix(*layers), [(40, -14), (85, -8), (130, -3), (250, 0), (700, 4), (2500, 5), (8000, 0)])
    out = terrain(drive(top(out), 2.2), rnd, [(0.12, -15, 0.03, 1700), (0.31, -20, 0.05, 1000)])
    return fade(fit(out, 1.45), 0, 0.6)


def SteamVent(v, rnd):
    """Valves blow off after the shot. The valve disc knocks open, then steam: turbulent noise whose pitch and force sink
    with the pressure, coloured by the pipe, with a recorded steam jet (two octaves down) inside it; at the end it only
    spits. Take 2: a second, larger valve joins after a third of a second and shuts with a clack."""
    seconds = (2.3, 2.8)[v]
    t = times(seconds)
    force = (np.exp(-t / 0.72), 0.62 * np.exp(-t / 0.35) + 0.9 * np.clip((t - 0.34) / 0.05, 0, 1) * np.exp(-np.maximum(t - 0.34, 0) / 0.85))[v]
    force *= np.clip(t / 0.012, 0, 1) * np.clip((seconds - t) / 0.5, 0, 1)
    jet = flow(seconds, rnd, [(120, -30), (400, -9), (1000, -1), (2200, 0), (4500, -4), (9000, -13), (17000, -28)])
    centre = np.maximum((3300, 2600)[v] * force ** 0.45, 420)
    jet = 0.8 * sweep(jet, "band", centre, 0.55) + 0.5 * sweep(jet, "low", centre * 1.5)
    pipe = bandpass(jet, (610, 440)[v], 5) + 0.7 * bandpass(jet, (1240, 910)[v], 6)
    real = pitch(source("oga_steam/steam hisses - Marker #" + "13"[v] + ".wav"), -22)
    real = lowpass(fit(real, seconds), 4200)
    spit = buffet(seconds, rnd, 26, 1.0) * np.clip(1 - force * 3, 0, 1) + np.clip(force * 3, 0, 1) * buffet(seconds, rnd, 30, 0.14)
    knock = struck(0.4, rnd, steel(rnd, (240, 190)[v], 20, 0.035, 0.2), 0.0005)
    puff = thud(0.3, 200, 90, 0.03, 0.035, 2)
    steam = mix((top(jet), 0), (top(pipe), -8), (top(real), -8)) * force * spit
    layers = [(top(steam), 0), (knock, -11), (puff, -14)]
    if v:
        layers += [(knock, -13, 0.335), (struck(0.4, rnd, steel(rnd, 290, 18, 0.03, 0.05), 0.0004), -21, 2.35)]
    out = fit(reverb(mix(*layers), rnd, 0.8, 0.16, 0.4, 0.02, 0.3, 2.0), seconds + 0.4)
    return fade(out, 0, 0.5)


def RecoilReturn(v, rnd):
    """The barrel slides back into its rest over 3 s, fast at first and creeping at the end (the picture's own curve): the
    valve opens, oil is pressed through it (pitch and force follow the speed), the steel sleeve scrapes and hums, a pump
    pulls; at the end the lock falls in with a deep clunk."""
    seconds = 2.80
    t = times(seconds)
    speed = np.clip(1 - t / 3.0, 0, 1) * np.clip(t / 0.10, 0, 1) ** 0.7
    oil = flow(seconds, rnd, [(90, -22), (280, -3), (700, 0), (1600, -4), (4000, -14), (11000, -34)])
    oil = sweep(oil, "band", 260 + 1350 * speed, 0.7) * speed ** 0.8 * buffet(seconds, rnd, 18, 0.16)
    slide = flow(seconds, rnd, [(60, -18), (140, 0), (380, -1), (900, -7), (2400, -20)])
    slide = (bandpass(slide, 215, 4) + bandpass(slide, 372, 5) + 0.8 * bandpass(slide, 655, 6) + 0.3 * slide) * speed ** 0.6
    slide *= buffet(seconds, rnd, 45, 0.4) * buffet(seconds, rnd, 4, 0.2)
    phase = 2 * np.pi * np.cumsum(58 + 96 * speed) / SR
    pump = sum(k ** -0.8 * np.sin(k * phase + k) for k in range(1, 12)) * (0.25 + 0.75 * speed) * (0.8 + 0.2 * np.sin(phase / 7))
    pump = drive(pump * 0.4, 1.8) * np.clip(t / 0.08, 0, 1) * np.clip((seconds - t) / 0.12, 0, 1)
    sleeve = groan(seconds, rnd, [(0, 95), (1.2, 62), (2.8, 24)], [165, 268, 430, 690, 1080], 0.3, 0.035)
    sleeve *= line(seconds, [(0, 0.15), (1.0, 0.35), (2.2, 1.0), (2.75, 0.8), (2.8, 0)])
    valve = struck(0.4, rnd, steel(rnd, 210, 20, 0.035, 0.2), 0.0005)
    lock = mix((struck(0.7, rnd, steel(rnd, 112, 28, 0.07, 0.2), 0.0010), 0), (thud(0.4, 180, 74, 0.03, 0.045, 2.5), -6),
               (top(pitch(trim(source(BREAK + "metal_hit_04.ogg"), -30, 0.0005), -6)), -4))
    out = mix((top(oil), -2), (top(slide), -4), (top(pump), -7), (sleeve, -11), (valve, -5), (top(lock), 2, 2.82))
    out = drive(top(eq(out, [(40, -10), (100, -3), (250, 0), (900, 2), (3000, 4), (10000, 0)])), 1.4)
    out = reverb(top(out), rnd, 0.6, 0.18, 0.3, 0.012, 0.4, 2.0)
    return fade(fit(out, 3.4), 0, 0.3)


def LiftAppear(v, rnd):
    """The gravity lift switches on (alien technology): five glassy tones of D major light up from below, each two voices a
    hair apart; a shimmer of fine grains rising with them; the soft whum of the field taking hold underneath."""
    tones = []
    for k, hertz in enumerate((D4, A4, D5, FIS5, A5)):
        seconds = 0.75
        t = times(seconds)
        glass = sum(level * np.sin(2 * np.pi * hertz * r * c * t * (1 + 0.012 * np.exp(-t / 0.05) * -1)) * decay(seconds, h)
                    for r, level, h in ((1, 1, 0.12), (2.76, 0.22, 0.05), (5.4, 0.07, 0.02)) for c in (0.9975, 1.0028))
        tones.append((glass * np.clip(t / 0.006, 0, 1), -2.0 * k, 0.055 * k))
    seconds = 0.8
    dust = sweep(clicks(seconds, rnd, 900, 1.2), "band", glide(seconds, 1100, 5200, 0.8), 5)
    dust *= line(seconds, [(0, 0.2), (0.3, 1), (0.8, 0)], 1.4)
    field = osc(glide(seconds, 98, 196, 0.6), seconds) + 0.5 * osc(glide(seconds, 98.7, 197.5, 0.6), seconds, "tri") + 0.35 * osc(glide(seconds, 196, 392, 0.6), seconds)
    field *= line(seconds, [(0, 0), (0.07, 1), (0.3, 0.55), (0.8, 0)], 0.8)
    breath = sweep(noise(seconds, rnd, "pink"), "band", glide(seconds, 350, 2400), 1.8) * line(seconds, [(0, 0.3), (0.2, 1), (0.8, 0)], 1.3)
    out = mix((top(mix(*tones)), 0), (top(dust), -9), (top(field), -12), (top(breath), -13))
    return fade(reverb(out, rnd, 0.5, 0.18, 0.7, 0.012, 0.2)[:n_of(0.96)], 0, 0.4)
