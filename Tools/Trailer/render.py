"""Renders the trailer: numbered JPGs + titles -> H.264, 60 fps, no retiming, no scaling inside a clip.

    render.py [--lang de|en|both] [--range A B] [--strict]      4K master and 1080p version
    render.py --preview [...]                                   quick 1080p only, decoded at half size
    render.py --mux [...]                                       only put the current mix.wav under existing pictures

The picture goes to Builds/Trailer2/out/bild/*.mp4 (no sound) and is then joined, unchanged, with out/mix.wav. A new mix
therefore never needs a new render. Next to each picture lies *.schnitt.json: the cut it was made from, for check.py.
"""
import argparse
import json
import os
import subprocess
import sys
import threading
import time
from collections import deque
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import imageio_ffmpeg
import numpy as np
from PIL import Image, ImageDraw

sys.dont_write_bytecode = True
from cut import OUT, Cut, Shot, add_common  # noqa: E402
from titles import Layer, font  # noqa: E402

FFMPEG = imageio_ffmpeg.get_ffmpeg_exe()
MIX = OUT / "mix.wav"
TAGS = ["-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709", "-color_range", "tv",
        "-chroma_sample_location", "left"]
# Full range RGB -> limited range BT.709 4:2:0, chroma sited left as H.264 players assume
YUV = ("out_color_matrix=bt709:in_range=pc:out_range=tv:out_chroma_loc=left:"
       "flags=lanczos+accurate_rnd+full_chroma_int+full_chroma_inp,"
       "format=yuv420p,setparams=range=tv:color_primaries=bt709:color_trc=bt709:colorspace=bt709:chroma_location=left")


