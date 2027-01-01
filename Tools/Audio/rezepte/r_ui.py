"""Planet Harvest · sound recipes: interface and messages.

Hardware sounds are a rugged field device under the thumb: rubber keys, detents, sliding plates, never a mouse click and
never a computer beep. Musical cues are one family (voices in h_ui): felt mallet for small news, glass for wonder, soft
brass and drum for what the crew achieved. All in D major pentatonic; good news rises, refusals fall and are damped.
"""
from au_core import *
from rezepte.h_ui import *

# ------------------------------------------------------------------ keys, switches, plates


def UiClick(v, rnd):
    """Rubber key: thump of the finger, the dome under it snapping (recorded switch, dulled), the housing's answer,
    and the key coming back up a moment later."""
    down = hit(UI + ("switch17.wav", "switch11.wav", "switch22.wav")[v], 0.035, (-3, -1, -5)[v], 350, 4200)
    up = hit(UI + ("switch22.wav", "switch38.wav", "switch15.wav")[v], 0.022, (1, 2, -1)[v], 600, 4500)
    back = 0.040 + 0.006 * v
    return close(mix(at(rubber((205, 188, 222)[v], rnd, 0.009), -5), at(down, (-3, -1, -2)[v]), at(case(rnd, size=1.0 + 0.08 * v), -7),
                     at(up, -15, back), at(rubber(300, rnd, 0.004, 0.02), -18, back)), 0.085, 0.4, 7000)


def UiHover(v, rnd):
    """A fingertip brushing the key's edge: one tiny damped knock of the housing and a breath of rubber, no snap."""
    knock = modal(0.024, [((330, 375)[v], 0.0017, 1), ((640, 700)[v], 0.0012, 0.25)])
    brush = bandpass(noise(0.024, rnd), (1200, 1050)[v], q=0.8) * decay(0.024, 0.0022)
    return close(highpass(fit(mix(at(knock, 0), at(brush, -9)), 0.05), 160), 0.032, 0.5, 2200)


def UiBack(v, rnd):
    """The key beside it, bigger and lower: deeper thump, dull snap, then the plate seating with a second soft knock."""
    snap_ = hit(UI + "switch11.wav", 0.04, -7, 250, 3000)
    return close(mix(at(rubber(165, rnd, 0.013, 0.09), -3), at(snap_, -5), at(case(rnd, size=1.35, ring=0.012), -6),
                     at(rubber(140, rnd, 0.007, 0.05), -10, 0.042), at(case(rnd, size=1.6, ring=0.007), -13, 0.042)), 0.15, 0.6, 5500)


def UiTab(v, rnd):
    """A slider moved one place: short scrape along the guide, then the ball dropping into its notch."""
    scrape = slide(rnd, 0.05, (1100, 1500)[v], (2300, 2700)[v], peak=0.5)
    cloth = hit("kenney_rpg/OGG/handleSmallLeather2.ogg", 0.05, (3, 6)[v], 500, 5000)
    notch_ = hit(UI + ("switch10.wav", "switch20.wav")[v], 0.03, (-1, -3)[v], 500, 5000)
    return close(mix(at(scrape, -7), at(cloth, -13), at(notch_, -3, 0.045), at(rubber(250, rnd, 0.006, 0.04), -8, 0.045),
                     at(case(rnd, size=0.85), -9, 0.045)), 0.105, 0.35, 7000)


def UiStep(v, rnd):
    """Detent of a rotary knob: steel ball into a groove, two very short modes and the knob's body."""
    ball = modal(0.04, [((1180, 1290)[v], 0.0045, 1), ((2050, 2210)[v], 0.003, 0.55), (3300, 0.0016, 0.2)], strike=noise(0.0015, rnd))
    tick = hit(UI + ("switch38.wav", "switch15.wav")[v], 0.025, (-2, -4)[v], 500, 4500)
    return close(mix(at(ball, -5), at(tick, -4), at(rubber((290, 265)[v], rnd, 0.007, 0.05), -5)), 0.058, 0.45, 7000)


def _rocker(rnd, first, second, seconds=0.105):
    """Rocker switch: it leaves one rest and lands in the other; the two edges differ in pitch."""
    leave = mix(at(hit(UI + "switch17.wav", 0.03, first - 2, 350, 4500), -3), at(rubber(200 * 2 ** (first / 12), rnd, 0.007, 0.05), -6))
    land = mix(at(hit(UI + "switch22.wav", 0.04, second - 1, 350, 4800), -2), at(rubber(200 * 2 ** (second / 12), rnd, 0.010, 0.06), -4),
               at(modal(0.05, [(620 * 2 ** (second / 12), 0.011, 1), (1240 * 2 ** (second / 12), 0.006, 0.4)], strike=noise(0.002, rnd)), -4))
    return close(mix(at(leave, -5), at(land, 0, 0.042)), seconds, 0.35, 7000)


def UiToggleOn(v, rnd):
    """Rocker switch, second edge a fourth higher than the first."""
    return _rocker(rnd, -1, 4)


def UiToggleOff(v, rnd):
    """The same rocker back: second edge a fourth lower."""
    return _rocker(rnd, 2, -4)


