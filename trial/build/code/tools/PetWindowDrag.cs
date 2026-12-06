using Kirurobo;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;

// StandaloneInputModule sends this event once at mouse-down after choosing pointerDrag.
// Clearing that target prevents both native OnBeginDrag and subsequent window movement.
// A separate draggable panel receives its own events.
public sealed class PetWindowDrag : MonoBehaviour,IInitializePotentialDragHandler,IBeginDragHandler
{
    static readonly BindingFlags InstanceMethod=BindingFlags.NonPublic|BindingFlags.Instance;
    static readonly MethodInfo setGuard=typeof(AvatarWindowHandler).GetMethod("SetGuardZoneFromCurrent",InstanceMethod);
    static readonly MethodInfo releaseSeat=typeof(AvatarWindowHandler).GetMethod("ClearSnapAndHide",InstanceMethod);
    Animator pressedAvatar;
    internal static void Attach()
    {
        foreach(var handle in Object.FindObjectsByType<UniWindowMoveHandle>(FindObjectsInactive.Include,FindObjectsSortMode.None)) {
            var parent=handle.transform.parent;
            if(handle.name=="WindowMoveHandle" && parent && parent.name=="DragMoveCanvas" && !handle.GetComponent<PetWindowDrag>())
                handle.gameObject.AddComponent<PetWindowDrag>();
        }
    }
    internal static float PhysicalThreshold()
    {
        var events=EventSystem.current;var win=UniWindowController.current;
        float ratio=win && Screen.width>0 ? win.windowSize.x/Screen.width : 1;
        return Mathf.Max(1,(events ? events.pixelDragThreshold : 5)*ratio);
    }
    public void OnInitializePotentialDrag(PointerEventData data)
    {
        pressedAvatar=null;
        var actions=PetActions.Current;
        if(actions==null || !actions.Actor || !actions.Actor.isActiveAndEnabled || data.pointerDrag!=gameObject)return;
        if(data.button!=PointerEventData.InputButton.Left || !BodyTouch.AllowsWindowDrag(data.pressPosition,Camera.main))
            data.pointerDrag=null;
        else {data.useDragThreshold=true;pressedAvatar=actions.Actor;}
    }
    public void OnBeginDrag(PointerEventData data)
    {
        // The shipped move handle runs first and observes the user's window lock.
        // It otherwise pins the vertical axis for an avatar sitting on a window edge.
        if(!pressedAvatar || !pressedAvatar.GetBool("isWindowSit") || data.pointerDrag!=gameObject ||
            !GetComponent<UniWindowMoveHandle>().IsDragging || Screen.fullScreen)return;
        if(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ||
            Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ||
            Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))return;
        var seat=pressedAvatar.GetComponent<AvatarWindowHandler>();
        if(seat && releaseSeat!=null){
            if(setGuard!=null)setGuard.Invoke(seat,null);
            releaseSeat.Invoke(seat,new object[]{true});
        }
    }
}
