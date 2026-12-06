using System.Collections;
using System.Linq;
using System.Reflection;
using Kirurobo;
using UniVRM10;
using UnityEngine;

public static class WalkProbe
{
    public static IEnumerator Run(Vrm10Instance vrm)
    {
        float until=Time.unscaledTime+8;
        AvatarLocomotionController mover=null;
        do {
            if(PetActions.Current!=null) mover=Object.FindObjectsByType<AvatarLocomotionController>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)
                .FirstOrDefault(v=>v.isActiveAndEnabled && v.EnableLocomotion && v.Animator==PetActions.Current.Actor);
            if(!mover)yield return null;
        } while(!mover && Time.unscaledTime<until);
        if(!mover){Debug.LogError("[YYB walk test] missing active locomotion controller");yield break;}
        var actor=mover.Animator;
        var cam=Camera.main;
        var head=cam.WorldToScreenPoint(actor.GetBoneTransform(HumanBodyBones.Head).position);
        bool near=WalkPolicy.NearAvatar(actor,cam,head);
        var away=new Vector2(-10000,-10000);
        bool far=WalkPolicy.NearAvatar(actor,cam,away);
        bool farBusy=WalkPolicy.Engaged(PetActions.Current,cam,away);
        var state=new WalkSchedule(0);
        bool quiet=state.Pause(119,false,false);
        bool ready=!state.Pause(181,false,false);
        state.Pause(182,false,true);
        bool interrupt=state.Pause(183,true,true);
        bool waits=state.Pause(500,true,false) && state.Pause(501,false,false) && state.Pause(619,false,false);
        bool resumed=!state.Pause(682,false,false);
        state.Pause(683,false,true);
        bool cooldown=state.Pause(685,false,false) && state.Pause(924,false,false);
        bool again=!state.Pause(1106,false,false);
        Debug.Log("[YYB walk test] original delay="+mover.Randomizer+" distance="+mover.MinWalkCycle+".."+mover.MaxWalkCycle+
            " quiet="+quiet+" ready="+ready+" interrupt="+interrupt+" waits="+waits+" resumed="+resumed+" cooldown="+cooldown+" again="+again+" near="+near+" far="+far+" farBusy="+farBusy);

        // Exercise a genuine in-flight native walk and its patched Update in the same frame.
        // Holding a gift must clear movement flags before the native window step can run.
        var actions=PetActions.Current;string previous=actions.Held;
        var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var type=typeof(AvatarLocomotionController);
        var moving=type.GetField("_walking",flags);
        var position=UniWindowController.current.windowPosition;
        try {
            actions.PickItem("lightstick");
            bool heldBlocks=WalkPolicy.Engaged(actions,cam,away);
            type.GetMethod("ForceStartWalk",flags).Invoke(mover,null);
            bool started=(bool)moving.GetValue(mover);
            type.GetMethod("Update",flags).Invoke(mover,null);
            bool stopped=!(bool)moving.GetValue(mover) && !actor.GetBool(mover.WalkLeftParam) && !actor.GetBool(mover.WalkRightParam);
            Debug.Log("[YYB walk test] native started="+started+" stopped="+stopped+" windowStill="+(Vector2.Distance(position,UniWindowController.current.windowPosition)<.5f)+" heldBlocks="+heldBlocks);
        } finally {actions.PickItem(previous);}
    }
}
