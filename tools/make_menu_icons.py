"""Draw the desktop pet's transparent menu artwork. Run with Pillow and PyMuPDF."""
from io import BytesIO
from pathlib import Path
import argparse

import pymupdf
from PIL import Image, ImageDraw


ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "MateEngine/MateEngineX_Data/StreamingAssets/YYBMenu"
INK = "#18354b"
SOFT = "#345268"
MINT = "#65e5d8"
ICE = "#c9fff0"
TEAL = "#24a6ae"
SKIN = "#ffe3cd"
MILK = "#fff5df"
BLUSH = "#f49b9b"
ROSE = "#ff94ae"
GOLD = "#ffdb86"
LILAC = "#bbb3ff"
BLUE = "#94d2ff"
WHITE = "#f7fbff"


def path(d, color, edge="none", width=1.9):
    return f'<path d="{d}" fill="{color}" stroke="{edge}" stroke-width="{width}" stroke-linejoin="round" stroke-linecap="round"/>'


def line(d, color=INK, width=2.3):
    return path(d, "none", color, width)


def ellipse(x, y, rx, ry, color, edge="none", width=1.9):
    return f'<ellipse cx="{x}" cy="{y}" rx="{rx}" ry="{ry}" fill="{color}" stroke="{edge}" stroke-width="{width}"/>'


def group(shape, transform):
    return f'<g transform="{transform}">{shape}</g>'


def spark(x, y, size, color=GOLD):
    return group(path("M0 -6 Q1.6 -1.4 6 0 Q1.5 1.5 0 6 Q-1.6 1.5 -6 0 Q-1.6 -1.6 0 -6Z", color),
                 f"translate({x} {y}) scale({size / 6})")


def heart(x, y, size, color=ROSE):
    return group(path("M0 7 C-3 5 -9 1 -9 -4 C-9 -9 -3 -11 0 -6 C4 -11 10 -9 10 -4 C10 0 6 4 0 7Z", color, INK, 1.8),
                 f"translate({x} {y}) scale({size / 10})")


def head(expression="happy", back=False):
    """Frontal sticker head in a 64-unit square, with a common silhouette and individual expressions."""
    # Twin tails, dark hair ties, and the fine teal glint just inside each tail.
    shape = path("M16 22 C7 14 3 22 5 32 Q6 42 2 51 Q11 52 14 40 L18 27Z", TEAL, INK)
    shape += path("M14 22 Q6 18 8 29 Q10 39 7 46 Q12 42 12 32 Q11 25 14 22Z", MINT)
    shape += path("M48 22 C57 14 61 22 59 32 Q57 44 62 50 Q52 52 49 40 L46 27Z", TEAL, INK)
    shape += path("M50 23 Q58 17 56 30 Q53 41 57 45 Q51 43 52 33 Q54 25 50 23Z", MINT)
    for x, tilt in [(13, -13), (48, 13)]:
        shape += group(path("M0 0 L5 0 L5 10 L0 10Z", INK) + line("M1.5 2 L1.5 8", ROSE, 1.6),
                       f"translate({x} 19) rotate({tilt})")
    shape += path("M14 31 Q11 16 23 11 Q33 6 43 12 Q52 17 50 32 Q48 41 43 45 Q31 52 20 44 Q15 40 14 31Z", MINT, INK, 2.2)
    if back:
        shape += path("M14 29 Q18 37 25 38 L24 41 Q33 41 39 37 L38 41 Q46 38 50 29 Q48 47 33 49 Q20 48 14 35Z", TEAL)
        return shape + line("M20 19 Q26 12 35 13", ICE, 1.8)
    shape += path("M15 29 Q19 21 32 23 Q44 21 49 28 L49 35 Q48 43 39 47 Q32 50 25 47 Q17 44 15 37Z", SKIN, INK, 1.8)
    shape += path("M13 30 Q13 15 25 11 Q43 4 50 23 L50 34 Q45 32 42 25 L41 29 Q37 29 35 23 Q32 30 27 31 L27 25 Q23 30 18 31 L19 27 Q17 31 14 34Z", MINT, INK, 1.8)
    shape += line("M20 19 Q26 13 34 14", ICE, 2.1)
    if expression in ("shy", "pet", "nod", "welcome"):
        shape += line("M20.5 36 Q23.5 32.4 27 35.7 M36 35.7 Q39.5 32.4 43 36", INK, 2.2)
    elif expression in ("wink", "curious"):
        shape += line("M21 35 Q24 33 27 36", INK)
        shape += ellipse(39.5, 34.9, 2.3, 3.1, INK) + ellipse(40, 33.8, .8, .85, WHITE)
    else:
        for x in (24, 39.5):
            shape += ellipse(x, 35.1, 2.35, 3.1, INK) + ellipse(x+.4, 34, .8, .85, WHITE)
    cheek = 3.5 if expression in ("shy", "pet") else 2.3
    shape += ellipse(20, 39, cheek, 1.5, BLUSH) + ellipse(43, 39, cheek, 1.5, BLUSH)
    if expression in ("cheer", "welcome", "happy"):
        shape += path("M28.4 40.1 Q32 41.1 35.6 40.1 Q34.9 45.2 32 45.2 Q29 44.8 28.4 40.1Z", "#b36372", INK, 1.3)
    elif expression == "curious":
        shape += ellipse(32, 41.6, 1.5, 1.9, "#ad7079")
    else:
        shape += line("M29.3 40.6 Q32 43.7 35 40.6", INK, 1.8)
    return shape


