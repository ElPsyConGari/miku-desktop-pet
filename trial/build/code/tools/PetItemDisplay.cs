using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// A unit-sized assembly of the equipped meshes. The pair uses the same tube twice.
static class PetItemDisplay
{
    internal static GameObject Create(string id,Transform parent,int layer,string name){
        var assembly=new GameObject(name);assembly.layer=layer;assembly.transform.SetParent(parent,false);
        int count=id=="lightstick"?2:1;
        for(int i=0;i<count;i++){
            var part=PetGift.Model(id,assembly.transform,layer,id+(count==2?(i==0?" L":" R"):""));
            if(!part){UnityEngine.Object.Destroy(assembly);return null;}
            var bounds=part.GetComponent<MeshFilter>().sharedMesh.bounds;
            float scale=1/Mathf.Max(.01f,Mathf.Max(bounds.size.x,Mathf.Max(bounds.size.y,bounds.size.z)));
            var rotation=count==2?Quaternion.Euler(i==0?-5:5,0,i==0?12:-9):Quaternion.identity;
            var center=count==2?new Vector3(i==0?-.114f:.114f,i==0?-.032f:.032f,i==0?-.032f:.032f):Vector3.zero;
            part.transform.localScale=Vector3.one*scale;part.transform.localRotation=rotation;
            part.transform.localPosition=center-rotation*(bounds.center*scale);
        }
        return assembly;
    }
    internal static Quaternion Facing(string id,float yaw,float pitch,float lean){
        float roll=id=="guitar"?39:id=="leek"?-22:9;
        return Quaternion.Euler(9+pitch,yaw,roll+lean);
    }
}

// The native tray samples three viewports of one live camera, in an isolated area
// outside the avatar's view. No model camera is rendered while the tray is closed.
sealed class PetItemShelf : MonoBehaviour
{
    const int TileSize=192;
    Camera lens;GameObject studio;
    GameObject[] models;
    string[] keys;
    RenderTexture atlas;
    float next;
    public void Open(string[] ids){
        if(!studio){
            keys=ids;models=new GameObject[ids.Length];
            studio=new GameObject("YYB prop studio");studio.transform.position=new Vector3(0,-4000,0);
            var cameraObject=new GameObject("YYB prop preview camera");
            cameraObject.transform.SetParent(studio.transform,false);cameraObject.transform.localPosition=new Vector3(0,0,-4);
            lens=cameraObject.AddComponent<Camera>();lens.enabled=false;lens.clearFlags=CameraClearFlags.SolidColor;
            lens.backgroundColor=new Color(0,0,0,0);lens.nearClipPlane=.1f;lens.farClipPlane=8;
            atlas=new RenderTexture(ids.Length*TileSize,TileSize,16,RenderTextureFormat.ARGB32);
            atlas.name="YYB inventory models";atlas.filterMode=FilterMode.Bilinear;atlas.wrapMode=TextureWrapMode.Clamp;
            lens.targetTexture=atlas;lens.projectionMatrix=Matrix4x4.Ortho(-ids.Length,ids.Length,-1,1,.1f,8);
            for(int i=0;i<ids.Length;i++){
                var model=PetItemDisplay.Create(ids[i],studio.transform,0,"YYB shelf "+ids[i]);models[i]=model;
                if(!model)continue;
                model.transform.localPosition=new Vector3(2*i-(ids.Length-1),0,0);model.transform.localScale=Vector3.one*1.78f;
            }
        }
        enabled=true;studio.SetActive(true);Paint();
    }
    public void Tile(RawImage image,int index){
        image.texture=atlas;image.uvRect=new Rect((float)index/keys.Length,0,1f/keys.Length,1);
    }
    void Paint(){
        float t=Time.unscaledTime;next=t+.07f;
        for(int i=0;i<models.Length;i++)if(models[i])
            models[i].transform.localRotation=PetItemDisplay.Facing(keys[i],-12+29*Mathf.Sin(t*.85f+i*.7f),0,0);
        lens.Render();
    }
    void LateUpdate(){if(studio && Time.unscaledTime>=next)Paint();}
    void OnDisable(){if(studio)studio.SetActive(false);}
    void OnDestroy(){
        if(lens)lens.targetTexture=null;
        if(atlas){atlas.Release();Destroy(atlas);}
        if(studio)Destroy(studio);
    }
}

sealed class PetItemTileDrag : MonoBehaviour,IBeginDragHandler,IDragHandler
{
    internal string Item;
    internal Action Close;
    public void OnBeginDrag(PointerEventData e){
        if(e.button!=PointerEventData.InputButton.Left)return;
        var pet=PetActions.Current;if(pet==null)return;
        pet.PickItem(Item);pet.GiftCursor.DragFromTray(e);Close();
    }
    public void OnDrag(PointerEventData e){}
}
