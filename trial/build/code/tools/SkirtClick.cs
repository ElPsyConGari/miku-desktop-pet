using UniVRM10;
using UnityEngine;

public sealed class SkirtClick : MonoBehaviour
{
    const string RegionName="Intimate Down";
    const float Duration=1.35f;
    static readonly int OutfitParameter=Animator.StringToHash("IntimeRegion");
    Animator actor;
    float releaseAt;
    bool ownsParameter;

    public static bool AllowsNativeHover(bool nativeAllowed,Animator actor,string region)
    {
        if(!nativeAllowed || region!=RegionName || !actor)return nativeAllowed;
        if(BodyTouch.OwnsLimbInput(actor))return false;
        // Native Update can run before the model's first LateUpdate registers its input.
        var vrm=actor.GetComponent<Vrm10Instance>();
        return !vrm || !vrm.Vrm || vrm.Vrm.Meta==null || !TrialMedia.MatchesAvatar(vrm.Vrm.Meta.Name);
    }

    public static void Tap(Animator actor,AudioSource voice)
    {
        if(!actor || !actor.isActiveAndEnabled || AllowsNativeHover(true,actor,RegionName))return;
        var actions=PetActions.Current;
        if(DeskDance.Active || actor.GetBool("isCustomDancing") || actor.GetBool("isDancing") ||
            actor.GetBool("isDragging") || (actions!=null && actions.Actor==actor && actions.Active=="lie"))return;
        var pulse=actor.GetComponent<SkirtClick>();
        if(!pulse)pulse=actor.gameObject.AddComponent<SkirtClick>();
        if(pulse.ownsParameter)return;
        pulse.actor=actor;
        pulse.releaseAt=Time.unscaledTime+Duration;
        pulse.ownsParameter=true;
        pulse.enabled=true;
        // Both the original body and face layers transition on this parameter.
        actor.SetBool(OutfitParameter,true);
        PetAudio.Respond(voice,"boundary");
    }

    void Update()
    {
        if(Time.unscaledTime>=releaseAt || !actor || !actor.isActiveAndEnabled || DeskDance.Active ||
            actor.GetBool("isDragging"))enabled=false;
    }

    void OnDisable()
    {
        if(ownsParameter && actor)actor.SetBool(OutfitParameter,false);
        ownsParameter=false;
    }
}