def UiOpen(v, rnd):
    """Panel slides in: plate in its guide rising in pitch, a soft stop at the end, two faint damped bars D4 and A4."""
    stop = mix(at(rubber(190, rnd, 0.012), -3), at(case(rnd, size=1.2), -5), at(hit(UI + "switch24.wav", 0.03, -4, 300, 3500), -8))
    return close(mix(at(slide(rnd, 0.20, 500, 1900, 0.55), 0), at(rubber(230, rnd, 0.008), -10),
                     at(mallet("D4", rnd, 0.3, 0.35, 0.2), -9, 0.02), at(mallet("A4", rnd, 0.3, 0.45, 0.2), -7, 0.11),
                     at(stop, -4, 0.165)), 0.32, 0.4, 7000)


def UiClose(v, rnd):
    """Panel slides out: the scrape falls, A4 to D4, and the plate drops into its seat, lower than when it opened."""
    stop = mix(at(rubber(150, rnd, 0.015, 0.09), -2), at(case(rnd, size=1.5), -5), at(hit(UI + "switch11.wav", 0.03, -8, 250, 2800), -9))
    return close(mix(at(slide(rnd, 0.17, 1700, 420, 0.25), 0), at(mallet("A4", rnd, 0.3, 0.35, 0.2), -9, 0.0),
                     at(mallet("D4", rnd, 0.3, 0.4, 0.2), -7, 0.085), at(stop, -2, 0.14)), 0.28, 0.4, 6000)


def UiMapOpen(v, rnd):
    """The globe unfolds from a point: projector relay, air sweeping up, a fan of glass tones spreading from A4 to its
    fifth and octaves, a few sparks where the grid settles."""
    seconds = 0.6
    fan = np.zeros(n_of(seconds))
    for i, note in enumerate(("A4", "D5", "A5", "E6")):
        f = glide(seconds, hz("A4") * (1 + 0.01 * i), hz(note), curve=0.45)
        env = line(seconds, [(0, 0.0), (0.03 + 0.03 * i, 1), (0.25, 0.55), (seconds, 0)])
        fan += (osc(f * 1.002, seconds) + osc(f * 0.998, seconds, phase=0.2)) * env * (1, 0.8, 0.45, 0.2)[i]
    fan = tremolo(fan, 23, 0.25)
    return close(room(mix(at(hit(UI + "switch20.wav", 0.03, -2, 400, 4000), -9), at(rubber(180, rnd, 0.012), -9),
                          at(air(rnd, 0.5, 500, 4200, [(0, 0.1), (0.2, 1), (0.5, 0)]), -3), at(fan, -4),
                          at(sparkle(rnd, 0.22, 5), -12, 0.24)), rnd, 0.6, 0.15), seconds, 0.45, 9000)


def UiMapClose(v, rnd):
    """The hologram folds back: the glass fan falls together into one tone, air is drawn down, the projector's relay drops."""
    seconds = 0.5
    fan = np.zeros(n_of(seconds))
    for i, note in enumerate(("A4", "D5", "A5", "E6")):
        f = glide(seconds, hz(note), hz("D4") * (1 + 0.008 * i), curve=1.6)
        env = line(seconds, [(0, 0.0), (0.012, 1), (0.22, 0.5), (0.36, 0)])
        fan += (osc(f * 1.002, seconds) + osc(f * 0.998, seconds, phase=0.2)) * env * (1, 0.8, 0.45, 0.2)[i]
    fan = tremolo(fan, 23, 0.25)
    drop = mix(at(rubber(150, rnd, 0.014, 0.09), -2), at(case(rnd, size=1.4), -6), at(hit(UI + "switch22.wav", 0.03, -6, 300, 3000), -8))
    return close(room(mix(at(air(rnd, 0.36, 3600, 380, [(0, 0.5), (0.05, 1), (0.36, 0)]), -3), at(fan, -4), at(drop, -5, 0.30)),
                      rnd, 0.5, 0.12), seconds, 0.35, 8000)


def UiPause(v, rnd):
    """The world runs down: a warm fifth D3-A3-D4 sagging a tone while its top closes, a breath of falling air, a soft
    thump at the front like a hand laid on the device."""
    bed = pad(("D3", "A3", "D4"), rnd, 0.5, [(0, 0.25), (0.09, 1), (0.42, 0.0), (0.5, 0)], dark=1.1)
    bed = resample(bed, glide(0.5, 1.06, 0.9, curve=1.3))
    bed = sweep(bed, "low", glide(len(bed) / SR, 2600, 420), q=0.8)
    return close(mix(at(bed, 0), at(rubber(150, rnd, 0.022, 0.12), -11), at(air(rnd, 0.35, 1300, 350, [(0, 0.3), (0.06, 1), (0.35, 0)]), -9)), 0.40, 0.45, 5000)


def UiDenied(v, rnd):
    """The key does not go down: two taps on a blocked rubber key, the second lower, no snap, only the dull case."""
    def tap(tone, size):
        body = modal(0.09, [(tone, 0.010, 1), (tone * 1.52, 0.008, 0.6), (tone * 2.4, 0.006, 0.4)], strike=noise(0.003, rnd))
        return mix(at(rubber(tone * 0.8, rnd, 0.009, 0.08), -4), at(body, -1), at(case(rnd, size=size), -8))
    return close(mix(at(tap(295, 1.3), 1), at(tap(248, 1.5), 0, 0.085)), 0.27, 0.55, 2600)


# ------------------------------------------------------------------ messages


def ToastNotice(v, rnd):
    """One rounded note, A4 with its octave: felt mallet, and a drop-like scoop that makes it a blip and not a bell."""
    return close(room(mix(at(mallet("A4", rnd, 0.4, 0.45, 0.35, 0.14), 0), at(mallet("A5", rnd, 0.3, 0.35, 0.3, 0.14), -7),
                          at(rubber(220, rnd, 0.007, 0.05), -12)),
                      rnd, 0.4, 0.10), 0.33, 0.5, 7000)