def face(expr, x=32, y=34, scale=.91, tilt=0, back=False):
    return group(head(expr, back), f"translate({x} {y}) rotate({tilt}) scale({scale}) translate(-32 -32)")


def palm(x, y, scale=1, tilt=0, color=SKIN, edge=INK):
    art = path("M-6 14 Q-10 10 -13 2 Q-14 -1 -12 -2 Q-10 -3 -8 0 L-5 4 L-8 -7 Q-9 -10 -6.8 -11 Q-4.5 -12 -3.7 -8.8 L-1.3 -2.8 L-3.4 -13 Q-4 -16 -1.5 -16.5 Q.8 -16.8 1.5 -13.5 L3.7 -3.3 L3.2 -13.5 Q3.2 -16 5.4 -16.2 Q7.7 -16.2 8 -13 L8.9 -3.4 L9.8 -10 Q10 -12.7 12.4 -12.2 Q14.3 -11.8 14 -9 L13 3.5 Q12.7 11 6.7 15 L5.7 18 L-4.8 18Z", color, edge, 2)
    art += line("M-4.5 4.7 Q1 5.4 3 9", "#c07e7d" if color == SKIN else "none", 1.5)
    return group(art, f"translate({x} {y}) rotate({tilt}) scale({scale})")


def mark_gesture(name):
    if name == "stroke":
        art = face("pet", 32, 40, .91)
        art += path("M42 3 L58 9 L55 19 L48 17 Q43 15 38 17 L26 21 Q23 22 22 20 Q21 18 24 16 L31 12 L21 15 Q18 16 17 14 Q16 12 20 10 L31 5 Q36 2 42 3Z", SKIN, INK, 2.2)
        return art + line("M10 15 Q8 21 12 24 M7 13 Q4 19 6 23", GOLD, 2)
    if name == "wave":
        return face("happy", 25, 38, .80) + palm(48, 24, .74, 14) + line("M47 6 Q54 6 57 12 M51 3 Q58 4 61 9", GOLD, 2)
    if name == "wink":
        return face("wink", 31, 35, .98, -7) + spark(50, 14, 7) + spark(57, 22, 3.4, ICE)
    if name == "nod":
        return face("nod", 27, 31, .81, 8) + line("M51 21 Q60 31 53 41 L49 45 M49 38 L49 45 L56 44", GOLD, 3.5) + line("M21 52 Q28 55 34 52", ICE, 2.2)
    if name == "curious":
        art = face("curious", 33, 34, .91, 18) + ellipse(42, 49, 5, 4.4, SKIN, INK, 1.8)
        return art + line("M12 16 L8 13 M16 11 L14 6", GOLD, 2.8)
    if name == "shy":
        art = face("shy", 32, 33, .94, -6)
        return art + palm(20, 46, .43, -24) + palm(44, 45, .43, 26) + heart(50, 10, 5.4)
    if name == "cheer":
        art = face("cheer", 32, 37, .85) + pompom(13, 25, ROSE) + pompom(52, 23, GOLD)
        return art + spark(9, 9, 3.5, ICE) + spark(49, 7, 3)
    if name == "welcome":
        return face("welcome", 32, 34, .86) + palm(12, 42, .53, -49) + palm(52, 42, .53, 49) + heart(32, 10, 5.8)
    if name == "bye":
        return face("happy", 30, 38, .79, 6, True) + palm(50, 26, .61, 22) + line("M8 20 Q13 13 19 12 M8 20 L9 14 M8 20 L15 19", GOLD, 2.6)
    raise ValueError(name)


