using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using UniVRM10;
using UnityEngine;

// Coordinates come from the rendered YYB model. No system pointer is moved.
public static class TouchProbe
{
    static Vector2 Location(Vrm10Instance avatar,Camera cam,PetPart part)
    {
        var eye=avatar.Runtime.LookAt.LookAtOriginTransform;
        var h=avatar.Humanoid;
        var eyes=(Vector2)cam.WorldToScreenPoint(eye.position);
        float height=Vector2.Distance(eyes,cam.WorldToScreenPoint(h.GetBoneTransform(HumanBodyBones.Hips).position))*2.7f;
        var up=((Vector2)cam.WorldToScreenPoint(eye.position+eye.up*.08f)-eyes).normalized;
        if(part==PetPart.Crown)return eyes+up*(.073f*height);
        if(part==PetPart.Face)return eyes-up*(.008f*height);
        if(part==PetPart.LeftHand || part==PetPart.RightHand){
            var mid=h.GetBoneTransform(part==PetPart.LeftHand ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            return cam.WorldToScreenPoint(mid.position);
        }
        string named=part==PetPart.LeftTail?"左hair1_8_1":part==PetPart.RightTail?"右hair1_8_1":"ﾈｸﾀｲ3";
        var joint=avatar.GetComponentsInChildren<Transform>(true).FirstOrDefault(v=>v.name==named);
        return joint?(Vector2)cam.WorldToScreenPoint(joint.position):new Vector2(-10000,-10000);
    }

    internal static float Shape(SkinnedMeshRenderer skin,params string[] names)
    {
        float peak=0;
        for(int i=0;i<skin.sharedMesh.blendShapeCount;i++){
            string n=skin.sharedMesh.GetBlendShapeName(i);
            if(names.Any(name=>n==name || n.EndsWith("."+name,StringComparison.Ordinal)))
                peak=Mathf.Max(peak,skin.GetBlendShapeWeight(i));
        }
        return peak;
    }

    public static IEnumerator Run(Vrm10Instance avatar,BodyTouch touch,AudioSource voice)
    {
        yield return new WaitForSecondsRealtime(.7f);
        var cam=Camera.main;
        var skin=avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderByDescending(v=>v.sharedMesh ? v.sharedMesh.blendShapeCount : 0).First();
        float original=voice.volume;voice.volume=0;
        try {
            foreach(PetPart part in new[]{PetPart.Crown,PetPart.Face,PetPart.LeftHand,PetPart.RightHand,PetPart.LeftTail,PetPart.RightTail,PetPart.Tie}) {
                Vector2 point=Location(avatar,cam,part);
                if(touch.Pick(cam,point)!=part)touch.TrySample(cam,part,out point);
                PetPart hit=touch.Pick(cam,point);
                float t=Time.unscaledTime;
                touch.Pointer(cam,point,point,t,true,true,false,false);
                touch.Pointer(cam,point,point,t+.055f,false,false,true,false);
                yield return new WaitForSecondsRealtime(.3f);
                yield return new WaitForEndOfFrame();
                string[] shapes=part==PetPart.Face?new[]{"ウィンク","ウィンク右"}:part==PetPart.Crown?new[]{"まばたき","笑い"}:(part==PetPart.LeftTail || part==PetPart.RightTail)?new[]{"びっくり"}:part==PetPart.Tie?new[]{"なごみ"}:new[]{"にっこり","笑い"};
                var key=part==PetPart.Face ? (point.x>=cam.WorldToScreenPoint(avatar.Runtime.LookAt.LookAtOriginTransform.position).x ? ExpressionKey.BlinkLeft:ExpressionKey.BlinkRight) :part==PetPart.Crown?ExpressionKey.Happy:(part==PetPart.LeftTail||part==PetPart.RightTail)?ExpressionKey.Surprised:part==PetPart.Tie?ExpressionKey.Relaxed:ExpressionKey.Happy;
                float expression=avatar.Runtime.Expression.GetWeight(key);
                if(part==PetPart.Face)expression=Mathf.Max(avatar.Runtime.Expression.GetWeight(ExpressionKey.BlinkLeft),avatar.Runtime.Expression.GetWeight(ExpressionKey.BlinkRight));
                float mesh=Shape(skin,shapes);
                var rendered=hit==part && touch.LastAccepted==part && mesh>7f;
                Debug.Log(string.Format(CultureInfo.InvariantCulture,"[YYB tap test] region={0} hit={1} expression={2:F3} mesh={3:F2} rendered={4} turn={5:F1} pitch={6:F1}",part,hit,expression,mesh,rendered,touch.Yaw,touch.Pitch));
                yield return new WaitForSecondsRealtime(1.18f);
            }
            var face=Location(avatar,cam,PetPart.Face);var last=touch.LastAccepted;float now=Time.unscaledTime;
            touch.Pointer(cam,face,face,now,true,true,false,false);
            bool drag=touch.Pointer(cam,face,face+Vector2.right*50,now+.09f,false,true,false,false);
            touch.Pointer(cam,face,face,now+.17f,false,false,true,false);
            Debug.Log("[YYB tap guard] drag="+(!drag && touch.LastAccepted==last));
            touch.Pointer(cam,face,face,now,true,true,false,false);
            bool hold=touch.Pointer(cam,face,face,now+.46f,false,true,false,false);
            touch.Pointer(cam,face,face,now+.54f,false,false,true,false);
            Debug.Log("[YYB tap guard] hold="+(!hold && touch.Current==PetPart.Stroke && touch.LastAccepted==last));
            var outside=new Vector2(-10000,-10000);
            touch.Pointer(cam,outside,outside,now,true,true,false,false);
            touch.Pointer(cam,outside,outside,now+.05f,false,false,true,false);
            Debug.Log("[YYB tap guard] empty="+(touch.Pick(cam,outside)==PetPart.None && touch.LastAccepted==last));
            touch.Pointer(cam,face,face,now,true,true,false,false);
            touch.Pointer(cam,face,face,now+.08f,false,false,true,true);
            Debug.Log("[YYB tap guard] menu="+(touch.LastAccepted==last));
            var eyes=avatar.Runtime.LookAt.LookAtOriginTransform;
            yield return new WaitForSecondsRealtime(3.4f);
            var head=Location(avatar,cam,PetPart.Crown);
            float height=Vector2.Distance(cam.WorldToScreenPoint(eyes.position),cam.WorldToScreenPoint(avatar.Humanoid.GetBoneTransform(HumanBodyBones.Hips).position))*2.7f;
            float t0=Time.unscaledTime;
            touch.StrokePointer(cam,head,t0);touch.StrokePointer(cam,head,t0+.25f);
            Debug.Log("[YYB direct test] stationary="+(touch.Current!=PetPart.Stroke));
            touch.StrokePointer(cam,head+Vector2.right*.056f*height,t0+.36f);touch.StrokePointer(cam,head-Vector2.right*.008f*height,t0+.58f);
            yield return new WaitForSecondsRealtime(.27f);yield return new WaitForEndOfFrame();
            Debug.Log("[YYB direct test] hair stroke="+(touch.Current==PetPart.Stroke && Shape(skin,"まばたき","笑い","にっこり")>40));
            var action=PetActions.Current;action.PickItem("lightstick");float at=Time.unscaledTime;var cheek=Location(avatar,cam,PetPart.Face);
            touch.Pointer(cam,cheek,cheek,at,true,true,false,false);
            touch.Pointer(cam,cheek,cheek+Vector2.right*60,at+.12f,false,true,false,false);
            touch.Pointer(cam,cheek,cheek+Vector2.right*60,at+.18f,false,false,true,false);
            Debug.Log("[YYB direct test] drag keeps item="+(action.Held=="lightstick"));
            var torso=Vector2.Lerp(cam.WorldToScreenPoint(eyes.position),cam.WorldToScreenPoint(avatar.Humanoid.GetBoneTransform(HumanBodyBones.Hips).position),.6f);
            touch.Pointer(cam,torso,torso,at+.31f,true,true,false,false);touch.Pointer(cam,torso,torso,at+.39f,false,false,true,false);
            yield return new WaitForSecondsRealtime(.35f);
            Debug.Log("[YYB direct test] body hands over item="+(action.Held=="" && action.Active=="lightstick" && GameObject.Find("YYB gift lightstick")));
            action.Choose("stop");
        }finally{voice.volume=original;}
    }
}
