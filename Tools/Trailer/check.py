"""Checks finished trailer files against the cut they were rendered from and against the recorded frames.

    check.py [FILE ...] [--quick] [--edl FILE]        default: all files in Builds/Trailer2/out; exit code 1 on failure

Container: number of frames, constant 60 fps (every timestamp once and exactly one frame apart), colour tags, length of
picture and sound, loudness and true peak after AAC. Picture: EVERY film frame that shows one recorded frame is decoded
at 480x270 and compared with that recorded frame and its two neighbours on both sides (area under titles left out). The
expected frame must fit best, so slipped, doubled and swapped frames are found. Where the shot itself hardly moves, the
neighbours fit equally well; those frames are counted as "unbewegt" and say nothing. --quick compares every tenth frame.
The expected frame number is worked out here from in / out / start alone, not by the code of render.py.
"""
import argparse
import json
import re
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor
from functools import lru_cache
from pathlib import Path

import imageio_ffmpeg
import numpy as np
from PIL import Image

sys.dont_write_bytecode = True
from cut import OUT, SHOTS, Cut  # noqa: E402
from titles import Layer  # noqa: E402

FFMPEG = imageio_ffmpeg.get_ffmpeg_exe()
W, H = 480, 270
STILL = .25                     # mean difference (0 … 255) below which two neighbouring source frames count as equal
MAX_ERROR = 6.0                 # mean difference between film and source that compression may cause


def run(*args):
    return subprocess.run([FFMPEG, "-hide_banner", *args], capture_output=True, text=True)


LANG = "de"            # language of the file under test: "en" reads SHOTS/<shot>_en where that take exists (HUD shots)


@lru_cache(maxsize=256)
def source(shot, index, lang=None):
    lang = lang or LANG
    path = SHOTS / shot / f"{index:05d}.jpg"
    if lang != "de" and (SHOTS / f"{shot}_{lang}" / f"{index:05d}.jpg").exists():
        path = SHOTS / f"{shot}_{lang}" / f"{index:05d}.jpg"
    if index < 0 or not path.exists():
        return None
    with Image.open(path) as image:
        image.draft("RGB", (960, 540))
        return np.asarray(image.convert("RGB").resize((W, H), Image.BOX), np.float32)


class Report:
    def __init__(self, file):
        self.failed = 0
        print(f"\n== {file.name}")

    def line(self, good, text):
        """good: True, False or None (only information)."""
        good = None if good is None else bool(good)
        self.failed += good is False
        print(f"  {'ok    ' if good else 'FEHLER' if good is False else '      '} {text}", flush=True)


