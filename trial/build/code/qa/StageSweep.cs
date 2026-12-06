using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UniVRM10;
using CustomDancePlayer;

// Sample deformed shoe vertices in both VRM skins and the actual window/monitor intersection.
// Only the test rig scale is changed. The preference and its slider are never written.
public sealed class StageSweep
{
    struct Vertex {public Vector3 p;public BoneWeight w;}
    sealed class Shoes
    {
        public Transform[] bones; public Matrix4x4[] bind,world; public int[] used;public List<Vertex> verts=new List<Vertex>();
    }
    readonly List<Shoes> skins=new List<Shoes>();readonly Animator rig;readonly Transform head;
    readonly DanceViewport viewport=new DanceViewport();
    public static bool Sampling;
    public StageSweep(Vrm10Instance vrm)
    {
        rig=PetActions.Current.Actor;head=vrm.Humanoid.GetBoneTransform(HumanBodyBones.Head);
        var feet=new HashSet<Transform>();
        foreach(var b in new[]{HumanBodyBones.LeftFoot,HumanBodyBones.LeftToes,HumanBodyBones.RightFoot,HumanBodyBones.RightToes})
            feet.Add(vrm.Humanoid.GetBoneTransform(b));
        foreach(var skin in vrm.GetComponentsInChildren<SkinnedMeshRenderer>()) {
            var mesh=skin.sharedMesh;if(!mesh)continue;
            var bones=skin.bones;var weights=mesh.boneWeights;var points=mesh.vertices;
            var shoe=new Shoes{bones=bones,bind=mesh.bindposes,world=new Matrix4x4[bones.Length]};
            var used=new HashSet<int>();
            for(int i=0;i<weights.Length;i++){
                var w=weights[i];
                if(!feet.Contains(bones[w.boneIndex0]))continue;
                shoe.verts.Add(new Vertex{p=points[i],w=w});used.Add(w.boneIndex0);
                if(w.weight1>0)used.Add(w.boneIndex1);if(w.weight2>0)used.Add(w.boneIndex2);if(w.weight3>0)used.Add(w.boneIndex3);
            }
            shoe.used=used.ToArray();if(shoe.verts.Count>0)skins.Add(shoe);
        }
        Debug.Log("[YYB shoes] sampled vertices="+skins.Sum(s=>s.verts.Count));
    }
    float Sole(Camera cam)
    {
        float lowest=1e20f;Vector3 low=Vector3.zero,up=cam.transform.up;
        foreach(var s in skins){
            foreach(var i in s.used)s.world[i]=s.bones[i].localToWorldMatrix*s.bind[i];
            foreach(var v in s.verts) {
                var w=v.w;var p=s.world[w.boneIndex0].MultiplyPoint3x4(v.p)*w.weight0;
                if(w.weight1>0)p+=s.world[w.boneIndex1].MultiplyPoint3x4(v.p)*w.weight1;
                if(w.weight2>0)p+=s.world[w.boneIndex2].MultiplyPoint3x4(v.p)*w.weight2;
                if(w.weight3>0)p+=s.world[w.boneIndex3].MultiplyPoint3x4(v.p)*w.weight3;
                float y=Vector3.Dot(up,p);if(y<lowest){lowest=y;low=p;}
            }
        }
        return cam.WorldToScreenPoint(low).y;
    }
    public IEnumerator Run(AvatarDanceHandler player,string key)
    {
        var widget=UnityEngine.Object.FindObjectsByType<SettingsHandlerSliders>(FindObjectsInactive.Include,FindObjectsSortMode.None).First(v=>v.avatarSizeSlider);
        var slider=widget.avatarSizeSlider;
        var cam=Camera.main;var saved=rig.transform.localScale;
        Sampling=true;
        try {
            foreach(float size in new[]{slider.minValue,Mathf.Clamp(Mathf.Max(saved.x,slider.minValue*1.35f),slider.minValue,slider.maxValue)}) {
                rig.transform.localScale=Vector3.one*size;
                int n=0;float min=1e20f,top=1e20f,worst=0;
                float length=player.GetPlaybackLength();
                for(float t=.4f;t<length;t+=1.7f) {
                    player.audioSource.time=Mathf.Min(t,length-.4f);
                    yield return new WaitForEndOfFrame();
                    var vis=viewport.VisibleRect();float bottom=Sole(cam)-vis.yMin;
                    if(bottom<min){min=bottom;worst=t;}
                    top=Mathf.Min(top,vis.yMax-cam.WorldToScreenPoint(head.position).y);n++;
                }
                Debug.Log(string.Format(CultureInfo.InvariantCulture,"[YYB framing] {0} size={1:F3} actual={2:F3} samples={3} sole={4:F2} head={5:F2} worst={6:F2}",key,size,rig.transform.localScale.x,n,min,top,worst));
            }
        } finally {rig.transform.localScale=saved;Sampling=false;}
    }
}
