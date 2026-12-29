"""Hard-shell miner: rigid plates with broad soft bevels, each fixed to exactly one bone; between them a dark flexible body with
bellows at the joints. No cloth, no seams. Shares skeleton, gloves, meshing and motion with the other figures."""
import math

import numpy as np

import figur as K
import sdf as S
import stoffe as M
from figur import ANKLE, ELBOW, HEAD_C, HIP, KNEE, SHOULDER, WRIST, HELMET, mirrored, trunk
from sdf import V, ease, keys, smax, smin
from wesen import P

DARK = "#4E4441"


def materials():
    paint = dict(bare="#6E6460", mark=P.mark)
    light = dict(bare="#7D7068", mark="#94785A")
    dark = dict(bare="#83766D", mark="#8A7D73")
    return {
        "plate": M.worn("Panzer_Farbe", P.suit, **paint), "shade": M.worn("Panzer_Farbe_dunkel", P.second, **paint),
        "helmet": M.worn("Helm_Farbe", P.suit, **paint, amount=1.15),
        "pad": M.worn("Platte_hell", M.CREAM, **light, amount=1.1), "trim": M.worn("Platte_hell_Helm", M.CREAM, **light, chips=.55),
        "sole": M.worn("Sohle", "#D6B68B", **light, chips=1.2, amount=.8, dust=1.3),
        "leather": M.worn("Dunkel", DARK, **dark, chips=.7, amount=.7), "boot": M.worn("Stiefel", "#544A46", **dark, chips=.8, dust=1.2),
        "glove": M.worn("Handschuh", "#544A46", **dark, chips=.5, amount=.5, dust=0), "joint": M.plain("Gelenk", "#3A3230", 0),
        "rubber": M.plain("Gummi_dunkel", "#2B2624", 0), "steel": M.metal("Stahl", "#B8AE9F", .2, .4),
        "dark_steel": M.metal("Stahl_dunkel", "#4A4441", .2, .4),
        "glass": M.glass("Visier_Glas"), "window": M.glass("Behaelter_Glas", "#9FD8E6", .06, False), "lens": M.glass("Lampe_Glas", "#FFF4DA", .08, False),
        "display": M.display("Gesicht_Anzeige", M.face_image()), "lamp": M.glow("Lampe_Licht", "#FFF1B8", 1.2),
        "led": M.glow("Anzeige_Licht", M.GLOW, 1.1), "tinted": M.plain("Brillenglas", "#2F8F63", .30, .45, 0), "ore": M.plain("Erz", "#A4603A", 0),
    }


# ------------------------------------------------------------------ plates
def shaft(p, a, b, t0, t1, profile, n=8, flat=(1, 1), k=.024, end=.014, turn=.5):
    """A plate around a limb: `n` broad faces that run softly into each other, from t0 to t1 metres along a -> b."""
    axis = (b - a) / np.linalg.norm(b - a)
    q = (p - a) @ S.frame(axis, (0, 1, 0)).T
    r = keys(q[:, 2], profile)
    d = np.full(len(p), -1e9)
    for i in range(n):
        w = (i + turn) * 2 * math.pi / n
        d = smax(d, q[:, 0] / flat[0] * math.cos(w) + q[:, 1] / flat[1] * math.sin(w) - r, k)
    return smax(d, np.maximum(t0 - q[:, 2], q[:, 2] - t1), end)


def span(*pts):
    pts = np.array(pts)
    return pts.min(axis=0) - .16, pts.max(axis=0) + .16


def chest_form(p, grow=0.0):
    """The torso with flat front, flanks and slanted corners."""
    q = mirrored(p)
    d = trunk(q, grow)
    z = q[:, 2]
    slant = (q[:, 0] * .72 + np.abs(q[:, 1]) * .69) - keys(z, ((.80, .196), (1.0, .188), (1.24, .232), (1.40, .190))) - grow
    d = smax(d, slant, .014)
    front = np.abs(q[:, 1] - .004) - keys(z, ((.80, .150), (1.0, .137), (1.20, .160), (1.40, .122))) - grow
    return smax(d, front, .014)


