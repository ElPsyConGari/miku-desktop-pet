using System;
using System.Collections;
using System.IO;
using System.Linq;
using UniVRM10;
using UnityEngine;

// Exercise the pointer owner from a visible shin through a held pose and release.
// Sample both visible leg meshes and both skirt materials inside the render callback.
static class DragClothProbe
{
    internal static IEnumerator Run(Vrm10Instance avatar,BodyTouch touch){
        var cam=Camera.main;var actor=PetActions.Current.Actor;var cloth=touch.Limbs.Cloth;
        var h=avatar.Humanoid;
        var hip=h.GetBoneTransform(HumanBodyBones.Hips);var spine=h.GetBoneTransform(HumanBodyBones.Spine);
        var head=h.GetBoneTransform(HumanBodyBones.Head);
        var geometry=new[]{LegClothProbe.ContactGeometry.Build(avatar,true,true,true),LegClothProbe.ContactGeometry.Build(avatar,false,true,true)};
        var hem=LegClothProbe.Hem.Find(avatar);
        if(geometry.Any(g=>g==null) || hem.Length!=16){Debug.LogError("[YYB drag skirt] missing displayed mesh");yield break;}
        float end=Time.realtimeSinceStartup+40;
        while(!actor.GetCurrentAnimatorStateInfo(0).IsName("Idle") && Time.realtimeSinceStartup<end)yield return null;
        var observe=cloth.ObserveRender;
        int total=0,rawHits=0,hits=0;bool stable=true;
        var dock=actor.GetComponent<AvatarTaskbarController>();
        bool docking=dock && dock.enabled,wasSeated=actor.GetBool("isSitting");
        try{
            foreach(bool seated in new[]{false,true}){
                if(seated){
                    if(dock)dock.enabled=false;actor.SetBool("isSitting",true);
                    end=Time.realtimeSinceStartup+8;
                    while(!actor.GetCurrentAnimatorStateInfo(0).IsName("Sitting") && Time.realtimeSinceStartup<end)yield return null;
                    stable &= actor.GetCurrentAnimatorStateInfo(0).IsName("Sitting");
                }
                foreach(bool left in new[]{true,false}){
                    var side=left?PetPart.LeftLeg:PetPart.RightLeg;
                    var thigh=h.GetBoneTransform(left?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg);
                    var shin=h.GetBoneTransform(left?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg);
                    var foot=h.GetBoneTransform(left?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot);
                    foreach(string path in seated?new[]{"up","cross","max"}:new[]{"up","cross","out","max","maxOut"}){
                        yield return new WaitForSecondsRealtime(.25f);yield return new WaitForEndOfFrame();
                        Vector2 start=Vector2.Lerp(cam.WorldToScreenPoint(foot.position),cam.WorldToScreenPoint(shin.position),.50f);
                        if(touch.Pick(cam,start)!=side && !touch.TrySample(cam,side,out start)){
                            stable=false;Debug.LogError("[YYB drag path] missing grab "+side);continue;
                        }
                        var center=cam.WorldToScreenPoint(hip.position);
                        float size=Vector2.Distance(center,cam.WorldToScreenPoint(head.position));
                        float sign=cam.WorldToScreenPoint(thigh.position).x>=center.x?1:-1;
                        bool maximum=path.StartsWith("max",StringComparison.Ordinal);
                        float width=path=="cross"?-.63f:path=="out"?.51f:path=="maxOut"?.85f:0;
                        var target=new Vector2(sign*width,maximum?2.30f:path=="out"?.65f:.85f)*size;
                        var before=new Vector3[hem.Length];
                        float length=Vector3.Distance(thigh.position,shin.position),lift=0,heldLift=0;
                        bool sample=false,observed=false;int raw=0,shown=0,a=0,b=0;string stages="";
                        int captured=0,samples=0;
                        float mostArea=1,leastArea=1,mostStretch=0,raised=0,heldHeight=-10;
                        cloth.ObserveRender=pre=>{
                            if(!sample)return;
                            if(pre){
                                raw=geometry[0].Crossings()+geometry[1].Crossings();
                                for(int i=0;i<hem.Length;i++)before[i]=hem[i].World();
                            }else{
                                a=geometry[0].Crossings(true);b=geometry[1].Crossings(true);shown=a+b;
                                var up=(spine.position-hip.position).normalized;lift=0;
                                for(int i=0;i<hem.Length;i++)lift=Mathf.Max(lift,Vector3.Dot(hem[i].World(cloth)-before[i],up)/length);
                                observed=true;sample=false;
                            }
                        };
                        LimbProbe.PressAt(touch,start);yield return new WaitForSecondsRealtime(.09f);
                        bool noPressFold=!cloth.enabled;
                        float footHeight=Vector3.Dot(foot.position-thigh.position,(spine.position-hip.position).normalized);
                        float[] levels={.22f,.52f,1,1,.68f,.22f};
                        for(int i=0;i<levels.Length;i++){
                            LimbProbe.DragTo(start+target*levels[i]);
                            yield return new WaitForSecondsRealtime(i==3?.46f:.08f);
                            bool failed=false;
                            for(int s=0;s<2;s++){
                                observed=false;sample=true;yield return null;yield return new WaitForEndOfFrame();
                                if(!observed){
                                    raw=geometry[0].Crossings()+geometry[1].Crossings();
                                    a=geometry[0].Crossings(true);b=geometry[1].Crossings(true);shown=a+b;lift=0;sample=false;
                                }
                                if(touch.Limbs.Captured==side)captured++;
                                mostArea=Mathf.Max(mostArea,geometry[0].AreaRatio);leastArea=Mathf.Min(leastArea,geometry[0].AreaRatio);
                                mostStretch=Mathf.Max(mostStretch,geometry[0].StretchedFraction);
                                raised=Mathf.Max(raised,(Vector3.Dot(foot.position-thigh.position,(spine.position-hip.position).normalized)-footHeight)/length);
                                if(i==3){
                                    heldLift=Mathf.Max(heldLift,lift);
                                    heldHeight=Mathf.Max(heldHeight,Vector3.Dot(foot.position-thigh.position,(spine.position-hip.position).normalized)/length);
                                    if(s==0 && left && maximum){
                                        geometry[0].SavePose(geometry[1],actor,"drag-"+(seated?"seated-":"standing-")+path,0);
                                    }
                                }
                                if(shown>0 && !failed){stages+=" "+i+"="+a+"/"+b;failed=true;}
                                rawHits+=raw;hits+=shown;total++;samples++;
                            }
                        }
                        LimbProbe.LiftButton();yield return new WaitForSecondsRealtime(1.35f);yield return new WaitForEndOfFrame();
                        bool settled=!cloth.enabled && touch.Limbs.Captured==PetPart.None;
                        bool held=heldLift>.055f;
                        // An idle animation can start with an already bent leg. Require a substantial
                        // held rise or an ankle within .08 thigh lengths of the garment's -.72 limit.
                        bool reach=seated || !maximum || heldHeight-footHeight/length>.65f || heldHeight>=-.80f;
                        bool fabric=mostArea<1.07f && leastArea>.93f && mostStretch<.055f;
                        bool pass=noPressFold && settled && held && samples==captured && fabric && reach;
                        Debug.Log("[YYB drag fabric] "+(seated?"seated ":"standing ")+side+"/"+path+" area="+leastArea.ToString("F3")+".."+mostArea.ToString("F3")+" stretched="+mostStretch.ToString("F3")+" startHeight="+(footHeight/length).ToString("F2")+" ankleRise="+raised.ToString("F2")+" heldHeight="+heldHeight.ToString("F2")+" pass="+fabric);
                        stable &= pass;
                        Debug.Log("[YYB drag path] "+(seated?"seated ":"standing ")+side+"/"+path+" samples="+samples+" heldLift="+heldLift.ToString("F3")+" captured="+captured+" settled="+settled+" contactStages="+stages+" response="+pass);
                        cloth.ObserveRender=null;LimbProbe.EndInput(touch);
                    }
                }
                if(!seated)yield return Record(avatar,touch,result=>stable &= result);
            }
        }finally{cloth.ObserveRender=observe;LimbProbe.EndInput(touch);actor.SetBool("isSitting",wasSeated);if(dock)dock.enabled=docking;}
        Debug.Log("[YYB drag skirt] samples="+total+" nativeFaces="+rawHits+" displayedFaces="+hits+" pass="+(total==192 && rawHits>0 && hits==0 && stable));
    }
    // The visible trim is turquoise. A bone-only correction can pass geometry tests
    // while the GPU still draws the native pose. Look for the actual rim in the frame.
    static int TrimPixels(Color32[] pixels,int width,int height,Rect crop,Vector3 at,int radius){
        int x=Mathf.RoundToInt(at.x-crop.x),y=Mathf.RoundToInt(at.y-crop.y),count=0;
        for(int j=-radius/2;j<=radius;j++)for(int i=-radius;i<=radius;i++){
            if(x+i<0 || y+j<0 || x+i>=width || y+j>=height)continue;
            var c=pixels[(y+j)*width+x+i];
            if(c.g>c.r+31 && c.b>c.r+26 && c.g>110 && c.b>105)count++;
        }
        return count;
    }
    static bool VisibleHem(Camera cam,LegClothProbe.Hem[] hem,Texture2D image,Rect crop,float height){
        var vertices=hem[0].DisplayedVertices();
        var lifted=hem.Select(h=>cam.WorldToScreenPoint(h.Rendered(vertices))).ToArray();
        float front=lifted[0].z,back=front;
        foreach(var p in lifted){front=Mathf.Min(front,p.z);back=Mathf.Max(back,p.z);}
        var pixels=image.GetPixels32();
        int radius=Mathf.Clamp(Mathf.RoundToInt(height*.009f),2,5),moved=0,matched=0,drawnInk=0,nativeInk=0;
        int area=(2*radius+1)*(1+radius+radius/2);
        for(int i=0;i<hem.Length;i++){
            var drawn=lifted[i];var raw=cam.WorldToScreenPoint(hem[i].World());
            if(drawn.z>Mathf.Lerp(front,back,.56f) || drawn.y-raw.y<radius*1.2f)continue;
            int here=TrimPixels(pixels,image.width,image.height,crop,drawn,radius),there=TrimPixels(pixels,image.width,image.height,crop,raw,radius);
            moved++;drawnInk+=here;nativeInk+=there;
            if(here>=area*.23f)matched++;
        }
        bool pass=moved>=2 && matched>=moved*.6f && drawnInk>nativeInk+moved*2;
        Debug.Log("[YYB visible drag hem] frontPanels="+moved+" trimMatched="+matched+" foldedPixels="+drawnInk+" nativePixels="+nativeInk+" pass="+pass);
        return pass;
    }
    static IEnumerator Record(Vrm10Instance avatar,BodyTouch touch,Action<bool> result){
        var cam=Camera.main;var h=avatar.Humanoid;
        var hip=h.GetBoneTransform(HumanBodyBones.Hips);var head=h.GetBoneTransform(HumanBodyBones.Head);
        var knee=h.GetBoneTransform(HumanBodyBones.LeftLowerLeg);var foot=h.GetBoneTransform(HumanBodyBones.LeftFoot);
        var other=h.GetBoneTransform(HumanBodyBones.RightFoot);
        Vector2 skull=cam.WorldToScreenPoint(head.position),pelvis=cam.WorldToScreenPoint(hip.position);
        Vector2 ankle=cam.WorldToScreenPoint(foot.position),second=cam.WorldToScreenPoint(other.position);
        Vector2 start=Vector2.Lerp(ankle,cam.WorldToScreenPoint(knee.position),.45f);
        if(touch.Pick(cam,start)!=PetPart.LeftLeg && !touch.TrySample(cam,PetPart.LeftLeg,out start)){result(false);yield break;}
        float height=Mathf.Max(100,skull.y-Mathf.Min(ankle.y,second.y));
        int width=Mathf.Clamp(Mathf.CeilToInt(height*1.1f),120,Screen.width);
        int tall=Mathf.Clamp(Mathf.CeilToInt(height*1.34f),160,Screen.height);
        var rect=new Rect(Mathf.Clamp(Mathf.Round(pelvis.x-width*.5f),0,Screen.width-width),Mathf.Clamp(Mathf.Round(Mathf.Min(ankle.y,second.y)-height*.12f),0,Screen.height-tall),width,tall);
        var image=new Texture2D(width,tall,TextureFormat.RGB24,false);
        string dir=Path.Combine(Path.GetTempPath(),"yyb-drag-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        var hem=LegClothProbe.Hem.Find(avatar);
        bool visible=false;float high=0,after=0,rest=0;
        var move=new Vector2(ankle.x>=pelvis.x?.65f:-.65f,2.30f)*Vector2.Distance(pelvis,skull);
        try{
            for(int i=0;i<52;i++){
                if(i==5)LimbProbe.PressAt(touch,start);
                if(i>=6 && i<=22)LimbProbe.DragTo(start+move*Mathf.SmoothStep(0,1,(i-6)/16f));
                if(i==32)LimbProbe.LiftButton();
                yield return null;yield return new WaitForEndOfFrame();
                image.ReadPixels(rect,0,0,false);image.Apply();
                if(i==25)visible=VisibleHem(cam,hem,image,rect,height);
                if(i==31 || i==32 || i==51){
                    var vertices=hem[0].DisplayedVertices();
                    float shift=0;foreach(var panel in hem)shift=Mathf.Max(shift,Vector3.Distance(panel.World(),panel.Rendered(vertices)));
                    if(i==31)high=shift;else if(i==32)after=shift;else rest=shift;
                }
                File.WriteAllBytes(Path.Combine(dir,i.ToString("D3")+".png"),ImageConversion.EncodeToPNG(image));
                yield return new WaitForSecondsRealtime(.045f);
            }
            bool returned=high>.0001f && after>high*.01f && rest<high*.015f && touch.Limbs.Captured==PetPart.None;
            Debug.Log("[YYB held skirt release] high="+high+" first="+after+" settled="+rest+" pass="+returned);
            result(visible && returned);
            Debug.Log("[YYB drag preview] "+dir);
        }finally{UnityEngine.Object.Destroy(image);LimbProbe.EndInput(touch);}
    }
}
