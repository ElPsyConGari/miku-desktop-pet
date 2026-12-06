using UnityEngine;
using UnityEngine.UI;

// A three-string, fifth-position C major scale, from G-string fret 5 to high-E fret 7.
public sealed class PetGuitar : MonoBehaviour
{
    const string Letters=PetPiano.Letters;
    internal static readonly string[] ClipKeys={"guitar-note-c4","guitar-note-d4","guitar-note-e4","guitar-note-f4","guitar-note-g4","guitar-note-a4","guitar-note-b4"};
    static readonly string[] Solfege={"Do","Re","Mi","Fa","Sol","La","Si"};
    static readonly int[] Frets={5,7,5,6,8,5,7};
    static readonly int[] Strings={2,2,1,1,1,0,0};
    static readonly Color Dark=new Color32(33,45,58,241),Mint=new Color32(124,247,218,255);
    readonly AudioSource[] voices=new AudioSource[Letters.Length];
    readonly bool[] damping=new bool[Letters.Length];
    readonly float[] flashes=new float[Letters.Length];
    readonly RawImage[] caps=new RawImage[Letters.Length];
    readonly Text[] names=new Text[Letters.Length];
    readonly DanceViewport viewport=new DanceViewport();
    RectTransform guide;
    int note=-1,frame=-1;
    float showUntil,lastPluck=-10;
    float pickDirection=1;
    Vector2 fret=new Vector2(.27f,.003f);
    public Vector2 Fret {get{return fret;}}
    public bool Playing {get{return Time.unscaledTime-lastPluck<2;}}