def ToastDone(v, rnd):
    """Two felt mallet notes, a fourth up: A4, D5, each with its octave; the second rings on."""
    return close(room(mix(at(mallet("A4", rnd, 0.4, 0.4, 0.45), -2), at(mallet("A5", rnd, 0.3, 0.3, 0.3), -12),
                          at(mallet("D5", rnd, 0.5, 0.7, 0.5), 0, 0.105), at(mallet("D6", rnd, 0.4, 0.5, 0.3), -11, 0.105),
                          at(mallet("D4", rnd, 0.4, 0.5, 0.3), -9, 0.105)), rnd, 0.5, 0.12), 0.47, 0.5, 8000)


def ToastRefused(v, rnd):
    """The same bars with a hand on them, a fourth down: D4, A3, damped and dull, with the knock of the felt."""
    def damped(note):
        return mix(at(mallet(note, rnd, 0.25, 0.17, 0.3), 0), at(mallet(note[0] + str(int(note[1]) + 1), rnd, 0.25, 0.2, 0.2), -6), at(rubber(hz(note) / 2, rnd, 0.014, 0.1), -9))
    return close(room(mix(at(damped("D4"), 0), at(damped("A3"), 0, 0.115)), rnd, 0.3, 0.08, 0.2), 0.33, 0.4, 2600)


def ToastCelebrate(v, rnd):
    """Flourish of four: D5 F#5 A5 quickly, D6 held, mallet doubled by glass, a warm chord blooming under the last note."""
    layers = []
    for note, low, start, level in (("D5", "D4", 0, -4), ("F#5", "F#4", 0.085, -4), ("A5", "A4", 0.17, -3), ("D6", "D5", 0.285, 0)):
        last = note == "D6"
        layers += [at(mallet(note, rnd, 0.9, 1.3 if last else 0.6, 0.6), level, start), at(glass(note, rnd, 0.9, 1.2 if last else 0.6), level - 7, start),
                   at(mallet(low, rnd, 0.8, 1.0 if last else 0.5, 0.4), level - 5, start)]
    bloom = pad(("D4", "F#4", "A4"), rnd, 0.9, [(0, 0), (0.12, 1), (0.9, 0)])
    return close(room(mix(*layers, at(bloom, -7, 0.27), at(sparkle(rnd, 0.35, 6), -14, 0.33)), rnd, 0.9, 0.18), 1.2, 0.5, 9500)


def StageComplete(v, rnd):
    """The big reward: soft brass calls D4, A4, B4 and lands on D5 over a full D major chord. A drum under the first and
    the landing note, a bell (mallet and glass, three octaves) on the landing, a hall behind, sparks in the tail."""
    land = 0.60
    call = [("D4", "D3", 0.0, 0.25), ("A4", "D4", 0.24, 0.14), ("B4", "E4", 0.40, 0.22)]
    layers = []
    for high, low, start, length in call:
        layers += [at(brass(high, rnd, length, 0.03, 0.07, 1.6), -3, start), at(brass(low, rnd, length, 0.03, 0.07, 1.2), -7, start),
                   at(mallet(high, rnd, 0.5, 0.5, 0.6), -9, start)]
    for note, level in (("D5", 0), ("A4", -5), ("F#4", -5), ("D4", -6), ("A3", -9), ("D3", -11)):
        layers.append(at(brass(note, rnd, 1.45, 0.04, 1.0, 1.7), level, land))
    for note, level in (("D5", -8), ("A5", -11), ("D6", -9)):
        layers.append(at(glass(note, rnd, 1.6, 2.0), level, land))
    layers += [at(mallet("D5", rnd, 1.4, 1.8, 0.8), -6, land), at(drum("D3", rnd, 0.9), -10), at(drum("D3", rnd, 1.2, 1.4), -7, land - 0.01),
               at(pad(("D3", "A3", "F#4"), rnd, 1.7, [(0, 0), (0.25, 1), (1.7, 0)]), -9, land), at(sparkle(rnd, 0.9, 11, fall=0.5), -19, land + 0.12)]
    return close(shelf(room(mix(*layers), rnd, 1.6, 0.22, 0.5), 1300, 5), 2.5, 0.45, 10000)


def MaterialUnlocked(v, rnd):
    """Something new comes to light: glass arpeggio B4 D5 F#5 A5 up to an open E6, mallet giving each note a body,
    air rising behind it, then a tail of small sparks."""
    layers = []
    for i, note in enumerate(("B4", "D5", "F#5", "A5", "E6")):
        last = i == 4
        start = 0.095 * i
        layers += [at(glass(note, rnd, 1.1, 1.8 if last else 0.9, 7), -4 + i * 0.8, start), at(mallet(note, rnd, 0.8, 1.2 if last else 0.6, 0.4), -5 + i * 0.6, start)]
    layers += [at(mallet("D4", rnd, 0.9, 1.2, 0.3), -9), at(pad(("D4", "A4", "E5"), rnd, 1.1, [(0, 0), (0.3, 1), (1.1, 0)]), -9, 0.25),
               at(air(rnd, 0.9, 900, 4500, [(0, 0), (0.4, 1), (0.9, 0)]), -16), at(sparkle(rnd, 0.75, 16, fall=0.5), -5, 0.42)]
    return close(room(mix(*layers), rnd, 1.2, 0.2, 0.6), 1.5, 0.5, 10000)


