using System;
using System.IO;
using UnityEngine;
using UniVRM10;

// The cheek tint shares the avatar's own UVs, shading and facial deformation.
public sealed class PetOutfitTouch : MonoBehaviour
{
    Material face,original;
    SkinnedMeshRenderer skin;
    Texture2D atlas;
    Color[] neutral,paint;
    byte[] mask;
    int x,y,width,height,materialSlot,level;
    bool initialized,ready;
    float since;
    const float PeakTint=.18f;
    static readonly Color rose=new Color32(248,113,138,255);
    internal int Level {get{return level;}}

    public static void Tap(Animator actor,Vrm10Instance avatar,AudioSource voice,PetPart part)
    {
        if(part==PetPart.Skirt){SkirtClick.Tap(actor,voice);return;}
        if(part!=PetPart.Chest)return;
        var blush=avatar.GetComponent<PetOutfitTouch>();
        if(!blush)blush=avatar.gameObject.AddComponent<PetOutfitTouch>();
        if(!blush.initialized)blush.Prepare(avatar);
        if(blush.ready){blush.since=Time.unscaledTime;blush.enabled=true;}
        PetAudio.Respond(voice,"boundary");
    }
    void Prepare(Vrm10Instance avatar)
    {
        initialized=true;
        try {
            foreach(var candidate in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                var slots=candidate.sharedMaterials;
                for(int i=0;i<slots.Length;i++){
                    if(!slots[i] || slots[i].name.Split(' ')[0]!="face2")continue;
                    skin=candidate;materialSlot=i;original=slots[i];break;
                }
                if(original)break;
            }
            if(!original)throw new InvalidDataException("YYB face2 material missing");
            string folder=Path.Combine(Application.streamingAssetsPath,"YYBFace");
            using(var read=new BinaryReader(File.OpenRead(Path.Combine(folder,"cheeks.bin")))){
                int aw=read.ReadInt32(),ah=read.ReadInt32();
                x=read.ReadInt32();y=read.ReadInt32();width=read.ReadInt32();height=read.ReadInt32();
                mask=read.ReadBytes(width*height);
                var source=original.mainTexture as Texture2D;
                if(!source || source.width!=aw || source.height!=ah || mask.Length!=width*height)
                    throw new InvalidDataException("Face texture and cheek mask dimensions differ");
                bool mips=source.mipmapCount>1;
                atlas=new Texture2D(aw,ah,TextureFormat.RGBA32,mips);
                if(source.isReadable){atlas.SetPixels32(source.GetPixels32());atlas.Apply(mips,false);}
                else if(!ImageConversion.LoadImage(atlas,File.ReadAllBytes(Path.Combine(folder,"face.png"))))
                    throw new InvalidDataException("Face texture could not be decoded");
                atlas.filterMode=source.filterMode;atlas.wrapMode=source.wrapMode;
                var pixels=atlas.GetPixels32();
                neutral=new Color[mask.Length];paint=new Color[mask.Length];
                for(int j=0;j<height;j++)for(int i=0;i<width;i++)neutral[j*width+i]=pixels[(y+j)*aw+x+i];
                face=new Material(original);
                face.mainTexture=atlas;
                foreach(string key in new[]{"_MainTex","_BaseMap","_ShadeTexture","_ShadeMultiplyTexture"})
                    if(face.HasProperty(key) && original.GetTexture(key)==source)face.SetTexture(key,atlas);
            }
            ready=true;
        } catch(Exception e){Debug.LogWarning("[YYB cheeks] "+e.Message);}
    }
    void Assign(Material value)
    {
        var slots=skin.sharedMaterials;
        slots[materialSlot]=value;skin.sharedMaterials=slots;
    }
    void Update()
    {
        if(!ready){enabled=false;return;}
        float elapsed=Time.unscaledTime-since;
        float strength=Mathf.Clamp01(Mathf.Min(elapsed/.24f,(ChestCover.Duration-elapsed)/.55f));
        int next=Mathf.RoundToInt(Mathf.SmoothStep(0,1,strength)*12);
        if(next!=level){
            if(next==0)Assign(original);
            else {
                float amount=PeakTint*next/(12f*255f);
                for(int i=0;i<mask.Length;i++){
                    paint[i]=Color.Lerp(neutral[i],rose,amount*mask[i]);
                    paint[i].a=neutral[i].a;
                }
                atlas.SetPixels(x,y,width,height,paint,0);atlas.Apply(atlas.mipmapCount>1,false);
                if(level==0)Assign(face);
            }
            level=next;
        }
        if(elapsed>=ChestCover.Duration)enabled=false;
    }
    void OnDisable(){if(level>0 && skin && original)Assign(original);level=0;}
    void OnDestroy(){if(face)Destroy(face);if(atlas)Destroy(atlas);}
}
