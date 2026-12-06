using Kirurobo;
using UnityEngine;
using UnityEngine.UI;

// BigScreen bypasses the avatar controller's drag input and may disable native mouse tracking.
// Read its own displayed camera while that mode owns the view, including when the normal tracker is suspended.
public sealed class CloseupTouchDriver : MonoBehaviour
{
    AvatarGaze gaze;
    Animator actor;
    BodyTouch touch;
    AvatarBigScreenHandler mode;
    AvatarMouseTracking tracker;
    Canvas canvas;
    RectTransform hint;
    Text label;
    bool wasActive,exiting;
    readonly DanceViewport viewport=new DanceViewport();
    RectTransform returnPanel;
    internal Button ReturnButton {get;private set;}
    Camera pannedCamera;
    // Pixel offset in the native close-up viewport. Its camera continues to track and zoom the head.
    Vector2 pan,pressPan,pressPoint;
    bool panWritten;
    PetPart hover;
    float hoverSince;
    internal void Bind(AvatarGaze gaze,Animator actor,BodyTouch touch)
    {
        this.gaze=gaze;this.actor=actor;this.touch=touch;
        tracker=actor.GetComponent<AvatarMouseTracking>();
    }
    public bool Driving {get;private set;}
    internal Vector2 PanOffset {get{return pan;}}
    public string Hint {get{return hint && hint.gameObject.activeInHierarchy ? label.text : "";}}
    void LateUpdate()
    {
        Driving=false;
        if(!actor || !touch.Closeup) {if(wasActive || exiting)Leave();return;}
        wasActive=true;
        if(!mode || mode.avatarAnimator!=actor) {
            mode=null;
            foreach(var m in AvatarBigScreenHandler.ActiveHandlers)if(m && m.avatarAnimator==actor){mode=m;break;}
        }
        if(exiting)return;
        ShowReturn();
        if(Input.GetKeyDown(KeyCode.Escape) && !MenuActions.IsAnyMenuOpen() && string.IsNullOrEmpty(PetActions.Current.Held)){
            ReturnToFullBody();return;
        }
        var cam=mode && mode.MainCamera ? mode.MainCamera : Camera.main;if(!cam)return;
        ApplyPan(cam);
        bool menu=MenuActions.IsAnyMenuOpen() || TutorialMenu.IsActive || actor.GetBool("isBigScreenSaver");
        var window=UniWindowController.current;
        bool blocked=menu || (window && window.isClickThrough && !touch.PointerCaptured);
        Vector2 point=Input.mousePosition;
        if(ReturnButton && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)ReturnButton.transform,point,CanvasCamera()))
            blocked=true;
        bool down=Input.GetMouseButtonDown(0),held=Input.GetMouseButton(0),up=Input.GetMouseButtonUp(0);
        var desktop=down || held || up ? UniWindowController.GetCursorPosition() : point;
        PointerAt(cam,point,desktop,Time.unscaledTime,down,held,up,blocked);
        gaze.Update(cam,tracker && tracker.enableMouseTracking,tracker ? tracker.headBlend : 1,tracker ? tracker.eyeBlend : 1);
        Driving=true;
    }
    internal void PointerAt(Camera cam,Vector2 point,Vector2 desktop,float now,bool down,bool held,bool up,bool blocked)
    {
        if(down){pressPan=pan;pressPoint=point;}
        bool finish=up && touch.DragInProgress;
        touch.ClosePointer(cam,point,desktop,now,down,held,up,blocked);
        if(!blocked && (touch.DragInProgress || finish)){
            Vector2 wanted=pressPan+point-pressPoint;
            Rect frame=cam.pixelRect;
            pan=new Vector2(Mathf.Clamp(wanted.x,-frame.width*.42f,frame.width*.42f),
                Mathf.Clamp(wanted.y,-frame.height*.38f,frame.height*.43f));
            ApplyPan(cam);
        }
        var actions=PetActions.Current;
        var part=blocked || touch.DragInProgress || (actions!=null && actions.Held!="") ? PetPart.None :
            actions!=null && actions.PropHit(cam,point) ? PetPart.GuitarStrings : touch.HoverPick(cam,point);
        ShowHint(part,point,now);
    }
    void ApplyPan(Camera cam)
    {
        // The native camera sets its FOV or orthographic size each frame while following
        // the head. Rebuild the projection from its current lens before shifting pixels.
        if(panWritten && pannedCamera)pannedCamera.ResetProjectionMatrix();
        panWritten=false;pannedCamera=cam;
        var rect=cam.pixelRect;
        if(pan.sqrMagnitude<.0001f || rect.width<=0 || rect.height<=0)return;
        var m=cam.projectionMatrix;
        float x=2*pan.x/rect.width,y=2*pan.y/rect.height;
        m.m00+=x*m.m30;m.m01+=x*m.m31;m.m02+=x*m.m32;m.m03+=x*m.m33;
        m.m10+=y*m.m30;m.m11+=y*m.m31;m.m12+=y*m.m32;m.m13+=y*m.m33;
        cam.projectionMatrix=m;panWritten=true;
    }
    public static void PreparingExit(AvatarBigScreenHandler handler){
        if(!handler || !handler.avatarAnimator)return;
        var driver=handler.avatarAnimator.GetComponent<CloseupTouchDriver>();
        if(!driver)return;
        driver.exiting=true;
        driver.ResetPan();
        driver.touch.EndClosePointer();
        if(driver.returnPanel)driver.returnPanel.gameObject.SetActive(false);
    }
    void ReturnToFullBody(){
        if(mode && touch.Closeup && !exiting)mode.ToggleBigScreenFromUI();
    }
    Camera CanvasCamera(){return canvas && canvas.renderMode!=RenderMode.ScreenSpaceOverlay?(canvas.worldCamera?canvas.worldCamera:Camera.main):null;}
    bool FindCanvas(){
        if(canvas && canvas.isActiveAndEnabled)return true;
        foreach(var menu in Object.FindObjectsByType<MenuActions>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)){
            if(!menu.enabled || !menu.radialMenuObject || !menu.radialMenuObject.activeInHierarchy)continue;
            var c=menu.radialMenuObject.GetComponentInParent<Canvas>();if(c){canvas=c.rootCanvas;return true;}
        }
        return false;
    }
    void ShowReturn(){
        if(!FindCanvas())return;
        if(!returnPanel){
            var obj=new GameObject("返回全身",typeof(RectTransform),typeof(RawImage),typeof(Button));
            returnPanel=(RectTransform)obj.transform;returnPanel.SetParent(canvas.transform,false);
            returnPanel.anchorMin=returnPanel.anchorMax=returnPanel.pivot=new Vector2(.5f,.5f);
            returnPanel.sizeDelta=new Vector2(116,38);
            var image=obj.GetComponent<RawImage>();image.texture=PetActionMenu.Plate(116,38,12);image.color=new Color32(34,62,73,250);
            ReturnButton=obj.GetComponent<Button>();ReturnButton.targetGraphic=image;ReturnButton.onClick.AddListener(ReturnToFullBody);
            var child=new GameObject("Label",typeof(RectTransform),typeof(Text));child.transform.SetParent(obj.transform,false);
            var t=child.GetComponent<Text>();t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.fontSize=17;t.alignment=TextAnchor.MiddleCenter;
            t.color=new Color32(186,255,236,255);t.text="返回全身";t.raycastTarget=false;
            t.rectTransform.anchorMin=Vector2.zero;t.rectTransform.anchorMax=Vector2.one;t.rectTransform.sizeDelta=Vector2.zero;
        }
        if(returnPanel.parent!=canvas.transform)returnPanel.SetParent(canvas.transform,false);
        if(!returnPanel.gameObject.activeSelf)returnPanel.gameObject.SetActive(true);
        Rect frame=viewport.VisibleRect();var center=new Vector2(frame.xMax-73,frame.yMax-33);
        var root=(RectTransform)canvas.transform;var cam=CanvasCamera();Vector2 pos,unit;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root,center,cam,out pos);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root,center+Vector2.right*100,cam,out unit);
        returnPanel.localScale=Vector3.one*(Vector2.Distance(unit,pos)*.01f);
        returnPanel.localPosition=new Vector3(pos.x,pos.y,0);
    }
    void ResetPan()
    {
        if(panWritten && pannedCamera)pannedCamera.ResetProjectionMatrix();
        panWritten=false;pannedCamera=null;pan=Vector2.zero;
    }
    void Leave()
    {
        ResetPan();exiting=false;if(returnPanel)returnPanel.gameObject.SetActive(false);
        wasActive=false;Driving=false;hover=PetPart.None;touch.EndClosePointer();
        if(hint)hint.gameObject.SetActive(false);
    }
    void OnDisable(){if(wasActive)Leave();}
    void OnDestroy(){if(returnPanel)Destroy(returnPanel.gameObject);if(hint)Destroy(hint.gameObject);}
    static string Caption(PetPart part)
    {
        switch(part) {
            case PetPart.Crown:return "头顶 · 按住轻抚";
            case PetPart.Face:return "脸颊 · 轻点眨眼";
            case PetPart.Nose:return "鼻尖 · 轻点一下";
            case PetPart.Chin:return "下巴 · 轻点抬头";
            case PetPart.LeftTail:case PetPart.RightTail:return "双马尾 · 轻点或拖动";
            case PetPart.LeftHand:case PetPart.RightHand:return "手臂 · 按住牵手";
            case PetPart.LeftLeg:case PetPart.RightLeg:return "腿 · 按住移动";
            case PetPart.Torso:return "身体 · 按住拖动";
            case PetPart.GuitarStrings:return PetActions.ItemName(PetActions.Current.Equipped)+" · 轻点使用 / 拖走";
            case PetPart.Tie:return "领带 · 轻点或拖动";
            case PetPart.Chest:return "胸口 · 轻点或拖动";
            case PetPart.Skirt:return "裙摆 · 轻点或拖动";
            default:return "";
        }
    }
    void ShowHint(PetPart part,Vector2 point,float now)
    {
        if(part!=hover){hover=part;hoverSince=now;}
        string caption=Caption(part);
        if(caption.Length==0 || now-hoverSince<.2f){if(hint)hint.gameObject.SetActive(false);return;}
        if(!FindCanvas())return;
        if(!hint) {
            var obj=new GameObject("YYB close-up touch hint",typeof(RectTransform),typeof(Image));hint=(RectTransform)obj.transform;
            var bg=obj.GetComponent<Image>();bg.color=new Color32(22,33,47,216);bg.raycastTarget=false;
            var text=new GameObject("Label",typeof(RectTransform),typeof(Text));text.transform.SetParent(hint,false);
            label=text.GetComponent<Text>();label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");label.fontSize=15;
            label.alignment=TextAnchor.MiddleCenter;label.color=new Color32(226,255,249,255);label.raycastTarget=false;
            label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;label.rectTransform.sizeDelta=Vector2.zero;
        }
        if(hint.parent!=canvas.transform)hint.SetParent(canvas.transform,false);
        label.text=caption;hint.sizeDelta=new Vector2(174,29);
        var rect=(RectTransform)canvas.transform;var cam=canvas.renderMode==RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 center=new Vector2(Mathf.Clamp(point.x+97,90,Screen.width-90),Mathf.Clamp(point.y-31,18,Screen.height-18));
        Vector2 a,b;RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,center,cam,out a);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,center+Vector2.right*100,cam,out b);
        hint.localScale=Vector3.one*(Vector2.Distance(a,b)*.01f);hint.localPosition=new Vector3(a.x,a.y,0);
        if(!hint.gameObject.activeSelf)hint.gameObject.SetActive(true);
    }
}
