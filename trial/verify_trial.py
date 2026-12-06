"""Verify the public Windows demo or its five-song .mikupack, inside a ZIP or extracted."""
import argparse
from contextlib import AbstractContextManager
import json
import math
from pathlib import Path, PurePosixPath
import struct
import subprocess
import wave
import zipfile

PUBLIC=()
PERSONAL=("mikumiku","mothergoose","senbonzakura","spider","romeo")
ASSETS="MateEngine/MateEngineX_Data/StreamingAssets/"
DATA="MateEngine/MateEngineX_Data/"


def require(test,message):
    if not test:
        raise ValueError(message)


class Tree(AbstractContextManager):
    def __init__(self,path):
        self.path=path
        self.zip=None
        self.base=""
        if path.is_dir():
            self.sizes={p.relative_to(path).as_posix():p.stat().st_size for p in path.rglob("*") if p.is_file()}
        else:
            self.zip=zipfile.ZipFile(path)
            entries=[i for i in self.zip.infolist() if not i.is_dir()]
            self.sizes={i.filename:i.file_size for i in entries}
            require(len(self.sizes)==len(entries),"duplicate ZIP member")
            heads={n.split("/",1)[0] for n in self.sizes}
            if len(heads)==1 and all("/" in n for n in self.sizes):
                self.base=next(iter(heads))+"/"
                require(self.base not in ("../","./","/") and ":" not in self.base and "\\" not in self.base,"invalid ZIP root")
                self.sizes={n[len(self.base):]:size for n,size in self.sizes.items()}
        folded={n.casefold() for n in self.sizes}
        require(len(folded)==len(self.sizes),"colliding Windows paths")
        for name in self.sizes:
            path=PurePosixPath(name)
            require(not path.is_absolute() and ".." not in path.parts and "\\" not in name and ":" not in name,"invalid path: "+name)
    def __exit__(self,*args):
        if self.zip: self.zip.close()
    def open(self,name):
        require(self.sizes.get(name,0)>0,"missing or empty: "+name)
        return self.zip.open(self.base+name) if self.zip else (self.path/name).open("rb")
    def read(self,name,n=-1):
        with self.open(name) as f: return f.read(n)
    def json(self,name): return json.loads(self.read(name).decode("utf-8-sig"))
    def prefix(self,name,header):
        require(self.read(name,len(header))==header,"bad header: "+name)


def ogg(tree,name,decoder):
    blob=tree.read(name)
    require(blob[:4]==b"OggS","not Ogg: "+name)
    pos,last,rate=0,0,0
    while pos<len(blob):
        require(blob[pos:pos+4]==b"OggS" and pos+27<=len(blob),"damaged page: "+name)
        segs=blob[pos+26]
        start=pos+27+segs
        end=start+sum(blob[pos+27:start])
        require(start<=end<=len(blob),"truncated Ogg: "+name)
        if not pos:
            require(blob[start:start+7]==b"\x01vorbis","not Vorbis: "+name)
            rate=struct.unpack_from("<I",blob,start+12)[0]
        granule=struct.unpack_from("<q",blob,pos+6)[0]
        last=max(last,granule)
        flags=blob[pos+5]
        pos=end
    require(flags&4 and rate>0 and last>0,"missing end of audio: "+name)
    if decoder:
        subprocess.run([decoder,"-v","error","-xerror","-i","pipe:0","-f","null","-"],input=blob,check=True)
    return last/rate


def wav_len(tree,name):
    with tree.open(name) as raw, wave.open(raw,"rb") as w:
        require(w.getnchannels() in (1,2) and w.getsampwidth()==2 and w.getnframes()>100,"invalid PCM audio: "+name)
        duration=w.getnframes()/w.getframerate()
        require(w.getnframes()*w.getnchannels()*2 <=tree.sizes[name],"short PCM: "+name)
        return duration


def dance(tree,name):
    blob=tree.read(name)
    magic,rate,frames,joints,header=struct.unpack_from("<4s4i",blob)
    require(magic==b"YDP1" and rate==20 and 2<=frames<=20000 and joints==53 and 0<header<4097,"invalid dance header: "+name)
    keys=blob[20:20+header].decode("ascii").splitlines()
    require(len(set(keys))==joints and {"Hips","RightHand","LeftFoot","FaceForward","FaceUp"}.issubset(keys),"invalid dance bones: "+name)
    payload=memoryview(blob)[20+header:]
    require(len(payload)==frames*joints*12,"short dance: "+name)
    for (v,) in struct.iter_unpack("<f",payload):
        require(math.isfinite(v),"nonfinite dance: "+name)
    return (frames-1)/rate


def avatar(tree):
    name="avatar/YYB-Miku-Desktop.vrm"
    with tree.open(name) as raw:
        magic,version,length,n,kind=struct.unpack("<4s4I",raw.read(20))
        require(magic==b"glTF" and version==2 and length==tree.sizes[name] and kind==0x4e4f534a,"invalid VRM")
        g=json.loads(raw.read(n))
    modules=g["extensions"]
    bones=modules["VRMC_vrm"]["humanoid"]["humanBones"]
    require({"head","hips","leftUpperLeg","rightUpperArm"}<=set(bones) and modules["VRMC_springBone"]["springs"],"missing skeleton or spring chains")
    require(len(g.get("images",[]))>0 and all("bufferView" in img for img in g["images"]),"external/missing textures")


