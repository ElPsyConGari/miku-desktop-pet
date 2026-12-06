using System.Collections.Generic;
using UnityEngine;

sealed class PetWotagei
{
    // Small cheering strokes follow a continuous loop, with the free hand answering
    // a fraction of a beat later and a softer return below the accent.
    static Vector3 Cheer(float beat,bool left,float size){
        float cycle=beat*1.5707963f+(left?0:-.40f);
        float pulse=cycle*2+(left?.18f:-.12f);
        float swing=Mathf.Sin(cycle),lift=Mathf.Sin(pulse);
        return new Vector3(.73f+size*(.40f*swing+.10f*Mathf.Cos(pulse)),
            -.14f+size*(.55f*lift+.16f*Mathf.Cos(cycle)),
            17+size*(29*Mathf.Sin(pulse-.32f)+16*Mathf.Sin(cycle-.21f)));
    }
    readonly Arm left,right;
    readonly AnimatedJoint chest;
    readonly Transform spine;
    readonly Vector3 chestSide,chestFacing;
    float handSide=1;
    readonly WotaFootwork footwork;
    readonly WotaArmPose arms;
    WotaTechnique.Motion lastMotion,entryMotion;
    float lastStrength,entryStrength;
    bool hasPose,hasEntry;
    int technique=-1;
    float firstBeat,lastBeat;
    bool restart;
    public int Technique {get{return technique;}}
    public void Trigger(int move){if(move<0 || move>=WotaTechnique.Names.Length)return;technique=move;restart=true;}
    public void CancelTechnique(){technique=-1;restart=false;}
    public void RestoreBody(){footwork.Restore();if(chest.Bone)chest.ReadAnimatedPose();left.RestoreShoulder();right.RestoreShoulder();}
    readonly float localSize;
    bool visible;
    public bool Visible {get{return visible;}}
    internal bool FootworkPosed {get{return footwork.Posed;}}
    internal bool ArmTargets(out WotaArmPose.Reach l,out WotaArmPose.Reach r){
        l=left.Chain.Chosen;r=right.Chain.Chosen;return left.Chain.HavePrevious && right.Chain.HavePrevious;
    }
    public Bounds TravelFromHips {get{return footwork.TravelFromHips;}}
    public PetWotagei(Animator actor,AvatarBodyHull hull,string prefix="YYB concert "){
        footwork=new WotaFootwork(actor);
        chest=new AnimatedJoint(actor.GetBoneTransform(HumanBodyBones.Chest));
        spine=actor.GetBoneTransform(HumanBodyBones.Spine);
        var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();int layer=skin?skin.gameObject.layer:actor.gameObject.layer;
        left=new Arm(actor,true,layer,prefix+"L");right=new Arm(actor,false,layer,prefix+"R");
        if(chest.Bone && left.Upper.Bone && right.Upper.Bone){
            var across=(left.Upper.Bone.position-right.Upper.Bone.position).normalized;
            chestSide=chest.Bone.InverseTransformDirection(across);
            var head=actor.GetBoneTransform(HumanBodyBones.Head);var eyeL=actor.GetBoneTransform(HumanBodyBones.LeftEye);
            var eyeR=actor.GetBoneTransform(HumanBodyBones.RightEye);
            var front=Vector3.Cross(actor.transform.up,across).normalized;
            if(head && eyeL && eyeR && Vector3.Dot(front,(eyeL.position+eyeR.position)*.5f-head.position)<0)front=-front;
            chestFacing=chest.Bone.InverseTransformDirection(front);
        }
        arms=new WotaArmPose(hull,left.Chain,right.Chain);
        localSize=left.Middle && left.Hand.Bone?3.65f*Vector3.Distance(actor.transform.InverseTransformPoint(left.Middle.position),actor.transform.InverseTransformPoint(left.Hand.Bone.position)):.18f;
    }
    public bool Hit(Camera cam,Vector2 point){return left.Hit(cam,point) || right.Hit(cam,point);}
    public void Follow(Camera cam){footwork.Release();chest.ReadAnimatedPose();arms.Forget();hasPose=false;lastStrength=0;left.Follow(cam,localSize);right.Follow(cam,localSize);visible=true;}
    public void Hide(){
        footwork.Release();chest.ReadAnimatedPose();arms.Forget();hasPose=false;lastStrength=0;
        if(!visible)return;
        left.Hide();right.Hide();visible=false;
    }
    public void Pose(Camera cam,float playhead,bool finished,float age,bool gentle,bool grounded,bool music=false,Vector3 stageOffset=default(Vector3)){
        if(!cam || !left.Upper.Bone || !right.Upper.Bone)return;
        bool enter=restart || playhead<lastBeat-.1f || playhead>lastBeat+2.25f;
        if(enter){firstBeat=playhead;hasEntry=hasPose;entryMotion=lastMotion;entryStrength=lastStrength;restart=false;}
        lastBeat=playhead;
        float elapsed=Mathf.Max(0,playhead-firstBeat);
        if(technique>=0 && elapsed>=WotaTechnique.Beats(technique))CancelTechnique();
        float beat=Mathf.Max(0,playhead);
        float blend=Mathf.SmoothStep(0,1,Mathf.Clamp01(age/.30f));
        Vector3 mid=(left.Upper.Bone.position+right.Upper.Bone.position)*.5f;
        float width=Vector3.Distance(left.Upper.Bone.position,right.Upper.Bone.position);
        if(width<.0001f)return;
        if(!hasPose)handSide=Vector3.Dot(left.Upper.Bone.position-right.Upper.Bone.position,cam.transform.right)>=0?1:-1;
        Vector3 side=cam.transform.right*handSide;
        float size=gentle?.72f:1;
        var idle=new WotaTechnique.Motion{Left=Cheer(beat,true,size),Right=Cheer(beat,false,size),
            Chest=new Vector3(2,3.5f*Mathf.Sin(beat*1.5707963f+.36f),1.8f*Mathf.Sin(beat*1.5707963f+.18f))};
        var motion=idle;float strength=0;
        if(music && !finished){
            float localBeat;
            int move=WotaTechnique.MusicPhrase(beat,out localBeat);
            strength=Fade(localBeat/.52f)*Fade((WotaTechnique.Beats(move)-localBeat)/.66f);
            motion=WotaTechnique.Motion.Mix(idle,WotaTechnique.Sample(move,localBeat),strength);
        }
        if(technique>=0 && !finished){
            float attack=Fade(elapsed/.52f),release=Fade((WotaTechnique.Beats(technique)-elapsed)/.66f);
            var call=WotaTechnique.Motion.Mix(hasEntry?entryMotion:motion,WotaTechnique.Sample(technique,elapsed),attack);
            motion=WotaTechnique.Motion.Mix(motion,call,release);
            strength=Mathf.Lerp(strength,Mathf.Lerp(hasEntry?entryStrength:strength,1,attack),release);
        }
        if(grounded && (technique>=0 || music) && !finished)footwork.Apply(cam,motion,strength,stageOffset);
        else footwork.Release();
        if(chest.Bone){
            chest.ReadAnimatedPose();
            var body=motion.Chest;
            var tilt=Quaternion.AngleAxis(body.x,cam.transform.right)*Quaternion.AngleAxis(body.y,cam.transform.up)*Quaternion.AngleAxis(body.z,cam.transform.forward);
            chest.SetWorld(tilt*chest.Bone.rotation);
        }
        if(finished){motion.Left=new Vector3(.88f,.96f,24);motion.Right=new Vector3(.88f,.96f,24);}
        lastMotion=motion;lastStrength=strength;hasPose=true;
        mid=(left.Upper.Bone.position+right.Upper.Bone.position)*.5f;
        var chestUp=spine?(mid-spine.position).normalized:cam.transform.up;
        var chestFront=chest.Bone && chestFacing.sqrMagnitude>.1f?chest.Bone.TransformDirection(chestFacing):-cam.transform.forward;
        if(chest.Bone && chestSide.sqrMagnitude>.1f){
            var outside=chest.Bone.TransformDirection(chestSide).normalized;
            var front=Vector3.Cross(chestUp,outside).normalized;
            if(Vector3.Dot(front,chestFront)<0)front=-front;
            left.LiftShoulder(outside,chestUp,front,motion.Left,blend);
            right.LiftShoulder(-outside,chestUp,front,motion.Right,blend);
            mid=(left.Upper.Bone.position+right.Upper.Bone.position)*.5f;
        }
        if(arms.Solve(cam,mid,side,chestUp,chestFront,width,motion.Left,motion.Right)){
            left.Pose(cam,side,width,motion.Left.z,localSize,blend);
            right.Pose(cam,-side,width,motion.Right.z,localSize,blend);
        }else{
            arms.Forget();left.Follow(cam,localSize);right.Follow(cam,localSize);
        }
        visible=true;
    }
    static float Fade(float t){return Mathf.SmoothStep(0,1,Mathf.Clamp01(t));}
    sealed class Arm
    {
        internal readonly AnimatedJoint Upper,Hand;
        internal readonly Transform Middle;
        readonly AnimatedJoint lower,clavicle;
        internal readonly WotaArmPose.Arm Chain;
        readonly Vector3 restPalm,restAcross;
        readonly float palmSign;
        float roll,rollSpeed;
        readonly Transform root;readonly int layer;
        readonly Finger[] fingers;
        GameObject stick;
        readonly string name;
        public bool Hit(Camera cam,Vector2 point){return stick && stick.activeInHierarchy && PetGift.BladeHit(stick.transform,cam,point);}
        void Ensure(){
            if(stick)return;
            stick=PetGift.Model("lightstick",Hand.Bone?Hand.Bone:root,layer,name);
            if(stick)trail=new LightTrail(root,stick);
        }
        public void Follow(Camera cam,float size){
            ReleaseArm();RestoreShoulder();Ensure();
            if(!stick || !Hand.Bone)return;
            Hold(size);trail.Clear();
        }
        LightTrail trail;
        public Arm(Animator actor,bool left,int layer,string name){
            this.name=name;
            this.layer=layer;root=actor.transform;
            Upper=new AnimatedJoint(actor.GetBoneTransform(left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm));
            clavicle=new AnimatedJoint(actor.GetBoneTransform(left?HumanBodyBones.LeftShoulder:HumanBodyBones.RightShoulder));
            lower=new AnimatedJoint(actor.GetBoneTransform(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm));
            Hand=new AnimatedJoint(actor.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand));
            Middle=actor.GetBoneTransform(left?HumanBodyBones.LeftMiddleProximal:HumanBodyBones.RightMiddleProximal);
            Chain=new WotaArmPose.Arm(left,Upper.Bone,lower.Bone,Hand.Bone,Middle);
            var first=left?HumanBodyBones.LeftThumbProximal:HumanBodyBones.RightThumbProximal;
            fingers=new Finger[5];
            for(int i=0;i<5;i++)fingers[i]=new Finger(actor,(HumanBodyBones)((int)first+i*3));
            if(lower.Bone && Hand.Bone && Middle && fingers[1].Root && fingers[4].Root){
                restPalm=lower.Bone.InverseTransformDirection((Middle.position-Hand.Bone.position).normalized);
                var along=(Middle.position-Hand.Bone.position).normalized;
                var radial=(fingers[1].Root.position-fingers[4].Root.position).normalized;
                restAcross=lower.Bone.InverseTransformDirection(radial);
                float thumb=fingers[0].Root?Vector3.Dot(Vector3.Cross(along,radial),fingers[0].Root.position-Hand.Bone.position):0;
                palmSign=Mathf.Abs(thumb)>.00001f?Mathf.Sign(thumb):(left?-1:1);
            }
        }
        public void Hide(){
            if(stick)stick.SetActive(false);
            if(trail!=null)trail.Clear();
            ReleaseArm();RestoreShoulder();
            if(gripping){foreach(var f in fingers)f.Restore();gripping=false;}
        }
        public void RestoreShoulder(){clavicle.ReadAnimatedPose();}
        public void LiftShoulder(Vector3 outside,Vector3 up,Vector3 front,Vector3 pose,float blend){
            if(!clavicle.Bone || !Upper.Bone)return;
            clavicle.ReadAnimatedPose();
            var current=Upper.Bone.position-clavicle.Bone.position;
            float raised=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.20f,1.55f,pose.y));
            float across=Mathf.Clamp01((.60f-pose.x)/1.45f);
            // Let the shoulder settle on a low swing. Elevation and protraction belong
            // to the overhead reach and the crossing stroke respectively.
            var direction=(outside+up*Mathf.Lerp(-.12f,.33f,raised)+front*(.035f+.21f*across)).normalized;
            var rot=clavicle.Bone.rotation;
            clavicle.SetWorld(Quaternion.Slerp(rot,Quaternion.FromToRotation(current,direction)*rot,blend));
        }
        bool posed,gripping;
        void ReleaseArm(){
            if(!posed)return;
            Upper.ReadAnimatedPose();lower.ReadAnimatedPose();Hand.ReadAnimatedPose();
            posed=false;roll=rollSpeed=0;
        }
        public void Pose(Camera cam,Vector3 side,float width,float angle,float size,float blend){
            var up=cam.transform.up;var near=-cam.transform.forward;
            var pose=Chain.Chosen;
            if(!TwoBonePose.Aim(Upper,lower,Hand.Bone,pose.Wrist,pose.Bend,blend))return;
            bool previous=posed;
            posed=true;
            Ensure();
            if(!stick)return;
            Vector3 axis=WotaArmPose.Blade(side,up,angle);
            Hand.ReadAnimatedPose();
            if(Middle){
                var fore=(Hand.Bone.position-lower.Bone.position).normalized;
                var tangent=WotaArmPose.HandDirection(fore,near,side,axis);
                if(restPalm.sqrMagnitude>.1f && restAcross.sqrMagnitude>.1f){
                    var natural=Quaternion.FromToRotation(lower.Bone.TransformDirection(restPalm),tangent)*lower.Bone.TransformDirection(restAcross);
                    natural=(natural-tangent*Vector3.Dot(tangent,natural)).normalized;
                    var radial=axis-tangent*Vector3.Dot(tangent,axis);
                    float wanted=radial.sqrMagnitude<.02f?roll:Mathf.Atan2(Vector3.Dot(tangent,Vector3.Cross(natural,radial)),Vector3.Dot(natural,radial))*GazeRange.DegreesPerRadian;
                    if(!previous)roll=rollSpeed=0;
                    // At the back of the forearm both roll paths approach the same
                    // direction. Keep the previous side through that singularity.
                    if(previous && Mathf.Abs(wanted)>145 && Mathf.Abs(roll)>10)wanted=Mathf.Sign(roll)*Mathf.Abs(wanted);
                    float goal=Mathf.Clamp(wanted,-74,74);
                    roll=Mathf.SmoothDamp(roll,goal,ref rollSpeed,.10f,235,Mathf.Min(.08f,Time.unscaledDeltaTime));
                    var acrossGrip=Quaternion.AngleAxis(roll,tangent)*natural;
                    lower.SetWorld(Quaternion.AngleAxis(roll*.77f,fore)*lower.Bone.rotation);
                    var pointing=Middle.position-Hand.Bone.position;var spread=fingers[1].Root.position-fingers[4].Root.position;
                    if(Vector3.Cross(pointing,spread).sqrMagnitude>1e-10f){
                        var rotation=Hand.Bone.rotation;
                        var turn=Quaternion.LookRotation(tangent,acrossGrip)*Quaternion.Inverse(Quaternion.LookRotation(pointing,spread));
                        Hand.SetWorld(Quaternion.Slerp(rotation,turn*rotation,blend));
                    }
                }else{
                    var rotation=Hand.Bone.rotation;
                    Hand.SetWorld(Quaternion.Slerp(rotation,Quaternion.FromToRotation(Middle.position-Hand.Bone.position,tangent)*rotation,blend));
                }
            }
            Hold(size);trail.Draw(stick.transform,cam.transform.forward*width*.035f);
        }
        // The shaft sits between the thumb and index finger on the palm side.
        // Its local grip is shared by waving, idle animations and both rhythm games.
        void Hold(float size){
            var hand=Hand.Bone;var shaft=hand.up;var face=hand.forward;var center=hand.position;
            if(Middle && fingers[1].Root && fingers[4].Root){
                var ray=Middle.position-hand.position;float length=ray.magnitude;var along=ray.normalized;
                var width=fingers[1].Root.position-fingers[4].Root.position;
                var radial=(width-along*Vector3.Dot(width,along)).normalized;
                var palm=Vector3.Cross(along,radial).normalized*palmSign;
                shaft=(radial+along*.38f).normalized;face=-palm;
                center=hand.position+along*(length*.98f)+palm*(length*.30f)-radial*(length*.07f);
                var wrap=(along-shaft*Vector3.Dot(along,shaft)).normalized;
                fingers[0].Thumb(along,radial,palm,.12f,1);
                for(int i=1;i<fingers.Length;i++)fingers[i].Curl(wrap,radial,palm,.22f-(i-1)*.025f,0,1);
                size=hand.InverseTransformPoint(Middle.position).magnitude*3.65f;gripping=true;
            }
            stick.transform.SetPositionAndRotation(center,Quaternion.LookRotation(face,shaft));
            stick.transform.localScale=Vector3.one*size;stick.SetActive(true);
        }
    }
    internal sealed class Finger
    {
        readonly AnimatedJoint[] joints = new AnimatedJoint[3];
        readonly Vector3[] localDirection = new Vector3[3];
        public Transform Root { get { return joints[0].Bone; } }

        public Finger(Animator actor, HumanBodyBones first)
        {
            for (int n = 0; n < joints.Length; n++)
                joints[n] = new AnimatedJoint(actor.GetBoneTransform((HumanBodyBones)((int)first + n)));
            for (int n = 0; n < joints.Length; n++) {
                var bone = joints[n].Bone;
                if (!bone) continue;
                var child = n < 2 ? joints[n + 1].Bone : bone.childCount > 0 ? bone.GetChild(0) : null;
                Vector3 axis = child ? child.position - bone.position : bone.position - bone.parent.position;
                localDirection[n] = bone.InverseTransformDirection(axis.normalized);
            }
        }

        public void Restore()
        {
            foreach (var joint in joints) joint.ReadAnimatedPose();
        }

        void Aim(int n, Vector3 direction, float weight)
        {
            var joint = joints[n];
            if (!joint.Bone || localDirection[n].sqrMagnitude < .01f) return;
            joint.ReadAnimatedPose();
            Quaternion rotation = joint.Bone.rotation;
            Quaternion turn = Quaternion.FromToRotation(rotation * localDirection[n], direction);
            joint.SetWorld(Quaternion.Slerp(rotation, turn * rotation, weight));
        }

        public void Curl(Vector3 along, Vector3 across, Vector3 palm, float open, float spread, float weight)
        {
            Vector3 fan = (along + across * spread * open).normalized;
            for (int n = 0; n < joints.Length; n++) {
                float angle = Mathf.Lerp(79 + 71 * n, 3 + 4 * n, open) / GazeRange.DegreesPerRadian;
                Aim(n, fan * Mathf.Cos(angle) + palm * Mathf.Sin(angle), weight);
            }
        }

        public void Thumb(Vector3 along, Vector3 across, Vector3 palm, float open, float weight)
        {
            for (int n = 0; n < joints.Length; n++) {
                Vector3 folded = along * (.63f - .18f * n) + across * (.45f - .70f * n) + palm * (.64f - .18f * n);
                Vector3 extended = along * (.46f + .14f * n) + across * .84f + palm * .19f;
                Aim(n, Vector3.Slerp(folded.normalized, extended.normalized, open), weight);
            }
        }
    }
    // A short ribbon between the last few blade positions draws the arc without leaving a trail while held still.
    sealed class LightTrail
    {
        const int Frames=5;
        const float Interval=.018f;
        readonly GameObject obj;readonly Transform root;readonly Mesh mesh;
        readonly List<Vector3> points=new List<Vector3>(2*Frames);
        readonly Vector3[] inner=new Vector3[Frames],outer=new Vector3[Frames];
        float last=-1;
        Vector3 previousInner,previousOuter;
        public LightTrail(Transform root,GameObject stick){
            this.root=root;obj=new GameObject(stick.name+" afterglow");obj.layer=stick.layer;obj.transform.SetParent(root,false);
            mesh=new Mesh();var colors=new List<Color32>();var triangles=new List<int>();
            for(int i=0;i<Frames;i++){
                points.Add(Vector3.zero);points.Add(Vector3.zero);
                byte a=(byte)(60*(1f-(float)i/(Frames-1)));
                colors.Add(new Color32(62,231,148,(byte)(a/4)));colors.Add(new Color32(139,255,179,a));
                int n=2*i;if(i+1<Frames)triangles.AddRange(new[]{n,n+1,n+2,n+2,n+1,n+3});
            }
            mesh.SetVertices(points);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial=stick.GetComponent<MeshRenderer>().sharedMaterial;
        }
        public void Clear(){last=-1;obj.SetActive(false);}
        public void Draw(Transform stick,Vector3 behind){
            var a=root.InverseTransformPoint(stick.TransformPoint(new Vector3(0,.94f,0))+behind);
            var b=root.InverseTransformPoint(stick.TransformPoint(new Vector3(0,1.09f,0))+behind);
            float now=Time.unscaledTime;
            if(last<0 || now-last>Interval*Frames || (b-previousOuter).sqrMagnitude>144*(b-a).sqrMagnitude){
                for(int i=0;i<Frames;i++){inner[i]=a;outer[i]=b;}
                last=now;
            }else{
                // Store equally spaced instants so the tail has the same length at 30 and 120 fps.
                float dt=Mathf.Max(.0001f,Time.unscaledDeltaTime);
                float gap=now-last;int samples=Mathf.Min(Frames,Mathf.FloorToInt(gap/Interval));
                for(int iSample=1;iSample<=samples;iSample++){
                    for(int i=Frames-1;i>0;i--){inner[i]=inner[i-1];outer[i]=outer[i-1];}
                    float fraction=1-(gap-iSample*Interval)/dt;
                    inner[0]=Vector3.Lerp(previousInner,a,fraction);outer[0]=Vector3.Lerp(previousOuter,b,fraction);
                }
                if(samples>0)last=now-(gap-samples*Interval);
            }
            previousInner=a;previousOuter=b;points[0]=a;points[1]=b;
            bool moving=(a-inner[Frames-1]).sqrMagnitude>(b-a).sqrMagnitude*.15f;
            if(obj.activeSelf!=moving)obj.SetActive(moving);
            if(!moving)return;
            for(int i=1;i<Frames;i++){points[2*i]=inner[i];points[2*i+1]=outer[i];}
            mesh.SetVertices(points);mesh.RecalculateBounds();
        }
    }
}
