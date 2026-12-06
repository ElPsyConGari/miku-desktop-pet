using UnityEngine;

// Keep both bone lengths and the elbow's bend plane while aiming an arm or leg.
static class TwoBonePose
{
    internal static bool Solve(Vector3 start,float a,float b,Vector3 goal,Vector3 pole,out Vector3 elbow,out Vector3 end)
    {
        elbow=end=start;
        Vector3 reach=goal-start;
        if(Mathf.Min(a,b)<.00001f || reach.sqrMagnitude<1e-10f)return false;
        Vector3 axis=reach.normalized;
        float length=Mathf.Clamp(reach.magnitude,Mathf.Abs(a-b)+.00001f,(a+b)*.998f);
        Vector3 bend=pole-axis*Vector3.Dot(pole,axis);
        if(bend.sqrMagnitude<.0001f)bend=Vector3.Cross(axis,Vector3.up);
        if(bend.sqrMagnitude<.0001f)bend=Vector3.Cross(axis,Vector3.right);
        float along=(a*a-b*b+length*length)/(2*length);
        elbow=start+along*axis+Mathf.Sqrt(Mathf.Max(0,a*a-along*along))*bend.normalized;
        end=start+length*axis;return true;
    }
    public static bool Aim(AnimatedJoint upper,AnimatedJoint lower,Transform end,Vector3 goal,Vector3 pole,float blend)
    {
        if(blend<=0 || !upper.Bone || !lower.Bone || !end)return false;
        upper.ReadAnimatedPose();lower.ReadAnimatedPose();
        Vector3 start=upper.Bone.position,first=lower.Bone.position-start,second=end.position-lower.Bone.position;
        Vector3 middle,tip;
        if(!Solve(start,first.magnitude,second.magnitude,goal,pole,out middle,out tip))return false;
        Vector3 elbow=middle-start;
        Quaternion pivot=Quaternion.FromToRotation(first,elbow);
        Quaternion upperGoal=pivot*upper.Bone.rotation;
        Quaternion lowerGoal=Quaternion.FromToRotation(pivot*second,tip-middle)*pivot*lower.Bone.rotation;
        upper.SetWorld(Quaternion.Slerp(upper.Bone.rotation,upperGoal,blend));
        lower.SetWorld(Quaternion.Slerp(lower.Bone.rotation,upper.Bone.rotation*Quaternion.Inverse(upperGoal)*lowerGoal,blend));
        return true;
    }
}

sealed class ChestCover
{
    public const float Duration=1.85f;
    sealed class Arm
    {
        public AnimatedJoint Upper,Lower,Hand;
        public Transform Middle,Index,Little;
        public Arm(Animator animator,bool left)
        {
            Upper=new AnimatedJoint(animator.GetBoneTransform(left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm));
            Lower=new AnimatedJoint(animator.GetBoneTransform(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm));
            Hand=new AnimatedJoint(animator.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand));
            Middle=animator.GetBoneTransform(left?HumanBodyBones.LeftMiddleProximal:HumanBodyBones.RightMiddleProximal);
            Index=animator.GetBoneTransform(left?HumanBodyBones.LeftIndexProximal:HumanBodyBones.RightIndexProximal);
            Little=animator.GetBoneTransform(left?HumanBodyBones.LeftLittleProximal:HumanBodyBones.RightLittleProximal);
        }
        public void Restore(){Upper.ReadAnimatedPose();Lower.ReadAnimatedPose();Hand.ReadAnimatedPose();}
        public void Fold(Vector3 wrist,Vector3 side,Vector3 up,Vector3 front,float blend)
        {
            if(!TwoBonePose.Aim(Upper,Lower,Hand.Bone,wrist,side*.60f-up*.91f+front*.16f,blend) || !Middle)return;
            Vector3 finger=Middle.position-Hand.Bone.position;
            Vector3 across=Index && Little ? Index.position-Little.position : Vector3.zero;
            Vector3 aim=(up*.71f-side*.69f-front*.21f).normalized;
            Hand.ReadAnimatedPose();
            Quaternion turn=Quaternion.FromToRotation(finger,aim);
            if(Vector3.Cross(finger,across).sqrMagnitude>1e-10f)
                turn=Quaternion.LookRotation(aim,side)*Quaternion.Inverse(Quaternion.LookRotation(finger,across));
            Hand.SetWorld(Quaternion.Slerp(Hand.Bone.rotation,turn*Hand.Bone.rotation,blend));
        }
    }
    readonly Arm left,right;
    readonly Transform chest,neck,hips;
    public bool IsApplied {get;private set;}
    public ChestCover(Animator actor)
    {
        left=new Arm(actor,true);right=new Arm(actor,false);
        chest=actor.GetBoneTransform(HumanBodyBones.Chest);
        neck=actor.GetBoneTransform(HumanBodyBones.Neck);
        hips=actor.GetBoneTransform(HumanBodyBones.Hips);
    }
    public void Restore()
    {
        if(!IsApplied)return;
        left.Restore();right.Restore();IsApplied=false;
    }
    public void Apply(float age)
    {
        if(!left.Upper.Bone || !right.Upper.Bone || !neck || !hips || !chest)return;
        float blend=Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Min(age/.31f,(Duration-age)/.45f)));
        if(blend<=0)return;
        Vector3 shoulder=left.Upper.Bone.position,opposite=right.Upper.Bone.position;
        float width=Vector3.Distance(shoulder,opposite);
        if(width<.0001f)return;
        Vector3 mid=(shoulder+opposite)*.5f,side=(shoulder-opposite)/width;
        Vector3 spine=neck.position-hips.position;
        Vector3 up=(spine-Vector3.Dot(spine,side)*side).normalized;
        Vector3 front=Vector3.Cross(up,side).normalized;
        if(Vector3.Dot(front,chest.position-mid)<0)front=-front;
        // Stagger the wrists on the jacket, with the fingers crossing the centre at two heights.
        left.Fold(mid+width*(side*.19f-up*.51f+front*.77f),side,up,front,blend);
        right.Fold(mid+width*(-side*.15f-up*.29f+front*.73f),-side,up,front,blend);
        IsApplied=true;
    }
}
