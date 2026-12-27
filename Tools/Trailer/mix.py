"""Builds the sound of the trailer: score + the sounds the game played in the used frames + hand placed sounds.

    mix.py [--edl FILE] [--music FILE] [--stems]      -> Builds/Trailer2/out/mix.wav, mix_bericht.json

Film time of a recorded sound = clip start + sound time - in / 60. Every sound comes from the game's own WAV files
(Assets/_Game/Art/Audio, found through Tools/Audio/manifest.json) at the loudness the game gives it. The score is
computed again by music.py whenever the cut moved one of its cues. Nobody has to listen for the numbers in the report;
somebody has to listen before it is published.
"""
import argparse
import fnmatch
import hashlib
import json
import subprocess
import sys
import wave
from collections import Counter
from functools import lru_cache
from pathlib import Path

import imageio_ffmpeg
import numpy as np
from scipy.ndimage import maximum_filter1d
from scipy.signal import resample_poly

sys.dont_write_bytecode = True
from cut import AUDIO, OUT, ROOT, WORK, Cut  # noqa: E402
from music import apply_gain, db, follow, integrated_lufs, kweight, limiter, true_peak  # noqa: E402

SR, H = 48000, 48                                  # gain curves run in 1 ms steps
TARGET, CEILING = -14.0, -1.6                      # LUFS; dBTP to start with, lowered until the AAC stays below …
AAC_PEAK = -1.1                                    # … this dBTP: the encoder overshoots the peaks of the WAV
DUCK_MAX, DUCK_FROM, DUCK_RATIO = 5.0, -21.0, .5   # dB the score gives way, from this effect loudness on
SAME_GAP = .055                                    # s between two sounds of one name; the rest is dropped
CROWD = .22                                        # s in which sounds of one name share their loudness
EDGE_IN, EDGE_OUT = .02, .4                        # fades of the whole sum
CATALOGUE = {s["id"]: s for s in json.loads((ROOT / "Tools/Audio/manifest.json").read_text(encoding="utf-8"))["klaenge"]}


