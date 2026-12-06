using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed partial class PetActionMenu
{
    const int PianoWidth=680,PianoHeight=352,KeyWidth=92,KeyTop=237,LaneTop=133;
    const int KeyboardLeft=18,LaneHeight=KeyTop-LaneTop;
    const float LookAhead=1.6f;
    static readonly Color Ivory=new Color32(232,239,235,255),InactiveKey=new Color32(63,75,87,255);
    static readonly Color Gold=new Color32(255,202,105,255),PaperInk=new Color32(27,46,57,255);
    static readonly Color Subtle=new Color32(171,192,199,255),NextTint=new Color32(111,238,202,255);
    static readonly string[] degrees={"1   Do","2   Re","3   Mi","4   Fa","5   Sol","6   La","7   Si"};
    static readonly string[] noteNames={"C","C♯","D","D♯","E","F","F♯","G","G♯","A","A♯","B"};
    readonly RawImage[] pianoKeys=new RawImage[PetPiano.Letters.Length];
    readonly Text[] pitches=new Text[PetPiano.Letters.Length];
    readonly RawImage[] falling=new RawImage[34];
    readonly Text[] fallingLabels=new Text[34];
    readonly Button[] modes=new Button[3];
    Text pianoTitle,sectionText,pianoHint,pianoScore;
    Button prevPhrase,nextPhrase,restart,accidentals,boxSound,pianoSound;
    RectTransform noteLane;
    bool hadPianoReady;
    int drawnRegister=-1;

    void BeginPiano(){
        owner.StartPiano();if(!owner.Piano.Open)return;
        gamePage="piano";Show(tab);Place();
    }
    void OnApplicationFocus(bool focused){if(!focused && owner!=null){if(owner.Piano.Open)owner.Piano.FocusLost();owner.Pad.Pause();}}
    static Text PianoLabel(Transform parent,string name,string value,int x,int y,int w,int h,int size,Color color,TextAnchor align){
        var node=Node(name,parent);SetRect(node,x,y,w,h);
        var text=node.gameObject.AddComponent<Text>();
        text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.fontSize=size;
        text.color=color;text.alignment=align;text.raycastTarget=false;text.text=value;return text;
    }
    Button PianoButton(string name,string caption,int x,int y,int w,int h,System.Action onClick){
        var node=Node(name,content);SetRect(node,x,y,w,h);
        var graphic=Surface(node,Plate(w,h,8),Color.white,true);
        var button=node.gameObject.AddComponent<Button>();button.targetGraphic=graphic;
        var colors=button.colors;colors.normalColor=Rail;colors.highlightedColor=Hover;colors.selectedColor=Hover;colors.pressedColor=Pressed;
        colors.disabledColor=new Color32(42,48,61,255);colors.fadeDuration=.06f;button.colors=colors;
        PianoLabel(node,"Label",caption,0,0,w,h,15,Color.white,TextAnchor.MiddleCenter);
        button.onClick.AddListener(()=>onClick());return button;
    }
    void ShowPiano(){
        var game=owner.Piano;
        pianoTitle=PianoLabel(content,"piano-title",TrialMedia.PianoTitle,16,53,208,38,25,Color.white,TextAnchor.MiddleLeft);
        boxSound=PianoButton("piano-box","八音盒",234,59,77,32,()=>game.SetMusicBox(true));
        pianoSound=PianoButton("piano-sound","钢琴",315,59,62,32,()=>game.SetMusicBox(false));
        string[] captions={"跟练","合奏","自由弹"};
        for(int i=0;i<modes.Length;i++){
            PianoMode mode=(PianoMode)i;
            modes[i]=PianoButton("piano-mode-"+i,captions[i],446+73*i,59,69,32,()=>{
                if(game.Mode!=mode || game.Done)game.Begin(mode,game.Section);
                DrawPiano();
            });
        }
        prevPhrase=PianoButton("piano-prev","‹",16,99,34,26,()=>ChangePianoRange(-1));
        sectionText=PianoLabel(content,"piano-section","",54,98,110,27,14,Subtle,TextAnchor.MiddleCenter);
        nextPhrase=PianoButton("piano-next","›",168,99,34,26,()=>ChangePianoRange(1));
        accidentals=PianoButton("piano-sharps","♯ 升半音",218,99,88,26,game.ToggleSharps);
        accidentals.gameObject.SetActive(false);
        pianoHint=PianoLabel(content,"piano-hint","",316,96,277,30,16,NextTint,TextAnchor.MiddleCenter);
        restart=PianoButton("piano-restart","重来",604,98,60,27,()=>{
            if(game.Paused)game.Resume();else game.Begin(game.Mode,game.Section);
        });
        int width=KeyWidth*PetPiano.Letters.Length;
        var bg=Node("Piano lanes",content);SetRect(bg,KeyboardLeft,LaneTop,width,LaneHeight);
        Surface(bg,Plate(8,8,0),new Color32(30,42,55,255),false);
        var kb=Node("Piano keys",content);SetRect(kb,KeyboardLeft,KeyTop,width,79);
        for(int i=0;i<PetPiano.Letters.Length;i++){
            Key(kb,i);
            if(i>0){
                var col=Node("Lane divider",bg);SetRect(col,i*KeyWidth,0,1,LaneHeight);
                Surface(col,Plate(2,2,0),new Color32(57,75,88,255),false);
            }
        }
        noteLane=Node("Piano falling notes",bg);SetRect(noteLane,0,0,width,LaneHeight);
        for(int i=0;i<falling.Length;i++){
            var n=Node("Note "+i,noteLane);falling[i]=Surface(n,Plate(20,20,4),NextTint,false);
            fallingLabels[i]=PianoLabel(n,"Letter","",0,0,22,15,11,PaperInk,TextAnchor.MiddleCenter);
            n.gameObject.SetActive(false);
        }
        var line=Node("Strike line",bg);SetRect(line,0,LaneHeight-2,width,2);
        Surface(line,Plate(2,2,0),new Color32(107,210,188,255),false);
        PianoLabel(content,"piano-mapping","按键盘中排的字母，或直接点琴键",18,320,450,26,13,Subtle,TextAnchor.MiddleLeft);
        pianoScore=PianoLabel(content,"piano-score","",474,320,190,26,13,Subtle,TextAnchor.MiddleRight);
        drawnRegister=-1;hadPianoReady=!game.Ready;DrawPiano();
    }
    void ChangePianoRange(int direction){
        var game=owner.Piano;
        if(game.Mode==PianoMode.Free)game.ChangeOctave(direction);
        else game.Begin(game.Mode,game.Section+direction);
    }
    void Key(Transform parent,int lane){
        string name=PetPiano.Letters[lane].ToString();
        int width=KeyWidth-4;
        var node=Node("piano-key-"+name,parent);SetRect(node,lane*KeyWidth+2,2,width,76);
        pianoKeys[lane]=Surface(node,Plate(width,76,9),Ivory,true);
        node.gameObject.AddComponent<DesktopPianoKey>().Bind(owner.Piano,lane);
        PianoLabel(node,"Keyboard letter",name,0,4,width,40,29,PaperInk,TextAnchor.MiddleCenter);
        pitches[lane]=PianoLabel(node,"Pitch",degrees[lane],0,44,width,22,13,PaperInk,TextAnchor.MiddleCenter);
        if(name=="F" || name=="J"){
            var ridge=Node("Home ridge",node);SetRect(ridge,(width-14)/2,68,14,2);
            Surface(ridge,Plate(14,2,1),new Color32(102,126,127,255),false);
        }
    }
    static void Highlight(Button button,bool selected){
        var colors=button.colors;Color normal=selected?CurrentColor:Rail;
        if(colors.normalColor==normal)return;
        colors.normalColor=normal;colors.selectedColor=selected?CurrentColor:Hover;button.colors=colors;
    }
    static void SetText(Text label,string value){if(label.text!=value)label.text=value;}
    void DrawPiano(){
        var g=owner.Piano;if(!pianoHint)return;
        bool ready=g.Ready && g.Error=="" && g.Score!=null;
        Highlight(boxSound,g.MusicBox);Highlight(pianoSound,!g.MusicBox);
        boxSound.interactable=pianoSound.interactable=ready;
        for(int i=0;i<modes.Length;i++){
            bool enabled=ready && (i==(int)PianoMode.Free || g.HasScore) && (i!=(int)PianoMode.Performance || g.ConcertReady);
            bool selected=i==(int)g.Mode;var btn=modes[i];var colors=btn.colors;
            Color normal=selected?CurrentColor:Rail;
            if(colors.normalColor!=normal || hadPianoReady!=ready){
                colors.normalColor=normal;colors.selectedColor=selected?CurrentColor:Hover;btn.colors=colors;
            }
            btn.interactable=enabled;
        }
        hadPianoReady=ready;
        if(!ready){
            SetText(pianoHint,g.Error!=""?g.Error:"正在载入钢琴和伴奏…");
            prevPhrase.interactable=nextPhrase.interactable=restart.interactable=false;return;
        }
        bool free=g.Mode==PianoMode.Free,concert=g.Mode==PianoMode.Performance;
        int next=g.Target;
        if(concert && next>=0 && g.TimeOf(g.Next)-g.Now>LookAhead)next=-1;
        int nextLane=next<0?-1:PetPiano.Lane(next);
        SetText(pianoTitle,free?"自由弹奏":g.Score.title);
        accidentals.gameObject.SetActive(free);Highlight(accidentals,g.Sharps);
        restart.gameObject.SetActive(!free);
        prevPhrase.interactable=free?g.Octave>3:g.Section>0;
        nextPhrase.interactable=free?g.Octave<6:g.Section<g.Score.sections.Length-1;restart.interactable=true;
        SetText(restart.GetComponentInChildren<Text>(),g.Paused?"继续":"重来");
        SetText(sectionText,free?"C"+g.Octave+" 音区":(g.Section+1)+" / "+g.Score.sections.Length+"　"+g.Score.names[g.Section]);
        string hint=g.Paused?"合奏已暂停":free?"可以同时按下多个键":g.Done?"演奏完成":
            next<0?(g.Next==g.Score.notes.Length?"尾奏":"听伴奏，准备接入"):
            "下一键　"+PetPiano.Letters[nextLane]+(concert?"　·　音条触线时弹":"　·　等你弹");
        SetText(pianoHint,g.HasScore?hint:"导入五首曲包后可跟练、合奏");
        SetText(pianoScore,free?"":concert?"命中 "+g.Hits+"　连击 "+g.Combo:"已弹 "+g.Hits+" 个音");
        int register=free?g.Octave*2+(g.Sharps?1:0):0;
        for(int i=0;i<pianoKeys.Length;i++){
            int pitch=free?g.FreePitch(i):-1;
            var color=g.LaneHeld(i)?Gold:i==nextLane?NextTint:free && pitch<0?InactiveKey:Ivory;
            if(pianoKeys[i].color!=color)pianoKeys[i].color=color;
            if(drawnRegister!=register)SetText(pitches[i],free?(pitch<0?"—":noteNames[pitch%12]+(pitch/12-1)):degrees[i]);
        }
        drawnRegister=register;
        int used=0;
        if(!free && !g.Done){
            for(int j=g.Next;j<g.Score.notes.Length && used<falling.Length;j++){
                float dt=g.TimeOf(j)-g.Now;if(dt>LookAhead)break;
                var note=g.Score.notes[j];float y=Mathf.Clamp(LaneHeight-dt/LookAhead*LaneHeight,0,LaneHeight);
                float length=Mathf.Max(19,Mathf.Min(y,.001f*note[1]*LaneHeight/LookAhead));
                if(y<2)continue;
                int lane=PetPiano.Lane(note[2]);var n=falling[used];const int w=44;
                float visible=Mathf.Min(y,length);
                n.gameObject.SetActive(true);SetRect(n.rectTransform,(lane+.5f)*KeyWidth-w*.5f,Mathf.Max(0,y-length),w,visible);
                n.color=j==g.Next?NextTint:new Color32(105,159,197,255);
                var txt=fallingLabels[used];txt.enabled=visible>=14;SetText(txt,PetPiano.Letters[lane].ToString());
                if(txt.enabled)SetRect(txt.rectTransform,0,0,w,visible);
                used++;
            }
        }
        for(int i=used;i<falling.Length;i++)if(falling[i].gameObject.activeSelf)falling[i].gameObject.SetActive(false);
    }
}

public sealed class DesktopPianoKey : MonoBehaviour,IPointerDownHandler,IPointerUpHandler,IPointerEnterHandler,IPointerExitHandler,IPointerClickHandler
{
    PetPiano piano;int lane;
    internal void Bind(PetPiano game,int index){piano=game;lane=index;}
    public void OnPointerDown(PointerEventData e){if(e.button==PointerEventData.InputButton.Left)piano.PointerDown(lane);}
    public void OnPointerUp(PointerEventData e){if(e.button==PointerEventData.InputButton.Left)piano.PointerUp();}
    public void OnPointerEnter(PointerEventData e){if(piano.Tracing)piano.PointerOver(lane);}
    public void OnPointerExit(PointerEventData e){piano.PointerOut(lane);}
    public void OnPointerClick(PointerEventData e){}
}
