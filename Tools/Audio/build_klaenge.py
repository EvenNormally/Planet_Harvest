"""Planet Harvest · sound kit: builds the sounds of the catalogue from their recipes, checks them, installs them.

Build (Blender's Python, for numpy and for reading recordings):
    blender --background --factory-startup --python Tools/Audio/build_klaenge.py -- <Gruppe …|all> --out DIR
        [--sheet DIR] [--nur Id,Id]
  writes DIR/<Gruppe>/<Id>_<n>.wav, DIR/manifest/<Gruppe>.json and the control sheets klang-<Gruppe>.png (+ .txt).

Install (plain Python 3, only copies):
    python3 Tools/Audio/build_klaenge.py -- <Gruppe …|all> --out DIR --install
  copies every sound whose variants all passed the audit into Assets/_Game/Art/Audio/<Ordner>/, updates
  Tools/Audio/manifest.json (what Unity's import reads) and Quellen_CC0.txt. A sound with open findings stays out.

A recipe is a function in rezepte/r_<gruppe>.py named like the id:  def StepStone(v, rnd) -> signal
  v = variant 0 … n-1, rnd = numpy Generator seeded from id and variant. See au_core.py for the tools.
  AUDIT_ALLOW = {"Id": {"start of the finding": "reason"}} in the module waives a finding with a stated reason.
"""
import hashlib
import importlib
import json
import os
import shutil
import sys
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.normpath(os.path.join(HERE, "..", ".."))
TARGET = os.path.join(PROJECT, "Assets", "_Game", "Art", "Audio")
sys.path.insert(0, HERE)


def catalogue():
    with open(os.path.join(HERE, "katalog.json"), encoding="utf-8") as fh:
        data = json.load(fh)
    ids, numbers = set(), set()
    for entry in data["klaenge"]:
        if entry["id"] in ids or entry["nr"] in numbers:
            raise SystemExit(f"katalog.json: {entry['id']} / nr {entry['nr']} doppelt")
        if entry["g"] not in data["gruppen"]:
            raise SystemExit(f"katalog.json: {entry['id']} nennt unbekannte Gruppe {entry['g']}")
        ids.add(entry["id"])
        numbers.add(entry["nr"])
    return data


def sha256(path):
    with open(path, "rb") as fh:
        return hashlib.sha256(fh.read()).hexdigest()


def arguments():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    options = {"groups": [], "out": None, "sheet": None, "nur": None, "install": False}
    i = 0
    while i < len(args):
        if args[i] == "--install":
            options["install"] = True
        elif args[i] in ("--out", "--sheet", "--nur"):
            options[args[i][2:]] = args[i + 1]
            i += 1
        else:
            options["groups"].append(args[i])
        i += 1
    if not options["out"] or not options["groups"]:
        raise SystemExit(__doc__)
    return options