def container(file, record, report):
    info = run("-i", str(file)).stderr
    video = next((l.strip() for l in info.splitlines() if "Video:" in l), "")
    tags = re.search(r"yuv420p\(([^)]*)\)", video)          # one name when matrix, primaries and transfer agree
    report.line(tags and "tv" in tags[1] and "bt709" in tags[1] and "unknown" not in tags[1] and "/" not in tags[1],
                f"Farbe {tags[0] if tags else video}")
    size = re.search(r"\b(\d{3,4})x(\d{3,4})\b", video)
    report.line(size and size[0] == ("3840x2160" if "2160p" in file.name else "1920x1080"), f"Größe {size and size[0]}")
    rate = re.search(r"([\d.]+) kb/s", video)
    report.line(None, f"Bildstrom {float(rate[1]) / 1000:.1f} Mb/s, Datei {file.stat().st_size / 1e6:.0f} MB" if rate else video)
    # packets without decoding: stream, dts, pts, duration, size, hash
    lines = run("-i", str(file), "-map", "0:v", "-c", "copy", "-f", "framecrc", "-").stdout.splitlines()
    base = next(re.search(r"(\d+)/(\d+)", l) for l in lines if l.startswith("#tb 0"))
    pts = np.sort([int(l.split(",")[2]) for l in lines if l and not l.startswith("#")])
    step = int(base[2]) / int(base[1]) / record["fps"]
    gaps = sorted(set(np.diff(pts).tolist()))
    report.line(len(pts) == record["frames"], f"{len(pts)} Bilder, Schnittliste {record['frames']}")
    report.line(gaps == [step] and pts[0] == 0, f"Zeitstempel ab {pts[0]}, Abstände {gaps}, soll {step:g} (= 1/{record['fps']} s)")
    with open(file, "rb") as stream:
        report.line(b"moov" in stream.read(4096), "faststart")
    seconds = len(pts) / record["fps"]
    if "Audio:" not in info:
        report.line(False, "keine Tonspur")
        return
    audio = next(l.strip() for l in info.splitlines() if "Audio:" in l)
    report.line("48000 Hz" in audio and "stereo" in audio and "aac" in audio, "Ton " + audio.split("Audio: ")[1])
    pcm = subprocess.run([FFMPEG, "-v", "error", "-i", str(file), "-map", "0:a", "-f", "s16le", "-"],
                         capture_output=True).stdout
    sound = len(pcm) / 4 / 48000
    report.line(abs(sound - seconds) < .03, f"Dauer Bild {seconds:.3f} s, Ton {sound:.3f} s")
    text = run("-nostats", "-i", str(file), "-map", "0:a", "-af", "ebur128=peak=true", "-f", "null", "-").stderr
    text = text.rsplit("Summary:", 1)[-1]
    lufs = float(re.search(r"I:\s+(\S+) LUFS", text)[1])
    peak = float(re.search(r"Peak:\s+(\S+) dBFS", text)[1])
    spread = re.search(r"LRA:\s+(\S+) LU", text)[1]
    whole = record["frames"] == record["film_frames"]
    report.line(abs(lufs + 14) <= .5 if whole else None,
                f"Lautheit {lufs} LUFS, LRA {spread} LU" + ("" if whole else " (Ausschnitt, nicht bewertet)"))
    report.line(peak <= -1.0, f"True Peak {peak} dBTP")


