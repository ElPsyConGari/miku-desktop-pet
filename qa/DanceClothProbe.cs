using System;
using System.Collections;
using System.Linq;
using CustomDancePlayer;
using UniVRM10;
using UnityEngine;
using UnityEngine.UI;

// Compare the same posed triangles to both the original and displayed skirt and hem.
static class DanceClothProbe
{
    static void Picture(Vrm10Instance avatar,string name){
        var cam=Camera.main;
        var hip=cam.WorldToScreenPoint(avatar.Humanoid.GetBoneTransform(HumanBodyBones.Hips).position);
        var head=cam.WorldToScreenPoint(avatar.Humanoid.GetBoneTransform(HumanBodyBones.Head).position);
        int side=Mathf.Clamp(Mathf.RoundToInt(Vector2.Distance(hip,head)*1.55f),100,Math.Min(Screen.width,Screen.height));
        MenuProbe.FramePicture(name,new Rect(Mathf.Clamp(Mathf.Round(hip.x-side/2),0,Screen.width-side),
            Mathf.Clamp(Mathf.Round(hip.y-side*.56f),0,Screen.height-side),side,side));
    }
    public static IEnumerator Run(Vrm10Instance avatar,BodyTouch touch){
        var pet=PetActions.Current;var cloth=touch.Limbs.Cloth;
        var left=LegClothProbe.ContactGeometry.Build(avatar,true,true);
        var right=LegClothProbe.ContactGeometry.Build(avatar,false,true);
        if(left==null || right==null){Debug.LogError("[YYB dance cloth] missing skirt mesh");yield break;}
        var observe=cloth.ObserveRender;var saved=SaveLoadHandler.Instance.data;
        int samples=0,rawFaces=0,shownFaces=0,rawFrames=0,shownFrames=0,worst=0;
        bool playing=true;double totalMs=0,peakMs=0;
        try{
            float deadline=Time.realtimeSinceStartup+40;
            while(!pet.Actor.GetCurrentAnimatorStateInfo(0).IsName("Idle") && Time.realtimeSinceStartup<deadline)yield return null;
            pet.PickItem("leek");pet.GiveItem();pet.StartPad();pet.Pad.Select(1,false);
            deadline=Time.realtimeSinceStartup+12;
            while(!pet.Pad.Ready && Time.realtimeSinceStartup<deadline)yield return null;
            float volume=saved.petVolume;
            try{saved.petVolume=0;pet.Pad.Play();}finally{saved.petVolume=volume;}
            yield return new WaitForSecondsRealtime(.5f);
            var song=pet.Actor.GetComponents<AudioSource>().FirstOrDefault(s=>s.isPlaying && s.clip==NativeSongs.AudioFor("yyb:senbonzakura"));
            if(!song){Debug.LogError("[YYB dance cloth] missing song");yield break;}
            cloth.ObserveRender=_=>{};
            foreach(float moment in new[]{12f,21f,32f,41f,50f,58f}){
                song.time=moment-.8f;yield return new WaitForSecondsRealtime(.8f);
                int localBefore=0,localAfter=0,frameCount=(moment==21 || moment==41 || moment==50)?12:4;
                string example="";
                for(int i=0;i<frameCount;i++){
                    yield return new WaitForEndOfFrame();
                    playing &= DeskDance.Active;
                    int raw=left.Crossings()+right.Crossings();
                    int a=left.Crossings(true),b=right.Crossings(true),after=a+b;
                    if(after>0 && example==""){
                        var g=a>b?left:right;
                        example=g.Sectors+" "+(g.Example==null?"":string.Join(" / ",g.Example.Select(cloth.DescribeVertex).ToArray()));
                    }
                    if(i==2 && (moment==21 || moment==50))Picture(avatar,"skirt-dance-"+moment+(cloth.enabled?"-after":"-before"));
                    localBefore+=raw;localAfter+=after;samples++;rawFaces+=raw;shownFaces+=after;
                    if(raw>0)rawFrames++;if(after>0)shownFrames++;worst=Math.Max(worst,after);
                    totalMs+=cloth.LastContactMs;peakMs=Math.Max(peakMs,cloth.LastContactMs);
                    yield return new WaitForSecondsRealtime(.075f);
                }
                Debug.Log("[YYB dance cloth interval] t="+moment+" samples="+frameCount+" original="+localBefore+" shown="+localAfter+" "+example);
            }
            pet.LeaveGame();yield return new WaitForSecondsRealtime(1.3f);yield return new WaitForEndOfFrame();
            bool released=!cloth.enabled;
            Debug.Log("[YYB dance cloth] samples="+samples+" rawFrames="+rawFrames+" shownFrames="+shownFrames+" rawFaces="+rawFaces+" shownFaces="+shownFaces+
                " worst="+worst+" meanMs="+(totalMs/Math.Max(1,samples)).ToString("F2")+" peakMs="+peakMs.ToString("F2")+" released="+released+
                " waistShift="+left.WaistShift+" maxShiftWidth="+(left.MaxShift/left.Width).ToString("F3")+
                " pass="+(playing && released && rawFrames>0 && shownFaces==0 && left.WaistShift<.00001f));
            yield return NativePlaylist(left,right,cloth);
        }finally{cloth.ObserveRender=observe;pet.LeaveGame();pet.PutAway();}
    }
    static IEnumerator NativePlaylist(LegClothProbe.ContactGeometry left,LegClothProbe.ContactGeometry right,LegSkirtCloth cloth){
        var player=UnityEngine.Object.FindObjectsByType<AvatarDanceHandler>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault(w=>w.contentObject);
        var menu=UnityEngine.Object.FindObjectsByType<MenuActions>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).FirstOrDefault(m=>m.enabled && m.radialMenuObject && m.radialMenuObject.activeInHierarchy);
        if(!player || !menu){Debug.LogError("[YYB cloth playlist] missing menu");yield break;}
        var circle=menu.radialMenuObject.GetComponent<Xamin.CircleSelector>();circle.Open();
        yield return new WaitForSecondsRealtime(.35f);
        var dances=circle.GetButtonWithId("dances");var panel=player.contentObject.gameObject;
        if(!panel.activeInHierarchy)dances.ExecuteAction();
        circle.Close();yield return new WaitForSecondsRealtime(.5f);
        var rows=player.contentObject.Cast<Transform>().Where(t=>t.gameObject.activeInHierarchy)
            .Select(t=>t.GetComponentInChildren<Button>(true)).Where(b=>b).Take(4).ToArray();
        string[] tracks={"mikumiku","mothergoose","senbonzakura","spider"};
        float volume=player.audioSource.volume;
        try{
            player.audioSource.volume=0;
            bool ok=rows.Length==tracks.Length;
            for(int i=0;i<rows.Length;i++){
                if(!panel.activeInHierarchy)dances.ExecuteAction();
                rows[i].onClick.Invoke();float end=Time.realtimeSinceStartup+8;
                while((!player.audioSource.isPlaying || player.GetCurrentStableId()!="yyb:"+tracks[i]) && Time.realtimeSinceStartup<end)yield return null;
                if(panel.activeInHierarchy)dances.ExecuteAction();
                bool active=player.audioSource.isPlaying && player.GetCurrentStableId()=="yyb:"+tracks[i];
                int raw=0,shown=0;float duration=player.GetPlaybackLength();
                var at=i==2?new[]{21f,50f,duration*.76f}:new[]{duration*.16f,duration*.48f,duration*.76f};
                foreach(float t in at){
                    player.audioSource.time=Mathf.Max(.1f,t-.6f);yield return new WaitForSecondsRealtime(.6f);
                    bool savedPose=false;
                    for(int j=0;j<4;j++){
                        yield return new WaitForEndOfFrame();active &= DeskDance.Active && cloth.enabled;
                        raw+=left.Crossings()+right.Crossings();int a=left.Crossings(true),b=right.Crossings(true);shown+=a+b;
                        if(!savedPose && a+b>0){
                            savedPose=true;var g=a>=b?left:right;
                            string path=left.SavePose(right,PetActions.Current.Actor,tracks[i],Mathf.RoundToInt(t*10));
                            string details=string.Join(" / ",g.Example.Select(cloth.DescribeVertex).ToArray());
                            Debug.Log("[YYB cloth remaining] t="+player.audioSource.time+" sides="+a+","+b+" sectors="+g.Sectors+" "+details+" file="+path);
                        }
                        yield return new WaitForSecondsRealtime(.065f);
                    }
                }
                Debug.Log("[YYB cloth song] "+tracks[i]+" samples=12 original="+raw+" shown="+shown+" active="+active);
                ok &= active && shown==0;
            }
            player.stopButton.onClick.Invoke();yield return new WaitForSecondsRealtime(1.8f);
            Debug.Log("[YYB cloth playlist] songs="+rows.Length+" waistShift="+left.WaistShift+" maxShiftWidth="+(left.MaxShift/left.Width).ToString("F3")+
                " pass="+(ok && !cloth.enabled && left.WaistShift<.00001f));
        }finally{
            if(player.IsPlaying)player.stopButton.onClick.Invoke();
            if(panel.activeInHierarchy)dances.ExecuteAction();
            player.audioSource.volume=volume;
        }
    }
}
