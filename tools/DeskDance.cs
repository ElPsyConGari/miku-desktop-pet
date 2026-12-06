using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UniVRM10;
using UnityEngine;

public sealed class DeskDance
{
    public static bool Active { get; private set; }
    static readonly string[] Tracks={"mikumiku","mothergoose","senbonzakura","spider","coinlocker","romeo"};
    const double UnixEpochTicks=621355968000000000.0;
    readonly string stateFile;
    readonly Animator animator;
    readonly Vrm10Instance vrm;
    readonly Transform root, hips;
    readonly Dictionary<string,SampledPose> poses=new Dictionary<string,SampledPose>();
    readonly List<Limb> limbs=new List<Limb>();
    readonly List<LegOffset> legOffsets=new List<LegOffset>();
    readonly Dictionary<string,int> index=new Dictionary<string,int>();
    readonly float scale;
    readonly Vector3 standingHip;
    readonly DanceViewport viewport=new DanceViewport();
    readonly AnimatedJoint face;
    readonly Transform shoulderL,shoulderR,thighL,thighR,chest,neck,spine;
    readonly AnimatedJoint hipFrame,chestFrame;
    SakuraFan fan;
    RomeoPerformance romeo;
    bool triedRomeo;
    int propFrame;
    float propSubframe;
    float fanTime;
    Vector3 stageRight,stageUp,stageFront;
    readonly bool testing;
    string current="", renderMode="", lastTrack="";
    float nextRead,timeAtRead,position,weight;
    Vector3 baseHips,lastHips;
    bool movedHips, ownedDanceFlag;
    bool stateFilePresent;
    DateTime lastSignal;
    public string Track { get { return current; } }
    public string Mode { get { return renderMode; } }
    public float Position { get { return position; } }
    public Vector3 StageOffset {get;private set;}

    class Limb
    {
        public AnimatedJoint Joint;
        public Transform Child;
        public int From,To;
    }
    sealed class LegOffset
    {
        readonly Transform bone;
        readonly Vector3 rest;
        Vector3 native,written;
        bool set;
        public LegOffset(Transform bone){this.bone=bone;rest=bone.localPosition;}
        public void Restore()
        {
            if(set && (bone.localPosition-written).sqrMagnitude<1e-10f)bone.localPosition=native;
            set=false;
        }
        public void Apply(float blend)
        {
            native=bone.localPosition;written=Vector3.Lerp(native,rest,blend);
            bone.localPosition=written;set=true;
        }
    }

    sealed class SampledPose
    {
        public int Rate,Frames,Count;
        public string[] Names;
        public Vector3[] Points;
        public Bounds Travel;
        readonly bool floorOrigin;
        public SampledPose(string path,bool floorOrigin)
        {
            this.floorOrigin=floorOrigin;
            using(var reader=new BinaryReader(File.OpenRead(path))) {
                if(Encoding.ASCII.GetString(reader.ReadBytes(4))!="YDP1") throw new InvalidDataException("pose header");
                Rate=reader.ReadInt32(); Frames=reader.ReadInt32(); Count=reader.ReadInt32();
                int labelBytes=reader.ReadInt32();
                if(Rate!=20 || Frames<2 || Frames>20000 || Count!=53 || labelBytes<1 || labelBytes>4096) throw new InvalidDataException("pose dimensions");
                Names=Encoding.ASCII.GetString(reader.ReadBytes(labelBytes)).Split('\n');
                if(Names.Length!=Count || reader.BaseStream.Length-reader.BaseStream.Position!=12L*Frames*Count) throw new InvalidDataException("pose length");
                Points=new Vector3[Frames*Count];
                for(int i=0;i<Points.Length;i++) Points[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            }
        }
        public Vector3 At(int i,int f,float t)
        {
            int n=f*Count+i;
            return Vector3.Lerp(Points[n],Points[n+Count],t);
        }

        public Vector3 TravelAt(Vector3 hip,bool shortDrop,int hipIndex)
        {
            // This stage performance opens seated and includes floorwork. Its origin is
            // the calibrated standing pelvis; rebasing on the opening pose lifts the whole dance.
            if(floorOrigin) return new Vector3(Mathf.Clamp(hip.x,-.64f,.64f),Mathf.Clamp(hip.y,-.68f,.23f),Mathf.Clamp(hip.z,-.12f,.12f));
            Vector3 offset=hip-Points[hipIndex];
            return new Vector3(Mathf.Clamp(offset.x,-.20f,.20f),Mathf.Clamp(offset.y,shortDrop ? -.26f : -.54f,.19f),Mathf.Clamp(offset.z,-.12f,.12f));
        }
    }

