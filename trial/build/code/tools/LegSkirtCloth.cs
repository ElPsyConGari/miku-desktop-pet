using System;
using System.Collections.Generic;
using UniVRM10;
using UnityEngine;

// Apply contact to the final spring pose before the main camera draws the avatar.
public sealed class LegSkirtCloth : MonoBehaviour
{
    sealed class Panel
    {
        public Transform Root,Tip;
        public Vector3 Rest;
        public Matrix4x4 Turn;
        public bool Modified;
        public float Angle;
    }
    readonly List<Panel> panels=new List<Panel>();
    readonly Dictionary<Transform,Panel> byJoint=new Dictionary<Transform,Panel>();
    Transform hips,spine,leftThigh,rightThigh,leftKnee,rightKnee,leftFoot,rightFoot;
    GarmentContact garment;
    Camera view;
    PetPart leg;
    Vector3 pressedThigh,pressedFoot;
    bool driven;
    int rendered=-1;
    bool dancing;
    internal Action<bool> ObserveRender;
    internal int DisplayVersion {get;private set;}
    internal double LastContactMs {get;private set;}

    internal void Bind(Vrm10Instance avatar)
    {
        var h=avatar.Humanoid;
        hips=h.GetBoneTransform(HumanBodyBones.Hips);
        spine=h.GetBoneTransform(HumanBodyBones.Spine);
        leftThigh=h.GetBoneTransform(HumanBodyBones.LeftUpperLeg);rightThigh=h.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        leftKnee=h.GetBoneTransform(HumanBodyBones.LeftLowerLeg);rightKnee=h.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        leftFoot=h.GetBoneTransform(HumanBodyBones.LeftFoot);rightFoot=h.GetBoneTransform(HumanBodyBones.RightFoot);
        foreach(var spring in avatar.SpringBone.Springs){
            if(spring.Name==null || !spring.Name.StartsWith("Skirt panel ",StringComparison.Ordinal) || spring.Joints.Count<2)continue;
            var a=spring.Joints[0];var b=spring.Joints[1];
            if(!a || !b)continue;
            var panel=new Panel{Root=a.transform,Tip=b.transform};
            panels.Add(panel);byJoint[panel.Root]=panel;byJoint[panel.Tip]=panel;
        }
        if(panels.Count>0)garment=GarmentContact.Find(avatar);
        enabled=false;
    }
    internal void Press(PetPart part)
    {
        if(!hips || !spine || panels.Count==0)return;
        leg=part;driven=false;
        bool left=part==PetPart.LeftLeg;
        var upper=left?leftThigh:rightThigh;var knee=left?leftKnee:rightKnee;var foot=left?leftFoot:rightFoot;
        if(!upper || !knee || !foot){leg=PetPart.None;return;}
        float length=Mathf.Max(.0001f,Vector3.Distance(upper.position,knee.position));
        pressedThigh=hips.InverseTransformDirection((knee.position-upper.position)/length);
        pressedFoot=hips.InverseTransformDirection((foot.position-upper.position)/length);
        foreach(var p in panels)p.Rest=hips.InverseTransformDirection(p.Tip.position-p.Root.position).normalized;
    }
    static float Soften(float value,float limit,float span){
        float start=limit-span;
        return value<=start?value:limit-span*Mathf.Exp(-(value-start)/span);
    }
    // Once the thigh reaches the sewn waistband, further vertical pointer travel
    // bends the knee. Keep the starting pose available, including a seated avatar.
    internal bool WearablePose(Vector3 hip,float thigh,float shin,ref Vector3 goal,ref Vector3 pole,out Vector3 knee,out Vector3 ankle){
        if(garment==null || leg==PetPart.None)return TwoBonePose.Solve(hip,thigh,shin,goal,pole,out knee,out ankle);
        var up=(spine.position-hips.position).normalized;
        var sideAxis=(rightThigh.position-leftThigh.position).normalized;
        float footHeight=Vector3.Dot(goal-hip,up)/thigh;
        float initialFoot=Vector3.Dot(hips.TransformDirection(pressedFoot),up);
        float maxFoot=Mathf.Max(-.72f,initialFoot+.04f);
        goal+=up*((Soften(footHeight,maxFoot,.16f)-footHeight)*thigh);
        if(!TwoBonePose.Solve(hip,thigh,shin,goal,pole,out knee,out ankle))return false;
        var direction=(knee-hip)/thigh;
        float high=Vector3.Dot(direction,up);
        var horizontal=direction-up*high;
        if(horizontal.sqrMagnitude<1e-8f)horizontal=sideAxis*(leg==PetPart.RightLeg?1:-1);
        horizontal=horizontal.normalized;
        float sideways=Mathf.Abs(Vector3.Dot(horizontal,sideAxis));
        float initial=Vector3.Dot(hips.TransformDirection(pressedThigh),up);
        float limit=Mathf.Max(initial+.025f,Mathf.Lerp(-.34f,-.54f,sideways*sideways));
        float allowed=Soften(high,limit,.12f);
        if(high-allowed<.0001f)return true;
        // At the height limit the knee can still sweep around the hip. Select the
        // closest bend direction on that circle that keeps the ankle at the cursor.
        float radius=thigh*Mathf.Sqrt(Mathf.Max(0,1-allowed*allowed));
        float kneeY=allowed*thigh;
        var reach=ankle-hip;float y=Vector3.Dot(reach,up);
        var plan=reach-up*y;float width=plan.magnitude;
        if(radius*width>1e-7f){
            var heading=plan/width;var tangent=Vector3.Cross(up,heading);
            float cosine=Mathf.Clamp((thigh*thigh+reach.sqrMagnitude-shin*shin-2*kneeY*y)/(2*radius*width),-1,1);
            float sign=Vector3.Dot(horizontal,tangent);
            if(Mathf.Abs(sign)<.0001f)sign=Vector3.Dot(pole,tangent);
            horizontal=heading*cosine+tangent*(Mathf.Sign(sign)*Mathf.Sqrt(1-cosine*cosine));
        }
        knee=hip+horizontal*radius+up*kneeY;
        ankle=knee+(ankle-knee).normalized*shin;
        goal=ankle;pole=(knee-hip).normalized;
        return true;
    }
    internal void Drive(Camera cam){
        if(leg==PetPart.None || !cam)return;
        view=cam;driven=true;enabled=true;
    }
    internal void Release(){leg=PetPart.None;driven=false;}
    internal void Dance(Camera cam,bool active){
        active=active && cam && garment!=null && hips && spine && leftThigh && rightThigh && leftKnee && rightKnee;
        if(active){
            view=cam;
            if(!dancing && !driven)foreach(var p in panels){p.Angle=0;p.Modified=false;}
            enabled=true;
        }
        dancing=active;
    }
    void OnEnable(){Camera.onPreCull+=BeforeRender;}
    void OnDisable()
    {
        Camera.onPreCull-=BeforeRender;
        foreach(var p in panels){p.Angle=0;p.Modified=false;}
        if(garment!=null)garment.Reset();
        DisplayVersion++;
    }
    void OnDestroy(){if(garment!=null)garment.Dispose();}
    internal Vector3[] DisplayOffsets(SkinnedMeshRenderer skin){return garment!=null ? garment.Offsets(skin) : null;}
    internal string DescribeVertex(int id){return garment!=null?garment.Describe(id):"";}
    // The spring system retains its native transforms. The renderer and picker both
    // receive the final fold through the garment mesh, even if Unity cached its bones.
    internal Matrix4x4 FoldedWorld(Transform bone,Matrix4x4 native){
        Panel panel;
        return byJoint.TryGetValue(bone,out panel) && panel.Modified ? panel.Turn*native : native;
    }
    static Vector3 Closest(Vector3 p,Vector3 start,Vector3 end){
        var axis=end-start;
        return start+axis*Mathf.Clamp01(Vector3.Dot(p-start,axis)/Mathf.Max(.0000001f,axis.sqrMagnitude));
    }
    static float FoldAt(Vector3 point,Vector3 legPoint,Vector3 center,Vector3 radial,Vector3 up,float invLength){
        var outToLeg=legPoint-center;
        outToLeg-=up*Vector3.Dot(outToLeg,up);
        float sector=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.84f,Vector3.Dot(radial,outToLeg.normalized)));
        float near=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,.72f,Vector3.Distance(point,legPoint)*invLength));
        return sector*near;
    }
    float FoldPanels(Vector3 up,bool held){
        bool left=leg==PetPart.LeftLeg;
        var thigh=left?leftThigh:rightThigh;var shin=left?leftKnee:rightKnee;var foot=left?leftFoot:rightFoot;
        Vector3 upper=thigh.position,knee=shin.position,ankle=foot.position;
        float invLength=1/Mathf.Max(.0001f,Vector3.Distance(upper,knee));
        var thighDelta=(knee-upper)*invLength-hips.TransformDirection(pressedThigh);
        var footDelta=(ankle-upper)*invLength-hips.TransformDirection(pressedFoot);
        float amount=held?Mathf.Clamp01(thighDelta.magnitude*.89f+Mathf.Max(0,Vector3.Dot(footDelta,up))*.45f):0;
        float hipAngle=Mathf.Acos(Mathf.Clamp(Vector3.Dot((knee-upper).normalized,-up),-1,1))*57.29578f;
        var sweep=knee-upper;sweep=(sweep-up*Vector3.Dot(sweep,up)).normalized;
        var center=Vector3.zero;foreach(var p in panels)center+=p.Root.position;center/=panels.Count;
        bool update=rendered!=Time.frameCount;rendered=Time.frameCount;
        float maxAngle=0;
        foreach(var p in panels){
            p.Modified=false;
            var ray=p.Tip.position-p.Root.position;
            var rest=hips.TransformDirection(p.Rest);
            var radial=p.Root.position-center;radial=(radial-up*Vector3.Dot(radial,up)).normalized;
            float target=0;
            if(amount>.001f){
                var probe=p.Root.position+rest*(ray.magnitude*.82f);
                var onThigh=Closest(probe,Vector3.Lerp(upper,knee,.17f),knee);
                var onShin=Closest(probe,knee,ankle);
                float support=Mathf.Max(FoldAt(probe,onThigh,center,radial,up,invLength),FoldAt(probe,onShin,center,radial,up,invLength));
                float sector=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.93f,Vector3.Dot(radial,sweep)));
                float steep=Mathf.SmoothStep(0,1,Mathf.InverseLerp(58,100,hipAngle));
                target=Mathf.Max(57*amount*support,(hipAngle-20)*steep*sector*amount);
            }
            if(update){
                float speed=target>p.Angle?30:12;
                p.Angle=Mathf.Lerp(p.Angle,target,1-Mathf.Exp(-speed*Mathf.Min(.16f,Time.unscaledDeltaTime)));
            }
            maxAngle=Mathf.Max(maxAngle,p.Angle);
            if(p.Angle<.035f || ray.sqrMagnitude<1e-10f)continue;
            float restAngle=Mathf.Acos(Mathf.Clamp(Vector3.Dot(rest,-up),-1,1))*57.29578f;
            float angle=Mathf.Min(restAngle+p.Angle,125f)*.017453293f;
            var dir=ray.normalized;
            if(Vector3.Dot(dir,-up)<=Mathf.Cos(angle))continue;
            var outside=(dir-up*Vector3.Dot(dir,up)).normalized;
            if(Vector3.Dot(outside,radial)<.38f)outside=radial;
            var turn=Quaternion.FromToRotation(dir,-up*Mathf.Cos(angle)+outside*Mathf.Sin(angle));
            var pivot=p.Root.position;
            p.Turn=Matrix4x4.TRS(pivot-turn*pivot,turn,Vector3.one);p.Modified=true;
        }
        return maxAngle;
    }
    void BeforeRender(Camera cam){
        if(cam!=view || !hips || !spine || !isActiveAndEnabled)return;
        var up=(spine.position-hips.position).normalized;
        bool held=driven && leg!=PetPart.None;
        if(ObserveRender!=null)ObserveRender(true);
        long start=ObserveRender!=null?System.Diagnostics.Stopwatch.GetTimestamp():0;
        float fold=0;
        if(held || !dancing)fold=FoldPanels(up,held);
        bool settling=false;
        if(dancing || held || fold>=.035f){
            var left=leftThigh.position;var right=rightThigh.position;
            var l=left-leftKnee.position;var r=right-rightKnee.position;
            float size=(l.magnitude+r.magnitude)*.5f;
            var thighs=l.normalized+r.normalized;
            var legAxis=thighs.normalized;
            float bend=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.76f,Vector3.Dot(legAxis,up)));
            float together=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.65f,thighs.magnitude));
            var clothAxis=Vector3.Lerp(up,legAxis,.74f*bend*together).normalized;
            var across=right-left;
            if(Vector3.Cross(clothAxis,across.normalized).sqrMagnitude<.16f)clothAxis=up;
            if(garment!=null)garment.Solve((left+right)*.5f,clothAxis,across,size,held || fold>=.035f,fold>=.035f?this:null,up);
        }else if(garment!=null)settling=garment.Release();
        DisplayVersion++;
        if(ObserveRender!=null){
            LastContactMs=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000.0/System.Diagnostics.Stopwatch.Frequency;
            ObserveRender(false);
        }
        if(!held && !dancing && fold<.035f && !settling)enabled=false;
    }
}
