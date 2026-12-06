"""Generate the 5 piano and 41 music-box single notes for free play."""
import argparse
import math
import os
from pathlib import Path
import shutil
import subprocess
import wave

import numpy as np

HERE = Path(__file__).resolve().parent
RATE = 44100
TAU = 2 * np.pi


def ffmpeg():
    found = os.environ.get("FFMPEG") or shutil.which("ffmpeg")
    if found:
        return found
    built = list((HERE.parent / "tools/build/capture-python/imageio_ffmpeg/binaries").glob("ffmpeg*.exe"))
    if built:
        return str(built[0])
    raise RuntimeError("Install ffmpeg on PATH or set FFMPEG to its executable.")


def pcm(data):
    return (np.clip(data, -1, 1) * 32767).round().astype("<i2").tobytes()


def write_audio(path, data):
    path.parent.mkdir(exist_ok=True, parents=True)
    channels = 1 if data.ndim == 1 else data.shape[1]
    if path.suffix == ".wav":
        with wave.open(str(path), "wb") as w:
            w.setparams((channels, 2, RATE, 0, "NONE", ""))
            w.writeframes(pcm(data))
    else:
        codec = ["-c:a", "libmp3lame", "-b:a", "160k"]
        subprocess.run([ffmpeg(), "-v", "error", "-y", "-f", "s16le", "-ar", str(RATE), "-ac", str(channels),
                        "-i", "pipe:0", "-map_metadata", "-1", "-fflags", "+bitexact", *codec, str(path)],
                       input=pcm(data), check=True)


def tone(instrument, midi, ms):
    sustain = ms / 1000
    tail = {"piano": .25, "tine": .30}[instrument]
    t = np.arange(round((sustain + tail) * RATE)) / RATE
    f = 440 * 2 ** ((midi-69) / 12)
    p = TAU * f * t
    if instrument == "tine":
        # Sparse steel comb partials and a short clean attack.
        x = np.sin(p)*np.exp(-t*2.5) + .18*np.sin(2.005*p)*np.exp(-t*5.8)
        x += .13*np.sin(4.18*p)*np.exp(-t*12) + .045*np.sin(6.32*p)*np.exp(-t*19)
        attack = .0025
    else:
        x = np.zeros_like(t)
        for harmonic, strength in enumerate([1, .34, .21, .11, .067, .035], 1):
            h = harmonic * math.sqrt(1 + .00013*harmonic**2)
            x += strength * (.78*np.sin(h*p) + .22*np.sin(h*p*1.0018)) * np.exp(-t*(.95 + .85*harmonic))
        attack = .006
    env = np.minimum(t/attack, 1) * np.maximum(0, 1 - np.maximum(t-sustain, 0)/tail)**2
    return (x*env).astype("f4")


def samples(path):
    for name,midi in zip(("c4","fs4","c5","fs5","c6"),(60,66,72,78,84)):
        x = tone("piano",midi,2300)
        write_audio(path/(name+".mp3"),x*(.78/max(abs(x))))
    for midi in range(48,89):
        x = tone("tine",midi,1380)
        write_audio(path/"music-box"/f"{midi}.wav", x*(.70/max(abs(x))))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, default=HERE/"public-assets/YYBPiano")
    samples(parser.parse_args().out)
