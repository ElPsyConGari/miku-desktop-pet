"""Rebuild original instrumental demos and piano samples. Requires Python, NumPy and ffmpeg."""
import argparse
import functools
import json
import math
import os
from pathlib import Path
import shutil
import subprocess
import wave

import numpy as np

HERE = Path(__file__).resolve().parent
OUT = HERE / "public-assets"
RATE = 44100
TAU = 2 * np.pi
SEED = 349872
SONGS = [
    ("trial-breeze", "青空练习曲", 160, .255, 40),
    ("trial-lights", "星灯拍手歌", 154, .205, 44),
]
# MIDI harmony is written independently for each piece. The first ostinato
# leaves spaces for the player, the second answers the backbeat with claps.
BREEZE = [(48, [64, 67, 71]), (43, [62, 67, 71]), (45, [60, 64, 69]), (41, [60, 65, 69]),
          (50, [62, 65, 69]), (45, [60, 64, 69]), (41, [60, 64, 69]), (43, [62, 67, 71])]
LIGHTS = [(45, [60, 64, 67]), (41, [57, 60, 64]), (48, [60, 64, 67]), (43, [59, 62, 67]),
          (50, [62, 65, 69]), (45, [60, 64, 69]), (41, [57, 60, 65]), (40, [59, 64, 68])]
# These monophonic phrases use absolute concert pitches and bar-relative beat offsets.
BREEZE_PITCH = [
    [(72,76,79,76), (74,71,67), (69,72,76,74), (72,69,65), (69,74,77,76), (72,69,76), (77,76,72,69), (71,74,67)],
    [(76,79,83), (81,79,74,71), (76,72,69), (69,72,77,76), (74,77,81), (79,76,72,69), (72,69,77), (74,71,67,71)],
    [(79,76,74,72), (74,79,83), (81,76,72,76), (77,72,69), (74,77,76,69), (72,76,81), (77,76,72,65), (71,74,72)],
]
LIGHTS_PITCH = [
    [(69,69,76,72), (77,72,69), (67,72,76,79), (74,71,67), (74,69,77,74), (72,76,69), (77,72,69,65), (68,71,76)],
    [(81,76,72), (77,81,77,72), (79,76,72), (71,74,79,74), (77,74,69), (76,81,76,72), (69,72,77), (76,71,68,71)],
    [(72,76,81,79), (77,72,69), (76,79,76,72), (74,67,71), (74,77,81,77), (76,72,69), (72,77,69,65), (71,68,69)],
]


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
        codec = ["-c:a", "libvorbis", "-q:a", "6"] if path.suffix == ".ogg" else ["-c:a", "libmp3lame", "-b:a", "160k"]
        subprocess.run([ffmpeg(), "-v", "error", "-y", "-f", "s16le", "-ar", str(RATE), "-ac", str(channels),
                        "-i", "pipe:0", "-map_metadata", "-1", "-fflags", "+bitexact", *codec, str(path)],
                       input=pcm(data), check=True)


