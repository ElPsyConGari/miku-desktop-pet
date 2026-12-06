using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CustomDancePlayer;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// This path runs only when the developer explicitly supplies both test flags.
// It uses the game's native menu listeners without sending system mouse/keyboard input.
internal static class TrialPlayerProbe
{
    static void Check(bool ok, string label)
    {
        if(!ok)throw new InvalidOperationException(label);
        Debug.Log("[trial check] "+label);
    }
    static void Tap(GameObject panel,string id)
    {
        var button=panel.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name==id);
        Check(button && button.interactable,"button "+id);
        button.onClick.Invoke();
    }
    static IEnumerator Wait(Func<bool> ready,float seconds,string label)
    {
        float deadline=Time.realtimeSinceStartup+seconds;
        while(!ready() && Time.realtimeSinceStartup<deadline)yield return null;
        Check(ready(),label);
    }
    internal static IEnumerator Run()
    {
        var stack=new Stack<IEnumerator>();
        stack.Push(CheckPlayer());
        string error=null;
        while(stack.Count!=0){
            object value=null;
            try{
                var current=stack.Peek();
                if(!current.MoveNext()){stack.Pop();continue;}
                value=current.Current;
            }catch(Exception e){error=e.ToString();}
            if(error!=null)break;
            var nested=value as IEnumerator;
            if(nested!=null)stack.Push(nested);
            else yield return value;
        }
        if(error!=null)Debug.LogError("[trial FAIL] "+error);
        else Debug.Log("[trial PASS] playlist piano dancepad");
        Application.Quit(error==null?0:12);
    }
    static IEnumerator CheckPlayer()
    {
        yield return Wait(()=>PetActions.Current!=null && TrialMedia.Tracks.All(id=>NativeSongs.AudioFor("yyb:"+id)),50,"all song clips loaded");
        var owner=UnityEngine.Object.FindObjectsByType<AvatarDanceHandler>(FindObjectsInactive.Include,FindObjectsSortMode.None).First(v=>v.contentObject);
        owner.audioSource.volume=0;
        var host=UnityEngine.Object.FindObjectsByType<MenuActions>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)
            .First(v=>v.enabled && v.radialMenuObject && v.radialMenuObject.activeInHierarchy);
        var wheel=host.radialMenuObject.GetComponent<Xamin.CircleSelector>();
        yield return CheckChat(wheel);
        wheel.Open();yield return new WaitForSecondsRealtime(.4f);
        var radial=wheel.GetButtonWithId("dances");
        if(!owner.contentObject.gameObject.activeInHierarchy)radial.ExecuteAction();
        wheel.Close();yield return new WaitForSecondsRealtime(.55f);
        var tracks=TrialMedia.Tracks;
        var songs=TrialMedia.Songs;
        bool full=Environment.GetCommandLineArgs().Contains("--yyb-trial-full-play");
        List<Button> rows=new List<Button>();
        foreach(Transform item in owner.contentObject){
            if(!item.gameObject.activeInHierarchy)continue;
            var button=item.GetComponentInChildren<Button>(true);
            if(!button)continue;
            var tmp=item.GetComponentsInChildren<TMP_Text>().FirstOrDefault(v=>v.name=="Title");
            var plain=item.GetComponentsInChildren<Text>().FirstOrDefault(v=>v.name=="TitleFallback");
            string title=plain?plain.text:tmp?tmp.text:"";
            Check(rows.Count<songs.Length && title==songs[rows.Count].title,"row "+rows.Count+" "+title);
            rows.Add(button);
        }
        Check(rows.Count==songs.Length,"row count "+rows.Count);
        if(rows.Count==0)Check(owner.contentObject.parent.Find("Miku empty playlist")!=null,"empty playlist explains import");
        for(int i=0;i<rows.Count;i++){
            string id=tracks[i],sid="yyb:"+id;
            rows[i].onClick.Invoke();
            yield return Wait(()=>owner.audioSource.isPlaying && owner.GetCurrentStableId()==sid,10,"playing "+id);
            var source=owner.audioSource;
            float len=source.clip.length;
            Check(len>5 && Math.Abs(len-owner.GetPlaybackLength())<.6f,"audio duration "+id+" "+len);
            if(!full)source.time=Mathf.Min(8,len*.5f);
            yield return Wait(()=>source.time>(full?Mathf.Max(1,len-.75f):Mathf.Min(8,len*.5f)+.15f) &&
                             source.isPlaying && owner.GetCurrentStableId()==sid,full?len+10:8,
                             (full?"continuous to final beat ":"playback clock ")+id);
        }
        owner.stopButton.onClick.Invoke();
        yield return Wait(()=>!owner.audioSource.isPlaying,8,"native transport stopped");
        if(owner.contentObject.gameObject.activeInHierarchy)radial.ExecuteAction();
        yield return new WaitForSecondsRealtime(.6f);
        wheel.Open();yield return new WaitForSecondsRealtime(.35f);
        wheel.GetButtonWithId("yyb-actions").ExecuteAction();
        yield return new WaitForSecondsRealtime(.4f);
        var board=GameObject.Find("YYB Action Panel");
        Tap(board,"tab-games");yield return null;
        Tap(board,"piano");yield return null;
        var piano=PetActions.Current.Piano;
        yield return Wait(()=>piano.Ready,45,"piano samples loaded");
        Check(piano.Error=="" && piano.Open && piano.ConcertReady==TrialMedia.HasPack && piano.Score.title.Contains(TrialMedia.PianoTitle),"piano score "+piano.Score.title);
        var keys=board.GetComponentsInChildren<DesktopPianoKey>().OrderBy(k=>k.transform.position.x).ToArray();
        Check(string.Concat(keys.Select(x=>x.name.Substring(x.name.Length-1)).ToArray())=="ASDFGHJ","seven piano keys");
        if(!TrialMedia.HasPack){
            Check(piano.Mode==PianoMode.Free && !piano.HasScore,"free piano without bundled score");
            piano.PointerDown(0);Check(piano.LaneHeld(0),"free key can be played");piano.PointerUp();
            Tap(board,"tab-games");yield return null;Tap(board,"dance-pad");yield return null;
            Check(board.GetComponentsInChildren<Text>().Any(t=>t.text=="请先导入五首曲包"),"dancepad explains import");
            Tap(board,"close");yield break;
        }
        var note=piano.Target;
        int lane=PetPiano.Lane(note);
        Check(ChatVoiceProbe.Click((RectTransform)keys[lane].transform,.5f) && piano.Next==1,"first guided key "+note);
        Tap(board,"piano-mode-1");yield return null;
        yield return Wait(()=>piano.Mode==PianoMode.Performance && piano.Now>.1f,6,"piano accompaniment playing");
        Tap(board,"tab-games");yield return null;
        Tap(board,"dance-pad");yield return null;
        var pad=PetActions.Current.Pad;
        Check(pad.Open && board.GetComponentsInChildren<RawImage>().Count(x=>x.name.StartsWith("Target "))==4,"four arrow receptors");
        for(int i=0;i<2;i++){
            if(i>0){
                Tap(board,"tab-games");yield return null;Tap(board,"dance-pad");yield return null;
                Tap(board,"pad-song");yield return null;
            }
            yield return Wait(()=>pad.Ready,10,"pad clip "+TrialMedia.PadTracks[i]);
            Tap(board,"pad-play");yield return null;
            Check(pad.State==PadState.Playing && pad.Song==i,"pad playing "+TrialMedia.PadNames[i]);
            float goal=pad.Chart.Notes[0].Time;
            yield return Wait(()=>pad.Clock>=goal-.03f,6,"pad clock advancing");
            pad.Press(pad.Chart.Notes[0].Lane);
            Check(pad.Chart.Perfect+pad.Chart.Good>0,"arrow judgment");
            string music;float clock;
            Check(pad.DanceTime(out music,out clock) && music==TrialMedia.PadTracks[i],"pad dance "+music);
        }
        Tap(board,"close");
    }

    static IEnumerator CheckChat(Xamin.CircleSelector wheel)
    {
        wheel.Open();yield return new WaitForSecondsRealtime(.4f);
        var entry=wheel.GetComponentsInChildren<Xamin.Button>().First(b=>(b.id+" "+(b.image?b.image.name:"")).ToLowerInvariant().Contains("chat"));
        entry.ExecuteAction();wheel.Close();yield return new WaitForSecondsRealtime(.6f);
        var bot=UnityEngine.Object.FindObjectsByType<LLMUnitySamples.ChatBot>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).First(b=>b.enabled && b.llmCharacter);
        var field=bot.inputContainer.GetComponentInChildren<InputField>();
        var native=bot.llmCharacter.llm;
        Check(field && field.interactable && (!native || !native.started),"chat ready without native model");
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var bubbles=(IList)typeof(LLMUnitySamples.ChatBot).GetField("chatBubbles",flags).GetValue(bot);
        foreach(string text in new[]{"你好","晚安"}){
            var count=bubbles.Count;
            field.text=text;field.onSubmit.Invoke(text);
            string expected=text=="你好"?"你好呀。":"晚安。";
            yield return Wait(()=>bubbles.Count==count+2 && (string)bubbles[bubbles.Count-1].GetType().GetMethod("GetText").Invoke(bubbles[bubbles.Count-1],null)==expected,8,"native chat bubble: "+expected);
        }
        entry.ExecuteAction();yield return null;
    }
}
