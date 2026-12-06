using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public static class PianoProbe
{
    static Button ButtonOn(GameObject panel,string name){return panel.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name==name);}
    static RectTransform Key(GameObject panel,char letter){return (RectTransform)panel.GetComponentsInChildren<DesktopPianoKey>().First(k=>k.name=="piano-key-"+letter).transform;}
    static bool Strike(GameObject panel,char letter){return ChatVoiceProbe.Click(Key(panel,letter),.50f);}
    static AudioSource Voice(int note){var go=GameObject.Find("YYB piano note "+note);return go?go.GetComponent<AudioSource>():null;}
    static AudioSource[] Bells(int note){
        return Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)
            .Where(s=>s.isPlaying && s.clip && s.clip.name=="YYB music box/"+note).ToArray();
    }
    static void Log(string name,bool pass){Debug.Log("[YYB piano check] "+name+"="+pass);}
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="PostMessageW")]
    static extern bool PostMessage(System.IntPtr window,uint message,System.IntPtr key,System.IntPtr metadata);
    static System.IntPtr window;
    static void SendKey(int key,int scan,bool down){
        int flags=(scan<<16)|1;if(!down)flags|=unchecked((int)0xC0000000);
        PostMessage(window,down?0x100u:0x101u,(System.IntPtr)key,(System.IntPtr)flags);
    }
    internal static Rect PanelBounds(GameObject panel){
        var ui=panel.GetComponentInParent<Canvas>().rootCanvas;
        var cam=ui.renderMode==RenderMode.ScreenSpaceOverlay?null:ui.worldCamera;
        var corners=new Vector3[4];((RectTransform)panel.transform).GetWorldCorners(corners);
        var a=RectTransformUtility.WorldToScreenPoint(cam,corners[0]);var b=RectTransformUtility.WorldToScreenPoint(cam,corners[2]);
        return Rect.MinMaxRect(Mathf.Max(0,Mathf.Floor(a.x)-2),Mathf.Max(0,Mathf.Floor(a.y)-2),
            Mathf.Min(Screen.width,Mathf.Ceil(b.x)+2),Mathf.Min(Screen.height,Mathf.Ceil(b.y)+2));
    }
    static void StagePicture(GameObject panel,GameObject left,GameObject right){
        if(!left || !right)return;
        var box=PanelBounds(panel);var cam=Camera.main;var actor=PetActions.Current.Actor;
        var points=new[]{left.transform.position,right.transform.position,left.transform.TransformPoint(Vector3.up),
            right.transform.TransformPoint(Vector3.up),actor.GetBoneTransform(HumanBodyBones.Head).position,
            actor.GetBoneTransform(HumanBodyBones.Hips).position};
        float l=box.xMin,r=box.xMax,top=box.yMax,bottom=box.yMin;
        foreach(var world in points){
            var screen=cam.WorldToScreenPoint(world);
            l=Mathf.Min(l,screen.x-38);r=Mathf.Max(r,screen.x+38);
            top=Mathf.Max(top,screen.y+54);bottom=Mathf.Min(bottom,screen.y-28);
        }
        MenuProbe.FramePicture("pet-piano-stage",Rect.MinMaxRect(Mathf.Max(0,Mathf.Floor(l)-6),Mathf.Max(0,Mathf.Floor(bottom)-6),Mathf.Min(Screen.width,Mathf.Ceil(r)+6),Mathf.Min(Screen.height,Mathf.Ceil(top)+6)));
    }
    public static IEnumerator Run(){
        yield return new WaitForSecondsRealtime(4.2f);
        var host=Object.FindObjectsByType<MenuActions>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)
            .First(m=>m.enabled && m.radialMenuObject && m.radialMenuObject.activeInHierarchy);
        var wheel=host.radialMenuObject.GetComponent<Xamin.CircleSelector>();
        wheel.Open();yield return new WaitForSecondsRealtime(.32f);
        wheel.GetButtonWithId("yyb-actions").ExecuteAction();yield return new WaitForSecondsRealtime(.34f);
        var panel=GameObject.Find("YYB Action Panel");
        ButtonOn(panel,"tab-games").onClick.Invoke();yield return null;
        var tile=ButtonOn(panel,"piano");Debug.Log("[YYB piano] visible playable instrument="+(tile && tile.interactable));
        Log("old rhythm tile removed",ButtonOn(panel,"mic-relay")==null && ButtonOn(panel,"dance-pad")!=null && ButtonOn(panel,"hand-match")==null);
        if(!tile)yield break;
        tile.onClick.Invoke();yield return null;
        var status=panel.GetComponentsInChildren<Text>().FirstOrDefault(x=>x.name=="piano-title");
        Debug.Log("[YYB piano] named score="+(status && status.text.Contains("拼凑的断音")));
        var game=PetActions.Current.Piano;
        float until=Time.unscaledTime+25;while(!game.Ready && Time.unscaledTime<until)yield return null;
        if(!game.Ready || game.Error!=""){Debug.LogError("[YYB piano check] load failed "+game.Error);yield break;}
        yield return null;
        using(var proc=System.Diagnostics.Process.GetCurrentProcess())window=proc.MainWindowHandle;
        var letters=panel.GetComponentsInChildren<DesktopPianoKey>()
            .OrderBy(key=>key.transform.position.x)
            .Select(key=>key.GetComponentsInChildren<Text>().First(t=>t.name=="Keyboard letter").text);
        bool homeRow=string.Concat(letters.ToArray())=="ASDFGHJ";
        Log("seven ordered home-row keys",homeRow);
        if(!homeRow)yield break;
        var first=Key(panel,'G').GetComponent<RawImage>().color;var other=Key(panel,'H').GetComponent<RawImage>().color;
        Log("first real note highlighted before input",game.Target==55 && first!=other && first.g>first.r);
        yield return new WaitForSecondsRealtime(1.7f);
        bool wrong=Strike(panel,'D');yield return null;
        Log("wrong key sounds original music box without advancing",wrong && Bells(52).Length==1 && game.Next==0);
        bool clicked=Strike(panel,'G');yield return null;
        Log("mouse G sounds the original low G",clicked && Bells(55).Length==1 && game.Next==1);
        SendKey('B',0x30,true);yield return new WaitForSecondsRealtime(.09f);
        SendKey('B',0x30,false);yield return null;
        Log("retired lower row ignores B",game.Next==1 && !game.Held(55));
        SendKey('G',0x22,true);yield return new WaitForSecondsRealtime(.16f);
        bool held=game.Held(55) && game.Next==2 && game.Target==57;
        SendKey('G',0x22,false);yield return new WaitForSecondsRealtime(.28f);
        Log("repeated G rings two independent full-pitch tines",held && !game.Held(55) && Bells(55).Length==2);
        yield return new WaitForEndOfFrame();MenuProbe.FramePicture("pet-piano",PanelBounds(panel));
        bool complete=true;var degrees="A?S?DF?G?H?J";
        var settings=SaveLoadHandler.Instance.data;float volume=settings.petVolume;
        try{settings.petVolume=0;game.Begin(PianoMode.Practice,0);}finally{settings.petVolume=volume;}
            for(int i=0;i<game.Score.notes.Length;i++){
                int midi=game.Score.notes[i][2];
                int lane="ASDFGHJ".IndexOf(degrees[midi%12]);
                if(lane<0){complete=false;break;}
                game.PointerDown(lane);
                if(game.Next!=i+1 || !game.Held(midi))complete=false;
                game.PointerUp();if(!complete)break;
                if(i%32==31)yield return null;
            }
        Log("every scored pitch and octave via seven unmodified keys",complete && game.Done && game.Hits==669);
        ButtonOn(panel,"piano-mode-2").onClick.Invoke();yield return null;
        SendKey('A',0x1e,true);SendKey('D',0x20,true);SendKey('G',0x22,true);yield return new WaitForSecondsRealtime(.18f);
        bool chord=new[]{60,64,67}.All(m=>game.Held(m) && Bells(m).Length==1);
        SendKey('A',0x1e,false);SendKey('D',0x20,false);SendKey('G',0x22,false);
        yield return new WaitForSecondsRealtime(.27f);
        Log("free play three simultaneous pitches",chord && new[]{60,64,67}.All(m=>!game.Held(m)));
        ButtonOn(panel,"piano-sound").onClick.Invoke();yield return null;
        ButtonOn(panel,"piano-sharps").onClick.Invoke();yield return null;
        SendKey('A',0x1e,true);
        yield return new WaitForSecondsRealtime(.16f);
        bool sharp=game.Held(61) && Voice(61) && Voice(61).isPlaying;
        ButtonOn(panel,"piano-sharps").onClick.Invoke();yield return null;
        ButtonOn(panel,"piano-next").onClick.Invoke();yield return null;
        bool latched=game.Held(61);
        SendKey('A',0x1e,false);yield return new WaitForSecondsRealtime(.22f);
        bool changed=Strike(panel,'A');yield return null;
        Log("free chromatic note keeps its pitch until release",sharp && latched && !game.Held(61) && !Voice(61).isPlaying && changed && Voice(72).isPlaying);
        ButtonOn(panel,"piano-box").onClick.Invoke();yield return null;
        ButtonOn(panel,"piano-mode-0").onClick.Invoke();yield return null;
        game.Begin(PianoMode.Practice,0);yield return null;
        ButtonOn(panel,"piano-next").onClick.Invoke();yield return null;ButtonOn(panel,"piano-next").onClick.Invoke();yield return null;
        Log("skip to chorus on its actual pitch",game.Section==2 && game.Target==76 && Mathf.Abs(game.TimeOf(game.Next)-50.341f)<.03f);
        ButtonOn(panel,"piano-mode-1").onClick.Invoke();yield return new WaitForSecondsRealtime(.17f);
        var backing=GameObject.Find("YYB piano accompaniment").GetComponent<AudioSource>();int begin=game.Next;
        Log("original accompaniment and exact length",backing.isPlaying && Mathf.Abs(backing.clip.length-250.488f)<.06f);
        backing.time=49.88f;yield return new WaitForSecondsRealtime(.08f);
        var cue=Key(panel,'D').GetComponent<RawImage>().color;
        bool ahead=game.Next==begin && cue.g>cue.r && cue!=Key(panel,'F').GetComponent<RawImage>().color;
        Strike(panel,'D');yield return null;
        bool early=game.Hits==0;
        until=Time.unscaledTime+2;while(backing.time<50.335f && Time.unscaledTime<until)yield return null;
        SendKey('D',0x20,true);yield return new WaitForSecondsRealtime(.075f);
        bool original=game.Held(76) && Bells(76).Length>0;
        SendKey('D',0x20,false);yield return null;
        Log("concert advance warning and original high E from home row",ahead && early && original && game.Hits==1 && game.Next==begin+1);
        var a=GameObject.Find("YYB gift lightstick L");var b=GameObject.Find("YYB gift lightstick R");
        var axis=a?a.transform.up:Vector3.zero;yield return new WaitForSecondsRealtime(.37f);
        Log("both stage lightsticks moving",a && b && (axis-a.transform.up).magnitude>.04f);
        yield return DancePadProbe.NumberKey(2);Log("number keys call thunder snake during piano",PetActions.Current.Sticks.Technique==2);
        yield return new WaitForEndOfFrame();StagePicture(panel,a,b);
        game.FocusLost();yield return null;
        Log("focus loss silences piano and pauses song",game.Paused && !backing.isPlaying);
        ButtonOn(panel,"piano-restart").onClick.Invoke();yield return new WaitForSecondsRealtime(.15f);
        Log("resume from same chorus",!game.Paused && backing.isPlaying && backing.time>50 && backing.time<53);
        backing.time=backing.clip.length-.65f;yield return new WaitForSecondsRealtime(1.25f);
        Log("whole score reaches ending",game.Done && game.Next==game.Score.notes.Length);
        ButtonOn(panel,"tab-items").onClick.Invoke();yield return null;
        Log("tab closes keys stage and audio",!game.Open && !backing.isPlaying && (!a || !a.activeInHierarchy) && (!b || !b.activeInHierarchy));
        Log("removed voice cannot play",!PetAudio.Recorded("v46"));
        ButtonOn(panel,"close").onClick.Invoke();Debug.Log("[YYB piano check] finished");
    }
}
