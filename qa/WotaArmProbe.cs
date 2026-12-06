using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UniVRM10;

// Separately skin the avatar's visible sleeves, skin, shirt and face. Test triangle crossings
// in world space, including the flared cuffs and fingers rather than just the IK bone lines.
sealed class WotaArmProbe
{
    sealed class Face {
        public TorsoMeshProbe.Surface Skin;
        public int A,B,C;
        public string Material;
        public Vector3 Center {get{return (Skin.Vertices[A]+Skin.Vertices[B]+Skin.Vertices[C])/3;}}
        public bool Hits(Face other){
            var p=Skin.Posed;var q=other.Skin.Posed;
            var a=p[A];var b=p[B];var c=p[C];var d=q[other.A];var e=q[other.B];var f=q[other.C];
            return TorsoMeshProbe.Cross(a,b,d,e,f) || TorsoMeshProbe.Cross(b,c,d,e,f) || TorsoMeshProbe.Cross(c,a,d,e,f) ||
                TorsoMeshProbe.Cross(d,e,a,b,c) || TorsoMeshProbe.Cross(e,f,a,b,c) || TorsoMeshProbe.Cross(f,d,a,b,c);
        }
    }
    sealed class Tree {
        readonly Tree left,right;
        readonly Face[] leaf;
        Vector3 low,high;
        public Tree(List<Face> faces){
            if(faces.Count<=12){leaf=faces.ToArray();return;}
            var bounds=new Bounds(faces[0].Center,Vector3.zero);
            foreach(var f in faces)bounds.Encapsulate(f.Center);
            var s=bounds.size;int axis=s.x>s.y?(s.x>s.z?0:2):(s.y>s.z?1:2);
            faces.Sort((a,b)=>a.Center[axis].CompareTo(b.Center[axis]));
            int half=faces.Count/2;
            left=new Tree(faces.GetRange(0,half));right=new Tree(faces.GetRange(half,faces.Count-half));
        }
        public void Update(){
            if(leaf==null){
                left.Update();right.Update();
                low=Vector3.Min(left.low,right.low);high=Vector3.Max(left.high,right.high);return;
            }
            low=high=leaf[0].Skin.Posed[leaf[0].A];
            foreach(var f in leaf){var v=f.Skin.Posed;
                low=Vector3.Min(low,Vector3.Min(v[f.A],Vector3.Min(v[f.B],v[f.C])));
                high=Vector3.Max(high,Vector3.Max(v[f.A],Vector3.Max(v[f.B],v[f.C])));}
        }
        public bool Occludes(Vector3 start,Vector3 end,Vector3 rayLow,Vector3 rayHigh){
            if(low.x>rayHigh.x || low.y>rayHigh.y || low.z>rayHigh.z ||
                high.x<rayLow.x || high.y<rayLow.y || high.z<rayLow.z)return false;
            if(leaf==null)return left.Occludes(start,end,rayLow,rayHigh) || right.Occludes(start,end,rayLow,rayHigh);
            foreach(var f in leaf){
                var v=f.Skin.Posed;
                if(TorsoMeshProbe.Cross(start,end,v[f.A],v[f.B],v[f.C]))return true;
            }
            return false;
        }
        public bool Hits(Tree other,ref string contact){
            if(low.x>other.high.x || low.y>other.high.y || low.z>other.high.z ||
                high.x<other.low.x || high.y<other.low.y || high.z<other.low.z)return false;
            if(leaf==null && (other.leaf!=null || (high-low).sqrMagnitude>=(other.high-other.low).sqrMagnitude))
                return left.Hits(other,ref contact) || right.Hits(other,ref contact);
            if(other.leaf==null)return Hits(other.left,ref contact) || Hits(other.right,ref contact);
            foreach(var a in leaf)foreach(var b in other.leaf)if(a.Hits(b)){
                var p=a.Skin.Posed;var q=b.Skin.Posed;
                contact=a.Material+"("+a.Skin.Bones[a.Skin.Weights[a.A].boneIndex0].name+")/"+b.Material+
                    "("+b.Skin.Bones[b.Skin.Weights[b.A].boneIndex0].name+")";
                HitPoint=(p[a.A]+p[a.B]+p[a.C]+q[b.A]+q[b.B]+q[b.C])/6;return true;
            }
            return false;
        }
    }
    readonly List<TorsoMeshProbe.Surface> skins=new List<TorsoMeshProbe.Surface>();
    static Vector3 HitPoint;
    readonly Tree[] trees=new Tree[3];
    readonly Transform[] shoulder=new Transform[2],elbow=new Transform[2],hand=new Transform[2],knuckle=new Transform[2];
    int samples,body,pair,unplanned,solvedHits;
    readonly PenlightGripProbe grip;
    readonly Transform[] eyes=new Transform[2],rods=new Transform[2];
    readonly Camera lens;
    Vector3[] rodVertices;
    int[] solidRod;
    int eyeSamples,eyeAny,eyeBoth,eyeRod,eyeArm;
    float firstCovered;
    float maxWrist,poseDifference,reachError,elbowError;
    readonly Transform[] renderedHand=new Transform[2],rigHand=new Transform[2];
    readonly Vector3[] lastUpper=new Vector3[2],lastFore=new Vector3[2];
    float lastTime=-1,largestJump;
    int pops;
    string firstBody,firstPair;
    internal Vector3 ShoulderCenter {get{return (shoulder[0].position+shoulder[1].position)*.5f;}}
    internal Vector3 Elbow(int side){return elbow[side].position;}
    static int Group(Transform joint,Transform l,Transform r,Transform legL,Transform legR){
        for(var p=joint;p;p=p.parent){
            if(p==l || p.name.StartsWith("左腕捩") || p.name.StartsWith("左手捩"))return 1;
            if(p==r || p.name.StartsWith("右腕捩") || p.name.StartsWith("右手捩"))return 2;
            if(p==legL || p==legR || p.name.StartsWith("左足D") || p.name.StartsWith("右足D"))return -1;
        }
        return 0;
    }
    public WotaArmProbe(Vrm10Instance vrm){
        grip=new PenlightGripProbe(vrm);var bones=vrm.Humanoid;lens=Camera.main;
        eyes[0]=bones.GetBoneTransform(HumanBodyBones.LeftEye);eyes[1]=bones.GetBoneTransform(HumanBodyBones.RightEye);
        for(int i=0;i<2;i++){
            string side=i==0?"Left":"Right";
            Func<string,Transform> get=n=>bones.GetBoneTransform((HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),side+n));
            shoulder[i]=get("UpperArm");elbow[i]=get("LowerArm");hand[i]=get("Hand");knuckle[i]=get("MiddleProximal");
            renderedHand[i]=hand[i];rigHand[i]=PetActions.Current.Actor.GetBoneTransform(i==0?HumanBodyBones.LeftHand:HumanBodyBones.RightHand);
        }
        var legL=bones.GetBoneTransform(HumanBodyBones.LeftUpperLeg);var legR=bones.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        var groups=new[]{new List<Face>(),new List<Face>(),new List<Face>()};
        foreach(var skin in vrm.GetComponentsInChildren<SkinnedMeshRenderer>()){
            var mesh=skin.sharedMesh;if(!mesh)continue;
            var s=new TorsoMeshProbe.Surface{Skin=skin,Bones=skin.bones,Bind=mesh.bindposes,Weights=mesh.boneWeights,Vertices=mesh.vertices,
                Posed=new Vector3[mesh.vertexCount],World=new Matrix4x4[skin.bones.Length]};
            if(s.Weights.Length!=s.Vertices.Length || s.Bind.Length!=s.Bones.Length)continue;
            s.Used=Enumerable.Range(0,s.Vertices.Length).ToArray();s.SkinFrame();
            var jointGroups=s.Bones.Select(b=>Group(b,shoulder[0],shoulder[1],legL,legR)).ToArray();
            var seam=new Vector3[2];var upperAxis=new Vector3[2];
            for(int k=0;k<2;k++){
                int a=Array.IndexOf(s.Bones,shoulder[k]),b=Array.IndexOf(s.Bones,elbow[k]);
                if(a<0 || b<0)continue;
                seam[k]=s.Bind[a].inverse.MultiplyPoint3x4(Vector3.zero);
                upperAxis[k]=s.Bind[b].inverse.MultiplyPoint3x4(Vector3.zero)-seam[k];
            }
            var mat=skin.sharedMaterials;var used=new HashSet<int>();
            for(int sub=0;sub<Math.Min(mat.Length,mesh.subMeshCount);sub++){
                if(!mat[sub])continue;
                string name=mat[sub].name.Split(' ')[0];
                bool costume=AvatarBodyHull.StageClothes(name),torso=AvatarBodyHull.BodyMaterial(name) || costume;
                bool arm=name=="Body01" || name=="Black02" || name=="luminous03" || name=="luminous04";
                if(!torso && !arm)continue;
                var ix=mesh.GetTriangles(sub);
                for(int j=0;j<ix.Length;j+=3){
                    int a=ix[j],b=ix[j+1],c=ix[j+2];
                    int g=jointGroups[s.Weights[a].boneIndex0];
                    if(g<0 || jointGroups[s.Weights[b].boneIndex0]!=g || jointGroups[s.Weights[c].boneIndex0]!=g ||
                        (g==0?!torso:!arm))continue;
                    if(costume && !AvatarBodyHull.StagePart(name,s.Bones[s.Weights[a].boneIndex0].name))continue;
                    // The arm and body share the shoulder seam even in the bind pose.
                    if(g>0){
                        int k=g-1;var axis=upperAxis[k];var center=(s.Vertices[a]+s.Vertices[b]+s.Vertices[c])/3;
                        if(Vector3.Dot(center-seam[k],axis)<.29f*axis.sqrMagnitude)continue;
                    }
                    groups[g].Add(new Face{Skin=s,A=a,B=b,C=c,Material=name});used.Add(a);used.Add(b);used.Add(c);
                }
            }
            s.Used=used.ToArray();if(s.Used.Length>0)skins.Add(s);
        }
        for(int g=0;g<3;g++)if(groups[g].Count>0)trees[g]=new Tree(groups[g]);
        Debug.Log("[YYB arm geometry] body="+groups[0].Count+" left="+groups[1].Count+" right="+groups[2].Count);
    }
    bool RodCovers(Transform rod,Vector3 start,Vector3 eye){
        if(!rod || !rod.gameObject.activeInHierarchy)return false;
        if(solidRod==null){
            var mesh=rod.GetComponent<MeshFilter>().sharedMesh;rodVertices=mesh.vertices;
            var color=mesh.colors32;var tris=mesh.GetTriangles(0);var opaque=new List<int>();
            for(int f=0;f<tris.Length;f+=3){
                if(color.Length>0 && color[tris[f]].a<192)continue;
                opaque.Add(tris[f]);opaque.Add(tris[f+1]);opaque.Add(tris[f+2]);
            }
            solidRod=opaque.ToArray();
        }
        var a=rod.InverseTransformPoint(start);var b=rod.InverseTransformPoint(eye);
        for(int j=0;j<solidRod.Length;j+=3)
            if(TorsoMeshProbe.Cross(a,b,rodVertices[solidRod[j]],rodVertices[solidRod[j+1]],rodVertices[solidRod[j+2]]))return true;
        return false;
    }
    void EyesAt(float beat){
        if(!lens || !eyes[0] || !eyes[1])return;
        for(int i=0;i<2;i++)if(!rods[i]){
            var obj=GameObject.Find("YYB gift lightstick "+(i==0?"L":"R"));if(obj)rods[i]=obj.transform;
        }
        int hidden=0;bool armHit=false,rodHit=false;
        foreach(var eye in eyes){
            var end=eye.position;
            float depth=Vector3.Dot(end-lens.transform.position,lens.transform.forward);
            if(depth<=lens.nearClipPlane)return;
            var start=lens.orthographic?end-lens.transform.forward*(depth-lens.nearClipPlane):lens.transform.position;
            var lo=Vector3.Min(start,end);var hi=Vector3.Max(start,end);
            bool sleeve=trees[1].Occludes(start,end,lo,hi) || trees[2].Occludes(start,end,lo,hi);
            bool shaft=RodCovers(rods[0],start,end) || RodCovers(rods[1],start,end);
            armHit|=sleeve;rodHit|=shaft;if(sleeve || shaft)hidden++;
        }
        eyeSamples++;if(armHit)eyeArm++;if(rodHit)eyeRod++;
        if(hidden>0 && eyeAny++==0)firstCovered=beat;if(hidden==2)eyeBoth++;
    }
    public void Sample(float beat){
        grip.Sample();
        if(trees.Any(t=>t==null))return;
        foreach(var s in skins)s.SkinFrame();
        foreach(var t in trees)t.Update();
        EyesAt(beat);
        WotaArmPose.Reach l,r;bool solved=PetActions.Current.Sticks.ArmTargets(out l,out r);
        float w=Vector3.Distance(shoulder[0].position,shoulder[1].position);
        if(solved){
            reachError=Mathf.Max(reachError,Vector3.Distance(l.Wrist,hand[0].position)/w,Vector3.Distance(r.Wrist,hand[1].position)/w);
            elbowError=Mathf.Max(elbowError,Vector3.Distance(l.Elbow,elbow[0].position)/w,Vector3.Distance(r.Elbow,elbow[1].position)/w);
        }else unplanned++;
        string match=null;
        for(int i=0;i<2;i++)if(trees[i+1].Hits(trees[0],ref match)){
            if(body<2 || solved && solvedHits<2){
                var p=HitPoint;var s=shoulder[i].position;var e=elbow[i].position;var h=hand[i].position;
                Debug.Log("[YYB sleeve contact] beat="+beat.ToString("F2")+" side="+i+" "+match+" planned="+solved+
                    " shoulderDist="+Vector3.Distance(p,s)/w+" elbowDist="+Vector3.Distance(p,e)/w+" wristDist="+Vector3.Distance(p,h)/w+
                    " point="+PetActions.Current.Actor.transform.InverseTransformPoint(p).ToString("F3",System.Globalization.CultureInfo.InvariantCulture));
            }
            if(solved)solvedHits++;
            if(body++==0)firstBody=beat.ToString("F2")+" "+match;break;
        }
        if(trees[1].Hits(trees[2],ref match)){if(pair++==0)firstPair=beat.ToString("F2")+" "+match;}
        for(int i=0;i<2;i++){
            var fore=(hand[i].position-elbow[i].position).normalized;var palm=(knuckle[i].position-hand[i].position).normalized;
            maxWrist=Mathf.Max(maxWrist,Mathf.Acos(Mathf.Clamp(Vector3.Dot(fore,palm),-1,1))*GazeRange.DegreesPerRadian);
            poseDifference=Mathf.Max(poseDifference,Vector3.Distance(rigHand[i].position,renderedHand[i].position)/Vector3.Distance(shoulder[0].position,shoulder[1].position));
        }
        samples++;
    }
    public void Motion(){
        float now=Time.unscaledTime;
        float dt=now-lastTime;
        for(int i=0;i<2;i++){
            var a=(elbow[i].position-shoulder[i].position).normalized;
            var b=(hand[i].position-elbow[i].position).normalized;
            if(lastTime>=0 && dt>.001f && dt<.080f){
                float dot=Mathf.Min(Vector3.Dot(a,lastUpper[i]),Vector3.Dot(b,lastFore[i]));
                float jump=Mathf.Acos(Mathf.Clamp(dot,-1,1))*GazeRange.DegreesPerRadian;
                largestJump=Mathf.Max(largestJump,jump);
                if(jump>19+dt*650)pops++;
            }
            lastUpper[i]=a;lastFore[i]=b;
        }
        lastTime=now;
    }
    public void Report(string technique){
        grip.Report(technique);
        Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "[YYB eye cover] {0} samples={1} any={2} both={3} sleevesHands={4} opaqueStick={5} firstBeat={6:F2}",
            technique,eyeSamples,eyeAny,eyeBoth,eyeArm,eyeRod,eyeAny==0?-1:firstCovered));
        eyeSamples=eyeAny=eyeBoth=eyeArm=eyeRod=0;
        Debug.Log("[YYB arm clearance] "+technique+" samples="+samples+" body="+body+" betweenArms="+pair+" maxWrist="+maxWrist+
            " rigDifference="+poseDifference+" reachError="+reachError+" elbowError="+elbowError+" unplanned="+unplanned+" solvedHits="+solvedHits+
            " jump="+largestJump+" pops="+pops+" firstBody="+firstBody+" firstPair="+firstPair+
            " pass="+(samples>=8 && body==0 && pair==0 && unplanned==0 && maxWrist<85 && pops==0));
        samples=body=pair=unplanned=solvedHits=pops=0;maxWrist=poseDifference=reachError=elbowError=largestJump=0;lastTime=-1;firstBody=firstPair="";
    }
}
// Sample uniformly in musical time: a slow PNG capture or a busy render frame
// must not give that pose extra weight in an old/new comparison.
sealed class WotaSweepProbe
{
    const float Step=.125f;
    static readonly System.Globalization.CultureInfo Invariant=System.Globalization.CultureInfo.InvariantCulture;
    sealed class Frame {
        public float Beat;
        public Vector3[] Points;
    }
    readonly List<Frame> frames=new List<Frame>();
    readonly Transform camera,left,right;
    readonly WotaArmProbe arms;
    readonly float width;
    public WotaSweepProbe(Camera cam,WotaArmProbe arms,Transform left,Transform right,float width){
        camera=cam.transform;this.arms=arms;this.left=left;this.right=right;this.width=Mathf.Max(.0001f,width);
    }
    public void Observe(float beat,Vector3 leftTip,Vector3 rightTip){
        var center=arms.ShoulderCenter;
        Vector3 Point(Vector3 world){return camera.InverseTransformDirection(world-center)/width;}
        frames.Add(new Frame{Beat=beat,Points=new[]{Point(leftTip),Point(rightTip),Point(arms.Elbow(0)),Point(arms.Elbow(1)),
            camera.InverseTransformDirection(left.up),camera.InverseTransformDirection(right.up)}});
    }
    public void Report(string folder,int move,int beats){
        var aligned=new List<Frame>();
        int i=0;
        for(int tick=0;tick<=beats*8;tick++){
            float beat=tick*Step;
            while(i+1<frames.Count && frames[i+1].Beat<beat)i++;
            if(i+1>=frames.Count)break;
            var a=frames[i];var b=frames[i+1];
            if(a.Beat>beat || b.Beat-a.Beat>.40f)continue;
            float t=Mathf.InverseLerp(a.Beat,b.Beat,beat);
            var points=new Vector3[a.Points.Length];
            for(int k=0;k<points.Length;k++)points[k]=Vector3.Lerp(a.Points[k],b.Points[k],t);
            aligned.Add(new Frame{Beat=beat,Points=points});
        }
        var csv=new System.Text.StringBuilder("beat");
        foreach(string name in new[]{"leftTip","rightTip","leftElbow","rightElbow","leftAxis","rightAxis"})
            csv.Append(","+name+"X,"+name+"Y,"+name+"Z");
        csv.AppendLine();
        foreach(var frame in aligned){
            csv.Append(frame.Beat.ToString("F3",Invariant));
            foreach(var p in frame.Points)csv.Append(string.Format(Invariant,",{0:F5},{1:F5},{2:F5}",p.x,p.y,p.z));
            csv.AppendLine();
        }
        System.IO.File.WriteAllText(System.IO.Path.Combine(folder,"key-"+(move+1)+".csv"),csv.ToString());
        for(int side=0;side<2;side++){
            var acceleration=new List<float>();
            int still=0,corners=0;float travel=0;
            for(int j=2;j<aligned.Count;j++){
                var a=aligned[j-2];var b=aligned[j-1];var c=aligned[j];
                if(a.Beat<.75f || c.Beat>beats-.75f || c.Beat-a.Beat>Step*2.01f)continue;
                var v=(b.Points[side]-a.Points[side])/Step;
                var w=(c.Points[side]-b.Points[side])/Step;
                // Speeds are shoulder widths per beat. Ignore the near-zero
                // velocities of intentional accents when counting hard corners.
                if(w.magnitude<.30f)still++;
                if(v.magnitude>.70f && w.magnitude>.70f && Vector3.Dot(v.normalized,w.normalized)<-.174f)corners++;
                acceleration.Add((w-v).magnitude/Step);travel+=w.magnitude*Step;
            }
            acceleration.Sort();int n=acceleration.Count;
            if(n==0){Debug.LogWarning("[YYB sweep] missing samples for "+(move+1));continue;}
            float p95=acceleration[Mathf.CeilToInt(n*.95f)-1];
            Debug.Log(string.Format(Invariant,"[YYB sweep] key={0} hand={1} intervals={2} tipTravel={3:F2} stillPct={4:F1} hardCorners={5} accel95={6:F1}",
                move+1,side==0?"L":"R",n,travel,100f*still/n,corners,p95));
        }
    }
}
// Measure the displayed palm and the actual handle in the avatar's frame.
sealed class PenlightGripProbe
{
    readonly Transform[] wrists=new Transform[2],middle=new Transform[2],index=new Transform[2],little=new Transform[2],
        thumbs=new Transform[2],second=new Transform[2],sticks=new Transform[2];
    int frames,lost;float leastThumb=1,leastPalm=1,mostPalm=0,leastCurl=1;
    public PenlightGripProbe(Vrm10Instance avatar){
        for(int i=0;i<2;i++){
            string side=i==0?"Left":"Right";
            Func<string,Transform> b=part=>avatar.Humanoid.GetBoneTransform((HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),side+part));
            wrists[i]=b("Hand");middle[i]=b("MiddleProximal");index[i]=b("IndexProximal");little[i]=b("LittleProximal");
            thumbs[i]=b("ThumbProximal");second[i]=b("MiddleIntermediate");
        }
    }
    public void Sample(){
        for(int i=0;i<2;i++){
            if(!sticks[i]){var s=GameObject.Find("YYB gift lightstick "+(i==0?"L":"R"));if(s)sticks[i]=s.transform;}
            var stick=sticks[i];if(!stick || !stick.gameObject.activeInHierarchy){lost++;continue;}
            var palmRay=middle[i].position-wrists[i].position;float length=palmRay.magnitude;var along=palmRay/length;
            var width=index[i].position-little[i].position;var across=(width-along*Vector3.Dot(width,along)).normalized;
            var palm=Vector3.Cross(along,across).normalized;
            if(Vector3.Dot(palm,thumbs[i].position-wrists[i].position)<0)palm=-palm;
            float height=Vector3.Dot(stick.position-wrists[i].position,palm)/length;
            leastPalm=Mathf.Min(leastPalm,height);mostPalm=Mathf.Max(mostPalm,height);
            leastThumb=Mathf.Min(leastThumb,Vector3.Dot(stick.up,across));
            leastCurl=Mathf.Min(leastCurl,Vector3.Dot((second[i].position-middle[i].position).normalized,palm));frames++;
        }
    }
    public void Report(string mode){
        bool ok=frames>0 && lost==0 && leastThumb>.70f && leastPalm>.14f && mostPalm<.59f && leastCurl>.25f;
        Debug.Log("[YYB penlight grip] "+mode+" hands="+frames+" lost="+lost+" thumb="+leastThumb.ToString("F3")+" palm="+leastPalm.ToString("F3")+".."+mostPalm.ToString("F3")+" curl="+leastCurl.ToString("F3")+" pass="+ok);
        frames=lost=0;leastThumb=leastPalm=leastCurl=1;mostPalm=0;
    }
}
