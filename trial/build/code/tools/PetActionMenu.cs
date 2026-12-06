using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// The action tray shares the native canvas, radial selector and menu input blocking.
public sealed partial class PetActionMenu : MonoBehaviour
{
    const int Width=352, Height=206;
    static readonly Color Panel=new Color32(26,32,49,255), Tile=new Color32(52,65,83,255);
    static readonly Color Rail=new Color32(37,44,63,255), CurrentColor=new Color32(48,104,109,255);
    static readonly Color Hover=new Color32(74,94,111,255), Pressed=new Color32(57,134,137,255);
    static readonly Color Mint=new Color32(132,246,221,255);
    static readonly string[] Tabs={"actors","steps","rest","items","games"};
    static readonly string[] Gestures={"stroke","wave","wink","nod","curious","shy","cheer","idle","welcome","bye"};
    static readonly string[] Steps={"step1","step2","step3","step4","step5"};
    static readonly string[] Items={"leek","guitar","lightstick"};
    static readonly Dictionary<string,Texture2D> artwork=new Dictionary<string,Texture2D>();
    static readonly Dictionary<Vector3Int,Texture2D> plates=new Dictionary<Vector3Int,Texture2D>();
    readonly DanceViewport viewport=new DanceViewport();
    RectTransform board,canvasRect,content;
    Canvas canvas;
    Xamin.CircleSelector circle;
    string shownEquipped,tab,shownHeld,shownActive,gamePage="";
    bool shownCanPlay;
    PetActions owner;
    PetItemShelf shelf;

    static Texture2D IconTexture(string id)
    {
        Texture2D icon;
        if(artwork.TryGetValue(id,out icon))return icon;
        icon=new Texture2D(2,2,TextureFormat.RGBA32,false);
        try {
            string path=Path.Combine(Application.streamingAssetsPath,"YYBMenu",id+".png");
            if(!ImageConversion.LoadImage(icon,File.ReadAllBytes(path)))throw new IOException("Invalid PNG");
            icon.name="YYB menu/"+id;
        } catch(Exception error) {
            Debug.LogError("[YYB icon] "+id+" "+error.Message);Destroy(icon);icon=null;
        }
        artwork[id]=icon;return icon;
    }

    // Cache a white antialiased mask at each actual control size so stretching never distorts the corners.
    internal static Texture2D Plate(int width,int height,int radius)
    {
        var key=new Vector3Int(width,height,radius);
        Texture2D tex;
        if(plates.TryGetValue(key,out tex))return tex;
        tex=new Texture2D(width,height,TextureFormat.RGBA32,false);
        var pixels=new Color32[width*height];
        for(int y=0;y<height;y++)for(int x=0;x<width;x++) {
            float dx=Mathf.Max(0,radius-Mathf.Min(x+.5f,width-x-.5f));
            float dy=Mathf.Max(0,radius-Mathf.Min(y+.5f,height-y-.5f));
            byte alpha=(byte)(255*Mathf.Clamp01(radius+.5f-Mathf.Sqrt(dx*dx+dy*dy)));
            pixels[y*width+x]=new Color32(255,255,255,alpha);
        }
        tex.SetPixels32(pixels);tex.Apply();plates[key]=tex;return tex;
    }