def title_masks(cut, lang):
    """[(from, to, mask of the pixels free of the title)]"""
    spans = []
    for t in cut.titles[lang]:
        x0, y0, x1, y1 = (v // 4 for v in Layer(t, 1920, 1080).box)
        free = np.ones((H, W), bool)
        free[y0:y1 + 1, x0:x1 + 1] = False
        spans.append((t.start, t.end, free))
    return spans


def judge(clips, spans, film, shown):
    """(kind, clip number, details) of one decoded film frame."""
    on = [i for i, c in enumerate(clips) if c["start"] <= film < c["start"] + c["last"] - c["first"]]
    if len(on) != 1:
        return "blend", None, None
    c = clips[on[0]]
    k, length = film - c["start"], c["last"] - c["first"]
    if k < c["fade_in"] or length - 1 - k < c["fade_out"]:
        return "blend", None, None
    if length - k <= c["missing"]:                      # was a placeholder when rendered, even if recorded since
        return "placeholder", None, None
    free = np.ones((H, W), bool)
    for a, b, mask in spans:
        if a <= film < b:
            free &= mask
    if free.mean() < (.15 if c["shot"] else .01):
        return "hidden", None, None
    if c["shot"] is None:
        return ("black" if shown[free].mean() < 3 else "black_bad"), None, None
    wanted = c["first"] + k
    near = {d: source(c["shot"], wanted + d, LANG) for d in (-2, -1, 0, 1, 2)}
    if near[0] is None:
        return "placeholder", None, None
    near = {d: s[free] for d, s in near.items() if s is not None}
    fits = {d: float(np.abs(s - shown[free]).mean()) for d, s in near.items()}
    moves = min(float(np.abs(near[d] - near[0]).mean()) for d in (-1, 1) if d in near)
    return "compared", on[0], (film, fits, moves, (shown[free] - near[0]).mean(0))


def picture(file, record, report, spans, every):
    global LANG
    LANG = record.get("lang") or "de"
    clips, first = record["clips"], record["range"][0]
    decoder = subprocess.Popen([FFMPEG, "-v", "error", "-i", str(file), "-map", "0:v", "-vf",
                                f"scale={W}:{H}:flags=area+accurate_rnd+full_chroma_int,format=rgb24",
                                "-fps_mode", "passthrough", "-f", "rawvideo", "-"], stdout=subprocess.PIPE)
    result = [dict(right=0, still=0, wrong=[], errors=[], bias=[]) for _ in clips]
    count = dict(blend=0, placeholder=0, black=0, black_bad=0, hidden=0)
    waiting, film = [], first

    def settle(limit):
        while len(waiting) > limit:
            kind, clip, data = waiting.pop(0).result()
            if kind != "compared":
                count[kind] += 1
                continue
            f, fits, moves, bias = data
            r, best = result[clip], min(fits, key=fits.get)
            r["errors"].append(fits[0]); r["bias"].append(bias)
            if moves < STILL:
                r["still"] += 1
            elif best == 0:
                r["right"] += 1
            else:
                r["wrong"].append((f, best))

    with ThreadPoolExecutor(6) as pool:
        while len(raw := decoder.stdout.read(W * H * 3)) == W * H * 3:
            if (film - first) % every == 0:
                shown = np.frombuffer(raw, np.uint8).reshape(H, W, 3).astype(np.float32)
                waiting.append(pool.submit(judge, clips, spans, film, shown))
                settle(24)
            film += 1
        settle(0)
    decoder.wait()
    report.line(film - first == record["frames"], f"{film - first} Bilder dekodiert")
    for c, r in zip(clips, result):
        if not r["errors"]:
            continue
        error, bias = max(r["errors"]), np.mean(r["bias"], 0)
        text = (f"{c['shot']:<14}{r['right']:4} Bilder richtig, {r['still']} unbewegt; größte Abweichung {error:.2f}, "
                "Farbversatz " + "/".join(f"{b:+.2f}" for b in bias))
        if r["wrong"]:
            text += f"; FALSCH {len(r['wrong'])}: " + ", ".join(f"Filmbild {f} passt besser zu {d:+d}" for f, d in r["wrong"][:4])
        report.line(not r["wrong"] and error < MAX_ERROR and np.abs(bias).max() < 1.5, text)
    report.line(None, f"nicht verglichen: {count['blend']} in Blenden, {count['placeholder']} Platzhalter, "
                      f"{count['hidden']} unter Titeln; schwarz bestätigt: {count['black']}")
    if count["black_bad"]:
        report.line(False, f"{count['black_bad']} Bilder sollten schwarz sein")


def main():
    parser = argparse.ArgumentParser(description="Fertige Dateien prüfen")
    parser.add_argument("files", nargs="*")
    parser.add_argument("--edl")
    parser.add_argument("--quick", action="store_true", help="nur jedes zehnte Bild vergleichen")
    args = parser.parse_args()
    cut = Cut(args.edl)
    now = cut.describe()
    files = [Path(f) for f in args.files] or sorted(OUT.glob("Planet_Harvest_Trailer_*.mp4"))
    if not files:
        raise SystemExit(f"keine Dateien in {OUT}")
    failed = 0
    for file in files:
        report = Report(file)
        side = OUT / "bild" / (file.stem + ".schnitt.json")
        if not side.exists():
            raise SystemExit(f"{side} fehlt: Datei stammt nicht aus render.py")
        record = json.loads(side.read_text(encoding="utf-8"))
        clips = record["clips"]
        record["film_frames"] = max(c["start"] + c["last"] - c["first"] for c in clips)
        bare = lambda rows: [{k: v for k, v in c.items() if k not in ("stamp", "missing")} for c in rows]
        report.line(bare(now) == bare(clips), "gehört zur aktuellen Schnittliste")
        stamps = {c["shot"]: c["stamp"] for c in now}
        stale = [c["shot"] for c in clips if c["stamp"] and stamps.get(c["shot"], c["stamp"]) != c["stamp"]]
        if stale:
            report.line(False, "seit dem Rendern neu aufgenommen: " + ", ".join(dict.fromkeys(stale)))
        missing = [c["shot"] for c in clips if c["missing"]]
        report.line(None, "Platzhalter in: " + ", ".join(missing) if missing else "keine Platzhalter")
        container(file, record, report)
        picture(file, record, report, title_masks(cut, record["lang"]), 10 if args.quick else 1)
        print("  =>", f"{report.failed} FEHLER" if report.failed else "BESTANDEN")
        failed += bool(report.failed)
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
