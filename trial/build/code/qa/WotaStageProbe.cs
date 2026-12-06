using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using Kirurobo;

static class WotaStageProbe
{
    sealed class Preview {
        readonly Texture2D source,small;
        readonly RenderTexture buffer;
        readonly Rect crop;
        public readonly string Folder;
        int count;
        readonly List<string> frameTimes=new List<string>{"frame,beat"};
        public Preview(Camera cam,Transform head,Transform hips,Transform left,Transform right){
            Vector2 eye=cam.WorldToScreenPoint(head.position);
            float floor=Mathf.Min(cam.WorldToScreenPoint(left.position).y,cam.WorldToScreenPoint(right.position).y);
            float height=Mathf.Max(60,eye.y-floor);
            int w=(int)Mathf.Min(Screen.width,height*1.61f),h=(int)Mathf.Min(Screen.height,height*1.87f);
            var center=cam.WorldToScreenPoint(hips.position);
            crop=new Rect(Mathf.Clamp(Mathf.Round(center.x-w*.5f),0,Screen.width-w),
                Mathf.Clamp(Mathf.Round(floor-height*.27f),0,Screen.height-h),w,h);
            source=new Texture2D(w,h,TextureFormat.RGB24,false);
            int previewHeight=Math.Min(720,h);
            int scaledWidth=Mathf.Max(120,Mathf.RoundToInt(previewHeight*(float)w/h));
            buffer=RenderTexture.GetTemporary(scaledWidth,previewHeight,0,RenderTextureFormat.ARGB32);
            small=new Texture2D(scaledWidth,previewHeight,TextureFormat.RGB24,false);
            Debug.Log("[YYB stage crop] rect="+crop+" screen="+Screen.width+"x"+Screen.height+" standingHeight="+height+" orthographic="+cam.orthographic);
            Folder=Path.Combine(Path.GetTempPath(),"yyb-wota-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(Folder);
        }
        public void Frame(float beat){
            source.ReadPixels(crop,0,0,false);source.Apply();
            var old=RenderTexture.active;
            try{Graphics.Blit(source,buffer);RenderTexture.active=buffer;
                small.ReadPixels(new Rect(0,0,small.width,small.height),0,0,false);small.Apply();
            }finally{RenderTexture.active=old;}
            frameTimes.Add(count+","+beat.ToString("F4",CultureInfo.InvariantCulture));
            File.WriteAllBytes(Path.Combine(Folder,(count++).ToString("D3")+".png"),ImageConversion.EncodeToPNG(small));
        }
        public void Close(){
            File.WriteAllText(Path.Combine(Folder,"frame-times.csv"),string.Join("\n",frameTimes.ToArray()));
            UnityEngine.Object.Destroy(source);UnityEngine.Object.Destroy(small);RenderTexture.ReleaseTemporary(buffer);
        }
    }
    static float Bend(Transform thigh,Transform shin,Transform ankle){
        float dot=Vector3.Dot((shin.position-thigh.position).normalized,(ankle.position-shin.position).normalized);
        return Mathf.Acos(Mathf.Clamp(dot,-1,1))*GazeRange.DegreesPerRadian;
    }
    static float Margin(Camera cam,Rect visible,Vector3 point){
        var p=cam.WorldToScreenPoint(point);
        return Mathf.Min(p.x-visible.xMin,visible.xMax-p.x,p.y-visible.yMin,visible.yMax-p.y);
    }
    // Release in the same Unity frame so the native Animator cannot mask any unrestored bone.
    static bool ReleasesPose(PetActions pet,Camera cam,Transform[] joints){
        var local=new Quaternion[joints.Length];
        for(int i=0;i<joints.Length;i++)local[i]=joints[i].localRotation;
        var hips=joints[0];var original=hips.localPosition;
        pet.Sticks.Trigger(2);pet.Sticks.Pose(cam,0,false,1,false,true);
        pet.Sticks.RestoreBody();pet.Sticks.Pose(cam,1.4f,false,1,false,true);
        float moved=(hips.localPosition-original).magnitude;
        pet.Sticks.Hide();pet.Sticks.CancelTechnique();
        string failed="";float worst=1;
        for(int i=0;i<joints.Length;i++){
            float dot=Mathf.Abs(Quaternion.Dot(local[i],joints[i].localRotation));
            if(dot<.999999f){failed+=" "+joints[i].name;worst=Mathf.Min(worst,dot);}
        }
        float residual=(hips.localPosition-original).magnitude;
        Debug.Log("[YYB stage bones] moved="+moved+" residual="+residual+" worstDot="+worst+" joints="+failed);
        return moved>.0001f && residual<.000032f && failed=="";
    }
    static bool Sitting(PetActions pet,Camera cam,Transform hips){
        pet.PickItem("lightstick");pet.GiveItem();pet.Sticks.Trigger(2);
        float now=Time.unscaledTime*2.22f;
        pet.Sticks.Pose(cam,now-1.8f,false,1,false,true);pet.Sticks.RestoreBody();
        var at=hips.localPosition;var rot=hips.localRotation;
        bool seated=pet.Actor.GetBool("isSitting");
        try{
            pet.Actor.SetBool("isSitting",true);pet.PoseGift(cam);
            return (at-hips.localPosition).sqrMagnitude<1e-9f && Mathf.Abs(Quaternion.Dot(rot,hips.localRotation))>.999999f;
        }finally{pet.PutAway();pet.Actor.SetBool("isSitting",seated);}
    }
    static IEnumerator Music(PetActions pet,Camera cam,Transform left,Transform right,float width,bool piano,WotaArmProbe arms){
        if(piano)pet.StartPiano();else pet.StartPad();
        if(!piano)pet.Pad.Select(1,false);
        float until=Time.realtimeSinceStartup+18;
        while(!(piano?pet.Piano.Ready:pet.Pad.Ready) && Time.realtimeSinceStartup<until)yield return null;
        var settings=SaveLoadHandler.Instance.data;float volume=settings.petVolume;
        try{
            settings.petVolume=0;
            if(piano)pet.Piano.Begin(PianoMode.Performance,0);else pet.Pad.Play();
        }finally{settings.petVolume=volume;}
        bool started=piano?pet.Piano.Open && pet.Piano.Mode==PianoMode.Performance:pet.Pad.State==PadState.Playing;
        float min=100,max=0,edge=Screen.height;
        var viewport=new DanceViewport();
        Transform stickL=null,stickR=null;
        var toeL=pet.Actor.GetBoneTransform(HumanBodyBones.LeftToes);var toeR=pet.Actor.GetBoneTransform(HumanBodyBones.RightToes);
        bool fanClear=true;float nextSample=0;
        until=Time.realtimeSinceStartup+2.45f;
        while(started && Time.realtimeSinceStartup<until){
            yield return new WaitForEndOfFrame();
            float s=Mathf.Abs(Vector3.Dot(left.position-right.position,cam.transform.right))/width;
            min=Mathf.Min(s,min);max=Mathf.Max(s,max);
            float beat=piano?pet.Piano.WotaBeat:(pet.Pad.Clock-pet.Pad.Chart.Start)/pet.Pad.Chart.Beat+4;
            if(beat>.24f){
                arms.Motion();
                if(beat>=nextSample){arms.Sample(beat);nextSample=beat+.24f;}
            }
            if(beat>.8f && beat<6){
                if(!stickL || !stickR){
                    var a=GameObject.Find("YYB gift lightstick L");var b=GameObject.Find("YYB gift lightstick R");
                    if(a && b){stickL=a.transform;stickR=b.transform;}
                }
                if(stickL && stickR){
                    var rect=viewport.VisibleRect();
                    edge=Mathf.Min(edge,Margin(cam,rect,toeL.position),Margin(cam,rect,toeR.position),
                        Margin(cam,rect,stickL.TransformPoint(Vector3.up*1.12f)),Margin(cam,rect,stickR.TransformPoint(Vector3.up*1.12f)));
                }
                if(!piano && GameObject.Find("YYB Sakura fan"))fanClear=false;
            }
        }
        bool automatic=started && pet.Sticks.Technique<0 && max-min>.58f && edge>=2 && stickL && stickR && fanClear;
        pet.Wota(1);bool overrides=pet.Sticks.Technique==1;
        float switchStart=Time.unscaledTime;
        for(int i=0;i<12;i++){
            yield return new WaitForSecondsRealtime(.056f);yield return new WaitForEndOfFrame();
            arms.Sample(Time.unscaledTime-switchStart);arms.Motion();
        }
        arms.Report(piano?"piano+switch":"pad+switch");
        pet.LeaveGame();yield return new WaitForSecondsRealtime(.4f);
        bool leftGame=!pet.Pad.Open && !pet.Piano.Open && pet.Sticks.Technique<0;
        Debug.Log("[YYB stage music] "+(piano?"piano":"pad")+" footTravel="+(max-min)+" frameMargin="+edge+" fanClear="+fanClear+
            " automatic="+automatic+" override="+overrides+" left="+leftGame);
    }
    static IEnumerator Seated(PetActions pet,WotaArmProbe arms){
        var actor=pet.Actor;var dock=actor.GetComponent<AvatarTaskbarController>();
        bool enabled=dock && dock.enabled,wasSeated=actor.GetBool("isSitting");
        try{
            if(dock)dock.enabled=false;
            actor.SetBool("isSitting",true);
            float until=Time.realtimeSinceStartup+8;
            while(!actor.GetCurrentAnimatorStateInfo(0).IsName("Sitting") && Time.realtimeSinceStartup<until)yield return null;
            pet.PickItem("lightstick");pet.GiveItem();pet.Wota(2);
            float start=Time.unscaledTime,next=0;bool sitting=true;
            while(Time.unscaledTime-start<2.35f){
                yield return new WaitForEndOfFrame();float t=Time.unscaledTime-start;
                sitting &= actor.GetCurrentAnimatorStateInfo(0).IsName("Sitting");
                arms.Motion();if(t>=next){arms.Sample(t*2.22f);next=t+.10f;}
            }
            arms.Report("seated");Debug.Log("[YYB arm seat] nativeSitting="+sitting);
        }finally{
            pet.PutAway();actor.SetBool("isSitting",wasSeated);
            if(dock)dock.enabled=enabled;
        }
    }
    public static IEnumerator Run(){
        var pet=PetActions.Current;while(pet==null){yield return null;pet=PetActions.Current;}
        var actor=pet.Actor;var cam=Camera.main;
        float deadline=Time.realtimeSinceStartup+32;
        while(!actor.GetCurrentAnimatorStateInfo(0).IsName("Idle") && Time.realtimeSinceStartup<deadline)yield return null;
        var arms=new WotaArmProbe(actor.GetComponentInChildren<UniVRM10.Vrm10Instance>());
        var lens=cam.orthographic?cam.orthographicSize:cam.fieldOfView;
        pet.PickItem("lightstick");pet.GiveItem();yield return new WaitForSecondsRealtime(.65f);
        var l=GameObject.Find("YYB gift lightstick L");var r=GameObject.Find("YYB gift lightstick R");
        if(!l || !r){Debug.LogError("[YYB stage] no sticks");yield break;}
        Func<HumanBodyBones,Transform> bone=actor.GetBoneTransform;
        var hips=bone(HumanBodyBones.Hips);var head=bone(HumanBodyBones.Head);
        var al=bone(HumanBodyBones.LeftFoot);var ar=bone(HumanBodyBones.RightFoot);
        var ul=bone(HumanBodyBones.LeftUpperLeg);var ur=bone(HumanBodyBones.RightUpperLeg);
        var kl=bone(HumanBodyBones.LeftLowerLeg);var kr=bone(HumanBodyBones.RightLowerLeg);
        var tl=bone(HumanBodyBones.LeftToes);var tr=bone(HumanBodyBones.RightToes);
        var viewport=new DanceViewport();
        float width=Vector3.Distance(bone(HumanBodyBones.LeftUpperArm).position,bone(HumanBodyBones.RightUpperArm).position);
        var win=UniWindowController.current;var windowAt=win?win.windowPosition:Vector2.zero;
        var pivot=actor.transform.position;
        string traceFolder=Path.Combine(Path.GetTempPath(),"yyb-wota-trace-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(traceFolder);
        for(int move=0;move<4;move++){
            var side=cam.transform.right;var up=cam.transform.up;
            var h=hips.position;float x0=0,x1=0,y0=0,y1=0,knee0=180,knee1=0,spread0=100,spread1=0,high=-100,low=100;
            float yaw0=180,yaw1=-180,slide=0,edge=Screen.width+Screen.height;bool planted=false;
            Vector3 plantL=Vector3.zero,plantR=Vector3.zero;
            bool accepted=false;float nextArms=0;int frames=0,lastFilmTick=-1;
            var sweep=new WotaSweepProbe(cam,arms,l.transform,r.transform,width);
            var preview=move==2?new Preview(cam,head,hips,al,ar):null;
            try{
                yield return DancePadProbe.NumberKey(move);
                if(!pet.GiftCursor.Focused || pet.Sticks.Technique!=move)pet.Wota(move);
                accepted=pet.Sticks.Technique==move;
                float start=Time.unscaledTime;
                while(Time.unscaledTime-start<WotaTechnique.Beats(move)/2.22f+.12f){
                    yield return new WaitForEndOfFrame();frames++;
                    float x=Vector3.Dot(hips.position-h,side)/width;x0=Mathf.Min(x0,x);x1=Mathf.Max(x1,x);
                    float y=Vector3.Dot(hips.position-h,up)/width;y0=Mathf.Min(y0,y);y1=Mathf.Max(y1,y);
                    float bend=Mathf.Max(Bend(ul,kl,al),Bend(ur,kr,ar));
                    knee0=Mathf.Min(knee0,bend);knee1=Mathf.Max(knee1,bend);
                    float spread=Mathf.Abs(Vector3.Dot(al.position-ar.position,side))/width;
                    spread0=Mathf.Min(spread0,spread);spread1=Mathf.Max(spread1,spread);
                    float turn=Mathf.Asin(Mathf.Clamp(Vector3.Dot((ul.position-ur.position).normalized,cam.transform.forward),-1,1))*GazeRange.DegreesPerRadian;
                    yaw0=Mathf.Min(yaw0,turn);yaw1=Mathf.Max(yaw1,turn);
                    float phase=(Time.unscaledTime-start)*2.22f;
                    arms.Motion();
                    if(phase>=nextArms){arms.Sample(phase);nextArms=phase+.18f;}
                    if(phase>2.25f && phase<5.5f){
                        if(!planted){plantL=al.position;plantR=ar.position;planted=true;}
                        slide=Mathf.Max(slide,Vector3.Distance(al.position,plantL)/width,Vector3.Distance(ar.position,plantR)/width);
                    }
                    var tipL=l.transform.TransformPoint(Vector3.up*1.12f);var tipR=r.transform.TransformPoint(Vector3.up*1.12f);
                    sweep.Observe(phase,tipL,tipR);
                    if(phase>.72f && phase<WotaTechnique.Beats(move)-1.1f){
                        var visible=viewport.VisibleRect();
                        edge=Mathf.Min(edge,Margin(cam,visible,tipL),Margin(cam,visible,tipR),Margin(cam,visible,tl.position),Margin(cam,visible,tr.position));
                    }
                    high=Mathf.Max(high,Vector3.Dot(tipL-head.position,up)/width,Vector3.Dot(tipR-head.position,up)/width);
                    low=Mathf.Min(low,Vector3.Dot(tipL-hips.position,up)/width,Vector3.Dot(tipR-hips.position,up)/width);
                    int filmTick=Mathf.FloorToInt(phase*6);
                    if(preview!=null && filmTick>lastFilmTick){preview.Frame(phase);lastFilmTick=filmTick;}
                }
            }finally{if(preview!=null){preview.Close();Debug.Log("[YYB stage preview] "+preview.Folder);}}
            arms.Report("key="+(move+1));
            sweep.Report(traceFolder,move,WotaTechnique.Beats(move));
            float drop=y1-y0;
            bool big=accepted && frames>=20 && x1-x0>.55f && drop>.28f && spread1-spread0>.58f && knee1-knee0>19 &&
                planted && slide<.13f && yaw1-yaw0>12 && edge>=2 && (move!=2 || high>.70f && low<-.15f);
            Debug.Log("[YYB full body] key="+(move+1)+" accepted="+accepted+" hipSweep="+(x1-x0)+" hipDrop="+drop+
                " step="+(spread1-spread0)+" kneeRange="+(knee1-knee0)+" hipTurn="+(yaw1-yaw0)+" plantedDrift="+slide+
                " aboveHead="+high+" belowHip="+low+" frameMargin="+edge+" frames="+frames+" pass="+big);
        }
        Debug.Log("[YYB sweep traces] "+traceFolder);
        pet.PutAway();yield return new WaitForSecondsRealtime(.5f);
        bool clean=!l.activeInHierarchy && !r.activeInHierarchy && pet.Sticks.Technique<0;
        bool stayed=Vector3.Distance(actor.transform.position,pivot)<width*.02f && (!win || (win.windowPosition-windowAt).sqrMagnitude<2) &&
            Mathf.Abs(lens-(cam.orthographic?cam.orthographicSize:cam.fieldOfView))<.001f;
        Debug.Log("[YYB stage] release="+clean+" anchored="+stayed+" finished");
        bool restored=ReleasesPose(pet,cam,new[]{hips,bone(HumanBodyBones.Chest),ul,kl,al,ur,kr,ar,
            bone(HumanBodyBones.LeftUpperArm),bone(HumanBodyBones.LeftLowerArm),bone(HumanBodyBones.LeftHand),
            bone(HumanBodyBones.RightUpperArm),bone(HumanBodyBones.RightLowerArm),bone(HumanBodyBones.RightHand)});
        Debug.Log("[YYB stage restore] nativePose="+restored);
        Debug.Log("[YYB stage seat] keepsSeat="+Sitting(pet,cam,hips));
        yield return Music(pet,cam,al,ar,width,false,arms);
        yield return Music(pet,cam,al,ar,width,true,arms);
        yield return Seated(pet,arms);
        Debug.Log("[YYB stage suite] finished");
    }
}
