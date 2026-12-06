using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public static class ChatVoiceProbe
{
    [DllImport("user32.dll",EntryPoint="PostMessageW")]
    static extern bool PostMessage(IntPtr target,uint message,IntPtr key,IntPtr metadata);
    static readonly MethodInfo press=typeof(StandaloneInputModule).GetMethod("ProcessMousePress",BindingFlags.NonPublic|BindingFlags.Instance);
    static readonly FieldInfo lastVoice=typeof(PetAudio).GetField("lastSpokenKey",BindingFlags.NonPublic|BindingFlags.Static);
    static void Picture(RectTransform control,string name)
    {
        var c=control.GetComponentInParent<Canvas>().rootCanvas;
        var cam=c.renderMode==RenderMode.ScreenSpaceOverlay ? null : c.worldCamera ? c.worldCamera : Camera.main;
        var points=new Vector3[4];control.GetWorldCorners(points);
        var lo=RectTransformUtility.WorldToScreenPoint(cam,points[0]);var hi=RectTransformUtility.WorldToScreenPoint(cam,points[2]);
        var rect=Rect.MinMaxRect(Mathf.Max(0,Mathf.Floor(lo.x)-3),Mathf.Max(0,Mathf.Floor(lo.y)-3),Mathf.Min(Screen.width,Mathf.Ceil(hi.x)+3),Mathf.Min(Screen.height,Mathf.Ceil(hi.y)+3));
        MenuProbe.FramePicture(name,rect);
    }
    internal static bool Click(RectTransform control,float fraction)
    {
        var system=EventSystem.current;
        var graphic=control.GetComponent<Graphic>();
        var canvas=graphic && graphic.canvas ? graphic.canvas.rootCanvas : control.GetComponentInParent<Canvas>().rootCanvas;
        var cam=canvas.renderMode==RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera ? canvas.worldCamera : Camera.main;
        var r=control.rect;
        var pos=RectTransformUtility.WorldToScreenPoint(cam,control.TransformPoint(new Vector3(r.xMin+fraction*r.width,r.center.y,0)));
        var e=new PointerEventData(system){pointerId=-1,button=PointerEventData.InputButton.Left,position=pos};
        var hits=new List<RaycastResult>();system.RaycastAll(e,hits);
        var first=hits.FirstOrDefault();e.pointerCurrentRaycast=first;
        var handler=first.gameObject ? ExecuteEvents.GetEventHandler<IPointerDownHandler>(first.gameObject) : null;
        Debug.Log("[YYB chat click] target="+control.name+" top="+(first.gameObject ? first.gameObject.name : "none")+" x="+fraction+" hit="+(handler==control.gameObject));
        if(handler!=control.gameObject){
            foreach(var surface in control.GetComponentsInParent<Canvas>()){
                var ray=surface.GetComponent<GraphicRaycaster>();
                Debug.Log("[YYB chat canvas] "+surface.name+" "+surface.renderMode+" depth="+surface.sortingOrder+" active="+surface.enabled+" ray="+(ray && ray.enabled)+" camera="+(ray && ray.eventCamera ? ray.eventCamera.name : "-"));
            }
            Debug.Log("[YYB chat graphic] "+(graphic ? graphic.depth+" canvas="+graphic.canvas+" culled="+graphic.canvasRenderer.cull+" point="+pos+" hits="+hits.Count : "no graphic"));
            return false;
        }
        var module=system.currentInputModule as StandaloneInputModule;
        foreach(var state in new[]{PointerEventData.FramePressState.Pressed,PointerEventData.FramePressState.Released})
            press.Invoke(module,new object[]{new PointerInputModule.MouseButtonEventData{buttonData=e,buttonState=state}});
        return true;
    }
    public static IEnumerator WriteAndSend(InputField field,string message,bool enter)
    {
        var r=(RectTransform)field.transform;bool hits=true;
        foreach(float x in new[]{.07f,.5f,.91f}){
            EventSystem.current.SetSelectedGameObject(null);
            hits&=Click(r,x);yield return null;yield return null;
            hits&=field.isFocused && EventSystem.current.currentSelectedGameObject==field.gameObject;
        }
        var button=r.parent.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name=="Send");
        Debug.Log("[YYB chat test] click focuses="+hits+" send present="+(button!=null));
        if(!hits || !button)yield break;
        Debug.Log("[YYB chat test] blank disabled="+!button.interactable+" glyphs="+field.textComponent.font.HasCharacter('你')+"/"+button.GetComponentInChildren<Text>().font.HasCharacter('发'));
        IntPtr hwnd;using(var proc=System.Diagnostics.Process.GetCurrentProcess())hwnd=proc.MainWindowHandle;
        foreach(char ch in message)PostMessage(hwnd,0x0102,(IntPtr)ch,(IntPtr)1);
        float until=Time.realtimeSinceStartup+3;
        while(field.text!=message && Time.realtimeSinceStartup<until)yield return null;
        string visible=field.textComponent.text;
        bool typed=field.text==message && !string.IsNullOrEmpty(visible) && message.Contains(visible);
        Debug.Log("[YYB chat test] Windows Chinese characters="+typed+" input="+field.text.Length+"/"+message.Length+" visible="+visible.Length+" IME="+Input.imeCompositionMode+" send enabled="+button.interactable);
        if(!typed)yield break;
        yield return new WaitForEndOfFrame();
        if(!enter)Picture((RectTransform)r.parent,"pet-chat-input");
        if(enter){
            PostMessage(hwnd,0x0100,(IntPtr)13,(IntPtr)0x1C0001);
            PostMessage(hwnd,0x0101,(IntPtr)13,(IntPtr)unchecked((int)0xC01C0001));
        }else Click((RectTransform)button.transform,.5f);
    }
    public static IEnumerator Run(BodyTouch touch,AudioSource voice)
    {
        yield return new WaitForSecondsRealtime(3);
        PetAudio.Respond(voice,"night");
        yield return new WaitForEndOfFrame();
        var caption=GameObject.Find("YYB speech text");
        bool translated=caption && caption.GetComponent<Text>().text.Contains("晚安") && !caption.GetComponent<Text>().raycastTarget;
        Debug.Log("[YYB speech test] Japanese night clip has Chinese caption="+(translated && voice.isPlaying));
        if(!translated)yield break;
        float vol=voice.volume;voice.volume=0;
        try{
            yield return new WaitForSecondsRealtime(4.6f);
            bool heardNew=false,captioned=true;
            var pet=PetActions.Current;
            for(int i=0;i<6 && !heardNew;i++){
                pet.PickItem("guitar");pet.GiveItem();
                yield return new WaitForSecondsRealtime(.26f);
                yield return new WaitForEndOfFrame();
                string key=(string)lastVoice.GetValue(null);
                heardNew=key=="v99" || key=="v101" || key=="v116";
                captioned&=caption && caption.GetComponent<Text>().text==PetAudio.Caption(key) && voice.isPlaying && pet.Active=="guitar" && GameObject.Find("YYB gift guitar");
                if(heardNew){
                    var panel=(RectTransform)caption.transform.parent;
                    var corners=new Vector3[4];panel.GetWorldCorners(corners);
                    var canvas=panel.GetComponentInParent<Canvas>().rootCanvas;
                    var uiCam=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
                    Vector2 lo=RectTransformUtility.WorldToScreenPoint(uiCam,corners[0]),hi=RectTransformUtility.WorldToScreenPoint(uiCam,corners[2]);
                    var cam=Camera.main;var actor=PetActions.Current.Actor;
                    var face=cam.WorldToScreenPoint(actor.GetBoneTransform(HumanBodyBones.Head).position);
                    var hips=cam.WorldToScreenPoint(actor.GetBoneTransform(HumanBodyBones.Hips).position);
                    float span=Mathf.Abs(face.y-hips.y);
                    float xMin=Mathf.Max(0,Mathf.Min(lo.x,face.x-span*.7f)-16),yMin=Mathf.Max(0,Mathf.Min(lo.y,hips.y)-16);
                    float xMax=Mathf.Min(Screen.width,Mathf.Max(hi.x,face.x+span*.7f)+16),yMax=Mathf.Min(Screen.height,Mathf.Max(hi.y,face.y+span*.54f)+16);
                    MenuProbe.FramePicture("pet-japanese-caption",Rect.MinMaxRect(xMin,yMin,xMax,yMax));
                    var area=Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y);
                    bool eyesClear=new[]{HumanBodyBones.LeftEye,HumanBodyBones.RightEye}.All(b=>!area.Contains(cam.WorldToScreenPoint(actor.GetBoneTransform(b).position)));
                    captioned&=canvas.renderMode!=RenderMode.WorldSpace && hi.x-lo.x>60 && hi.y-lo.y>=34 && new DanceViewport().VisibleRect().Contains((hi+lo)*.5f) && eyesClear;
                    Debug.Log("[YYB speech layout] mode="+canvas.renderMode+" head="+face+" panel="+lo+".."+hi+" visible glyph="+caption.GetComponent<Text>().font.HasCharacter('是'));
                }
                yield return new WaitForSecondsRealtime(.14f);
            }
            pet.Choose("stop");
            Debug.Log("[YYB speech test] new Japanese guitar line plays with matching caption="+(heardNew && captioned));
            var expected=new HashSet<string>{"v26","v28","v29","v30","v31","v53","v54"};
            var heard=new HashSet<string>();bool priority=true,geometry=true;
            for(int i=0;i<7;i++){
                PetAudio.Respond(voice,"wink");
                var cam=Camera.main;Vector2 pos;
                bool located=touch.TrySample(cam,PetPart.Chest,out pos) && touch.Pick(cam,pos)==PetPart.Chest;
                geometry&=located;
                if(located){
                    float now=Time.unscaledTime;
                    touch.Pointer(cam,pos,pos,now-.10f,true,true,false,false);
                    touch.Pointer(cam,pos,pos,now,false,false,true,false);
                }
                var clip=(string)lastVoice.GetValue(null);heard.Add(clip);
                PetAudio.Respond(voice,"stroke");
                priority&=clip==(string)lastVoice.GetValue(null) && voice.isPlaying;
                yield return new WaitForSecondsRealtime(2.5f);
            }
            Debug.Log("[YYB chest voice] seven="+heard.SetEquals(expected)+" geometry="+geometry+" priority="+priority);
            PetAudio.Respond(voice,"night");bool goodnight=PetAudio.Caption((string)lastVoice.GetValue(null)).Contains("晚安") && voice.isPlaying;
            PetAudio.Respond(voice,"thanks");string thanks=(string)lastVoice.GetValue(null);
            Debug.Log("[YYB interaction audio] night="+goodnight+" thanks="+(thanks=="v35" || thanks=="v51" || thanks=="v94"));
        }finally{voice.volume=vol;}
        yield return ActionProbe.Chat();
        Debug.Log("[YYB chat voice suite] finished");
    }
}
