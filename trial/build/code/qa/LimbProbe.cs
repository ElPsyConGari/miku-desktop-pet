using System.Collections;
using System.Globalization;
using Kirurobo;
using UniVRM10;
using UnityEngine;

public static class LimbProbe
{
    static BodyTouch owner;
    internal static BodyTouch Isolated;
    static Vector2 point;
    static bool down,held,up;
    static int dragCount;

    internal static void PressAt(BodyTouch input,Vector2 at)
    {
        owner=input;point=at;down=held=true;up=false;
    }
    internal static void DragTo(Vector2 at){point=at;}
    internal static void LiftButton(){down=held=false;up=true;}
    internal static void EndInput(BodyTouch input){owner=null;down=held=up=false;input.EndClosePointer();}

    // The explicit QA coroutine injects edge/held events at the same native Update site
    // as desktop input, before Animator evaluation and VRM retargeting.
    public static bool Sample(BodyTouch input,Camera cam,out bool drag)
    {
        drag=false;
        if(owner==null || owner!=input)return Isolated==input;
        drag=input.Pointer(cam,point,point,Time.unscaledTime,down,held,up,false);
        if(drag)dragCount++;
        down=up=false;return true;
    }
    static Vector2 FindTarget(BodyTouch touch,Camera cam,Vector2 end,Vector2 middle,PetPart part)
    {
        for(int i=0;i<=9;i++) {
            var p=Vector2.Lerp(end,middle,i/10f);
            if(touch.Pick(cam,p)==part)return p;
        }
        Vector2 visible;
        return touch.TrySample(cam,part,out visible) ? visible : end;
    }
    public static IEnumerator Run(Vrm10Instance avatar,BodyTouch touch)
    {
        var cam=Camera.main;var win=UniWindowController.current;
        var actions=PetActions.Current;var a=actions.Actor;
        var initial=win ? win.windowPosition : Vector2.zero;
        owner=touch;dragCount=0;
        try {
            var parts=new[]{PetPart.LeftHand,PetPart.RightHand,PetPart.LeftLeg,PetPart.RightLeg};
            var ends=new[]{HumanBodyBones.LeftHand,HumanBodyBones.RightHand,HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot};
            var middles=new[]{HumanBodyBones.LeftLowerArm,HumanBodyBones.RightLowerArm,HumanBodyBones.LeftLowerLeg,HumanBodyBones.RightLowerLeg};
            foreach(var part in parts) {
                int i=System.Array.IndexOf(parts,part);
                var end=avatar.Humanoid.GetBoneTransform(ends[i]);
                var mid=avatar.Humanoid.GetBoneTransform(middles[i]);
                var other=avatar.Humanoid.GetBoneTransform(ends[i^1]);
                var oppositeRig=a.GetBoneTransform(ends[i^1]);
                float crossMotion=0;bool solved=false;Vector2 beforeSolve=Vector2.zero;
                touch.Limbs.ObserveSolve=begin=>{
                    Vector2 otherPixel=cam.WorldToScreenPoint(oppositeRig.position);
                    if(begin)beforeSolve=otherPixel;
                    else{crossMotion=Mathf.Max(crossMotion,Vector2.Distance(beforeSolve,otherPixel));solved=true;}
                };
                // Let the previous released limb finish returning to the animated pose.
                yield return new WaitForSecondsRealtime(.45f);
                yield return new WaitForEndOfFrame();
                Vector2 before=cam.WorldToScreenPoint(end.position),opposite=cam.WorldToScreenPoint(other.position);
                point=FindTarget(touch,cam,before,cam.WorldToScreenPoint(mid.position),part);
                var hit=touch.Pick(cam,point);
                yield return null;
                bool hover=touch.Limbs.Captured==PetPart.None;
                bool gate=BodyTouch.AllowsWindowDrag(point,cam);
                float scale=Vector2.Distance(cam.WorldToScreenPoint(avatar.Humanoid.GetBoneTransform(HumanBodyBones.Head).position),
                    cam.WorldToScreenPoint(avatar.Humanoid.GetBoneTransform(HumanBodyBones.Hips).position));
                var offset=new Vector2((before.x>=opposite.x?1:-1)*scale*.15f,scale*.30f);
                down=held=true;yield return new WaitForSecondsRealtime(.1f);
                point+=offset;yield return new WaitForSecondsRealtime(.22f);yield return new WaitForEndOfFrame();
                Vector2 after=cam.WorldToScreenPoint(end.position);
                float otherMotion=Vector2.Distance(opposite,cam.WorldToScreenPoint(other.position));
                float toward=Vector2.Dot(after-before,offset.normalized);
                bool isolated=touch.Limbs.Captured==part && toward>3 && solved && crossMotion<.1f;
                var noWindow=!win || (win.windowPosition-initial).sqrMagnitude<4;
                held=false;up=true;yield return new WaitForSecondsRealtime(.12f);
                bool released=touch.Limbs.Captured==PetPart.None;
                Debug.Log(string.Format(CultureInfo.InvariantCulture,"[YYB limb] {0} hit={1} hoverClear={2} gated={3} control={4} toward={5:F1} oppositeIdle={6:F1} crossMotion={7:F3} window={8} release={9} pass={10}",
                    part,hit,hover,!gate,isolated,toward,otherMotion,crossMotion,noWindow,released,hover && !gate && isolated && noWindow && released && hit==part));
            }
            var eye=avatar.Runtime.LookAt.LookAtOriginTransform;
            Vector2 eyes=cam.WorldToScreenPoint(eye.position);
            Vector2 faceUp=((Vector2)cam.WorldToScreenPoint(eye.position+eye.up*.08f)-eyes).normalized;
            float height=2.7f*Vector2.Distance(eyes,cam.WorldToScreenPoint(avatar.Humanoid.GetBoneTransform(HumanBodyBones.Hips).position));
            point=eyes+faceUp*(height*.073f);
            bool crown=touch.Pick(cam,point)==PetPart.Crown;
            down=held=true;yield return new WaitForSecondsRealtime(.12f);
            point+=new Vector2(height*.055f,0);
            yield return new WaitForSecondsRealtime(.30f);yield return new WaitForEndOfFrame();
            bool stroke=touch.Current==PetPart.Stroke && avatar.Runtime.Expression.GetWeight(ExpressionKey.Happy)>.2f;
            held=false;up=true;yield return new WaitForSecondsRealtime(.12f);
            Debug.Log("[YYB limb] headPressed="+crown+" stroke="+stroke+" headWindow="+(!win || (win.windowPosition-initial).sqrMagnitude<4)+
                " nativeDragStarts="+dragCount+" nativeHandsSuppressed="+BodyTouch.OwnsLimbInput(a));
        } finally {
            owner=null;down=up=held=false;touch.Limbs.ObserveSolve=null;
            touch.EndClosePointer();
        }
    }
}
