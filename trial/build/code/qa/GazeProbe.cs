using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UniVRM10;

// Only instantiated for an explicit --yyb-gaze-test launch. It never moves the OS pointer.
class GazeProbe
{
    readonly Animator animator;
    readonly Vrm10Instance vrm;
    readonly float start;
    readonly string[] phases = {"center", "high", "left", "far"};
    int lastRecorded = -1, current = -1;
    float phaseTime, nextMotion, peakWave;
    bool restored;
    string lastClip;
    readonly Transform actualHead, actualEye;
    readonly Vector3 headLocalFace;
    readonly Quaternion eyeRest;
    readonly Transform origin;
    static readonly FieldInfo clipWeight = typeof(AnimatorClipInfo).GetField("m_Weight", BindingFlags.NonPublic | BindingFlags.Instance);

    public GazeProbe(Animator animator, Vrm10Instance vrm,BodyTouch touch,AudioSource source)
    {
        this.animator = animator;
        this.vrm = vrm;
        origin = vrm.Runtime.LookAt.LookAtOriginTransform;
        actualHead = vrm.Humanoid.GetBoneTransform(HumanBodyBones.Head);
        actualEye = vrm.Humanoid.GetBoneTransform(HumanBodyBones.RightEye);
        headLocalFace = actualHead.InverseTransformDirection(origin.forward);
        eyeRest = actualEye.localRotation;
        start = Time.realtimeSinceStartup;
        if (Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-trial-player-test")>=0)
            vrm.StartCoroutine(TrialPlayerProbe.Run());
        else if (Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-leg-drag-test")>=0)
            vrm.StartCoroutine(Standing(animator,touch,DragClothChecks(vrm,touch)));
        else if (Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-dance-cloth-test")>=0)
            vrm.StartCoroutine(DanceClothProbe.Run(vrm,touch));
        else if (Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-guitar-test")>=0)
            vrm.StartCoroutine(GuitarProbe.Run(vrm,touch));
        else if (Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-wota-stage-test")>=0)
            vrm.StartCoroutine(Standing(animator,touch,WotaStageProbe.Run()));
        else if (Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-wota-input-test")>=0)
            vrm.StartCoroutine(DancePadProbe.InputOnly());
        else if (Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-piano-test")>=0)
            vrm.StartCoroutine(PianoProbe.Run());
        else if (Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-music-items-test")>=0)
            vrm.StartCoroutine(MusicPropProbe.Run(touch));
        else if (Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-persona-test")>=0)
            vrm.StartCoroutine(PersonaProbe.Open());
        else if (Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-chat-voice-test")>=0)
            vrm.StartCoroutine(ChatVoiceProbe.Run(touch,source));
        else if (Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-dance-pad-test")>=0)
            vrm.StartCoroutine(DancePadProbe.Run(vrm,touch,source));
        else if (Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-outfit-test")>=0)
            vrm.StartCoroutine(OutfitOnly(vrm,touch,source));
        else if (Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-rest-test")>=0)
            vrm.StartCoroutine(RestOnly(vrm));
        else if (Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-menu-test")>=0)
            vrm.StartCoroutine(RunChecks(vrm,touch,source));
        else if (Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-interaction-test")>=0)
            vrm.StartCoroutine(RunInteractions(vrm,touch,source));
    }

    static IEnumerator Standing(Animator actor,BodyTouch touch,IEnumerator probe){
        var dock=actor.GetComponent<AvatarTaskbarController>();bool docked=dock && dock.enabled;
        var edge=actor.GetComponent<AvatarWindowHandler>();bool snapping=edge && edge.enabled;
        bool seated=actor.GetBool("isSitting"),windowSeat=actor.GetBool("isWindowSit");
        var handles=UnityEngine.Object.FindObjectsByType<Kirurobo.UniWindowMoveHandle>(FindObjectsInactive.Include,FindObjectsSortMode.None)
            .Where(handle=>handle.enabled && handle.GetComponent<PetWindowDrag>()).ToArray();
        try{
            LimbProbe.Isolated=touch;foreach(var h in handles)h.enabled=false;
            if(dock)dock.enabled=false;if(edge)edge.enabled=false;
            actor.SetBool("isWindowSit",false);actor.SetBool("isSitting",false);yield return probe;
        }finally{
            LimbProbe.Isolated=null;actor.SetBool("isSitting",seated);actor.SetBool("isWindowSit",windowSeat);
            if(edge)edge.enabled=snapping;if(dock)dock.enabled=docked;foreach(var h in handles)if(h)h.enabled=true;
        }
    }
    static IEnumerator DragClothChecks(Vrm10Instance vrm,BodyTouch touch){
        var selected=Environment.GetCommandLineArgs();
        if(Array.IndexOf(selected,"--yyb-wota-stage-test")>=0)yield return WotaStageProbe.Run();
        if(Array.IndexOf(selected,"--yyb-music-items-test")>=0)yield return MusicPropProbe.Run(touch);
        yield return DragClothProbe.Run(vrm,touch);
        yield return new WaitForSecondsRealtime(1.5f);
        yield return LegClothProbe.Run(vrm,touch);
        yield return DanceClothProbe.Run(vrm,touch);
        Debug.Log("[YYB drag suite] finished");
    }

    static IEnumerator OutfitOnly(Vrm10Instance vrm,BodyTouch touch,AudioSource voice)
    {
        // The native skirt-cover transition starts from Idle, after the intro.
        float deadline=Time.realtimeSinceStartup+45f;
        var actor=PetActions.Current.Actor;
        while(!actor.GetCurrentAnimatorStateInfo(0).IsName("Idle") && Time.realtimeSinceStartup<deadline)
            yield return null;
        float volume=voice.volume;voice.volume=0;
        try {
            yield return OutfitProbe.Run(vrm,touch);
            yield return ChestCoverProbe.Run(vrm,touch);
            yield return LegClothProbe.Run(vrm,touch);
            yield return DancePadProbe.Body(vrm,touch);
            Debug.Log("[YYB outfit suite] finished");
        } finally {voice.volume=volume;}
    }
    static IEnumerator RestOnly(Vrm10Instance vrm)
    {
        yield return new WaitForSecondsRealtime(4);
        yield return RestSizes(vrm);
        Debug.Log("[YYB rest] finished");
    }

    static IEnumerator RestSizes(Vrm10Instance vrm)
    {
        yield return RestProbe.Run(vrm);
        var rig=PetActions.Current.Actor.transform;var original=rig.localScale;
        try {
            rig.localScale=original*1.65f;
            yield return new WaitForSecondsRealtime(.8f);
            yield return RestProbe.Run(vrm);
        } finally {rig.localScale=original;}
    }

    static IEnumerator RunChecks(Vrm10Instance vrm,BodyTouch touch,AudioSource source)
    {
        const string prefix="--yyb-check-track=";
        string option=Environment.GetCommandLineArgs().FirstOrDefault(a=>a.StartsWith(prefix,StringComparison.Ordinal));
        string song=option==null ? null : option.Substring(prefix.Length);
        float volume=source.volume;
        source.volume=0;
        try {yield return MenuProbe.Run(vrm,song);}
        finally {source.volume=volume;}
        if(song!=null){ Application.Quit(); yield break; }
        yield return TouchProbe.Run(vrm,touch,source);
        yield return ActionProbe.Chat();
    }

    static IEnumerator RunInteractions(Vrm10Instance vrm,BodyTouch touch,AudioSource source)
    {
        yield return new WaitForSecondsRealtime(16);
        float volume=source.volume;source.volume=0;
        try {
            yield return WalkProbe.Run(vrm);
            var owner=UnityEngine.Object.FindObjectsByType<MenuActions>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)
                .FirstOrDefault(m=>m.enabled && m.radialMenuObject && m.radialMenuObject.activeInHierarchy);
            if(owner)yield return ActionProbe.IconMenu(owner.radialMenuObject.GetComponent<Xamin.CircleSelector>());
            yield return CursorProbe.Run(touch);
            yield return WindowDragProbe.Run(vrm,touch);
            yield return CloseupProbe.Run(vrm,touch,source);
            yield return TouchProbe.Run(vrm,touch,source);
            yield return LimbProbe.Run(vrm,touch);
            yield return OutfitProbe.Run(vrm,touch);
            yield return ChestCoverProbe.Run(vrm,touch);
            yield return LegClothProbe.Run(vrm,touch);
            yield return RestSizes(vrm);
            Debug.Log("[YYB interactions] finished");
        } finally {source.volume=volume;}
    }

    public void Select(ref Vector2 point, Vector2 eye, float height)
    {
        float t = Time.realtimeSinceStartup - start - 8f;
        current = t < 0 ? -1 : Mathf.FloorToInt(t / 1.7f);
        phaseTime = t - current * 1.7f;
        if (current >= phases.Length)
        {
            if (!restored)
            {
                restored = true;
                Debug.Log("[YYB pose test] live pointer restored");
            }
            return;
        }
        if (current < 0) return;
        Vector2 relative = Vector2.zero;
        if (current == 1) relative = new Vector2(.40f, .47f);
        if (current == 2) relative = new Vector2(-.54f, 0);
        if (current == 3) relative = new Vector2(2f, -2f);
        point = eye + relative * GazeRange.Radius(height);
    }

    public void Observe(Camera cam, float weight, float waveRise, float baseYaw)
    {
        peakWave = Mathf.Max(peakWave, waveRise);
        if (current >= 0 && current < phases.Length && current != lastRecorded && phaseTime > 1.2f)
        {
            lastRecorded = current;
            vrm.StartCoroutine(AfterRender(cam, phases[current], weight, baseYaw));
        }
        float age = Time.realtimeSinceStartup - start;
        if (age > 70 || age < nextMotion) return;
        nextMotion = age + .55f;
        var clips = animator.GetCurrentAnimatorClipInfo(0);
        if (clips.Length == 0) return;
        var top = clipWeight == null ? clips[0] : clips.OrderByDescending(v => (float)clipWeight.GetValue(v)).First();
        string name = top.clip ? top.clip.name : "";
        if (name == lastClip || name.Length == 0) return;
        lastClip = name;
        Debug.Log("[YYB motion] " + name + " idleIndex=" + animator.GetFloat(Animator.StringToHash("IdleIndex")).ToString("F1", CultureInfo.InvariantCulture));
    }

    string lastDance;
    float nextDanceSample;
    public void DanceSample(DeskDance dance, Camera cam)
    {
        if (StageSweep.Sampling || (Time.unscaledTime < nextDanceSample && dance.Track == lastDance)) return;
        nextDanceSample=Time.unscaledTime+1; lastDance=dance.Track;
        if (dance.Position>35 && dance.Position<100) return;
        vrm.StartCoroutine(DanceAfterRender(dance.Track,dance.Mode,dance.Position,cam));
    }

    IEnumerator DanceAfterRender(string track,string mode,float seconds,Camera cam)
    {
        yield return new WaitForEndOfFrame();
        Vector3 local=animator.transform.InverseTransformPoint(vrm.Humanoid.GetBoneTransform(HumanBodyBones.RightHand).position);
        Transform left=vrm.Humanoid.GetBoneTransform(HumanBodyBones.LeftUpperArm),right=vrm.Humanoid.GetBoneTransform(HumanBodyBones.RightUpperArm);
        var shoulder=(right.position-left.position).normalized;
        var face=actualHead.TransformDirection(headLocalFace).normalized;
        float faceYaw=Mathf.Atan2(Vector3.Dot(face,cam.transform.right),Vector3.Dot(face,-cam.transform.forward))*GazeRange.DegreesPerRadian;
        float torsoYaw=Mathf.Atan2(Vector3.Dot(shoulder,-cam.transform.forward),-Vector3.Dot(shoulder,cam.transform.right))*GazeRange.DegreesPerRadian;
        Debug.Log(string.Format(CultureInfo.InvariantCulture,"[YYB heading] {0} t={1:F3} face={2:F2} shoulders={3:F2}",track,seconds,faceYaw,torsoYaw));
        var activeClips=animator.GetCurrentAnimatorClipInfo(0);
        string active=activeClips.Length!=0 && activeClips[0].clip ? activeClips[0].clip.name : "none";
        Debug.Log(string.Format(CultureInfo.InvariantCulture,"[YYB dance sample] {0} mode={1} t={2:F2} hand={3:F3},{4:F3},{5:F3} index={6:F1} clip={7}",track,mode,seconds,local.x,local.y,local.z,animator.GetFloat(Animator.StringToHash("DanceIndex")),active));
    }

    IEnumerator AfterRender(Camera cam, string phase, float weight, float baseYaw)
    {
        yield return new WaitForEndOfFrame();
        var look = vrm.Runtime.LookAt;
        Vector3 face = actualHead.TransformDirection(headLocalFace).normalized;
        float actualPitch = Mathf.Asin(Mathf.Clamp(Vector3.Dot(face, cam.transform.up), -1, 1)) * GazeRange.DegreesPerRadian;
        float actualYaw = Mathf.Atan2(Vector3.Dot(face, cam.transform.right), Vector3.Dot(face, -cam.transform.forward)) * GazeRange.DegreesPerRadian;
        float eyeAngle = 2 * Mathf.Acos(Mathf.Min(1, Mathf.Abs(Quaternion.Dot(eyeRest, actualEye.localRotation)))) * GazeRange.DegreesPerRadian;
        Debug.Log(string.Format(CultureInfo.InvariantCulture,
            "[YYB pose] phase={0} weight={1:F3} facePitch={2:F2} faceYaw={3:F2} eyePitch={4:F2} eyeYaw={5:F2} eyeBoneAngle={6:F2} waveRise={7:F4} headYawDelta={8:F2}",
            phase, weight, actualPitch, actualYaw, look.Pitch, look.Yaw, eyeAngle, peakWave, (actualYaw - baseYaw + 540f) % 360f - 180f));
    }
}
