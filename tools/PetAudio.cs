using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

// All authored interaction playback in this portable build enters here. Music keeps its own source.
public static class PetAudio
{
    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    static readonly Dictionary<string, int> lastChoice = new Dictionary<string, int>();
    static readonly Dictionary<string, List<int>> remaining=new Dictionary<string,List<int>>();
    static readonly Dictionary<string, string[]> choices = new Dictionary<string, string[]> {
        {"pick", new[]{"v32","v07","v08","v14","v11","v37"}}, {"place", new[]{"v15","v05","v08","v50"}},
        {"face", new[]{"v08","v10","v42","v37"}}, {"hair",new[]{"v32","v13","v42"}},
        {"tie",new[]{"v05","v33","v08","v58"}}, {"head", new[]{"v08","v05","v06","v42","v50"}},
        {"hand", new[]{"v10","v08","v07","v37","v47"}},
        {"boundary", new[]{"v26","v28","v29","v30","v31","v53","v54"}},
        {"greet", new[]{"v03","v10","v37","v47","v21"}}, {"morning",new[]{"v01","v02","v59","v40"}},
        {"evening",new[]{"v04","v60"}}, {"night",new[]{"v41"}},
        {"idle", new[]{"v10","v13","v33","v34","v37","v58"}}, {"chibiIn",new[]{"v07","v08","v39","v42"}},
        {"stroke",new[]{"v08","v22","v05","v06","v42","v50","v52"}},{"wave",new[]{"v03","v09","v10","v47","v62"}},
        {"bye",new[]{"v17","v18","v19","v16","v56","v61"}},{"welcome",new[]{"v20","v21","v03","v38","v48","v55"}},
        {"wink",new[]{"v08","v23","v39","v42"}},{"nod",new[]{"v05","v06","v08","v50"}},
        {"curious",new[]{"v33","v23","v32","v37","v58"}},{"shy",new[]{"v08","v23","v27","v42","v44"}},
        {"cheer",new[]{"v07","v09","v10","v36","v39","v62"}},{"leek",new[]{"v07","v22","v05","v49","v50","v52"}},
        {"round-win",new[]{"v07","v08","v39","v42"}},{"round-loss",new[]{"v32","v24","v25","v43","v45","v57"}},
        {"round-draw",new[]{"v08","v33","v34","v37"}},{"guitar",new[]{"v36","v37","v39"}},
        {"lightstick",new[]{"v07","v09","v49","v62"}},{"chibiOut",new[]{"v15","v05","v42"}},
        {"food",new[]{"v05","v07","v06","v49","v50"}},{"thanks",new[]{"v35","v51"}},
        {"music-invite",new[]{"v36","v39"}},{"apology",new[]{"v11","v12"}},
        {"message",new[]{"notice"}}, {"clothes",new[]{"spark"}}, {"ui",new[]{"tap"}}
    };
    static readonly string[] toneKeys = {"open","close","tap","toggle","slide","drop","spark","notice","alarm"};
    static readonly bool testing = Array.IndexOf(Environment.GetCommandLineArgs(), "--yyb-gaze-test") >= 0;
    static bool loading, ready;
    static float speechUntil;
    static bool boundarySpeaking;
    static string lastSpokenKey;
    static AudioSource speakingSource;
    static readonly Dictionary<string,float> lastEvent = new Dictionary<string,float>();
    static Dictionary<string,string> captions;
    static readonly Dictionary<string,string> recordedJapanese=new Dictionary<string,string>();
    static readonly Dictionary<string,string> recordedChinese=new Dictionary<string,string>();
    static readonly Dictionary<string,string> additionalPaths=new Dictionary<string,string>();

