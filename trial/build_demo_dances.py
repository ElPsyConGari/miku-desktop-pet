"""Bake two authored step routines for the trial. Only an avatar's static proportions are read."""
import argparse
import json
import math
from pathlib import Path
import struct

import numpy as np

HERE = Path(__file__).resolve().parent
SIDES = (("Left", -1), ("Right", 1))
LIMBS = ("Shoulder","UpperArm","LowerArm","Hand","UpperLeg","LowerLeg","Foot","Toes")
FINGERS = ("Thumb","Index","Middle","Ring","Little")
KNUCKLES = ("Proximal","Intermediate","Distal")
KEYS = ["Hips","Spine","Chest","Neck","Head"]
for side, _ in SIDES:
    KEYS.extend(side+part for part in LIMBS)
    KEYS.extend(side+finger+knuckle for finger in FINGERS for knuckle in KNUCKLES)
KEYS.extend(["FaceForward","FaceUp"])
RATE = 20
TAU = 2 * math.pi


def unit(x):
    return x / max(1e-9,np.linalg.norm(x))


def rot(axis,a):
    x,y,z = unit(np.array(axis))
    s,c = math.sin(a),math.cos(a)
    cross=np.array([[0,-z,y],[z,0,-x],[-y,x,0]])
    return c*np.eye(3)+(1-c)*np.outer([x,y,z],[x,y,z])+s*cross


def rig(path):
    with path.open("rb") as f:
        assert f.read(4)==b"glTF"
        f.seek(12)
        size,chunk=struct.unpack("<II",f.read(8))
        assert chunk==0x4E4F534A
        g=json.loads(f.read(size))
    nodes=g["nodes"]
    parents={child:i for i,n in enumerate(nodes) for child in n.get("children",[])}
    global_matrix={}
    def world(i):
        if i not in global_matrix:
            n=nodes[i]
            if "matrix" in n:
                local=np.reshape(n["matrix"],(4,4)).T
            else:
                x,y,z,w=n.get("rotation",[0,0,0,1])
                m=np.eye(4)
                m[:3,:3]=np.array([[1-2*y*y-2*z*z,2*x*y-2*z*w,2*x*z+2*y*w],
                                    [2*x*y+2*z*w,1-2*x*x-2*z*z,2*y*z-2*x*w],
                                    [2*x*z-2*y*w,2*y*z+2*x*w,1-2*x*x-2*y*y]])@np.diag(n.get("scale",[1,1,1]))
                m[:3,3]=n.get("translation",[0,0,0])
                local=m
            global_matrix[i]=world(parents[i])@local if i in parents else local
        return global_matrix[i]
    bones=g["extensions"]["VRMC_vrm"]["humanoid"]["humanBones"]
    pos={}
    for key in KEYS[:-2]:
        n=key[:1].lower()+key[1:]
        if "Thumb" in n:
            n=n.replace("ThumbProximal","ThumbMetacarpal").replace("ThumbIntermediate","ThumbProximal")
        if n in bones: pos[key]=world(bones[n]["node"])[:3,3]
    # Some VRM rigs omit toe bones, in which case use the glTF VRM +Z facing axis.
    xr=unit(pos["RightUpperArm"]-pos["LeftUpperArm"])
    up=np.array([0,1.,0])
    zr=unit(np.cross(xr,up))
    if "LeftToes" in pos and np.dot(zr,pos["LeftToes"]-pos["LeftFoot"])<0: zr=-zr
    height=abs((pos["Head"]-pos["LeftFoot"])@up)
    for side,_ in SIDES:
        if side+"Toes" not in pos: pos[side+"Toes"]=pos[side+"Foot"]+.075*height*zr
    return {k:np.array([(p-pos["Hips"])@v for v in (xr,up,zr)])/height for k,p in pos.items()}


def ik(start,target,pole,a,b):
    axis=unit(target-start)
    distance=np.clip(np.linalg.norm(target-start),abs(a-b)+.002,a+b-.001)
    end=start+axis*distance
    along=(a*a-b*b+distance**2)/(2*distance)
    bend=unit(pole-axis*(axis@pole))
    return start+axis*along+bend*math.sqrt(max(0.,a*a-along*along)),end


def smooth(t):
    t=min(1.,max(0.,t))
    return t*t*(3-2*t)