def body(F):
    """The flexible part: slim, dark, bellows at shoulder, elbow, waist, hip, knee and ankle."""
    wave = lambda x, c, r, pitch: .0055 * np.cos((x - c) * 2 * math.pi / pitch) * ease((r - np.abs(x - c)) / .02)

    def inner(p):
        q = mirrored(p)
        da, sa = S.chain(q, [SHOULDER, ELBOW, WRIST])
        dl, sl = S.chain(q, [HIP, KNEE, ANKLE])
        la, ll = np.linalg.norm(ELBOW - SHOULDER), np.linalg.norm(KNEE - HIP)
        along = (q - ELBOW) @ ((WRIST - ELBOW) / np.linalg.norm(WRIST - ELBOW))
        da = smax(da - .060, along - .165 - 9 * (q[:, 2] > 1.15), .006) + .020 * ease(1 - np.abs(sa - la) / .07)
        dl = dl - keys(sl, ((0, .098), (.15, .088), (ll, .082), (.45, .080), (.62, .078))) + .022 * ease(1 - np.abs(sl - ll) / .09) - wave(sl, .60, .05, .024)
        dt = trunk(q, -.016) - wave(q[:, 2], 1.045, .055, .026)
        dl = smax(dl, -(q[:, 0] - .003), .010)
        return smin(smin(dt, dl, .035), da, .030)
    p, f = S.surface(inner, (-.46, -.21, .11), (.46, .21, 1.46), .0062 * F.fine, 3)
    F.finish("Anzug", p, f, "joint", K.laplace(K.body_weights(p), f, len(p), 8), {})


def torso(F):
    lo, hi = V(-.30, -.24, .70), V(.30, .24, 1.47)
    ball = lambda p, r: np.linalg.norm(mirrored(p) - SHOULDER - V(.004, 0, 0), axis=1) - r
    channel = lambda p: np.maximum(np.abs(p[:, 0]) - .058, -p[:, 1])

    def breast(p):
        z = p[:, 2]
        d = smax(chest_form(p, .012), np.maximum(1.075 - z, z - 1.405), .020)
        d = smax(d, -ball(p, .100), .012)
        return smax(d, -np.maximum(channel(p), -.0 - chest_form(p, -.004)), .008)
    F.add("Brustpanzer", breast, lo, hi, .0052, "plate", "Chest")
    middle = lambda p: S.shell(smax(np.abs(p[:, 0]) - .053, np.maximum(1.085 - p[:, 2], p[:, 2] - 1.20), .012) + 9 * (p[:, 1] < 0), chest_form(p), .004, .009, .009)
    F.add("Brustmitte", middle, lo, hi, .0046, "leather", "Chest")
    belly = lambda p: smax(chest_form(p, .001), np.abs(p[:, 2] - 1.052) - .030, .014)
    F.add("Bauchpanzer", belly, lo, hi, .0052, "shade", "Spine")
    centre = lambda p: S.shell(np.maximum(np.abs(p[:, 0]) - .052, np.abs(p[:, 2] - 1.052) - .026) + 9 * (p[:, 1] < 0), chest_form(p), .002, .008, .008)
    F.add("Bauchmitte", centre, lo, hi, .0046, "leather", "Spine")

    # pelvis: painted sides, dark middle front and back
    wedge = lambda p: np.abs(p[:, 0]) - keys(p[:, 2], ((.72, .030), (.80, .050), (.90, .060), (1.0, .060)))
    hips = lambda p: smax(smax(chest_form(p, .010), np.maximum(.845 - p[:, 2], p[:, 2] - 1.005), .018), .008 - wedge(p), .010)
    F.add("Hueftpanzer", hips, lo, hi, .0052, "plate", "Hips")
    crotch = lambda p: smax(smax(chest_form(p, .004), wedge(p), .008), np.maximum(.758 - p[:, 2], p[:, 2] - 1.0), .022)
    F.add("Schrittplatte", crotch, lo, hi, .0050, "leather", "Hips")

    # belt
    level = 1.000
    F.add("Guertel", lambda p: S.shell(np.abs(p[:, 2] - level) - .028, chest_form(p, .010), .008, .010, .009), lo, hi, .0048, "leather", "Hips")
    y = .150
    F.add("Schnalle", lambda p: smax(S.box(p, V(0, y + .022, level), (.050, .016, .039), .012),
                                     -np.maximum(np.abs(np.abs(p[:, 0]) - .028) - .003, y + .033 - p[:, 1]), .003), V(-.07, y - .02, level - .06),
          V(.07, y + .06, level + .06), .0032, "pad", "Hips")
    out = V(.90, .44, 0) / np.linalg.norm([.90, .44])
    R = S.frame((0, 0, 1), out)
    c = V(.186, .076, .962) + out * .030
    pouch = lambda p: S.box(p, c, (.048, .036, .064), .018, R)

    top = c + V(0, 0, .042)
    lid = lambda p: S.box(p, top, (.054, .042, .026), .014, R)
    F.add("Tasche", pouch, c - .12, c + .12, .0044, "leather", "Hips", both=True)
    F.add("Taschendeckel", lid, c - .12, c + .12, .0038, "joint", "Hips", both=True)

    # harness, bright plates on top of the shoulders, breast plate
    outer = lambda p: chest_form(p, .012)

    def rails(p):
        front = K.strap_line(p, [(.120, 1.44), (.122, 1.33), (.128, 1.20), (.150, 1.09)], .031)
        rear = K.strap_line(p, [(.120, 1.44), (.118, 1.10)], .031)
        d = np.where(p[:, 1] > -.01, front, rear)
        return smax(S.shell(d, outer(p), .008, .0115, .010), -ball(p, .097), .006)
    F.add("Tragegestell", rails, lo, hi, .0050, "leather", "Chest")
    top = V(.163, -.006, 1.400)
    way = V(.42, 0, .91) / np.linalg.norm([.42, .91])
    Rt = S.frame(way, (0, 1, 0))

    def pad(p):
        q = (p - top) @ Rt.T
        shape = S.polygon(q[:, 0], q[:, 1], [(-.046, .070), (-.022, .096), (.030, .096), (.054, .066), (.054, -.066), (.030, -.096), (-.022, -.096), (-.046, -.070)], .008)
        return smax(shape, np.abs(q[:, 2] + 2.6 * q[:, 1] ** 2 + 1.6 * q[:, 0] ** 2) - .0165, .012)
    F.add("Schulterplatte", pad, top - .15, top + .15, .0042, "pad", "Chest", both=True)
    main = [(-.104, 1.292), (.104, 1.292), (.122, 1.250), (.072, 1.165), (-.072, 1.165), (-.122, 1.250)]
    if "armour" in P.gear:  # deeper plate, down to the stomach
        main = [(-.104, 1.300), (.104, 1.300), (.134, 1.250), (.120, 1.190), (.078, 1.148), (-.078, 1.148), (-.120, 1.190), (-.134, 1.250)]
    tabs = [(.112, 1.322), (.160, 1.330), (.176, 1.290), (.150, 1.248), (.118, 1.262)]

    def shield(p):
        a = S.polygon(p[:, 0], p[:, 2], main, .006)
        b = S.polygon(np.abs(p[:, 0]), p[:, 2], tabs, .006)
        one = S.shell(a + 9 * (p[:, 1] < 0), outer(p), .024, .0155, .014)
        two = S.shell(b + 9 * (p[:, 1] < 0), outer(p), .024, .0120, .011)
        d = np.minimum(one, two)
        hole = np.hypot(np.abs(p[:, 0]) - .066, p[:, 2] - 1.262) - .0105
        return smax(d, -np.maximum(hole, .033 - outer(p)), .003)
    F.add("Brustschild", shield, V(-.21, 0, 1.08), V(.21, .27, 1.37), .0040, "pad", "Chest")

    ring = lambda p: smax(np.abs(np.hypot(p[:, 0], p[:, 1] - .004) - .150 + .35 * (p[:, 2] - 1.42)) - .016, np.abs(p[:, 2] - 1.425 + .10 * p[:, 1]) - .024, .012)
    F.add("Halskragen", ring, V(-.21, -.21, 1.36), V(.21, .21, 1.49), .0046, "pad", "Chest")