    public DeskDance(Animator animator,Vrm10Instance vrm)
    {
        this.animator=animator; this.vrm=vrm;root=animator.transform;
        string project=Path.GetFullPath(Path.Combine(Application.dataPath,"../.."));
        stateFile=Path.Combine(project,"profile","music","playback.state");
        var args=Environment.GetCommandLineArgs(); testing=Array.IndexOf(args,"--yyb-gaze-test")>=0;
        hips=Bone("Hips"); var head=Bone("Head");
        face=new AnimatedJoint(vrm.Runtime.LookAt.LookAtOriginTransform.parent);
        hipFrame=new AnimatedJoint(hips);chest=Bone("Chest");chestFrame=new AnimatedJoint(chest);
        shoulderL=Bone("LeftUpperArm");shoulderR=Bone("RightUpperArm");
        thighL=Bone("LeftUpperLeg");thighR=Bone("RightUpperLeg");
        neck=Bone("Neck");spine=Bone("Spine");
        var foot=Bone("LeftFoot");
        scale=Vector3.Distance(root.InverseTransformPoint(head.position),root.InverseTransformPoint(foot.position));
        standingHip=root.InverseTransformPoint(hips.position);
        foreach(string key in Tracks) {
            try {
                var data=new SampledPose(Path.Combine(Application.streamingAssetsPath,"YYBDances",key+".pose"),key=="coinlocker");
                poses.Add(key,data);
                if(index.Count==0) for(int i=0;i<data.Names.Length;i++) index.Add(data.Names[i],i);
                Debug.Log("[YYB dance] "+key+" "+data.Frames+" frames at "+data.Rate+" fps");
            } catch(Exception ex) { Debug.LogWarning("[YYB dance] "+key+" "+ex.Message); }
        }
        if(index.Count==0) return;
        var paths=new List<Segment>();
        MeasureChain(paths,"Hips","Spine","Chest","Neck","Head");
        foreach(string side in new[]{"Left","Right"}) {
            MeasureChain(paths,"Hips",side+"UpperLeg",side+"LowerLeg",side+"Foot",side+"Toes");
            MeasureChain(paths,"Chest",side+"Shoulder",side+"UpperArm",side+"LowerArm",side+"Hand",side+"MiddleProximal",side+"MiddleIntermediate",side+"MiddleDistal");
        }
        foreach(var entry in poses) MeasureTravel(entry.Value,paths,entry.Key=="mikumiku");
        Add("Hips","Spine");Add("Spine","Chest");Add("Chest","Neck");Add("Neck","Head");
        foreach(string side in new[]{"Left","Right"}) {
            Chain(side,new[]{"Shoulder","UpperArm","LowerArm","Hand","MiddleProximal"});
            Chain(side,new[]{"UpperLeg","LowerLeg","Foot","Toes"});
            foreach(string name in new[]{"UpperLeg","LowerLeg","Foot","Toes"}){
                var leg=Bone(side+name);if(leg)legOffsets.Add(new LegOffset(leg));
            }
            foreach(string finger in new[]{"Thumb","Index","Middle","Ring","Little"})
                Chain(side+finger,new[]{"Proximal","Intermediate","Distal"});
        }
    }

    Transform Bone(string name) { return animator.GetBoneTransform((HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),name)); }
    struct Segment {public int Parent,Child; public float Length,Padding;}

