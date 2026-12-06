using System;
using System.Collections;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UniVRM10;

// Exercise the actual full-screen toggle, its rendering camera, and the same close-up tap/hold route as real input.
public static class CloseupProbe
{
    struct Bounds {public int l,t,r,b;}
    [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out Bounds b);
    static Vector2 Feature(Vrm10Instance vrm,Camera cam,float side,float vertical)
    {
        var l=vrm.Humanoid.GetBoneTransform(HumanBodyBones.LeftEye).position;
        var r=vrm.Humanoid.GetBoneTransform(HumanBodyBones.RightEye).position;
        var basis=vrm.Runtime.LookAt.LookAtOriginTransform;
        float span=Vector3.Distance(l,r);
        return cam.WorldToScreenPoint((l+r)*.5f+span*(basis.forward*.68f+basis.up*vertical+cam.transform.right*side));
    }
    static bool VisiblePixel(Texture2D sample,Vector2 p)
    {
        if(p.x<1 || p.y<1 || p.x>=Screen.width-2 || p.y>=Screen.height-2)return false;
        sample.ReadPixels(new Rect((int)p.x-1,(int)p.y-1,3,3),0,0,false);sample.Apply();
        return sample.GetPixels32().Any(c=>Math.Max(c.r,Math.Max(c.g,c.b))>30);
    }
    static float Morph(SkinnedMeshRenderer skin,params string[] suffixes)
    {
        float peak=0;
        for(int i=0;i<skin.sharedMesh.blendShapeCount;i++){
            var name=skin.sharedMesh.GetBlendShapeName(i);
            if(suffixes.Any(s=>name==s || name.EndsWith("."+s,StringComparison.Ordinal)))peak=Mathf.Max(peak,skin.GetBlendShapeWeight(i));
        }
        return peak;
    }
    public static IEnumerator Run(Vrm10Instance vrm,BodyTouch touch,AudioSource voice,bool faceChecks=true)
    {
        var mode=AvatarBigScreenHandler.ActiveHandlers.FirstOrDefault(m=>m && m.avatarAnimator && m.avatarAnimator.GetComponentInChildren<Vrm10Instance>()==vrm);
        if(!mode){Debug.LogError("[YYB closeup] missing native handler");yield break;}
        var driver=mode.avatarAnimator.GetComponent<CloseupTouchDriver>();bool entered=!touch.Closeup;
        var skin=vrm.GetComponentsInChildren<SkinnedMeshRenderer>().OrderByDescending(s=>s.sharedMesh.blendShapeCount).First();
        float volume=voice.volume;voice.volume=0;
        IntPtr handle;using(var p=System.Diagnostics.Process.GetCurrentProcess())handle=p.MainWindowHandle;
        Bounds original,after;bool haveBounds=GetWindowRect(handle,out original),clicked=false;
        var nativeCam=mode.MainCamera;
        float lens=nativeCam.orthographic?nativeCam.orthographicSize:nativeCam.fieldOfView;
        float savedSize=SaveLoadHandler.Instance.data.avatarSize;
        var sample=new Texture2D(3,3,TextureFormat.RGB24,false);
        try{
            if(entered)mode.ToggleBigScreenFromUI();
            yield return new WaitForSecondsRealtime(2);
            var camera=mode.MainCamera;
            var controller=mode.avatarAnimator.GetComponent<AvatarAnimatorController>();
            Debug.Log("[YYB closeup] native="+touch.Closeup+" driver="+(driver && driver.Driving)+" dragBlocked="+(controller && controller.BlockDraggingOverride)+" menu="+MenuActions.IsAnyMenuOpen()+" camera="+camera.name);
            yield return new WaitForEndOfFrame();
            Vector2 start=Vector2.zero;bool found=false;PetPart grab=PetPart.None;
            foreach(var part in new[]{PetPart.Chest,PetPart.LeftTail,PetPart.RightTail,PetPart.Torso})
                if(touch.TrySample(camera,part,out start) && VisiblePixel(sample,start)){found=true;grab=part;break;}
            Vector2 panBefore=driver.PanOffset;
            var anchor=vrm.Humanoid.GetBoneTransform(HumanBodyBones.Head).position;
            Vector2 before=camera.WorldToScreenPoint(anchor);
            var delta=new Vector2(before.x>Screen.width*.5f ? -78:78,35);
            if(found){
                float now=Time.unscaledTime;
                driver.PointerAt(camera,start,start,now,true,true,false,false);
                driver.PointerAt(camera,start+delta,start+delta,now+.12f,false,true,false,false);
                driver.PointerAt(camera,start+delta,start+delta,now+.16f,false,false,true,false);
            }
            Vector2 moved=(Vector2)camera.WorldToScreenPoint(anchor)-before;
            yield return new WaitForEndOfFrame();
            bool persisted=(driver.PanOffset-panBefore-delta).sqrMagnitude<4;
            Debug.Log("[YYB closeup pan] part="+grab+" renderedPixel="+found+" actual="+moved+" heldAfterRelease="+persisted+
                " pass="+(found && (moved-delta).sqrMagnitude<4 && persisted));
            if(faceChecks){
            for(int i=0;i<5;i++){
                var target=new[]{PetPart.Crown,PetPart.Face,PetPart.Face,PetPart.Nose,PetPart.Chin}[i];
                float x=new[]{0f,-.68f,.68f,0f,0f}[i],y=new[]{1.04f,-.28f,-.28f,-.4f,-1.04f}[i];
                yield return new WaitForEndOfFrame();
                Vector2 p=Feature(vrm,camera,x,y);PetPart hit=touch.Pick(camera,p);
                float now=Time.unscaledTime;
                bool blocked=MenuActions.IsAnyMenuOpen() || TutorialMenu.IsActive;
                driver.PointerAt(camera,p,p,now-.27f,false,false,false,blocked);
                driver.PointerAt(camera,p,p,now,true,true,false,blocked);
                bool hinted=driver.Hint.Length>0;
                driver.PointerAt(camera,p,p,now+.05f,false,false,true,blocked);
                bool accepted=touch.LastAccepted==target && touch.Current==target && Mathf.Abs(touch.Age+.05f)<.02f;
                string[] shapes=i==0 ? new[]{"笑い","まばたき","にっこり"} : i==1 || i==2 ? new[]{"ウィンク","ウィンク右"} : i==3 ? new[]{"びっくり","う"} : new[]{"なごみ","にっこり"};
                float peak=0,firstFrameAge=0;int frames=0;
                // A blocking GPU readback and a single delayed frame can skip the whole blink.
                // Measure the real mesh as frames arrive, and inspect the rendered pixels afterwards.
                do {
                    yield return new WaitForEndOfFrame();
                    frames++;float age=touch.Age;if(frames==1)firstFrameAge=age;
                    if(touch.Current!=target)break;
                    if(age>=.1f)peak=Mathf.Max(peak,Morph(skin,shapes));
                } while(accepted && peak<35 && Time.unscaledTime-now<1.4f);
                bool visible=VisiblePixel(sample,Feature(vrm,camera,x,y));
                Debug.Log(string.Format(CultureInfo.InvariantCulture,"[YYB closeup] {0} target={1} hit={2} visible={3} mesh={4:F1} response={5} hint={6} xy={7:F0},{8:F0} accepted={9} frames={10} firstAge={11:F3}",i,target,hit,visible,peak,accepted && peak>=35,hinted,p.x,p.y,accepted,frames,firstFrameAge));
                if(i==2)MenuProbe.FramePicture("pet-closeup-wink",new Rect(0,0,Screen.width,Screen.height));
                yield return new WaitForSecondsRealtime(1.15f);
            }
            Vector2 head=Feature(vrm,camera,0,1.02f);float at=Time.unscaledTime;
            touch.ClosePointer(camera,head,head,at,true,true,false,false);
            touch.ClosePointer(camera,head,head,at+.52f,false,true,false,false);
            touch.ClosePointer(camera,head,head,at+.61f,false,false,true,false);
            yield return new WaitForSecondsRealtime(.30f);yield return new WaitForEndOfFrame();
            Debug.Log("[YYB closeup] held stroke="+(touch.Current==PetPart.Stroke && Morph(skin,"まばたき","笑い")>35));
            touch.EndClosePointer();
            }
            if(entered && driver.ReturnButton){
                clicked=ChatVoiceProbe.Click((RectTransform)driver.ReturnButton.transform,.5f);
                yield return new WaitForSecondsRealtime(2.1f);yield return new WaitForEndOfFrame();
                var visible=new DanceViewport().VisibleRect();var h=vrm.Humanoid;
                bool whole=new[]{HumanBodyBones.Head,HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot}.All(n=>visible.Contains(nativeCam.WorldToScreenPoint(h.GetBoneTransform(n).position)));
                bool bounds=haveBounds && GetWindowRect(handle,out after) && original.l==after.l && original.t==after.t && original.r==after.r && original.b==after.b;
                bool drag=controller && !controller.BlockDraggingOverride;
                bool optical=Mathf.Abs(lens-(nativeCam.orthographic?nativeCam.orthographicSize:nativeCam.fieldOfView))<.015f;
                bool size=Mathf.Abs(savedSize-SaveLoadHandler.Instance.data.avatarSize)<.001f;
                Debug.Log("[YYB closeup exit] button="+clicked+" bounds="+bounds+" whole="+whole+" drag="+drag+" lens="+optical+" size="+size+" pass="+
                    (clicked && bounds && whole && drag && optical && size && !touch.Closeup && driver.PanOffset.sqrMagnitude<.001f));
            }
        } finally {
            voice.volume=volume;UnityEngine.Object.Destroy(sample);
            if(entered && touch.Closeup)mode.ToggleBigScreenFromUI();
        }
        yield return new WaitForSecondsRealtime(1.7f);
        Debug.Log("[YYB closeup] restored="+(touch.Closeup!=entered)+" panCleared="+(!entered || driver.PanOffset.sqrMagnitude<.001f));
    }
}
