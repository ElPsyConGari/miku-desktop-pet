using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Exercise the tray controls, rendered meshes and delivery path without moving the desktop pointer.
public static class CursorProbe
{
    static IEnumerator Open(Xamin.CircleSelector wheel){
        wheel.Open();yield return new WaitForSecondsRealtime(.18f);
        wheel.GetButtonWithId("yyb-items").ExecuteAction();yield return new WaitForSecondsRealtime(.35f);
    }
    static Button Tile(string id){return GameObject.Find("YYB Action Panel").GetComponentsInChildren<Button>().First(b=>b.name==id);}
    static int Pixels(RawImage image,out int visible){
        visible=0;var target=image?image.texture as RenderTexture:null;if(!target)return 0;
        var uv=image.uvRect;int size=Mathf.RoundToInt(uv.width*target.width);
        var read=new Texture2D(size,size,TextureFormat.RGBA32,false);var active=RenderTexture.active;
        try{
            RenderTexture.active=target;read.ReadPixels(new Rect(Mathf.Round(uv.x*target.width),0,size,size),0,0,false);read.Apply();
            int hash=17;foreach(var p in read.GetPixels32())if(p.a>90){visible++;unchecked{hash=hash*31+p.r+3*p.g+7*p.b;}}
            return hash;
        }finally{RenderTexture.active=active;Object.Destroy(read);}
    }
    static bool SameMeshes(GameObject preview,GameObject equipped,int count){
        if(!preview || !equipped)return false;
        var parts=preview.GetComponentsInChildren<MeshFilter>(true);
        var mesh=equipped.GetComponent<MeshFilter>().sharedMesh;
        return parts.Length==count && parts.All(v=>v.sharedMesh==mesh && mesh.vertexCount>80 && mesh.bounds.size.z>.01f);
    }
    static IEnumerator Film(PetActions pet,Xamin.CircleSelector wheel){
        var cam=pet.GiftCamera();var actor=pet.Actor;
        var hips=actor.GetBoneTransform(HumanBodyBones.Hips);var head=actor.GetBoneTransform(HumanBodyBones.Head);
        pet.PickItem("leek");pet.GiveItem();yield return new WaitForSecondsRealtime(.6f);
        yield return Open(wheel);
        var tile=Tile("guitar");var panel=GameObject.Find("YYB Action Panel");
        var ui=panel.GetComponentInParent<Canvas>().rootCanvas;var lens=ui.renderMode==RenderMode.ScreenSpaceOverlay?null:ui.worldCamera;
        var corners=new Vector3[4];((RectTransform)panel.transform).GetWorldCorners(corners);
        var lo=RectTransformUtility.WorldToScreenPoint(lens,corners[0]);var hi=RectTransformUtility.WorldToScreenPoint(lens,corners[2]);
        Vector2 neck=cam.WorldToScreenPoint(head.position),hip=cam.WorldToScreenPoint(hips.position);
        float height=Vector2.Distance(neck,hip);
        int x=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(lo.x-10,hip.x-height*.82f)));
        int y=Mathf.Max(0,Mathf.FloorToInt(Mathf.Min(lo.y-10,hip.y-height*.47f)));
        int w=Mathf.Min(Screen.width-x,Mathf.CeilToInt(Mathf.Max(hi.x+10,hip.x+height*.82f))-x);
        int h=Mathf.Min(Screen.height-y,Mathf.CeilToInt(Mathf.Max(hi.y+10,neck.y+height*.36f))-y);
        if(w<=0 || h<=0)yield break;
        var crop=new Rect(x,y,w,h);var image=new Texture2D(w,h,TextureFormat.RGB24,false);
        string dir=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"yyb-props-"+System.Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(dir);
        var tileRect=(RectTransform)tile.transform;
        var start=RectTransformUtility.WorldToScreenPoint(lens,tileRect.TransformPoint(tileRect.rect.center));
        Vector2 p=start;bool held=true;int changed=0;
        var e=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,pressPosition=start,position=start};
        pet.GiftCursor.PointerSample=()=>p;pet.GiftCursor.LeftHeldSample=()=>held;
        try{
            for(int i=0;i<37;i++){
                var target=(Vector2)cam.WorldToScreenPoint(Vector3.Lerp(hips.position,head.position,.48f));
                if(i==7)tile.GetComponent<IBeginDragHandler>().OnBeginDrag(e);
                if(i>=7 && i<=27){
                    float t=Mathf.SmoothStep(0,1,(i-7)/20f);p=Vector2.Lerp(start,target,t)+Vector2.up*(Mathf.Sin(3.14159265f*t)*28);
                    e.position=p;e.pointerDrag.GetComponent<IDragHandler>().OnDrag(e);
                }
                if(i==27){held=false;e.pointerDrag.GetComponent<IEndDragHandler>().OnEndDrag(e);}
                yield return null;yield return new WaitForEndOfFrame();
                image.ReadPixels(crop,0,0,false);image.Apply();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir,i.ToString("D3")+".png"),ImageConversion.EncodeToPNG(image));
                if(i==13 && pet.GiftCursor.Carried){
                    var meshes=pet.GiftCursor.Carried.GetComponentsInChildren<MeshRenderer>();
                    var with=image.GetPixels32();foreach(var m in meshes)m.enabled=false;
                    try{
                        yield return null;yield return new WaitForEndOfFrame();image.ReadPixels(crop,0,0,false);image.Apply();
                        var without=image.GetPixels32();var center=cam.WorldToScreenPoint(pet.GiftCursor.Carried.transform.position);
                        int cx=Mathf.RoundToInt(center.x)-x,cy=Mathf.RoundToInt(center.y)-y;
                        for(int v=Mathf.Max(0,cy-90);v<Mathf.Min(h,cy+90);v++)for(int u=Mathf.Max(0,cx-90);u<Mathf.Min(w,cx+90);u++){
                            var a=with[v*w+u];var b=without[v*w+u];
                            if(Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b)>65)changed++;
                        }
                    }finally{foreach(var m in meshes)if(m)m.enabled=true;}
                }
                yield return new WaitForSecondsRealtime(.042f);
            }
            bool pass=changed>140 && pet.Equipped=="guitar" && pet.Held=="";
            Debug.Log("[YYB rendered handoff] changedPixels="+changed+" pass="+pass+" folder="+dir);
        }finally{pet.GiftCursor.PointerSample=null;pet.GiftCursor.LeftHeldSample=null;Object.Destroy(image);pet.PutAway();}
    }
    public static IEnumerator Run(BodyTouch touch){
        var pet=PetActions.Current;var cam=Camera.main;
        var host=Object.FindObjectsByType<MenuActions>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)
            .First(v=>v.enabled && v.radialMenuObject && v.radialMenuObject.activeInHierarchy);
        var wheel=host.radialMenuObject.GetComponent<Xamin.CircleSelector>();
        var hips=pet.Actor.GetBoneTransform(HumanBodyBones.Hips);var head=pet.Actor.GetBoneTransform(HumanBodyBones.Head);
        Vector2 center=cam.WorldToScreenPoint(Vector3.Lerp(hips.position,head.position,.48f));
        bool all=true;var prints=new System.Collections.Generic.HashSet<int>();
        try{
            foreach(var id in new[]{"leek","guitar","lightstick"}){
                yield return Open(wheel);var tile=Tile(id);var panel=GameObject.Find("YYB Action Panel");
                var view=tile.GetComponentsInChildren<RawImage>().FirstOrDefault(v=>v.texture is RenderTexture);
                var model=GameObject.Find("YYB shelf "+id);
                int n;int first=Pixels(view,out n);yield return new WaitForSecondsRealtime(.32f);
                int later=Pixels(view,out n);
                bool shelf=n>160 && prints.Add(first) && first!=later;
                if(id=="guitar"){
                    var board=(RectTransform)panel.transform;var box=new Vector3[4];board.GetWorldCorners(box);
                    var canvas=panel.GetComponentInParent<Canvas>().rootCanvas;
                    var lens=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
                    var a=RectTransformUtility.WorldToScreenPoint(lens,box[0]);var b=RectTransformUtility.WorldToScreenPoint(lens,box[2]);
                    yield return new WaitForEndOfFrame();
                    MenuProbe.FramePicture("pet-items-3d",Rect.MinMaxRect(Mathf.Max(0,a.x-3),Mathf.Max(0,a.y-3),Mathf.Min(Screen.width,b.x+3),Mathf.Min(Screen.height,b.y+3)));
                }
                Vector2 cursor=center+new Vector2(90,-42);pet.GiftCursor.PointerSample=()=>cursor;
                var begin=tile.GetComponents<MonoBehaviour>().OfType<IBeginDragHandler>().FirstOrDefault();
                var data=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left,position=cursor,eligibleForClick=true};
                if(id=="guitar" && begin!=null)begin.OnBeginDrag(data);else tile.onClick.Invoke();
                var carried=GameObject.Find("YYB carrying "+id);
                bool selected=pet.Held==id && !panel.activeInHierarchy && carried;
                var start=carried?cam.WorldToScreenPoint(carried.transform.position):Vector3.zero;
                cursor+=new Vector2(54,24);
                if(id=="guitar" && data.pointerDrag){
                    var drag=data.pointerDrag.GetComponent<IDragHandler>();if(drag!=null){data.position=cursor;drag.OnDrag(data);}
                }
                yield return new WaitForEndOfFrame();
                bool follows=carried && Vector2.Distance((Vector2)(cam.WorldToScreenPoint(carried.transform.position)-start),new Vector2(54,24))<4;
                if(id=="guitar" && begin!=null && data.pointerDrag){
                    var end=data.pointerDrag.GetComponent<IEndDragHandler>();cursor=center;data.position=center;if(end!=null)end.OnEndDrag(data);
                }else{
                    float t=Time.unscaledTime;
                    touch.Pointer(cam,center,center,t,true,true,false,false);touch.Pointer(cam,center,center,t+.075f,false,false,true,false);
                }
                yield return new WaitForSecondsRealtime(.32f);
                var equipped=GameObject.Find("YYB gift "+id+(id=="lightstick"?" R":""));
                bool given=pet.Held=="" && pet.Equipped==id && equipped && (!carried || !carried.activeInHierarchy);
                int count=id=="lightstick"?2:1;
                bool shared=SameMeshes(model,equipped,count) && SameMeshes(carried,equipped,count);
                bool pass=shelf && selected && follows && given && shared && begin!=null;
                Debug.Log("[YYB item model] "+id+" tray="+shelf+" pixels="+n+" carried="+selected+" follows="+follows+" sharedMeshes="+shared+" delivered="+given+" dragHandler="+(begin!=null)+" pass="+pass);all &=pass;
                pet.GiftCursor.PointerSample=null;
            }
            bool replacement=pet.Held=="" && pet.Equipped=="lightstick" && !GameObject.Find("YYB gift guitar") && !GameObject.Find("YYB gift leek");all &=replacement;
            pet.TakeFromHand();yield return new WaitForEndOfFrame();var pair=GameObject.Find("YYB carrying lightstick");
            bool retrieved=pet.Equipped=="" && pet.Held=="lightstick" && pet.Reaching && pair && pair.GetComponentsInChildren<MeshFilter>().Length==2;all &=retrieved;
            pet.PickItem("");yield return null;
            bool clean=pet.Held=="" && !GameObject.Find("YYB carrying lightstick") && !GameObject.Find("YYB gift lightstick R");all &=clean;
            Debug.Log("[YYB item model suite] replacement="+replacement+" retrieve="+retrieved+" cancel="+clean+" pass="+all);
            if(all)yield return Film(pet,wheel);
        }finally{pet.GiftCursor.PointerSample=null;pet.PutAway();wheel.Close();}
    }
}