def ball(F, name, centre, axis, r, bone):
    """Smooth ball joint with rings: hides the skin where it folds and looks the same at every bend."""
    def form(p):
        q = p - centre
        d = np.linalg.norm(q, axis=1)
        return d - r - .0030 * np.cos((q @ axis) * 2 * math.pi / .026)
    F.add(name, form, centre - r - .03, centre + r + .03, .0040, "joint", bone, both=True)


def rings(F, d, lo, hi):
    """Forearm of the red miner: two fat rings around a slim shell."""
    fore = lambda p: shaft(p, ELBOW, WRIST, .030, .172, ((.03, .074), (.06, .084), (.12, .090), (.19, .078)), k=.011)
    F.add("Unterarm", fore, lo, hi, .0048, "shade", "LowerArm_*", both=True)
    pair = lambda p: np.minimum(S.disc(p, ELBOW + d * .076, d, .103, .0245, .0225), S.disc(p, ELBOW + d * .126, d, .101, .0245, .0225))
    F.add("Armringe", pair, lo, hi, .0046, "plate", "LowerArm_*", both=True)


def armour(F, cap):
    """Big screwed plates on the shoulder caps: the strong miner."""
    way = V(.80, .05, .60) / np.linalg.norm([.80, .05, .60])
    c = SHOULDER + V(.004, 0, .008)
    R = S.frame(way, (0, 1, 0))
    form = np.array([(-.066, .058), (-.044, .084), (.044, .084), (.072, .054), (.072, -.054), (.044, -.084), (-.044, -.084), (-.066, -.058)])
    lo, hi = c - .17, c + .19

    def cover(p, grow):
        q = (p - c) @ R.T
        return smax(S.polygon(q[:, 0], q[:, 1], form * grow, .008), .03 - q[:, 2], .01)

    def plate(p):
        q = (p - c) @ R.T
        height = q[:, 2] - .118 + 1.5 * q[:, 0] ** 2 + 2.2 * q[:, 1] ** 2
        d = smax(cover(p, 1.0), np.abs(height) - .016, .013)
        hole = np.hypot(np.abs(q[:, 0] - .003) - .040, np.abs(q[:, 1]) - .050) - .0088
        return smax(d, -np.maximum(hole, .010 - height), .003)

    def under(p):
        q = (p - c) @ R.T
        return smax(cover(p, 1.10), np.abs(q[:, 2] - .092 + 1.5 * q[:, 0] ** 2 + 2.2 * q[:, 1] ** 2) - .018, .010)
    F.add("Armpolster", under, lo, hi, .0044, "leather", "UpperArm_*", both=True)
    F.add("Armplatte", plate, lo, hi, .0038, "pad", "UpperArm_*", both=True)


