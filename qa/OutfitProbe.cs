using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UniVRM10;

public static class OutfitProbe
{
    static void Tap(BodyTouch input,Camera cam,Vector2 p)
    {
        float now=Time.unscaledTime;
        input.Pointer(cam,p,p,now-.08f,true,true,false,false);
        input.Pointer(cam,p,p,now,false,false,true,false);
    }
    static Material Face(Vrm10Instance avatar)
    {
        return avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .SelectMany(s=>s.sharedMaterials).First(m=>m && m.name.StartsWith("face2"));
    }
    static bool CheekTint(Material before,Material after)
    {
        var original=before.mainTexture as Texture2D;
        var tinted=after.mainTexture as Texture2D;
        if(!original || !tinted || original==tinted)return false;
        var dir=Path.Combine(Application.streamingAssetsPath,"YYBFace");
        Texture2D decoded=null;
        try {
            if(!original.isReadable){
                decoded=new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(!ImageConversion.LoadImage(decoded,File.ReadAllBytes(Path.Combine(dir,"face.png"))))return false;
                original=decoded;
            }
            using(var mask=new BinaryReader(File.OpenRead(Path.Combine(dir,"cheeks.bin")))){
                int atlasWidth=mask.ReadInt32();mask.ReadInt32();
                int x=mask.ReadInt32(),y=mask.ReadInt32(),w=mask.ReadInt32(),h=mask.ReadInt32();
                var weights=mask.ReadBytes(w*h);int peak=0;
                for(int i=1;i<weights.Length;i++)if(weights[i]>weights[peak])peak=i;
                var uv=new Vector2((x+peak%w+.5f)/atlasWidth,(y+peak/w+.5f)/original.height);
                Color32 a=original.GetPixelBilinear(uv.x,uv.y),b=tinted.GetPixelBilinear(uv.x,uv.y);
                bool gentle=a.g-b.g>=8 && a.g-b.g<=30 && a.b-b.b>=5 && a.b-b.b<=24 &&
                    Mathf.Abs(a.r-b.r)<=5 && a.a==b.a;
                Debug.Log("[YYB cheek tint] before="+a+" after="+b+" greenDelta="+(a.g-b.g)+" blueDelta="+(a.b-b.b)+" gentle="+gentle);
                return gentle;
            }
        } finally {if(decoded)Object.Destroy(decoded);}
    }
    public static IEnumerator Run(Vrm10Instance avatar,BodyTouch touch)
    {
        var cam=Camera.main;var actor=PetActions.Current.Actor;
        var baseMaterial=Face(avatar);
        Vector2 skirt,chest;
        bool garment=touch.TrySample(cam,PetPart.Skirt,out skirt);
        garment=touch.TrySample(cam,PetPart.Chest,out chest) && garment;
        bool hits=garment && touch.Pick(cam,skirt)==PetPart.Skirt && touch.Pick(cam,chest)==PetPart.Chest;
        for(int i=0;i<12;i++)
            touch.Pointer(cam,skirt,skirt,Time.unscaledTime,false,false,false,false);
        bool gate=!SkirtClick.AllowsNativeHover(true,actor,"Intimate Down") && SkirtClick.AllowsNativeHover(true,actor,"Head");
        bool clear=!actor.GetBool("IntimeRegion") && gate;
        float now=Time.unscaledTime;
        touch.Pointer(cam,chest,chest,now-.22f,true,true,false,false);
        Vector2 far=chest+new Vector2(80,0);
        bool drag=touch.Pointer(cam,far,far,now-.10f,false,true,false,false);
        touch.Pointer(cam,far,far,now,false,false,true,false);
        bool dragClean=Face(avatar)==baseMaterial && !avatar.GetComponent<PetOutfitTouch>();
        Tap(touch,cam,chest);
        yield return new WaitForSecondsRealtime(.34f);yield return new WaitForEndOfFrame();
        var effect=avatar.GetComponent<PetOutfitTouch>();
        var shown=Face(avatar);
        bool colored=effect && effect.Level>8 && shown!=baseMaterial && CheekTint(baseMaterial,shown);
        Vector2 eye=cam.WorldToScreenPoint(avatar.Humanoid.GetBoneTransform(HumanBodyBones.LeftEye).position);
        Vector2 other=cam.WorldToScreenPoint(avatar.Humanoid.GetBoneTransform(HumanBodyBones.RightEye).position);
        Vector2 center=(eye+other)*.5f;
        int radius=Mathf.Clamp((int)(Vector2.Distance(eye,other)*1.9f),20,Screen.height/3);
        var rect=new Rect(Mathf.Clamp((int)center.x-radius,0,Screen.width-2*radius),Mathf.Clamp((int)center.y-radius,0,Screen.height-2*radius),radius*2,radius*2);
        MenuProbe.FramePicture("pet-cheeks",rect);
        yield return new WaitForSecondsRealtime(2.15f);
        bool restored=Face(avatar)==baseMaterial;
        hits=touch.TrySample(cam,PetPart.Skirt,out skirt) && hits;
        var actual=touch.Pick(cam,skirt);
        now=Time.unscaledTime;
        touch.Pointer(cam,skirt,skirt,now-.7f,true,true,false,false);
        touch.Pointer(cam,skirt,skirt,now-.1f,false,true,false,false);
        touch.Pointer(cam,skirt,skirt,now,false,false,true,false);
        bool holdClear=!actor.GetBool("IntimeRegion");
        Tap(touch,cam,skirt);
        Debug.Log("[YYB skirt input] xy="+skirt+" actual="+actual+" accepted="+touch.LastAccepted+" hoverGate="+gate+
            " act="+PetActions.Current.Active+" held="+PetActions.Current.Held+" drag="+actor.GetBool("isDragging")+
            " dance="+actor.GetBool("isDancing")+" custom="+actor.GetBool("isCustomDancing")+" active="+actor.isActiveAndEnabled);
        bool click=actor.GetBool("IntimeRegion");
        bool response=false;
        float deadline=Time.unscaledTime+1.65f;
        do {
            yield return null;
            response|=actor.GetCurrentAnimatorStateInfo(0).IsName("Intime Region") || actor.GetNextAnimatorStateInfo(0).IsName("Intime Region");
        } while(Time.unscaledTime<deadline && actor.GetBool("IntimeRegion"));
        yield return new WaitForSecondsRealtime(.35f);
        bool reset=!actor.GetBool("IntimeRegion");
        Debug.Log("[YYB outfit] hit="+hits+" hoverClear="+clear+" holdClear="+holdClear+" torsoDrag="+drag+" dragClean="+dragClean+
            " cheeks="+colored+" skinRestored="+restored+" skirtClick="+click+" nativeState="+response+" reset="+reset+
            " pass="+(hits && clear && holdClear && drag && dragClean && colored && restored && click && response && reset));
    }
}
