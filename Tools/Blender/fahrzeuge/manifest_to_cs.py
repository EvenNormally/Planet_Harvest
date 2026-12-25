"""Turns the drive rows of a model manifest into C# MoveSpec lines for VehicleMotions / BuildingMotions / DroneMotions.

    python3 Tools/Blender/fahrzeuge/manifest_to_cs.py <manifest.json> [--rig R|B|D] [--indent 12]

Rows of numbered parts that are identical except for the number (Schwebekissen0..3) become one row "Name*"; a part's
`mirror` flag then flips every odd part (PartMotion). Single numbered parts keep their wave phase from the trailing
number at run time, so `delay` still makes a travelling wave. `mirror` on a single part is applied here (odd number →
negative amount). Running tracks: `Scroll` (metres per link, signal WayL / WayR) and `ScrollTurn` (degrees per link) take
`pitch`, the metres of way per link; `Roll` turns a wheel by degrees per metre of that way.
A model with suspension (stations "Federpunkt<i>") gets one more comment line: its stations, struts and the numbers for
`SuspensionSpec.Of`. The hand-kept track rows of the tracked machines in VehicleMotions.cs are never replaced by this output.
The prefix (R, B or D) is the using-alias of the rig whose signal constants the table reads.
"""
import json
import re
import sys

ALIASES = {"steering": "Steer", "sprint": "Boost", "boost": "Boost", "digging": "Dig", "working": "Work",
           "swing": "Reach", "flying": "Flying", "docked": "Docked", "loaded": "Loaded", "climb": "Climb",
           "wayl": "WayL", "wayr": "WayR", "digtime": "DigTime", "discharge": "Discharge", "cooldown": "Cooldown", "full": "Full"}
MOVES = {"spin": "Spin", "turn": "Turn", "slide": "Slide", "sway": "Sway", "bob": "Bob", "swell": "Swell", "pulse": "Pulse",
         "scroll": "Scroll", "scrollturn": "ScrollTurn", "roll": "Roll"}


def signal(name):
    key = name.strip()
    return ALIASES.get(key.lower(), key[:1].upper() + key[1:])


def num(v, digits=4):
    s = ("%.*f" % (digits, v)).rstrip("0").rstrip(".")
    if s in ("-0", ""):
        s = "0"
    return s + ("f" if "." in s else "")


def axis(a):
    named = {(1, 0, 0): "X", (0, 1, 0): "Y", (0, 0, 1): "Z", (-1, 0, 0): "-X", (0, -1, 0): "-Y", (0, 0, -1): "-Z"}
    key = tuple(round(c, 4) for c in a)
    if key in named:
        return named[key]
    return "new Vector3(%s, %s, %s)" % tuple(num(c) for c in a)


def rows(entry):
    out = []
    # Building manifests carry one movement per part directly on the entry (move, axis, amount, signal).
    drives = entry.get("drive") if isinstance(entry.get("drive"), list) else [entry] if entry.get("move") else []
    for d in drives:
        out.append((MOVES[d["move"].lower()], tuple(round(c, 4) for c in (d.get("axis") or entry["axis"])),
                    float(d["amount"]), signal(d["signal"]), float(d.get("ease", 4)), float(d.get("rate", .5)),
                    float(d.get("delay", 0)), bool(d.get("mirror", False)), float(d.get("phase", 0)), d.get("pace", "Time"),
                    float(d.get("pitch", 0))))
    return out


def line(part, r, prefix):
    move, ax, amount, sig, ease, rate, delay, mirror, phase, pace, pitch = r
    # The pitch of a chain needs its fifth digit: straight and bent runs count their links by it.
    args = ['"%s"' % part, "Move." + move, axis(ax), num(amount, 5 if move == "Scroll" else 4), "%s.%s" % (prefix, sig)]
    tail = []
    if ease != 4:
        args.append(num(ease))
    elif rate != .5 or delay or mirror or phase or pace != "Time":
        args.append(num(4))
    if rate != .5:
        tail.append("rate: " + num(rate))
    if delay:
        tail.append("delay: " + num(delay))
    if mirror:
        tail.append("mirror: true")
    if phase:
        tail.append("phase: " + num(phase))
    if pace != "Time":
        tail.append("pace: Pace." + pace)
    if pitch:
        tail.append("pitch: " + num(pitch, 5))
    return "new MoveSpec(%s)" % ", ".join(args + tail)


def main():
    argv = sys.argv[1:]
    path = argv[0]
    prefix = argv[argv.index("--rig") + 1] if "--rig" in argv else "R"
    indent = " " * int(argv[argv.index("--indent") + 1]) if "--indent" in argv else " " * 12
    manifest = json.load(open(path, encoding="utf-8"))
    # Parts a hand-written rig moves (LogisticsRig, PumpRig) stay out of the table.
    coded = set(manifest.get("logistics_rig") or []) | set(manifest.get("pump_rig") or [])
    moving = [m for m in manifest.get("moving", []) if (m.get("drive") or m.get("move")) and m["name"] not in coded]
    # Device manifests carry their rows as finished C# lines: pass them through.
    if moving and all(isinstance(m.get("drive"), str) for m in moving):
        print((",\n").join(indent + m["drive"] for m in moving))
        return
    groups, order = {}, []
    for m in moving:
        match = re.match(r"^(.*?)(\d+)$", m["name"])
        key = match.group(1) if match else m["name"]
        groups.setdefault(key, []).append(m)
        if key not in order:
            order.append(key)
    lines = []
    for key in order:
        members = groups[key]
        numbered = [m for m in members if re.match(r"^.*?\d+$", m["name"])]
        same = (len(numbered) > 1 and len(numbered) == len(members)
                and all(rows(m) == rows(numbered[0]) for m in numbered)
                and sorted(int(re.match(r"^.*?(\d+)$", m["name"]).group(1)) for m in numbered) == list(range(len(numbered))))
        if same:
            lines += [line(key + "*", r, prefix) for r in rows(numbered[0])]
            continue
        for m in members:
            index = re.match(r"^.*?(\d+)$", m["name"])
            for r in rows(m):
                if r[7]:
                    odd = index is not None and int(index.group(1)) % 2 == 1
                    r = r[:2] + ((-r[2] if odd else r[2]),) + r[3:7] + (False,) + r[8:]
                lines.append(line(m["name"], r, prefix))
    print((",\n").join(indent + l for l in lines))
    stages = manifest.get("stages") or {}
    if stages:
        ups = []
        for stage, parts in sorted(stages.items(), key=lambda kv: int(kv[0])):
            for p in parts:
                ups.append('new Upgrade("%s", %s)' % (p, stage))
        print("\n" + indent + "// upgrades: " + ", ".join(ups))
    stations = manifest.get("stations") or []
    if stations:
        # The game's numbers stand in SuspensionSpec.Of (Vehicles/Suspension.cs), tuned by measurement; the travel there
        # must be the travel of the model, the rest of this line is the modeller's proposal.
        way_in, way_out = max(s["in"] for s in stations), max(s["out"] for s in stations)
        want = manifest.get("suspension") or {}
        order = ("frequency", "damping", "heave", "pitch", "roll", "dive", "lean")
        proposal = ", ".join(num(want[k]) for k in order) if all(k in want for k in order) else "..."
        print("\n" + indent + "// suspension: %d stations (Federpunkt0-%d on Travel0-%d), %d struts; SuspensionSpec(%s, %s, %s)"
              % (len(stations), len(stations) - 1, len(stations) - 1, len(manifest.get("struts") or []), proposal,
                 num(way_in), num(way_out)))


if __name__ == "__main__":
    main()