def build(data, group, out, sheets, only):
    import numpy as np
    import au_core as au
    import au_audit
    import au_io
    import au_sheet

    module_name = "rezepte.r_" + group
    try:
        module = importlib.import_module(module_name)
    except ModuleNotFoundError as error:
        if error.name != module_name:
            raise
        module = None
    allow = getattr(module, "AUDIT_ALLOW", {}) if module else {}
    folder = os.path.join(out, group)
    os.makedirs(folder, exist_ok=True)
    os.makedirs(os.path.join(out, "manifest"), exist_ok=True)
    manifest_path = os.path.join(out, "manifest", group + ".json")
    listed = {}
    if only and os.path.isfile(manifest_path):
        with open(manifest_path, encoding="utf-8") as fh:
            listed = json.load(fh)["klaenge"]
    tiles, open_count = [], 0
    for entry in data["klaenge"]:
        if entry["g"] != group or (only and entry["id"] not in only):
            continue
        name = entry["id"]
        recipe = getattr(module, name, None) if module else None
        record = {"dateien": [], "quellen": [], "befunde": [], "erlaubt": {}}
        signals, numbers = [], []
        if recipe is None:
            record["befunde"].append("Rezept fehlt")
        else:
            for v in range(entry["n"]):
                seed = zlib.crc32(f"{name}:{v}".encode())
                au.begin(name)
                try:
                    x = au_audit.finish(recipe(v, np.random.default_rng(seed)), entry)
                except Exception as error:
                    record["befunde"].append(f"Variante {v + 1}: {type(error).__name__}: {error}")
                    continue
                used = au.used()
                for path in used:
                    licence = au.registry()[path.split("/")[0]].get("lizenz")
                    if licence != "CC0":
                        record["befunde"].append(f"{path}: Lizenz {licence}, nur CC0 erlaubt")
                record["quellen"] = sorted(set(record["quellen"]) | set(used))
                signals.append((v, seed, x, used))
            # Variants of one sound are equally loud: the louder ones come down to the quietest.
            loud = [au.loudness(x) for _, _, x, _ in signals]
            finished = []
            for (v, seed, x, used), level in zip(signals, loud):
                x = x * au.db(min(loud) - level)
                measured = au_audit.measure(x, entry)
                found = au_audit.audit(x, entry, measured) + au_audit.audit_raw(x, used)
                file = f"{name}_{v + 1}.wav"
                au_io.write_wav(os.path.join(folder, file), x, np.random.default_rng(seed + 1))
                measured.update(datei=file, sha256=sha256(os.path.join(folder, file)))
                record["dateien"].append(measured)
                record["befunde"] += [f"Variante {v + 1}: {text}" for text in found]
                finished.append(x)
                numbers.append(measured)
            signals = finished
            if len(signals) == entry["n"]:
                record["befunde"] += au_audit.audit_variants(signals, numbers)
        for text in list(record["befunde"]):
            plain = text.split(": ", 1)[1] if text.startswith("Variante ") else text
            for start, reason in allow.get(name, {}).items():
                if plain.startswith(start):
                    record["befunde"].remove(text)
                    record["erlaubt"][text] = reason
                    break
        record["herkunft"] = "CC0-Aufnahmen, bearbeitet" if record["quellen"] else "erzeugt"
        listed[name] = record
        open_count += len(record["befunde"])
        state = "ok" if not record["befunde"] else "; ".join(record["befunde"])
        print(f"[klang] {group}/{name}: {state}")
        for x, measured in zip(signals, numbers):
            mark = f"Variante {measured['datei'].rsplit('_', 1)[1][:-4]}: "
            own = [text[len(mark):] if text.startswith(mark) else text for text in record["befunde"]
                   if text.startswith(mark) or not text.startswith("Variante ")]
            tiles.append((x, entry["a"] == "L", bool(own),
                          f"{measured['datei']:34s} {measured['sekunden']:6.2f} s  laut {measured['laut']:6.1f}  "
                          f"Anstieg {measured['anstieg_ms']:6.1f} ms  Abfall {measured['abfall_ms']:7.1f} ms  "
                          f"Schwerpunkt {measured['schwerpunkt_hz']:5d} Hz  Bänder {measured['baender']}"
                          + ("" if not own else "  BEFUND: " + "; ".join(own))))
    with open(manifest_path, "w", encoding="utf-8") as fh:
        json.dump({"gruppe": group, "klaenge": listed}, fh, indent=1, ensure_ascii=False)
        fh.write("\n")
    os.makedirs(sheets, exist_ok=True)
    au_sheet.write(os.path.join(sheets, f"klang-{group}{'-teil' if only else ''}.png"), tiles)
    return open_count


