"""Build the free trial's avatar and Japanese voice pack from the project root.

Run with tools/speech-python/Scripts/python.exe tools/trial/make_public_assets.py.
The original private VRM and the private voice pack stay in their source directories.
"""
import argparse
import json
import os
from pathlib import Path
import shutil
import struct
import wave

import numpy as np
import pyopenjtalk


ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "trial/public-assets"
SOURCE_AUDIO = ROOT / "MateEngine/MateEngineX_Data/StreamingAssets/YYBAudio"
MODEL_GUIDE = "https://piapro.jp/license/character_guideline"

# A new script for the trial voice. The number is the event ID used by the player.
DIALOG = """01|おはようございます。|早上好。
02|おはよう、よく眠れた？|早呀，睡得好吗？
03|こんにちは。|你好呀。
04|こんばんは。|晚上好。
05|どうもありがとう。|多谢啦。
06|ありがとう。|谢谢你。
07|やったね！|太好了！
08|ちょっとくすぐったいよ。|有点痒哦。
09|こっちこっち！|这边，这边！
10|今日はどんな気分？|今天心情怎么样？
11|あ、ごめんね。|啊，抱歉啦。
12|ごめんなさい。|对不起。
13|いい感じだね。|感觉真好。
14|少し浮いてるね。|好像浮起来了呢。
15|ただいま。|我回来啦。
16|じゃあ、またね。|那就下次见。
17|また会おうね。|下次再见吧。
18|また明日。|明天见。
19|バイバイ！|拜拜！
20|おかえりなさい。|欢迎回来。
21|おかえり、待ってたよ。|回来啦，我一直在等你。
22|これ、好きだよ。|我喜欢这个。
23|気に入った？|你喜欢吗？
24|おしい！|就差一点！
25|もう一回やってみよう。|再试一次吧。
26|そこはいやだよ。|我不喜欢被碰那里。
27|ちょっと照れるよ。|有点害羞呢。
28|やめてね。|请停下来。
29|そこはだめだよ。|那里不可以哦。
30|だめ、手を離して。|不可以，把手放开吧。
31|そこは触らないでね。|别碰那里哦。
32|あれ、どうしたの？|咦，怎么啦？
33|そうだね、考えてみる。|嗯，我想想。
34|今、何の音がしたのかな。|刚才是什么声音呀？
35|どういたしまして。|不客气。
36|一緒に演奏しよう。|一起来演奏吧。
37|ねえ、聞いて。|欸，听我说。
38|ゆっくりしていってね。|坐会儿吧，慢慢来。
39|せーの、リズムに乗って！|预备，跟上节奏！
40|朝の空気、気持ちいいね。|早晨的空气真舒服。
41|おやすみなさい。|晚安。
42|今の、楽しかったね。|刚才真好玩。
43|次はきっとうまくいくよ。|下次一定能做到。
44|そんなに見られると照れるな。|你这么看着我，我会害羞的。
45|あと少しだったね。|刚才只差一点点。
47|こんにちは。調子はどう？|你好，今天怎么样？
48|おかえり。少し休もう。|回来啦，歇一会儿吧。
49|ありがとう、うれしいな。|谢谢你，好开心。
50|ふふ、ありがとね。|嘿嘿，谢谢啦。
51|いつでも声をかけて。|随时叫我哦。
52|そのまま、もうちょっと。|就这样，再来一会儿吧。
53|そこはやめて。お願い。|那里就别碰了，拜托啦。
54|だめだよ。手を離してね。|不可以哦，请松手。
55|おかえり。今日はどうだった？|欢迎回来，今天过得怎样？
56|楽しかったよ。またね！|今天真开心，下次见！
57|次はテンポを変えてみようか。|下次换个速度试试吧。
58|それ、どんな音がするかな。|那个会发出什么声音呀？
59|おはよう、今日もよろしくね。|早呀，今天也请多关照。
60|今夜はどんな曲にしようか。|今晚来首什么曲子呢？
61|また、ここで会おうね。|下次还在这里见吧。
62|一緒にリズムを取ろう！|一起来打拍子吧！
99|ゆっくりがいいな。|慢一点就很好。
100|その手、あったかいね。|你的手真暖和。
101|わあ、いいものをありがとう。|哇，谢谢你的好东西。
102|髪がちょっと揺れたね。|头发轻轻晃了一下呢。
103|そっとお願いね。|请轻一点哦。
104|いち、に！ 光をそろえて！|一、二！一起挥起灯光！
105|ねえ、そばにいるよ。|我就在你身边哦。
106|すごい！ もう一度いこう！|真棒！再来一次吧！
107|どこからやり直そうか。|我们从哪里再试一次呢？
108|次の一音をよく聴いてみて。|仔细听听下一个音吧。
109|最後まで応援するよ。|我会一直给你加油。
110|戻ったね。お茶にしようか。|回来啦，要喝点茶吗？
111|こんばんは。今日もおつかれさま。|晚上好，今天辛苦啦。
112|おはよう。窓の外、明るいね。|早呀，窗外好亮呢。
113|また一緒に遊ぼうね。|下次再一起玩吧。
114|ふふ、気持ちいいね。|嘿嘿，真舒服。
115|おかえり。ここ、空いてるよ。|欢迎回来，这里有空位哦。
116|始めよう。準備はいい？|开始吧，准备好了吗？"""