def pompom(x, y, tint):
    """A many-pointed cheering pompom with a folded ribbon of contrasting color."""
    return group(path("M-12 -2 L-8 -5 L-9 -11 L-4 -9 L0 -14 L4 -10 L10 -11 L9 -5 L14 -2 L9 2 L12 8 L6 8 L3 13 L-1 9 L-7 12 L-8 6 L-13 4 L-9 1Z", tint, INK, 1.9)
                 + line("M-6 -3 L-1 0 L-2 -7 M1 4 L5 0 L9 2", MILK, 1.8), f"translate({x} {y}) scale(.71)")


def limb(points, color, width, outer=INK):
    d = "M" + " L".join(f"{x} {y}" for x,y in points)
    return line(d, outer, width + 2.8) + line(d, color, width)


def dancer(pose):
    # Each pose supplies head x/y, hip x/y, left/right elbows and hands, knees and boot tips.
    hx, hy, x, y, le, lh, re, rh, lk, lf, rk, rf, tint, tilt = pose
    ls, rs = (hx-3.7, hy+8.6), (hx+3.7, hy+8.8)
    art = ""
    for hip, knee, toe in [((x-2.4,y),lk,lf),((x+2.4,y),rk,rf)]:
        art += limb([hip,knee,toe], MILK, 3.8)
        art += limb([knee, toe], SOFT, 4.2)
        art += ellipse(toe[0], toe[1], 3.3, 2.2, tint, INK, 1.1)
    for shoulder, elbow, hand in [(ls,le,lh),(rs,re,rh)]:
        art += limb([shoulder,elbow,hand], SKIN, 3.15)
        f = (hand[0]*.78+elbow[0]*.22, hand[1]*.78+elbow[1]*.22)
        art += line(f"M{elbow[0]} {elbow[1]} L{f[0]} {f[1]}", SOFT, 4)
        art += ellipse(hand[0],hand[1],2.1,2.1,SKIN)
    art += path(f"M{ls[0]} {ls[1]-1} Q{hx} {hy+11} {rs[0]} {rs[1]-1} L{x+3.5} {y-.8} L{x+6.2} {y+2.1} Q{x} {y+5.6} {x-6.4} {y+2.3} L{x-3.3} {y-1}Z", MINT, INK, 1.9)
    art += path(f"M{hx} {hy+9} L{hx+2.1} {hy+12} L{x+.7} {y+.5} L{x-1.8} {y-1} L{hx-.3} {hy+12}Z", TEAL)
    art += line(f"M{x-5} {y+2.2} Q{x} {y+4.3} {x+5} {y+2}", SOFT, 2.2)
    return art + face("happy",hx,hy,.43,tilt)


POSES = {
    "idle": (31,18,31,36,(18,31),(24,35),(39,32),(39,42),(27,45),(25,56),(35,46),(38,55),MINT,0),
    "step1":(29,17,31,35,(20,29),(12,22),(42,26),(46,16),(22,43),(15,50),(37,45),(39,56),ROSE,-8),
    "step2":(32,18,32,36,(18,28),(10,32),(47,29),(54,26),(30,46),(24,56),(42,42),(50,35),GOLD,5),
    "step3":(35,17,32,36,(23,23),(19,13),(46,20),(44,9),(23,43),(17,38),(33,47),(31,57),LILAC,6),
    "step4":(27,18,34,36,(17,31),(9,33),(35,16),(41,8),(24,43),(13,43),(39,46),(46,54),MINT,-15),
    "step5":(34,17,31,36,(27,31),(38,31),(43,28),(49,18),(25,43),(30,54),(35,42),(22,53),BLUE,5),
}


