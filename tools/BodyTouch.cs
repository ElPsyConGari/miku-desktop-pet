using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Kirurobo;
using UniVRM10;
using UnityEngine;

public enum PetPart { None,Crown,Face,LeftHand,RightHand,LeftTail,RightTail,Tie,Stroke,Curious,Shy,Cheer,Leek,Guitar,Lightstick,Gift,Nose,Chin,Torso,LeftLeg,RightLeg,Chest,Skirt,GuitarStrings }

public sealed class BodyTouch
{
    static readonly ConditionalWeakTable<Animator,BodyTouch> avatars=new ConditionalWeakTable<Animator,BodyTouch>();
    static readonly ConditionalWeakTable<Vrm10Instance,BodyTouch> models=new ConditionalWeakTable<Vrm10Instance,BodyTouch>();
    readonly TapGesture gesture=new TapGesture();
    readonly Transform eye,hips,chest,leftEye,rightEye;
    readonly Animator animator;
    internal readonly PetLimbControl Limbs;
    internal readonly ChestCover Cover;
    readonly PetDragSurface surface;
    Vector2 pressDesktop,strokePoint;
    float pressTime,tolerance;
    bool pressedStroke,dragSent;
    internal bool PointerCaptured {get{return pressed!=PetPart.None;}}
    internal bool DragInProgress {get{return dragSent;}}
    public bool Closeup {get{return animator.GetBool("isBigScreen");}}
    readonly Transform[] leftPalm,rightPalm,leftTail,rightTail,tie;
    readonly Vrm10Instance vrm;
    readonly AudioSource voice;
    readonly Dictionary<ExpressionKey,float> desired=new Dictionary<ExpressionKey,float>();
    readonly Dictionary<ExpressionKey,float> saved=new Dictionary<ExpressionKey,float>();
    readonly Dictionary<ExpressionKey,float> written=new Dictionary<ExpressionKey,float>();
    PetPart pressed,current;
    Camera camera;
    float started=-100,lastTap=-100,side;
    bool insideWindow=true;
    bool menuGesture;
    float strokeStart=-1,strokeOrigin,strokePeak,nextStroke;
    int strokeDirection;
    public PetPart LastAccepted {get;private set;}
    public PetPart Current {get{return Time.unscaledTime-started<Duration ? current : PetPart.None;}}
    public float Age {get{return Time.unscaledTime-started;}}
    public float Duration {get{return current==PetPart.Chest ? ChestCover.Duration :
        current==PetPart.Lightstick ? 6.5f : current==PetPart.Leek || current==PetPart.Guitar ? 4.5f :
        current==PetPart.Stroke || current==PetPart.Curious || current==PetPart.Shy || current==PetPart.Cheer ? 2.15f :
        current==PetPart.LeftHand || current==PetPart.RightHand ? 1.4f : 1.13f;}}
    public float Pitch {get;private set;}
    public float Yaw {get;private set;}
    public float Roll {get;private set;}