def install(data, groups, out):
    with open(os.path.join(HERE, "quellen.json"), encoding="utf-8") as fh:
        packs = json.load(fh)["pakete"]
    main_path = os.path.join(HERE, "manifest.json")
    main = {}
    if os.path.isfile(main_path):
        with open(main_path, encoding="utf-8") as fh:
            main = {record["id"]: record for record in json.load(fh)["klaenge"]}
    known = {entry["id"] for entry in data["klaenge"]}
    main = {name: record for name, record in main.items() if name in known}
    missing = 0
    for group in groups:
        path = os.path.join(out, "manifest", group + ".json")
        listed = {}
        if os.path.isfile(path):
            with open(path, encoding="utf-8") as fh:
                listed = json.load(fh)["klaenge"]
        info = data["gruppen"][group]
        home = os.path.join(TARGET, info["ordner"])
        os.makedirs(home, exist_ok=True)
        wanted = set()
        for entry in data["klaenge"]:
            if entry["g"] != group:
                continue
            name, record = entry["id"], listed.get(entry["id"])
            if name in main:
                wanted.update(main[name]["dateien"])
            problem = None
            if record is None:
                problem = "nicht gebaut"
            elif record["befunde"]:
                problem = "; ".join(record["befunde"])
            elif len(record["dateien"]) != entry["n"]:
                problem = f"{len(record['dateien'])} von {entry['n']} Varianten"
            else:
                for file in record["dateien"]:
                    source = os.path.join(out, group, file["datei"])
                    if not os.path.isfile(source) or sha256(source) != file["sha256"]:
                        problem = f"{file['datei']} ist nicht die geprüfte Datei, neu bauen"
            if problem:
                missing += 1
                print(f"[klang] NICHT installiert {group}/{name}: {problem}")
                continue
            for file in record["dateien"]:
                shutil.copyfile(os.path.join(out, group, file["datei"]), os.path.join(home, file["datei"]))
            kind = data["klassen"][entry.get("k", info["klasse"])]
            # Flat and complete, so Unity's import reads this one file (JsonUtility) and needs no catalogue.
            main[name] = {
                "id": name, "nr": entry["nr"], "gruppe": group, "ordner": info["ordner"], "bus": info["bus"],
                "schleife": entry["a"] == "L", "stereo": bool(entry.get("stereo", False)),
                "trocken": bool(entry.get("trocken", False)),
                "ziel": entry.get("ziel", kind["ziel"]), "pitch": entry.get("pitch", kind["pitch"]),
                "luecke": entry.get("luecke", kind["luecke"]),
                "reichweite": entry.get("r", info["reichweite"]),
                "dateien": [file["datei"] for file in record["dateien"]],
                "laut": [file["laut"] for file in record["dateien"]],
                "sekunden": [file["sekunden"] for file in record["dateien"]],
                "quellen": record["quellen"],
                "herkunft": record["herkunft"],
                "erlaubt": [f"{text}: {reason}" for text, reason in record.get("erlaubt", {}).items()],
                "text": entry["text"],
            }
            wanted.update(main[name]["dateien"])
        for file in sorted(os.listdir(home)):
            if file.endswith(".wav") and file not in wanted:
                print(f"[klang] verwaist (in Unity löschen): {os.path.join(home, file)}")
    ordered = sorted(main.values(), key=lambda record: record["nr"])
    with open(main_path, "w", encoding="utf-8") as fh:
        fh.write('{\n "klaenge": [\n' + ",\n".join("  " + json.dumps(record, ensure_ascii=False) for record in ordered) + "\n ]\n}\n")
    lines = ["Planet Harvest: Herkunft der Klänge", "",
             "Alle Klänge unter Assets/_Game/Art/Audio entstehen im Klangbausatz (Tools/Audio). Die meisten sind rein erzeugt",
             "(Syntheseskripte). Die hier genannten enthalten bearbeitete Aufnahmen aus fremden Paketen unter CC0",
             "(Creative Commons Zero, gemeinfrei, keine Namensnennung nötig). Diese Datei wird von",
             "Tools/Audio/build_klaenge.py --install geschrieben.", ""]
    used = sorted({path.split("/")[0] for record in ordered for path in record["quellen"]})
    for pack in used:
        info = packs[pack]
        lines += [f"{info['titel']} ({info['urheber']}), {info['lizenz']}, gelesen am {info['gelesen']}", f"  Seite: {info['seite']}"]
        for file in info["dateien"]:
            lines += [f"  Datei: {file['url']}", f"  SHA-256: {file['sha256']}"]
        lines.append("")
    lines.append("Klang: verwendete Aufnahmen")
    for record in ordered:
        if record["quellen"]:
            lines.append(f"  {record['id']}: " + ", ".join(record["quellen"]))
    with open(os.path.join(TARGET, "Quellen_CC0.txt"), "w", encoding="utf-8") as fh:
        fh.write("\n".join(lines) + "\n")
    return missing


def main():
    options = arguments()
    data = catalogue()
    groups = list(data["gruppen"]) if options["groups"] == ["all"] else options["groups"]
    for group in groups:
        if group not in data["gruppen"]:
            raise SystemExit(f"unbekannte Gruppe {group}; es gibt: {', '.join(data['gruppen'])}")
    out = os.path.abspath(options["out"])
    if options["install"]:
        missing = install(data, groups, out)
        print(f"[klang] installiert, {missing} Klänge fehlen noch" if missing else "[klang] alles installiert")
        raise SystemExit(1 if missing else 0)
    only = set(options["nur"].split(",")) if options["nur"] else None
    sheets = os.path.abspath(options["sheet"]) if options["sheet"] else os.path.join(out, "blatt")
    total = sum(build(data, group, out, sheets, only) for group in groups)
    print(f"[klang] fertig, {total} offene Befunde; Blätter in {sheets}")
    raise SystemExit(1 if total else 0)


if __name__ == "__main__":
    main()