    sealed class InteractionLine {
        public string id {get;set;}
        public string zh {get;set;}
        public string ja {get;set;}
        public string[] groups {get;set;}
    }
    static string Utterance(string text){
        if(string.IsNullOrWhiteSpace(text))return "";
        var value=new StringBuilder();
        foreach(char c in text){
            if(char.IsLetterOrDigit(c))value.Append(char.ToLowerInvariant(c));
            else if(c=='?' || c=='？')value.Append('?');
        }
        return value.ToString();
    }
    public static AudioClip ChatRecording(string zh,string jp){
        string id;
        var japanese=Utterance(jp);
        if(japanese.Length>0){
            if(!recordedJapanese.TryGetValue(japanese,out id))return null;
            var chinese=Utterance(zh);
            string chineseId;
            if(chinese.Length>0 && (!recordedChinese.TryGetValue(chinese,out chineseId) ||
               (chineseId!=id && Utterance(Caption(chineseId))!=Utterance(Caption(id)))))return null;
        }else if(!recordedChinese.TryGetValue(Utterance(zh),out id))return null;
        return Recorded(id);
    }
    static void AddLines(string catalog,string folder){
        var lines=JsonConvert.DeserializeObject<InteractionLine[]>(File.ReadAllText(catalog));
        foreach(var line in lines){
            if(string.IsNullOrEmpty(line.id) || string.IsNullOrWhiteSpace(line.zh) ||
               string.IsNullOrWhiteSpace(line.ja) || line.groups==null || captions.ContainsKey(line.id))continue;
            string wav=Path.Combine(folder,line.id+".wav");
            if(!File.Exists(wav))continue;
            captions.Add(line.id,line.zh);
            recordedJapanese[Utterance(line.ja)]=line.id;
            additionalPaths[line.id]=wav;
            foreach(var group in line.groups){
                string[] pool;
                if(!choices.TryGetValue(group,out pool) || Array.IndexOf(pool,line.id)>=0)continue;
                var expanded=new List<string>(pool){line.id};
                choices[group]=expanded.ToArray();
            }
        }
    }
    static void ReadLines(){
        if(captions!=null)return;
        var directory=Path.Combine(Application.streamingAssetsPath,"YYBAudio");
        captions=new Dictionary<string,string>();
        try{
            var originals=JsonConvert.DeserializeObject<Dictionary<string,string>>(File.ReadAllText(Path.Combine(directory,"字幕.json")));
            if(originals!=null)captions=originals;
            var japanese=JsonConvert.DeserializeObject<Dictionary<string,string>>(File.ReadAllText(Path.Combine(directory,"原音日语.json")));
            foreach(var item in japanese)recordedJapanese[Utterance(item.Value)]=item.Key;
            AddLines(Path.Combine(directory,"互动台词.json"),directory);
            AddLines(Path.Combine(directory,"初音NT台词.json"),Path.Combine(directory,"MIKUNT"));
            foreach(var item in captions)recordedChinese[Utterance(item.Value)]=item.Key;
            recordedChinese["你好"]="v03";recordedChinese["谢谢"]="v06";recordedChinese["早上好"]="v01";
            recordedChinese["晚安"]="v41";recordedChinese["不客气"]="v35";recordedChinese["欢迎回来"]="v20";
        }catch(Exception e){Debug.LogWarning("[YYB interaction lines] "+e.Message);}
    }
    internal static string Caption(string key){
        string text;return captions!=null && key!=null && captions.TryGetValue(key,out text)?text:null;
    }

    public static void Prepare(MonoBehaviour host)
    {
        ReadLines();
        PetSpeech.Prepare(host);
        if (!host || ready || loading) return;
        loading = true;
        host.StartCoroutine(Load());
    }