    public BodyTouch(Animator animator,Vrm10Instance vrm,AudioSource voice)
    {
        this.vrm=vrm;this.voice=voice;this.animator=animator;
        eye=vrm.Runtime.LookAt.LookAtOriginTransform;
        hips=vrm.Humanoid.GetBoneTransform(HumanBodyBones.Hips);
        chest=vrm.Humanoid.GetBoneTransform(HumanBodyBones.Chest);
        Limbs=new PetLimbControl(animator,vrm);
        Cover=new ChestCover(animator);
        surface=new PetDragSurface(vrm);
        leftEye=vrm.Humanoid.GetBoneTransform(HumanBodyBones.LeftEye);
        rightEye=vrm.Humanoid.GetBoneTransform(HumanBodyBones.RightEye);
        var tree=new Dictionary<string,Transform>(StringComparer.Ordinal);
        foreach(var t in vrm.GetComponentsInChildren<Transform>(true)) if(!tree.ContainsKey(t.name))tree.Add(t.name,t);
        leftPalm=Palm(true);rightPalm=Palm(false);leftTail=Tail(tree,"左");rightTail=Tail(tree,"右");
        tie=Named(tree,new[]{"ﾈｸﾀｲ1","ﾈｸﾀｲ2","ﾈｸﾀｲ3","ﾈｸﾀｲ4"});
        avatars.Add(animator,this);models.Add(vrm,this);
    }
    Transform[] Palm(bool left)
    {
        var h=vrm.Humanoid;
        return new[]{h.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand),
            h.GetBoneTransform(left?HumanBodyBones.LeftMiddleProximal:HumanBodyBones.RightMiddleProximal),
            h.GetBoneTransform(left?HumanBodyBones.LeftMiddleDistal:HumanBodyBones.RightMiddleDistal)};
    }
    static Transform[] Named(Dictionary<string,Transform> tree,string[] names)
    {
        var bones=new List<Transform>();
        foreach(string name in names){Transform bone;if(tree.TryGetValue(name,out bone))bones.Add(bone);}
        return bones.ToArray();
    }
    static Transform[] Tail(Dictionary<string,Transform> tree,string side)
    {
        var names=new List<string>{side+"hair1_0_0"};
        for(int i=0;i<20;i++)names.Add(side+"hair1_"+i+"_1");
        return Named(tree,names.ToArray());
    }

    public static bool OwnsLimbInput(Animator actor)
    {
        BodyTouch input;
        return actor && avatars.TryGetValue(actor,out input);
    }
    public static bool AllowsWindowDrag(Vector2 screen,Camera cam)
    {
        var actions=PetActions.Current;BodyTouch input;
        return actions!=null && actions.Actor && avatars.TryGetValue(actions.Actor,out input) && cam &&
            !input.Closeup && string.IsNullOrEmpty(actions.Held) && !MenuActions.IsAnyMenuOpen() &&
            !TutorialMenu.IsActive && !actions.PropHit(cam,screen) && Draggable(input.Pick(cam,screen));
    }
    static bool Draggable(PetPart part)
    {
        return part==PetPart.Torso || part==PetPart.Chest || part==PetPart.Skirt || part==PetPart.Tie ||
            part==PetPart.LeftTail || part==PetPart.RightTail;
    }
    void CancelPointer()
    {
        Limbs.Release();gesture.Cancel();pressed=PetPart.None;pressedStroke=false;dragSent=false;
    }
    static bool Head(PetPart p){return p==PetPart.Crown || p==PetPart.Face || p==PetPart.Nose || p==PetPart.Chin;}
    // Called by the native avatar drag monitor. Every event belongs to the region hit on button-down.
    public static bool BeginNativeDrag(int button,AvatarAnimatorController owner)
    {
        bool down=Input.GetMouseButtonDown(button);
        BodyTouch self;
        if(button!=0 || !owner || !owner.animator || !avatars.TryGetValue(owner.animator,out self) || !self.camera)return down;
        if(self.Closeup)return false;
        bool probeDrag;
        if(LimbProbe.Sample(self,self.camera,out probeDrag))return probeDrag;
        bool up=Input.GetMouseButtonUp(button);
        if(!down && !up && !self.PointerCaptured)return false;
        if(MenuActions.IsAnyMenuOpen() || TutorialMenu.IsActive){self.CancelPointer();return false;}
        if(down) {
            self.insideWindow=!UniWindowController.current || !UniWindowController.current.isClickThrough;
            if(!self.insideWindow){self.CancelPointer();return false;}
        }
        Vector2 local=Input.mousePosition;
        return self.Pointer(self.camera,local,UniWindowController.GetCursorPosition(),Time.unscaledTime,down,Input.GetMouseButton(button),up,false);
    }

    internal bool GiftTarget(Camera cam,Vector2 point,PetPart part){
        return part!=PetPart.None || SegmentDistance(point,cam.WorldToScreenPoint(hips.position),cam.WorldToScreenPoint(eye.position))<Height(cam)*.135f;
    }
    public bool Pointer(Camera cam,Vector2 local,Vector2 desktop,float now,bool down,bool held,bool up,bool menu)
    {
        if(menu){CancelPointer();return false;}
        if(down) {
            CancelPointer();
            pressed=Pick(cam,local);
            var actions=PetActions.Current;
            if(actions!=null && actions.Held!="" && GiftTarget(cam,local,pressed))pressed=PetPart.Gift;
            else if(actions!=null && actions.Held=="" && actions.PropHit(cam,local))pressed=PetPart.GuitarStrings;
            if(pressed==PetPart.None)return false;
            if(current==PetPart.Chest)current=PetPart.None;
            tolerance=Draggable(pressed) ? PetWindowDrag.PhysicalThreshold() : Mathf.Clamp(Height(cam)*.022f,5,14);
            pressTime=now;pressDesktop=desktop;
            gesture.Begin(desktop.x,desktop.y,now,tolerance);
            if(!DeskDance.Active && !NativeSongs.PlayerBusy)Limbs.Press(pressed,cam,local);
        }
        if(pressed==PetPart.None)return false;
        if(!held && !up){CancelPointer();return false;}
        float moved=Vector2.Distance(pressDesktop,desktop);
        if(pressed==PetPart.GuitarStrings && moved>=tolerance){
            PetActions.Current.TakeFromHand();CancelPointer();return false;
        }
        if(Draggable(pressed) && !up) {
            if(!dragSent && moved>=tolerance){dragSent=true;current=PetPart.None;return !Closeup;}
            return false;
        }
        if(held)Limbs.Move(local);
        if(Head(pressed) && held && !DeskDance.Active && !pressedStroke &&
            (now-pressTime>=.42f || (now-pressTime>=.15f && moved>tolerance))) {
            pressedStroke=true;strokePoint=desktop;PlayMenuGesture(PetPart.Stroke,"stroke");nextStroke=now+2.8f;
        } else if(pressedStroke && held && Age>=Duration-.18f && Vector2.Distance(strokePoint,desktop)>tolerance) {
            strokePoint=desktop;started=Time.unscaledTime;nextStroke=now+2.8f;
        }
        var result=dragSent ? TapGesture.Result.None : gesture.Step(desktop.x,desktop.y,now,held,up);
        if(!up)return false;
        var tapped=pressed;
        CancelPointer();
        if(result==TapGesture.Result.Tap && now-lastTap>.25f){
            if(tapped==PetPart.Gift){PetActions.Current.GiveItem();return false;}
            if(tapped==PetPart.GuitarStrings){PetActions.Current.UseProp();return false;}
            if(tapped==PetPart.Torso)return false;
            menuGesture=false;
            current=LastAccepted=tapped;started=lastTap=now;
            if(tapped==PetPart.Chest || tapped==PetPart.Skirt){PetOutfitTouch.Tap(animator,vrm,voice,tapped);return false;}
            side=local.x>=cam.WorldToScreenPoint(eye.position).x?1:-1;
            string group=tapped==PetPart.Crown?"head":tapped==PetPart.Face?"face":tapped==PetPart.Nose?"curious":tapped==PetPart.Chin?"shy":
                tapped==PetPart.Tie?"tie":tapped==PetPart.LeftHand||tapped==PetPart.RightHand?"hand":
                tapped==PetPart.LeftLeg||tapped==PetPart.RightLeg?"curious":"hair";
            PetAudio.Respond(voice,group);
        }
        return false;
    }
    internal void PoseLimbs(Camera cam,bool free)
    {
        if(free && Current==PetPart.Chest && !PointerCaptured && !NativeSongs.PlayerBusy)
            Cover.Apply(Age);
        Limbs.Apply(cam);
    }
    public void PlayMenuGesture(PetPart part,string speech)
    {
        gesture.Cancel();menuGesture=true;current=part;
        side=1;started=Time.unscaledTime;
        PetAudio.Respond(voice,speech);
    }
    public void EndMenuGesture()
    {
        if(menuGesture)current=PetPart.None;
        menuGesture=false;
    }
    float Height(Camera cam)
    {
        return Mathf.Max(12,Vector2.Distance(cam.WorldToScreenPoint(eye.position),cam.WorldToScreenPoint(hips.position))*2.7f);
    }
    static float SegmentDistance(Vector2 p,Vector2 a,Vector2 b)
    {
        Vector2 edge=b-a;
        float t=edge.sqrMagnitude>.01f?Mathf.Clamp01(Vector2.Dot(p-a,edge)/edge.sqrMagnitude):0;
        return Vector2.Distance(p,a+edge*t);
    }
    static void Consider(ref PetPart best,ref float score,PetPart kind,float value)
    {
        if(value<score){best=kind;score=value;}
    }
    static void ChainHit(Camera cam,Vector2 cursor,Transform[] bones,float radius,PetPart kind,ref PetPart best,ref float score)
    {
        for(int i=1;i<bones.Length;i++) {
            if(!bones[i-1] || !bones[i])continue;
            var a=cam.WorldToScreenPoint(bones[i-1].position);var b=cam.WorldToScreenPoint(bones[i].position);
            if(a.z>0 && b.z>0)Consider(ref best,ref score,kind,SegmentDistance(cursor,a,b)/radius);
        }
    }
    struct FaceFrame
    {
        public Vector2 Center,Up,Right;
        public float Width,Unit;
        public Vector2 At(float x,float y){return Center+Right*(Width*x)+Up*(Unit*y);}
    }
    FaceFrame FaceBasis(Camera cam)
    {
        Vector3 mid=(leftEye.position+rightEye.position)*.5f;
        float separation=Vector3.Distance(leftEye.position,rightEye.position);
        // The sockets are behind the facial surface. Project the surface with the rendered head, including its tilt.
        mid+=eye.forward*(separation*.68f);
        var center=(Vector2)cam.WorldToScreenPoint(mid);
        var up=((Vector2)cam.WorldToScreenPoint(mid+eye.up*separation)-center).normalized;
        if(up.sqrMagnitude<.4f)up=Vector2.up;
        float unit=Mathf.Max(4,Vector2.Distance(center,cam.WorldToScreenPoint(mid+cam.transform.right*separation)));
        float width=Mathf.Max(.54f*unit,Vector2.Distance(cam.WorldToScreenPoint(leftEye.position),cam.WorldToScreenPoint(rightEye.position)));
        return new FaceFrame{Center=center,Up=up,Right=new Vector2(up.y,-up.x),Width=width,Unit=unit};
    }
    static bool Oval(float x,float y,float cx,float cy,float rx,float ry)
    {
        x=(x-cx)/rx;y=(y-cy)/ry;return x*x+y*y<=1;
    }
    static PetPart CloseFace(FaceFrame f,Vector2 pointer)
    {
        var delta=pointer-f.Center;
        float x=Vector2.Dot(delta,f.Right)/f.Width,y=Vector2.Dot(delta,f.Up)/f.Unit;
        if(Oval(x,y,0,1.01f,1.51f,1.01f))return PetPart.Crown;
        if(Oval(x,y,0,-.40f,.31f,.32f))return PetPart.Nose;
        if(Oval(x,y,0,-1.04f,.74f,.41f))return PetPart.Chin;
        if(Oval(x,y,0,-.23f,1.36f,.82f))return PetPart.Face;
        return PetPart.None;
    }
    public PetPart Pick(Camera cam,Vector2 cursor)
    {
        PetPart part;
        if(!surface.TryPick(cam,cursor,out part))return PetPart.None;
        if(Head(part)){
            var detail=HoverPick(cam,cursor);
            if(Head(detail))return detail;
        }
        return part;
    }
    internal bool TrySample(Camera cam,PetPart part,out Vector2 point){return surface.TrySample(cam,part,out point);}

    // Hover only drives hints and gaze. The mouse-down route checks the visible skinned surface.
    public PetPart HoverPick(Camera cam,Vector2 cursor)
    {
        var screenEye=cam.WorldToScreenPoint(eye.position);
        if(screenEye.z<=0)return PetPart.None;
        var eyes=(Vector2)screenEye;float h=Height(cam);float score=1.0001f;PetPart found=PetPart.None;
        var up3=cam.WorldToScreenPoint(eye.position+eye.up*.08f)-screenEye;
        Vector2 up=((Vector2)up3).normalized;
        if(up.sqrMagnitude<.4f)up=Vector2.up;
        Vector2 right=new Vector2(up.y,-up.x),d=cursor-eyes;
        float x=Vector2.Dot(d,right),y=Vector2.Dot(d,up);
        float rx=Mathf.Max(7,.090f*h),ry=Mathf.Max(6,.062f*h);
        float crown=(y-.073f*h)/ry,face=(y+.008f*h)/ry;
        Consider(ref found,ref score,PetPart.Crown,Mathf.Sqrt(x*x/(rx*rx)+crown*crown));
        Consider(ref found,ref score,PetPart.Face,Mathf.Sqrt(x*x/(rx*rx)+face*face));
        float handR=Mathf.Max(6,.042f*h),tailR=Mathf.Max(5,.045f*h),tieR=Mathf.Max(4,.028f*h);
        if(Closeup && leftEye && rightEye) {
            var f=FaceBasis(cam);var facePart=CloseFace(f,cursor);
            if(facePart!=PetPart.None)return facePart;
            found=PetPart.None;score=1.0001f;
            handR=f.Unit*.67f;tailR=f.Unit*.76f;tieR=f.Unit*.45f;
        }
        ChainHit(cam,cursor,leftPalm,handR,PetPart.LeftHand,ref found,ref score);
        ChainHit(cam,cursor,rightPalm,handR,PetPart.RightHand,ref found,ref score);
        ChainHit(cam,cursor,leftTail,tailR,PetPart.LeftTail,ref found,ref score);
        ChainHit(cam,cursor,rightTail,tailR,PetPart.RightTail,ref found,ref score);
        ChainHit(cam,cursor,tie,tieR,PetPart.Tie,ref found,ref score);
        if(found==PetPart.Crown || found==PetPart.Face)return found;
        Limbs.Hit(cam,cursor,h,ref found,ref score);
        if(found==PetPart.None && chest) {
            var pelvis=(Vector2)cam.WorldToScreenPoint(hips.position);
            var upper=(Vector2)cam.WorldToScreenPoint(chest.position);
            var axis=upper-pelvis;
            float t=Vector2.Dot(cursor-pelvis,axis)/Mathf.Max(1,axis.sqrMagnitude);
            float across=Mathf.Abs(Vector2.Dot(cursor-pelvis,new Vector2(-axis.y,axis.x).normalized));
            if(t>=.65f && t<=1.28f && across<h*.081f)return PetPart.Chest;
            if(t>=-.08f && t<.65f && across<h*.067f)return PetPart.Torso;
            if(t>=-.90f && t<-.08f && across<h*Mathf.Lerp(.085f,.145f,Mathf.Clamp01(-t)))return PetPart.Skirt;
        }
        return found;
    }

    public void BeginFrame(Camera cam)
    {
        camera=cam;Pitch=Yaw=Roll=0;
        Limbs.Restore();
        Cover.Restore();
        bool propPress=pressed==PetPart.GuitarStrings || pressed==PetPart.Gift;
        if(PointerCaptured && (MenuActions.IsAnyMenuOpen() || TutorialMenu.IsActive || !propPress && (DeskDance.Active || NativeSongs.PlayerBusy)))CancelPointer();
        var expr=vrm.Runtime.Expression;
        foreach(var k in saved.Keys) if(Mathf.Abs(expr.GetWeight(k)-written[k])<.0001f)expr.SetWeight(k,saved[k]);
        saved.Clear();written.Clear();desired.Clear();
        if(!Closeup && !DeskDance.Active && Current==PetPart.None && !MenuActions.IsAnyMenuOpen() && !Input.GetMouseButton(0)) {
            var window=UniWindowController.current;
            if(!window || !window.isClickThrough)StrokePointer(cam,Input.mousePosition,Time.unscaledTime);
            else strokeStart=-1;
        } else if(!Closeup)strokeStart=-1;
        var part=Current;
        if(part==PetPart.None)return;
        float t=Age;
        float blend=Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Min(t/.13f,(Duration-t)/.28f)));
        switch(part) {
            case PetPart.Chest:case PetPart.Skirt:break;
            case PetPart.Stroke:
                Roll=Mathf.Sin(t*3)*8*blend;Pitch=(2+3*Mathf.Sin(t*5))*blend;
                Expression(ExpressionKey.Happy,.84f*blend);Expression(ExpressionKey.Blink,.86f*blend);break;
            case PetPart.Guitar:
                Roll=3*blend;Expression(ExpressionKey.Relaxed,.6f*blend);Expression(ExpressionKey.Happy,.24f*blend);break;
            case PetPart.Curious:
                Roll=11*blend;Yaw=7*Mathf.Sin(t*3)*blend;
                Expression(ExpressionKey.Surprised,.48f*blend);Expression(ExpressionKey.Ou,.55f*blend);break;
            case PetPart.Shy:
                Pitch=-9*blend;Yaw=11*blend;Roll=-4*blend;
                Expression(ExpressionKey.Relaxed,.66f*blend);Expression(ExpressionKey.Blink,.52f*blend);
                Expression(ExpressionKey.Ih,.30f*blend);break;
            case PetPart.Cheer:case PetPart.Leek:case PetPart.Lightstick:
                Pitch=4*Mathf.Sin(t*6)*blend;Roll=4*Mathf.Sin(t*4)*blend;
                Expression(ExpressionKey.Happy,.78f*blend);Expression(ExpressionKey.Aa,(.25f+.16f*Mathf.Sin(t*9))*blend);break;
            case PetPart.Crown:
                Pitch=-(5+5*Mathf.Sin(t*7))*blend;
                Expression(ExpressionKey.Happy,.76f*blend);
                Expression(ExpressionKey.Blink,.76f*blend*Mathf.Clamp01((.84f-t)/.26f));break;
            case PetPart.Face:
                Roll=side*8*blend;
                Expression(side>0 ? ExpressionKey.BlinkLeft : ExpressionKey.BlinkRight,.94f*blend);
                Expression(ExpressionKey.Relaxed,.25f*blend);break;
            case PetPart.Nose:
                Pitch=(-6+3*Mathf.Cos(t*8))*blend;Expression(ExpressionKey.Surprised,.69f*blend);
                Expression(ExpressionKey.Ou,.68f*blend);break;
            case PetPart.Chin:
                Pitch=10*blend;Roll=side*5*blend;Expression(ExpressionKey.Relaxed,.8f*blend);
                Expression(ExpressionKey.Happy,.38f*blend);break;
            case PetPart.LeftTail:case PetPart.RightTail:
                Yaw=side*22*blend;Roll=-side*6*blend;Pitch=-3*blend;
                Expression(ExpressionKey.Surprised,.45f*blend);break;
            case PetPart.Tie:
                Pitch=-17*blend;Expression(ExpressionKey.Relaxed,.58f*blend);break;
            default:Expression(ExpressionKey.Happy,.63f*blend);break;
        }
    }
    public void StrokePointer(Camera cam,Vector2 point,float now)
    {
        if(now<nextStroke){strokeStart=-1;return;}
        float height=Height(cam);var eyes=cam.WorldToScreenPoint(eye.position);
        var up=((Vector2)(cam.WorldToScreenPoint(eye.position+eye.up*.08f)-eyes)).normalized;
        if(up.sqrMagnitude<.4f)up=Vector2.up;
        var right=new Vector2(up.y,-up.x);
        var d=point-(Vector2)eyes;
        float x=Vector2.Dot(d,right)/Mathf.Max(7,height*.09f),y=(Vector2.Dot(d,up)-.073f*height)/Mathf.Max(6,height*.062f);
        if(eyes.z<=0 || x*x+y*y>1){strokeStart=-1;return;}
        float span=height*.043f;
        StrokeMovement(point.x,span,now);
    }
    void StrokeMovement(float x,float span,float now)
    {
        if(strokeStart<0 || now-strokeStart>1.7f){strokeStart=now;strokeOrigin=strokePeak=x;strokeDirection=0;return;}
        if(strokeDirection==0) {
            if(Mathf.Abs(x-strokeOrigin)>=span){strokeDirection=x>strokeOrigin ? 1 : -1;strokePeak=x;}
        } else if((x-strokePeak)*strokeDirection>0)strokePeak=x;
        else if((strokePeak-x)*strokeDirection>=span && now-strokeStart>.16f) {
            PlayMenuGesture(PetPart.Stroke,"stroke");nextStroke=now+3.1f;strokeStart=-1;
        }
    }
    public void EndClosePointer()
    {
        CancelPointer();strokeStart=-1;
    }
    // BigScreen explicitly disables native window dragging. Consume gestures locally and keep menus and transparent pixels free.
    public void ClosePointer(Camera cam,Vector2 point,Vector2 desktop,float now,bool down,bool held,bool up,bool blocked)
    {
        if(blocked){EndClosePointer();return;}
        if(down || held || up)Pointer(cam,point,desktop,now,down,held,up,false);
        if(!held && !up && PointerCaptured)CancelPointer();
    }
    void Expression(ExpressionKey key,float weight)
    {
        float baseWeight=vrm.Runtime.Expression.GetWeight(key);
        desired[key]=weight;saved[key]=baseWeight;
        float next=Mathf.Max(baseWeight,weight);
        written[key]=next;vrm.Runtime.Expression.SetWeight(key,next);
    }
    // Compose at the native facial animation write too; it can run after mouse tracking in LateUpdate.
    public static void BlendNativeFace(Vrm10RuntimeExpression expr,ExpressionKey key,float value,Vrm10Instance model)
    {
        BodyTouch self;float weight;
        if(model && models.TryGetValue(model,out self) && self.desired.TryGetValue(key,out weight)) {
            self.saved[key]=value;value=Mathf.Max(value,weight);self.written[key]=value;
        }
        expr.SetWeight(key,RomeoPerformance.NativeWeight(model,key,value));
    }
}
