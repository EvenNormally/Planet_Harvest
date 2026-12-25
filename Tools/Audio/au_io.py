"""Planet Harvest · sound kit: files. WAV out (16 bit, dithered), PNG out. Needs numpy, nothing else."""
import struct
import wave
import zlib
import numpy as np

SR = 44100


def write_wav(path, x, rnd):
    """Signal -1 … 1 → 16-bit PCM with triangular dither (no distortion on quiet tails)."""
    dither = (rnd.random(x.shape) - rnd.random(x.shape)) / 32768.0
    data = np.clip(np.round((x + dither) * 32767.0), -32768, 32767).astype("<i2")
    with wave.open(path, "wb") as fh:
        fh.setnchannels(1 if x.ndim == 1 else x.shape[1])
        fh.setsampwidth(2)
        fh.setframerate(SR)
        fh.writeframes(data.tobytes())


def read_wav(path):
    """16-bit WAV → float (rate, signal)."""
    with wave.open(path, "rb") as fh:
        channels, rate, n = fh.getnchannels(), fh.getframerate(), fh.getnframes()
        if fh.getsampwidth() != 2:
            raise ValueError(f"{path}: not 16 bit")
        data = np.frombuffer(fh.readframes(n), dtype="<i2").astype(float) / 32768.0
    return rate, data if channels == 1 else data.reshape(-1, channels)


def write_png(path, pixels):
    """pixels: uint8 array (height, width, 3)."""
    height, width = pixels.shape[:2]
    raw = np.concatenate([np.zeros((height, 1), dtype=np.uint8), pixels.reshape(height, width * 3)], axis=1).tobytes()

    def chunk(kind, body):
        return struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body) & 0xFFFFFFFF)
    with open(path, "wb") as fh:
        fh.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0))
                 + chunk(b"IDAT", zlib.compress(raw, 6)) + chunk(b"IEND", b""))
