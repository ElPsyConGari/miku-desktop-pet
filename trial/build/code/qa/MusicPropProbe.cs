using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public static class MusicPropProbe
{
    static void Capture(GameObject prop,PetActions pet){
        var cam=Camera.main;var b=prop.GetComponentInChildren<Renderer>().bounds;
        b.Encapsulate(pet.Actor.GetBoneTransform(HumanBodyBones.Head).position);
        b.Encapsulate(pet.Actor.GetBoneTransform(HumanBodyBones.Hips).position);
        if(prop.name=="YYB gift lightstick R"){
            var other=GameObject.Find("YYB gift lightstick L");
            if(other)b.Encapsulate(other.GetComponent<Renderer>().bounds);
        }
        var mid=cam.WorldToScreenPoint(b.center);
        var upper=cam.WorldToScreenPoint(b.center+cam.transform.up*b.extents.magnitude);
        float side=Mathf.Max(64,Mathf.Abs(upper.y-mid.y)*1.28f);
        MenuProbe.FramePicture(prop.name.Replace("YYB gift ","pet-"),Rect.MinMaxRect(Mathf.Max(0,Mathf.Floor(mid.x-side)),Mathf.Max(0,Mathf.Floor(mid.y-side)),Mathf.Min(Screen.width,Mathf.Ceil(mid.x+side)),Mathf.Min(Screen.height,Mathf.Ceil(mid.y+side))));
    }
    public static IEnumerator Run(BodyTouch touch){
        yield return new WaitForSecondsRealtime(4);
        var host=Object.FindObjectsByType<MenuActions>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)
            .FirstOrDefault(x=>x.enabled && x.radialMenuObject && x.radialMenuObject.activeInHierarchy);
        var pet=PetActions.Current;var wheel=host.radialMenuObject.GetComponent<Xamin.CircleSelector>();
        wheel.Open();yield return new WaitForSecondsRealtime(.35f);wheel.GetButtonWithId("yyb-items").ExecuteAction();
        yield return new WaitForSecondsRealtime(.35f);
        var panel=GameObject.Find("YYB Action Panel");var buttons=panel.GetComponentsInChildren<Button>();
        bool items=new[]{"leek","guitar","lightstick"}.All(id=>buttons.Any(b=>b.name==id)) && !buttons.Any(b=>b.name=="star" || b.name=="pinwheel");
        Debug.Log("[YYB music items] new menu="+items);
        buttons.First(b=>b.name=="close").onClick.Invoke();if(!items)yield break;
        yield return CursorProbe.Run(touch);
        foreach(var id in new[]{"guitar","lightstick","leek"}){
            pet.PickItem(id);pet.GiveItem();yield return new WaitForSecondsRealtime(.9f);yield return new WaitForEndOfFrame();
            var prop=GameObject.Find("YYB gift "+id+(id=="lightstick"?" R":""));if(!prop){Debug.LogError("[YYB music items] missing "+id);yield break;}
            Capture(prop,pet);
            int vertices=prop.GetComponent<MeshFilter>().sharedMesh.vertexCount;
            if(id=="guitar"){
                var amp=prop.GetComponent<AudioSource>();
                var p=(Vector2)Camera.main.WorldToScreenPoint(prop.transform.TransformPoint(new Vector3(-.11f,0,-.05f)));
                bool sounded=amp && amp.clip && amp.clip.name=="YYB/guitar-c";
                bool windowLocked=!BodyTouch.AllowsWindowDrag(p,Camera.main);
                foreach(var note in new[]{"f","g","c"}){
                    float t=Time.unscaledTime;
                    touch.Pointer(Camera.main,p,p,t,true,true,false,false);
                    touch.Pointer(Camera.main,p,p,t+.07f,false,false,true,false);
                    sounded&=amp && amp.clip && amp.isPlaying && amp.clip.name=="YYB/guitar-"+note;
                    yield return new WaitForSecondsRealtime(.32f);
                    p=Camera.main.WorldToScreenPoint(prop.transform.TransformPoint(new Vector3(-.11f,0,-.05f)));
                }
                yield return new WaitForSecondsRealtime(3.45f);
                Debug.Log("[YYB music items] guitar mesh="+vertices+" click plays chord cycle="+sounded+" no window drag="+windowLocked+" stays="+(pet.Active==id && prop.activeInHierarchy));
            }else{
                var other=id=="lightstick"?GameObject.Find("YYB gift lightstick L"):null;
                var right=pet.Actor.GetBoneTransform(HumanBodyBones.RightHand);var left=pet.Actor.GetBoneTransform(HumanBodyBones.LeftHand);
                float span=Vector3.Distance(pet.Actor.GetBoneTransform(HumanBodyBones.LeftUpperArm).position,pet.Actor.GetBoneTransform(HumanBodyBones.RightUpperArm).position);
                var r0=right.position;var l0=left.position;var axis=prop.transform.up;var axisL=other?other.transform.up:Vector3.zero;
                float rMotion=0,lMotion=0,turn=0,turnL=0;
                for(int i=0;i<34;i++){
                    yield return new WaitForSecondsRealtime(.11f);
                    turn=Mathf.Max(turn,(axis-prop.transform.up).magnitude);rMotion=Mathf.Max(rMotion,(right.position-r0).magnitude/span);
                    if(other){turnL=Mathf.Max(turnL,(axisL-other.transform.up).magnitude);lMotion=Mathf.Max(lMotion,(left.position-l0).magnitude/span);}
                }
                bool pair=id!="lightstick" || other && turnL>.3f && lMotion>.3f;
                Debug.Log("[YYB music items] "+id+" mesh="+vertices+" wave="+(turn>.3f && rMotion>.3f)+" hands="+pair+" wrist="+rMotion+","+lMotion);
            }
            if(id=="lightstick"){
                var grip=new PenlightGripProbe(pet.Actor.GetComponentInChildren<UniVRM10.Vrm10Instance>());
                grip.Sample();grip.Report("equipped");
                pet.Sticks.Follow(Camera.main);grip.Sample();grip.Report("passive");
                yield return DancePadProbe.WotaMoves();
            }
            yield return new WaitForSecondsRealtime(id=="guitar"?.25f:6.7f);
            Debug.Log("[YYB music items] "+id+" persistent="+(pet.Equipped==id && prop.activeInHierarchy));
            var cam=Camera.main;Vector3 loc=id=="guitar"?new Vector3(-.11f,0,-.05f):new Vector3(0,.67f,0);
            Vector2 grab=cam.WorldToScreenPoint(prop.transform.TransformPoint(loc));
            if(id!="guitar"){
                float t=Time.unscaledTime;touch.Pointer(cam,grab,grab,t,true,true,false,false);
                touch.Pointer(cam,grab,grab,t+.06f,false,false,true,false);
                Debug.Log("[YYB music items] "+id+" tapped="+(pet.Equipped==id && pet.Held==""));
            }
            {
                float t=Time.unscaledTime;touch.Pointer(cam,grab,grab,t,true,true,false,false);
                var away=grab+new Vector2(120,49);
                touch.Pointer(cam,away,away,t+.15f,false,true,false,false);touch.Pointer(cam,away,away,t+.18f,false,false,true,false);
                yield return new WaitForSecondsRealtime(.24f);
                var arms=pet.Actor;var shoulderL=arms.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                var shoulderR=arms.GetBoneTransform(HumanBodyBones.RightUpperArm);
                bool follows=true;
                try{
                    foreach(bool left in new[]{false,true}){
                        var shoulder=left?shoulderL:shoulderR;var opposite=left?shoulderR:shoulderL;
                        Vector2 a=cam.WorldToScreenPoint(shoulder.position),b=cam.WorldToScreenPoint(opposite.position);
                        var dir=(a-b).normalized;var pointer=a+(dir+Vector2.up*.27f)*Vector2.Distance(a,b)*3.5f;
                        pet.GiftCursor.PointerSample=()=>pointer;
                        yield return new WaitForSecondsRealtime(.25f);yield return new WaitForEndOfFrame();
                        var hand=arms.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand).position;
                        var elbow=arms.GetBoneTransform(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm).position;
                        float ratio=Vector3.Distance(shoulder.position,hand)/(Vector3.Distance(shoulder.position,elbow)+Vector3.Distance(elbow,hand));
                        var towards=((Vector2)cam.WorldToScreenPoint(hand)-(Vector2)cam.WorldToScreenPoint(shoulder.position)).normalized;
                        follows &= ratio>.91f && Vector2.Dot(towards,(pointer-a).normalized)>.91f;
                    }
                }finally{pet.GiftCursor.PointerSample=null;}
                Debug.Log("[YYB music items] "+id+" taken="+(pet.Held==id && pet.Equipped=="" && !prop.activeInHierarchy && pet.GiftCursor.Carried)+" reach="+(pet.Reaching && follows));
                pet.GiveItem();yield return new WaitForSecondsRealtime(.2f);
                Debug.Log("[YYB music items] "+id+" returned="+(pet.Held=="" && pet.Equipped==id && prop.activeInHierarchy));
            }
            wheel.Open();yield return new WaitForSecondsRealtime(.18f);wheel.GetButtonWithId("yyb-items").ExecuteAction();
            yield return new WaitForSecondsRealtime(.24f);
            var putAway=GameObject.Find("YYB Action Panel").GetComponentsInChildren<Button>().FirstOrDefault(button=>button.name=="putback");
            if(putAway)putAway.onClick.Invoke();
            yield return null;Debug.Log("[YYB music items] "+id+" put away from menu="+(putAway!=null && !prop.activeInHierarchy));
        }
        pet.PickItem("guitar");pet.GiveItem();
        pet.PickItem("leek");pet.GiveItem();yield return null;
        Debug.Log("[YYB music items] swap stows old prop="+(pet.Equipped=="leek" && pet.Held=="" && !GameObject.Find("YYB gift guitar")));
        pet.PickItem("");pet.PickItem("leek");
        Debug.Log("[YYB music items] equipped tray icon takes back="+(pet.Held=="leek" && pet.Equipped=="" && pet.Reaching));
        pet.PutAway();
        Debug.Log("[YYB music items] finished");
    }
}