class Painter:
    """Makes any film frame as a uint8 RGB picture. Thread safe; holds no pictures besides titles and placeholders."""

    def __init__(self, cut, lang, width, height):
        self.cut, self.size, self.lang = cut, (width, height), lang
        self.titles = [(t, Layer(t, width, height)) for t in cut.titles[lang]] if lang else []
        self.cards, self.lock, self.broken = {}, threading.Lock(), set()

    def card(self, name):
        with self.lock:
            if name not in self.cards:
                w, h = self.size
                image = Image.new("RGB", (w, h))
                ImageDraw.Draw(image).text((w / 2, h / 2), f"fehlt: {name}", font=font(h // 24, 500), fill=(120, 120, 130),
                                           anchor="mm")
                self.cards[name] = np.asarray(image)
            return self.cards[name]

    def source(self, clip, index):
        """One source frame, exactly as recorded (at half size for the preview)."""
        w, h = self.size
        if clip.shot is None:
            return np.zeros((h, w, 3), np.uint8)
        if index >= clip.source.count:
            return self.card(clip.shot)
        path = clip.source.path(index)
        # Shots with the HUD exist once per language: SHOTS/<shot>_en is the same shot recorded again with the English HUD.
        if self.lang and self.lang != "de":
            other = path.parent.parent / f"{clip.shot}_{self.lang}" / path.name
            if other.exists():
                path = other
        try:
            with Image.open(path) as image:
                if image.width > w:
                    image.draft("RGB", (w, h))                     # DCT scaling: a clean 1/2, much faster to decode
                image = image.convert("RGB")
        except OSError as error:
            if clip.source.complete:
                raise
            with self.lock:                                        # the shot is being recorded right now
                self.broken.add(f"{clip.shot}/{index:05d}: {error}")
            return self.card(clip.shot)
        if image.size != (w, h):
            raise SystemExit(f"{clip.shot}/{index:05d}.jpg ist {image.size}, erwartet {w}×{h} oder ein Vielfaches davon")
        return np.asarray(image)

    def frame(self, f):
        layers = self.cut.sources(f)
        if len(layers) == 1 and layers[0][2] == 1.0:
            picture = self.source(*layers[0][:2])
        else:
            total = sum(self.source(c, i).astype(np.float32) * np.float32(weight) for c, i, weight in layers)
            picture = (total + .5).astype(np.uint8)
        shown = [(layer, o) for t, layer in self.titles if (o := t.opacity(f)) > 0]
        if shown:
            picture = np.array(picture)                            # own, writable copy
            for layer, opacity in shown:
                layer.over(picture, opacity)
        return np.ascontiguousarray(picture)


def names(lang, preview, span, fps):
    """{resolution: file name without folder}"""
    part = "" if span is None else f"_{span[0] / fps:g}-{span[1] / fps:g}s"
    kind = "_vorschau" if preview else ""
    return {r: f"Planet_Harvest_Trailer_{lang}_{r}{kind}{part}.mp4" for r in (["1080p"] if preview else ["2160p", "1080p"])}


def encode(cut, lang, preview, span, args):
    a, b = span or (0, cut.frames)
    w, h = (1920, 1080) if preview else (3840, 2160)
    files = {r: OUT / "bild" / n for r, n in names(lang, preview, span, cut.fps).items()}
    x264 = ["-c:v", "libx264", "-profile:v", "high", "-pix_fmt", "yuv420p", "-fps_mode", "passthrough", *TAGS,
            "-g", str(cut.fps), "-bf", "3"]
    x264 += (["-preset", "veryfast", "-crf", "20"] if preview else
             ["-preset", args.preset, "-crf", str(args.crf), "-aq-mode", "3"])
    tail = ["-an", "-movflags", "+faststart"]
    if preview:
        graph = f"[0:v]scale={YUV}[v0]"
    else:
        graph = f"[0:v]split[a][b];[a]scale={YUV}[v0];[b]scale=1920:1080:{YUV}[v1]"
    command = [FFMPEG, "-y", "-hide_banner", "-loglevel", "warning", "-f", "rawvideo", "-pix_fmt", "rgb24",
               "-s", f"{w}x{h}", "-framerate", str(cut.fps), "-i", "pipe:0", "-filter_complex", graph]
    for i, file in enumerate(files.values()):
        file.parent.mkdir(parents=True, exist_ok=True)
        level = (["-level", "5.2", "-maxrate", "220M", "-bufsize", "250M"] if not preview and i == 0 else
                 ["-level", "4.2", "-maxrate", "60M", "-bufsize", "75M"])          # what the level lets players expect
        command += ["-map", f"[v{i}]", *x264, *level, *tail, str(file)]
    painter = Painter(cut, lang, w, h)
    begin = shown = time.time()
    process = subprocess.Popen(command, stdin=subprocess.PIPE, preexec_fn=lambda: os.nice(args.nice))
    try:
        with ThreadPoolExecutor(args.threads) as pool:
            waiting, following = deque(), a
            for f in range(a, b):
                while following < b and len(waiting) < args.threads + 2:       # bounds the memory: 25 MB per 4K frame
                    waiting.append(pool.submit(painter.frame, following)); following += 1
                process.stdin.write(memoryview(waiting.popleft().result()).cast("B"))
                if time.time() - shown > 15:
                    shown = time.time(); rate = (f - a + 1) / (shown - begin)
                    print(f"  {lang}: {f - a + 1}/{b - a} Bilder, {rate:.1f} B/s, noch {(b - f) / rate / 60:.1f} min",
                          flush=True)
        process.stdin.close()
    except BrokenPipeError:
        pass
    except BaseException:
        process.kill()
        raise
    if process.wait():
        raise SystemExit("ffmpeg ist gescheitert (Meldung oben)")
    seconds = time.time() - begin
    print(f"{lang}: {b - a} Bilder in {seconds:.0f} s ({(b - a) / seconds:.1f} B/s)")
    for problem in sorted(painter.broken):
        print("ACHTUNG unlesbar, Platzhalter gesetzt:", problem)
    for c in cut.clips:                                            # a shot recorded anew meanwhile would be a wild mix
        if c.source and c.source.count and Shot.load(c.shot).stamp != c.source.stamp:
            print(f"ACHTUNG {c.shot} wurde während des Renderns neu aufgenommen, bitte wiederholen")
    record = dict(lang=lang, range=[a, b], frames=b - a, fps=cut.fps, preview=preview, seconds=round(seconds, 1),
                  clips=cut.describe())
    for file in files.values():
        file.with_suffix(".schnitt.json").write_text(json.dumps(record, indent=1), encoding="utf-8")


def mux(cut, lang, preview, span):
    """Joins picture and sound; the picture stream is copied bit by bit."""
    a, b = span or (0, cut.frames)
    for name in names(lang, preview, span, cut.fps).values():
        picture, target = OUT / "bild" / name, OUT / name
        if not picture.exists():
            raise SystemExit(f"{picture} fehlt, erst rendern")
        command = [FFMPEG, "-y", "-hide_banner", "-loglevel", "warning", "-i", str(picture)]
        if MIX.exists():
            length = f"atrim=start_sample={a * 48000 // cut.fps}:end_sample={b * 48000 // cut.fps},asetpts=PTS-STARTPTS"
            command += ["-i", str(MIX), "-map", "0:v", "-map", "1:a", "-af", length, "-c:a", "aac", "-b:a", "320k",
                        "-ar", "48000", "-ac", "2"]
        else:
            print("ACHTUNG kein Ton: erst mix.py aufrufen, dann render.py --mux")
        subprocess.run(command + ["-c:v", "copy", "-movflags", "+faststart", str(target)], check=True)
        print(target)


def main():
    parser = argparse.ArgumentParser(description="Trailer rendern")
    add_common(parser)
    parser.add_argument("--lang", choices=["de", "en", "both"], default="both")
    parser.add_argument("--preview", action="store_true", help="schnelle 1080p-Vorschau")
    parser.add_argument("--range", nargs=2, type=float, metavar=("A", "B"), help="nur dieses Zeitfenster (Filmsekunden)")
    parser.add_argument("--mux", action="store_true", help="nur den Ton neu unterlegen")
    parser.add_argument("--crf", type=int, default=16)
    parser.add_argument("--preset", default="slow")
    parser.add_argument("--threads", type=int, default=6, help="Dekodierfäden")
    parser.add_argument("--nice", type=int, default=5)
    args = parser.parse_args()
    cut = Cut(args.edl, args.strict)
    print(cut.table())
    for warning in cut.warnings:
        print("ACHTUNG", warning)
    span = None
    if args.range:
        span = (max(0, round(args.range[0] * cut.fps)), min(cut.frames, round(args.range[1] * cut.fps)))
        if span[0] >= span[1]:
            raise SystemExit("--range ist leer")
    for lang in (["de", "en"] if args.lang == "both" else [args.lang]):
        if not args.mux:
            encode(cut, lang, args.preview, span, args)
        mux(cut, lang, args.preview, span)


if __name__ == "__main__":
    main()