@functools.lru_cache(maxsize=400)
def tone(instrument, midi, ms):
    sustain = ms / 1000
    tail = {"bass": .06, "pad": .15, "pluck": .16, "lead": .12, "bell": .42, "piano": .25, "tine": .30}[instrument]
    t = np.arange(round((sustain + tail) * RATE)) / RATE
    f = 440 * 2 ** ((midi-69) / 12)
    p = TAU * f * t
    if instrument == "tine":
        # Sparse steel comb partials and a short clean attack.
        x = np.sin(p)*np.exp(-t*2.5) + .18*np.sin(2.005*p)*np.exp(-t*5.8)
        x += .13*np.sin(4.18*p)*np.exp(-t*12) + .045*np.sin(6.32*p)*np.exp(-t*19)
        attack = .0025
    elif instrument == "piano":
        x = np.zeros_like(t)
        for harmonic, strength in enumerate([1, .34, .21, .11, .067, .035], 1):
            h = harmonic * math.sqrt(1 + .00013*harmonic**2)
            x += strength * (.78*np.sin(h*p) + .22*np.sin(h*p*1.0018)) * np.exp(-t*(.95 + .85*harmonic))
        attack = .006
    elif instrument == "bass":
        x = (np.sin(p) + .21*np.sin(2*p)*np.exp(-t*6) + .06*np.sin(3*p))*np.exp(-1.25*t)
        attack = .009
    elif instrument == "pad":
        x = (.85*np.sin(p)+.15*np.sin(p*1.0026)+.11*np.sin(2*p))*np.exp(-1.6*t)
        attack = .032
    elif instrument == "lead":
        x = np.sin(p + .28*np.sin(2*p)*np.exp(-t*4)) + .13*np.sin(p*2)*np.exp(-t*3)
        x *= np.exp(-1.2*t)
        attack = .009
    elif instrument == "bell":
        x = np.sin(p)*np.exp(-4*t)+.21*np.sin(2.01*p)*np.exp(-8*t)+.1*np.sin(3.5*p)*np.exp(-13*t)
        attack = .005
    else:
        x = (np.sin(p) + .2*np.sin(2*p) + .07*np.sin(3*p))*np.exp(-t*7)
        attack = .005
    env = np.minimum(t/attack, 1) * np.maximum(0, 1 - np.maximum(t-sustain, 0)/tail)**2
    return (x*env).astype("f4")


@functools.lru_cache(maxsize=16)
def drum(name):
    length = {"kick": .23, "rim": .13, "clap": .19, "hat": .070, "open": .17}[name]
    t = np.arange(round(length*RATE))/RATE
    rng = np.random.default_rng(SEED+sum(map(ord, name)))
    raw = rng.normal(0, .6, len(t))
    noise = np.r_[0., np.diff(raw)] * .65
    if name == "kick":
        x = np.sin(TAU*(48*t + 75*(1-np.exp(-t*30))/30))*np.exp(-t*18)
        x += .10*noise*np.exp(-t*152)
    elif name == "clap":
        x = noise*(.66*np.exp(-t*30))
        for d in [.009, .018, .032]:
            x += noise*.42*np.exp(-np.maximum(t-d, 0)*180)*(t>d)
    elif name == "rim":
        x = np.sin(TAU*570*t)*np.exp(-t*60)*.47 + noise*np.exp(-t*30)*.52
    else:
        x = noise*np.exp(-t*(28 if name=="open" else 75))*.82
    return (x*np.minimum(t/.0015, 1)*np.minimum((length-t)/.01, 1)).astype("f4")


def put(audio, sec, sample, gain, pan=0):
    i = round(sec*RATE)
    frames = min(len(sample), len(audio)-i)
    if frames<=0:
        return
    angle = (1+pan)*np.pi/4
    for channel, level in enumerate((np.cos(angle), np.sin(angle))):
        audio[i:i+frames,channel] += sample[:frames] * (gain*level)


def finish(audio):
    stereo = audio.copy()
    for delay, amount in [(.057, .065), (.103, .038)]:
        n = round(delay*RATE)
        stereo[n:] += amount*audio[:-n, ::-1]
    stereo *= min(1.48, 1.04 / np.max(abs(stereo)))
    return (np.tanh(.94*stereo) * (.88/max(.001, np.max(abs(np.tanh(.94*stereo)))))).astype("f4")