def arms(F):
    ball(F, "Ellbogen", ELBOW, (WRIST - ELBOW) / np.linalg.norm(WRIST - ELBOW), .068, "LowerArm_*")
    lo, hi = span(SHOULDER, ELBOW)
    cap = lambda p: shaft(p, SHOULDER, ELBOW, -.080, .078, ((-.085, .058), (-.045, .090), (.01, .102), (.05, .102), (.09, .097)), k=.012, end=.018)
    F.add("Schulterkappe", cap, lo, hi, .0050, "plate", "UpperArm_*", both=True)
    if "armour" in P.gear:
        armour(F, cap)
    upper = lambda p: shaft(p, SHOULDER, ELBOW, .05, .176, ((.05, .088), (.10, .090), (.15, .085), (.18, .078)), k=.011, end=.012)
    F.add("Oberarm", upper, lo, hi, .0048, "shade", "UpperArm_*", both=True)
    lo, hi = span(ELBOW, WRIST)
    d = (WRIST - ELBOW) / np.linalg.norm(WRIST - ELBOW)
    if "rings" not in P.gear:  # one smooth bulging shell
        fore = lambda p: shaft(p, ELBOW, WRIST, .036, .176, ((.03, .076), (.07, .092), (.12, .098), (.18, .080)), k=.012)
        F.add("Unterarm", fore, lo, hi, .0048, "plate", "LowerArm_*", both=True)
    else:
        rings(F, d, lo, hi)
    cuff = lambda p: smax(S.disc(p, ELBOW + d * .186, d, .090, .026, .011), .050 - np.linalg.norm(np.cross(p - ELBOW, d), axis=1), .006)
    F.add("Manschette", cuff, lo, hi, .0042, "pad", "LowerArm_*", both=True)
    K.glove(F)


def legs(F):
    ball(F, "Kniegelenk", KNEE, (ANKLE - KNEE) / np.linalg.norm(ANKLE - KNEE), .090, "Knee_*")
    lo, hi = span(HIP, KNEE)
    thigh = lambda p: smax(shaft(p, HIP, KNEE, -.055, .248, ((-.06, .092), (-.01, .114), (.05, .122), (.12, .124), (.19, .121), (.25, .110)), k=.013, end=.016),
                           .020 - p[:, 0], .016)
    F.add("Oberschenkel", thigh, lo, hi, .0052, "plate", "UpperLeg_*", both=True)
    lo, hi = span(KNEE, ANKLE)
    shin = lambda p: shaft(p, KNEE, ANKLE, .040, .196, ((.04, .098), (.08, .112), (.135, .130), (.165, .127), (.20, .106)), k=.013, end=.013)
    F.add("Schienbein", shin, lo, hi, .0050, "plate", "LowerLeg_*", both=True)
    gaiter = lambda p: np.minimum(shaft(p, KNEE, ANKLE, .186, .262, ((.18, .110), (.27, .110)), k=.034, end=.012),
                                  shaft(p, KNEE, ANKLE, .24, .300, ((.24, .098), (.30, .096)), k=.034, end=.010))
    F.add("Stiefelschaft", gaiter, lo, hi, .0050, "boot", "LowerLeg_*", both=True)
    axis = (ANKLE - KNEE) / np.linalg.norm(ANKLE - KNEE)
    way = V(.45, .89, 0)
    c = KNEE + axis * .224 + way * .108
    F.add("Schaftplatte", lambda p: S.box(p, c, (.034, .013, .019), .008, S.frame((0, 0, 1), way)), c - .06, c + .06, .0034, "pad", "LowerLeg_*", both=True)

    # knee cap on its own bone, which turns half as far as the knee
    k = KNEE + V(.002, .098, .012)
    form = [(-.050, .084), (.050, .084), (.078, .052), (.078, -.046), (.046, -.084), (-.046, -.084), (-.078, -.046), (-.078, .052)]

    def cap(p):
        q = p - k
        bow = 2.4 * q[:, 0] ** 2 + 1.8 * q[:, 2] ** 2
        d = smax(S.polygon(q[:, 0], q[:, 2], form, .006), np.abs(q[:, 1] - .012 + bow) - .024, .018)
        hole = np.hypot(np.abs(q[:, 0]) - .050, np.abs(q[:, 2]) - .050) - .0085
        return smax(d, -np.maximum(hole, .028 - q[:, 1] - bow), .003)
    F.add("Kniescheibe", cap, k - .13, k + .13, .0040, "pad", "Knee_*", both=True)
    under = lambda p: smax(S.polygon((p - k)[:, 0], (p - k)[:, 2], np.array(form) * 1.08, .006), np.abs((p - k)[:, 1] + .020 + 2.4 * (p - k)[:, 0] ** 2) - .024, .014)
    F.add("Kniepolster", under, k - .13, k + .13, .0046, "joint", "Knee_*", both=True)


