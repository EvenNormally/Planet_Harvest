"""Planet Harvest · sound kit: a control sheet of source recordings, to see what a pack holds before using it.

    blender --background --factory-startup --python Tools/Audio/quellen_blatt.py -- <Paket[/Teilpfad]> --out DIR

Writes DIR/quelle-<Paket>.png and .txt (number, file, length, loudness, attack, centre of the spectrum, bands
below 120 Hz / to 500 / to 2000 / to 6000 / above). At most 96 files per sheet; give a sub-path to narrow it.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import au_core as au
import au_audit
import au_sheet

args = sys.argv[sys.argv.index("--") + 1:]
prefix, out = args[0], args[args.index("--out") + 1]
os.makedirs(out, exist_ok=True)
pack = prefix.split("/")[0]
files = [f for f in au.listing(pack) if f.startswith(prefix)]
seen, tiles = set(), []
for file in files:
    stem = os.path.splitext(os.path.basename(file))[0]
    if stem in seen or len(tiles) >= 96:
        continue
    seen.add(stem)
    try:
        x = au.source(file)
    except Exception as error:
        print(f"[quelle] {file}: {error}")
        continue
    if len(x) < 64:
        continue
    m = au_audit.measure(au.normalize(x), {"a": "1"})
    tiles.append((x, False, False, f"{file:70s} {m['sekunden']:7.2f} s  laut {m['laut']:6.1f}  Anstieg {m['anstieg_ms']:6.1f} ms  "
                                   f"Abfall {m['abfall_ms']:7.1f} ms  Schwerpunkt {m['schwerpunkt_hz']:5d} Hz  Bänder {m['baender']}"))
path = os.path.join(out, "quelle-" + prefix.strip("/").replace("/", "-") + ".png")
au_sheet.write(path, tiles)
print(f"[quelle] {len(tiles)} Aufnahmen: {path}")
