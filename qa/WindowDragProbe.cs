using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using Kirurobo;
using UniVRM10;
using UnityEngine;
using UnityEngine.EventSystems;

public static class WindowDragProbe
{
    static readonly MethodInfo processPress=typeof(StandaloneInputModule).GetMethod("ProcessMousePress",BindingFlags.NonPublic|BindingFlags.Instance);
    static readonly MethodInfo processDrag=typeof(PointerInputModule).GetMethod("ProcessDrag",BindingFlags.NonPublic|BindingFlags.Instance);
    static readonly FieldInfo nativeTarget=typeof(UniWindowMoveHandle).GetField("_dragTarget",BindingFlags.NonPublic|BindingFlags.Instance);
    struct WindowRect {public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")] static extern bool GetWindowRect(System.IntPtr window,out WindowRect rect);
    [DllImport("user32.dll")] static extern bool SetWindowPos(System.IntPtr window,System.IntPtr after,int x,int y,int w,int h,uint flags);
    static bool Position(System.IntPtr window,WindowRect origin,int dx=0,int dy=0)
    {
        const uint keepSizeOrderFocus=0x0001|0x0004|0x0010;
        return SetWindowPos(window,System.IntPtr.Zero,origin.Left+dx,origin.Top+dy,0,0,keepSizeOrderFocus);
    }
    static Vector2 Displacement(WindowRect origin,WindowRect rect)
    {
        return new Vector2(rect.Left-origin.Left,origin.Top-rect.Top);
    }
    static bool Restore(System.IntPtr window,WindowRect origin)
    {
        WindowRect restored;
        return Position(window,origin) && GetWindowRect(window,out restored) && Displacement(origin,restored).sqrMagnitude<4;
    }
    static readonly PetPart[] stays={PetPart.Crown,PetPart.Face,PetPart.LeftHand,PetPart.RightHand,PetPart.LeftLeg,PetPart.RightLeg,PetPart.None};
    static readonly PetPart[] moves={PetPart.Chest,PetPart.Torso,PetPart.Tie,PetPart.Skirt,PetPart.LeftTail,PetPart.RightTail};