def boots(F):
    w = lambda p: {"Toe_*": ease((p[:, 1] - K.BALL[1]) / .05 + .5) * ease((.19 - p[:, 2]) / .04),
                   "Foot_*": 1 - ease((p[:, 1] - K.BALL[1]) / .05 + .5) * ease((.19 - p[:, 2]) / .04)}
    lo, hi = V(.05, -.18, -.01), V(.34, .33, .30)

    def upper(p):
        z = p[:, 2]
        top = keys(p[:, 1], ((-.14, .170), (0, .186), (.07, .184), (.14, .172), (.21, .156), (.28, .128)))
        vamp = smax(K.foot_plan(p, .000), z - top, .048)
        d = smin(vamp, S.rod(p, V(.190, -.035, .10), ANKLE + V(.002, -.004, .070), .084, .084), .030)
        return smax(smax(d, .050 - z, .006), z - .232, .012)
    F.add("Stiefel", upper, lo, hi, .0050, "boot", w, both=True, scale=K.BOOT)

    def sole(p):
        x, y, z = p[:, 0] - K.BALL[0], p[:, 1], p[:, 2]
        edge = .086 + .012 * ease((y - .10) / .03) + .010 * ease((-.03 - y) / .03)  # raised toe and heel
        plan = K.foot_plan(p, .017)
        d = smax(plan, np.maximum(-z, z - edge), .012)
        arch = np.maximum(np.abs(y - .012) - .040 - .3 * (.03 - z), z - .026)
        cuts = np.minimum(np.abs(np.abs(y - .012) - .092), np.abs(np.abs(y - .012) - .190)) - .0065
        front = np.maximum(np.abs(np.abs(x) - .040) - .0065, .19 - np.abs(y - .05))
        notch = np.maximum(np.maximum(np.minimum(cuts, front), z - .030), -.026 - plan)
        return smax(smax(d, -arch, .008), -notch, .004)
    F.add("Sohle", sole, lo, hi - V(0, 0, .14), .0046, "sole", w, both=True, scale=K.BOOT)


def neck(F):
    nape = lambda p: smax(np.abs(np.hypot(p[:, 0], (p[:, 1] - .004)) - .158) - .030, np.abs(p[:, 2] - 1.482) - .040, .018)
    F.add("Nacken", nape, V(-.22, -.22, 1.42), V(.22, .22, 1.55), .0052, "leather", "Head", scale=HELMET)