# Wrist targets use outward, up and audience-facing axes from each shoulder.
# Each side has its own score. Dance 0 uses paper-plane arms and lateral toe taps,
# dance 1 alternates claps in front of the body with a symmetrical overhead fan.
HANDPOS={
    "rest": (.38,-.77,.24), "open": (.90,-.24,.22), "reach": (.61,.64,.24),
    "sail": (.90,.23,.16), "cheek": (.10,.24,.41), "cross": (-.14,-.28,.53),
    "hip": (.24,-.73,.27), "clap": (-.205,-.16,.59), "fan": (.59,.65,.29),
    "point": (.22,.84,.31), "beat": (.48,-.25,.53), "upclap": (-.195,.54,.46),
}
BREEZE_HANDS = (
    (("rest","sail"),("cheek","reach"),("cross","open"),("open","rest"),
     ("sail","rest"),("reach","cheek"),("open","cross"),("rest","open")),
    (("hip","point"),("cheek","reach"),("sail","sail"),("cross","cross"),
     ("point","hip"),("reach","cheek"),("sail","sail"),("rest","rest")),
)
LIGHTS_HANDS = (
    (("open","open"),("clap","clap"),("beat","beat"),("clap","clap"),
     ("fan","fan"),("upclap","upclap"),("sail","sail"),("clap","clap")),
    (("point","beat"),("fan","fan"),("beat","point"),("clap","clap"),
     ("open","open"),("upclap","upclap"),("open","open"),("clap","clap")),
)