def figure(name):
    tint = POSES[name][-2]
    accents={
        "step1":"M7 28 L4 25 M12 48 Q8 48 6 44",
        "step2":"M52 42 Q57 40 58 34",
        "step3":"M10 42 Q12 46 16 46 M53 11 L56 7",
        "step4":"M6 48 Q11 51 17 49",
        "step5":"M11 47 C7 54 16 58 24 57",
    }
    art = line(accents[name], tint, 2.8) if name in accents else ""
    if name.startswith("step"): art+=spark(53,10 if name!="step3" else 32,3.8,tint)
    return art+dancer(POSES[name])


def crescent(x, y, size):
    return group(path("M5 -9 C-5 -11 -11 -3 -8 4 C-5 12 4 12 10 4 C0 7 -4 -2 5 -9Z", GOLD, INK, 1.6),
                 f"translate({x} {y}) scale({size/10})")


def rest_icon(standing):
    if standing:
        return dancer((31,17,30,35,(20,22),(16,13),(40,24),(43,16),(26,44),(25,55),(34,45),(36,55),MINT,2)) + line("M50 40 L50 24 M44 29 L50 23 L56 29", GOLD, 3.1)
    art = path("M5 47 Q6 45 11 45 L54 45 Q60 45 60 49 Q60 52 56 52 L10 52 Q5 52 5 49Z", "#a9bfe9", INK, 2.1)
    art += path("M16 38 Q20 32 28 34 L38 38 L49 34 L55 36 L51 40 L40 43 Q35 45 31 42 L24 42 L20 45 L14 44Z", MINT, INK, 1.9)
    art += path("M38 38 L50 34 Q53 31 56 33 Q58 35 55 37 L42 43 Q40 44 38 42Z", SOFT, INK, 1.6)
    art += face("pet",18,36,.45,-50)
    return art+crescent(43,18,7.2)+spark(54,19,2.9,ICE)


def gift_box(mono=False):
    c=WHITE if mono else "#7acfc9"
    if mono:
        return (path("M9 31 H28 V54 H12 Q9 54 9 51Z M36 31 H55 V51 Q55 54 52 54 H36Z M6 22 H29 V28 H6Z M35 22 H58 V28 H35Z", WHITE)+
                line("M31.5 23 C18 22 12 18 15 12 C18 6 25 10 31.5 22 C35 11 43 5 48 11 C53 18 44 22 31.5 23Z",WHITE,4))
    art=path("M10 29 L54 29 L52 49 Q52 53 48 54 L16 55 Q12 55 12 51Z", c,INK,2.2)
    art+=path("M29 31 L37 30 L36 54 L27 54Z",MILK,INK,1.3)
    art+=path("M6 22 L56 19 L58 29 L8 33Z",MINT,INK,2)
    art+=path("M27 21 L35 20 L37 31 L28 32Z",GOLD,INK,1.3)
    art+=path("M31 21 Q13 22 12 15 Q10 8 17 7 Q25 6 31 19 Q34 6 42 6 Q51 6 50 12 Q49 19 34 21Z",GOLD,INK,2)
    return art+line("M17 12 Q23 12 27 17 M44 11 Q38 12 36 16", "#d59457",1.6)


def footprints():
    def sole(tint):
        return (path("M1 -12 Q9 -15 10 -6 L9 3 Q7 9 2 8 Q-4 7 -4 0 Q-6 -8 1 -12Z",tint,INK,1.9)
                +path("M-1 12 Q2 10 6 11 Q9 13 6 17 Q2 21 -1 17 Q-3 15 -1 12Z",tint,INK,1.8)
                +line("M-1 -6 Q0 -9 3 -9",WHITE,1.7))
    return group(sole(MINT),"translate(20 37) rotate(-27)") + group(sole(ROSE),"translate(40 23) rotate(17)") + spark(50,44,5,GOLD)