def verify(path,edition,decoder,crc):
    with Tree(path) as tree:
        pack="pack.json" in tree.sizes
        private=pack or "profile/builtin-five" in tree.sizes
        require(edition=="auto" or private==(edition=="personal"),"requested wrong edition")
        prefix="" if pack else ASSETS
        music="music/" if pack else "profile/music/"
        songs=tree.json(music+"playlist.json")
        ids=tuple(s["id"] for s in songs)
        require(ids==(PERSONAL if private else PUBLIC),"unexpected menu IDs: "+str(ids))
        require(not any("coinlocker" in n.lower() for n in tree.sizes),"excluded private song found")
        require(set(n for n in tree.sizes if n.startswith(music+"native/"))=={music+"native/"+key+".ogg" for key in ids},"extra/missing music")
        require(set(n for n in tree.sizes if n.startswith(prefix+"YYBDances/") and n.endswith(".pose"))=={prefix+"YYBDances/"+i+".pose" for i in ids},"extra/missing dance")
        for s in songs:
            key=s["id"]
            duration=ogg(tree,music+"native/"+key+".ogg",decoder)
            seconds=dance(tree,prefix+"YYBDances/"+key+".pose")
            # The private opening number finishes its authored pose before its short audio tail.
            require(abs(float(s["seconds"])-duration)<.65 and abs(seconds-duration)<(5 if key=="mikumiku" else .24),"duration mismatch: "+key)
            print(f"  {key}: audio {duration:.2f}s, motion {seconds:.2f}s")
        notes=[]
        if private:
            score=tree.json(prefix+"YYBPiano/patchwork.json")
            notes=score["notes"]
            sections=score["sections"]
            require(score["bpm"]>0 and sections==sorted(set(sections)) and sections[0]==0 and sections[-1]<len(notes),"invalid score sections")
            require(all(len(n)==3 and n[0]>=0 and n[1]>0 and 48<=n[2]<=88 for n in notes) and all(a[0]<=b[0] for a,b in zip(notes,notes[1:])),"invalid piano note")
            require(wav_len(tree,prefix+"YYBPiano/patchwork.wav")>notes[-1][0]/1000,"score exceeds backing")
            tree.prefix(prefix+"YYBDances/romeo.performance",b"RMP1")
            tree.prefix(prefix+"YYBDances/romeo-microphone.mesh",b"RMC1")
        else:
            require(not any(n.startswith(prefix+"YYBPiano/patchwork.") for n in tree.sizes),"unrequested piano song in public edition")
        for line in tree.json(prefix+"YYBAudio/互动台词.json"):
            require(line["ja"] and line["zh"],"missing bilingual dialogue")
            wav_len(tree,prefix+"YYBAudio/"+line["id"]+".wav")
        for pitch in "cdefgab":
            wav_len(tree,prefix+"YYBAudio/guitar-note-"+pitch+"4.wav")
        if pack:
            require(tuple(tree.json("pack.json")["trackIds"])==ids,"wrong pack manifest")
        else:
            if not private:
                tree.prefix("导入曲包.exe",b"MZ")
            for name in ("启动初音桌宠.exe","MateEngine/MateEngineX.exe","MateEngine/UnityPlayer.dll","MateEngine/MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll"):
                tree.prefix(name,b"MZ")
            for name in ("Assembly-CSharp.dll","YYBDesktop.dll","MikuTrialPaths.dll","undream.llmunity.Runtime.dll"):
                tree.prefix(DATA+"Managed/"+name,b"MZ")
            for name in ("怎么玩.txt","profile/初音人设.txt","profile/settings.json","profile/曲包校验.txt","借物与许可/借物与制作.txt"):
                tree.read(name,1)
            avatar(tree)
            llm=tree.json(ASSETS+"LLMManager.json")
            require(llm["downloadOnStart"] is False and llm["modelEntries"] == [],"chat model download configured")
            require(not any(n.lower().endswith((".gguf", ".safetensors")) or
                            any(p.startswith("undreamai-") and "llamacpp" in p for p in n.lower().split("/"))
                            for n in tree.sizes), "bundled chat model or native inference backend")
            for name in ("actors","rest","items","steps","games","piano","dance-pad","arrow-0","arrow-1","arrow-2","arrow-3"):
                tree.prefix(ASSETS+"YYBMenu/"+name+".png",b"\x89PNG")
            for name in ("guitar","lightstick","leek"):
                tree.prefix(ASSETS+"YYBItems/"+name+".png",b"\x89PNG")
            tree.prefix(ASSETS+"YYBFace/face.png",b"\x89PNG")
            for midi in range(48,89):
                wav_len(tree,ASSETS+f"YYBPiano/music-box/{midi}.wav")
            for name in ("c4","fs4","c5","fs5","c6"):
                require(tree.sizes.get(ASSETS+"YYBPiano/"+name+".mp3",0)>1024,"missing piano key: "+name)
            require(not any(n.startswith("profile/") and n.lower().endswith((".log",".bak","held-item.txt","playback.state","local-model.json","active-music.txt")) for n in tree.sizes),"personal player state in archive")
        if crc and tree.zip:
            bad=tree.zip.testzip()
            require(bad is None,"failed CRC: "+str(bad))
        label="personal music pack" if pack else "five-song player" if private else "public player"
        print(f"PASS {label}: {len(ids)} tracks, {len(notes)} piano notes, {len(tree.sizes)} files")


if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("path",type=Path)
    parser.add_argument("--edition",choices=("auto","personal","public"),default="auto")
    parser.add_argument("--ffmpeg",help="Decode each audio track all the way to its end, using this executable.")
    parser.add_argument("--crc",action="store_true",help="Read and check every ZIP entry.")
    args=parser.parse_args()
    verify(args.path,args.edition,args.ffmpeg,args.crc)
