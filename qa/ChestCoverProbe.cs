using System.Collections;
using System.Linq;
using UniVRM10;
using UnityEngine;

// Sample the rendered VRM wrists and knuckles, independently of the arm solver.
public static class ChestCoverProbe
{
    static IEnumerator Pose(Vrm10Instance avatar,BodyTouch touch,Camera cam)
    {
        var h=avatar.Humanoid;
        var l=h.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        var r=h.GetBoneTransform(HumanBodyBones.RightUpperArm);
        var lw=h.GetBoneTransform(HumanBodyBones.LeftHand);var rw=h.GetBoneTransform(HumanBodyBones.RightHand);
        var lm=h.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);var rm=h.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        var le=h.GetBoneTransform(HumanBodyBones.LeftLowerArm);var re=h.GetBoneTransform(HumanBodyBones.RightLowerArm);
        var neck=h.GetBoneTransform(HumanBodyBones.Neck);var hips=h.GetBoneTransform(HumanBodyBones.Hips);
        float width=Vector3.Distance(l.position,r.position);
        float leftLength=Vector3.Distance(l.position,le.position)+Vector3.Distance(le.position,lw.position);
        float rightLength=Vector3.Distance(r.position,re.position)+Vector3.Distance(re.position,rw.position);
        yield return new WaitForEndOfFrame();
        Vector2 p;bool hit=touch.TrySample(cam,PetPart.Chest,out p) && touch.Pick(cam,p)==PetPart.Chest;
        float now=Time.unscaledTime;
        if(hit){
            touch.Pointer(cam,p,p,now-.06f,true,true,false,false);
            touch.Pointer(cam,p,p,now,false,false,true,false);
        }
        yield return new WaitForSecondsRealtime(.47f);yield return new WaitForEndOfFrame();
        Vector3 mid=(l.position+r.position)*.5f,side=(l.position-r.position).normalized;
        Vector3 along=(neck.position-hips.position).normalized;
        Vector3 front=Vector3.Cross(along,side).normalized;
        if(Vector3.Dot(front,h.GetBoneTransform(HumanBodyBones.Chest).position-mid)<0)front=-front;
        Vector3 a=(lw.position-mid)/width,b=(rw.position-mid)/width;
        bool central=Mathf.Abs(Vector3.Dot(a,side))<.54f && Mathf.Abs(Vector3.Dot(b,side))<.54f;
        float fa=Vector3.Dot(a,front),fb=Vector3.Dot(b,front),ya=Vector3.Dot(a,along),yb=Vector3.Dot(b,along);
        bool frontOfJacket=fa>.34f && fb>.34f && fa<1.25f && fb<1.25f && ya>-.95f && yb>-.95f && ya<.12f && yb<.12f;
        bool folded=Vector3.Dot(lm.position-lw.position,side)<0 && Vector3.Dot(rm.position-rw.position,side)>0;
        bool lengths=Mathf.Abs(Vector3.Distance(l.position,le.position)+Vector3.Distance(le.position,lw.position)-leftLength)<width*.04f &&
                     Mathf.Abs(Vector3.Distance(r.position,re.position)+Vector3.Distance(re.position,rw.position)-rightLength)<width*.04f;
        bool held=touch.Current==PetPart.Chest && touch.Cover.IsApplied;
        if(!touch.Closeup){
            var head=(Vector2)cam.WorldToScreenPoint(h.GetBoneTransform(HumanBodyBones.Head).position);
            var pelvis=(Vector2)cam.WorldToScreenPoint(hips.position);
            int rad=Mathf.Clamp((int)(Mathf.Abs(head.y-pelvis.y)*.84f),30,Mathf.Min(Screen.width,Screen.height)/2);
            var center=Vector2.Lerp(pelvis,head,.77f);
            MenuProbe.FramePicture("pet-chest-cover",new Rect(Mathf.Clamp((int)center.x-rad,0,Screen.width-2*rad),
                Mathf.Clamp((int)center.y-rad,0,Screen.height-2*rad),2*rad,2*rad));
        }
        yield return new WaitForSecondsRealtime(ChestCover.Duration+.12f);yield return new WaitForEndOfFrame();
        bool released=touch.Current!=PetPart.Chest && !touch.Cover.IsApplied;
        Vector3 endMid=(l.position+r.position)*.5f;
        float leftDiff=((lw.position-endMid)/width-a).magnitude,rightDiff=((rw.position-endMid)/width-b).magnitude;
        bool relaxed=leftDiff>.16f && rightDiff>.16f;
        Debug.Log("[YYB chest cover] closeup="+touch.Closeup+" hit="+hit+" held="+held+" central="+central+" front="+fa+","+fb+
            " vertical="+ya+","+yb+" inward="+folded+" lengths="+lengths+" released="+released+" wristReturn="+leftDiff+","+rightDiff+
            " pass="+(hit && held && central && frontOfJacket && folded && lengths && released && relaxed));
    }
    public static IEnumerator Run(Vrm10Instance avatar,BodyTouch touch)
    {
        yield return Pose(avatar,touch,Camera.main);
        var mode=AvatarBigScreenHandler.ActiveHandlers.FirstOrDefault(m=>m && m.avatarAnimator==PetActions.Current.Actor);
        if(!mode || touch.Closeup)yield break;
        mode.ToggleBigScreenFromUI();
        try{
            yield return new WaitForSecondsRealtime(1.85f);
            yield return Pose(avatar,touch,mode.MainCamera);
        }finally{if(touch.Closeup)mode.ToggleBigScreenFromUI();}
        yield return new WaitForSecondsRealtime(1.6f);
    }
}