def Credits(v, rnd):
    """A tally wheel counting up: soft coin-like ticks, each a cog click with a small bright bar on it, speeding up and
    ending on the highest."""
    notes = (("A5", "B5", "D6", "F#6"), ("B5", "D6", "E6", "F#6", "A6"))[v]
    gaps = ((0, 0.062, 0.118, 0.170), (0, 0.055, 0.103, 0.146, 0.186))[v]
    layers = []
    for i, (note, start) in enumerate(zip(notes, gaps)):
        last = i == len(notes) - 1
        cog = hit(UI + ("switch15.wav", "switch28.wav", "switch19.wav")[(i + v) % 3], 0.03, rnd.uniform(-3, -1), 600, 5000)
        layers += [at(cog, -5, start), at(rubber(330, rnd, 0.005, 0.03), -11, start),
                   at(glass(note, rnd, 0.4, 0.75 if last else 0.3), -3 if last else -6, start), at(mallet(note[:-1] + str(int(note[-1]) - 1), rnd, 0.3, 0.4 if last else 0.2, 0.3), -6, start)]
    return close(room(mix(*layers), rnd, 0.4, 0.09), 0.44, 0.45, 8500)


def Purchase(v, rnd):
    """The deal is stamped: a heavy hand stamp (latch, block, desk), its lever springing back, and out of the stroke a
    strummed chord D4 A4 D5 F#5 with a soft horn beneath."""
    stamp = mix(at(hit("kenney_rpg/OGG/metalLatch.ogg", 0.09, -5, 250, 4500), -5), at(hit("kenney_rpg/OGG/bookClose.ogg", 0.12, -1, 90, 3000), -2),
                at(rubber(125, rnd, 0.022, 0.13), -3), at(case(rnd, 0.1, 1.5, 0.016), -7))
    back = hit("kenney_rpg/OGG/metalClick.ogg", 0.05, -4, 500, 4500)
    layers = [at(stamp, 1.5), at(back, -12, 0.15)]
    for i, (note, level) in enumerate((("D4", -3), ("A4", -3), ("D5", -2), ("F#5", -2))):
        layers += [at(mallet(note, rnd, 0.9, 1.3, 0.5), level, 0.075 + 0.022 * i), at(glass(note, rnd, 0.8, 0.8), level - 10, 0.075 + 0.022 * i)]
    layers.append(at(brass("D4", rnd, 0.7, 0.07, 0.45, 0.7), -9, 0.08))
    layers.append(at(brass("A4", rnd, 0.7, 0.07, 0.45, 0.7), -10, 0.08))
    return close(room(mix(*layers), rnd, 0.8, 0.15), 1.0, 0.5, 9000)


def SkillBought(v, rnd):
    """Knowledge settling in: a glass run climbing two octaves of the pentatonic, blurred by the hall, a warm fifth and
    rising air under it, the last note left ringing."""
    layers = []
    run = ("D5", "E5", "F#5", "A5", "B5", "D6", "E6", "F#6", "A6")
    for i, note in enumerate(run):
        last = i == len(run) - 1
        layers += [at(glass(note, rnd, 0.8, 1.6 if last else 0.6, 8), -4 + (1 if last else 0), 0.052 * i),
                   at(mallet(note, rnd, 0.5, 0.45, 0.25), -6 - 0.8 * i, 0.052 * i)]
    layers += [at(mallet("D5", rnd, 0.8, 1.3, 0.3), -5, 0.052 * 8), at(mallet("A5", rnd, 0.8, 1.2, 0.3), -6, 0.052 * 8),
               at(pad(("D4", "A4", "D5"), rnd, 1.0, [(0, 0.1), (0.45, 1), (1.0, 0)]), -6), at(air(rnd, 0.8, 700, 5000, [(0, 0.05), (0.42, 1), (0.8, 0)]), -13)]
    return close(room(mix(*layers), rnd, 1.0, 0.2, 0.6), 1.2, 0.45, 10000)


def OnboardingStep(v, rnd):
    """The hook of a check mark: short F#4, long A4, soft bars with their octave, the pencil's two strokes barely there."""
    def stroke(length, a, b):
        return slide(rnd, length, a, b, 0.4, 0.5)
    return close(room(mix(at(mallet("F#4", rnd, 0.4, 0.3, 0.35), -3), at(mallet("F#5", rnd, 0.3, 0.3, 0.3), -8),
                          at(mallet("A4", rnd, 0.6, 0.7, 0.35), 0, 0.12), at(mallet("A5", rnd, 0.5, 0.7, 0.35), -5, 0.12), at(glass("A5", rnd, 0.5, 0.8), -14, 0.12),
                          at(stroke(0.05, 2600, 1700), -15), at(stroke(0.10, 1700, 3400), -14, 0.10)), rnd, 0.6, 0.13), 0.58, 0.5, 8000)