    internal static RectTransform Node(string id,Transform parent)
    {
        var obj=new GameObject(id,typeof(RectTransform));
        obj.transform.SetParent(parent,false);return (RectTransform)obj.transform;
    }
    static void SetRect(RectTransform r,float x,float y,float w,float h)
    {
        r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);
        r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);
    }
    internal static RawImage Surface(RectTransform node,Texture2D tex,Color tint,bool hit)
    {
        var graphic=node.gameObject.AddComponent<RawImage>();
        graphic.texture=tex;graphic.color=tint;graphic.raycastTarget=hit;
        return graphic;
    }
    static RectTransform Art(Transform parent,string id)
    {
        var node=Node("Icon",parent);
        var tex=IconTexture(id);
        var graphic=Surface(node,tex,Color.white,false);
        graphic.enabled=tex!=null;
        return node;
    }
    public static int AddSegments(Xamin.CircleSelector circle,List<GameObject> visible)
    {
        if(PetActions.Current==null || !PetActions.Current.Actor || visible.Count==0 || visible.Count>10)return visible.Count;
        var template=visible.FirstOrDefault(v=>v.GetComponent<Xamin.Button>() && v.GetComponent<Xamin.Button>().id=="dances")
            ??visible.FirstOrDefault(v=>v.GetComponent<Xamin.Button>());
        if(!template)return visible.Count;
        foreach(bool item in new[]{false,true}) {
            var obj=Instantiate(template);
            var button=obj.GetComponent<Xamin.Button>();
            button.unlocked=true;button.id=item?"yyb-items":"yyb-actions";
            button.image=null;
            var im=obj.GetComponent<Image>();if(im)im.enabled=false;
            var icon=Art(obj.transform,item?"radial-items":"radial-actions");
            icon.anchorMin=Vector2.zero;icon.anchorMax=Vector2.one;
            icon.anchoredPosition=Vector2.zero;icon.sizeDelta=Vector2.zero;
            string entry=item?"items":"actors";
            button.action=new UnityEvent();button.action.AddListener(()=>Open(circle,entry));
            visible.Add(obj);
        }
        return visible.Count;
    }
    static void Open(Xamin.CircleSelector circle,string entry)
    {
        var host=UnityEngine.Object.FindObjectsByType<MenuActions>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)
            .FirstOrDefault(v=>v.enabled && v.radialMenuObject==circle.gameObject);
        if(!host)return;
        var shell=circle.GetComponentInParent<Canvas>().rootCanvas;
        var menu=shell.GetComponentsInChildren<PetActionMenu>(true).FirstOrDefault(v=>v.circle==circle);
        if(!menu) {
            var node=Node("YYB Action Panel",shell.transform);
            menu=node.gameObject.AddComponent<PetActionMenu>();
            menu.circle=circle;menu.canvas=shell;menu.canvasRect=(RectTransform)shell.transform;
            menu.board=node;node.sizeDelta=new Vector2(Width,Height);
            Surface(node,Plate(Width,Height,17),Panel,true);
            host.menuEntries.Add(new MenuEntry{menu=node.gameObject,blockMovement=true,blockHandTracking=true,blockReaction=true});
        }
        PetActions.Current.GiftCursor.SetCanvas(shell);
        menu.owner=PetActions.Current;
        menu.gameObject.SetActive(true);menu.Show(entry);menu.Place();circle.Close();
    }
    void Close(){gameObject.SetActive(false);}
    void OnDisable(){if(tab=="games" && owner!=null)owner.LeaveGame();gamePage="";}
    void Select(string id){PetActions.Current.Choose(id);Close();}
    void Update()
    {
        var pet=PetActions.Current;
        if(pet==null || !pet.Actor || pet!=owner){Close();return;}
        if(tab=="games" && gamePage=="piano"){
            if(!pet.Piano.Open){gamePage="";Show(tab);Place();return;}
            pet.Piano.Keyboard();DrawPiano();return;
        }
        if(tab=="games" && gamePage=="pad"){
            if(!pet.Pad.Open){gamePage="";Show(tab);Place();return;}
            pet.Pad.Keyboard();DrawPad();return;
        }
        if(shownHeld!=pet.Held || shownEquipped!=pet.Equipped || shownActive!=pet.Active ||
            (tab=="games" && shownCanPlay!=CanOpenGame()))Show(tab);
    }
    bool CanOpenGame(){return owner.CanPlayRound;}
    void Tab(string next){
        bool leavingPiano=gamePage!="";
        if(next=="games" && tab=="games"){owner.LeaveGame();gamePage="";}
        Show(next);
        if(leavingPiano)Place();
    }
    void Show(string next)
    {
        if(tab=="games" && next!=tab){owner.LeaveGame();gamePage="";}
        if(shelf && next!="items")shelf.enabled=false;
        if(content){content.gameObject.SetActive(false);Destroy(content.gameObject);}
        bool instrument=next=="games" && gamePage=="piano";
        bool arcade=next=="games" && gamePage=="pad";
        int width=instrument?PianoWidth:arcade?PadWidth:Width,height=instrument?PianoHeight:arcade?PadHeight:Height;
        board.sizeDelta=new Vector2(width,height);board.GetComponent<RawImage>().texture=Plate(width,height,17);
        content=Node("Options",board);SetRect(content,0,0,width,height);
        tab=next;shownEquipped=owner.Equipped;shownHeld=PetActions.Current.Held;shownActive=PetActions.Current.Active;
        var rail=Node("Tabs",content);SetRect(rail,10,8,234,43);
        Surface(rail,Plate(234,43,13),Rail,false);
        for(int i=0;i<Tabs.Length;i++) {
            string id=Tabs[i];
            Control("tab-"+id,id,13+i*46,11,43,37,28,id==tab,Rail,()=>Tab(id));
        }
        if(tab=="actors" || tab=="steps")Control("stop","stop",254,12,36,36,24,false,Rail,()=>Select("stop"));
        Control("close","close",width-49,12,36,36,22,false,Rail,Close);
        if(arcade || instrument)PianoLabel(content,"Wota keys","1 OAD   2 十字   3 雷蛇   4 浪漫",251,13,width-305,32,12,Mint,TextAnchor.MiddleCenter);
        switch(tab) {
            case "actors":
                for(int i=0;i<Gestures.Length;i++) {
                    string id=Gestures[i];
                    Control(id,id,13+(i%5)*66,62+(i/5)*69,62,62,55,id==shownActive,Tile,()=>Select(id));
                }
                break;
            case "steps":
                for(int i=0;i<Steps.Length;i++) {
                    string id=Steps[i];
                    int x=i<3 ? 66+75*i : 104+(i-3)*75;
                    Control(id,id,x,59+(i/3)*69,70,65,59,id==shownActive,Tile,()=>Select(id));
                }
                break;
            case "rest":
                Control("lie","lie",52,66,118,123,91,shownActive=="lie",Tile,()=>Select("lie"));
                Control("rise","rise",182,66,118,123,91,shownActive!="lie",Tile,()=>Select("stop"));
                break;
            case "games":
                shownCanPlay=CanOpenGame();
                if(gamePage=="piano")ShowPiano();
                else if(gamePage=="pad")ShowPad();
                else{
                    var keys=Control("piano","piano",16,64,155,126,99,false,CurrentColor,BeginPiano);
                    keys.interactable=shownCanPlay;
                    var pad=Control("dance-pad","dance-pad",181,64,155,126,98,false,Tile,BeginPad);pad.interactable=shownCanPlay;
                }
                break;
            case "items":
                bool carrying=!string.IsNullOrEmpty(shownHeld);
                bool playing=shownEquipped.Length>0;
                if(!shelf)shelf=gameObject.AddComponent<PetItemShelf>();shelf.Open(Items);
                for(int i=0;i<Items.Length;i++) {
                    string id=Items[i];int tileHeight=carrying || playing ? 82 : 122;
                    var tile=Control(id,null,16+i*109,66,102,tileHeight,0,id==(carrying?shownHeld:shownEquipped),Tile,()=>{
                        owner.PickItem(id);Close();
                    });
                    float side=Mathf.Min(100,tileHeight-4);
                    var art=Node("Icon",tile.transform);SetRect(art,(102-side)*.5f,(tileHeight-side)*.5f,side,side);
                    shelf.Tile(Surface(art,null,Color.white,false),i);
                    var drag=tile.gameObject.AddComponent<PetItemTileDrag>();drag.Item=id;drag.Close=Close;
                }
                if(carrying) {
                    Control("give","give",81,157,91,38,31,false,CurrentColor,()=>{PetActions.Current.GiveItem();Close();});
                    Control("putback","putback",180,157,91,38,31,false,Rail,()=>{PetActions.Current.PickItem("");Show(tab);});
                } else if(shownEquipped=="lightstick") {
                    for(int n=0;n<4;n++){
                        int move=n;var tile=Control("wota-"+n,"wota-"+n,16+64*n,155,59,40,34,owner.Sticks.Technique==n,Rail,()=>{Close();owner.Wota(move);});
                        PianoLabel(tile.transform,"Number",(n+1).ToString(),4,1,13,17,12,Mint,TextAnchor.UpperLeft);
                    }
                    Control("putback","putback",274,155,62,40,30,false,Rail,()=>{owner.PutAway();Close();});
                } else if(playing) {
                    Control("putback","putback",130,157,92,38,31,false,Rail,()=>{owner.PutAway();Close();});
                }
                break;
        }
    }

    Button Control(string id,string icon,int x,int y,int w,int h,int size,bool selected,Color background,Action click)
    {
        var node=Node(id,content);SetRect(node,x,y,w,h);
        var graphic=Surface(node,Plate(w,h,10),Color.white,true);
        var button=node.gameObject.AddComponent<Button>();button.targetGraphic=graphic;
        var colors=button.colors;
        colors.normalColor=selected?CurrentColor:background;
        colors.highlightedColor=selected?Pressed:Hover;colors.pressedColor=Pressed;
        colors.selectedColor=Hover;colors.fadeDuration=.075f;button.colors=colors;
        // The active tab or current choice retains its mint marker during rollover and keyboard focus.
        if(selected) {
            var pip=Node("Selected",node);SetRect(pip,(w-18)*.5f,h-4,18,3);
            Surface(pip,Plate(18,3,1),Mint,false);
        }
        if(icon!=null){
            var art=Art(node,icon);
            SetRect(art,(w-size)*.5f,(h-size)*.5f-(selected?1:0),size,size);
        }
        button.onClick.AddListener(()=>click());
        return button;
    }
    void Place()
    {
        var actor=PetActions.Current.Actor;var cam=Camera.main;
        bool piano=tab=="games" && gamePage!="";
        bool arcade=gamePage=="pad";
        int width=arcade?PadWidth:piano?PianoWidth:Width,height=arcade?PadHeight:piano?PianoHeight:Height;
        Rect visible=viewport.VisibleRect();float factor=Mathf.Min(1,Mathf.Min((visible.width-12)/width,(visible.height-12)/height));
        factor=Mathf.Max(.2f,factor);
        var head=cam.WorldToScreenPoint(actor.GetBoneTransform(HumanBodyBones.Head).position);
        float clearance=48*factor;
        if(piano){
            var left=cam.WorldToScreenPoint(actor.GetBoneTransform(HumanBodyBones.LeftUpperArm).position);
            var right=cam.WorldToScreenPoint(actor.GetBoneTransform(HumanBodyBones.RightUpperArm).position);
            clearance=Mathf.Max(clearance,Vector2.Distance(left,right)*3.05f+19);
        }
        float roomRight=visible.xMax-head.x-clearance-6,roomLeft=head.x-visible.xMin-clearance-6;
        float sideRoom=Mathf.Max(roomLeft,roomRight);
        bool aboveOrBelow=piano && sideRoom<width*factor*.76f;
        if(piano && !aboveOrBelow)factor=Mathf.Min(factor,sideRoom/width);
        float hw=width*factor/2,hh=height*factor/2;
        float x=head.x+hw+clearance,y=head.y-hh*.35f;
        if(roomRight<width*factor && roomLeft>roomRight)x=head.x-hw-clearance;
        if(aboveOrBelow){
            x=head.x;
            y=head.y-visible.yMin>=visible.yMax-head.y?head.y-clearance-hh:head.y+clearance+hh;
        }
        var center=new Vector2(Mathf.Clamp(x,visible.xMin+hw+5,visible.xMax-hw-5),Mathf.Clamp(y,visible.yMin+hh+5,visible.yMax-hh-5));
        var uiCam=canvas.renderMode==RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 a,b;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect,center,uiCam,out a);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect,center+Vector2.right*100,uiCam,out b);
        board.localScale=Vector3.one*(Vector2.Distance(a,b)*factor*.01f);
        board.localPosition=new Vector3(a.x,a.y,0);
    }
}