def rest_tab():
    return (crescent(44,16,8.2) + spark(55,20,3.2,ICE)
            + path("M9 38 L13 32 Q14 29 19 29 L27 30 L48 30 Q54 30 56 36 L57 42 L9 42Z", MINT,INK,2)
            + path("M10 37 Q14 32 20 32 L24 33 L23 38Z", MILK,INK,1.3)
            + path("M7 25 Q7 23 10 23 Q12 23 12 26 L12 38 L56 38 L56 34 Q56 31 59 31 Q61 32 61 35 L61 49 Q61 52 58 52 Q56 52 56 49 L56 45 L12 45 L12 50 Q12 52 9 52 Q7 52 7 50Z", BLUE,INK,2.1))


def prop(name):
    if name=="leek":
        art=path("M15 53 Q10 51 13 46 L34 22 L41 27 L21 52 Q18 55 15 53Z",MILK,INK,2.3)
        art+=path("M28 30 L38 9 Q39 7 48 6 Q44 18 38 26 L47 17 L57 13 Q55 20 51 24 L38 34Z","#67c879",INK,2.1)
        art+=path("M31 29 L44 10 Q40 24 35 30Z","#b4ee93")
        art+=line("M16 47 L29 32", "#d5dfbc",2.4)+spark(12,24,4,GOLD)
        return art
    if name=="guitar":
        art=path("M13 26 C8 26 4 30 4 36 C3 43 9 48 15 48 C21 48 23 44 27 44 Q32 46 36 44 Q38 43 38 40 Q32 42 30 37 Q29 32 33 31 Q37 31 40 27 Q41 25 39 24 Q33 27 29 27 Q24 27 21 26 Q17 24 13 26Z",MINT,INK,2.2)
        art+=path("M14 32 Q16 29 21 31 Q26 33 30 30 L32 33 L28 37 L29 42 Q22 40 17 40 Q12 40 14 36Z",MILK)
        art+=path("M25 32 L51 31 L51 35 L25 37Z","#997668",INK,1.3)
        art+=path("M49 30 L52 27 L61 27 Q64 27 63 30 L57 35 L50 35Z","#f7ca85",INK,1.6)
        for x in (52,56,60):art+=line(f"M{x} 28 V25",MILK,1.7)
        for x in (32,37,42,46):art+=line(f"M{x} 32 V35",MILK,.8)
        art+=line("M12 34 L13 39 M17 33 L18 38 M22 33 L23 38",INK,2.2)
        art+=line("M12 35.5 L51 32.4",WHITE,.65)+ellipse(20,42,1.3,1.3,GOLD,INK,.6)
        return group(art,"rotate(-43 32 34)")
    if name=="lightstick":
        art=path("M28 8 Q28 5 32 5 Q36 5 36 8 L37 35 L27 35Z","#92ffb3",INK,2)
        art+=line("M30.5 9 V32","#ebffdf",2.1)
        art+=path("M26 34 Q32 32 38 34 L37 39 L27 39Z",MINT,INK,1.7)
        art+=path("M28 39 L36 39 L35.5 53 Q32 56 28.5 53Z",SOFT,INK,2)
        art+=ellipse(32,43,1.6,1.6,ICE)+line("M30 55 Q21 62 20 56 Q19 52 28 50",MINT,1.6)
        return group(art,"translate(-6 1) rotate(-24 32 32)")+group(art,"translate(7 0) rotate(25 32 32)")+spark(13,9,3,ICE)+spark(54,24,3,GOLD)
    raise ValueError(name)


def control(name):
    if name=="stop":return path("M19 14 H45 Q50 14 50 19 V45 Q50 50 45 50 H19 Q14 50 14 45 V19 Q14 14 19 14Z",WHITE)
    if name=="close":return line("M18 18 L46 46 M46 18 L18 46",WHITE,5.5)
    if name=="give":
        return (heart(37,19,12)+path("M7 40 L15 36 Q20 33 26 34 L36 36 Q41 37 40 40 L38 42 L51 36 Q55 34 57 37 Q59 40 54 43 L40 51 Q36 53 30 53 L17 51 L10 54Z",SKIN,INK,2.3)
                +line("M24 39 L36 42", "#d78f8c",2)+path("M4 40 L10 37 L17 52 L9 56Z",TEAL,INK,1.8))
    return (path("M7 39 L19 29 L45 29 L57 39 L57 51 Q57 54 54 54 L11 54 Q7 54 7 50Z",TEAL,INK,2)
            +path("M7 39 L24 39 L27 44 L38 44 L41 39 L57 39 L57 50 Q57 53 53 53 L11 53 Q7 53 7 50Z",MINT,INK,2)
            +line("M47 11 Q43 7 37 9 Q30 11 30 20 L30 33 M23 26 L30 33 L37 26",GOLD,4))