def Discovery(v, rnd):
    """A new land opens: A4, then E5 (an open fifth, not resolved), as mallet, glass and a far horn; a wide pad and wind
    swell through and leave."""
    layers = [at(pad(("D3", "A3", "E4", "A4"), rnd, 2.0, [(0, 0.05), (0.75, 1), (1.1, 0.8), (2.0, 0)], 1.5), -3),
              at(air(rnd, 1.9, 600, 2600, [(0, 0.1), (0.8, 1), (1.9, 0)], 0.7), -8)]
    for note, low, start, level in (("A4", "A3", 0.0, -3), ("E5", "E4", 0.42, 0)):
        layers += [at(mallet(note, rnd, 1.3, 1.7, 0.4), level - 1, start), at(glass(note, rnd, 1.3, 1.8), level - 6, start),
                   at(mallet(low, rnd, 1.2, 1.4, 0.3), level - 8, start), at(brass(note, rnd, 1.3 if start else 0.55, 0.12, 0.9 if start else 0.25, 0.6), level - 8, start)]
    layers.append(at(sparkle(rnd, 0.7, 6, fall=0.5), -20, 0.6))
    return close(room(mix(*layers), rnd, 1.8, 0.28, 0.5), 2.0, 0.45, 9000)


def Milestone(v, rnd):
    """A mark on the planet's quota: one low drum stroke, then horns rising a fifth, D4 to A4, with their octave and a bar."""
    layers = [at(drum("D3", rnd, 1.2, 1.5), -3), at(mallet("D3", rnd, 0.8, 1.0, 0.6), -9), at(drum("D3", rnd, 0.8, 1.0), -9, 0.37)]
    for note, low, start, length, level in (("D4", "D3", 0.10, 0.30, -3), ("A4", "A3", 0.38, 1.15, 0)):
        layers += [at(brass(note, rnd, length, 0.04, length * 0.55, 1.4), level, start), at(brass(low, rnd, length, 0.04, length * 0.55, 0.9), level - 5, start),
                   at(mallet(note, rnd, 0.9, 1.2, 0.6), level - 6, start), at(glass(note[0] + "5", rnd, 0.9, 1.0), level - 12, start)]
    layers.append(at(brass("D4", rnd, 1.1, 0.06, 0.7, 0.8), -6, 0.39))
    return close(shelf(room(mix(*layers), rnd, 1.4, 0.2, 0.4), 1100, 5), 1.75, 0.45, 9000)


def SaveDone(v, rnd):
    """A drive writes and parks: two soft seeks (arm tick, housing, a whisper of the platter), each carrying a quiet
    damped bar, D5 then A5."""
    layers = [at(air(rnd, 0.3, 1900, 1500, [(0, 0.4), (0.05, 1), (0.3, 0)], 1.4), -17)]
    for start, note, level in ((0, "D5", -2), (0.115, "A5", 0)):
        layers += [at(hit(UI + "switch19.wav", 0.03, -4, 500, 4500), level - 3, start), at(hit(UI + "switch28.wav", 0.02, -3, 700, 4500), level - 9, start + 0.016),
                   at(rubber(240, rnd, 0.007, 0.05), level - 7, start), at(case(rnd, size=0.9), level - 8, start), at(mallet(note, rnd, 0.35, 0.4, 0.25), level - 4, start + 0.004)]
    return close(room(mix(*layers), rnd, 0.35, 0.08), 0.38, 0.45, 7500)


def SaveFailed(v, rnd):
    """Low warning: a muted horn on A3 leaning down to F#3, bars damped with the hand on both notes, the drive arm
    knocking once and giving up."""
    layers = [at(hit(UI + "switch11.wav", 0.04, -9, 200, 2200), -10), at(rubber(140, rnd, 0.016, 0.1), -8)]
    for note, start, length in (("A3", 0.0, 0.2), ("F#3", 0.19, 0.36)):
        layers += [at(brass(note, rnd, length, 0.02, length * 0.6, 1.3), -1, start), at(mallet(note, rnd, 0.4, 0.4, 0.4), -4, start)]
    return close(room(mix(*layers), rnd, 0.5, 0.1, 0.2), 0.56, 0.4, 3000)


def _call(rnd, notes):
    """A whistle over the radio: three notes, ocarina-like (nearly a sine, with breath, scooped into
    each note), an octave above felt bars that carry the tune."""
    layers = []
    for i, note in enumerate(notes):
        last = i == len(notes) - 1
        length = 0.42 if last else 0.15
        t = times(length)
        f = 2 * hz(note) * 2 ** ((-60 * np.exp(-t / 0.015) + 9 * np.clip((t - 0.15) / 0.1, 0, 1) * np.sin(2 * np.pi * 5.5 * t)) / 1200)
        env = line(length, [(0, 0), (0.018, 1), (length * 0.5, 0.7), (length, 0)])
        whistle = (osc(f, length) + 0.12 * osc(f * 2, length) + 0.10 * osc(f * 3, length)) * env + bandpass(noise(length, rnd), hz(note) * 3, q=1.2) * env * 0.12
        start = 0.13 * i
        layers += [at(whistle, -6 if last else -8, start), at(mallet(note, rnd, 0.6, 0.9 if last else 0.45, 0.45), 1 if last else -1.5, start),
                   at(mallet(note[:-1] + str(int(note[-1]) - 1), rnd, 0.6, 0.8 if last else 0.4, 0.3), -8, start)]
    return close(room(mix(*layers), rnd, 0.8, 0.16), 0.9, 0.5, 8000)


def CrewJoin(v, rnd):
    """Someone arrives: the crew's call rising, F#4 A4 D5, whistle on felt bars."""
    return _call(rnd, ("F#4", "A4", "D5"))


def CrewLeave(v, rnd):
    """Someone goes: the same call backwards, D5 A4 F#4."""
    return _call(rnd, ("D5", "A4", "F#4"))


