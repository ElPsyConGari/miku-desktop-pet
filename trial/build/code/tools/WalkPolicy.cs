using System;
using Kirurobo;
using UnityEngine;

// Sample the wait only when a new idle period begins or an uninterrupted stroll ends.
internal sealed class WalkSchedule
{
    float next;
    bool interacting,wasWalking;

    public WalkSchedule(float now){next=now+UnityEngine.Random.Range(120f,180f);}
    public bool Pause(float now,bool busy,bool walking)
    {
        if(busy){interacting=true;wasWalking=false;return true;}
        if(interacting) {
            next=now+UnityEngine.Random.Range(120f,180f);
            interacting=false;
        } else if(wasWalking && !walking)next=now+UnityEngine.Random.Range(240f,420f);
        wasWalking=walking && now>=next;
        return now<next;
    }
}

public static class WalkPolicy
{
    static Animator pet;
    static AvatarLocomotionController owner;
    static WalkSchedule schedule;
    static Transform head,hips,leftFoot,rightFoot,leftHand,rightHand;

    static void Bind(Animator actor)
    {
        if(actor==pet)return;
        pet=actor;owner=null;schedule=new WalkSchedule(Time.unscaledTime);
        head=actor.GetBoneTransform(HumanBodyBones.Head);hips=actor.GetBoneTransform(HumanBodyBones.Hips);
        leftFoot=actor.GetBoneTransform(HumanBodyBones.LeftFoot);rightFoot=actor.GetBoneTransform(HumanBodyBones.RightFoot);
        leftHand=actor.GetBoneTransform(HumanBodyBones.LeftHand);rightHand=actor.GetBoneTransform(HumanBodyBones.RightHand);
    }

    internal static bool NearAvatar(Animator actor,Camera cam,Vector2 point)
    {
        if(!cam || point.x<0 || point.y<0 || point.x>=Screen.width || point.y>=Screen.height)return false;
        Bind(actor);
        if(!head || !hips)return false;
        Vector3 eye=cam.WorldToScreenPoint(head.position);
        if(eye.z<=0)return false;
        Vector2 pelvis=cam.WorldToScreenPoint(hips.position);
        Vector2 feet=leftFoot && rightFoot ? (Vector2)cam.WorldToScreenPoint((leftFoot.position+rightFoot.position)*.5f) : pelvis+(pelvis-(Vector2)eye);
        float height=Mathf.Max(15,2.85f*Vector2.Distance(eye,pelvis));
        if(GazeRange.Evaluate(point.x,point.y,eye.x,eye.y,feet.x,feet.y,height).Weight>0)return true;
        float handRadius=Mathf.Clamp(.11f*height,14,65);
        return (leftHand && Vector2.Distance(point,cam.WorldToScreenPoint(leftHand.position))<=handRadius) ||
            (rightHand && Vector2.Distance(point,cam.WorldToScreenPoint(rightHand.position))<=handRadius);
    }

    static Vector2 WindowPointer()
    {
        var win=UniWindowController.current;
        if(!win)return Input.mousePosition;
        Vector2 size=win.windowSize;
        if(size.x<1 || size.y<1)return new Vector2(-1,-1);
        Vector2 relative=UniWindowController.GetCursorPosition()-win.windowPosition;
        return new Vector2(relative.x*Screen.width/size.x,relative.y*Screen.height/size.y);
    }

    internal static bool Engaged(PetActions actions,Camera cam,Vector2 pointer)
    {
        var a=actions.Actor;
        return actions.Interacting || a.GetBool("isDragging") || a.GetBool("isBigScreen") || a.GetBool("isDancing") ||
            DeskDance.Active || NativeSongs.PlayerBusy || MenuActions.IsAnyMenuOpen() || NearAvatar(a,cam,pointer);
    }

    public static bool ShouldPause(AvatarLocomotionController mover,bool walking)
    {
        var actions=PetActions.Current;
        if(actions==null || !actions.Actor || !actions.Actor.isActiveAndEnabled) {
            // The native locomotion components also run during the VRM import.
            var settings=SaveLoadHandler.Instance;
            return settings!=null && settings.data!=null && settings.data.selectedModelPath!=null &&
                settings.data.selectedModelPath.EndsWith("YYB-Miku-Desktop.vrm",StringComparison.OrdinalIgnoreCase);
        }
        Bind(actions.Actor);
        // Both the custom loader and the model can have an active controller driving the same desktop window.
        if(mover.Animator!=pet)return true;
        if(!owner || !owner.isActiveAndEnabled || !owner.EnableLocomotion)owner=mover;
        if(owner!=mover)return true;
        Camera cam=mover.BoundsCamera ? mover.BoundsCamera : Camera.main;
        return schedule.Pause(Time.unscaledTime,Engaged(actions,cam,WindowPointer()),walking);
    }
}