def helmet(F):
    """Miner's cap with a peak over a black glass face, two lamps, big ear cups and a bright chin guard."""
    skull = lambda p: S.ellipsoid(p, HEAD_C, K.HEAD_R)
    lo, hi = HEAD_C - K.HEAD_R - .09, HEAD_C + K.HEAD_R + V(.09, .17, .09)
    brim = K.brim
    on = dict(scale=HELMET)

    def shell(p):
        d = smax(np.abs(skull(p) + .008) - .012, -(brim(p) - .010), .008)
        return smax(d, 1.462 + .05 * ease(-p[:, 1] / .2) - p[:, 2], .010)
    F.add("Helm", shell, lo, hi, .0052, "helmet", "Head", **on)
    edge = lambda p: keys(p[:, 1], ((-.32, 1.555), (-.20, 1.570), (-.115, 1.690), (-.04, 1.728), (.10, 1.738), (.30, 1.745)))
    cap = lambda p: S.shell((edge(p) - p[:, 2]) * .85, skull(p), .014, .0165, .016)
    F.add("Kappe", cap, lo, hi, .0050, "helmet", "Head", **on)

    def peak(p):
        x, y, z = p.T
        plan = S.ellipsoid(np.column_stack([x, y, np.zeros(len(p))]), V(0, .050, 0), (.272, .352, 9.0))
        level = 1.762 - 1.15 * x * x - .16 * np.maximum(y - .20, 0)
        thick = .0150 - .004 * ease((y - .22) / .16)
        return smax(smax(plan, np.abs(z - level) - thick, .013), np.maximum(-.01 - y, -skull(p) - .03), .012)
    F.add("Schirm", peak, lo, hi, .0046, "helmet", "Head", **on)

    # band over the crown between two ribs
    over = lambda p: np.where(p[:, 1] > .02, 1.80 - p[:, 2], 1.735 - p[:, 2])
    band = lambda p: S.shell(smax(np.abs(p[:, 0]) - .054, over(p), .014), skull(p), .038, .0140, .012)
    F.add("Helmstreifen", band, lo, hi, .0046, "trim", "Head", **on)
    ribs = lambda p: S.shell(smax(np.abs(np.abs(p[:, 0]) - .068) - .011, over(p) + .012, .008), skull(p), .032, .0130, .009)
    F.add("Helmrippen", ribs, lo, hi, .0044, "helmet", "Head", **on)
    bed = lambda p: S.shell(smax(np.abs(p[:, 0]) - .064, over(p) + .004, .008), skull(p), .026, .0100, .006)
    F.add("Helmbett", bed, lo, hi, .0050, "rubber", "Head", **on)

    rim = lambda p: smin(np.hypot(brim(p) - .004, skull(p) - .001) - .0115, np.hypot(brim(p) - .012, skull(p) + .003) - .007, .006)
    F.add("Visierdichtung", rim, lo, hi, .0042, "rubber", "Head", **on)
    guard = lambda p: S.shell(smax(np.abs(brim(p) - .036) - .027, p[:, 2] - 1.500 - .30 * np.abs(p[:, 0]), .012), skull(p), .012, .0165, .014)
    F.add("Kinnschutz", guard, lo, hi, .0044, "trim", "Head", **on)
    K.face(F)
    inner = lambda p: smax(np.abs(S.ellipsoid(p, HEAD_C, K.HEAD_R - .034)) - .006, np.maximum(-K.visor(p, -.002), 1.45 - p[:, 2]), .004)
    F.add("Helmfutter", inner, lo, hi, .0080, "rubber", "Head", **on)
    c = V(.268, -.012, 1.606)
    cup = lambda p: S.disc(p, c + V(.018, 0, 0), (1, 0, 0), .098, .036, .026)

    def shape(p):
        return smax(cup(p), -S.ring(p, c + V(.058, 0, 0), (1, 0, 0), .076, .004), .004)
    F.add("Ohrmuschel", shape, c - .13, c + .13, .0044, "trim", "Head", both=True, **on)
    F.add("Ohrpolster", lambda p: S.disc(p, c + V(-.020, 0, 0), (1, 0, 0), .104, .016, .010), c - .13, c + .13, .0046, "rubber", "Head", both=True, **on)

    axis = V(.10, .99, .06) / np.linalg.norm([.10, .99, .06])
    m = V(.228, .228, 1.858)
    a, b = m - .19, m + .13
    housing = lambda p: smax(smin(S.disc(p, m, axis, .068, .034, .014), S.disc(p, m - axis * .080, axis, .058, .080, .024), .012),
                             -S.disc(p, m + axis * .036, axis, .049, .022, .004), .005)
    F.add("Lampengehaeuse", housing, a, b, .0042, "helmet", "Head", both=True, **on)
    F.add("Lampenring", lambda p: S.ring(p, m + axis * .028, axis, .0490, .0065), a, b, .0034, "dark_steel", "Head", both=True, **on)
    F.add("Lampenlicht", lambda p: S.disc(p, m + axis * .020, axis, .048, .006, .003), a, b, .0036, "lamp", "Head", both=True, **on)
    g = m + axis * .027
    F.add("Lampenglas", lambda p: smax(np.linalg.norm(p - (g - axis * .060), axis=1) - .076, -((p - g) @ axis), .003), a, b, .0036, "lens", "Head", both=True, **on)


# ------------------------------------------------------------------ one bold mark on every helmet
def lamp(F, name, m, axis, r, deep, shell="dark_steel", both=False):
    """Work light: housing, bright ring, glowing disc, bulging lens."""
    lo, hi = m - r - deep - .03, m + r + deep + .03
    body = lambda p: smax(smin(S.disc(p, m, axis, r, deep, .012), S.disc(p, m - axis * deep, axis, r * .80, deep * .9, .016), .012),
                          -S.disc(p, m + axis * deep, axis, r * .78, .016, .004), .004)
    F.add(name + "_Gehaeuse", body, lo, hi, .0040, shell, "Head", both=both, scale=HELMET)
    F.add(name + "_Ring", lambda p: S.ring(p, m + axis * deep, axis, r * .86, r * .085 + .002), lo, hi, .0034, "steel", "Head", both=both, scale=HELMET)
    F.add(name + "_Licht", lambda p: S.disc(p, m + axis * (deep - .013), axis, r * .78, .004, .002), lo, hi, .0034, "lamp", "Head", both=both, scale=HELMET)
    q, R = m + axis * (deep - .006), r * 1.35
    bow = (R * R - (r * .78) ** 2) ** .5
    F.add(name + "_Glas", lambda p: smax(np.linalg.norm(p - (q - axis * bow), axis=1) - R, -((p - q) @ axis), .003), lo, hi, .0028, "lens", "Head", both=both, scale=HELMET)


