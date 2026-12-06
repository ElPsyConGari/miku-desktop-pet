using UnityEngine;

// The normalized space of each ellipsoid turns the segment intersection test into a closest-point query.
sealed class LimbBodyContact
{
    struct Volume {
        Vector3 center,side,up,depth;
        public Volume(Vector3 c,Vector3 x,Vector3 y,Vector3 z,float w,float h,float d) {
            center=c;side=x/w;up=y/h;depth=z/d;
        }
        Vector3 Local(Vector3 v){return new Vector3(Vector3.Dot(v,side),Vector3.Dot(v,up),Vector3.Dot(v,depth));}
        public float Clearance(Vector3 a,Vector3 b){
            var p=Local(a-center);var axis=Local(b-a);
            float t=Mathf.Clamp01(-Vector3.Dot(p,axis)/Mathf.Max(1e-9f,axis.sqrMagnitude));
            return (p+t*axis).sqrMagnitude;
        }
    }
    readonly AvatarBodyHull actual;
    internal AvatarBodyHull Hull {get{return actual;}}
    readonly Transform left,right,hipL,hipR,neck,head,eyes;
    readonly Volume[] hull=new Volume[3];
    Vector3 side,up,near;
    float width;
    public LimbBodyContact(Animator actor,UniVRM10.Vrm10Instance vrm) {
        actual=new AvatarBodyHull(vrm,actor);
        left=actor.GetBoneTransform(HumanBodyBones.LeftUpperArm);right=actor.GetBoneTransform(HumanBodyBones.RightUpperArm);
        hipL=actor.GetBoneTransform(HumanBodyBones.LeftUpperLeg);hipR=actor.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        neck=actor.GetBoneTransform(HumanBodyBones.Neck);head=actor.GetBoneTransform(HumanBodyBones.Head);eyes=actor.GetBoneTransform(HumanBodyBones.LeftEye);
    }
    bool Frame(Camera cam){
        actual.Refresh();
        if(!left || !right || !hipL || !hipR || !neck || !head)return false;
        var pelvis=(hipL.position+hipR.position)*.5f;var chest=(left.position+right.position)*.5f;
        up=(neck.position-pelvis).normalized;var across=left.position-right.position;side=(across-up*Vector3.Dot(across,up)).normalized;
        near=Vector3.Cross(up,side).normalized;if(Vector3.Dot(near,cam.transform.forward)>0)near=-near;
        width=Vector3.Distance(left.position,right.position);float hips=Vector3.Distance(hipL.position,hipR.position);
        float height=Vector3.Distance(chest,pelvis);if(width<1e-4f || height<1e-4f)return false;
        hull[0]=new Volume(Vector3.Lerp(pelvis,chest,.19f),side,up,near,Mathf.Max(hips*.70f,width*.405f),height*.34f,width*.37f);
        hull[1]=new Volume(Vector3.Lerp(pelvis,chest,.66f)+near*width*.035f,side,up,near,width*.50f,height*.435f,width*.425f);
        float eyeHeight=eyes?Vector3.Dot(eyes.position-head.position,up):width*.24f;
        var face=head.position+up*(Mathf.Max(width*.16f,eyeHeight)) +near*width*.06f;
        hull[2]=new Volume(face,side,up,near,width*.435f,width*.50f,width*.43f);return true;
    }
    float Clearance(Vector3 start,Vector3 mid,Vector3 end,bool leg){
        // The ball joints are embedded at the shoulders and hips by design.
        var free=Vector3.Lerp(start,mid,leg?.36f:.24f);
        float min=100;
        for(int i=0;i<hull.Length;i++)min=Mathf.Min(min,Mathf.Min(hull[i].Clearance(free,mid),hull[i].Clearance(mid,end)));
        return min;
    }
    internal float Measure(Camera cam,Vector3 start,Vector3 mid,Vector3 end,bool leg){
        return Frame(cam)?Clearance(start,mid,end,leg):100;
    }
    bool Intersects(bool leg,Vector3 start,Vector3 middle,Vector3 end,Vector3 digits,Vector3 mid,Vector3 tip){
        var swing=Quaternion.FromToRotation(middle-start,mid-start);
        var rotate=Quaternion.FromToRotation(swing*(end-middle),tip-mid)*swing;
        return actual.Hits(Vector3.Lerp(start,mid,leg?.37f:.26f),mid,tip,tip+rotate*(digits-end),leg);
    }
    static bool Pose(LegSkirtCloth garment,Vector3 start,float a,float b,ref Vector3 goal,ref Vector3 pole,out Vector3 mid,out Vector3 tip){
        return garment?garment.WearablePose(start,a,b,ref goal,ref pole,out mid,out tip):TwoBonePose.Solve(start,a,b,goal,pole,out mid,out tip);
    }
    public bool Constrain(Camera cam,LegSkirtCloth garment,bool leg,bool leftSide,Vector3 start,Vector3 middle,Vector3 end,Vector3 digits,ref Vector3 target,ref Vector3 pole){
        if(!Frame(cam))return true;
        float a=Vector3.Distance(start,middle),b=Vector3.Distance(middle,end);
        Vector3 wanted=target,firstPole=pole,mid,tip;
        var firstGoal=wanted;var bendFirst=firstPole;
        if(Pose(garment,start,a,b,ref firstGoal,ref bendFirst,out mid,out tip) && Clearance(start,mid,tip,leg)>=1 && !Intersects(leg,start,middle,end,digits,mid,tip)){
            target=firstGoal;pole=bendFirst;return true;
        }
        var outside=leftSide?side:-side;
        var screenTarget=cam.WorldToScreenPoint(wanted);
        float pixels=Mathf.Max(1,Vector2.Distance(cam.WorldToScreenPoint(start),cam.WorldToScreenPoint(start+cam.transform.right*width)));
        float best=1e18f;
        for(int t=0;t<18;t++) {
            Vector3 goal=wanted;
            if(t<6)goal+=near*(t*.33f*width);
            else if(t<10)goal+=outside*((t-5)*.30f*width)+near*width*.78f;
            else if(t<14)goal=start+(a+b)*(.78f*outside+.65f*near+up*((t-11.5f)*.53f));
            else goal=start+(a+b)*(outside*(t<16?.97f:.34f)+near*(t%2==0?.18f:.86f)-up*.57f);
            for(int k=0;k<4;k++){
                Vector3 bend=k==0?firstPole:k==1?outside+near*.3f:k==2?near+outside*.2f:outside-up*.65f;
                var reachable=goal;
                if(!Pose(garment,start,a,b,ref reachable,ref bend,out mid,out tip))continue;
                float gap=Clearance(start,mid,tip,leg);
                if(gap<1 || Intersects(leg,start,middle,end,digits,mid,tip))continue;
                float screenError=Vector2.Distance(cam.WorldToScreenPoint(tip),screenTarget)/pixels;
                float cost=screenError*.85f+
                    .16f*Vector3.Distance(tip,wanted)/width+.045f*(1-Vector3.Dot(bend.normalized,firstPole))+
                    .08f*Vector3.Distance(mid,middle)/width;
                if(cost<best){best=cost;target=reachable;pole=bend;}
            }
        }
        return best<1e18f;
    }
}
