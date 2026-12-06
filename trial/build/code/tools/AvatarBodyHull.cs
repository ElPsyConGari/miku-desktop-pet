using System;
using System.Collections.Generic;
using UnityEngine;
using UniVRM10;

// Fit convex bounds to this avatar's own torso and face. Each overlapping section follows its bone.
sealed class AvatarBodyHull
{
    static readonly Vector3[] axes={Vector3.right,Vector3.up,Vector3.forward,new Vector3(1,1,0).normalized,
        new Vector3(1,-1,0).normalized,new Vector3(1,0,1).normalized,new Vector3(1,0,-1).normalized,
        new Vector3(0,1,1).normalized,new Vector3(0,1,-1).normalized,new Vector3(1,1,1).normalized,
        new Vector3(1,1,-1).normalized,new Vector3(1,-1,1).normalized,new Vector3(-1,1,1).normalized};
    sealed class Section {
        public Transform Anchor;
        readonly Transform driver, springChest;
        readonly Matrix4x4 fromDriver;
        readonly float[] lo=new float[axes.Length],hi=new float[axes.Length];
        readonly float size;
        Matrix4x4 inverse;
        Vector3 stageLow,stageHigh;
        int count;
        public Section(Transform bone,Transform drivenBy,Vector3 span,Transform springChest=null){
            Anchor=bone;if(bone)size=(bone.InverseTransformPoint(bone.position+span)-bone.InverseTransformPoint(bone.position)).magnitude;
            driver=drivenBy;this.springChest=springChest;
            if(bone && driver)fromDriver=(springChest?springChest:bone).worldToLocalMatrix*driver.localToWorldMatrix;
        }
        public void Add(Vector3 world){
            if(!Anchor)return;
            var p=Anchor.InverseTransformPoint(world);
            for(int i=0;i<axes.Length;i++){
                float d=Vector3.Dot(p,axes[i]);
                if(count==0){lo[i]=hi[i]=d;}else{lo[i]=Mathf.Min(lo[i],d);hi[i]=Mathf.Max(hi[i],d);}
            }
            count++;
        }
        public void Refresh(bool beforeRetarget){
            if(!Anchor)return;
            inverse=Anchor.worldToLocalMatrix;
            if(beforeRetarget && driver){
                // The tie is still in the previous rendered chest pose until VRM runs its springs.
                var follow=fromDriver*driver.worldToLocalMatrix;
                inverse=springChest?inverse*springChest.localToWorldMatrix*follow:follow;
            }
            if(!beforeRetarget || count<6)return;
            var low=new Vector3(lo[0],lo[1],lo[2]);var high=new Vector3(hi[0],hi[1],hi[2]);
            var world=inverse.inverse;var center=world.MultiplyPoint3x4((low+high)*.5f);
            var half=(high-low)*.5f+Vector3.one*(size*(springChest?.77f:.61f));
            var extents=new Vector3(
                Mathf.Abs(world.m00)*half.x+Mathf.Abs(world.m01)*half.y+Mathf.Abs(world.m02)*half.z,
                Mathf.Abs(world.m10)*half.x+Mathf.Abs(world.m11)*half.y+Mathf.Abs(world.m12)*half.z,
                Mathf.Abs(world.m20)*half.x+Mathf.Abs(world.m21)*half.y+Mathf.Abs(world.m22)*half.z);
            stageLow=center-extents;stageHigh=center+extents;
        }
        bool Cut(Vector3 a,Vector3 b,float pad){
            var delta=b-a;float begin=0,finish=1;
            for(int i=0;i<axes.Length;i++){
                float v=Vector3.Dot(delta,axes[i]),x=Vector3.Dot(a,axes[i]);
                float l=lo[i]-pad-x,r=hi[i]+pad-x;
                if(Mathf.Abs(v)<1e-8f){if(l>0 || r<0)return false;continue;}
                float t=l/v,u=r/v;
                begin=Mathf.Max(begin,Mathf.Min(t,u));finish=Mathf.Min(finish,Mathf.Max(t,u));
                if(begin>finish)return false;
            }
            return true;
        }
        public bool Hits(Vector3 a,Vector3 b,Vector3 c,Vector3 d,bool leg){
            if(count<6)return false;
            a=inverse.MultiplyPoint3x4(a);b=inverse.MultiplyPoint3x4(b);c=inverse.MultiplyPoint3x4(c);d=inverse.MultiplyPoint3x4(d);
            return Cut(a,b,size*(leg?.12f:.09f)) || Cut(b,c,size*(leg?.10f:.075f)) || Cut(c,d,size*.068f);
        }
        public bool HitsSleeve(Vector3 upper,Vector3 elbow,Vector3 wrist,Vector3 fingers,Vector3 armLow,Vector3 armHigh){
            if(count<6 || armLow.x>stageHigh.x || armLow.y>stageHigh.y || armLow.z>stageHigh.z ||
                armHigh.x<stageLow.x || armHigh.y<stageLow.y || armHigh.z<stageLow.z)return false;
            var a=inverse.MultiplyPoint3x4(upper);var b=inverse.MultiplyPoint3x4(elbow);
            var c=inverse.MultiplyPoint3x4(wrist);var d=inverse.MultiplyPoint3x4(fingers);
            var cuff=Vector3.Lerp(b,c,.52f);
            var edge=c+(c-b).normalized*(.18f*size);
            float swing=springChest?.16f:0;
            return Cut(a,b,size*(.206f+swing)) || Cut(b,cuff,size*(.25f+swing)) ||
                Cut(cuff,edge,size*(.393f+swing)) || Cut(c,d,size*(.21f+swing));
        }
    }
    readonly List<Section> parts=new List<Section>();
    readonly List<Section> accessories=new List<Section>();
    internal static bool BodyMaterial(string mat){return mat=="Body01" || mat=="Clothes01" || mat=="Body02" || mat.StartsWith("face",StringComparison.OrdinalIgnoreCase);}
    internal static bool StageClothes(string mat){return mat=="Clothes02" || mat=="Skirt" || mat=="luminous02" || mat=="Black01";}
    internal static bool StagePart(string mat,string bone){
        return mat!="Black01" || bone=="上半身2" || bone=="首" || bone=="頭" || bone.StartsWith("ﾈｸﾀｲ") || bone.StartsWith("ネクタイ");
    }
    internal static bool IsLimb(Transform bone,Transform[] roots){
        for(var p=bone;p;p=p.parent){
            foreach(var root in roots)if(p==root)return true;
            if(p.name.StartsWith("左足D") || p.name.StartsWith("右足D") || p.name.StartsWith("左腕捩") || p.name.StartsWith("右腕捩"))return true;
        }
        return false;
    }
    public AvatarBodyHull(Vrm10Instance vrm,Animator actor){
        var h=vrm.Humanoid;
        var l=h.GetBoneTransform(HumanBodyBones.LeftUpperArm);var r=h.GetBoneTransform(HumanBodyBones.RightUpperArm);
        var hl=h.GetBoneTransform(HumanBodyBones.LeftUpperLeg);var hr=h.GetBoneTransform(HumanBodyBones.RightUpperLeg);
        if(!l || !r || !hl || !hr)return;
        var basePoint=(hl.position+hr.position)*.5f;var top=(l.position+r.position)*.5f;
        var side=l.position-r.position;float width=side.magnitude,height=Vector3.Distance(basePoint,top);
        if(width<1e-5f || height<1e-5f)return;
        var up=(top-basePoint).normalized;var roots=new[]{l,r,hl,hr};
        var extra=new Dictionary<Transform,Section>();
        var chest=h.GetBoneTransform(HumanBodyBones.Chest);var chestDriver=actor.GetBoneTransform(HumanBodyBones.Chest);
        foreach(var bone in new[]{HumanBodyBones.Hips,HumanBodyBones.Spine,HumanBodyBones.Chest,HumanBodyBones.Neck,HumanBodyBones.Head})
            parts.Add(new Section(h.GetBoneTransform(bone),actor.GetBoneTransform(bone),side));
        foreach(var skin in vrm.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            var mesh=skin.sharedMesh;if(!mesh)continue;
            var bones=skin.bones;var bind=mesh.bindposes;var w=mesh.boneWeights;var v=mesh.vertices;
            if(w.Length!=v.Length || bind.Length!=bones.Length)continue;
            var world=new Matrix4x4[bones.Length];var limb=new bool[bones.Length];
            for(int i=0;i<bones.Length;i++)if(bones[i]){world[i]=bones[i].localToWorldMatrix*bind[i];limb[i]=IsLimb(bones[i],roots);}
            var mats=skin.sharedMaterials;
            for(int sub=0;sub<Math.Min(mats.Length,mesh.subMeshCount);sub++){
                if(!mats[sub])continue;string mat=mats[sub].name.Split(' ')[0];bool costume=StageClothes(mat);
                if(!BodyMaterial(mat) && !costume)continue;
                bool face=mat.StartsWith("face",StringComparison.OrdinalIgnoreCase);
                foreach(int i in new HashSet<int>(mesh.GetTriangles(sub))){
                    var weight=w[i];if(!face && limb[weight.boneIndex0])continue;
                    var p=world[weight.boneIndex0].MultiplyPoint3x4(v[i])*weight.weight0;
                    if(weight.weight1>0)p+=world[weight.boneIndex1].MultiplyPoint3x4(v[i])*weight.weight1;
                    if(weight.weight2>0)p+=world[weight.boneIndex2].MultiplyPoint3x4(v[i])*weight.weight2;
                    if(weight.weight3>0)p+=world[weight.boneIndex3].MultiplyPoint3x4(v[i])*weight.weight3;
                    var joint=bones[weight.boneIndex0];
                    bool tie=joint && (joint.name.StartsWith("ﾈｸﾀｲ") || joint.name.StartsWith("ネクタイ"));
                    if(joint && (costume && StagePart(mat,joint.name) || tie)){
                        Section section;
                        if(!extra.TryGetValue(joint,out section)){
                            section=tie && chest && chestDriver?new Section(joint,chestDriver,side,chest):new Section(joint,joint,side);
                            extra.Add(joint,section);accessories.Add(section);
                        }
                        section.Add(p);
                    }
                    if(costume)continue;
                    if(face){parts[4].Add(p);continue;}
                    float y=Vector3.Dot(p-basePoint,up)/height;
                    if(y<-.19f || Mathf.Abs(Vector3.Dot(p-basePoint,side.normalized))>width*.58f)continue;
                    if(y<.35f)parts[0].Add(p);
                    if(y>.16f && y<.68f)parts[1].Add(p);
                    if(y>.48f && y<1.12f)parts[2].Add(p);
                    if(y>.93f && y<1.48f)parts[3].Add(p);
                }
            }
        }
    }
    public void Refresh(bool beforeRetarget=false){
        foreach(var part in parts)part.Refresh(beforeRetarget);
        if(beforeRetarget)foreach(var part in accessories)part.Refresh(true);
    }
    public bool HitsSleeve(Vector3 shoulder,Vector3 elbow,Vector3 wrist,Vector3 fingers,Vector3 outward){
        float away=Vector3.Dot((elbow-shoulder).normalized,outward);
        // An outward-moving deltoid shares its socket with the shirt. Test the free part
        // of that link and the full forearm, cuff and hand against the body.
        float seam=Mathf.Lerp(.30f,.57f,Mathf.Clamp01((away-.38f)/.48f));
        var upper=Vector3.Lerp(shoulder,elbow,seam);
        var low=Vector3.Min(Vector3.Min(upper,elbow),Vector3.Min(wrist,fingers));
        var high=Vector3.Max(Vector3.Max(upper,elbow),Vector3.Max(wrist,fingers));
        foreach(var p in parts)if(p.HitsSleeve(upper,elbow,wrist,fingers,low,high))return true;
        foreach(var p in accessories)if(p.HitsSleeve(upper,elbow,wrist,fingers,low,high))return true;
        return false;
    }
    public bool Hits(Vector3 a,Vector3 b,Vector3 c,Vector3 d,bool leg){
        foreach(var part in parts)if(part.Hits(a,b,c,d,leg))return true;
        return false;
    }
}
