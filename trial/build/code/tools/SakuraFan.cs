using System.Collections.Generic;
using UnityEngine;

// The handoffs and folding frames are from Ahiru's fan morphs (30 fps).
public sealed class SakuraFan : MonoBehaviour
{
    Mesh fanMesh;
    Material paper;
    Transform[] wrists, middles, indices, littleFingers;
    float lastOpening=-1;
    const int Ribs=12;

    public static SakuraFan Create(Animator rig, float rigHeight)
    {
        var shader=Shader.Find("Sprites/Default");
        if(!shader) shader=Shader.Find("UI/Default");
        if(!shader) return null;
        var obj=new GameObject("YYB Sakura fan");
        obj.transform.SetParent(rig.transform,false);
        var body=rig.GetComponentInChildren<SkinnedMeshRenderer>();
        obj.layer=body ? body.gameObject.layer : rig.gameObject.layer;
        var fan=obj.AddComponent<SakuraFan>();
        fan.wrists=Pair(rig,HumanBodyBones.LeftHand,HumanBodyBones.RightHand);
        fan.middles=Pair(rig,HumanBodyBones.LeftMiddleProximal,HumanBodyBones.RightMiddleProximal);
        fan.indices=Pair(rig,HumanBodyBones.LeftIndexProximal,HumanBodyBones.RightIndexProximal);
        fan.littleFingers=Pair(rig,HumanBodyBones.LeftLittleProximal,HumanBodyBones.RightLittleProximal);
        fan.paper=new Material(shader);
        fan.fanMesh=new Mesh {name="Sakura folding fan"};
        obj.AddComponent<MeshFilter>().sharedMesh=fan.fanMesh;
        var renderer=obj.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=fan.paper;
        renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows=false;
        obj.transform.localScale=Vector3.one*(rigHeight*.18f);
        return fan;
    }

    static Transform[] Pair(Animator rig,HumanBodyBones l,HumanBodyBones r)
    {
        return new[]{rig.GetBoneTransform(l),rig.GetBoneTransform(r)};
    }

    public void Pose(float seconds, Camera cam)
    {
        float frame=seconds*30;
        int side=(frame>=1667 && frame<1736) || (frame>=2957 && frame<3068) ? 0 : 1;
        Transform wrist=wrists[side], middle=middles[side];
        if(!wrist || !middle || !indices[side] || !littleFingers[side]) { gameObject.SetActive(false);return; }
        gameObject.SetActive(true);
        Vector3 thumbSide=(indices[side].position-littleFingers[side].position).normalized;
        Vector3 palm=(middle.position-wrist.position).normalized;
        Vector3 audience=-cam.transform.forward;
        Vector3 up=(thumbSide+palm*.38f).normalized;
        up-=audience*Vector3.Dot(up,audience)*.77f;
        if(up.sqrMagnitude<.001f) up=cam.transform.up;
        up=up.normalized;
        transform.SetPositionAndRotation(Vector3.Lerp(wrist.position,middle.position,.82f),
            Quaternion.LookRotation(audience-up*Vector3.Dot(up,audience),up));
        float opening=Mathf.Clamp01((frame-128)/4)*Mathf.Clamp01((7168-frame)/7);
        if(Mathf.Abs(opening-lastOpening)>.015f) { Draw(opening);lastOpening=opening; }
    }

    static Vector3 Polar(float angle,float radius,float fold=0)
    {
        angle/=GazeRange.DegreesPerRadian;
        return new Vector3(Mathf.Sin(angle)*radius,Mathf.Cos(angle)*radius,fold*radius);
    }

    void Draw(float opening)
    {
        var v=new List<Vector3>();var color=new List<Color32>();var triangles=new List<int>();
        var gold=new Color32(233,189,112,255);var wood=new Color32(117,53,54,255);
        float arc=Mathf.Lerp(3,65,opening);
        System.Action<Vector3,Vector3,Vector3,Vector3,Color32> quad=(a,b,c,d,tint)=>{
            int n=v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for(int j=0;j<4;j++) color.Add(tint);
            triangles.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
        };
        for(int i=0;i<Ribs;i++) {
            float a=Mathf.Lerp(-arc,arc,(float)i/Ribs), b=Mathf.Lerp(-arc,arc,(float)(i+1)/Ribs);
            float za=(i%2==0 ? .021f : -.021f),zb=-za;
            quad(Polar(a,.36f,za),Polar(b,.36f,zb),Polar(b,.96f,zb),Polar(a,.96f,za),
                 i%2==0 ? new Color32(255,213,226,255) : new Color32(231,145,173,255));
            quad(Polar(a,.92f,za+.002f),Polar(b,.92f,zb+.002f),Polar(b,.957f,zb+.002f),Polar(a,.957f,za+.002f),gold);
            quad(Polar(a-.65f,.045f,.023f),Polar(a+.65f,.045f,.023f),Polar(a+.44f,.90f,za+.004f),Polar(a-.44f,.90f,za+.004f),wood);
        }
        foreach(int edge in new[]{-1,1}) {
            float a=edge*arc;
            quad(Polar(a-1.1f,.014f,.03f),Polar(a+1.1f,.014f,.03f),Polar(a+.70f,.98f,.024f),Polar(a-.70f,.98f,.024f),wood);
        }
        fanMesh.Clear();fanMesh.SetVertices(v);fanMesh.SetColors(color);fanMesh.SetTriangles(triangles,0);fanMesh.RecalculateBounds();
    }

    void OnDestroy()
    {
        if(fanMesh) Destroy(fanMesh);
        if(paper) Destroy(paper);
    }
}