    void Awake(){
        for(int i=0;i<voices.Length;i++){
            var voice=gameObject.AddComponent<AudioSource>();
            voice.playOnAwake=false;voice.spatialBlend=0;voice.loop=false;voices[i]=voice;
        }
    }
    void OnDisable(){
        for(int i=0;i<voices.Length;i++){
            if(voices[i])voices[i].Stop();
            damping[i]=false;flashes[i]=-10;
        }
        note=-1;lastPluck=-10;fret=new Vector2(.27f,.003f);
        if(guide)guide.gameObject.SetActive(false);
    }
    void OnDestroy(){if(guide)Destroy(guide.gameObject);}
    public void Chord(){note=-1;showUntil=Time.unscaledTime+6;}
    public float PickOffset(float beat){
        const float turn=6.2831853f;
        if(note<0)return .06f*Mathf.Cos(beat*turn)*(1-beat);
        float t=Mathf.Clamp01(beat*2.2f);
        return pickDirection*.052f*Mathf.Sin(t*turn)*(1-t)+(Strings[note]-1)*.0074f;
    }
    bool Pluck(int key){
        var clip=PetAudio.Recorded(ClipKeys[key]);
        if(!clip)return false;
        for(int i=0;i<voices.Length;i++)
            if(i!=key && Strings[i]==Strings[key] && voices[i].isPlaying)damping[i]=true;
        var settings=SaveLoadHandler.Instance;
        var voice=voices[key];damping[key]=false;
        voice.clip=clip;voice.volume=(settings!=null && settings.data!=null?Mathf.Clamp01(settings.data.petVolume):1)*.65f;
        voice.Play();
        note=key;pickDirection=-pickDirection;lastPluck=Time.unscaledTime;
        flashes[key]=lastPluck+.17f;showUntil=lastPluck+5;
        return true;
    }
    public bool Keys(PetGiftCursor cursor,bool available){
        if(frame==Time.frameCount)return false;
        frame=Time.frameCount;
        bool accented=false,accept=available && !PetActions.ShortcutModifier;
        for(int i=0;i<voices.Length;i++){
            var key=(KeyCode)((int)KeyCode.A+Letters[i]-'A');
            if(accept && Input.GetKeyDown(key))accented|=Pluck(i);
            if(accept && Input.GetKey(key))flashes[i]=Mathf.Max(flashes[i],Time.unscaledTime+.035f);
            if(damping[i]){
                var voice=voices[i];voice.volume*=Mathf.Exp(-Time.unscaledDeltaTime*58);
                if(voice.volume<.004f || !voice.isPlaying){voice.Stop();damping[i]=false;}
            }
        }
        Vector2 target=note<0?new Vector2(.27f,.003f):
            new Vector2(.568f-.765f*(1-Mathf.Pow(.9438743f,Frets[note]-.35f)),(Strings[note]-2.5f)*.0074f);
        fret=Vector2.Lerp(fret,target,1-Mathf.Exp(-Time.unscaledDeltaTime*25));
        if(available && Time.unscaledTime<showUntil){
            var canvas=cursor.ScreenCanvas();
            if(canvas)DrawGuide(canvas);
        }else if(guide && guide.gameObject.activeSelf)guide.gameObject.SetActive(false);
        return accented;
    }
    const int KeyWidth=32,KeyHeight=40,Gap=3;
    void DrawGuide(Canvas canvas){
        if(!guide){
            guide=PetActionMenu.Node("YYB guitar keys",canvas.transform);
            guide.anchorMin=guide.anchorMax=guide.pivot=new Vector2(.5f,.5f);
            guide.sizeDelta=new Vector2(Letters.Length*(KeyWidth+Gap)-Gap,KeyHeight);
            var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for(int i=0;i<caps.Length;i++){
                var key=PetActionMenu.Node(Letters[i].ToString(),guide);
                key.sizeDelta=new Vector2(KeyWidth,KeyHeight);
                key.anchoredPosition=new Vector2((i-(caps.Length-1)*.5f)*(KeyWidth+Gap),0);
                caps[i]=PetActionMenu.Surface(key,PetActionMenu.Plate(KeyWidth,KeyHeight,7),Dark,false);
                var label=PetActionMenu.Node("Note",key);label.anchorMin=Vector2.zero;label.anchorMax=Vector2.one;
                label.offsetMin=label.offsetMax=Vector2.zero;
                var text=label.gameObject.AddComponent<Text>();text.font=font;text.fontSize=16;text.alignment=TextAnchor.MiddleCenter;
                text.raycastTarget=false;text.supportRichText=true;text.text=Letters[i]+"\n<size=11>"+Solfege[i]+"</size>";
                names[i]=text;
            }
        }
        var cam=Camera.main;if(!cam)return;
        var anchor=cam.WorldToScreenPoint(transform.TransformPoint(new Vector3(-.10f,-.21f,0)));
        if(anchor.z<=0){guide.gameObject.SetActive(false);return;}
        var rect=viewport.VisibleRect();
        float scale=Mathf.Min(1.25f,Mathf.Max(.1f,(rect.width-8)/guide.sizeDelta.x));
        float half=guide.sizeDelta.x*.5f*scale,h=KeyHeight*.5f*scale;
        Vector2 point=new Vector2(Mathf.Clamp(anchor.x,rect.xMin+half+3,rect.xMax-half-3),
            Mathf.Clamp(anchor.y-h-8,rect.yMin+h+4,rect.yMax-h-4));
        var shell=(RectTransform)canvas.transform;var ui=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera?canvas.worldCamera:cam;
        Vector2 a,b;
        if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(shell,point,ui,out a) ||
           !RectTransformUtility.ScreenPointToLocalPointInRectangle(shell,point+new Vector2(100,100),ui,out b))return;
        guide.localPosition=new Vector3(a.x,a.y,0);guide.localScale=new Vector3((b.x-a.x)*.01f*scale,(b.y-a.y)*.01f*scale,1);
        if(!guide.gameObject.activeSelf)guide.gameObject.SetActive(true);
        for(int i=0;i<caps.Length;i++){
            bool lit=Time.unscaledTime<flashes[i];caps[i].color=lit?Mint:Dark;names[i].color=lit?Dark:Color.white;
        }
    }
}
