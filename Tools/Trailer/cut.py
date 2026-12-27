"""Shared logic of the trailer tools: resolves the edit list (edl.py) into film frames and checks it.

    cut.py [--edl FILE] [--lang de|en] [--strict]        print the resolved cut, titles and music cues

One rule carries everything: film frame f of a clip is source frame  in + (f - start).  No retiming, no scaling.
"""
import argparse
import importlib.util
import json
import re
import sys
from dataclasses import dataclass, field
from pathlib import Path

sys.dont_write_bytecode = True                     # no __pycache__ in the repository
ROOT = Path(__file__).resolve().parents[2]
WORK = ROOT / "Builds/Trailer2"
SHOTS, OUT = WORK / "shots", WORK / "out"
AUDIO = ROOT / "Assets/_Game/Art/Audio"
CLIP_KEYS = {"shot", "in", "out", "until", "xfade", "fade_in", "fade_out", "db", "mute_sounds", "tail"}
TITLE_KEYS = {"at", "to", "y", "style", "de", "en", "sub_de", "sub_en", "size", "fade_in", "fade_out"}


class CutError(SystemExit):
    """All problems of an edit list at once."""


@dataclass
class Shot:
    """What is on disk for one shot. `complete` = finished and gapless according to its report."""
    name: str
    count: int = 0                                 # frames 0 … count-1 exist without a gap
    complete: bool = False
    sounds: list = field(default_factory=list)
    stamp: float = 0.0

    @staticmethod
    def load(name, folder=None):
        shot = Shot(name)
        directory = (folder or SHOTS) / name
        if directory.is_dir():
            numbers = {int(p.stem) for p in directory.glob("*.jpg") if p.stem.isdigit()}
            while shot.count in numbers:
                shot.count += 1
            if shot.count:
                shot.stamp = (directory / "00000.jpg").stat().st_mtime
            report = directory.with_suffix(".json")
            try:
                data = json.loads(report.read_text(encoding="utf-8"))
                shot.sounds = [(float(t), str(n)) for t, n in data.get("sounds", [])]
                shot.complete = bool(data.get("ok")) and data.get("frames") == shot.count == len(numbers)
            except (OSError, ValueError):
                pass
        return shot

    def path(self, frame):
        return SHOTS / self.name / f"{frame:05d}.jpg"


@dataclass
class Clip:
    index: int
    shot: str                                      # None = black
    start: int                                     # first film frame
    first: int                                     # source range [first, last)
    last: int
    xfade: int = 0
    fade_in: int = 0
    fade_out: int = 0
    db: float = 0.0
    mute: bool = False
    tail: float = 0.35
    source: Shot = None

    @property
    def length(self): return self.last - self.first
    @property
    def end(self): return self.start + self.length
    @property
    def missing(self):
        """Source frames of this clip that do not exist (yet)."""
        return 0 if self.shot is None else max(0, self.last - max(self.first, self.source.count))


@dataclass
class Title:
    start: int
    end: int
    text: str
    sub: str = ""
    style: str = "gross"
    y: float = None
    size: float = 1.0
    fade_in: int = 18
    fade_out: int = 18

    def opacity(self, f):
        """Smoothstep, 0 just outside [start, end)."""
        if not self.start <= f < self.end:
            return 0.0
        k = min((f - self.start + 1) / (self.fade_in + 1), (self.end - f) / (self.fade_out + 1), 1.0)
        return k * k * (3 - 2 * k)


