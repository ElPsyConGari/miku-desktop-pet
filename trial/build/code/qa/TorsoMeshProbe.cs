using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UniVRM10;

// Independent check against the displayed, skinned mesh triangles. The production solver uses convex support planes.
sealed class TorsoMeshProbe
{
    internal sealed class Surface {
        public SkinnedMeshRenderer Skin;
        public int[] Indices,Used;
        public Matrix4x4[] Bind,World;
        public BoneWeight[] Weights;
        public Transform[] Bones;
        public Vector3[] Vertices,Posed;
        public void SkinFrame(){
            for(int i=0;i<Bones.Length;i++)if(Bones[i])World[i]=Bones[i].localToWorldMatrix*Bind[i];
            foreach(int i in Used){
                var w=Weights[i];var v=Vertices[i];var p=World[w.boneIndex0].MultiplyPoint3x4(v)*w.weight0;
                if(w.weight1>0)p+=World[w.boneIndex1].MultiplyPoint3x4(v)*w.weight1;
                if(w.weight2>0)p+=World[w.boneIndex2].MultiplyPoint3x4(v)*w.weight2;
                if(w.weight3>0)p+=World[w.boneIndex3].MultiplyPoint3x4(v)*w.weight3;
                Posed[i]=p;
            }
        }
    }
    int diagnostic;
    readonly List<Surface> surfaces=new List<Surface>();
    public TorsoMeshProbe(Vrm10Instance vrm){
        var h=vrm.Humanoid;
        var roots=new[]{HumanBodyBones.LeftUpperArm,HumanBodyBones.RightUpperArm,HumanBodyBones.LeftUpperLeg,HumanBodyBones.RightUpperLeg}.Select(n=>h.GetBoneTransform(n)).ToArray();
        foreach(var skin in vrm.GetComponentsInChildren<SkinnedMeshRenderer>()){
            var mesh=skin.sharedMesh;if(!mesh)continue;
            var tris=new List<int>();var bones=skin.bones;var weights=mesh.boneWeights;
            var limb=bones.Select(b=>AvatarBodyHull.IsLimb(b,roots)).ToArray();
            var mats=skin.sharedMaterials;
            for(int i=0;i<Math.Min(mats.Length,mesh.subMeshCount);i++){
                if(!mats[i])continue;string mat=mats[i].name.Split(' ')[0];if(!AvatarBodyHull.BodyMaterial(mat))continue;
                var ix=mesh.GetTriangles(i);
                for(int n=0;n<ix.Length;n+=3){
                    bool body=true;
                    for(int j=0;j<3;j++){
                        var w=weights[ix[n+j]];
                        if(limb[w.boneIndex0] || w.weight1>.001f && limb[w.boneIndex1] || w.weight2>.001f && limb[w.boneIndex2] || w.weight3>.001f && limb[w.boneIndex3])body=false;
                    }
                    if(body){tris.Add(ix[n]);tris.Add(ix[n+1]);tris.Add(ix[n+2]);}
                }
            }
            if(tris.Count>0)surfaces.Add(new Surface{Skin=skin,Indices=tris.ToArray(),Used=tris.Distinct().ToArray(),Bind=mesh.bindposes,World=new Matrix4x4[bones.Length],Weights=weights,Vertices=mesh.vertices,Bones=bones,Posed=new Vector3[mesh.vertexCount]});
        }
    }
    internal static bool Cross(Vector3 start,Vector3 end,Vector3 a,Vector3 b,Vector3 c){
        var dir=end-start;var ab=b-a;var ac=c-a;var p=Vector3.Cross(dir,ac);float det=Vector3.Dot(ab,p);
        if(Mathf.Abs(det)<1e-12f)return false;
        var from=start-a;float u=Vector3.Dot(from,p)/det;if(u<0 || u>1)return false;
        var q=Vector3.Cross(from,ab);float v=Vector3.Dot(dir,q)/det;
        if(v<0 || u+v>1)return false;float t=Vector3.Dot(ac,q)/det;return t>.0001f && t<.9999f;
    }
    public int Count(Vector3 start,Vector3 mid,Vector3 end,Vector3 digits,bool leg){
        int total=0;var free=Vector3.Lerp(start,mid,leg?.37f:.26f);
        foreach(var s in surfaces){
            s.SkinFrame();var v=s.Posed;var a=free;var b=mid;var c=end;var d=digits;
            var ix=s.Indices;
            for(int i=0;i<ix.Length;i+=3){
                var p=v[ix[i]];var q=v[ix[i+1]];var r=v[ix[i+2]];
                int seg=Cross(a,b,p,q,r)?1:Cross(b,c,p,q,r)?2:Cross(c,d,p,q,r)?3:0;
                if(seg!=0){total++;if(diagnostic++<8)Debug.Log("[YYB mesh intersection] leg="+leg+" chain="+seg+" skin="+s.Skin.name+" bone="+s.Bones[s.Weights[ix[i]].boneIndex0].name+" triangle="+ix[i]+" at="+p.ToString("F3",System.Globalization.CultureInfo.InvariantCulture));}
            }
        }
        return surfaces.Count==0?-1:total;
    }
}