    static IEnumerator Load()
    {
        string directory = Path.Combine(Application.streamingAssetsPath,"YYBAudio");
        var keys = new List<string>(toneKeys);
        keys.AddRange(new[]{"guitar-c","guitar-f","guitar-g"});
        keys.AddRange(PetGuitar.ClipKeys);
        var voices=new SortedSet<string>(StringComparer.Ordinal);
        foreach(var options in choices.Values)
            foreach(var option in options)if(option.StartsWith("v",StringComparison.Ordinal))voices.Add(option);
        keys.AddRange(voices);
        foreach (var key in keys)
        {
            if (clips.ContainsKey(key)) continue;
            string file;
            if(!additionalPaths.TryGetValue(key,out file))file=Path.Combine(directory,key+".wav");
            string path = new Uri(file).AbsoluteUri;
            using (var request = UnityWebRequestMultimedia.GetAudioClip(path, AudioType.WAV))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success) {
                    Debug.LogWarning("[YYB audio] " + key + ": " + request.error); continue;
                }
                AudioClip clip = DownloadHandlerAudioClip.GetContent(request);
                if (clip && clip.samples > 0) { clip.name="YYB/"+key; clips[key]=clip; }
            }
        }
        ready = clips.Count == keys.Count;
        loading = false;
        Debug.Log("[YYB audio] loaded="+clips.Count+"/"+keys.Count);
        if (ready && testing) yield return CheckPlayback();
    }

    static IEnumerator CheckPlayback()
    {
        // Exercise real AudioSource playback at zero gain without playing a test sequence on the user's speakers.
        var obj = new GameObject("YYB audio check");
        var source = obj.AddComponent<AudioSource>();
        source.volume = 0;
        foreach (var group in new[]{"startup","pick","place","head","hand","boundary","greet","idle","chibiIn","chibiOut","food","open","close","tap","toggle","slide","drop","alarm","message","clothes","spark"}) {
            string[] pool;
            var clip=choices.TryGetValue(group,out pool) ? clips[pool[0]] : Choose(group);
            source.clip=clip; source.Play();
            yield return null;
            Debug.Log("[YYB audio test] " + group + "=" + (clip ? clip.name : "missing") + " playing="+source.isPlaying);
            source.Stop();
        }
        UnityEngine.Object.Destroy(obj);
    }

    public static string MenuGroup(MenuAudioHandler owner, List<AudioClip> original)
    {
        if (ReferenceEquals(original,owner.openMenuSounds)) return "open";
        if (ReferenceEquals(original,owner.closeMenuSounds)) return "close";
        if (ReferenceEquals(original,owner.toggleSounds)) return "toggle";
        if (ReferenceEquals(original,owner.sliderSounds)) return "slide";
        if (ReferenceEquals(original,owner.dropdownSounds)) return "drop";
        return "tap";
    }

    public static string RegionGroup(string name)
    {
        if (name == null) return "head";
        if (name.IndexOf("Intimate",StringComparison.OrdinalIgnoreCase)>=0) return "boundary";
        return name.IndexOf("Hand",StringComparison.OrdinalIgnoreCase)>=0 ? "hand" : "head";
    }
    public static string DragGroup(bool start) { return start ? "pick" : "place"; }
    public static string ChibiGroup(bool entering) { return entering ? "chibiIn" : "chibiOut"; }

    static AudioClip Choose(string group)
    {
        string key = group;
        if (group == "startup") {
            int hour=DateTime.Now.Hour;
            group = hour < 6 || hour >= 18 ? "evening" : hour < 11 ? "morning" : "greet";
        }
        string[] options;
        if (choices.TryGetValue(group,out options)) {
            List<int> bag;
            if(!remaining.TryGetValue(group,out bag))remaining[group]=bag=new List<int>();
            if(bag.Count==0)for(int i=0;i<options.Length;i++)bag.Add(i);
            int pick=UnityEngine.Random.Range(0,bag.Count),previous;
            if(!lastChoice.TryGetValue(group,out previous))previous=-1;
            for(int offset=0;offset<bag.Count;offset++){
                int next=(pick+offset)%bag.Count;
                if(options[bag[next]]==lastSpokenKey || bag[next]==previous)continue;
                pick=next;break;
            }
            int index=bag[pick];bag.RemoveAt(pick);
            lastChoice[group]=index;
            key=options[index];
        }
        AudioClip clip;
        return clips.TryGetValue(key,out clip) ? clip : null;
    }

    internal static AudioClip Recorded(string key){
        AudioClip clip;return clips.TryGetValue(key,out clip)?clip:null;
    }
    internal static bool PriorityVoice {get{return boundarySpeaking && Time.unscaledTime<speechUntil;}}
    internal static void YieldToChat(){
        if(speakingSource && Time.unscaledTime<speechUntil)speakingSource.Stop();
        speechUntil=0;boundarySpeaking=false;
    }

    static AudioClip Select(string group, AudioSource source)
    {
        float now=Time.unscaledTime;
        float last;
        float cooldown=group=="slide" ? .1f : group=="message" ? 1.5f : .07f;
        if(lastEvent.TryGetValue(group,out last) && now-last < cooldown) return null;
        if(group=="greet" && DeskDance.Active) return null;
        bool explicitReply=group=="boundary" || group=="head" || group=="face" || group=="hair" || group=="tie" || group=="hand" || group=="food" ||
            group=="pick" || group=="place" || group=="stroke" || group=="wave" || group=="bye" || group=="welcome" || group=="wink" ||
            group=="nod" || group=="curious" || group=="shy" || group=="cheer" || group=="leek" || group=="guitar" || group=="lightstick" ||
            group=="night" || group=="morning" || group=="evening" || group=="thanks" || group=="music-invite" || group=="apology" ||
            group.StartsWith("round-",StringComparison.Ordinal);
        if((choices.ContainsKey(group) && choices[group][0].StartsWith("v") || group=="startup") &&
            (DeskDance.Active || (now<speechUntil && (boundarySpeaking || !explicitReply))))return null;
        AudioClip clip=Choose(group);
        if(!clip) return null;
        if(clip.name.StartsWith("YYB/v",StringComparison.Ordinal)) {
            if(DeskDance.Active) return null;
            if(PetSpeech.ChatTalking){
                if(group!="boundary")return null;
                PetSpeech.NewTurn();
            }
            if(now<speechUntil) {
                if(!explicitReply) return null;
                if(speakingSource) speakingSource.Stop();
            }
            speakingSource=source;
            boundarySpeaking=group=="boundary";
            lastSpokenKey=clip.name.Substring(4);
            speechUntil=now+clip.length+.12f;
            PetSpeech.Recorded(lastSpokenKey,clip.length);
            if(testing)Debug.Log("[YYB reply] "+group+"="+clip.name);
        }
        lastEvent[group]=now;
        return clip;
    }

    public static void Play(AudioSource source, string group)
    {
        if (!source) return;
        var clip=Select(group,source);
        if(!clip) return;
        source.clip=clip; source.pitch=1; source.loop=false; source.Play();
    }
    public static void Shot(AudioSource source, AudioClip original, string group) { GainShot(source, original, 1, group); }
    public static void GainShot(AudioSource source, AudioClip original, float gain, string group)
    {
        if (!source || gain<=0) return;
        var clip=Select(group,source);
        if (!clip) return;
        source.pitch=1; source.PlayOneShot(clip,gain);
    }
    public static void Greet(AudioSource source) {Respond(source,"greet");}

    public static void Respond(AudioSource source,string group)
    {
        var settings=SaveLoadHandler.Instance;
        float volume=settings!=null && settings.data!=null ? settings.data.petVolume : 1;
        GainShot(source,null,volume*.8f,group);
    }
}
