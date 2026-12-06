using System;
using System.Runtime.CompilerServices;
using UniVRM10;
using UnityEngine;

public static class NearbyGaze
{
    static readonly ConditionalWeakTable<Animator, AvatarGaze> Avatars = new ConditionalWeakTable<Animator, AvatarGaze>();

    // Called by the mouse-tracking component in this portable copy of Mate Engine.
    // The built-in component handles all other avatars.
    public static bool TryUpdate(Animator animator, Camera camera, bool enabled, float headBlend, float eyeBlend)
    {
        if (!animator || !camera || !animator.isHuman) return false;
        AvatarGaze avatar;
        if (!Avatars.TryGetValue(animator, out avatar))
        {
            avatar = Create(animator);
            Avatars.Add(animator, avatar);
        }
        if (avatar.Vrm == null) return false;
        if(!avatar.InCloseup)avatar.Update(camera, enabled, headBlend, eyeBlend);
        return true;
    }

    static AvatarGaze Create(Animator animator)
    {
        var vrm = animator.GetComponentInChildren<Vrm10Instance>();
        if (!vrm || !vrm.Vrm || vrm.Vrm.Meta == null || vrm.Vrm.Meta.Name != "YYB Miku | Desktop Pet")
            return new AvatarGaze();
        return new AvatarGaze(animator, vrm);
    }
}

class AnimatedJoint
{
    public readonly Transform Bone;
    Quaternion baseLocal, lastLocal;
    readonly Quaternion reference;
    bool written;

    public AnimatedJoint(Transform bone) { Bone = bone;reference=bone ? bone.localRotation : Quaternion.identity; }

    public void UseReference(float blend)
    {
        if(Bone) Bone.localRotation=Quaternion.Slerp(Bone.localRotation,reference,blend);
    }

    public void ReadAnimatedPose()
    {
        if (!Bone) return;
        // Unity can skip animation evaluation for a frame while a window is being moved.
        var current=Bone.localRotation;
        if (written && (current.Equals(lastLocal) || Mathf.Abs(Quaternion.Dot(current,lastLocal))>.99999994f))
            Bone.localRotation = baseLocal;
        baseLocal = Bone.localRotation;
        written = false;
    }

    public void SetWorld(Quaternion worldRotation)
    {
        Bone.rotation = worldRotation;
        lastLocal = Bone.localRotation;
        written = true;
    }
}

class AvatarGaze
{
    public readonly Vrm10Instance Vrm;
    readonly Animator animator;
    readonly Transform origin, hips, leftFoot, rightFoot, hand;
    readonly AnimatedJoint head, upperArm, forearm, leftArm, leftForearm;
    readonly Transform leftHand;
    readonly BodyTouch touch;
    public bool InCloseup {get{return touch!=null && touch.Closeup;}}
    readonly GazeProbe probe;
    readonly AudioSource greetingSource;
    readonly DeskDance dance;
    readonly PetActions actions;
    float yaw, pitch, eyeYaw, eyePitch, levelWeight;
    float hoverTime, waveStart = -100, lastWave = -100;
    bool greeted;
    static readonly int Drag = Animator.StringToHash("isDragging");
    static readonly int Dance = Animator.StringToHash("isDancing");
    static readonly int WalkLeft = Animator.StringToHash("WalkLeft"), WalkRight = Animator.StringToHash("WalkRight");

    public AvatarGaze() { }