    void MeasureChain(List<Segment> path,params string[] names)
    {
        for(int j=1;j<names.Length;j++) {
            var from=Bone(names[j-1]);var to=Bone(names[j]);
            if(!from || !to) return;
            float length=Vector3.Distance(root.InverseTransformPoint(from.position),root.InverseTransformPoint(to.position));
            float padding=names[j]=="Head" ? .21f : names[j].EndsWith("Foot") || names[j].EndsWith("Toes") ? .075f : .045f;
            path.Add(new Segment {Parent=index[names[j-1]],Child=index[names[j]],Length=length,Padding=padding*scale});
        }
    }

    // Reconstruct the whole performance with this avatar's bone lengths. Its framing is constant across poses and seeks.
    void MeasureTravel(SampledPose clip,List<Segment> path,bool shortDrop)
    {
        var points=new Vector3[clip.Count];
        var bounds=new Bounds(Vector3.zero,Vector3.zero);
        int h=index["Hips"];
        for(int start=0; start<clip.Points.Length;start+=clip.Count) {
            points[h]=clip.TravelAt(clip.Points[start+h],shortDrop,h)*scale;
            foreach(var s in path) {
                var dir=(clip.Points[start+s.Child]-clip.Points[start+s.Parent]).normalized;
                var point=points[s.Parent]+dir*s.Length;points[s.Child]=point;
                var pad=Vector3.one*s.Padding;
                bounds.Encapsulate(point-pad);bounds.Encapsulate(point+pad);
            }
        }
        clip.Travel=bounds;
    }
    void Chain(string side,string[] chain) { for(int i=0;i<chain.Length-1;i++) Add(side+chain[i],side+chain[i+1]); }
    void Add(string parent,string child)
    {
        var joint=Bone(parent);var end=Bone(child);
        if(joint && end) limbs.Add(new Limb {Joint=new AnimatedJoint(joint),Child=end,From=index[parent],To=index[child]});
    }

    void ReadCommand()
    {
        try {
            if(!File.Exists(stateFile)) {stateFilePresent=false;current="";return;}
            var written=File.GetLastWriteTimeUtc(stateFile);
            if(stateFilePresent && written==lastSignal) {
                if(Time.unscaledTime-timeAtRead>2) current="";
                return;
            }
            stateFilePresent=true;lastSignal=written;
            var rows=File.ReadAllText(stateFile).Trim().Replace("\r","").Split('\n');
            if(rows.Length!=4 || rows[0]!="play" || Array.IndexOf(Tracks,rows[1])<0) { current="";return; }
            double timestamp=double.Parse(rows[2],CultureInfo.InvariantCulture);
            double age=(DateTime.UtcNow.Ticks-UnixEpochTicks)/10000000.0-timestamp;
            float offset=float.Parse(rows[3],CultureInfo.InvariantCulture);
            if(age<-.8 || age>2 || float.IsNaN(offset) || float.IsInfinity(offset) || offset<0 || offset>900) {current="";return;}
            current=rows[1];position=offset+(float)Math.Max(0,age);timeAtRead=Time.unscaledTime;
        } catch(FileNotFoundException) { current=""; } catch(DirectoryNotFoundException) { current=""; }
          catch(IOException) { } catch(FormatException) { current=""; }
    }
    void Release()
    {
        viewport.Release();
        if(fan && fan.gameObject.activeSelf) fan.gameObject.SetActive(false);
        if(romeo) romeo.Release();
        if(ownedDanceFlag) {animator.SetBool("isDancing",false);ownedDanceFlag=false;}
        renderMode="";lastTrack="";weight=0;
    }
    void Restore()
    {
        foreach(var joint in legOffsets)joint.Restore();
        if(movedHips && (hips.localPosition-lastHips).sqrMagnitude<.000000001f) hips.localPosition=baseHips;
        movedHips=false;hipFrame.ReadAnimatedPose();chestFrame.ReadAnimatedPose();face.ReadAnimatedPose();
        foreach(var limb in limbs) limb.Joint.ReadAnimatedPose();
    }
    Vector3 Dir(Vector3 v) {return stageRight*v.x+stageUp*v.y+stageFront*v.z;}

