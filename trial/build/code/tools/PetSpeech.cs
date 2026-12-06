using System;
using System.Collections;
using System.Collections.Generic;
using LLMUnity;
using UnityEngine;
using UnityEngine.UI;

public sealed class PetSpeech : MonoBehaviour
{
    public const string Marker="【JP】";
    static PetSpeech current;
    static object replyBubble;
    static string pendingReply;
    readonly DanceViewport viewport=new DanceViewport();
    AudioSource chatSpeaker;
    Canvas screenCanvas;
    RectTransform plate,tail;
    Text label;
    Transform head,leftEye,rightEye,hips;
    Animator actor;
    static readonly int talking=Animator.StringToHash("isTalking");
    float until;
    int conversation;
    bool reading;
    bool chatCaption;
    bool sideChosen,bubbleRight;
    static readonly bool test=Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-chat-voice-test")>=0;

    public static void Prepare(MonoBehaviour host){
        if(current || !host)return;
        current=host.gameObject.AddComponent<PetSpeech>();
        current.Initialize();
    }
    void Initialize(){
        var speaker=new GameObject("YYB chat speaker");speaker.transform.SetParent(transform,false);
        chatSpeaker=speaker.AddComponent<AudioSource>();chatSpeaker.playOnAwake=false;chatSpeaker.spatialBlend=0;
        plate=Rect("YYB speech bubble",transform);plate.pivot=new Vector2(.5f,0);
        var ink=new Color32(27,38,52,245);
        tail=Rect("YYB speech tail",plate);tail.anchorMin=tail.anchorMax=new Vector2(.5f,0);
        tail.sizeDelta=new Vector2(13,13);tail.localRotation=Quaternion.Euler(0,0,45);
        var tip=tail.gameObject.AddComponent<RawImage>();tip.color=ink;tip.raycastTarget=false;
        var bg=plate.gameObject.AddComponent<RawImage>();bg.texture=PetActionMenu.Plate(160,60,13);bg.color=ink;bg.raycastTarget=false;
        var content=Rect("YYB speech text",plate);content.anchorMin=Vector2.zero;content.anchorMax=Vector2.one;
        content.offsetMin=new Vector2(13,7);content.offsetMax=new Vector2(-13,-7);
        label=content.gameObject.AddComponent<Text>();label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize=19;label.color=new Color32(248,250,249,255);label.alignment=TextAnchor.MiddleCenter;
        label.supportRichText=false;label.raycastTarget=false;plate.gameObject.SetActive(false);
    }
    static RectTransform Rect(string id,Transform parent){
        var node=new GameObject(id,typeof(RectTransform));node.transform.SetParent(parent,false);return (RectTransform)node.transform;
    }
    bool FindScreenCanvas(){
        foreach(var menu in UnityEngine.Object.FindObjectsByType<MenuActions>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)){
            if(!menu.enabled || !menu.radialMenuObject)continue;
            var ancestor=menu.radialMenuObject.GetComponentInParent<Canvas>();
            if(!ancestor || ancestor.rootCanvas.renderMode==RenderMode.WorldSpace)continue;
            screenCanvas=ancestor.rootCanvas;plate.SetParent(screenCanvas.transform,false);
            plate.anchorMin=plate.anchorMax=new Vector2(.5f,.5f);
            var layer=plate.GetComponent<Canvas>();
            if(!layer)layer=plate.gameObject.AddComponent<Canvas>();
            layer.overrideSorting=true;layer.sortingOrder=screenCanvas.sortingOrder+50;
            return true;
        }
        return false;
    }
    void OnDestroy(){if(plate)Destroy(plate.gameObject);}
    public static bool ChatTalking {get{return current && current.reading;}}
    public static void Recorded(string key,float seconds){
        if(!current)return;
        if(current.chatCaption){current.conversation++;current.chatCaption=false;}
        current.Show(PetAudio.Caption(key),seconds);
    }
    void Show(string text,float duration){
        if(!label || string.IsNullOrWhiteSpace(text))return;
        label.text=text.Trim();until=Time.unscaledTime+Mathf.Max(1.0f,duration+.35f);
        plate.gameObject.SetActive(true);Place(true);
    }
    void LateUpdate(){
        if(!plate || !plate.gameObject.activeSelf)return;
        if(Time.unscaledTime>=until){plate.gameObject.SetActive(false);return;}
        Place(false);
    }
    float lastWidth=-1;
    void Place(bool resize){
        var pet=PetActions.Current;var cam=Camera.main;
        if(pet==null || !pet.Actor || !cam)return;
        if(actor!=pet.Actor){
            actor=pet.Actor;head=actor.GetBoneTransform(HumanBodyBones.Head);
            leftEye=actor.GetBoneTransform(HumanBodyBones.LeftEye);rightEye=actor.GetBoneTransform(HumanBodyBones.RightEye);
            hips=actor.GetBoneTransform(HumanBodyBones.Hips);sideChosen=false;
        }
        if(!head || (!screenCanvas && !FindScreenCanvas()))return;
        var vis=viewport.VisibleRect();if(vis.width<50 || vis.height<32)return;
        if(resize || Mathf.Abs(lastWidth-vis.width)>1){
            lastWidth=vis.width;
            float width=Mathf.Min(Mathf.Clamp(label.preferredWidth+32,90,310),vis.width-14);
            plate.sizeDelta=new Vector2(width,52);
            plate.sizeDelta=new Vector2(width,Mathf.Min(vis.height-16,Mathf.Max(40,label.preferredHeight+18)));
        }
        Vector2 pos=cam.WorldToScreenPoint(head.position);
        float eyeGap=0;
        if(leftEye && rightEye){
            Vector2 left=cam.WorldToScreenPoint(leftEye.position),right=cam.WorldToScreenPoint(rightEye.position);
            pos=(left+right)*.5f;eyeGap=Vector2.Distance(left,right);
        }
        var size=plate.sizeDelta;
        float torso=hips?Vector2.Distance(pos,cam.WorldToScreenPoint(hips.position)):eyeGap*5;
        float clear=Mathf.Max(19,Mathf.Max(eyeGap*1.75f,torso*.26f))+8;
        float leftRoom=pos.x-vis.xMin,rightRoom=vis.xMax-pos.x,need=clear+size.x+8;
        if(!sideChosen || ((bubbleRight?rightRoom:leftRoom)<need && (bubbleRight?leftRoom:rightRoom)>=(bubbleRight?rightRoom:leftRoom)+24)){
            bubbleRight=rightRoom>leftRoom;sideChosen=true;
        }
        float x=Mathf.Clamp(pos.x+(bubbleRight?1:-1)*(size.x/2+clear),vis.xMin+size.x/2+6,vis.xMax-size.x/2-6);
        float y=pos.y+Mathf.Clamp(torso*.075f,9,46);
        if(Mathf.Abs(x-pos.x)<size.x/2+clear-4)y=pos.y+clear+8;
        y=Mathf.Clamp(y,vis.yMin+12,vis.yMax-size.y-8);
        var shell=(RectTransform)screenCanvas.transform;
        var uiCam=screenCanvas.renderMode==RenderMode.ScreenSpaceOverlay?null:screenCanvas.worldCamera?screenCanvas.worldCamera:cam;
        Vector2 a,b;var origin=new Vector2(x,y);
        if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(shell,origin,uiCam,out a) ||
           !RectTransformUtility.ScreenPointToLocalPointInRectangle(shell,origin+new Vector2(100,100),uiCam,out b))return;
        plate.localPosition=new Vector3(a.x,a.y,0);
        plate.localScale=new Vector3((b.x-a.x)/100,(b.y-a.y)/100,1);
        tail.anchoredPosition=new Vector2(Mathf.Clamp(pos.x-x,-size.x/2+17,size.x/2-17),0);
    }
    public static string Chinese(string raw){
        if(string.IsNullOrEmpty(raw))return "";
        int at=raw.IndexOf(Marker,StringComparison.Ordinal);
        if(at>=0)raw=raw.Substring(0,at);
        else{
            for(int i=Marker.Length-1;i>0;i--)if(raw.EndsWith(Marker.Substring(0,i),StringComparison.Ordinal)){
                raw=raw.Substring(0,raw.Length-i);break;
            }
        }
        return raw.Trim();
    }
    public static void Expect(object bubble){replyBubble=bubble;pendingReply="";}
    public static string Stream(object bubble,string raw){
        if(bubble!=null && ReferenceEquals(bubble,replyBubble))pendingReply=raw??"";
        return Chinese(raw);
    }
    public static void Finish(object bubble,LLMCharacter character){
        if(bubble==null || !ReferenceEquals(bubble,replyBubble))return;
        string raw=pendingReply??"";replyBubble=null;pendingReply=null;if(!current)return;
        string zh=Chinese(raw);if(zh.Length==0)return;
        int at=raw.IndexOf(Marker,StringComparison.Ordinal);
        string jp=at>=0?raw.Substring(at+Marker.Length).Trim():"";
        current.StartCoroutine(current.Read(zh,jp,current.conversation));
    }
    public static void NewTurn(){
        replyBubble=null;pendingReply=null;
        if(!current)return;
        current.conversation++;
        if(current.chatCaption){current.chatCaption=false;current.plate.gameObject.SetActive(false);}
        if(current.reading){
            if(current.actor)current.actor.SetBool(talking,false);
            current.chatSpeaker.Stop();current.reading=false;current.plate.gameObject.SetActive(false);
        }
    }
    IEnumerator Read(string zh,string jp,int ticket){
        AudioClip clip=PetAudio.ChatRecording(zh,jp);
        try{
            while(PetAudio.PriorityVoice && ticket==conversation)yield return null;
            if(ticket!=conversation)yield break;
            if(!clip){
                chatCaption=true;
                if(test)Debug.Log("[YYB speech] free reply uses captions");
                foreach(string page in Pages(zh)){
                    if(ticket!=conversation)yield break;
                    float seconds=Mathf.Clamp(page.Length*.16f+1f,2.5f,9f);
                    Show(page,seconds);
                    yield return new WaitForSecondsRealtime(seconds);
                }
                yield break;
            }
            if(test)Debug.Log("[YYB speech] original Miku recording "+clip.name);
            if(ticket!=conversation)yield break;
            PetAudio.YieldToChat();
            var settings=SaveLoadHandler.Instance;
            chatSpeaker.volume=settings && settings.data!=null?Mathf.Clamp01(settings.data.petVolume):1;
            chatSpeaker.clip=clip;chatSpeaker.loop=false;chatSpeaker.pitch=1;reading=true;chatSpeaker.Play();
            if(actor)actor.SetBool(talking,true);
            var pages=Pages(zh);int shown=-1,letters=0;
            for(int i=0;i<pages.Count && ticket==conversation;i++){
                letters+=pages[i].Length;
                float end=clip.length*letters/Math.Max(1,zh.Length);
                if(shown!=i){Show(pages[i],Mathf.Max(.15f,end-chatSpeaker.time));shown=i;}
                while(ticket==conversation && chatSpeaker.isPlaying && chatSpeaker.time<end)yield return null;
                if(!chatSpeaker.isPlaying)break;
            }
            while(ticket==conversation && chatSpeaker.isPlaying)yield return null;
        }finally{
            if(ticket==conversation){reading=false;chatCaption=false;if(actor)actor.SetBool(talking,false);}
            if(ticket==conversation && chatSpeaker && chatSpeaker.clip==clip)chatSpeaker.clip=null;
        }
    }
    static List<string> Pages(string text){
        var result=new List<string>();int start=0;
        while(start<text.Length){
            int end=Math.Min(text.Length,start+54);
            if(end<text.Length){
                int split=text.LastIndexOfAny(new[]{'。','！','？','，','、',' '},end-1,end-start);
                if(split>=start+14)end=split+1;
                if(char.IsHighSurrogate(text[end-1]))end--;
            }
            result.Add(text.Substring(start,end-start));start=end;
        }
        return result;
    }
}
