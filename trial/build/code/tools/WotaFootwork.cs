using UnityEngine;

// Each phrase has a fixed floor anchor in avatar space. The pelvis moves between the feet.
sealed class WotaFootwork
{
    sealed class Leg {
        public readonly AnimatedJoint Thigh,Shin,Foot;
        readonly Quaternion neutral;
        public Leg(Animator actor,bool left,Quaternion face){
            Thigh=new AnimatedJoint(actor.GetBoneTransform(left?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg));
            Shin=new AnimatedJoint(actor.GetBoneTransform(left?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg));
            Foot=new AnimatedJoint(actor.GetBoneTransform(left?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot));
            neutral=Foot.Bone?Quaternion.Inverse(face)*Foot.Bone.rotation:Quaternion.identity;
        }
        public bool Ready {get{return Thigh.Bone && Shin.Bone && Foot.Bone;}}
        public float Length {get{return Vector3.Distance(Thigh.Bone.position,Shin.Bone.position)+Vector3.Distance(Shin.Bone.position,Foot.Bone.position);}}
        public float ExcessHeight(Vector3 goal,Vector3 up,float length){
            var reach=Thigh.Bone.position-goal;float height=Vector3.Dot(reach,up);
            float horizontal=(reach-up*height).sqrMagnitude;
            return height-Mathf.Sqrt(Mathf.Max(0,length*length*.986f-horizontal));
        }
        public void Place(Vector3 target,Vector3 pole,Quaternion stage,Vector3 up,float yaw,float strength){
            var native=Foot.Bone.rotation;
            if(!TwoBonePose.Aim(Thigh,Shin,Foot.Bone,target,pole,strength))return;
            Foot.ReadAnimatedPose();
            Foot.SetWorld(Quaternion.Slerp(native,Quaternion.AngleAxis(yaw,up)*stage*neutral,strength));
        }
        public void Restore(){Thigh.ReadAnimatedPose();Shin.ReadAnimatedPose();Foot.ReadAnimatedPose();}
    }
    readonly Transform root;
    readonly AnimatedJoint hip;
    readonly Leg left,right;
    readonly Quaternion neutralHip;
    readonly float halfStance,hipAboveThigh,ankleHeight,standingHeight;
    readonly Vector3 shoulderSpan,restFloor;
    public Bounds TravelFromHips {get;private set;}
    readonly DanceViewport viewport=new DanceViewport();
    Vector3 floorLocal,baseHip,lastHip;
    bool anchored,written;
    internal bool Posed {get{return written;}}
    public WotaFootwork(Animator actor){
        root=actor.transform;hip=new AnimatedJoint(actor.GetBoneTransform(HumanBodyBones.Hips));
        var l=actor.GetBoneTransform(HumanBodyBones.LeftUpperLeg);var r=actor.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        var shoulderL=actor.GetBoneTransform(HumanBodyBones.LeftUpperArm);var shoulderR=actor.GetBoneTransform(HumanBodyBones.RightUpperArm);
        var head=actor.GetBoneTransform(HumanBodyBones.Head);
        if(!l || !r || !hip.Bone || !shoulderL || !shoulderR)return;
        var stage=Quaternion.LookRotation(Vector3.Cross(root.up,l.position-r.position),root.up);
        left=new Leg(actor,true,stage);right=new Leg(actor,false,stage);
        if(left.Ready && right.Ready){
            ankleHeight=Mathf.Min(root.InverseTransformPoint(left.Foot.Bone.position).y,root.InverseTransformPoint(right.Foot.Bone.position).y);
            var center=root.InverseTransformPoint((left.Foot.Bone.position+right.Foot.Bone.position)*.5f);
            restFloor=new Vector3(center.x,ankleHeight,center.z);
        }
        shoulderSpan=root.InverseTransformPoint(shoulderL.position)-root.InverseTransformPoint(shoulderR.position);
        standingHeight=head?root.InverseTransformPoint(head.position).y-ankleHeight:shoulderSpan.magnitude*6;
        var travel=Travel(shoulderSpan.magnitude,standingHeight);
        travel.center+=Vector3.up*(ankleHeight-root.InverseTransformPoint(hip.Bone.position).y);
        TravelFromHips=travel;
        neutralHip=Quaternion.Inverse(stage)*hip.Bone.rotation;
        float width=Mathf.Max(.00001f,Vector3.Distance(shoulderL.position,shoulderR.position));
        halfStance=Mathf.Clamp(Vector3.Distance(l.position,r.position)/(2*width),.28f,.56f);
        hipAboveThigh=Vector3.Dot(hip.Bone.position-(l.position+r.position)*.5f,root.up)/width;
    }
    public void Restore(){
        if(!written)return;
        if((hip.Bone.localPosition-lastHip).sqrMagnitude<1e-9f)hip.Bone.localPosition=baseHip;
        hip.ReadAnimatedPose();left.Restore();right.Restore();written=false;
    }
    public void Release(){Restore();if(anchored)viewport.Release();anchored=false;}
    static Bounds Travel(float width,float height){
        var bounds=new Bounds();
        bounds.SetMinMax(new Vector3(-4.1f*width,-.66f*width,-1.4f*width),new Vector3(4.1f*width,height+3.45f*width,1.4f*width));
        return bounds;
    }
    public void Apply(Camera cam,WotaTechnique.Motion motion,float strength,Vector3 stageOffset){
        if(left==null || !left.Ready || !right.Ready || strength<=.0001f)return;
        var up=root.up;var look=-cam.transform.forward;
        var front=(look-up*Vector3.Dot(look,up)).normalized;
        if(front.sqrMagnitude<.1f)return;
        var side=Vector3.Cross(front,up).normalized;
        float width=root.TransformVector(shoulderSpan).magnitude;
        if(!anchored){
            var a=left.Foot.Bone.position;var b=right.Foot.Bone.position;
            floorLocal=root.InverseTransformPoint((a+b)*.5f-stageOffset);
            floorLocal.y=ankleHeight;
            if(DeskDance.Active)floorLocal=restFloor;
            else{
                float height=root.TransformVector(Vector3.up*standingHeight).magnitude;
                var fitted=viewport.Fit(cam,root.TransformPoint(floorLocal)+stageOffset,Travel(width,height),1);
                floorLocal=root.InverseTransformPoint(fitted-stageOffset);
            }
            anchored=true;
        }
        var origin=root.TransformPoint(floorLocal)+stageOffset;
        var stage=Quaternion.LookRotation(front,up);
        var l=motion.LeftFoot;var r=motion.RightFoot;
        var lGoal=origin+width*(side*(halfStance+l.x)+up*l.y+front*l.z);
        var rGoal=origin+width*(-side*(halfStance+r.x)+up*r.y+front*r.z);
        float ll=left.Length,rl=right.Length,legLength=(ll+rl)*.5f;
        var h=motion.Hips;
        hip.ReadAnimatedPose();
        var original=hip.Bone.position;var rotation=hip.Bone.rotation;baseHip=hip.Bone.localPosition;
        var turned=Quaternion.AngleAxis(h.z,up)*stage*neutralHip;
        var target=origin+side*(h.x*width)+up*((.955f-h.y)*legLength+hipAboveThigh*width);
        hip.SetWorld(Quaternion.Slerp(rotation,turned,strength));
        hip.Bone.position=target;
        float lower=Mathf.Max(0,Mathf.Max(left.ExcessHeight(lGoal,up,ll),right.ExcessHeight(rGoal,up,rl)));
        hip.Bone.position=Vector3.Lerp(original,target-up*lower,strength);lastHip=hip.Bone.localPosition;
        left.Place(lGoal,front+side*.39f,stage,up,-11-5*l.x,strength);
        right.Place(rGoal,front-side*.39f,stage,up,11+5*r.x,strength);
        written=true;
    }
}
