using System;
using System.Collections.Generic;
using UnityEngine;

enum PadState { Select, Playing, Paused, Result }
sealed class DanceChart
{
    internal struct Note { public float Time; public int Lane; public byte Judged; }
    // Each bar has eight half-beat subdivisions. A and B are simultaneous outer or inner steps.
    static readonly string[][] easy={
        new[]{"L...R...","D...U...","L.R.D...","U...R...","D...L...","U.R.L...","R...D.U.","L.D.R..."},
        new[]{"D...U...","L.R.D...","U...L...","D.R.U...","L...R...","D.U.L...","R.L.U...","D...R..."}};
    static readonly string[][] hard={
        new[]{"L.D.R.U.","R.UDL.R.","D.LR..U.","A...D.U.","U.R.LD.R","D.U.R.L.","LR..D.UB","R.D.L.A."},
        new[]{"D.L.U.R.","LRD.U.L.","U.R.DL.R","B...R.L.","R.UDL.D.","L.R.D.UR","D.L.R.B.","U.R.L.A."}};
    public readonly Note[] Notes;
    public readonly float Beat,Start,End;
    public int First,Combo,Best,Perfect,Good,Miss,Points;
    public string Judgment="";
    public float JudgedAt=-10;
    public DanceChart(int track,bool expert){
        Beat=60f/(track==0?160:154);
        Start=(track==0?.255f:.205f)+(track==0?48:64)*Beat;
        var patterns=(expert?hard:easy)[track];
        var notes=new List<Note>();
        for(int bar=0;bar<24;bar++){
            int phrase=bar/8;
            string pattern=patterns[(bar+(phrase==1?4:0))%8];
            for(int slot=0;slot<8;slot++){
                char mark=pattern[slot];float t=Start+(4*bar+.5f*slot)*Beat;
                for(int lane=0;lane<4;lane++){
                    bool chord=(mark=='A' && (lane==0 || lane==3)) || (mark=='B' && (lane==1 || lane==2));
                    if(mark!="LDUR"[lane] && !chord)continue;
                    int mapped=phrase==1?3-lane:lane;
                    notes.Add(new Note{Time=t,Lane=mapped});
                }
            }
        }
        Notes=notes.ToArray();End=Start+96*Beat;
    }
    void Advance(){while(First<Notes.Length && Notes[First].Judged!=0)First++;}
    public void Elapse(float t){
        while(First<Notes.Length && Notes[First].Time<t-.145f){
            Notes[First].Judged=3;Miss++;Combo=0;Judgment="错过";JudgedAt=t;Advance();
        }
    }
    public void Press(int lane,float t){
        Elapse(t);int best=-1;float nearest=.1451f;
        for(int i=First;i<Notes.Length && Notes[i].Time<=t+.145f;i++){
            float d=Mathf.Abs(t-Notes[i].Time);
            if(Notes[i].Judged==0 && Notes[i].Lane==lane && d<nearest){best=i;nearest=d;}
        }
        if(best<0)return;
        bool exact=nearest<=.067f;
        Notes[best].Judged=(byte)(exact?1:2);if(exact)Perfect++;else Good++;
        Points+=exact?1000:600;Combo++;Best=Math.Max(Best,Combo);
        Judgment=exact?"精准":"命中";JudgedAt=t;Advance();
    }
}
sealed class PetDancePad
{
    internal static readonly string[] Names=TrialMedia.PadNames;
    static readonly string[] tracks=TrialMedia.PadTracks;
    static readonly KeyCode[] keys={KeyCode.LeftArrow,KeyCode.DownArrow,KeyCode.UpArrow,KeyCode.RightArrow};
    readonly AudioSource source;
    public bool Open {get;private set;}
    public bool Expert {get;private set;}
    public int Song {get;private set;}
    public PadState State {get;private set;}
    public DanceChart Chart {get;private set;}
    public float Clock {get;private set;}
    public readonly float[] Flash={-10,-10,-10,-10};
    public PetDancePad(Animator actor){source=actor.gameObject.AddComponent<AudioSource>();source.playOnAwake=false;source.loop=false;source.spatialBlend=0;}
    public bool Ready {get{return Song<tracks.Length && NativeSongs.AudioFor("yyb:"+tracks[Song]);}}
    public void Enter(){Open=true;Select(Song,Expert);}
    public void Close(){if(!Open)return;source.Stop();source.clip=null;State=PadState.Select;Open=false;}
    public void Select(int song,bool expert){
        source.Stop();Song=song;Expert=expert;Chart=new DanceChart(Song,Expert);Clock=Chart.Start-4*Chart.Beat;State=PadState.Select;
        for(int i=0;i<4;i++)Flash[i]=-10;
    }
    public void Play(){
        if(tracks.Length==0)return;
        if(State==PadState.Paused){source.time=Clock;source.Play();State=PadState.Playing;return;}
        var clip=NativeSongs.AudioFor("yyb:"+tracks[Song]);if(!Open || !clip)return;
        Select(Song,Expert);source.clip=clip;
        var settings=SaveLoadHandler.Instance;
        source.volume=settings!=null && settings.data!=null?Mathf.Clamp01(settings.data.petVolume)*.85f:.75f;
        source.time=Clock;source.Play();State=PadState.Playing;
    }
    public void Pause(){if(State==PadState.Playing){Clock=source.time;source.Pause();State=PadState.Paused;}}
    public void Tick(){
        if(State!=PadState.Playing)return;
        Clock=source.time;Chart.Elapse(Clock);
        if(Clock>=Chart.End){source.Stop();State=PadState.Result;}
    }
    public void Keyboard(){
        if(State!=PadState.Playing || PetActions.ShortcutModifier)return;
        for(int i=0;i<keys.Length;i++)if(Input.GetKeyDown(keys[i]))Press(i);
    }
    internal void Press(int lane){
        if(State!=PadState.Playing)return;
        Flash[lane]=Time.unscaledTime;Chart.Press(lane,source.time);
    }
    public bool DanceTime(out string track,out float time){
        track=Song<tracks.Length?tracks[Song]:null;time=State==PadState.Playing?source.time:Clock;
        return Open && (State==PadState.Playing || State==PadState.Paused);
    }
}
