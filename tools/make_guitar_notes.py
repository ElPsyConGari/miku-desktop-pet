"""Render a clean plucked electric guitar at the actual fret/string positions used by the pet."""
from pathlib import Path
import math
import wave

import numpy as np

OUT = Path(__file__).resolve().parents[1] / "MateEngine/MateEngineX_Data/StreamingAssets/YYBAudio"
RATE = 44100
# Pitch, MIDI number, open string MIDI number. These shapes stay around the fifth fret.
NOTES = [("c4", 60, 55), ("d4", 62, 55), ("e4", 64, 59), ("f4", 65, 59),
         ("g4", 67, 59), ("a4", 69, 64), ("b4", 71, 64)]


def pluck(midi, open_string):
    frequency = 440 * 2 ** ((midi - 69) / 12)
    length = 2 ** (-(midi - open_string) / 12)
    t = np.arange(round(RATE * 2.25)) / RATE
    pick, pickup = .124 / length, .19 / length
    signal = np.zeros_like(t)
    for n in range(1, min(53, int(13500 / frequency))):
        # A triangular displacement excites the string. The pickup senses local velocity.
        amplitude = math.sin(math.pi * n * pick) * math.sin(math.pi * n * pickup) / n
        amplitude *= math.exp(-.072 * n)
        decay = 2.42 + .35 * n + .012 * n * n
        signal += amplitude * np.sin(2 * math.pi * frequency * n * t) * np.exp(-decay * t)
    # A brief pick attack and a smooth end. The dry signal leaves room for overlapping notes.
    signal *= (1 - np.exp(-t / .0017)) * np.minimum(1, (t[-1] - t) / .07)
    signal *= .64 / np.max(np.abs(signal))
    return np.rint(signal * 32767).astype("<i2")


if __name__ == "__main__":
    for name, midi, open_string in NOTES:
        with wave.open(str(OUT / f"guitar-note-{name}.wav"), "wb") as wav:
            wav.setparams((1, 2, RATE, 0, "NONE", "not compressed"))
            wav.writeframes(pluck(midi, open_string).tobytes())
