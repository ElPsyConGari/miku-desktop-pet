using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using CustomDancePlayer;
using UnityEngine;
using UnityEngine.UI;
using UniVRM10;
using LLMUnity;
using LLMUnitySamples;

public static class ActionProbe
{
    static Xamin.CircleSelector radial;
    static IEnumerator Page(string id)
    {
        radial.Open();yield return new WaitForSecondsRealtime(.13f);
        var b=radial.GetButtonWithId(id);if(!b){Debug.LogError("[YYB action test] missing "+id);yield break;}
        b.ExecuteAction();yield return new WaitForSecondsRealtime(.33f);yield return new WaitForEndOfFrame();
    }
    static bool Click(string name)
    {
        var p=GameObject.Find("YYB Action Panel");
        var b=p ? p.GetComponentsInChildren<Button>().FirstOrDefault(v=>v.name==name) : null;
        if(!b)return false;b.onClick.Invoke();return true;
    }
    static void Picture(string name){MenuProbe.FramePicture(name,new Rect(0,0,Screen.width,Screen.height));}
    public static IEnumerator IconMenu(Xamin.CircleSelector circle)
    {
        radial=circle;circle.Open();yield return new WaitForSecondsRealtime(.35f);yield return new WaitForEndOfFrame();
        Picture("pet-radial");
        bool ok=true;
        foreach(string group in new[]{"actions","items"}) {
            var entry=circle.GetButtonWithId("yyb-"+group);
            var ink=entry ? entry.GetComponentInChildren<RawImage>() : null;
            bool hasArt=ink && ink.texture && ink.texture.name=="YYB menu/radial-"+group;
            ok&=hasArt;Debug.Log("[YYB icon menu] wheel "+group+"="+hasArt);
        }
        circle.Close();
        yield return Page("yyb-actions");
        foreach(string tab in new[]{"actors","steps","rest","games","items"}) {
            bool picked=Click("tab-"+tab);yield return new WaitForEndOfFrame();
            var board=GameObject.Find("YYB Action Panel");
            if(!board){Debug.LogError("[YYB icon menu] missing panel");yield break;}
            var choices=board.GetComponentsInChildren<Button>();
            bool allIcons=choices.All(b=>{
                var icon=b.transform.Find("Icon");
                var graphic=icon ? icon.GetComponent<RawImage>() : null;
                string id=b.name.StartsWith("tab-")?b.name.Substring(4):b.name;
                if(tab=="items" && (id=="guitar" || id=="leek" || id=="lightstick"))return graphic && graphic.enabled && graphic.texture is RenderTexture;
                return graphic && graphic.enabled && graphic.texture && graphic.texture.name=="YYB menu/"+id;
            });
            bool silent=board.GetComponentsInChildren<Text>().Length==0 && board.GetComponentsInChildren<TMPro.TMP_Text>().Length==0;
            bool marker=choices.Count(b=>b.name.StartsWith("tab-") && b.transform.Find("Selected"))==1 &&
                choices.Any(b=>b.name=="tab-"+tab && b.transform.Find("Selected"));
            int expected=tab=="actors"?17:tab=="steps"?12:tab=="rest" || tab=="games"?8:9;
            bool pass=picked && silent && allIcons && marker && choices.Length==expected;
            ok&=pass;
            Debug.Log("[YYB icon menu] page "+tab+" controls="+choices.Length+" artwork="+allIcons+" wordless="+silent+" selected="+marker+" pass="+pass);
            var canvas=board.GetComponentInParent<Canvas>().rootCanvas;
            var cam=canvas.renderMode==RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var corners=new Vector3[4];((RectTransform)board.transform).GetWorldCorners(corners);
            var lowerLeft=RectTransformUtility.WorldToScreenPoint(cam,corners[0]);
            var upperRight=RectTransformUtility.WorldToScreenPoint(cam,corners[2]);
            var capture=Rect.MinMaxRect(Mathf.Ceil(lowerLeft.x),Mathf.Ceil(lowerLeft.y),Mathf.Floor(upperRight.x),Mathf.Floor(upperRight.y));
            if(capture.xMin>=0 && capture.yMin>=0 && capture.xMax<=Screen.width && capture.yMax<=Screen.height)
                MenuProbe.FramePicture("pet-icon-"+tab,capture);
        }
        bool took=Click("lightstick");yield return Page("yyb-items");
        var panel=GameObject.Find("YYB Action Panel");
        var selected=panel?panel.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name=="lightstick"):null;
        bool held=PetActions.Current.Held=="lightstick" && selected && selected.transform.Find("Selected");
        bool returned=Click("putback") && PetActions.Current.Held=="";
        bool closed=Click("close") && !GameObject.Find("YYB Action Panel");
        Debug.Log("[YYB icon menu] held="+held+" putback="+returned+" closed="+closed+" pass="+(ok && took && held && returned && closed));
    }
    public static IEnumerator Run(Xamin.CircleSelector circle,AvatarDanceHandler player,Vrm10Instance vrm,Button song)
    {
        radial=circle;radial.Open();yield return new WaitForSecondsRealtime(.4f);yield return new WaitForEndOfFrame();
        Picture("pet-radial");radial.Close();
        if(!radial.GetButtonWithId("yyb-actions") || !radial.GetButtonWithId("yyb-items"))yield break;
        var actor=PetActions.Current.Actor;var raw=vrm.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.sharedMesh.blendShapeCount>1);
        foreach(string id in new[]{"stroke","wave","wink","nod","curious","shy","cheer","idle","welcome","welcome","welcome","bye","step1","step2","step3","step4","step5"}) {
            yield return Page("yyb-actions");if(id=="stroke")Picture("pet-actions");
            if(id.StartsWith("step")) {
                Click("tab-steps");yield return new WaitForEndOfFrame();
                if(id=="step1")Picture("pet-dance-options");
            }
            bool picked=Click(id);yield return new WaitForSecondsRealtime(id.StartsWith("step")?.85f:.44f);yield return new WaitForEndOfFrame();
            float shape=0;for(int j=0;j<raw.sharedMesh.blendShapeCount;j++)shape=Mathf.Max(shape,raw.GetBlendShapeWeight(j));
            var clip=actor.GetCurrentAnimatorClipInfo(0);
            var clips=string.Join("/",clip.Where(c=>c.clip).Select(c=>c.clip.name).ToArray());
            Debug.Log(string.Format(CultureInfo.InvariantCulture,"[YYB solo] {0} button={1} active={2} music={3} face={4:F1} step={5} clips={6}",id,picked,PetActions.Current.Active,player.audioSource.isPlaying,shape,actor.GetFloat(Animator.StringToHash("DanceIndex")),clips));
        }
        yield return new WaitForSecondsRealtime(6.15f);
        Debug.Log("[YYB action test] returns to idle="+(PetActions.Current.Active=="" && !actor.GetBool("isDancing")));
        foreach(string id in new[]{"leek","guitar","lightstick"}) {
            yield return Page("yyb-items");
            if(id=="leek")Picture("pet-items");
            bool got=Click(id);yield return new WaitForEndOfFrame();
            yield return Page("yyb-items");
            string held=PetActions.Current.Held;bool given=Click("give");
            yield return new WaitForSecondsRealtime(.63f);yield return new WaitForEndOfFrame();
            var prop=GameObject.Find("YYB gift "+id);var hand=vrm.Humanoid.GetBoneTransform(HumanBodyBones.RightHand);
            var anchor=!prop?Vector3.zero:id=="guitar"?prop.transform.TransformPoint(new Vector3(-.067f,.026f,-.07f)):prop.transform.position;
            var d=prop ? Vector3.Distance(hand.position,anchor) : 999;
            Debug.Log(string.Format(CultureInfo.InvariantCulture,"[YYB gift] {0} picked={1} held={2} given={3} active={4} hand={5:F3}",id,got,held,given,prop && prop.activeInHierarchy,d));
            if(id=="guitar")Picture("pet-guitar");
        }
        yield return Page("yyb-actions");Click("stop");yield return null;
        Debug.Log("[YYB action test] stop clears gift="+(!GameObject.Find("YYB gift lightstick") && PetActions.Current.Active==""));
        yield return Page("yyb-actions");Click("tab-steps");Click("step2");yield return new WaitForSecondsRealtime(.45f);
        song.onClick.Invoke();yield return new WaitForSecondsRealtime(2.5f);
        Debug.Log("[YYB action test] song supersedes action="+(player.audioSource.isPlaying && PetActions.Current.Active==""));
        yield return Page("yyb-actions");Click("wink");
        float start=Time.realtimeSinceStartup;while(PetActions.Current.Active!="wink" && Time.realtimeSinceStartup-start<5)yield return null;
        Debug.Log("[YYB action test] action supersedes song="+(PetActions.Current.Active=="wink" && !player.audioSource.isPlaying));
        yield return new WaitForSecondsRealtime(1.8f);
    }
    public static IEnumerator Chat()
    {
        if(!radial){
            var owner=UnityEngine.Object.FindObjectsByType<MenuActions>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)
                .FirstOrDefault(c=>c.enabled && c.radialMenuObject && c.radialMenuObject.activeInHierarchy);
            if(owner)radial=owner.radialMenuObject.GetComponent<Xamin.CircleSelector>();
        }
        if(!radial){Debug.LogError("[YYB chat test] no radial");yield break;}
        Xamin.Button entry=null;
        for(int attempt=0;attempt<3 && !entry;attempt++){
            radial.Open();
            float until=Time.realtimeSinceStartup+1.5f;
            while(!entry && Time.realtimeSinceStartup<until){
                var buttons=radial.transform.Find("Buttons");
                if(buttons)entry=buttons.GetComponentsInChildren<Xamin.Button>()
                    .FirstOrDefault(b=>(b.id+" "+(b.image ? b.image.name : "")).ToLowerInvariant().Contains("chat"));
                if(!entry)yield return null;
            }
            if(!entry){radial.Close();yield return new WaitForSecondsRealtime(.2f);}
        }
        if(!entry){Debug.LogWarning("[YYB chat test] no chat segment in "+string.Join(",",radial.transform.Find("Buttons").GetComponentsInChildren<Xamin.Button>(true).Select(b=>b.id)));yield break;}
        entry.ExecuteAction();radial.Close();
        yield return new WaitForSecondsRealtime(.5f);
        var bot=UnityEngine.Object.FindObjectsByType<ChatBot>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).FirstOrDefault(b=>b.enabled && b.llmCharacter);
        var llm=UnityEngine.Object.FindObjectsByType<LLM>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).FirstOrDefault();
        if(!bot || !llm || bot.llmCharacter.remote || llm.remote){Debug.LogWarning("[YYB chat test] missing local panel/model");yield break;}
        var character=bot.llmCharacter;
        int limit=character.numPredict;string save=character.save;var history=character.chat;
        try {
            float start=Time.realtimeSinceStartup;while(!llm.started && !llm.failed && Time.realtimeSinceStartup-start<95)yield return null;
            if(!llm.started || llm.failed){Debug.LogError("[YYB chat test] failed to initialize local backend");yield break;}
            var ready=typeof(ChatBot).GetField("warmUpDone",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            start=Time.realtimeSinceStartup;while(!(bool)ready.GetValue(bot) && Time.realtimeSinceStartup-start<40)yield return null;
            var field=bot.inputContainer.GetComponentInChildren<InputField>();
            if(!field){Debug.LogError("[YYB chat test] input missing");yield break;}
            int enabledFrames=0;
            for(int i=0;i<12;i++){yield return new WaitForEndOfFrame();if(field.interactable && field.gameObject.activeInHierarchy)enabledFrames++;}
            var canvas=field.GetComponentInParent<Canvas>().rootCanvas;
            var uiCamera=canvas.renderMode==RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera ? canvas.worldCamera : Camera.main;
            var corners=new Vector3[4];((RectTransform)field.transform).GetWorldCorners(corners);
            var vis=new DanceViewport().VisibleRect();
            bool within=corners.All(c=>vis.Contains(RectTransformUtility.WorldToScreenPoint(uiCamera,c)));
            Debug.Log("[YYB chat test] input ready="+(enabledFrames==12 && (bool)ready.GetValue(bot))+" enabledFrames="+enabledFrames+
                " onScreen="+within);
            Debug.Log("[YYB chat bounds] canvas="+canvas.renderMode+" visible="+vis+" input="+
                RectTransformUtility.WorldToScreenPoint(uiCamera,corners[0])+" .. "+RectTransformUtility.WorldToScreenPoint(uiCamera,corners[2]));
            if(enabledFrames!=12)yield break;
            // Native Return-key listener with an isolated in-memory conversation, without reading or saving user messages.
            character.save="";character.chat=new System.Collections.Generic.List<ChatMessage>();
            character.ClearChat();character.numPredict=18;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-persona-test")>=0){
                yield return PersonaProbe.Run(bot,field);yield break;
            }
            var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
            var bubbles=(System.Collections.IList)typeof(ChatBot).GetField("chatBubbles",flags).GetValue(bot);
            var blocked=typeof(ChatBot).GetField("blockInput",flags);
            int before=bubbles.Count;
            bool spokenTest=Array.IndexOf(Environment.GetCommandLineArgs(),"--yyb-chat-voice-test")>=0;
            if(spokenTest)character.numPredict=140;
            yield return ChatVoiceProbe.WriteAndSend(field,spokenTest?"我们给这次小演出起个名字吧，只说一个名字。":"你好",false);
            start=Time.realtimeSinceStartup;
            while((bubbles.Count<before+2 || (bool)blocked.GetValue(bot)) && Time.realtimeSinceStartup-start<80)yield return null;
            object reply=bubbles.Count>=before+2 ? bubbles[bubbles.Count-1] : null;
            var response=reply==null ? "" : (string)reply.GetType().GetMethod("GetText").Invoke(reply,null);
            bool ok=!string.IsNullOrWhiteSpace(response) && !(bool)blocked.GetValue(bot);
            Debug.Log("[YYB chat test] local reply="+ok+" characters="+response.Trim().Length+" Chinese="+response.Any(c=>c>=0x3400 && c<=0x9fff));
            if(!ok)yield break;
            if(spokenTest){
                var label=GameObject.Find("YYB speech text");var speaker=GameObject.Find("YYB chat speaker");
                var audio=speaker?speaker.GetComponent<AudioSource>():null;
                bool captionOnly=label && audio && !audio.isPlaying && response.Contains(label.GetComponent<Text>().text);
                Debug.Log("[YYB speech test] unmatched native reply keeps its caption without substitute voice="+captionOnly);
                PetSpeech.NewTurn();
                var sample=new object();PetSpeech.Expect(sample);PetSpeech.Stream(sample,"你好呀。【JP】こんにちは！");
                PetSpeech.Finish(sample,character);yield return new WaitForEndOfFrame();
                label=GameObject.Find("YYB speech text");
                Debug.Log("[YYB speech test] matching chat reply uses original Miku clip="+(label && label.GetComponent<Text>().text=="你好呀。" && audio && audio.isPlaying && audio.clip==PetAudio.Recorded("v03")));
            }
            entry.ExecuteAction();yield return null;entry.ExecuteAction();yield return new WaitForSecondsRealtime(.4f);
            before=bubbles.Count;
            yield return ChatVoiceProbe.WriteAndSend(field,"再见。",true);
            start=Time.realtimeSinceStartup;
            while((bubbles.Count<before+2 || (bool)blocked.GetValue(bot)) && Time.realtimeSinceStartup-start<45)yield return null;
            Debug.Log("[YYB chat test] reopened Return reply="+(bubbles.Count==before+2 && !(bool)blocked.GetValue(bot)));
        } finally {character.numPredict=limit;character.chat=history;character.save=save;if(entry)entry.ExecuteAction();}
    }
}