def hand_sign(name):
    cuff = path("M19 47 Q29 50 43 46 L45 55 Q33 60 20 57Z", MINT, INK, 2)
    if name == "paper":
        return palm(31, 29, 1.40, -6) + cuff
    if name == "scissors":
        silhouette = ("M21 49 Q16 44 15 37 Q14 32 18 29 Q20 27 23 30 L18 13 "
                      "Q16 6 21 5 Q25 4 27 10 L32 26 L38 8 Q40 3 44 5 Q48 7 46 12 "
                      "L40 31 Q46 28 49 34 Q52 40 46 45 L42 50 Q32 55 21 49Z")
        creases = "M18 32 Q20 29 24 34 L29 38 M25 28 Q28 26 31 31 L34 35 M44 32 Q40 30 35 35 L29 40"
    else:
        silhouette = ("M20 48 Q14 44 13 35 L12 27 Q12 21 17 20 Q19 17 23 18 "
                      "Q26 13 32 16 Q37 13 41 18 Q47 16 49 22 L51 31 Q53 37 48 42 "
                      "L42 49 Q31 54 20 48Z")
        creases = "M17 21 L18 29 Q19 32 23 32 M24 19 L25 28 Q26 31 30 30 M33 17 L34 26 Q35 28 38 28 M47 28 Q43 25 39 28 L30 34 Q26 38 30 40"
    return path(silhouette, SKIN, INK, 2.5) + line(creases, "#be857d", 2.2) + cuff


def gamepad():
    shell = path("M17 15 Q24 11 30 16 H35 Q42 11 49 15 Q55 18 58 35 "
                 "Q63 54 53 53 Q48 54 42 44 H23 Q17 55 11 53 Q3 52 6 39 Q9 21 17 15Z", MINT, INK, 2.9)
    return (shell + path("M16 26 H21 V21 H26 V26 H31 V31 H26 V36 H21 V31 H16Z", INK)
            + ellipse(47, 24, 3.5, 3.5, ROSE, INK, 1.4) + ellipse(41, 31, 3.5, 3.5, GOLD, INK, 1.4))

def piano_icon():
    case=path("M8 17 Q8 13 12 13 H53 Q57 13 57 17 V47 Q57 51 53 51 H12 Q8 51 8 47Z",MINT,INK,2.3)
    case+=path("M12 25 H53 V45 Q53 47 51 47 H14 Q12 47 12 45Z",MILK,INK,1.5)
    for x in (18,24,30,36,42,48):case+=line(f"M{x} 26 V46",SOFT,1)
    for x in (18,24,36,42,48):case+=path(f"M{x-2} 25 h4 v11 q0 2 -2 2 q-2 0 -2 -2Z",INK)
    case+=line("M14 19 H25",TEAL,2)+ellipse(47,19,1.6,1.6,GOLD)+ellipse(52,19,1.3,1.3,ROSE)
    return group(case,"rotate(-9 32 32)")


