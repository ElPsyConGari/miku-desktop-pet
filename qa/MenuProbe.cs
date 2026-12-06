using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CustomDancePlayer;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UniVRM10;
using Kirurobo;
using System.Globalization;
using System.Text;

// Exercises the actual scene button and generated song-row listeners, with music output muted.
public static class MenuProbe
{
    static readonly string[] Keys={"mikumiku","mothergoose","senbonzakura","spider","coinlocker","romeo"};
    public static void FramePicture(string name,Rect capture)
    {
        int width=(int)capture.width,height=(int)capture.height;
        if(width<10 || height<10)return;
        var image=new Texture2D(width,height,TextureFormat.RGB24,false);
        image.ReadPixels(capture,0,0,false);image.Apply();
        string path=Path.GetFullPath(Path.Combine(Application.dataPath,"../../qa/"+name+".png"));
        File.WriteAllBytes(path,ImageConversion.EncodeToPNG(image));UnityEngine.Object.Destroy(image);
    }

    static void AppendPoint(StringBuilder s, Vector3 point)
    {
        s.Append(string.Format(CultureInfo.InvariantCulture,",{0:F4},{1:F4},{2:F4}",point.x,point.y,point.z));
    }

    // Record native menu input and its cross-instance bus during an uninterrupted test.
    static IEnumerator ObservePlayer(AvatarDanceHandler owner)
    {
        var guard=typeof(AvatarDanceHandler).GetField("guardActive",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        var leader=typeof(AvatarDanceHandler).GetField("isLeader",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        string path=Path.Combine(Application.persistentDataPath,"Sync",owner.syncFileName);
        string last="",lastBus="";
        while(owner){
            string status=owner.GetCurrentStableId()+" "+(owner.audioSource.clip?owner.audioSource.clip.name:"empty")+" playing="+owner.audioSource.isPlaying+" guard="+guard.GetValue(owner)+" leader="+leader.GetValue(owner);
            if(last!=status){Debug.Log("[YYB player transition] "+status+" t="+owner.audioSource.time);last=status;}
            string bus=null;
            try{if(File.Exists(path))bus=File.ReadAllText(path);}catch(IOException){}
            if(bus!=null && bus!=lastBus){lastBus=bus;Debug.Log("[YYB menu command] "+bus);}
            yield return new WaitForSecondsRealtime(.12f);
        }
    }

    static readonly HumanBodyBones[] StageBones={HumanBodyBones.Hips,HumanBodyBones.LeftToes,HumanBodyBones.RightToes,
        HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot,HumanBodyBones.Head,HumanBodyBones.RightHand};

    static void Measure(StringBuilder trace,string song,AudioSource audio,Vrm10Instance vrm,Camera cam)
    {
        var window=UniWindowController.current;
        trace.Append(string.Format(CultureInfo.InvariantCulture,"{0},{1:F4},{2},{3}",song,audio.time,Screen.width,Screen.height));
        AppendPoint(trace,window.windowPosition);AppendPoint(trace,window.windowSize);
        AppendPoint(trace,cam.WorldToScreenPoint(Vector3.zero));AppendPoint(trace,cam.transform.position);
        AppendPoint(trace,cam.transform.forward);AppendPoint(trace,vrm.transform.position);
        foreach(var bone in StageBones)AppendPoint(trace,cam.WorldToScreenPoint(vrm.Humanoid.GetBoneTransform(bone).position));
        trace.AppendLine();
    }

    public static IEnumerator Run(Vrm10Instance vrm,string onlySong=null)
    {
        var trace=new StringBuilder("song,t,W,H");
        foreach(string col in new[]{"window","size","fixed","cam","forward","root","hip","lt","rt","lf","rf","head","hand"})
            foreach(string dim in new[]{"X","Y","Z"})trace.Append(","+col+dim);
        trace.AppendLine();
        var cam=Camera.main;
        bool continuous=onlySong=="romeo" && Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-full-play")>=0;
        yield return new WaitForSecondsRealtime(18);
        var owner=UnityEngine.Object.FindObjectsByType<AvatarDanceHandler>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault(v=>v.contentObject);
        var menuInput=UnityEngine.Object.FindObjectsByType<MenuActions>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)
            .FirstOrDefault(v=>v.enabled && v.radialMenuObject && v.radialMenuObject.activeInHierarchy);
        var circle=menuInput ? menuInput.radialMenuObject.GetComponent<Xamin.CircleSelector>() : null;
        if(!owner || !circle){Debug.LogError("[YYB native test] missing scene panel or circle");yield break;}
        circle.Open();
        yield return new WaitForSecondsRealtime(.6f);
        var radial=circle.GetButtonWithId("dances");
        Debug.Log("[YYB action test] separate segment="+(circle.GetButtonWithId("yyb-actions")!=null));
        Debug.Log("[YYB radial inventory] "+string.Join(",",circle.transform.Find("Buttons").GetComponentsInChildren<Xamin.Button>().Select(v=>v.id+"="+(v.image?v.image.name:"label")).ToArray()));
        Debug.Log("[YYB view test] orthographic="+cam.orthographic+" fov="+cam.fieldOfView+" orthoHeight="+cam.orthographicSize);
        if(!radial){Debug.LogError("[YYB native test] dance segment missing");circle.Close();yield break;}
        var panel=owner.contentObject.gameObject;
        Debug.Log("[YYB native test] radial="+radial.name+" wasOpen="+panel.activeInHierarchy);
        bool opened=!panel.activeInHierarchy;
        if(opened) radial.ExecuteAction();
        circle.Close();
        yield return new WaitForSecondsRealtime(.6f);
        Debug.Log("[YYB native test] menuOpen="+panel.activeInHierarchy+" fallback="+owner.useFallbackFont);
        var rows=new List<Button>();
        for(int i=0;i<owner.contentObject.childCount;i++){
            var item=owner.contentObject.GetChild(i);
            if(!item.gameObject.activeInHierarchy) continue;
            var button=item.GetComponentInChildren<Button>(true);
            if(!button) continue;
            rows.Add(button);
            var label=item.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(v=>v.name=="Title" && v.gameObject.activeInHierarchy);
            var fb=item.GetComponentsInChildren<Text>(true).FirstOrDefault(v=>v.name=="TitleFallback" && v.gameObject.activeInHierarchy);
            Debug.Log("[YYB native row] "+(rows.Count-1)+" "+(fb ? fb.text : label ? label.text : "(missing)")+" font="+(fb && fb.font ? fb.font.name : label && label.font ? label.font.name : "-"));
        }
        if(onlySong=="romeo" && rows.Count==Keys.Length) {
            var scroll=rows[rows.Count-1].GetComponentInParent<ScrollRect>();
            if(scroll && scroll.vertical){Canvas.ForceUpdateCanvases();scroll.verticalNormalizedPosition=0;}
        }
        yield return new WaitForEndOfFrame();
        FramePicture(onlySong==null ? "native-song-menu" : onlySong+"-menu",new Rect(0,0,Screen.width,Screen.height));
        if(rows.Count<Keys.Length || (onlySong!=null && Array.IndexOf(Keys,onlySong)<0)) {
            Debug.LogWarning("[YYB native test] missing personal song rows, count="+rows.Count);
            if(opened)radial.ExecuteAction();
            yield break;
        }
        yield return new WaitForSecondsRealtime(.25f);
        float savedVolume=owner.audioSource.volume;
        owner.audioSource.volume=0;
        var sweep=new StageSweep(vrm);
        var covered=new HashSet<int>();
        if(continuous){
            foreach(var button in rows.Concat(new[]{owner.prevButton,owner.nextButton,owner.stopButton,owner.playButton}).Where(b=>b)){
                string name=rows.Contains(button) ? "row-"+rows.IndexOf(button) : button.name;
                button.onClick.AddListener(()=>Debug.Log("[YYB menu input] "+name+" "+StackTraceUtility.ExtractStackTrace()));
            }
            vrm.StartCoroutine(ObservePlayer(owner));
        }
        try {
            var selection=onlySong==null ? Enumerable.Range(0,Keys.Length).Concat(new[]{0}).ToArray() : new[]{Array.IndexOf(Keys,onlySong)};
            foreach(int row in selection) {
                rows[row].onClick.Invoke();
                float started=Time.realtimeSinceStartup;
                while((!owner.audioSource.isPlaying || owner.GetCurrentStableId()!="yyb:"+Keys[row]) && Time.realtimeSinceStartup-started<9)yield return null;
                yield return new WaitForSecondsRealtime(.45f);
                Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,"[YYB native play] row={0} sid={1} playing={2} t={3:F2} len={4:F2}",row,owner.GetCurrentStableId(),owner.audioSource.isPlaying,owner.audioSource.time,owner.GetPlaybackLength()));
                if(row==0) {
                    if(opened && panel.activeInHierarchy)radial.ExecuteAction();
                    yield return new WaitForSecondsRealtime(.9f);
                    owner.audioSource.time=7.75f;
                    yield return new WaitForSecondsRealtime(.35f);
                    yield return new WaitForEndOfFrame();
                    Measure(trace,Keys[row],owner.audioSource,vrm,cam);
                    FramePicture("mikumiku-facing",new Rect(0,0,Screen.width,Screen.height));
                    yield return new WaitForSecondsRealtime(1.35f);
                    owner.audioSource.time=19;
                    yield return new WaitForSecondsRealtime(2);
                    if(covered.Add(row))yield return sweep.Run(owner,Keys[row]);
                    if(opened && !panel.activeInHierarchy)radial.ExecuteAction();
                } else {
                    if(opened && panel.activeInHierarchy)radial.ExecuteAction();
                    var samples = Keys[row]=="coinlocker" ? new[]{7f,53.3f,97f,113f,128f,148f,168f,193.5f,215.1f,220f}
                                         : Keys[row]=="romeo" ? new[]{3f,27f,69.5f,125f,173f,217f,257f,276f}
                                         : row==3 ? new[]{12f,25f,101f,125f,174f,228f,267f}
                                         : row==2 ? new[]{12f,30f,56f,100f,123f,197f,owner.GetPlaybackLength()-8f}
                                                  : new[]{12f,30f,123f,197f,owner.GetPlaybackLength()-8f};
                    foreach(float sample in samples) {
                        if(continuous){
                            while(owner.audioSource.isPlaying && owner.GetCurrentStableId()=="yyb:romeo" &&
                                  owner.audioSource.time<sample && Time.realtimeSinceStartup-started<sample+12f)
                                yield return new WaitForSecondsRealtime(.12f);
                            if(!owner.audioSource.isPlaying || owner.GetCurrentStableId()!="yyb:romeo" || owner.audioSource.time<sample){
                                Debug.LogError("[YYB Romeo interrupted] wanted="+sample+" actual="+owner.audioSource.time+" track="+owner.GetCurrentStableId());
                                yield return new WaitForSecondsRealtime(4);
                                yield break;
                            }
                        }else owner.audioSource.time=sample;
                        yield return new WaitForSecondsRealtime(1.2f);
                        yield return new WaitForEndOfFrame();
                        Measure(trace,Keys[row],owner.audioSource,vrm,cam);
                        if(onlySong=="romeo") {
                            var prop=GameObject.Find("YYB Romeo microphone");
                            var renderer=prop ? prop.GetComponent<MeshRenderer>() : null;
                            var finger=vrm.Humanoid.GetBoneTransform(HumanBodyBones.LeftMiddleIntermediate);
                            var expr=vrm.Runtime.Expression;
                            float mouth=Mathf.Max(expr.GetWeight(ExpressionKey.Aa),expr.GetWeight(ExpressionKey.Ih),
                                expr.GetWeight(ExpressionKey.Ou),expr.GetWeight(ExpressionKey.Oh));
                            Debug.Log(string.Format(CultureInfo.InvariantCulture,"[YYB Romeo test] t={0:F2} mic={1} grip={2:F4} mouth={3:F3}",
                                owner.audioSource.time,renderer && renderer.enabled,prop && finger ? Vector3.Distance(prop.transform.position,finger.position) : -1,mouth));
                            if(sample==27f || sample==69.5f || sample==217f || sample==276f)
                                FramePicture("romeo-"+Mathf.RoundToInt(sample),new Rect(0,0,Screen.width,Screen.height));
                        }
                        if(onlySong=="coinlocker" && (sample==53.3f || sample==128f || sample==168f || sample==193.5f || sample==215.1f))
                            FramePicture(onlySong+"-"+Mathf.RoundToInt(sample),new Rect(0,0,Screen.width,Screen.height));
                        if(row==3 && sample==25f) {
                            float until=Time.realtimeSinceStartup+3.5f;
                            while(Time.realtimeSinceStartup<until) {
                                yield return new WaitForEndOfFrame();
                                Measure(trace,Keys[row],owner.audioSource,vrm,cam);
                            }
                        }
                        if(row==2 && (sample==30f || sample==56f || sample==100f)) {
                            var prop=GameObject.Find("YYB Sakura fan");
                            var render=prop ? prop.GetComponent<MeshRenderer>() : null;
                            string near="none";
                            if(render && render.enabled && prop.activeInHierarchy) {
                                var rig=prop.GetComponentInParent<Animator>();
                                if(rig) {
                                    float left=Vector3.Distance(prop.transform.position,rig.GetBoneTransform(HumanBodyBones.LeftHand).position);
                                    float right=Vector3.Distance(prop.transform.position,rig.GetBoneTransform(HumanBodyBones.RightHand).position);
                                    near=left<right ? "left" : "right";
                                }
                            }
                            Debug.Log("[YYB fan test] t="+sample+" hand="+near);
                        }
                        if(sample==25f || (row==3 && sample==174f) || (row==2 && sample==30f) || (row==1 && sample==30f)) {
                            yield return new WaitForEndOfFrame();
                            string tag=row==3 ? (sample==25f ? "spider-front" : "spider-second-half") : Keys[row]+"-dance";
                            FramePicture(tag,new Rect(0,0,Screen.width,Screen.height));
                        }
                    }
                    if(onlySong=="romeo") {
                        float peak=owner.audioSource.time;
                        float limit=Time.realtimeSinceStartup+9;
                        while(owner.audioSource.isPlaying && owner.GetCurrentStableId()=="yyb:romeo" &&
                              owner.audioSource.time>=peak-.2f && Time.realtimeSinceStartup<limit){
                            peak=Mathf.Max(peak,owner.audioSource.time);
                            yield return null;
                        }
                        var mic=GameObject.Find("YYB Romeo microphone");
                        bool ended=!owner.audioSource.isPlaying || owner.GetCurrentStableId()!="yyb:romeo" || owner.audioSource.time<1f;
                        float elapsed=Time.realtimeSinceStartup-started;
                        // Audio pauses in Update. The avatar releases the accessory before rendering.
                        var renderer=mic ? mic.GetComponent<MeshRenderer>() : null;
                        float renderDeadline=Time.realtimeSinceStartup+.6f;
                        do {yield return new WaitForEndOfFrame();} while(renderer && renderer.enabled && Time.realtimeSinceStartup<renderDeadline);
                        Debug.Log(string.Format(CultureInfo.InvariantCulture,"[YYB Romeo {0}] peak={1:F2} wall={2:F2} ended={3} micReleased={4}",
                            continuous ? "uninterrupted" : "ending",peak,elapsed,ended,!renderer || !renderer.enabled));
                        // Exercise the same row once more before the two-size framing sweep.
                        owner.stopButton.onClick.Invoke();
                        yield return new WaitForSecondsRealtime(.3f);
                        PetActions.Current.PickItem("guitar");PetActions.Current.GiveItem();
                        rows[row].onClick.Invoke();
                        float awaitPlay=Time.realtimeSinceStartup+9;
                        while(!owner.audioSource.isPlaying && Time.realtimeSinceStartup<awaitPlay)yield return null;
                        yield return new WaitForSecondsRealtime(.6f);
                        var guitar=GameObject.Find("YYB gift guitar");
                        Debug.Log("[YYB Romeo equipment] guitar="+PetActions.Current.Equipped+" visible="+(guitar && guitar.activeInHierarchy)+
                            " bodyParent="+(guitar && guitar.transform.parent==PetActions.Current.Actor.transform)+
                            " mic="+(mic && mic.GetComponent<MeshRenderer>().enabled));
                    }
                    if(covered.Add(row))yield return sweep.Run(owner,Keys[row]);
                    if(opened && !panel.activeInHierarchy)radial.ExecuteAction();
                }
            }
            owner.stopButton.onClick.Invoke();
            yield return new WaitForSecondsRealtime(2.8f);
            Debug.Log("[YYB native test] stopped="+(!owner.audioSource.isPlaying && !owner.IsPlaying));
            if(opened && panel.activeInHierarchy)radial.ExecuteAction();
            if(onlySong==null)yield return ActionProbe.Run(circle,owner,vrm,rows[0]);
        } finally{
            owner.audioSource.volume=savedVolume;
            string file=onlySong==null ? "dance-stage.csv" : onlySong+"-stage.csv";
            File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath,"../../qa",file)),trace.ToString());
            if(opened && panel.activeInHierarchy) radial.ExecuteAction();
        }
    }
}