def UnlockCard(v, rnd):
    """A card lands in the row of news: a soft tick (thick card on felt), out of it one small glass bell on A5 with its octave
    and a felt bar below. Only octaves of one note, nothing above 8 kHz: the code raises it by up to five semitones (D6)."""
    tick = mix(at(modal(0.03, [(1250, 0.0035, 1), (2300, 0.0022, 0.5)], strike=noise(0.0015, rnd)), -4), at(rubber(270, rnd, 0.007, 0.05), -5),
               at(case(rnd, size=0.85, ring=0.007), -8))
    layers = [at(tick, -1), at(glass("A5", rnd, 0.5, 1.0, 4), -1, 0.006), at(glass("A6", rnd, 0.4, 0.9, 4), -5, 0.010),
              at(mallet("A4", rnd, 0.45, 0.45, 0.25), -10, 0.004)]
    return close(room(mix(*layers), rnd, 0.45, 0.10), 0.42, 0.6, 8000)


def LockOpen(v, rnd):
    """A small padlock gives way: the pin lifts (thin click), the bolt snaps back and the shackle jumps up against its stop
    (steel, short, a little lower than the pin), and three grains of glass, D6 F#6 A6, fly off it."""
    pin = modal(0.03, [(2150, 0.003, 1), (3480, 0.002, 0.5), (1240, 0.004, 0.4)], strike=noise(0.0012, rnd))
    bolt = modal(0.09, [(690, 0.008, 0.6), (1130, 0.011, 0.8), (1870, 0.010, 1), (2960, 0.007, 0.6), (4420, 0.005, 0.3)], strike=noise(0.0025, rnd))
    shackle = modal(0.16, [(1480, 0.020, 1), (2370, 0.015, 0.55), (3900, 0.009, 0.25)], strike=noise(0.0018, rnd))
    spring = slide(rnd, 0.035, 1500, 3200, 0.6, 0.5)
    layers = [at(pin, -7), at(spring, -12, 0.028), at(bolt, 0, 0.055), at(rubber(215, rnd, 0.010, 0.07), -11, 0.055), at(case(rnd, size=0.8), -10, 0.055),
              at(shackle, -5, 0.082)]
    for i, note in enumerate(("D6", "F#6", "A6")):
        layers.append(at(glass(note, rnd, 0.35, 0.40 + 0.12 * i), -8 - i, 0.115 + 0.042 * i))
    return close(room(mix(*layers), rnd, 0.4, 0.09), 0.48, 0.5, 8500)


def PlanetReveal(v, rnd):
    """The planet in the window. Out of silence an open fifth on D swells for six seconds, its lid opening like the light on
    the rim; a bowed glass on A5 joins halfway. At the crest the sun clears the edge: the high A6 stands clear above it, the
    F#5 turns the open fifth warm for the first time, and grains of light drift off. Then everything sinks back. No drum, no
    horn, no beat: wonder, not victory. Wide (stereo): the bed is two different choirs left and right."""
    seconds, crest = 9.6, 6.0
    t = times(seconds)

    def bed(notes, points, dark, low, high):
        opens = line(seconds, [(0, low), (crest, high), (seconds, low * 1.6)], curve=1.5)
        return stereo(*(sweep(pad(notes, rnd, seconds, points, dark), "low", opens, q=0.7) for _ in range(2)))

    def bowed(note, start, top, end, place):
        """Rim of a glass: nearly a sine, two glasses a hair apart, slow breath in the level, no stroke."""
        f = hz(note)
        tone = sum(a * np.sin(2 * np.pi * f * r * 2 ** (c / 1200) * t + rnd.uniform(0, 6.28)) for r, a in ((1, 1.0), (2.003, 0.10), (3.01, 0.03))
                   for c in (-2.2, 2.2))
        tone *= smooth_line([(start, 0), (top, 1), (end, 0)]) * (1 + 0.07 * np.sin(2 * np.pi * 3.6 * t))
        return pan(tone, place)

    def smooth_line(points):
        level = line(seconds, points)
        return level * level * (3 - 2 * level)

    deep = bed(("D2", "D3", "A3"), [(0, 0), (1.0, 0.24), (crest - 0.3, 1), (crest + 0.8, 0.85), (seconds, 0)], 1.5, 240, 1500)
    wide_ = bed(("D4", "A4", "E5"), [(0, 0), (2.0, 0.06), (crest, 1), (crest + 0.7, 0.8), (seconds, 0)], 1.4, 400, 3600)
    warm = bed(("F#4", "F#5", "D5"), [(0, 0), (crest - 1.0, 0), (crest + 0.3, 1), (crest + 1.2, 0.7), (seconds, 0)], 1.6, 700, 3000)
    wind = stereo(*(air(rnd, seconds, 300, 2600, [(0, 0), (crest, 1), (seconds - 0.8, 0)], 0.7) for _ in range(2)))
    light = pan(sparkle(rnd, 2.0, 11, ("A5", "D6", "E6", "F#6", "A6", "D7"), 0.9), np.linspace(-0.7, 0.7, n_of(2.4)))
    layers = [at(deep, -7), at(wide_, 0), at(warm, -4), at(wind, -15),
              at(bowed("A5", 2.4, crest - 0.4, seconds, -0.25), -5), at(bowed("A6", crest - 1.6, crest + 0.15, seconds - 0.4, 0.2), -3),
              at(pan(glass("D6", rnd, 2.5, 3.5), 0.1), -13, crest), at(light, -18, crest + 0.1)]
    x = lowpass(reverb(mix(*layers), rnd, 3.2, 0.30, 0.5, predelay=0.03, early=0.0, size=2.5), 9500)
    return fade(fit(x, 10.8), 0.05, 2.4)


