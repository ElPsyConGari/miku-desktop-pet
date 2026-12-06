using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The radial menu can replay the same gestures, idle poses and five built-in rhythms as the desktop pet.
sealed class PetActions
{
    public static PetActions Current {get;private set;}
    public readonly Animator Actor;
    readonly AvatarAnimatorController controller;
    readonly BodyTouch touch;
    readonly PetGift gifts;
    internal readonly PetWotagei Sticks;
    static readonly KeyCode[] wotaKeys={KeyCode.Alpha1,KeyCode.Alpha2,KeyCode.Alpha3,KeyCode.Alpha4};
    readonly PetRest rest;
    public readonly PetDancePad Pad;
    public readonly PetPiano Piano;
    public readonly PetGiftCursor GiftCursor;
    string active="",queued="";
    float ends,oldIndex,lastIndex;
    int lastIdle=-1;
    bool waiting,oldFlag;
    static readonly string[] Steps={"step1","step2","step3","step4","step5"};
    bool taken;
    readonly bool remember=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--yyb-gaze-test")<0;
    static string EquipmentPath {get{return System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath,"../../profile/held-item.txt"));}}
    public string Equipped {get{return gifts.Equipped;}}
    public string Active {get{return Piano.Open ? "piano" : Pad.Open ? "dance-pad" : active.Length>0 ? active : Equipped;}}
    public bool CanPlayRound {get{return !Pad.Open && !Piano.Open && !NativeSongs.PlayerBusy && !DeskDance.Active && !Actor.GetBool("isDragging");}}
    public string Held {get;private set;}
    internal bool Interacting {get{return queued.Length>0 || waiting || Sticks.Technique>=0 || gifts.PlayingGuitar || active.Length>0 || Piano.Open || Pad.Open || !string.IsNullOrEmpty(Held) || touch.PointerCaptured || touch.Current!=PetPart.None;}}
    public static string ItemName(string id){return id=="leek" ? "大葱" : id=="guitar" ? "电吉他" : "应援棒";}
    static bool Item(string id){return id=="leek" || id=="guitar" || id=="lightstick";}
    void SaveItem(){
        if(!remember)return;
        try{System.IO.File.WriteAllText(EquipmentPath,Equipped);}
        catch(System.IO.IOException e){Debug.LogWarning("[YYB item] "+e.Message);}
    }
    public void PickItem(string id){
        if(!string.IsNullOrEmpty(id) && id==Equipped){TakeFromHand();return;}
        if(taken)gifts.EndReach();
        taken=false;Held=id;GiftCursor.Carry(id);
    }
    public void PutAway(){PickItem("");gifts.Hide();touch.EndMenuGesture();SaveItem();}
    public void TakeFromHand(){
        string id=Equipped;if(!Item(id))return;
        gifts.Hide();touch.EndMenuGesture();PickItem(id);taken=true;SaveItem();
    }
    public bool PropHit(Camera cam,Vector2 point){return gifts.Hit(cam,point);}
    public void UseProp(){gifts.Use();}
    public bool Reaching {get{return taken;}}
    public void GiveItem()
    {
        if(string.IsNullOrEmpty(Held))return;
        string id=Held;PickItem("");Choose(id);
    }
    internal Camera GiftCamera(){
        if(touch.Closeup)foreach(var mode in AvatarBigScreenHandler.ActiveHandlers)
            if(mode && mode.avatarAnimator==Actor && mode.MainCamera)return mode.MainCamera;
        return Camera.main;
    }
    internal bool DeliverAt(Vector2 point){
        var cam=GiftCamera();
        if(Held=="" || !cam || MenuActions.IsAnyMenuOpen() || TutorialMenu.IsActive || !touch.GiftTarget(cam,point,touch.Pick(cam,point)))return false;
        GiveItem();return true;
    }
    public void PoseGift(Camera cam,bool performing=false,Vector3 stageOffset=default(Vector3),bool backGuitar=false){
        var response=touch.Current;
        bool propGesture=response==PetPart.Leek || response==PetPart.Guitar || response==PetPart.Lightstick;
        bool occupy=!performing && !Piano.Open && active=="" && !Actor.GetBool("isDragging") && !Actor.GetBool("isDancing") &&
            touch.Limbs.Captured==PetPart.None && (response==PetPart.None || propGesture);
        if(taken && occupy)gifts.Reach(cam,GiftCursor.Position);
        gifts.Pose(cam,Time.unscaledTime,occupy,backGuitar);
        bool available=Held=="" && (Equipped=="" || Equipped=="lightstick");
        var state=Actor.GetCurrentAnimatorStateInfo(0);
        bool grounded=!touch.Closeup && !rest.Active && !Actor.GetBool("isWindowSit") && !Actor.GetBool("isSitting") &&
            !Actor.GetBool("IsSleeping") && !state.IsName("Sitting") && !state.IsName("Sleeping");
        if(available && Pad.Open && (Pad.State==PadState.Playing || Pad.State==PadState.Paused)){
            Sticks.Pose(cam,(Pad.Clock-Pad.Chart.Start)/Pad.Chart.Beat+4,false,1,true,grounded,true,stageOffset);
        }else if(available && Piano.Open && (Piano.Waving || !Piano.Paused && Sticks.Technique>=0)){
            Sticks.Pose(cam,Piano.WotaBeat,Piano.Done,1,Piano.Mode!=PianoMode.Free,grounded,Piano.Mode==PianoMode.Performance);
        }else if(Equipped=="lightstick"){
            string song;float clock;
            if(performing && Sticks.Technique>=0 && NativeSongs.TryTime(out song,out clock))
                Sticks.Pose(cam,clock*(song=="senbonzakura"?154:song=="mikumiku"?160:song=="mothergoose"?111:122)/60,false,1,false,grounded,false,stageOffset);
            else if(occupy)Sticks.Pose(cam,Time.unscaledTime*2.22f,false,1,!gifts.Accent,grounded);
            else Sticks.Follow(cam);
        }else Sticks.Hide();
        touch.Limbs.Cloth.Dance(cam,!rest.Active && !Actor.GetBool("isDragging") &&
            (DeskDance.Active || Actor.GetBool("isDancing") || Actor.GetBool("isCustomDancing") || Sticks.FootworkPosed));
    }
    public bool CanCallWota {get{return Held=="" && (Equipped=="lightstick" || Equipped=="" && (Piano.Open || Pad.Open));}}
    public Bounds? DanceStickTravel {get{return Equipped=="lightstick" || Pad.Open && CanCallWota?(Bounds?)Sticks.TravelFromHips:null;}}
    public void Wota(int move){
        if(!CanCallWota || Actor.GetBool("isDragging") || touch.PointerCaptured)return;
        if(Pad.Open){if(Pad.State!=PadState.Playing)return;}
        else if(Piano.Open){if(Piano.Paused || Piano.Done)return;}
        else if(!NativeSongs.PlayerBusy){
            var response=touch.Current;
            if(active!="" || Actor.GetBool("isDancing") || response!=PetPart.None && response!=PetPart.Lightstick)return;
        }
        Sticks.Trigger(move);
    }
    internal static bool ShortcutModifier {get{return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftWindows) || Input.GetKey(KeyCode.RightWindows);}}
    void WotaKeyboard(){
        if(!CanCallWota || ShortcutModifier || !GiftCursor.Focused || TutorialMenu.IsActive || (MenuActions.IsAnyMenuOpen() && !Piano.Open && !Pad.Open))return;
        if(Piano.Open && Piano.Paused || Pad.Open && Pad.State!=PadState.Playing)return;
        if(Typing())return;
        for(int i=0;i<wotaKeys.Length;i++)if(Input.GetKeyDown(wotaKeys[i]))Wota(i);
    }
    static bool Typing(){
        var es=EventSystem.current;var obj=es?es.currentSelectedGameObject:null;
        return obj && obj.activeInHierarchy && (obj.GetComponentInParent<InputField>() || obj.GetComponentInParent<TMPro.TMP_InputField>());
    }
    public bool GuitarHit(Camera cam,Vector2 point){return Equipped=="guitar" && gifts.Hit(cam,point);}
    public void Strum(){if(Equipped=="guitar")gifts.Strum();}
    public bool PoseRest(Camera cam){if(!rest.Active)return false;rest.Frame(cam);return true;}

    public PetActions(Animator actor,BodyTouch touch)
    {
        Actor=actor;this.touch=touch;controller=actor.GetComponent<AvatarAnimatorController>();Held="";Sticks=new PetWotagei(actor,touch.Limbs.Contact.Hull,"YYB gift lightstick ");gifts=new PetGift(actor,Sticks);
        rest=new PetRest(actor);
        Pad=new PetDancePad(actor);
        Piano=new PetPiano(actor,actor.GetComponentInChildren<UniVRM10.Vrm10Instance>());
        PetWindowDrag.Attach();
        GiftCursor=actor.gameObject.AddComponent<PetGiftCursor>();GiftCursor.Bind(this);
        Current=this;
        if(remember && System.IO.File.Exists(EquipmentPath)){
            try{string previous=System.IO.File.ReadAllText(EquipmentPath).Trim();if(Item(previous))gifts.Show(previous,false);}
            catch(System.IO.IOException e){Debug.LogWarning("[YYB item] "+e.Message);}
        }
    }
    public void StartPad(){
        if(!CanPlayRound)return;
        Choose("stop");Pad.Enter();
    }
    public void StartPiano(){
        if(!CanPlayRound)return;
        PickItem("");Choose("stop");Piano.Enter();
    }
    public void LeaveGame(){Pad.Close();Piano.Close();Sticks.CancelTechnique();if(Equipped!="lightstick")Sticks.Hide();}
    public void Choose(string id)
    {
        if(Item(id)){
            gifts.Show(id);SaveItem();
            touch.PlayMenuGesture(id=="leek"?PetPart.Leek:id=="guitar"?PetPart.Guitar:PetPart.Lightstick,id);
            if(id=="lightstick")Wota(2);
            return;
        }
        if(id=="lie" && (active=="lie" || queued=="lie"))id="stop";
        Clear(DeskDance.Active);
        queued="";waiting=false;
        if(id=="stop")return;
        queued=id;
        if(id=="lie" && touch.Closeup) {
            foreach(var mode in AvatarBigScreenHandler.ActiveHandlers)
                if(mode && mode.avatarAnimator==Actor){mode.ToggleBigScreenFromUI();break;}
        }
        if(NativeSongs.PlayerBusy) {
            waiting=true;
            NativeSongs.StopForAction();
        }
    }
    void Clear(bool song,bool restoreWindow=true)
    {
        if(Pad.Open || Piano.Open)LeaveGame();
        if(active=="lie")rest.End(restoreWindow);
        if(active.StartsWith("step")) {
            Actor.SetFloat("DanceIndex",oldIndex);
            if(!song)Actor.SetBool("isDancing",controller ? controller.isDancing : oldFlag);
        } else if(active=="idle")Actor.SetFloat("IdleIndex",oldIndex);
        if(active.Length>0)touch.EndMenuGesture();
        active="";
    }
    void Start(string id)
    {
        active=id;
        if(id=="lie"){rest.Begin();return;}
        float duration=6;
        int step=System.Array.IndexOf(Steps,id);
        if(step>=0) {
            oldIndex=Actor.GetFloat(Animator.StringToHash("DanceIndex"));oldFlag=Actor.GetBool("isDancing");lastIndex=step;
        } else if(id=="idle") {
            oldIndex=Actor.GetFloat(Animator.StringToHash("IdleIndex"));
            int total=controller ? Mathf.Max(1,controller.totalIdleAnimations) : 1;
            lastIdle=((lastIdle<0 ? Mathf.RoundToInt(oldIndex) : lastIdle)+1)%total;
            lastIndex=lastIdle;
        } else {
            PetPart part;
            switch(id) {
            case "wave":case "welcome":part=PetPart.RightHand;break;
            case "bye":part=PetPart.LeftHand;break;
            case "wink":part=PetPart.Face;break;
            case "stroke":part=PetPart.Stroke;break;
            case "curious":part=PetPart.Curious;break;
            case "shy":part=PetPart.Shy;break;
            case "cheer":part=PetPart.Cheer;break;
            default:part=PetPart.Crown;break;
            }
            touch.PlayMenuGesture(part,id);
            duration=touch.Duration;
        }
        ends=Time.unscaledTime+duration;
    }
    public void Tick(bool song,bool dragging)
    {
        GiftCursor.Tick(dragging);WotaKeyboard();
        if(Equipped=="guitar"){
            bool available=GiftCursor.Focused && !dragging && !song && !NativeSongs.PlayerBusy && !Pad.Open && !Piano.Open &&
                active=="" && !touch.PointerCaptured && !TutorialMenu.IsActive && !MenuActions.IsAnyMenuOpen() && !Typing() &&
                !Actor.GetBool("isDancing") && !Actor.GetBool("IsSleeping");
            gifts.GuitarKeys(GiftCursor,available);
        }
        if(dragging){queued="";waiting=false;Sticks.CancelTechnique();Clear(song,false);return;}
        if(active=="lie" && touch.Closeup){Clear(song,false);return;}
        if(waiting && NativeSongs.PlayerBusy)return;
        waiting=false;
        if(Pad.Open && !NativeSongs.PlayerBusy){Pad.Tick();return;}
        if(song || NativeSongs.PlayerBusy) {queued="";Clear(song);return;}
        if(Piano.Open){Piano.Tick();return;}
        if(queued=="lie" && touch.Closeup)return;
        if(queued.Length>0){string id=queued;queued="";Start(id);}
        if(active.Length==0 || active=="lie")return;
        if(Time.unscaledTime>=ends){Clear(false);return;}
        if(active.StartsWith("step")) {
            Actor.SetFloat("DanceIndex",lastIndex);Actor.SetBool("isDancing",true);
        } else if(active=="idle") {
            Actor.SetFloat("IdleIndex",lastIndex);
        }
    }
}