def wrist(b,index,side_i):
    seqs=(BREEZE_HANDS,LIGHTS_HANDS)[index]
    # Use continuous cyclic interpolation at phrase boundaries.
    phase=b/(1.5 if index==0 else 1.)
    def point(j):
        sequence=seqs[(j//(16 if index==0 else 32))%2]
        return np.array(HANDPOS[sequence[j%8][side_i]])
    j=math.floor(phase)
    blend=smooth(phase-j)
    return point(j)*(1-blend)+point(j+1)*blend


def pose(rest,sec,total,bpm,offset,index):
    beat=max(0.,(sec-offset)*bpm/60)
    endbeat=max(0.,(total-1-offset)*bpm/60)
    activity=smooth(beat/2)*smooth((endbeat-beat)/3)
    b=beat
    # Feet plant throughout the support half-cycle; the opposite foot lifts.
    cycle=TAU*b/4
    sway=math.sin(cycle)
    bounce=math.cos(TAU*b)
    height=-.034+.010*bounce*activity
    pelvis=np.array([( .048 if index==0 else .034)*sway*activity,height,.006*math.sin(2*cycle)*activity])
    hip_rot=rot([0,1,0],.07*sway*activity)
    torso_rot=rot([0,0,1],-.064*sway*activity)@rot([0,1,0],-.16*sway*activity)@rot([1,0,0],.035*activity)
    head_rot=rot([0,1,0],.10*math.sin(cycle*.5)*activity)@rot([0,0,1],.038*sway*activity)@rot([1,0,0],-.025*bounce*activity)
    p={"Hips":pelvis}
    for child,parent,r in [("Spine","Hips",hip_rot),("Chest","Spine",torso_rot),("Neck","Chest",torso_rot),("Head","Neck",head_rot)]:
        p[child]=p[parent]+r@(rest[child]-rest[parent])
    for side_i,(side,sign) in enumerate(SIDES):
        def length(first,second):
            return np.linalg.norm(rest[side+first]-rest[side+second])
        leg, knee, foot, toe = [side+n for n in ("UpperLeg","LowerLeg","Foot","Toes")]
        p[leg]=pelvis+hip_rot@rest[leg]
        phase=(b/4+side_i*.5)%1
        # Return to the same footprint on alternate measures via a lifted tap.
        swing=math.sin(math.pi*min(1,phase*2))**2 if phase<.5 else 0
        swing*=activity
        outward=.035+(.068 if index==0 else .041)*swing
        ankle=rest[foot]+np.array([sign*outward,.046*swing,.030*swing*(1 if index else -1)])
        p[knee],p[foot]=ik(p[leg],ankle,np.array([sign*.1,0,1.]),length("UpperLeg","LowerLeg"),length("LowerLeg","Foot"))
        p[toe]=p[foot]+rot([1,0,0],.14*swing)@(rest[toe]-rest[foot])
        shoulder,upper,elbow,hand=[side+n for n in ("Shoulder","UpperArm","LowerArm","Hand")]
        p[shoulder]=p["Chest"]+torso_rot@(rest[shoulder]-rest["Chest"])
        p[upper]=p[shoulder]+torso_rot@(rest[upper]-rest[shoulder])
        arm_a,arm_b=length("UpperArm","LowerArm"),length("LowerArm","Hand")
        goal=(1-activity)*np.array(HANDPOS["rest"])+activity*wrist(b,index,side_i)
        goal[0]*=sign
        hand_goal=p[upper]+torso_rot@goal*(arm_a+arm_b)
        p[elbow],p[hand]=ik(p[upper],hand_goal,torso_rot@np.array([sign*.52,-.85,-.31]),arm_a,arm_b)
        # Rotate each entire resting hand so fingertips continue the forearm
        # with modest wrist extension. Preserve the original finger spacing.
        rest_dir=unit(rest[side+"MiddleProximal"]-rest[hand])
        hand_dir=unit(.85*unit(p[hand]-p[elbow])+np.array([sign*.16,.15,.08]))
        if index==1:
            # On a clap turn palms inward and fingertips upward as the two
            # forearms approach the center. Keep room for the hand meshes.
            clap=smooth((.08-sign*goal[0])/.27)
            upright=torso_rot@unit(np.array([-sign*.26,1,.07]))
            hand_dir=unit((1-clap)*hand_dir+clap*upright)
        axis=np.cross(rest_dir,hand_dir)
        handrot=rot(axis,math.atan2(np.linalg.norm(axis),rest_dir@hand_dir)) if np.linalg.norm(axis)>.0001 else np.eye(3)
        if index==1 and clap>0:
            rest_normal=unit(np.cross(rest_dir,rest[side+"IndexProximal"]-rest[side+"LittleProximal"]))
            if rest_normal[1]>0: rest_normal=-rest_normal
            current=handrot@rest_normal
            inward=torso_rot@np.array([-sign,0.,0.])
            inward=unit(inward-hand_dir*(inward@hand_dir))
            twist=math.atan2(hand_dir@np.cross(current,inward),current@inward)
            handrot=rot(hand_dir,clap*twist)@handrot
        for f in FINGERS:
            for k in KNUCKLES:
                key=side+f+k
                p[key]=p[hand]+handrot@(rest[key]-rest[hand])
    p["FaceForward"],p["FaceUp"]=head_rot[:,2],head_rot[:,1]
    return np.array([p[k] for k in KEYS],dtype="<f4")


def bake(rest,out,track,index):
    bpm,offset=((160,.255),(154,.205))[index]
    seconds=track["seconds"]
    count=math.ceil(seconds*RATE)+1
    labels="\n".join(KEYS).encode("ascii")
    points=np.array([pose(rest,i/RATE,seconds,bpm,offset,index) for i in range(count)])
    assert np.isfinite(points).all()
    for side,_ in SIDES:
        a,b=points[:,KEYS.index(side+"UpperArm")],points[:,KEYS.index(side+"LowerArm")]
        assert np.ptp(np.linalg.norm(a-b,axis=1))<.00001
        assert np.max(np.ptp(points[:,KEYS.index(side+"Hand")],axis=0))>.15
    with (out/(track["id"]+".pose")).open("wb") as f:
        f.write(struct.pack("<4s4i",b"YDP1",RATE,count,len(KEYS),len(labels)))
        f.write(labels)
        f.write(points.tobytes())
    print(f"{track['id']}: {count} frames at {RATE} fps, {(count-1)/RATE:.2f} s",flush=True)


if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--avatar",type=Path,default=HERE.parent/"avatar/YYB-Miku-Desktop.vrm")
    parser.add_argument("--out",type=Path,default=HERE/"public-assets")
    args=parser.parse_args()
    ref=rig(args.avatar)
    songs=json.loads((args.out/"music/playlist.json").read_text(encoding="utf8"))
    dest=args.out/"YYBDances"
    dest.mkdir(parents=True,exist_ok=True)
    for index, song in enumerate(songs):
        bake(ref,dest,song,index)