def Achievement(v, rnd):
    """An entry in the log book: two warm notes rising a fourth, A4 to D5 (felt bars, soft horn, a third under the second), then
    the stamp comes down on it: rubber block, paper, desk, and a last small bell pressed out of the stroke."""
    layers = []
    for note, low, start, length, level in (("A4", "A3", 0.0, 0.26, -1.5), ("D5", "D4", 0.19, 0.85, 0)):
        layers += [at(mallet(note, rnd, 1.0, 1.4 if start else 0.8, 0.4), level, start), at(mallet(low, rnd, 0.9, 1.1 if start else 0.6, 0.3), level - 5, start),
                   at(brass(note, rnd, length, 0.05, length * 0.6, 0.8), level - 6, start), at(brass(low, rnd, length, 0.05, length * 0.6, 0.7), level - 8, start)]
    layers.append(at(mallet("F#4", rnd, 0.9, 1.1, 0.3), -8, 0.19))
    block = modal(0.12, [(118, 0.026, 1), (205, 0.020, 0.7), (372, 0.012, 0.45), (640, 0.007, 0.25)], strike=noise(0.005, rnd, "pink"))
    paper = bandpass(noise(0.05, rnd, "pink"), 1700, q=0.8) * decay(0.05, 0.008)
    stamp = mix(at(drive(normalize(block, 0), 1.6), -1), at(rubber(135, rnd, 0.020, 0.12), -3), at(paper, -6), at(case(rnd, 0.1, 1.4, 0.014), -6))
    layers += [at(stamp, 1, 0.50), at(rubber(230, rnd, 0.008, 0.05), -13, 0.61),
               at(glass("D6", rnd, 0.9, 1.3), -9, 0.505), at(glass("A5", rnd, 0.9, 1.1), -12, 0.505), at(mallet("D4", rnd, 0.8, 1.2, 0.3), -6, 0.505)]
    return close(shelf(room(mix(*layers), rnd, 0.9, 0.17), 900, 5), 1.35, 0.5, 8500)


# ------------------------------------------------------------------ title and lobby


def TitleStart(v, rnd):
    """The expedition is on: a heavy key goes down, a drum answers from below, then a low fifth swells and opens,
    wind rising with it, and a single high E over D is left in the air: not finished, just begun."""
    key = mix(at(rubber(130, rnd, 0.02, 0.12), -2), at(hit(UI + "switch16.wav", 0.05, -5, 250, 4000), -3), at(case(rnd, size=1.4, ring=0.014), -6))
    swell = [(0, 0.03), (0.95, 1), (1.15, 0.8), (1.95, 0)]
    bed = pad(("D3", "A3", "D4", "D3"), rnd, 1.95, swell, 0.8)
    bed = sweep(bed, "low", line(1.95, [(0, 300), (0.95, 3200), (1.95, 700)]), q=0.9)
    horn = brass("D3", rnd, 1.8, 0.85, 0.85, 0.9)
    return close(room(mix(at(key, -2), at(drum("D3", rnd, 1.0, 1.3), -6, 0.012), at(bed, 0, 0.03), at(horn, -5, 0.08),
                          at(brass("A3", rnd, 1.75, 0.85, 0.85, 0.9), -6, 0.1), at(air(rnd, 1.8, 350, 3000, swell, 0.8), -8),
                          at(glass("E5", rnd, 1.0, 1.6), -9, 0.95), at(mallet("A4", rnd, 1.0, 1.5, 0.4), -7, 0.95)), rnd, 1.6, 0.22, 0.4), 2.0, 0.4, 8500)


def TitleSlot(v, rnd):
    """A thick card set on the table: card slap (recorded book, tightened), its edge ticking, the wood below."""
    slap = hit("kenney_rpg/OGG/bookPlace3.ogg", 0.12, 2, 180, 4500)
    return close(mix(at(slap, -1), at(hit(UI + "switch30.wav", 0.03, -4, 500, 4500), -7), at(rubber(185, rnd, 0.014, 0.1), -6),
                     at(case(rnd, 0.1, 1.15, 0.013), -8)), 0.17, 0.5, 7000)


def TitleDelete(v, rnd):
    """A sheet torn through and let go: fibres ripping (paper recording in grains, plus crackle) with the band falling,
    then the scrap landing with a dull pat a third lower than the card."""
    seconds = 0.34
    paper = grains(source("rubberduck_100a/paper_03.ogg"), seconds, rnd, 0.022, 190, 3, 1.0)
    fibres = bandpass(clicks(seconds, rnd, glide(seconds, 900, 250)), 2200, q=0.8)
    rip = mix(at(paper, 0), at(fibres, -5))
    rip = sweep(rip, "low", glide(len(rip) / SR, 6500, 900, curve=0.8), q=0.8) * line(len(rip) / SR, [(0, 0.5), (0.05, 1), (0.2, 0.7), (seconds, 0)])
    pat = mix(at(hit("kenney_rpg/OGG/bookPlace1.ogg", 0.12, -4, 120, 2500), -2), at(rubber(135, rnd, 0.018, 0.12), -5))
    return close(room(mix(at(rip, 0), at(air(rnd, 0.4, 1500, 300, [(0, 0.2), (0.15, 1), (0.4, 0)]), -7), at(pat, -5, 0.31)), rnd, 0.4, 0.08, 0.3), 0.52, 0.35, 7500)