def render(index):
    code, title, bpm, offset, bars = SONGS[index]
    beat = 60/bpm
    length = offset+bars*4*beat+.8
    backing = np.zeros((round(length*RATE), 2), "f4")
    melody = np.zeros_like(backing)
    score = {"title": title, "bpm": bpm, "notes": [], "sections": [], "names": []}
    harmony = (BREEZE, LIGHTS)[index]
    tune = (BREEZE_PITCH, LIGHTS_PITCH)[index]
    def note(track, instrument, pitch, at, duration, gain, pan=0):
        put(track, offset+at*beat, tone(instrument, pitch, round(duration*beat*1000)), gain, pan)
    for bar in range(bars):
        b = bar*4
        if bar==bars-1:
            root, chord = (48,[60,64,67]) if index==0 else (45,[60,64,69])
        else:
            root, chord = harmony[bar%8]
        phrase = [0,1,0,2,1,2][bar//8]
        if bar in [0,8,16,24,32,40]:
            score["sections"].append(len(score["notes"]))
            score["names"].append(["开场","第一主题","回应","第二主题","再现","尾声"][bar//8])
        if bar==bars-1:
            pitches, times, lengths = ((72,) if not index else (69,)), (0,), (3.15,)
        else:
            pitches = tune[phrase][bar%8]
            if index==0:
                times = (0,1,2,3.25) if len(pitches)==4 else (0,1.5,2.5)
            else:
                times = (.5,1.25,2.5,3.25) if len(pitches)==4 else (0,1.5,3)
            lengths = tuple((v-u)*.82 for u,v in zip(times, (*times[1:],3.95)))
        for at, pitch, duration in zip(times, pitches, lengths):
            instrument = ("lead" if phrase==1 else "piano") if not index else ("lead" if phrase==2 else "pluck")
            note(melody,instrument,pitch,b+at,duration,.36 if not index else .39, -.07 if not index else .065)
            if bar//8>=2 and bar%4==3 and pitch<=76 and bar<bars-1:
                note(melody,"bell",pitch+12,b+at+.03,min(.45,duration),.052,.41)
            score["notes"].append([round((offset+(b+at)*beat)*1000),round(duration*beat*1000),pitch])
        # In the closing bar a long tonic replaces the rhythm section.
        last = bar==bars-1
        for k,pitch in enumerate(chord):
            for at in ([0] if last or not index else [.5,2.5]):
                note(backing,"pad",pitch,b+at,2.8 if last else (2.5 if not index else .68),.080 if not index else .095,(k-1)*.42)
        bassline = [(0,root,2.8)] if last else ([(0,root,.85),(1.5,root+7,.41),(2,root,.82),(3.25,root+12,.48)] if index else [(0,root,1.42),(2,root+7,.73),(3.25,root,.46)])
        for at,pitch,duration in bassline:
            note(backing,"bass",pitch,b+at,duration,.275 if index else .235)
        if last:
            continue
        for ar,at in enumerate(([.5,1.5,2.5,3.5] if not index else [.75,1.75,2.5,3.75])):
            if bar<4 and ar%2: continue
            note(backing,"bell" if not index else "pluck",chord[(bar+ar)%3]+(12 if not index else 0),
                 b+at,.30,.095 if not index else .115,.34 if ar%2 else -.38)
        for at in ((0,2) if not index or bar<8 else (0,1.5,2,3.5)):
            put(backing,offset+(b+at)*beat,drum("kick"),.38 if index else .29)
        for at in [1,3]:
            put(backing,offset+(b+at)*beat,drum("clap" if index else "rim"),.265 if index else .21,.04)
        for step in range(8):
            if bar<4 and step%2==0: continue
            put(backing,offset+(b+.5*step)*beat,drum("open" if step==7 and bar%4==3 else "hat"),
                .095 if step%2 else .048, .31)
    dest = OUT/"music/native"/(code+".ogg")
    write_audio(dest,finish(backing+melody))
    if not index:
        write_audio(OUT/"YYBPiano/patchwork.wav",finish(backing))
        (OUT/"YYBPiano/patchwork.json").write_text(json.dumps(score,ensure_ascii=False,indent=1),encoding="utf8")
    print(f"{title}: {length:.3f}s, {len(score['notes'])} melody notes, {bars} bars",flush=True)
    return dict(id=code,title=title,artist="初音桌宠试玩版",seconds=round(len(backing)/RATE,6),source="原创器乐示例")


def samples():
    path = OUT/"YYBPiano"
    for name,midi in zip(("c4","fs4","c5","fs5","c6"),(60,66,72,78,84)):
        x = tone("piano",midi,2300)
        write_audio(path/(name+".mp3"),x*(.78/max(abs(x))))
    for midi in range(48,89):
        x = tone("tine",midi,1380)
        write_audio(path/"music-box"/f"{midi}.wav", x*(.70/max(abs(x))))


if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out",type=Path,default=OUT)
    args=parser.parse_args()
    OUT=args.out
    playlist=[render(index) for index in range(2)]
    (OUT/"music/playlist.json").write_text(json.dumps(playlist,ensure_ascii=False,indent=2),encoding="utf8")
    samples()
