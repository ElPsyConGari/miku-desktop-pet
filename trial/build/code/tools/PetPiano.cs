using System;
using System.Collections;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

enum PianoMode { Practice, Performance, Free }

sealed class PianoScore
{
    public string title="";
    public float bpm=0;
    // Absolute attack and duration in milliseconds, followed by concert MIDI pitch.
    public int[][] notes=null;
    public int[] sections=null;
    public string[] names=null;
}

sealed class PetPiano
{
    public const int Low=48,High=88;
    public const float Window=.16f;
    public const string Letters="ASDFGHJ";
    static readonly int[] degrees={0,2,4,5,7,9,11};
    static readonly int[] pitchLanes={0,0,1,1,2,3,3,4,4,5,5,6};
    static readonly int[] roots={60,66,72,78,84};
    static readonly string[] recordings={"c4","fs4","c5","fs5","c6"};
    readonly AudioClip[] samples=new AudioClip[5];
    readonly AudioClip[] tines=new AudioClip[High-Low+1];
    readonly AudioSource[] ringing=new AudioSource[24];
    readonly AudioSource[] voices=new AudioSource[High-Low+1];
    readonly byte[] held=new byte[High-Low+1];
    readonly float[] release=new float[High-Low+1];
    readonly int[] physical=new int[Letters.Length];
    readonly Transform root;
    readonly AudioSource backing;
    readonly MonoBehaviour host;
    AudioClip accompaniment;
    byte[] judged;
    bool loaded,loading,closingPhrase;
    int pointer=-1,pointerLane=-1,first,nextHammer;
    public int Octave {get;private set;}=4;
    public bool Sharps {get;private set;}
    public bool MusicBox {get;private set;}=true;
    float clock,startTime,lastTouch=-10,ending=-10,expectedStart,backingStarted,velocity;
    public bool Open {get;private set;}
    public bool Ready {get{return loaded || Error!="";}}
    public bool ConcertReady {get{return accompaniment;}}
    public bool HasScore {get{return Score!=null && Score.notes.Length>0;}}
    public bool Done {get;private set;}
    public bool Paused {get;private set;}
    public bool Tracing {get;private set;}
    public int Next {get;private set;}
    public int Hits {get;private set;}
    public int Combo {get;private set;}
    public int Section {get;private set;}
    public int StartIndex {get{return first;}}
    public string Error {get;private set;}
    public PianoMode Mode {get;private set;}
    public PianoScore Score {get;private set;}
    public float Now {get{return clock;}}
    public float Beat {get{return Score!=null && Score.bpm>0?60/Score.bpm:.45f;}}
    public int Target {get{return Open && Ready && Score!=null && Mode!=PianoMode.Free && Next<Score.notes.Length ? Score.notes[Next][2]:-1;}}
    public bool Waving {get{return Open && !Paused && (Done?Time.unscaledTime-ending<1.25f:Mode==PianoMode.Performance || Time.unscaledTime-lastTouch<1.5f);}}
    public float Nod {get{return Waving?1.7f*Mathf.Sin(6.28318f*clock/Beat):0;}}
    public PetPiano(Animator actor,MonoBehaviour host){
        this.host=host;Error="";root=actor.transform;
        backing=Source("YYB piano accompaniment");
        ClearKeys();
    }
    AudioSource Source(string name){
        var go=new GameObject(name);go.transform.SetParent(root,false);
        var source=go.AddComponent<AudioSource>();source.playOnAwake=false;return source;
    }
    public static int Lane(int midi){return pitchLanes[midi%12];}
    public int FreePitch(int lane,bool raised=false){
        int step=degrees[lane];
        if((raised || Sharps) && step!=4 && step!=11)step++;
        int pitch=12*(Octave+1)+step;
        return pitch<=High?pitch:-1;
    }
    public void ChangeOctave(int direction){Octave=Mathf.Clamp(Octave+direction,3,6);}
    public void ToggleSharps(){Sharps=!Sharps;}
    public void SetMusicBox(bool selected){
        if(MusicBox==selected)return;
        ClearKeys();MusicBox=selected;
    }
    public bool LaneHeld(int lane){return physical[lane]>=0 || pointerLane==lane;}
    public void Prepare(){
        if(loading || loaded)return;
        loading=true;Error="";host.StartCoroutine(Load());
    }
    IEnumerator Load(){
        string dir=Path.Combine(Application.streamingAssetsPath,"YYBPiano");
        try {
            string scorePath=Path.Combine(TrialMedia.Folder("YYBPiano"),"patchwork.json");
            var score=File.Exists(scorePath) ? JsonConvert.DeserializeObject<PianoScore>(File.ReadAllText(scorePath))
                : new PianoScore{title="自由弹奏",bpm=120,notes=new int[0][],sections=new[]{0},names=new[]{"自由弹奏"}};
            if(score==null || score.notes==null || score.sections==null || score.sections.Length==0 || score.bpm<=0)
                throw new InvalidDataException("谱面为空");
            foreach(var n in score.notes)if(n.Length!=3 || n[2]<Low || n[2]>High)throw new InvalidDataException("琴键超出音域");
            Score=score;judged=new byte[score.notes.Length];
        } catch(Exception e){Error="曲谱未能载入";Debug.LogWarning("[YYB piano load] "+e.Message);}
        if(Error!=""){loading=false;yield break;}
        for(int i=0;i<samples.Length+tines.Length+(HasScore?1:0);i++){
            bool piano=i<samples.Length;
            int tine=i-samples.Length;
            bool box=tine>=0 && tine<tines.Length;
            string name=piano?recordings[i]:box?"music-box/"+(Low+tine):"patchwork";
            var uri=new Uri(Path.Combine(piano || box ? dir : TrialMedia.Folder("YYBPiano"),name+(piano?".mp3":".wav"))).AbsoluteUri;
            using(var req=UnityWebRequestMultimedia.GetAudioClip(uri,piano?AudioType.MPEG:AudioType.WAV)){
                yield return req.SendWebRequest();
                AudioClip clip=req.result==UnityWebRequest.Result.Success?DownloadHandlerAudioClip.GetContent(req):null;
                if(!clip || clip.samples<=0){Error="乐器音频未能载入";Debug.LogWarning("[YYB piano load] "+name+" "+req.error);break;}
                clip.name="YYB piano/"+name;
                if(piano)samples[i]=clip;
                else if(box){clip.name="YYB music box/"+(Low+tine);tines[tine]=clip;}
                else accompaniment=clip;
            }
        }
        loading=false;loaded=Error=="";
        if(loaded){
            if(Open)Begin(PianoMode.Practice,0);
            Debug.Log("[YYB piano assets] notes="+Score.notes.Length+" phrases="+Score.sections.Length+" backing="+(accompaniment?accompaniment.length:0));
        }
    }
    public void Enter(){
        Open=true;Mode=PianoMode.Practice;Done=false;startTime=Time.unscaledTime;
        if(loaded)Begin(Mode,0);else Prepare();
    }
    public void Close(){
        if(!Open)return;
        Open=false;Paused=false;Done=false;StopSound();
    }
    void ClearKeys(){
        Tracing=false;pointer=pointerLane=-1;
        for(int i=0;i<physical.Length;i++)physical[i]=-1;
        for(int i=0;i<held.Length;i++){held[i]=0;release[i]=-1;if(voices[i])voices[i].Stop();}
        foreach(var source in ringing)if(source)source.Stop();
    }
    void StopSound(){backing.Stop();ClearKeys();}
    public void Begin(PianoMode mode,int section){
        if(!HasScore)mode=PianoMode.Free;
        if(!Open || !loaded || mode==PianoMode.Performance && !ConcertReady)return;
        StopSound();Mode=mode;Section=Mathf.Clamp(section,0,Score.sections.Length-1);
        first=Next=Score.sections[Section];Array.Clear(judged,0,judged.Length);
        Hits=Combo=0;Done=Paused=closingPhrase=false;ending=lastTouch=-10;startTime=Time.unscaledTime;
        var settings=SaveLoadHandler.Instance;
        velocity=(settings!=null && settings.data!=null?Mathf.Clamp01(settings.data.petVolume):1);
        clock=mode==PianoMode.Free?0:TimeOf(Next);
        if(mode==PianoMode.Performance){
            expectedStart=Section==0?0:Mathf.Max(0,clock-2.15f);clock=expectedStart;
            backing.clip=accompaniment;backing.volume=velocity*.62f;backing.time=clock;backing.Play();backingStarted=Time.unscaledTime;
        }
    }
    public float TimeOf(int index){return Score.notes[index][0]*.001f;}
    public bool Held(int pitch){return held[pitch-Low]!=0;}
    public void Keyboard(){
        if(!Open || !loaded || Paused)return;
        bool mod=Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        bool shortcut=Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
        for(int i=0;i<Letters.Length;i++){
            KeyCode key=(KeyCode)(Letters[i]-'A'+(int)KeyCode.A);
            if(!shortcut && physical[i]<0 && Input.GetKeyDown(key)){
                physical[i]=PressLane(i,1,mod);
            }
            if(physical[i]>=0 && Input.GetKeyUp(key)){Up(physical[i],1);physical[i]=-1;}
        }
        if(Input.GetMouseButtonUp(0) && Tracing)PointerUp();
    }
    public void PointerDown(int lane){
        if(!Open || !loaded || Paused)return;
        Tracing=true;PointerOver(lane);
    }
    public void PointerOver(int lane){
        if(!Tracing || pointerLane==lane)return;
        if(pointer>=0)Up(pointer,2);
        pointer=PressLane(lane,2,false);pointerLane=pointer>=0?lane:-1;
    }
    public void PointerOut(int lane){if(Tracing && pointerLane==lane){Up(pointer,2);pointer=pointerLane=-1;}}
    public void PointerUp(){if(pointer>=0)Up(pointer,2);pointer=pointerLane=-1;Tracing=false;}
    int Match(int lane){
        if(Done || Mode==PianoMode.Free || Next>=Score.notes.Length)return -1;
        if(Mode==PianoMode.Practice)return Lane(Target)==lane?Next:-1;
        float now=backing.time,best=Window;int hit=-1;
        for(int i=Next;i<Score.notes.Length && TimeOf(i)<=now+Window;i++){
            float gap=Mathf.Abs(now-TimeOf(i));
            if(judged[i]==0 && Lane(Score.notes[i][2])==lane && gap<=Window && (hit<0 || gap<best)){hit=i;best=gap;}
        }
        return hit;
    }
    int NearbyPitch(int lane){
        int near=Target>=0?Target:60;
        int pitch=near-near%12+degrees[lane];
        if(pitch>near+6)pitch-=12;
        if(pitch<near-6)pitch+=12;
        if(pitch<Low)pitch+=12;
        if(pitch>High)pitch-=12;
        return pitch;
    }
    int PressLane(int lane,byte source,bool raised){
        int hit=Match(lane);
        int midi=Mode==PianoMode.Free?FreePitch(lane,raised):hit>=0?Score.notes[hit][2]:NearbyPitch(lane);
        if(midi<0)return -1;
        int v=midi-Low;bool strike=held[v]==0;held[v]|=source;
        if(!strike)return midi;
        if(MusicBox){
            var speaker=ringing[nextHammer];
            if(!speaker)speaker=ringing[nextHammer]=Source("YYB music box hammer "+nextHammer);
            nextHammer=(nextHammer+1)%ringing.Length;
            speaker.clip=tines[v];speaker.pitch=1;speaker.volume=velocity*.82f;speaker.Play();
        }else PlayPiano(midi);
        lastTouch=Time.unscaledTime;
        if(hit>=0){
            if(Mode==PianoMode.Practice)clock=TimeOf(hit);
            judged[hit]=1;Hits++;Combo++;Advance();
        }else if(Mode==PianoMode.Performance)Combo=0;
        return midi;
    }
    void PlayPiano(int midi){
        int v=midi-Low;
        if(!voices[v])voices[v]=Source("YYB piano note "+midi);
        int nearest=0;
        for(int i=1;i<roots.Length;i++)if(Math.Abs(roots[i]-midi)<Math.Abs(roots[nearest]-midi))nearest=i;
        var speaker=voices[v];speaker.clip=samples[nearest];speaker.pitch=Mathf.Pow(2,(midi-roots[nearest])/12f);
        speaker.volume=velocity*.83f;speaker.Play();release[v]=-1;
    }
    void Up(int midi,byte source){
        int i=midi-Low;held[i]&=(byte)~source;
        if(!MusicBox && held[i]==0 && release[i]<0)release[i]=Time.unscaledTime;
    }
    void Advance(){
        while(Next<judged.Length && judged[Next]!=0)Next++;
        while(Section+1<Score.sections.Length && Next>=Score.sections[Section+1])Section++;
        if(Next>=judged.Length && Mode==PianoMode.Practice)Finish();
    }
    void Finish(){if(!Done){Done=true;ending=Time.unscaledTime;}}
    public void FocusLost(){
        if(!Open)return;
        ClearKeys();
        if(Mode==PianoMode.Performance && !Done && backing.isPlaying){clock=backing.time;backing.Pause();Paused=true;}
    }
    public void Resume(){
        if(!Open || !Paused)return;
        Paused=false;backing.time=clock;backing.Play();backingStarted=Time.unscaledTime;expectedStart=clock;
    }
    public void Tick(){
        if(!Open || !loaded)return;
        for(int i=0;i<voices.Length;i++)if(release[i]>=0 && voices[i]){
            float fade=1-(Time.unscaledTime-release[i])/.13f;
            if(fade<=0){voices[i].Stop();release[i]=-1;}else voices[i].volume=velocity*.83f*fade*fade;
        }
        if(Paused || Done)return;
        if(Mode==PianoMode.Free){clock=Time.unscaledTime-startTime;return;}
        if(Mode==PianoMode.Practice){
            if(Next<judged.Length)clock=Mathf.Min(TimeOf(Next),clock+Time.unscaledDeltaTime);
            return;
        }
        if(backing.isPlaying){
            clock=backing.time;
            while(Next<judged.Length && TimeOf(Next)<clock-Window){
                judged[Next]=2;Combo=0;Advance();
            }
            if(Next>=judged.Length)closingPhrase=true;
        }else if(Time.unscaledTime-backingStarted>.4f){
            if(closingPhrase || clock>accompaniment.length-.6f)Finish();
            else{clock=Mathf.Max(expectedStart,clock);Paused=true;}
        }
    }
    public float WotaBeat {get{return Mode==PianoMode.Performance?clock/Beat:(Time.unscaledTime-startTime)/Beat;}}
}