def read_wav(path):
    with wave.open(str(path)) as w:
        rate, channels, width, raw = w.getframerate(), w.getnchannels(), w.getsampwidth(), w.readframes(w.getnframes())
    if width == 3:
        b = np.frombuffer(raw, np.uint8).reshape(-1, 3).astype(np.int32)
        x = ((b[:, 0] << 8 | b[:, 1] << 16 | b[:, 2] << 24) >> 8) / 2 ** 23
    elif width == 2:
        x = np.frombuffer(raw, np.int16) / 32768
    else:
        raise SystemExit(f"{path}: nur 16 oder 24 Bit")
    x = x.reshape(-1, channels)
    return x if rate == SR else resample_poly(x, SR // np.gcd(SR, rate), rate // np.gcd(SR, rate), axis=0)


@lru_cache(maxsize=None)
def sample(name, turn):
    """(audio, gain in dB that gives it the loudness of the game, loop?) of a catalogue name; variants take turns."""
    entry = CATALOGUE[name]
    k = turn % len(entry["dateien"])
    return read_wav(AUDIO / entry["ordner"] / entry["dateien"][k]), entry["ziel"] - entry["laut"][k], entry["schleife"]


def looped(x, n):
    """x repeated to n samples. The game's loops are seamless, so they are simply put end to end."""
    return np.tile(x, (int(np.ceil(n / len(x))), 1))[:n]


def ramp(x, fade_in, fade_out):
    a, b = min(int(fade_in * SR), len(x)), min(int(fade_out * SR), len(x))
    if a:
        x[:a] *= np.sin(np.linspace(0, np.pi / 2, a))[:, None] ** 2
    if b:
        x[-b:] *= np.cos(np.linspace(0, np.pi / 2, b))[:, None] ** 2
    return x


class Desk:
    def __init__(self, cut):
        self.cut, self.n = cut, round(cut.frames * SR / cut.fps)
        self.bus = np.zeros((self.n, 2))
        self.missing, self.notes = Counter(), []
        self.per_clip = [Counter() for _ in cut.clips]
        self.muted = Counter()

    def put(self, second, x, gain_db, pan=0.0):
        """Constant power pan for mono, balance for stereo; what lies outside the film is cut."""
        angle = (np.clip(pan, -1, 1) + 1) * np.pi / 4
        sides = np.array([np.cos(angle), np.sin(angle)]) * (1 if x.shape[1] == 1 else np.sqrt(2))
        a = round(second * SR)
        skip = max(0, -a)
        part = x[skip:skip + self.n - max(a, 0)] * np.minimum(sides, 1) * db(gain_db)
        self.bus[max(a, 0):max(a, 0) + len(part)] += part

    def level(self, name):
        return sum(v for pattern, v in getattr(self.cut.edl, "SOUND_LEVEL", {}).items() if fnmatch.fnmatchcase(name, pattern))

    def recorded(self):
        fps, mute = self.cut.fps, self.cut.edl.SOUND_MUTE
        for clip in self.cut.clips:
            if clip.shot is None or clip.mute:
                continue
            by_name = {}
            for t, name in sorted(clip.source.sounds):
                if not clip.first / fps <= t < clip.last / fps:
                    continue
                if any(fnmatch.fnmatchcase(name, m) for m in mute):
                    self.muted[name] += 1
                elif name not in CATALOGUE:
                    self.missing[name] += 1
                elif not by_name.get(name) or t - by_name[name][-1] >= SAME_GAP:
                    by_name.setdefault(name, []).append(t)
            for name, times in by_name.items():
                for k, t in enumerate(times):
                    crowd = sum(abs(t - u) < CROWD for u in times)
                    x, gain, loop = sample(name, k)
                    room = clip.last / fps - t                                # until the cut …
                    length = min(len(x) / SR, room + clip.tail) if not loop else room
                    part = ramp(x[:round(length * SR)].copy() if not loop else looped(x, round(length * SR)),
                                .02 if loop else 0, .05 if loop or length < len(x) / SR - 1e-3 else 0)
                    if length > room > 0 and not loop:                        # … and fade away behind it
                        behind = len(part) - round(room * SR)
                        part[-behind:] *= np.linspace(1, 0, behind)[:, None] ** 2
                    pan = 0.0 if len(times) == 1 else .3 * np.sin(2.4 * k + len(name))
                    self.put(clip.start / fps + t - clip.first / fps, part,
                             gain + clip.db + self.level(name) - 10 * np.log10(crowd), pan)
                    self.per_clip[clip.index][name] += 1

    def placed(self):
        fps = self.cut.fps
        for i, row in enumerate(self.cut.edl.SOUNDS):
            label = row.get("name") or row.get("file")
            unknown = set(row) - {"at", "shot", "frame", "name", "file", "db", "pan", "dur", "fade_in", "fade_out"}
            if unknown or ("at" in row) == ("shot" in row) or not label:
                raise SystemExit(f"SOUNDS Zeile {i + 1} ({label}): Angaben prüfen {sorted(unknown)}")
            if "name" in row and label not in CATALOGUE:
                self.missing[label] += 1
                continue
            x, gain, loop = sample(label, i) if "name" in row else (read_wav(ROOT / label), 0.0, False)
            spots = []
            if "at" in row:
                f = self.cut.when(row["at"], f"SOUNDS {label}")
                inside = [c for c in self.cut.clips if c.start <= f < c.end]
                spots.append((f, None, inside[-1] if inside else None))
            else:
                for c in self.cut.clips:
                    if c.shot == row["shot"]:
                        frame = row.get("frame", c.first)
                        if c.first <= frame < c.last:
                            spots.append((c.start + frame - c.first, c.end, c))
            if not spots:
                self.notes.append(f"{label}: Einstellung {row.get('shot')} Bild {row.get('frame')} kommt im Schnitt nicht vor")
            for f, end, clip in spots:
                length = row.get("dur")
                if length is None:
                    length = (end - f) / fps if loop and end else len(x) / SR
                n = round(length * SR)
                part = looped(x, n) if loop else x[:n].copy()
                cutoff = loop or n < len(x)
                part = ramp(np.array(part), row.get("fade_in", .06 if loop else 0), row.get("fade_out", .1 if cutoff else 0))
                self.put(f / fps, part, gain + row.get("db", 0) + (clip.db if clip else 0), row.get("pan", 0))
                if clip:
                    self.per_clip[clip.index][label + "*"] += 1


def score(cut, given):
    """The music for this cut, computed anew only when a cue or music.py changed."""
    fixed = given or cut.edl.MUSIC
    if fixed:
        path = Path(fixed) if Path(fixed).is_absolute() else ROOT / fixed
        return read_wav(path), str(path)
    cues, maker = json.dumps(cut.cues(), indent=1), Path(__file__).with_name("music.py")
    path, table = WORK / "music/score_schnitt.wav", WORK / "music/score_schnitt_cues.json"
    stamp = json.dumps({"cues": json.loads(cues), "maker": hashlib.sha1(maker.read_bytes()).hexdigest()}, indent=1)
    done = path.with_suffix(".stand.json")
    if not (path.exists() and done.exists() and done.read_text() == stamp):
        print("Musik wird für diesen Schnitt neu gerechnet …", flush=True)
        table.write_text(cues)
        subprocess.run([sys.executable, str(maker), str(path), "--cues", str(table), "--bits", "24"], check=True)
        done.write_text(stamp)
    return read_wav(path), str(path)


def short_db(x, window=.4):
    """K-weighted loudness in 1 ms steps, a window of `window` seconds that looks both ways."""
    p = (kweight(x) ** 2).sum(1)
    m = len(p) // H
    p = p[:m * H].reshape(m, H).mean(1)
    k = int(window * 1000)
    return -.691 + 10 * np.log10(np.convolve(p, np.ones(k) / k, "same") + 1e-9)


def loud(x):
    return round(float(integrated_lufs(x)), 1) if len(x) >= SR // 2 and np.abs(x).max() > 1e-5 else None


def write24(path, x):
    v = np.clip(np.round(x * (2 ** 23 - 1)), -2 ** 23, 2 ** 23 - 1).astype("<i4")
    with wave.open(str(path), "wb") as w:
        w.setnchannels(2); w.setsampwidth(3); w.setframerate(SR)
        w.writeframes(v.reshape(-1).view(np.uint8).reshape(-1, 4)[:, :3].tobytes())


def aac_peak(path):
    """True peak (dBTP) of the file after the encoding that render.py uses."""
    ffmpeg = [imageio_ffmpeg.get_ffmpeg_exe(), "-v", "error"]
    coded = subprocess.run([*ffmpeg, "-i", str(path), "-c:a", "aac", "-b:a", "320k", "-f", "adts", "-"],
                           capture_output=True, check=True).stdout
    raw = subprocess.run([*ffmpeg, "-f", "aac", "-i", "-", "-f", "f32le", "-"], input=coded, capture_output=True, check=True).stdout
    return float(20 * np.log10(true_peak(np.frombuffer(raw, np.float32).reshape(-1, 2).astype(float))))


def main():
    parser = argparse.ArgumentParser(description="Tonspur bauen")
    parser.add_argument("--edl"); parser.add_argument("--music", help="fertige Musik statt der zum Schnitt gerechneten")
    parser.add_argument("--stems", action="store_true", help="Musik und Geräusche zusätzlich einzeln schreiben")
    args = parser.parse_args()
    cut = Cut(args.edl)
    desk = Desk(cut)
    desk.recorded()
    desk.placed()
    music, music_path = score(cut, args.music)
    if abs(len(music) - desk.n) > SR // 100:
        desk.notes.append(f"Musik ist {len(music) / SR:.2f} s lang, der Film {desk.n / SR:.2f} s; gekürzt bzw. aufgefüllt")
    music = np.concatenate([music, np.zeros((max(0, desk.n - len(music)), 2))])[:desk.n]

    effects = desk.bus * db(cut.edl.SFX_DB)
    dips = np.zeros(desk.n // H)
    for a, b, depth in getattr(cut.edl, "SFX_DIPS", []):
        dips[round(cut.when(a) / cut.fps * 1000):round(cut.when(b) / cut.fps * 1000)] = depth
    k = 60
    effects = apply_gain(effects, np.convolve(np.pad(dips, k, "edge"), np.ones(k) / k, "same")[k:-k])
    effects = limiter(effects, -2.0)                                  # crowds of sounds may not push the sum
    music = music * db(cut.edl.MUSIC_DB)
    want = -np.clip((short_db(effects, .1) - DUCK_FROM) * DUCK_RATIO, 0, DUCK_MAX)
    duck = follow(-maximum_filter1d(-want, 40), .03, .35)             # looks 20 ms ahead, comes back in a third of a second
    ducked = apply_gain(music, duck)

    dry = ramp(ducked + effects, EDGE_IN, EDGE_OUT)
    OUT.mkdir(parents=True, exist_ok=True)
    gain, ceiling = 0.0, CEILING
    for _ in range(4):
        for _ in range(8):
            out = limiter(dry * db(gain), ceiling)
            error = TARGET - integrated_lufs(out)
            if abs(error) < .05:
                break
            gain += error
        out *= db(min(0, ceiling - 20 * np.log10(true_peak(out))))
        write24(OUT / "mix.wav", out)
        coded = aac_peak(OUT / "mix.wav")
        if coded <= AAC_PEAK:
            break
        ceiling -= coded - AAC_PEAK + .1
    if args.stems:
        write24(OUT / "mix_musik.wav", ducked * db(gain)); write24(OUT / "mix_geraeusche.wav", effects * db(gain) * .5)

    before = short_db(dry * db(gain), .05)
    after = short_db(out, .05)
    rows = []
    for c in cut.clips:
        a, b = (round(f * SR / cut.fps) for f in (c.start, c.end))
        rows.append(dict(clip=c.index + 1, einstellung=c.shot, von=round(c.start / cut.fps, 3), bis=round(c.end / cut.fps, 3),
                         klaenge=sum(desk.per_clip[c.index].values()), namen=dict(desk.per_clip[c.index]),
                         musik_lufs=loud(ducked[a:b] * db(gain)), geraeusche_lufs=loud(effects[a:b] * db(gain)),
                         summe_lufs=loud(out[a:b]), duck_db=round(float(duck[a // H:b // H].mean()), 1),
                         limiter_max_db=round(float((after - before)[a // H:b // H].min()), 1)))
    report = dict(sekunden=desk.n / SR, lufs=round(float(integrated_lufs(out)), 2),
                  true_peak_dbtp=round(float(20 * np.log10(true_peak(out))), 2), true_peak_nach_aac=round(coded, 2), gesamtverstaerkung_db=round(gain, 2),
                  musik=music_path, klaenge=sum(r["klaenge"] for r in rows), fehlende_namen=dict(desk.missing),
                  ausgefiltert=dict(desk.muted), hinweise=desk.notes + cut.warnings, clips=rows)
    (OUT / "mix_bericht.json").write_text(json.dumps(report, indent=1, ensure_ascii=False), encoding="utf-8")
    print(f"{'Clip':<16}{'von':>7}{'bis':>7}{'Klänge':>8}{'Musik':>8}{'Geräusch':>9}{'Summe':>7}{'Duck':>6}{'Limiter':>8}   LUFS")
    for r in rows:
        print(f"{r['einstellung'] or '(schwarz)':<16}{r['von']:7.2f}{r['bis']:7.2f}{r['klaenge']:8}"
              f"{r['musik_lufs'] or '-':>8}{r['geraeusche_lufs'] or '-':>9}{r['summe_lufs'] or '-':>7}{r['duck_db']:6}"
              f"{r['limiter_max_db']:8}")
    print(f"Summe {report['lufs']} LUFS, True Peak {report['true_peak_dbtp']} dBTP (nach AAC {report['true_peak_nach_aac']}), {report['klaenge']} Klänge, "
          f"fehlende Namen: {report['fehlende_namen'] or 'keine'}, ausgefiltert: {report['ausgefiltert']}")
    for note in desk.notes:
        print("ACHTUNG", note)
    print(OUT / "mix.wav")


if __name__ == "__main__":
    main()
