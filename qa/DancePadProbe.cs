using System;
using System.Collections;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;
using UniVRM10;

static class DancePadProbe
{
    [DllImport("user32.dll",EntryPoint="PostMessageW")]
    static extern bool PostMessage(IntPtr window,uint msg,IntPtr key,IntPtr flags);
    internal static IEnumerator NumberKey(int move){
        IntPtr window;using(var proc=System.Diagnostics.Process.GetCurrentProcess())window=proc.MainWindowHandle;
        int flag=1|((move+2)<<16);
        PostMessage(window,0x100,(IntPtr)(49+move),(IntPtr)flag);yield return new WaitForSecondsRealtime(.09f);
        PostMessage(window,0x101,(IntPtr)(49+move),(IntPtr)(flag|unchecked((int)0xc0000000)));yield return null;
    }
    internal static IEnumerator WotaMoves(){
        var p=PetActions.Current;var a=GameObject.Find("YYB gift lightstick L");var b=GameObject.Find("YYB gift lightstick R");
        if(!a || !b){Log("four techniques have two grips",false);yield break;}
        var signatures=new Vector3[4,6];bool keys=true,both=true;
        var actor=p.Actor;var l=actor.GetBoneTransform(HumanBodyBones.LeftUpperArm);var r=actor.GetBoneTransform(HumanBodyBones.RightUpperArm);
        var cam=Camera.main;float unit=Vector3.Distance(l.position,r.position);
        for(int move=0;move<4;move++){
            yield return NumberKey(move);keys &= p.Sticks.Technique==move;
            Vector3 l0=a.transform.position,r0=b.transform.position;float ld=0,rd=0;
            for(int t=0;t<6;t++){
                yield return new WaitForSecondsRealtime(.16f);yield return new WaitForEndOfFrame();
                Vector3 d=(a.transform.position-b.transform.position)/unit;
                signatures[move,t]=new Vector3(Vector3.Dot(d,cam.transform.right),Vector3.Dot(d,cam.transform.up),Vector3.Dot(a.transform.up,b.transform.up));
                ld=Mathf.Max(ld,(a.transform.position-l0).magnitude/unit);rd=Mathf.Max(rd,(b.transform.position-r0).magnitude/unit);
            }
            both &= ld>.22f && rd>.22f;
            Debug.Log("[YYB wota key] "+(move+1)+" "+WotaTechnique.Names[move]+" active="+(p.Sticks.Technique==move)+" left="+ld+" right="+rd);
        }
        bool distinct=true;
        for(int i=0;i<4;i++)for(int j=0;j<i;j++){float d=0;for(int k=0;k<6;k++)d+=(signatures[i,k]-signatures[j,k]).magnitude;distinct &= d/6>.24f;}
        Log("four wota keys and distinct two-hand paths",keys && both && distinct);
        yield return ChatKeys();
    }
    static IEnumerator ChatKeys(){
        var p=PetActions.Current;
        var host=UnityEngine.Object.FindObjectsByType<MenuActions>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)
            .First(m=>m.enabled && m.radialMenuObject && m.radialMenuObject.activeInHierarchy);
        var circle=host.radialMenuObject.GetComponent<Xamin.CircleSelector>();
        circle.Open();yield return new WaitForSecondsRealtime(.3f);
        var chat=circle.transform.Find("Buttons").GetComponentsInChildren<Xamin.Button>().FirstOrDefault(btn=>(btn.id+" "+(btn.image?btn.image.name:"")).ToLowerInvariant().Contains("chat"));
        if(chat){
            chat.ExecuteAction();circle.Close();yield return new WaitForSecondsRealtime(.55f);yield return new WaitForEndOfFrame();
            var bot=UnityEngine.Object.FindObjectsByType<LLMUnitySamples.ChatBot>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).FirstOrDefault(v=>v.enabled);
            var ready=typeof(LLMUnitySamples.ChatBot).GetField("warmUpDone",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            InputField field=null;float deadline=Time.realtimeSinceStartup+95;int steady=0;
            while(Time.realtimeSinceStartup<deadline && steady<12){
                if(bot && bot.inputContainer)field=bot.inputContainer.GetComponentInChildren<InputField>();
                steady=bot && ready!=null && (bool)ready.GetValue(bot) && field && field.interactable && field.isActiveAndEnabled?steady+1:0;
                yield return null;
            }
            p.Sticks.CancelTechnique();
            string original=field?field.text:"";
            bool focused=false;
            for(int attempt=0;attempt<3 && field && !focused;attempt++){
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
                bool hit=ChatVoiceProbe.Click((RectTransform)field.transform,.5f);
                yield return null;yield return null;
                focused=hit && field.isFocused;
            }
            int old=p.Sticks.Technique;yield return NumberKey(0);
            IntPtr hwnd;using(var proc=System.Diagnostics.Process.GetCurrentProcess())hwnd=proc.MainWindowHandle;
            PostMessage(hwnd,0x102,(IntPtr)'1',(IntPtr)1);yield return new WaitForSecondsRealtime(.18f);
            bool typed=field && field.text!=original && field.text.Contains("1");
            Log("typing ignores wota shortcuts",focused && typed && p.Sticks.Technique==old);
            Debug.Log("[YYB wota input] focused="+focused+" typed="+typed+" technique="+p.Sticks.Technique);
            if(field)field.text=original;host.CloseAllMenus();circle.Close();yield return new WaitForSecondsRealtime(.18f);
        }
    }
    internal static IEnumerator InputOnly(){
        yield return new WaitForSecondsRealtime(3);
        var pet=PetActions.Current;pet.PickItem("lightstick");pet.GiveItem();
        yield return ChatKeys();pet.PutAway();Debug.Log("[YYB wota input] finished");
    }
    static void Log(string key,bool passed){Debug.Log("[YYB arcade check] "+key+"="+passed);}
    static Button Find(GameObject board,string id){return board.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name==id);}
    static bool Click(GameObject board,string id){var b=Find(board,id);return b && ChatVoiceProbe.Click((RectTransform)b.transform,.5f);}
    static IEnumerator Game(){
        var pet=PetActions.Current;
        var host=UnityEngine.Object.FindObjectsByType<MenuActions>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)
            .First(m=>m.enabled && m.radialMenuObject && m.radialMenuObject.activeInHierarchy);
        var wheel=host.radialMenuObject.GetComponent<Xamin.CircleSelector>();
        wheel.Open();yield return new WaitForSecondsRealtime(.24f);wheel.GetButtonWithId("yyb-actions").ExecuteAction();yield return new WaitForEndOfFrame();
        var board=GameObject.Find("YYB Action Panel");
        Click(board,"tab-games");yield return new WaitForEndOfFrame();
        Log("gallery",Find(board,"dance-pad") && Find(board,"piano") && !Find(board,"hand-match"));
        Click(board,"dance-pad");yield return new WaitForEndOfFrame();
        var game=pet.Pad;Log("four receptors",game.Open && board.GetComponentsInChildren<RawImage>().Count(x=>x.name.StartsWith("Target "))==4);
        if(!game.Open)yield break;
        float until=Time.realtimeSinceStartup+10;
        while(!game.Ready && Time.realtimeSinceStartup<until)yield return null;
        Click(board,"pad-play");yield return null;
        Log("music",game.State==PadState.Playing);
        if(game.State!=PadState.Playing)yield break;
        IntPtr window;using(var proc=System.Diagnostics.Process.GetCurrentProcess())window=proc.MainWindowHandle;
        int[] codes={37,40,38,39},scans={0x4b,0x50,0x48,0x4d};
        for(int n=0;n<6;n++){
            var note=game.Chart.Notes[n];
            while(game.State==PadState.Playing && game.Clock<note.Time-.031f)yield return null;
            int flag=1|(scans[note.Lane]<<16)|(1<<24);
            PostMessage(window,0x100,(IntPtr)codes[note.Lane],(IntPtr)flag);yield return new WaitForSecondsRealtime(.057f);
            PostMessage(window,0x101,(IntPtr)codes[note.Lane],(IntPtr)(flag|unchecked((int)0xc0000000)));
        }
        yield return new WaitForEndOfFrame();
        Log("four keyboard directions",game.Chart.Perfect+game.Chart.Good==6 && game.Chart.Best==6 && game.Chart.Notes.Take(6).Select(n=>n.Lane).Distinct().Count()==4);
        Log("authored dance",DeskDance.Active);
        yield return NumberKey(1);Log("number keys during arcade",pet.Sticks.Technique==1);
        MenuProbe.FramePicture("pet-dance-pad",PianoProbe.PanelBounds(board));
        Click(board,"pad-play");yield return null;float frozen=game.Clock;yield return new WaitForSecondsRealtime(.23f);
        Log("paused",game.State==PadState.Paused && Mathf.Abs(game.Clock-frozen)<.01f);
        Click(board,"pad-play");yield return new WaitForSecondsRealtime(.2f);Log("resumed",game.Clock>frozen+.05f);
        Click(board,"tab-games");yield return new WaitForSecondsRealtime(.3f);Click(board,"dance-pad");yield return new WaitForEndOfFrame();
        Click(board,"pad-song");Click(board,"pad-level");yield return null;
        var c=game.Chart;
        Log("second song and chords",game.Song==1 && game.Expert && c.Notes.GroupBy(n=>n.Time).Any(x=>x.Count()==2));
        var model=new DanceChart(1,true);
        foreach(var n in model.Notes)model.Press(n.Lane,n.Time);
        model.Elapse(model.End);
        Log("chart score",model.Perfect==model.Notes.Length && model.Miss==0 && model.Points==1000*model.Notes.Length);
        Click(board,"pad-play");yield return new WaitForSecondsRealtime(.2f);
        var speaker=pet.Actor.GetComponents<AudioSource>().FirstOrDefault(a=>a.clip && a.clip.name=="YYB song/senbonzakura" && a.isPlaying);
        c=game.Chart;if(speaker)speaker.time=c.End-.18f;
        yield return new WaitForSecondsRealtime(.6f);
        Log("results and missed notes",game.State==PadState.Result && c.Miss==c.Notes.Length);
        Click(board,"close");yield return new WaitForSecondsRealtime(.22f);
        Log("released audio and stage",!game.Open && (!speaker || !speaker.isPlaying) && !DeskDance.Active);
    }
    internal static IEnumerator Body(Vrm10Instance vrm,BodyTouch touch){
        var cam=Camera.main;var actor=PetActions.Current.Actor;var mesh=new TorsoMeshProbe(vrm);
        foreach(var part in new[]{PetPart.LeftHand,PetPart.RightHand,PetPart.LeftLeg,PetPart.RightLeg}){
            bool leg=part==PetPart.LeftLeg || part==PetPart.RightLeg,left=part==PetPart.LeftHand || part==PetPart.LeftLeg;
            string side=left?"Left":"Right",opposite=left?"Right":"Left";
            Func<string,HumanBodyBones> name=x=>(HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),x);
            Func<string,Transform> bone=x=>actor.GetBoneTransform(name(x));
            var a=bone(side+(leg?"UpperLeg":"UpperArm"));var b=bone(side+(leg?"LowerLeg":"LowerArm"));var end=bone(side+(leg?"Foot":"Hand"));
            var va=vrm.Humanoid.GetBoneTransform(name(side+(leg?"UpperLeg":"UpperArm")));
            var vb=vrm.Humanoid.GetBoneTransform(name(side+(leg?"LowerLeg":"LowerArm")));
            var ve=vrm.Humanoid.GetBoneTransform(name(side+(leg?"Foot":"Hand")));
            var digit=vrm.Humanoid.GetBoneTransform(name(side+(leg?"Toes":"MiddleDistal")));int crosses=0;
            Vector2 from=cam.WorldToScreenPoint(end.position);
            touch.Limbs.Press(part,cam,from);
            float clearance=100,skin=100;int frames=0;Vector3 before=end.position;
            foreach(var aim in new[]{bone("Chest").position,bone(opposite+"UpperArm").position,bone("Hips").position,bone(opposite+"UpperLeg").position,bone("Head").position,actor.transform.TransformPoint(new Vector3(-.089f,1.205f,-.065f)),actor.transform.TransformPoint(new Vector3(-.084f,1.395f,-.030f))}){
                Vector2 target=cam.WorldToScreenPoint(aim);
                for(int step=1;step<=4;step++){
                    touch.Limbs.Move(Vector2.Lerp(from,target,step/4f));yield return new WaitForEndOfFrame();
                    clearance=Mathf.Min(clearance,touch.Limbs.Contact.Measure(cam,a.position,b.position,end.position,leg));
                    skin=Mathf.Min(skin,touch.Limbs.Contact.Measure(cam,va.position,vb.position,ve.position,leg));frames++;
                    crosses+=Math.Abs(mesh.Count(va.position,vb.position,ve.position,digit?digit.position:ve.position,leg));
                }
                from=target;
            }
            float moved=Vector3.Distance(before,end.position)/Vector3.Distance(a.position,b.position);
            touch.Limbs.Release();yield return null;
            Debug.Log("[YYB collision] "+part+" rig="+clearance+" model="+skin+" frames="+frames+" meshCrossings="+crosses+" moved="+moved+" pass="+
                (crosses==0 && clearance>=.994f && skin>=.93f && moved>.15f && touch.Limbs.Captured==PetPart.None));
        }
    }
    public static IEnumerator Run(Vrm10Instance vrm,BodyTouch touch,AudioSource voice){
        yield return new WaitForSecondsRealtime(4);
        yield return Game();
        yield return MusicPropProbe.Run(touch);
        yield return Body(vrm,touch);
        yield return CloseupProbe.Run(vrm,touch,voice,false);
        yield return PianoProbe.Run();
        Debug.Log("[YYB arcade suite] finished");
    }
}