def load_edl(path=None):
    spec = importlib.util.spec_from_file_location("trailer_edl", path or Path(__file__).with_name("edl.py"))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class Cut:
    def __init__(self, path=None, strict=False):
        self.edl = load_edl(path)
        self.fps = self.edl.FPS
        self.errors, self.warnings, self.clips = [], [], []
        self._build()
        if self.errors:
            raise CutError("Schnittliste fehlerhaft:\n  " + "\n  ".join(self.errors))
        for c in self.clips:
            if c.missing:
                what = "fehlt" if not c.source.count else f"unvollständig ({c.source.count} Bilder da)"
                self.warnings.append(f"{c.shot}: {what}, {c.missing} von {c.length} Bildern als Platzhalter")
        self.titles = {lang: self._titles(lang) for lang in ("de", "en")}
        if self.errors:
            raise CutError("Titel fehlerhaft:\n  " + "\n  ".join(self.errors))
        if strict and any(c.missing for c in self.clips):
            raise CutError("--strict: es fehlen Bilder:\n  " + "\n  ".join(self.warnings))

    # ------------------------------------------------------------------------------------------------ clips
    def _build(self):
        rows, shots, position = self.edl.CLIPS, {}, 0
        for i, row in enumerate(rows):
            name, label = row.get("shot"), f"Clip {i + 1} ({row.get('shot')})"
            if set(row) - CLIP_KEYS:
                self.errors.append(f"{label}: unbekannte Angaben {sorted(set(row) - CLIP_KEYS)}")
            first, xfade = int(row.get("in", 0)), int(row.get("xfade", 0))
            following = int(rows[i + 1].get("xfade", 0)) if i + 1 < len(rows) else 0
            start = position - xfade
            if ("out" in row) == ("until" in row):
                self.errors.append(f"{label}: genau eines von out / until angeben"); return
            last = int(row["out"]) if "out" in row else first + round(row["until"] * self.fps) - start + following
            source = shots.setdefault(name, Shot.load(name)) if name else None
            clip = Clip(i, name, start, first, last, xfade, int(row.get("fade_in", 0)), int(row.get("fade_out", 0)),
                        float(row.get("db", 0)), bool(row.get("mute_sounds", False)), float(row.get("tail", .35)), source)
            if first < 0 or last <= first:
                self.errors.append(f"{label}: leerer Bildbereich [{first}, {last})"); return
            if xfade < 0 or (i == 0 and xfade):
                self.errors.append(f"{label}: xfade {xfade} hier nicht möglich")
            if xfade + following > clip.length:
                self.errors.append(f"{label}: {clip.length} Bilder sind kürzer als seine beiden Kreuzblenden")
            if source and source.complete and last > source.count:
                self.errors.append(f"{label}: braucht Bilder bis {last - 1}, vorhanden sind 0 … {source.count - 1} "
                                   f"({last - source.count} zu viel)")
            self.clips.append(clip)
            position = clip.end
        self.frames = position

    # ------------------------------------------------------------------------------------------------ times
    def when(self, value, what="Zeit"):
        """Film frame (int) of a time: film seconds, (shot,) = start of the clip, or (shot, source frame)."""
        if isinstance(value, (int, float)):
            return round(value * self.fps)
        shot, frame = value[0], value[1] if len(value) > 1 else None
        clips = [c for c in self.clips if c.shot == shot]
        for c in clips:
            if frame is None or c.first <= frame < c.last:
                return c.start + (0 if frame is None else frame - c.first)
        raise CutError(f"{what}: {value} kommt im Schnitt nicht vor"
                       + (f" (verwendet: {[(c.first, c.last) for c in clips]})" if clips else ""))

    def _titles(self, lang):
        titles = []
        for i, row in enumerate(self.edl.TITLES):
            label = f"Titel {i + 1} ({row.get(lang, '?')!r})"
            if set(row) - TITLE_KEYS or lang not in row:
                self.errors.append(f"{label}: Angaben prüfen {sorted(set(row) - TITLE_KEYS)}"); continue
            a, b = self.when(row["at"], label), self.when(row["to"], label)
            t = Title(a, b, row[lang], row.get("sub_" + lang, ""), row.get("style", "gross"), row.get("y"),
                      row.get("size", 1.0), round(row.get("fade_in", .3) * self.fps),
                      round(row.get("fade_out", .3) * self.fps))
            if not 0 <= a < b <= self.frames:
                self.errors.append(f"{label}: {a}…{b} liegt nicht im Film (0…{self.frames})")
            elif t.fade_in + t.fade_out > b - a:
                self.errors.append(f"{label}: kürzer als seine Blenden")
            if titles and titles[-1].end > a:
                self.warnings.append(f"{label}: beginnt, bevor der vorige Titel weg ist")
            titles.append(t)
        return titles

    def cues(self):
        """Cue table for music.py, in seconds."""
        convert = lambda v, k: ([convert(x, k) for x in v] if isinstance(v, list)
                                else round(self.when(v, f"CUES[{k!r}]") / self.fps, 4))
        table = {k: convert(v, k) for k, v in self.edl.CUES.items()}
        table["end"] = round(self.frames / self.fps, 4)
        return table

    # ----------------------------------------------------------------------------------------------- picture
    def sources(self, f):
        """What film frame f shows: [(clip, source frame, weight)], weights sum to 1 except in fades from / to black."""
        layers = []
        for c in self.clips:
            if c.start <= f < c.end:
                k, light = f - c.start, 1.0
                if c.fade_in:
                    light = min(light, k / c.fade_in)
                if c.fade_out:
                    light = min(light, (c.length - 1 - k) / c.fade_out)
                if k < c.xfade:                                         # only ever two clips overlap
                    mix = (k + 1) / (c.xfade + 1)
                    layers = [(a, b, w * (1 - mix)) for a, b, w in layers] + [(c, c.first + k, mix * light)]
                else:
                    layers.append((c, c.first + k, light))
        return layers

    def describe(self):
        """The resolved cut as plain data: stored next to each rendered file and compared by check.py."""
        return [dict(shot=c.shot, start=c.start, first=c.first, last=c.last, xfade=c.xfade, fade_in=c.fade_in,
                     fade_out=c.fade_out, stamp=c.source.stamp if c.source else 0, missing=c.missing) for c in self.clips]

    def table(self):
        lines = [f"{'Clip':<18}{'Film s':>16}{'Bilder':>8}{'in':>6}{'out':>6}{'da':>6}  Übergang"]
        for c in self.clips:
            how = f"Kreuzblende {c.xfade}" if c.xfade else "Schnitt"
            how += f", Aufblende {c.fade_in}" * bool(c.fade_in) + f", Abblende {c.fade_out}" * bool(c.fade_out)
            have = "-" if c.shot is None else ("FEHLT" if not c.source.count else
                                               str(c.source.count) + "?" * (not c.source.complete))
            lines.append(f"{c.shot or '(schwarz)':<18}{c.start / self.fps:8.3f}{c.end / self.fps:8.3f}{c.length:8}"
                         f"{c.first:6}{c.last:6}{have:>6}  {how}")
        return "\n".join(lines + [f"Summe: {self.frames} Bilder = {self.frames / self.fps:.3f} s"])


def plain(text):
    return re.sub(r"[{}]", "", text).replace("\n", " / ")


def add_common(parser):
    parser.add_argument("--edl", help="andere Schnittliste statt edl.py")
    parser.add_argument("--strict", action="store_true", help="fehlende Bilder sind ein Fehler statt Platzhalter")


def main():
    parser = argparse.ArgumentParser(description="Schnittliste prüfen und anzeigen")
    add_common(parser)
    args = parser.parse_args()
    cut = Cut(args.edl, args.strict)
    print(cut.table())
    for lang, titles in cut.titles.items():
        print(f"\nTitel {lang}")
        for t in titles:
            print(f"  {t.start / cut.fps:7.2f} {t.end / cut.fps:7.2f}  {t.style:<6} {plain(t.text)}"
                  + (f" | {t.sub}" if t.sub else ""))
    print("\nMusik:", json.dumps(cut.cues()))
    for w in cut.warnings:
        print("ACHTUNG", w)


if __name__ == "__main__":
    main()