def headlamp(F):
    """Orange, the pitman: an oversized lamp behind a guard, ribs over the crown, the battery at the back."""
    skull = lambda p: S.ellipsoid(p, HEAD_C, K.HEAD_R)
    lo, hi = HEAD_C - .36, HEAD_C + .36
    axis = V(0, .965, .26) / np.linalg.norm([.965, .26])
    m = V(0, .238, 1.956)
    lamp(F, "Grubenlampe", m, axis, .090, .036)
    up = np.cross(V(1, 0, 0), axis)
    f = m + axis * .058
    guard = lambda p: np.min([S.chain(p, [m + e + up * .086 + axis * .010, f + e + up * .066, f + e - up * .066, m + e - up * .086 + axis * .010])[0] for e in (V(-.034, 0, 0), V(.034, 0, 0))], axis=0) - .0100
    F.add("Lampenbuegel", guard, m - .15, m + .15, .0036, "rubber", "Head", scale=HELMET)

    def ribs(p):
        x = np.abs(p[:, 0])
        region = np.minimum(x - .034, np.abs(x - .104) - .017)
        ends = np.maximum(1.785 - p[:, 2], p[:, 1] - np.where(x < .07, .17, .13))
        return smax(smax(region, ends, .012), np.abs(skull(p) - .010) - .017, .007)
    F.add("Kronenrippen", ribs, lo, hi, .0046, "helmet", "Head", scale=HELMET)
    slope = V(0, -.36, .933)
    strap = lambda p: smax(S.shell(np.abs((p - m) @ slope + .012) - .021, skull(p), .005, .0180, .008), p[:, 1] - .235, .004)
    F.add("Lampenband", strap, lo, hi, .0046, "leather", "Head", scale=HELMET)
    c = V(0, -.272, 1.775)
    R = S.frame((0, -.30, .954), (0, -1, 0))
    F.add("Akku", lambda p: S.box(p, c, (.066, .034, .046), .014, R), c - .11, c + .11, .0040, "trim", "Head", scale=HELMET)
    g = c + V(0, -.034, -.010)
    F.add("Akkulicht", lambda p: S.box(np.column_stack([np.abs(p[:, 0]), p[:, 1], p[:, 2]]), V(.022, g[1], g[2]), (.014, .006, .0075), .003, R), g - .06, g + .06, .0030, "led", "Head", scale=HELMET)


def lightbar(F):
    """Blue, the radio scout: a light bar over the visor, two streamlined ridges with tail lights, a whip antenna."""
    skull = lambda p: S.ellipsoid(p, HEAD_C, K.HEAD_R)
    lo, hi = HEAD_C - .36, HEAD_C + .36
    bar = lambda p, half, wide: smax(np.abs(K.brim(p) - .075) - half, np.maximum(np.abs(p[:, 0]) - wide, 1.76 - p[:, 2]), .008)
    F.add("Lichtleiste_Bett", lambda p: S.shell(bar(p, .024, .205), skull(p), .014, .0140, .010), lo + V(0, .30, .20), hi, .0040, "rubber", "Head", scale=HELMET)
    F.add("Lichtleiste", lambda p: S.shell(bar(p, .0115, .188), skull(p), .026, .0070, .005), lo + V(0, .30, .20), hi, .0034, "led", "Head", scale=HELMET)
    height = lambda p: keys(p[:, 1], ((-.21, .066), (-.10, .050), (.02, .020), (.13, -.012)))
    side = lambda p, half: np.abs(p[:, 0] - .128) - half

    def ridge(p):
        d = smax(side(p, .030), skull(p) - height(p), .016)
        return smax(smax(d, -.03 - skull(p), .004), np.maximum(-.205 - p[:, 1], 1.70 - p[:, 2]), .008)
    a, b = V(.06, -.28, 1.66), V(.20, .18, 2.04)
    F.add("Stromkante", ridge, a, b, .0042, "helmet", "Head", both=True, scale=HELMET)
    tail = lambda p: smax(smax(side(p, .019), np.maximum(skull(p) - .050, .012 - skull(p)), .005), np.maximum(np.abs(p[:, 1] + .205) - .007, 1.72 - p[:, 2]), .003)
    F.add("Ruecklicht", tail, a, b, .0032, "led", "Head", both=True, scale=HELMET)
    a, b = V(.318, -.040, 1.740), V(.335, -.110, 2.010)
    F.add("Antenne", lambda p: smin(S.rod(p, a, b, .0125, .0100), S.rod(p, a, a + (b - a) * .16, .021, .017), .006), np.minimum(a, b) - .05, np.maximum(a, b) + .05,
          .0034, "rubber", "Head", scale=HELMET)
    F.add("Antennenlicht", lambda p: np.linalg.norm(p - b, axis=1) - .024, b - .05, b + .05, .0034, "led", "Head", scale=HELMET)