    void SetTorsoFrame(AnimatedJoint parent,Transform left,Transform right,Transform top,Vector3 targetRight,Vector3 targetUp,float blend)
    {
        var up=top.position-parent.Bone.position;
        var front=Vector3.Cross(right.position-left.position,up);
        var dstFront=Vector3.Cross(targetRight,targetUp);
        if(front.sqrMagnitude<.000000001f || dstFront.sqrMagnitude<.000000001f) return;
        var delta=Quaternion.LookRotation(dstFront,targetUp)*Quaternion.Inverse(Quaternion.LookRotation(front,up));
        parent.SetWorld(Quaternion.Slerp(parent.Bone.rotation,delta*parent.Bone.rotation,blend));
    }


    internal bool Update(Camera camera,bool dragging,PetDancePad pad=null,Bounds? stickTravel=null)
    {
        StageOffset=Vector3.zero;
        float now=Time.unscaledTime;
        string song;float audioTime;
        if(NativeSongs.TryTime(out song,out audioTime) || (pad!=null && pad.DanceTime(out song,out audioTime))) {
            current=song;position=audioTime;timeAtRead=now;nextRead=0;stateFilePresent=false;
        } else if(now>=nextRead) {nextRead=now+.12f;ReadCommand();}
        Active=current.Length!=0;
        if(renderMode=="VMD") Restore();
        if(!Active || dragging) {
            if(renderMode.Length!=0 && testing) Debug.Log("[YYB dance state] released");
            Release();return false;
        }
        float t=position+Mathf.Clamp(now-timeAtRead,0,.2f);
        SampledPose clip;
        bool authored=poses.TryGetValue(current,out clip) && limbs.Count>0;
        string mode=authored ? "VMD" : "rhythm";
        if(renderMode!=mode || lastTrack!=current) {weight=0; if(testing) Debug.Log("[YYB dance state] "+current+" "+mode);}
        if(mode=="VMD" && renderMode!="VMD") Restore();
        renderMode=mode;
        lastTrack=current;
        if(fan && current!="senbonzakura" && fan.gameObject.activeSelf) fan.gameObject.SetActive(false);
        if(romeo && current!="romeo") romeo.Release();
        if(!ownedDanceFlag) ownedDanceFlag=true;
        animator.SetBool("isDancing",true);
        if(!authored) {
            float beat=current=="mothergoose" ? 60f/111 : current=="senbonzakura" ? 60f/154 : 60f/122;
            int phrase=Mathf.FloorToInt(t/(beat*32));
            int[] sequence=current=="mothergoose" ? Goose : current=="senbonzakura" ? Sakura : Spider;
            float count=t/(beat*32), fraction=count-phrase;
            float previous=sequence[(phrase+sequence.Length-1)%sequence.Length];
            float next=sequence[phrase%sequence.Length];
            animator.SetFloat("DanceIndex",phrase==0 ? next : Mathf.Lerp(previous,next,Mathf.SmoothStep(0,1,fraction*18)));
            return true;
        }
        weight=Mathf.Min(1,weight+Time.unscaledDeltaTime*3.5f);
        // Remove the native clip's rolling joints before applying the authored directions.
        hipFrame.UseReference(weight);chestFrame.UseReference(weight);
        foreach(var limb in limbs)limb.Joint.UseReference(weight);
        foreach(var joint in legOffsets)joint.Apply(weight);
        if(current=="mikumiku") t=Mathf.Max(0,t-.15f);
        if(current=="senbonzakura") t=Mathf.Max(0,t-1.05f);
        stageUp=camera.transform.up;stageFront=-camera.transform.forward;stageRight=-camera.transform.right;
        float frame=Mathf.Clamp(t*clip.Rate,0,clip.Frames-1.001f);int at=(int)frame;float blend=frame-at;
        Vector3 hip=clip.At(index["Hips"],at,blend);
        Vector3 offset=clip.TravelAt(hip,current=="mikumiku",index["Hips"]);
        float modelScale=root.TransformVector(Vector3.up).magnitude;
        Vector3 preferred=root.TransformPoint(standingHip);
        var travel=clip.Travel;
        if(stickTravel.HasValue){
            var sticks=stickTravel.Value;
            travel.Encapsulate(sticks.min);travel.Encapsulate(sticks.max);
        }
        Vector3 anchor=viewport.Fit(camera,preferred,travel,modelScale);
        StageOffset=anchor-preferred;
        baseHips=hips.localPosition;
        hips.position=Vector3.Lerp(hips.position,anchor+Dir(offset)*(modelScale*scale),weight);
        lastHips=hips.localPosition;movedHips=true;
        PoseFrame(hipFrame,thighL,thighR,spine,"LeftUpperLeg","RightUpperLeg","Hips","Spine",clip,at,blend);
        foreach(var limb in limbs) {
            if(limb.Joint.Bone==chest) {
                PoseFrame(chestFrame,shoulderL,shoulderR,neck,"LeftUpperArm","RightUpperArm","Chest","Neck",clip,at,blend);
                continue;
            }
            if(limb.Joint.Bone==hips)continue;
            var joint=limb.Joint.Bone;
            Vector3 src=limb.Child.position-joint.position;
            Vector3 dst=Dir(clip.At(limb.To,at,blend)-clip.At(limb.From,at,blend));
            if(src.sqrMagnitude<.00000001f || dst.sqrMagnitude<.00000001f) continue;
            limb.Joint.SetWorld(Quaternion.Slerp(joint.rotation,Quaternion.FromToRotation(src,dst)*joint.rotation,weight));
        }
        Transform eyes=vrm.Runtime.LookAt.LookAtOriginTransform;
        Vector3 forward=Dir(clip.At(index["FaceForward"],at,blend));
        Vector3 up=Dir(clip.At(index["FaceUp"],at,blend));
        Quaternion delta=Quaternion.LookRotation(forward,up)*Quaternion.Inverse(Quaternion.LookRotation(eyes.forward,eyes.up));
        face.SetWorld(Quaternion.Slerp(face.Bone.rotation,delta*face.Bone.rotation,weight));
        fanTime=t;
        propFrame=at;
        propSubframe=blend;
        vrm.Runtime.LookAt.SetYawPitchManually(0,0);
        return true;
    }
    internal void PoseProps(Camera camera,bool holdingSticks){
        if(renderMode!="VMD")return;
        if(current=="romeo"){
            if(!triedRomeo){
                triedRomeo=true;
                var clip=poses[current];
                romeo=RomeoPerformance.Create(animator,vrm,scale,clip.Frames,clip.Rate);
            }
            if(romeo)romeo.Pose(propFrame,propSubframe,weight,camera,!holdingSticks);
            return;
        }
        if(current!="senbonzakura")return;
        if(holdingSticks){if(fan && fan.gameObject.activeSelf)fan.gameObject.SetActive(false);return;}
        if(!fan)fan=SakuraFan.Create(animator,scale);
        if(fan)fan.Pose(fanTime,camera);
    }
    void PoseFrame(AnimatedJoint parent,Transform left,Transform right,Transform top,string sl,string sr,string lo,string hi,SampledPose clip,int frame,float subframe)
    {
        Vector3 lateral=Dir(clip.At(index[sr],frame,subframe)-clip.At(index[sl],frame,subframe));
        Vector3 up=Dir(clip.At(index[hi],frame,subframe)-clip.At(index[lo],frame,subframe));
        SetTorsoFrame(parent,left,right,top,lateral,up,weight);
    }

    static readonly int[] Goose={1,3,0,2};
    static readonly int[] Sakura={2,4,1,3};
    static readonly int[] Spider={3,1,4,0};
}