def LobbyConsole(v, rnd):
    """The console wakes: relay and key, the supply humming up, then three quick soft chirps D5 A5 D6 like lamps coming on."""
    layers = [at(hit(UI + "switch21.wav", 0.05, -3, 300, 4000), -5), at(rubber(170, rnd, 0.013), -6)]
    hum = partials(glide(0.5, 90, 146.8, curve=0.5), 0.5, [0.4, 1, 0.8, 0.6, 0.35, 0.25, 0.12, 0.08], 4, rnd) * line(0.5, [(0, 0.1), (0.15, 1), (0.5, 0)])
    layers.append(at(hum, -7))
    for i, (note, level) in enumerate((("D5", -4), ("A5", -4), ("D6", -3))):
        length = 0.07 if i < 2 else 0.2
        f = hz(note) * (1 - 0.14 * np.exp(-times(length) / 0.010))
        chirp = fm(f, 2.0, 0.9 * decay(length, 0.03), length) * fade(decay(length, 0.022 if i < 2 else 0.05), 0.004, length * 0.4)
        layers += [at(chirp, level, 0.10 + 0.075 * i), at(mallet(note, rnd, 0.3, 0.35, 0.3), level - 4, 0.10 + 0.075 * i)]
    return close(room(mix(*layers), rnd, 0.5, 0.11), 0.52, 0.45, 7500)


# ------------------------------------------------------------------ small things


def InventoryMove(v, rnd):
    """A small thing set down in a padded case: leather and cloth giving way, a soft low pat, the lining's rustle."""
    pat = hit(("kenney_rpg/OGG/dropLeather.ogg", "kenney_rpg/OGG/handleSmallLeather.ogg")[v], 0.085, (2, -2)[v], 150, 3500)
    rustle = hit(("kenney_rpg/OGG/handleSmallLeather2.ogg", "kenney_rpg/OGG/cloth4.ogg")[v], 0.09, (0, 3)[v], 500, 5000)
    return close(mix(at(pat, 0), at(rustle, -8, 0.012), at(rubber((190, 165)[v], rnd, 0.015, 0.1), -5), at(case(rnd, 0.08, (1.3, 1.1)[v]), -10)), 0.19, 0.7, 6000)


def CardPunch(v, rnd):
    """A conductor's punch through a bank card: jaws closing, the die breaking through (chop and latch), the chip dropping
    out, the spring opening the jaws."""
    die = mix(at(hit("kenney_rpg/OGG/chop.ogg", 0.09, -3, 250, 5000), -3), at(hit("kenney_rpg/OGG/metalLatch.ogg", 0.07, -2, 400, 5500), -3),
              at(rubber(160, rnd, 0.016, 0.1), -4))
    return close(room(mix(at(hit(UI + "switch24.wav", 0.03, -2, 400, 4500), -8), at(slide(rnd, 0.05, 900, 1800), -14), at(die, 0, 0.05),
                          at(hit(UI + "switch32.wav", 0.05, -1, 400, 5000), -8, 0.165), at(case(rnd, size=0.9), -12, 0.165),
                          at(modal(0.1, [(1480, 0.02, 1), (2290, 0.014, 0.5), (3650, 0.008, 0.3)], strike=noise(0.002, rnd)), -15, 0.17)), rnd, 0.3, 0.07), 0.32, 0.4, 7500)


def MinigameBlip(v, rnd):
    """Arcade cabinet: a square wave with a grace note an octave below, stepped down in level like an old sound chip,
    heard through a small speaker in a wooden box. A4, D5, A5."""
    note = ("A4", "D5", "A5")[v]
    seconds = 0.115
    f = np.where(times(seconds) < 0.016, hz(note) / 2, hz(note))
    tone = osc(f, seconds, "square", width=(0.5, 0.25, 0.375)[v])
    steps = np.floor(np.clip(1 - times(seconds) / 0.10, 0, 1) * 12) / 12
    tone = lowpass(tone * lowpass(steps, 500), 3800)
    sub = osc(hz(note) / 2, seconds, "tri") * decay(seconds, 0.02)
    box = convolve(tone, modal(0.03, [(480, 0.006, 1), (900, 0.004, 0.6)]))[:len(tone)]
    return close(mix(at(fade(tone, 0.001), 0), at(sub, -11), at(box, -8), at(hit(UI + "switch38.wav", 0.02, -3, 400, 4000), -16)), 0.12, 0.3, 6000)


def ProspectSign(v, rnd):
    """The probe answers: two soft counter ticks, the tube's short ping and the case around it, a hint of A5 in the second."""
    def tick(tone, level):
        ping = modal(0.09, [(tone, 0.011, 1), (tone * 1.74, 0.007, 0.5), (tone * 2.63, 0.004, 0.25)], strike=noise(0.0012, rnd))
        return mix(at(ping, level), at(bandpass(clicks(0.02, rnd, 700), 2300, q=1) * decay(0.02, 0.003), level - 5), at(rubber(300, rnd, 0.006, 0.04), level - 6),
                   at(case(rnd, size=0.8), level - 6))
    return close(room(mix(at(tick(880, 0), -1), at(tick(988, 0), 0, 0.095), at(mallet("A5", rnd, 0.25, 0.25, 0.2), -9, 0.097)), rnd, 0.35, 0.10), 0.26, 0.45, 6500)