def floodlights(F):
    """Yellow, the heavy one: a roll bar with four work lights and a massive brow plate."""
    skull = lambda p: S.ellipsoid(p, HEAD_C, K.HEAD_R)
    lo, hi = HEAD_C - .40, HEAD_C + .44
    line = []
    for a in np.radians(np.arange(-6, 73, 6)):  # hugs the crown and runs into its feet
        off = .052 * (1 - ease((math.degrees(a) - 42) / 30))
        line.append(V((.260 + off) * math.sin(a), .074, 1.698 + (.284 + off) * math.cos(a)))
    F.add("Ueberrollbuegel", lambda p: S.chain(mirrored(p), line)[0] - .021, lo, hi, .0042, "leather", "Head", scale=HELMET)
    foot = V(.246, .074, 1.792)
    F.add("Buegelfuss", lambda p: S.disc(p, foot, V(.93, .05, .36) / np.linalg.norm([.93, .05, .36]), .046, .024, .012), foot - .09, foot + .09, .0040, "pad", "Head", both=True, scale=HELMET)
    for name, m, axis in (("Strahler_innen", V(.057, .124, 2.022), V(.04, 1, .05)), ("Strahler_aussen", V(.170, .114, 1.970), V(.20, .97, .05))):
        lamp(F, name, m, axis / np.linalg.norm(axis), .052, .030, "helmet", both=True)

    def brow(p):
        x = np.abs(p[:, 0])
        region = smax(np.abs(K.brim(p) - .062) - .036 + .10 * x, np.maximum(x - .185, 1.77 - p[:, 2]), .010)
        d = S.shell(region, skull(p), .016, .0190, .014)
        hole = np.hypot(x - .135, K.brim(p) - .060) - .0095
        return smax(d, -np.maximum(hole, .028 - skull(p)), .003)
    F.add("Stirnpanzer", brow, lo + V(0, .34, .24), hi, .0040, "pad", "Head", scale=HELMET)


def goggles(F):
    """Green: explorer's goggles pushed up over the visor, on a strap around the helmet."""
    skull = lambda p: S.ellipsoid(p, HEAD_C, K.HEAD_R)
    m = V(.086, .176, 1.918)
    axis = V(.20, .72, .66) / np.linalg.norm([.20, .72, .66])
    lo, hi = m - .12, m + .12
    cup = lambda p: smax(S.disc(p, m, axis, .072, .040, .014), -S.disc(p, m + axis * .040, axis, .052, .020, .004), .005)
    F.add("Brillenfassung", cup, lo, hi, .0038, "trim", "Head", both=True, scale=HELMET)
    F.add("Brillenring", lambda p: S.ring(p, m + axis * .024, axis, .0530, .0075), lo, hi, .0034, "rubber", "Head", both=True, scale=HELMET)
    F.add("Brillenglas", lambda p: smax(np.linalg.norm(p - (m - axis * .058), axis=1) - .092, np.linalg.norm(np.cross(p - m, axis), axis=1) - .051, .003), m - .06, hi, .0036,
          "tinted", "Head", both=True, scale=HELMET)
    F.add("Brillensteg", lambda p: S.box(p, V(0, .222, 1.930), (.030, .016, .014), .008), V(-.06, .17, 1.89), V(.06, .27, 1.97), .0034, "rubber", "Head", scale=HELMET)
    slope = V(0, -.32, .947)
    strap = lambda p: smax(S.shell(np.abs((p - m) @ slope) - .024, skull(p), .010, .0085, .007), p[:, 1] - .20, .004)
    F.add("Brillenband", strap, HEAD_C - .33, HEAD_C + .33, .0046, "leather", "Head", scale=HELMET)


MARKS = {"headlamp": headlamp, "lightbar": lightbar, "floodlights": floodlights, "goggles": goggles}


def build(fine=1.0):
    for n in "LR":
        K.PARENTS["Knee_" + n] = "UpperLeg_" + n
    F = K.Figure(fine)
    F.mat = materials()
    for part in (body, torso, arms, legs, boots, neck, helmet if "cap" in P.gear else K.helmet, K.pack):
        part(F)
    for name in P.gear:
        if name in MARKS:
            MARKS[name](F)
    return F