def save_json(path, data):
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def export_avatar(source):
    out = OUT / "avatar"
    out.mkdir(exist_ok=True, parents=True)
    name = "YYB-Miku-Desktop.vrm"
    original = (source / name).read_bytes()
    magic, version, total, json_size, chunk_type = struct.unpack_from("<4s4I", original)
    assert (magic, version, total, chunk_type) == (b"glTF", 2, len(original), 0x4E4F534A)
    model = json.loads(original[20:20+json_size])
    meta = model["extensions"]["VRMC_vrm"]["meta"]
    meta.update(
        name="YYB Miku | Free Desktop Pet", version="1.02-desktop.2-public",
        avatarPermission="everyone", allowRedistribution=True,
        modification="allowModificationRedistribution", commercialUsage="personalNonProfit",
        thirdPartyLicenses=(
            "Free noncommercial use under the accompanying original YYB model terms and "
            "Crypton Future Media's character guidelines. With modified models distribute "
            "the original Japanese and English notices and your own modification notes. "
            "Do not transplant parts to other models. See " + MODEL_GUIDE
        ),
    )
    chunk = json.dumps(model, ensure_ascii=False, separators=(",", ":")).encode()
    chunk += b" " * (-len(chunk) % 4)
    binary = original[20+json_size:]
    header = struct.pack("<4s4I", magic, version, 20+len(chunk)+len(binary), len(chunk), chunk_type)
    (out / name).write_bytes(header + chunk + binary)
    for filename in ("readme.txt", "English readme.txt", "中文readme.txt"):
        shutil.copyfile(source / filename, out / filename)
    shutil.copyfile(ROOT / "trial/credits/public/桌宠模型转换说明.txt", out / "桌宠模型转换说明.txt")


def write_wav(path, audio, rate):
    with wave.open(str(path), "wb") as wav:
        wav.setparams((1, 2, rate, 0, "NONE", "not compressed"))
        wav.writeframes(np.asarray(np.clip(audio, -32767, 32767), dtype="<i2").tobytes())


def make_public_audio(source_audio):
    out = OUT / "YYBAudio"
    out.mkdir(exist_ok=True, parents=True)
    # On Windows HTS Engine opens paths through a narrow native API. A relative
    # ASCII path also works when the checkout is in a non-ASCII directory.
    os.chdir(ROOT)
    pyopenjtalk.DEFAULT_HTS_VOICE = b"tools/speech-python/Lib/site-packages/pyopenjtalk/htsvoice/mei_normal.htsvoice"
    captions, japanese = {}, {}
    extra = json.loads((source_audio / "互动台词.json").read_text(encoding="utf-8"))
    groups = {row["id"]: row["groups"] for row in extra}
    new_extra = []
    for line in DIALOG.splitlines():
        num, ja, zh = line.split("|")
        key = "v" + num
        samples, rate = pyopenjtalk.tts(ja, speed=1.04, predict_nani=False)
        # Keep a short pause on either side and remove the long silent tracking pads.
        active = np.flatnonzero(np.abs(samples) > max(12, np.max(np.abs(samples)) * .004))
        assert active.size and np.isfinite(samples).all(), key
        samples = samples[max(0, active[0]-int(.045*rate)):active[-1]+int(.095*rate)]
        write_wav(out / (key+".wav"), samples * (24500 / max(1, np.max(np.abs(samples)))), rate)
        if key in groups:
            new_extra.append(dict(id=key, groups=groups[key], ja=ja, zh=zh))
        else:
            captions[key], japanese[key] = zh, ja
    save_json(out / "字幕.json", captions)
    save_json(out / "原音日语.json", japanese)
    save_json(out / "互动台词.json", new_extra)
    shutil.copyfile(source_audio / "初音NT台词.json", out / "初音NT台词.json")
    sounds = "open close tap toggle slide drop spark notice alarm".split()
    sounds += ["guitar-note-"+note+"4" for note in "cdefgab"]
    for sound in sounds:
        shutil.copyfile(source_audio / (sound+".wav"), out / (sound+".wav"))
    # Use only the project's synthesized plucks for these preview chords.
    for name, notes in {"c": "ceg", "f": "fac", "g": "gbd"}.items():
        parts = []
        for index, note in enumerate(notes):
            with wave.open(str(out / ("guitar-note-"+note+"4.wav")), "rb") as wav:
                rate = wav.getframerate()
                part = np.frombuffer(wav.readframes(wav.getnframes()), dtype="<i2").astype(float)
            parts.append(np.pad(part, (round(index * rate * .032), 0)))
        chord = sum(np.pad(part, (0, max(map(len, parts))-len(part))) for part in parts)
        write_wav(out / ("guitar-"+name+".wav"), chord * (23000 / np.max(np.abs(chord))), rate)
    license_file = Path("tools/speech-python/Lib/site-packages/pyopenjtalk/htsvoice/LICENSE_mei_normal.htsvoice")
    shutil.copyfile(license_file, out / "HTS-Voice-Mei-LICENSE.txt")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--input-avatar-dir", type=Path, default=ROOT/"avatar")
    parser.add_argument("--input-audio-dir", type=Path, default=SOURCE_AUDIO)
    args = parser.parse_args()
    export_avatar(args.input_avatar_dir.resolve())
    make_public_audio(args.input_audio_dir.resolve())