def pad_art():
    arrow="M32 6 L56 31 H43 V54 H21 V31 H8Z"
    art={}
    square=path("M8 5 H53 Q58 5 58 10 V53 Q58 58 53 58 H10 Q5 58 5 53 V9 Q5 5 8 5Z",INK,ICE,2)
    for i,(angle,tint,cx,cy) in enumerate(((-90,MINT,16,32),(180,GOLD,32,47),(0,ROSE,32,16),(90,BLUE,48,32))):
        art[f"arrow-{i}"]=group(path(arrow,WHITE),"rotate(%s 32 32)" % angle)
        art[f"target-{i}"]=group(path(arrow,"none",WHITE,4),"rotate(%s 32 32)" % angle)
        square+=group(path(arrow,tint),f"translate({cx} {cy}) scale(.28) rotate({angle}) translate(-32 -32)")
    art["dance-pad"]=group(square,"rotate(-7 32 32)")
    strokes=[("M6 34 Q20 4 33 32 T59 26","M9 44 Q23 18 35 38 T58 37"),
             ("M7 29 H57","M33 7 V56"),("M5 43 C28 5 50 10 49 26 C47 40 13 45 19 26 Q28 10 56 35","M17 49 Q35 58 54 42"),
             ("M8 40 L22 20 L34 32","M28 39 L41 48 L57 19")]
    for i,(a,b) in enumerate(strokes):
        art[f"wota-{i}"]=line(a,MINT,5)+line(b,ROSE,4)+spark(52,10,3,GOLD)
    return art


def artwork():
    pictures={"actors":face("wink",29,36,.87)+palm(51,23,.61,15),"items":gift_box(),"steps":footprints(),"rest":rest_tab(),
              "radial-actions":palm(31,32,1.33,-15,WHITE,"none")+line("M43 7 Q52 10 55 17 M46 3 Q56 6 60 13",WHITE,2.8),
              "radial-items":gift_box(True),"lie":rest_icon(False),"rise":rest_icon(True)}
    for key in ("stroke","wave","wink","nod","curious","shy","cheer","welcome","bye"):pictures[key]=mark_gesture(key)
    for key in POSES:pictures[key]=figure(key)
    for key in ("leek","guitar","lightstick"):pictures[key]=prop(key)
    for key in ("close","stop","give","putback"):pictures[key]=control(key)
    pictures["games"] = gamepad()
    pictures["piano"]=piano_icon()
    pictures.update(pad_art())
    return pictures


def render(svg):
    data=f'<svg xmlns="http://www.w3.org/2000/svg" width="64" height="64" viewBox="-2 -2 68 68">{svg}</svg>'
    with pymupdf.open("svg", data.encode("ascii")) as doc:
        pix=doc[0].get_pixmap(matrix=pymupdf.Matrix(6,6),alpha=True)
        with Image.open(BytesIO(pix.tobytes("png"))) as image:
            return image.convert("RGBA").resize((128,128),Image.Resampling.LANCZOS)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--preview",type=Path,help="Write a contact sheet at the requested location.")
    parser.add_argument("--music-props",action="store_true",help="Only rebuild the two musical props.")
    parser.add_argument("--piano",action="store_true",help="Only draw the piano selector.")
    parser.add_argument("--dance-pad",action="store_true")
    args=parser.parse_args()
    OUTPUT.mkdir(exist_ok=True)
    art={key:prop(key) for key in ("guitar","lightstick")} if args.music_props else artwork()
    if args.dance_pad:art=pad_art()
    if args.piano:art={"piano":art["piano"]}
    cell=75
    preview=Image.new("RGB",(6*cell,((len(art)+5)//6)*cell),"#172431")
    draw=ImageDraw.Draw(preview)
    for i,(key,svg) in enumerate(art.items()):
        picture=render(svg)
        picture.save(OUTPUT/(key+".png"),optimize=True)
        if key in ("guitar","lightstick"):
            cursor_dir=OUTPUT.parent/"YYBItems"
            cursor_dir.mkdir(exist_ok=True)
            cursor=Image.new("RGBA",(48,48))
            mini=picture.resize((40,40),Image.Resampling.LANCZOS)
            cursor.alpha_composite(mini,(7,7))
            pointer=ImageDraw.Draw(cursor)
            pointer.polygon([(5,5),(6,16),(9,12),(13,11)],fill="#d8fff1",outline="#17374b")
            cursor.save(cursor_dir/(key+".png"),optimize=True)
        if args.preview:
            x,y=(i%6)*cell,(i//6)*cell
            draw.rounded_rectangle((x+3,y+3,x+cell-4,y+cell-4),radius=10,fill="#273847")
            mark=picture.resize((53,53),Image.Resampling.LANCZOS)
            preview.paste(mark,(x+11,y+10),mark)
    if args.preview:preview.save(args.preview)
    print(f"{len(art)} menu icons written to {OUTPUT}")


if __name__=="__main__":
    main()