    static RaycastResult Cast(PointerEventData e)
    {
        var hits=new List<RaycastResult>();
        EventSystem.current.RaycastAll(e,hits);
        return hits.FirstOrDefault(hit=>hit.gameObject);
    }
    static void Button(StandaloneInputModule module,PointerEventData e,PointerEventData.FramePressState state)
    {
        var mouse=new PointerInputModule.MouseButtonEventData{buttonState=state,buttonData=e};
        processPress.Invoke(module,new object[]{mouse});
    }
    static void Move(StandaloneInputModule module,PointerEventData e,Vector2 p)
    {
        e.delta=p-e.position;e.position=p;e.pointerCurrentRaycast=Cast(e);
        processDrag.Invoke(module,new object[]{e});
    }
    static bool SameRegion(PetPart target,PetPart actual)
    {
        if(target==PetPart.Crown || target==PetPart.Face)
            return actual==PetPart.Crown || actual==PetPart.Face || actual==PetPart.Nose || actual==PetPart.Chin;
        return actual==target;
    }
    static bool VisiblePoint(BodyTouch touch,Camera cam,PetPart part,Texture2D sample,ref Vector2 point)
    {
        int x=(int)point.x,y=(int)point.y;
        if(x<2 || y<2 || x>=Screen.width-2 || y>=Screen.height-2)return false;
        // On color-key displays the framebuffer's alpha can be opaque even over
        // the desktop. Compare against a clear pixel from this very same frame.
        sample.ReadPixels(new Rect(2,2,1,1),0,0,false);sample.Apply();
        var background=sample.GetPixels32()[0];
        sample.ReadPixels(new Rect(x-2,y-2,5,5),0,0,false);sample.Apply();
        var pixels=sample.GetPixels32();
        int best=99;Vector2 candidate=point;
        for(int dy=-2;dy<=2;dy++)for(int dx=-2;dx<=2;dx++){
            int d=dx*dx+dy*dy;if(d>=best)continue;
            var c=pixels[(dy+2)*5+dx+2];
            bool ink=c.a-background.a>24 || System.Math.Max(c.r,System.Math.Max(c.g,c.b))>20;
            var p=new Vector2(x+dx+.5f,y+dy+.5f);
            if(ink!=(part!=PetPart.None) || !SameRegion(part,touch.Pick(cam,p)))continue;
            candidate=p;best=d;
        }
        if(best==99)return false;
        point=candidate;return true;
    }
    public static IEnumerator Run(Vrm10Instance avatar,BodyTouch touch)
    {
        var gate=Object.FindObjectsByType<PetWindowDrag>(FindObjectsInactive.Exclude,FindObjectsSortMode.None).FirstOrDefault();
        var handle=gate ? gate.GetComponent<UniWindowMoveHandle>() : null;
        var win=UniWindowController.current;var cam=Camera.main;
        var module=EventSystem.current ? EventSystem.current.currentInputModule as StandaloneInputModule : null;
        System.IntPtr hwnd;
        using(var process=System.Diagnostics.Process.GetCurrentProcess())hwnd=process.MainWindowHandle;
        WindowRect originalRect;
        if(!handle || !win || !module || processPress==null || processDrag==null || nativeTarget==null ||
            hwnd==System.IntPtr.Zero || !GetWindowRect(hwnd,out originalRect)){
            Debug.LogError("[YYB window drag] native move surface or mouse input module missing pass=False");yield break;
        }
        var actor=PetActions.Current.Actor;
        int threshold=EventSystem.current.pixelDragThreshold;
        float physical=PetWindowDrag.PhysicalThreshold();
        var offset=new Vector2(threshold+16,threshold+20);
        bool blocked=true,moved=true,sittingReleased=false,syntheticSeat=false;
        bool changedWindow=false;
        var framebuffer=new Texture2D(5,5,TextureFormat.RGBA32,false);
        PointerEventData e=null;
        try {
            foreach(var part in stays.Concat(moves)){
                yield return new WaitForEndOfFrame();
                bool allow=System.Array.IndexOf(moves,part)>=0;
                Vector2 p=new Vector2(11,Screen.height*.39f);
                bool sampled=part==PetPart.None || touch.TrySample(cam,part,out p);
                bool visible=sampled && VisiblePoint(touch,cam,part,framebuffer,ref p);
                var hit=touch.Pick(cam,p);
                e=new PointerEventData(EventSystem.current){pointerId=-1,button=PointerEventData.InputButton.Left,position=p};
                e.pointerCurrentRaycast=Cast(e);
                var surface=e.pointerCurrentRaycast.gameObject;
                var dragTarget=surface ? ExecuteEvents.GetEventHandler<IDragHandler>(surface) : null;
                if(!visible || (dragTarget!=handle.gameObject && (allow || surface))){
                    Debug.LogWarning("[YYB drag case] "+part+" actual="+hit+" sample="+sampled+" visible="+visible+" xy="+p+" ui="+(surface?surface.name:"none")+" pass=False");
                    if(allow)moved=false;else blocked=false;
                    continue;
                }
                Button(module,e,PointerEventData.FramePressState.Pressed);
                bool routed=e.pointerDrag==handle.gameObject;
                float now=Time.unscaledTime;
                bool pressIntent=touch.Pointer(cam,p,p,now,true,true,false,false);
                bool tinyIntent=touch.Pointer(cam,p,p+Vector2.right*(physical*.4f),now+.025f,false,true,false,false);
                Move(module,e,p+Vector2.right*threshold*.4f);
                bool tiny=!handle.IsDragging && !tinyIntent && !pressIntent;
                bool avatarDrag=touch.Pointer(cam,p+offset,p+offset+Vector2.one*physical,now+.06f,false,true,false,false);
                bool seatCheck=part==PetPart.RightTail;
                syntheticSeat=seatCheck && !actor.GetBool("isWindowSit");
                if(syntheticSeat)actor.SetBool("isWindowSit",true);
                Move(module,e,p+offset);
                bool started=handle.IsDragging;
                if(seatCheck)sittingReleased=!actor.GetBool("isWindowSit");
                // Read back the physical injection independently of the Unity/native target.
                // Win32 Y is inverted relative to the window controller.
                var corrected=Vector2.zero;var injected=Vector2.zero;var target=Vector2.zero;
                var cursorBefore=win.cursorPosition;
                bool injectedBoth=false,followed=false;
                WindowRect before;
                if(started && allow && GetWindowRect(hwnd,out before)){
                    WindowRect displaced;
                    var nativeBefore=win.windowPosition;
                    Move(module,e,p+offset+Vector2.one);
                    target=(Vector2)nativeTarget.GetValue(handle);
                    int dx=target.x>nativeBefore.x ? -32 : 32;
                    int dy=target.y>nativeBefore.y ? 36 : -36;
                    for(int attempt=0;attempt<2 && !injectedBoth;attempt++){
                        int sign=attempt==0 ? 1 : -1;
                        if(!Position(hwnd,before,sign*dx,sign*dy))continue;
                        changedWindow=true;
                        if(!GetWindowRect(hwnd,out displaced))continue;
                        injected=Displacement(before,displaced);
                        injectedBoth=Mathf.Abs(injected.x)>8 && Mathf.Abs(injected.y)>8;
                    }
                    if(injectedBoth){
                        float end=Time.realtimeSinceStartup+1.3f;
                        do {
                            yield return null;
                            WindowRect current;if(!GetWindowRect(hwnd,out current))break;
                            target=(Vector2)nativeTarget.GetValue(handle);
                            var observed=Displacement(before,current);
                            corrected=injected-observed;
                            var from=nativeBefore+injected-target;
                            var to=nativeBefore+observed-target;
                            followed=Mathf.Abs(from.x)-Mathf.Abs(to.x)>5 && Mathf.Abs(from.y)-Mathf.Abs(to.y)>5;
                        }while(!followed && handle.IsDragging && Time.realtimeSinceStartup<end);
                    }
                }
                WindowRect post;
                bool still=GetWindowRect(hwnd,out post) && Displacement(originalRect,post).sqrMagnitude<4;
                touch.Pointer(cam,p+offset,p+offset+Vector2.one*physical,now+.10f,false,false,true,false);
                Button(module,e,PointerEventData.FramePressState.Released);
                bool success=tiny && !handle.IsDragging && (allow ? routed && started && avatarDrag &&
                    injectedBoth && followed && (!seatCheck || sittingReleased) :
                    !routed && !started && !avatarDrag && still);
                if(allow)moved&=success;else blocked&=success;
                Debug.Log("[YYB drag case] "+part+" actual="+hit+" visible="+visible+" xy="+p+" ui="+(surface?surface.name:"none")+" eligible="+routed+
                    " native="+started+" avatar="+avatarDrag+" tiny="+tiny+" injected="+injected+" target="+target+
                    " cursorShift="+(win.cursorPosition-cursorBefore)+" returnXY="+corrected+" pass="+success);
                if(syntheticSeat){actor.SetBool("isWindowSit",false);syntheticSeat=false;}
                if(changedWindow && Restore(hwnd,originalRect))changedWindow=false;
                e=null;
            }
            Debug.Log("[YYB window drag] headLimbEmptyBlocked="+blocked+" clothingMovedXY="+moved+" unseat="+sittingReleased+
                " pass="+(blocked && moved && sittingReleased));
        } finally {
            Object.Destroy(framebuffer);
            if(e!=null && handle.IsDragging)handle.OnEndDrag(e);
            if(syntheticSeat)actor.SetBool("isWindowSit",false);
            if(changedWindow && !Restore(hwnd,originalRect))Debug.LogError("[YYB window drag] could not restore original window position");
        }
    }
}
