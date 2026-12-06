using System.Collections.Generic;
using System.Runtime.InteropServices;
using Kirurobo;
using UnityEngine;
using UnityEngine.EventSystems;

// The carried object is a scene mesh. Read the desktop position even on the
// transparent pixels between the tray and avatar.
public sealed class PetGiftCursor : MonoBehaviour,IDragHandler,IEndDragHandler
{
    readonly Dictionary<string,GameObject> models=new Dictionary<string,GameObject>();
    PetActions owner;
    Canvas canvas;
    GameObject carried;
    Texture2D blankCursor;
    bool cursorHidden;
    bool suspended,focused=true,trayDrag;
    int startFrame;
    float lastDraw;
    Vector2 lastPoint,tilt;
    internal bool Focused {get{return focused;}}
    internal GameObject Carried {get{return carried && carried.activeInHierarchy?carried:null;}}
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
    internal void Bind(PetActions actions){owner=actions;}
    internal void SetCanvas(Canvas root){canvas=root;}
    internal Canvas ScreenCanvas(){
        if(!canvas)foreach(var menu in Object.FindObjectsByType<MenuActions>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))
            if(menu.enabled && menu.radialMenuObject){
                var shell=menu.radialMenuObject.GetComponentInParent<Canvas>();if(shell){canvas=shell.rootCanvas;break;}
            }
        return canvas;
    }
    internal System.Func<Vector2> PointerSample;
    internal System.Func<bool> LeftHeldSample;
    internal Vector2 Position {get{return PointerSample!=null?PointerSample():LocalPointer();}}
    static Vector2 LocalPointer(){
        var w=UniWindowController.current;if(!w)return Input.mousePosition;
        var size=w.clientSize;if(size.x<1 || size.y<1)return Input.mousePosition;
        var p=UniWindowController.GetCursorPosition()-w.windowPosition;
        return new Vector2(p.x*Screen.width/size.x,p.y*Screen.height/size.y);
    }
    void HidePointer(bool hide){
        if(cursorHidden==hide)return;
        if(hide && !blankCursor){
            blankCursor=new Texture2D(16,16,TextureFormat.RGBA32,false);
            blankCursor.SetPixels32(new Color32[256]);blankCursor.Apply();
        }
        UnityEngine.Cursor.SetCursor(hide?blankCursor:null,Vector2.zero,CursorMode.Auto);cursorHidden=hide;
    }
    internal void Carry(string id){
        trayDrag=false;suspended=false;
        if(carried)carried.SetActive(false);
        carried=null;
        if(string.IsNullOrEmpty(id)){HidePointer(false);return;}
        if(!models.TryGetValue(id,out carried) || !carried){
            var skin=owner.Actor.GetComponentInChildren<SkinnedMeshRenderer>();
            carried=PetItemDisplay.Create(id,null,skin?skin.gameObject.layer:gameObject.layer,"YYB carrying "+id);
            if(!carried)return;
            models[id]=carried;
        }
        lastPoint=Position;lastDraw=Time.unscaledTime;tilt=Vector2.zero;Place(lastPoint);
    }
    internal void DragFromTray(PointerEventData e){
        if(!carried)return;
        trayDrag=true;startFrame=Time.frameCount;e.eligibleForClick=false;e.pointerDrag=gameObject;
        lastPoint=e.position;Place(e.position);
    }
    public void OnDrag(PointerEventData e){if(trayDrag)Place(e.position);}
    public void OnEndDrag(PointerEventData e){
        if(e.button==PointerEventData.InputButton.Left && trayDrag)ReleaseOver(e.position);
    }
    void ReleaseOver(Vector2 point){
        trayDrag=false;
        if(owner!=null && !owner.DeliverAt(point) && carried)Place(point);
    }
    internal void Tick(bool dragging){
        if(owner==null || owner.Held=="")return;
        if(focused && Input.GetKeyDown(KeyCode.Escape)){owner.PickItem("");return;}
        suspended=dragging;
        if(dragging){if(carried)carried.SetActive(false);HidePointer(false);return;}
        if(trayDrag && Time.frameCount>startFrame+1 && !(LeftHeldSample!=null?LeftHeldSample():Input.GetMouseButton(0) || (GetAsyncKeyState(1)&0x8000)!=0))
            ReleaseOver(Position);
    }
    void LateUpdate(){if(carried && !suspended)Place(Position);}
    void Place(Vector2 pointer){
        if(!carried || owner==null)return;
        var cam=owner.GiftCamera();
        bool visible=cam && pointer.x>=0 && pointer.x<Screen.width && pointer.y>=0 && pointer.y<Screen.height;
        if(carried.activeSelf!=visible)carried.SetActive(visible);
        HidePointer(visible && focused);
        if(!visible)return;
        string id=owner.Held;float now=Time.unscaledTime,dt=now-lastDraw;
        if(dt>.0001f){
            var speed=(pointer-lastPoint)/Mathf.Max(.012f,dt);
            var target=new Vector2(Mathf.Clamp(speed.x*.031f,-25,25),Mathf.Clamp(speed.y*.017f,-15,15));
            tilt=Vector2.Lerp(tilt,target,1-Mathf.Exp(-12*Mathf.Min(dt,.15f)));lastDraw=now;lastPoint=pointer;
        }
        var head=owner.Actor.GetBoneTransform(HumanBodyBones.Head);var hips=owner.Actor.GetBoneTransform(HumanBodyBones.Hips);
        float span=head && hips?Vector2.Distance(cam.WorldToScreenPoint(head.position),cam.WorldToScreenPoint(hips.position)):140;
        float pixels=id=="guitar"?Mathf.Clamp(span*.79f,91,155):Mathf.Clamp(span*.65f,72,124);
        float depth=cam.nearClipPlane+.65f;
        var anchor=cam.ScreenToWorldPoint(new Vector3(pointer.x,pointer.y,depth));
        float unit=Vector3.Distance(anchor,cam.ScreenToWorldPoint(new Vector3(pointer.x,pointer.y+1,depth)));
        var model=carried.transform;
        model.rotation=cam.transform.rotation*PetItemDisplay.Facing(id,-17+tilt.x,tilt.y,-tilt.x*.22f);
        model.localScale=Vector3.one*(unit*pixels);
        var grasp=id=="guitar"?new Vector3(.11f,0,0):new Vector3(0,-.30f,0);
        model.position=anchor-model.TransformVector(grasp);
    }
    void OnApplicationFocus(bool value){focused=value;if(!value)HidePointer(false);}
    void OnDisable(){if(owner!=null && owner.Held!="")owner.PickItem("");}
    void OnDestroy(){HidePointer(false);if(blankCursor)Destroy(blankCursor);foreach(var model in models.Values)if(model)Destroy(model);}
}
