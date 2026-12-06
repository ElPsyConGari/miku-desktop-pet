using UnityEngine;
using UnityEngine.UI;

public sealed partial class PetActionMenu
{
    const int PadWidth=474,PadHeight=332,PadX=14,PadTop=69,Column=55,Line=25,Travel=167;
    const float Approach=1.35f;
    static readonly Color[] laneColors={new Color32(115,231,222,255),new Color32(252,193,113,255),new Color32(240,161,196,255),new Color32(158,182,255,255)};
    readonly RawImage[] targets=new RawImage[4],notes=new RawImage[30];
    Button chooseSong,level,play,rewind;
    Text padStatus,padCombo,padPoints,padHint;
    RectTransform padField;
    void BeginPad(){owner.StartPad();if(!owner.Pad.Open)return;gamePage="pad";Show(tab);Place();}
    void ShowPad(){
        var g=owner.Pad;
        padField=Node("Dance lanes",content);SetRect(padField,PadX,PadTop,Column*4,236);
        Surface(padField,Plate(Column*4,236,12),new Color32(18,23,38,255),false);
        for(int i=0;i<4;i++){
            if(i>0){var divider=Node("Divider",padField);SetRect(divider,i*Column,8,1,218);Surface(divider,Plate(2,2,0),Rail,false);}
            var marker=Node("Target "+i,padField);SetRect(marker,i*Column+8,Line-19,39,38);
            targets[i]=Surface(marker,IconTexture("target-"+i),laneColors[i],false);
            string[] legend={"←","↓","↑","→"};PianoLabel(padField,"Key",legend[i],i*Column,206,Column,26,20,laneColors[i],TextAnchor.MiddleCenter);
        }
        var line=Node("Timing line",padField);SetRect(line,3,Line+23,Column*4-6,1);Surface(line,Plate(2,2,0),CurrentColor,false);
        for(int i=0;i<notes.Length;i++){var n=Node("Step "+i,padField);notes[i]=Surface(n,null,Color.white,false);n.gameObject.SetActive(false);}
        const int x=250,w=209;
        PianoLabel(content,"Pad title","四键跳舞机",x,60,w,34,24,Ivory,TextAnchor.MiddleLeft);
        chooseSong=PianoButton("pad-song","",x,103,w,32,()=>g.Select(1-g.Song,g.Expert));
        level=PianoButton("pad-level","",x,143,w,29,()=>g.Select(g.Song,!g.Expert));
        padCombo=PianoLabel(content,"Pad combo","",x,183,w,38,28,Mint,TextAnchor.MiddleLeft);
        padStatus=PianoLabel(content,"Pad timing","",x,222,w,27,16,Gold,TextAnchor.MiddleLeft);
        padPoints=PianoLabel(content,"Pad score","",x,248,w,26,14,Subtle,TextAnchor.MiddleLeft);
        play=PianoButton("pad-play","开始",x,279,129,37,()=>{if(g.State==PadState.Playing)g.Pause();else g.Play();});
        rewind=PianoButton("pad-retry","重来",x+137,279,72,37,()=>{g.Select(g.Song,g.Expert);g.Play();});
        padHint=PianoLabel(content,"Pad help","箭头重合时，按同向方向键",PadX,304,230,26,13,Subtle,TextAnchor.MiddleCenter);
        foreach(var b in content.GetComponentsInChildren<Button>()){var nav=b.navigation;nav.mode=Navigation.Mode.None;b.navigation=nav;}
        DrawPad();
    }
    void DrawPad(){
        var g=owner.Pad;var c=g.Chart;if(!padHint || c==null)return;
        if(PetDancePad.Names.Length==0){
            chooseSong.interactable=level.interactable=play.interactable=rewind.interactable=false;
            SetText(chooseSong.GetComponentInChildren<Text>(),"尚未导入曲包");
            SetText(padStatus,"请先导入五首曲包");
            return;
        }
        bool active=g.State==PadState.Playing,paused=g.State==PadState.Paused,done=g.State==PadState.Result,select=g.State==PadState.Select;
        chooseSong.interactable=level.interactable=select || done;
        SetText(chooseSong.GetComponentInChildren<Text>(),PetDancePad.Names[g.Song]+"  ›");
        SetText(level.GetComponentInChildren<Text>(),g.Expert?"进阶 · 双键  ›":"标准 · 单键  ›");
        SetText(play.GetComponentInChildren<Text>(),paused?"继续":active?"暂停":done?"再跳一次":g.Ready?"开始":"载入歌曲…");
        play.interactable=g.Ready;rewind.interactable=!select;
        SetText(padCombo,done?"最高连击  "+c.Best:"连击  "+c.Combo);
        SetText(padPoints,done?"精准 "+c.Perfect+"   命中 "+c.Good+"   错过 "+c.Miss:"得分  "+c.Points.ToString("N0"));
        int count=Mathf.CeilToInt((c.Start-g.Clock)/c.Beat);
        SetText(padStatus,paused?"已暂停":done?"完成  ·  "+c.Points.ToString("N0")+" 分":select?(g.Expert?"双色同拍时一起按":"先听四拍，再跟着箭头跳"):count>0?"准备   "+count:g.Clock-c.JudgedAt<.6f?c.Judgment:"");
        int used=0;
        for(int i=0;i<4;i++)targets[i].color=Time.unscaledTime-g.Flash[i]<.13f?Color.white:laneColors[i];
        if(!done){
            for(int i=c.First;i<c.Notes.Length && used<notes.Length;i++){
                var n=c.Notes[i];float dt=n.Time-g.Clock;
                if(dt>Approach)break;
                if(n.Judged!=0 || dt<-.145f)continue;
                var im=notes[used++];im.gameObject.SetActive(true);im.texture=IconTexture("arrow-"+n.Lane);im.color=laneColors[n.Lane];
                SetRect(im.rectTransform,n.Lane*Column+9,Line-18+dt*Travel/Approach,36,36);
            }
        }
        for(int i=used;i<notes.Length;i++)if(notes[i].gameObject.activeSelf)notes[i].gameObject.SetActive(false);
    }
}
