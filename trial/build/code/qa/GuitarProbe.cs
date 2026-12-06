using System;
using System.Collections;
using System.Linq;
using System.Runtime.InteropServices;
using UniVRM10;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

static class GuitarProbe
{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll",EntryPoint="PostMessageW")] static extern bool PostMessage(IntPtr window,uint message,IntPtr key,IntPtr flags);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint key,uint how);
    static IEnumerator Press(IntPtr window,char key){
        int flags=1|((int)MapVirtualKey(key,0)<<16);
        PostMessage(window,0x100,(IntPtr)key,(IntPtr)flags);
        yield return new WaitForSecondsRealtime(.11f);
        PostMessage(window,0x101,(IntPtr)key,(IntPtr)(flags|unchecked((int)0xc0000000)));
        yield return null;
    }
    static int LiveNotes(GameObject guitar){
        return guitar.GetComponentsInChildren<AudioSource>().Count(s=>s.isPlaying && s.clip && s.clip.name.StartsWith("YYB/guitar-note-"));
    }
    static void GuidePicture(RectTransform guide,Camera cam,Transform head){
        var canvas=guide.GetComponentInParent<Canvas>();if(!canvas)return;
        var ui=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera?canvas.worldCamera:cam;
        var corners=new Vector3[4];guide.GetWorldCorners(corners);
        Vector2 lo=RectTransformUtility.WorldToScreenPoint(ui,corners[0]),hi=RectTransformUtility.WorldToScreenPoint(ui,corners[2]);
        Vector2 eye=cam.WorldToScreenPoint(head.position);
        float padding=Mathf.Max(20,(hi.x-lo.x)*.13f);
        var a=new Vector2(Mathf.Max(0,Mathf.Min(lo.x,eye.x)-padding),Mathf.Max(0,lo.y-padding*.5f));
        var b=new Vector2(Mathf.Min(Screen.width,Mathf.Max(hi.x,eye.x)+padding),Mathf.Min(Screen.height,Mathf.Max(hi.y,eye.y)+padding*1.6f));
        MenuProbe.FramePicture("guitar-keyboard",new Rect(a,b-a));
    }
    public static IEnumerator Run(Vrm10Instance avatar,BodyTouch touch){
        var pet=PetActions.Current;
        float end=Time.realtimeSinceStartup+45;
        while((!pet.Actor.GetCurrentAnimatorStateInfo(0).IsName("Idle") || !PetAudio.Recorded("guitar-c")) && Time.realtimeSinceStartup<end)yield return null;
        var volume=SaveLoadHandler.Instance.data.petVolume;
        IntPtr window;using(var process=System.Diagnostics.Process.GetCurrentProcess())window=process.MainWindowHandle;
        if(window!=IntPtr.Zero)SetForegroundWindow(window);
        yield return new WaitForSecondsRealtime(.25f);
        try{
            SaveLoadHandler.Instance.data.petVolume=0;
            pet.PickItem("guitar");pet.GiveItem();yield return new WaitForSecondsRealtime(.42f);
            var guitar=GameObject.Find("YYB gift guitar");
            if(!guitar){Debug.LogError("[YYB guitar] missing equipped prop");yield break;}
            var neck=pet.Actor.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            var pick=pet.Actor.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            var start=guitar.transform.InverseTransformPoint(pick.position);
            Vector3 first=Vector3.zero;float travel=0,pickTravel=0;int correct=0,maxVoices=0;bool highlighted=false;
            const string notes="cdefgab";
            for(int i=0;i<7;i++){
                yield return Press(window,"ASDFGHJ"[i]);yield return new WaitForEndOfFrame();
                string key="YYB/guitar-note-"+notes[i]+"4";
                if(guitar.GetComponentsInChildren<AudioSource>().Any(s=>s.clip && s.clip.name==key && s.isPlaying && s.volume<.001f))correct++;
                maxVoices=Math.Max(maxVoices,LiveNotes(guitar));
                var where=guitar.transform.InverseTransformPoint(neck.position);
                if(i==0)first=where;else travel=Mathf.Max(travel,Vector3.Distance(first,where));
                pickTravel=Mathf.Max(pickTravel,Vector3.Distance(start,guitar.transform.InverseTransformPoint(pick.position)));
                if(i==4){
                    var strip=GameObject.Find("YYB guitar keys");
                    if(strip){
                        var cap=strip.transform.Find("G").GetComponent<RawImage>();
                        highlighted=cap.color.g>cap.color.r+.22f;
                        GuidePicture((RectTransform)strip.transform,Camera.main,avatar.Humanoid.GetBoneTransform(HumanBodyBones.Head));
                    }
                }
            }
            var bar=GameObject.Find("YYB guitar keys");
            bool guide=bar && string.Concat(bar.GetComponentsInChildren<Text>().Select(t=>t.text.Substring(0,1)).ToArray())=="ASDFGHJ";
            Debug.Log("[YYB guitar] keys="+correct+"/7 overlap="+maxVoices+" fretTravel="+travel+" pickTravel="+pickTravel+" guide="+guide+" highlight="+highlighted+" focused="+pet.GiftCursor.Focused);
            pet.Strum();
            bool chord=guitar.GetComponents<AudioSource>().Any(s=>s.isPlaying && s.clip && s.clip.name=="YYB/guitar-f");
            foreach(var s in guitar.GetComponentsInChildren<AudioSource>())s.Stop();
            var field=new GameObject("guitar typing check",typeof(RectTransform),typeof(InputField));
            EventSystem.current.SetSelectedGameObject(field);yield return Press(window,'A');
            bool typing=LiveNotes(guitar)==0;
            EventSystem.current.SetSelectedGameObject(null);UnityEngine.Object.Destroy(field);
            var focus=typeof(PetGiftCursor).GetMethod("OnApplicationFocus",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            focus.Invoke(pet.GiftCursor,new object[]{false});
            yield return Press(window,'A');bool background=LiveNotes(guitar)==0;
            focus.Invoke(pet.GiftCursor,new object[]{true});
            yield return Press(window,'A');bool replay=LiveNotes(guitar)>0;
            pet.TakeFromHand();yield return Press(window,'S');
            bool taken=!guitar.activeSelf && !GameObject.Find("YYB guitar keys") && LiveNotes(guitar)==0;
            pet.GiveItem();yield return Press(window,'D');
            bool regiven=LiveNotes(guitar)>0;
            pet.StartPad();pet.Pad.Select(1,false);
            foreach(var s in guitar.GetComponentsInChildren<AudioSource>())s.Stop();
            yield return Press(window,'F');bool exclusive=pet.Pad.Open && LiveNotes(guitar)==0;
            pet.LeaveGame();pet.StartPiano();yield return Press(window,'A');
            exclusive &= pet.Piano.Open && LiveNotes(guitar)==0;
            Debug.Log("[YYB guitar] mouseChord="+chord+" textBlocked="+typing+" focusLossBlocked="+background+" repeat="+replay+" removed="+taken+" regiven="+regiven+" gamesBlocked="+exclusive+
                " pass="+(correct==7 && maxVoices>=2 && travel>.018f && pickTravel>.008f && guide && highlighted && chord && typing && background && replay && taken && regiven && exclusive));
            pet.LeaveGame();pet.PutAway();yield return new WaitForSecondsRealtime(.6f);
            yield return LegClothProbe.Run(avatar,touch);
            yield return DanceClothProbe.Run(avatar,touch);
        }finally{pet.LeaveGame();pet.PutAway();SaveLoadHandler.Instance.data.petVolume=volume;}
        Debug.Log("[YYB guitar] finished");
    }
}