    public AvatarGaze(Animator animator, Vrm10Instance vrm)
    {
        this.animator = animator;
        Vrm = vrm;
        dance = new DeskDance(animator, vrm);
        greetingSource = animator.gameObject.AddComponent<AudioSource>();
        greetingSource.playOnAwake=false; greetingSource.spatialBlend=0;
        PetAudio.Prepare(vrm);
        touch=new BodyTouch(animator,vrm,greetingSource);
        actions=new PetActions(animator,touch);
        origin = vrm.Runtime.LookAt.LookAtOriginTransform;
        head = new AnimatedJoint(origin.parent);
        hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        upperArm = new AnimatedJoint(animator.GetBoneTransform(HumanBodyBones.RightUpperArm));
        forearm = new AnimatedJoint(animator.GetBoneTransform(HumanBodyBones.RightLowerArm));
        hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        leftArm=new AnimatedJoint(animator.GetBoneTransform(HumanBodyBones.LeftUpperArm));
        leftForearm=new AnimatedJoint(animator.GetBoneTransform(HumanBodyBones.LeftLowerArm));
        leftHand=animator.GetBoneTransform(HumanBodyBones.LeftHand);
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "--yyb-gaze-test") >= 0)
            probe = new GazeProbe(animator, vrm, touch, greetingSource);
        animator.gameObject.AddComponent<CloseupTouchDriver>().Bind(this,animator,touch);
        Debug.Log("[YYB desktop] Nearby gaze and hover greeting ready");
    }

    public void Update(Camera cam, bool enabled, float headBlend, float eyeBlend)
    {
        if (!origin || !hips || !head.Bone) return;
        actions.Sticks.RestoreBody();touch.BeginFrame(cam);
        bool dragging=animator.GetBool(Drag);
        bool dancing=dance.Update(cam,dragging,actions.Pad,actions.DanceStickTravel);
        actions.Tick(DeskDance.Active,dragging);
        if(actions.PoseRest(cam)){actions.PoseGift(cam,true);touch.PoseLimbs(cam,!dragging);return;}
        if (dancing) {
            actions.PoseGift(cam,true,dance.StageOffset,dance.Track=="romeo");
            dance.PoseProps(cam,actions.Sticks.Visible);
            if (probe != null) probe.DanceSample(dance, cam);
            return;
        }
        head.ReadAnimatedPose();
        upperArm.ReadAnimatedPose();
        forearm.ReadAnimatedPose();
        leftArm.ReadAnimatedPose(); leftForearm.ReadAnimatedPose();
        Vector3 eyes = cam.WorldToScreenPoint(origin.position);
        Vector2 pelvis = cam.WorldToScreenPoint(hips.position);
        Vector2 feet = leftFoot && rightFoot
            ? (Vector2)cam.WorldToScreenPoint((leftFoot.position + rightFoot.position) * .5f)
            : pelvis + (pelvis - (Vector2)eyes) * 1.5f;
        float height = Mathf.Max(12, Vector2.Distance(eyes, pelvis) * 2.85f);
        Vector2 cursor = Input.mousePosition;
        if (probe != null) probe.Select(ref cursor, eyes, height);
        GazeTarget target = GazeRange.Evaluate(cursor.x, cursor.y, eyes.x, eyes.y, feet.x, feet.y, height);
        var state = animator.GetCurrentAnimatorStateInfo(0);
        bool quiet = !animator.GetBool(Drag) && !animator.GetBool(Dance) && !animator.GetBool(Animator.StringToHash("isCustomDancing"))
            && !state.IsName("Sleep") && !state.IsName("Sleeping") && !state.IsName("Headpat");
        bool visible = eyes.z > 0;
        bool track = enabled && quiet && visible;
        if (!track) target = new GazeTarget();
        float dt = Mathf.Min(Time.unscaledDeltaTime, .12f);
        float headSpeed = 1 - Mathf.Exp(-dt / .18f);
        float eyeSpeed = 1 - Mathf.Exp(-dt / .065f);
        yaw = Mathf.Lerp(yaw, target.Yaw * headBlend, headSpeed);
        pitch = Mathf.Lerp(pitch, target.Pitch * headBlend, headSpeed);
        eyeYaw = Mathf.Lerp(eyeYaw, target.Yaw * eyeBlend, eyeSpeed);
        eyePitch = Mathf.Lerp(eyePitch, target.Pitch * eyeBlend, eyeSpeed);
        levelWeight = Mathf.Lerp(levelWeight, quiet && visible ? 1 : 0, headSpeed);
        Vector3 up = cam.transform.up;
        Vector3 face = origin.forward;
        float baseYaw = Mathf.Atan2(Vector3.Dot(face, cam.transform.right), Vector3.Dot(face, -cam.transform.forward)) * GazeRange.DegreesPerRadian;
        float basePitch = Mathf.Asin(Mathf.Clamp(Vector3.Dot(face, up), -1, 1)) * GazeRange.DegreesPerRadian;
        // Leave a little authored idle movement around a relaxed, slightly lifted chin.
        float restPitch = 2.5f + Mathf.Clamp(basePitch * .18f, -3.5f, 3.5f);
        float correction = Mathf.Clamp(restPitch - basePitch, -45, 45) * levelWeight + pitch + touch.Pitch + actions.Piano.Nod;
        Vector3 pitchAxis = Vector3.Cross(face, up).normalized;
        Quaternion lift = Quaternion.AngleAxis(correction, pitchAxis);
        Quaternion turn = Quaternion.AngleAxis(-yaw-touch.Yaw, up);
        head.SetWorld(turn * lift * Quaternion.AngleAxis(touch.Roll,face) * head.Bone.rotation);

        var lookAt = Vrm.Runtime.LookAt;
        Vector3 desired = origin.forward + cam.transform.right * Mathf.Tan(eyeYaw * (1f / GazeRange.DegreesPerRadian))
                                        + up * Mathf.Tan(eyePitch * (1f / GazeRange.DegreesPerRadian));
        var eyeAngles = lookAt.CalculateYawPitchFromLookAtPosition(origin.position + desired.normalized);
        lookAt.SetYawPitchManually(eyeAngles.Item1, eyeAngles.Item2);
        bool freeArm = track && !animator.GetBool(WalkLeft) && !animator.GetBool(WalkRight);
        float rise = 0;
        if(touch.Limbs.Captured==PetPart.None)rise=Greet(cam, cursor, eyes, height, target.Weight, freeArm, dt);
        actions.PoseGift(cam);
        touch.PoseLimbs(cam,!dragging && !animator.GetBool(Dance));
        if (probe != null) probe.Observe(cam, target.Weight, rise, baseYaw);
    }

    float Greet(Camera cam, Vector2 cursor, Vector2 eyes, float height, float weight, bool freeArm, float dt)
    {
        var part=touch.Current;
        if(actions.Active=="guitar" || actions.Piano.Open){waveStart=-100;hoverTime=0;return 0;}
        bool gift=part==PetPart.Leek || part==PetPart.Lightstick;
        bool tapped=part==PetPart.LeftHand || part==PetPart.RightHand || gift || part==PetPart.Cheer;
        if(tapped && (animator.GetBool(Drag) || animator.GetBool(Dance))) return 0;
        if(part!=PetPart.None && !tapped){waveStart=-100;hoverTime=0;return 0;}
        var arm=part==PetPart.LeftHand ? leftArm : upperArm;
        var elbow=part==PetPart.LeftHand ? leftForearm : forearm;
        var palm=part==PetPart.LeftHand ? leftHand : hand;
        if (!arm.Bone || !elbow.Bone || !palm) return 0;
        float now = Time.unscaledTime;
        if (weight < .01f) greeted = false;
        if (!freeArm && !tapped)
        {
            hoverTime = 0;
            waveStart = -100;
            return 0;
        }
        bool overFace = Vector2.Distance(cursor, eyes) <= .54f * GazeRange.Radius(height);
        if(overFace && !tapped) {
            var hovered=touch.HoverPick(cam,cursor);
            overFace=hovered!=PetPart.LeftHand && hovered!=PetPart.RightHand &&
                hovered!=PetPart.LeftLeg && hovered!=PetPart.RightLeg && hovered!=PetPart.Chest && hovered!=PetPart.Skirt;
        }
        hoverTime = overFace ? hoverTime + dt : 0;
        if (!tapped && !greeted && hoverTime >= .72f && now - lastWave >= 12)
        {
            greeted = true;
            PetAudio.Greet(greetingSource);
            waveStart = lastWave = now;
        }
        if(tapped){lastWave=now;greeted=true;waveStart=-100;}
        float elapsed=tapped ? touch.Age : now-waveStart;
        float duration=tapped ? touch.Duration : 1.65f;
        if (elapsed < 0 || elapsed >= duration) return 0;
        float blend = Mathf.SmoothStep(0, 1, Mathf.Min(elapsed / .34f, (duration - elapsed) / .32f));
        Vector3 up = cam.transform.up;
        Vector3 lateral = Vector3.Dot(arm.Bone.position - hips.position, cam.transform.right) < 0
                          ? -cam.transform.right : cam.transform.right;
        Vector3 near = -cam.transform.forward;
        float sway = Mathf.Sin((elapsed - .28f) * 11.5f);
        Vector3 before = palm.position;
        if(gift || part==PetPart.Cheer) {
            AimSegment(arm,elbow.Bone,.75f*lateral+.13f*up+.58f*near,blend);
            float swing=part==PetPart.Lightstick ? .63f : part==PetPart.Leek ? .48f : .12f;
            AimSegment(elbow,palm,(-.38f+swing*sway)*lateral+.95f*up+.25f*near,blend);
            if(part==PetPart.Cheer) {
                AimSegment(leftArm,leftForearm.Bone,-.75f*lateral+.24f*up+.52f*near,blend);
                AimSegment(leftForearm,leftHand,(.39f+.14f*sway)*lateral+.95f*up+.20f*near,blend);
            }
            return Vector3.Dot(palm.position-before,up);
        }
        AimSegment(arm, elbow.Bone, .87f * lateral + .14f * up + .38f * near, blend);
        AimSegment(elbow, palm, (-.38f + .27f * sway) * lateral + .96f * up + .16f * near, blend);
        return Vector3.Dot(palm.position - before, up);
    }

    static void AimSegment(AnimatedJoint joint, Transform child, Vector3 direction, float blend)
    {
        Vector3 current = child.position - joint.Bone.position;
        if (current.sqrMagnitude < .0000001f) return;
        Quaternion goal = Quaternion.FromToRotation(current, direction) * joint.Bone.rotation;
        joint.SetWorld(Quaternion.Slerp(joint.Bone.rotation, goal, blend));
    }
}
