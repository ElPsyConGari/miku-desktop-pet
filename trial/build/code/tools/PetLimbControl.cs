using System;
using UnityEngine;
using UniVRM10;

// A press owns one anatomical chain until release. Targets stay on the screen plane
// through the original hand/foot, and both segment lengths come from the current avatar.
sealed class PetLimbControl
{
    sealed class Chain
    {
        public PetPart Part;
        public AnimatedJoint Upper,Lower;
        public Transform End,Tip;
        public bool Leg;
    }
    readonly Chain[] chains;
    internal readonly LimbBodyContact Contact;
    internal readonly LegSkirtCloth Cloth;
    Chain selected,lastWritten;
    Vector2 press,point,offset;
    Vector3 bendDirection;
    float depth;
    bool moving;
    internal Action<bool> ObserveSolve;
    public PetPart Captured {get{return selected==null ? PetPart.None : selected.Part;}}
    public PetLimbControl(Animator actor,Vrm10Instance vrm)
    {
        Contact=new LimbBodyContact(actor,vrm);
        Cloth=vrm.gameObject.AddComponent<LegSkirtCloth>();Cloth.Bind(vrm);
        chains=new Chain[4];
        for(int i=0;i<chains.Length;i++) {
            bool left=i%2==0,leg=i>=2;
            string side=left?"Left":"Right",name=leg?"Leg":"Arm";
            Func<string,Transform> bone=id=>actor.GetBoneTransform((HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),side+id));
            chains[i]=new Chain{Part=leg?(left?PetPart.LeftLeg:PetPart.RightLeg):(left?PetPart.LeftHand:PetPart.RightHand),
                Leg=leg,Upper=new AnimatedJoint(bone("Upper"+name)),Lower=new AnimatedJoint(bone("Lower"+name)),
                End=bone(leg?"Foot":"Hand"),Tip=bone(leg?"Toes":"MiddleDistal")};
        }
    }
    static float Segment(Vector2 p,Vector2 a,Vector2 b)
    {
        Vector2 axis=b-a;
        return Vector2.Distance(p,a+axis*Mathf.Clamp01(Vector2.Dot(p-a,axis)/Mathf.Max(1,axis.sqrMagnitude)));
    }
    public void Hit(Camera cam,Vector2 p,float scale,ref PetPart best,ref float score)
    {
        foreach(var chain in chains) {
            if(!chain.Upper.Bone || !chain.Lower.Bone || !chain.End)continue;
            Vector3 a=cam.WorldToScreenPoint(chain.Upper.Bone.position),b=cam.WorldToScreenPoint(chain.Lower.Bone.position),
                c=cam.WorldToScreenPoint(chain.End.position);
            if(a.z<=0 || b.z<=0 || c.z<=0)continue;
            float r=Mathf.Max(5f,scale*(chain.Leg?.031f:.026f));
            float d=Mathf.Min(Segment(p,Vector2.Lerp(a,b,chain.Leg?.22f:.32f),b),Segment(p,b,c));
            if(chain.Tip)d=Mathf.Min(d,Segment(p,c,cam.WorldToScreenPoint(chain.Tip.position)));
            float v=d/r;
            if(v<score){best=chain.Part;score=v;}
        }
    }
    public void Press(PetPart part,Camera cam,Vector2 cursor)
    {
        Release();
        for(int i=0;i<chains.Length;i++) {
            var chain=chains[i];
            if(chain.Part!=part || !chain.Upper.Bone || !chain.Lower.Bone || !chain.End)continue;
            selected=chain;press=point=cursor;
            if(chain.Leg)Cloth.Press(part);
            var end=cam.WorldToScreenPoint(chain.End.position);depth=end.z;offset=(Vector2)end-cursor;
            var axis=(chain.End.position-chain.Upper.Bone.position).normalized;
            var elbow=chain.Lower.Bone.position-chain.Upper.Bone.position;
            var bend=elbow-axis*Vector3.Dot(elbow,axis);
            if(bend.magnitude<elbow.magnitude*.12f) {
                var opposite=chains[i^1].Upper.Bone;
                float side=opposite && Vector3.Dot(chain.Upper.Bone.position-opposite.position,cam.transform.right)<0?-1:1;
                bend=chain.Leg ? -cam.transform.forward : cam.transform.right*side+cam.transform.forward*.55f;
            }
            bendDirection=bend.normalized;break;
        }
    }
    public void Move(Vector2 p)
    {
        if(selected==null)return;
        point=p;if((point-press).sqrMagnitude>=9)moving=true;
    }
    public void Release(){selected=null;moving=false;Cloth.Release();}
    public void Restore()
    {
        if(lastWritten==null)return;
        lastWritten.Upper.ReadAnimatedPose();lastWritten.Lower.ReadAnimatedPose();lastWritten=null;
    }
    public void Apply(Camera cam)
    {
        if(selected==null || !moving || depth<=0)return;
        var chain=selected;var lower=chain.Lower.Bone;var b=lower.position;
        if(chain.Leg)Cloth.Drive(cam);
        var goal=cam.ScreenToWorldPoint(new Vector3(point.x+offset.x,point.y+offset.y,depth));
        Vector3 pole=bendDirection;
        if(!Contact.Constrain(cam,chain.Leg?Cloth:null,chain.Leg,chain.Part==PetPart.LeftLeg || chain.Part==PetPart.LeftHand,
            chain.Upper.Bone.position,b,chain.End.position,chain.Tip?chain.Tip.position:chain.End.position,ref goal,ref pole))return;
        if(ObserveSolve!=null)ObserveSolve(true);
        bool solved=TwoBonePose.Aim(chain.Upper,chain.Lower,chain.End,goal,pole,1);
        if(ObserveSolve!=null)ObserveSolve(false);
        if(!solved)return;
        lastWritten=chain;
    }
}
