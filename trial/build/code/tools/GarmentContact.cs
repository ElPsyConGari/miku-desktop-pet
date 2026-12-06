using System;
using System.Collections.Generic;
using System.Linq;
using UniVRM10;
using UnityEngine;
using UnityEngine.Rendering;

// Local narrow phase for the two displayed garment materials. The thigh, mixed
// pelvis weights and skirt hinges are evaluated with the renderer's bind poses.
// Only vertices surrounding a real thigh contact receive a displacement.
sealed class GarmentContact
{
    sealed class Node
    {
        public int Id;
        public int[] Neighbors;
        public float Free,Depth;
        public Vector3 Point,Hinge,Shift;
    }
    readonly SkinnedMeshRenderer skin;
    readonly Mesh original;
    Mesh copy;
    readonly Vector3[] basis,offsets;
    readonly List<Vector3> buffer;
    readonly BoneWeight[] weights;
    readonly Transform[] bones;
    readonly Matrix4x4[] bind,world,folded;
    readonly Node[] nodes;
    readonly int[] clothTris;
    sealed class LegSurface
    {
        internal readonly int[] Ids;
        internal readonly DanceSkirtEnvelope Shape;
        internal LegSurface(List<int> triangles,int vertexCount){
            Ids=triangles.Distinct().ToArray();
            var lookup=new int[vertexCount];
            for(int i=0;i<Ids.Length;i++)lookup[Ids[i]]=i;
            Shape=new DanceSkirtEnvelope(Ids.Length,triangles.Select(id=>lookup[id]).ToArray());
        }
    }
    readonly LegSurface thighs,wholeLegs;
    readonly DragSkirtFabric fabric;
    readonly Vector3[] legPoints,nativeCloth,guideCloth;
    readonly float[] raw;
    LegSurface current;
    float invLength;
    int lastFrame=-1;
    bool dirty;
    public Vector3[] Offsets(SkinnedMeshRenderer owner){return dirty && skin==owner?offsets:null;}
    internal string Describe(int id)
    {
        foreach(var n in nodes)if(n.Id==id && current!=null)
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "v={0} free={1:F2} position={2} gap={3:F3} shift={4:F3}",id,n.Free,n.Point,current.Shape.Gap(n.Point),n.Depth*invLength);
        return "";
    }

    public static GarmentContact Find(Vrm10Instance vrm)
    {
        foreach(var s in vrm.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            var mats=s.sharedMaterials;
            int thigh=Array.FindIndex(mats,m=>m && m.name.Split(' ')[0]=="Body02");
            int skirt=Array.FindIndex(mats,m=>m && m.name.Split(' ')[0]=="Skirt");
            if(thigh<0 || skirt<0 || !s.sharedMesh || !s.enabled || !s.gameObject.activeInHierarchy)continue;
            var triangles=new List<int>(s.sharedMesh.GetTriangles(skirt));
            int trim=Array.FindIndex(mats,m=>m && m.name.Split(' ')[0]=="luminous02");
            if(trim>=0)triangles.AddRange(s.sharedMesh.GetTriangles(trim));
            var legClothes=new List<int>();
            foreach(string name in new[]{"Black02","Black03","luminous01","luminous04","Shoes"}){
                int slot=Array.FindIndex(mats,m=>m && m.name.Split(' ')[0]==name);
                if(slot>=0)legClothes.AddRange(s.sharedMesh.GetTriangles(slot));
            }
            return new GarmentContact(s,triangles.ToArray(),s.sharedMesh.GetTriangles(thigh),legClothes);
        }
        return null;
    }
    GarmentContact(SkinnedMeshRenderer skin,int[] garment,int[] skinTris,List<int> coverings)
    {
        this.skin=skin;original=skin.sharedMesh;basis=original.vertices;weights=original.boneWeights;
        bones=skin.bones;bind=original.bindposes;world=new Matrix4x4[bones.Length];folded=new Matrix4x4[bones.Length];
        buffer=new List<Vector3>(basis);offsets=new Vector3[basis.Length];
        var ids=garment.Distinct().ToArray();nodes=new Node[ids.Length];raw=new float[ids.Length];
        float y0=basis[ids[0]].y,y1=y0;
        foreach(int id in ids){y0=Mathf.Min(y0,basis[id].y);y1=Mathf.Max(y1,basis[id].y);}
        var index=new Dictionary<int,int>();var seams=new Dictionary<Vector3,List<int>>();
        var neighbors=new HashSet<int>[ids.Length];
        for(int j=0;j<ids.Length;j++){
            int i=ids[j];index[i]=j;neighbors[j]=new HashSet<int>();
            float height=(basis[i].y-y0)/(y1-y0);
            nodes[j]=new Node{Id=i,Free=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.70f,.91f,height))};
            var v=basis[i];var key=new Vector3(Mathf.Round(v.x*40000),Mathf.Round(v.y*40000),Mathf.Round(v.z*40000));
            List<int> same;if(!seams.TryGetValue(key,out same))seams[key]=same=new List<int>();same.Add(j);
        }
        clothTris=garment.Select(i=>index[i]).ToArray();
        for(int j=0;j<clothTris.Length;j+=3)for(int k=0;k<3;k++){
            int a=clothTris[j+k],b=clothTris[j+(k+1)%3];neighbors[a].Add(b);neighbors[b].Add(a);
        }
        foreach(var same in seams.Values)if(same.Count>1){
            var adjacent=new HashSet<int>(same);foreach(var j in same)adjacent.UnionWith(neighbors[j]);
            foreach(var j in same){neighbors[j].UnionWith(adjacent);neighbors[j].Remove(j);}
        }
        for(int j=0;j<nodes.Length;j++)nodes[j].Neighbors=neighbors[j].ToArray();
        var legBone=new bool[bones.Length];var left=new bool[bones.Length];
        for(int i=0;i<bones.Length;i++){
            for(var t=bones[i];t;t=t.parent)if(t.name=="左足D" || t.name=="右足D"){legBone[i]=true;left[i]=t.name=="左足D";break;}
        }
        var triangles=new List<int>();
        AddLegFaces(triangles,skinTris,legBone);
        thighs=new LegSurface(triangles,basis.Length);
        AddLegFaces(triangles,coverings,legBone);
        wholeLegs=new LegSurface(triangles,basis.Length);
        fabric=new DragSkirtFabric(basis,ids,clothTris,nodes.Select(n=>n.Free).ToArray(),triangles,left,weights);
        legPoints=new Vector3[basis.Length];nativeCloth=new Vector3[ids.Length];guideCloth=new Vector3[ids.Length];
    }
    void AddLegFaces(List<int> result,IList<int> faces,bool[] legBone){
        for(int j=0;j<faces.Count;j+=3){
            int a=faces[j],b=faces[j+1],c=faces[j+2];
            if(legBone[weights[a].boneIndex0] || legBone[weights[b].boneIndex0] || legBone[weights[c].boneIndex0]){
                result.Add(a);result.Add(b);result.Add(c);
            }
        }
    }
    Vector3 Map(int id,Vector3 v,bool direction, Matrix4x4[] palette)
    {
        var w=weights[id];var m=palette[w.boneIndex0];
        var p=(direction?m.MultiplyVector(v):m.MultiplyPoint3x4(v))*w.weight0;
        if(w.weight1>0){m=palette[w.boneIndex1];p+=(direction?m.MultiplyVector(v):m.MultiplyPoint3x4(v))*w.weight1;}
        if(w.weight2>0){m=palette[w.boneIndex2];p+=(direction?m.MultiplyVector(v):m.MultiplyPoint3x4(v))*w.weight2;}
        if(w.weight3>0){m=palette[w.boneIndex3];p+=(direction?m.MultiplyVector(v):m.MultiplyPoint3x4(v))*w.weight3;}
        return p;
    }
    Vector3 BindOffset(int id,Vector3 shift)
    {
        var x=Map(id,Vector3.right,true,world);var y=Map(id,Vector3.up,true,world);var z=Map(id,Vector3.forward,true,world);
        var yz=Vector3.Cross(y,z);float determinant=Vector3.Dot(x,yz);
        if(Mathf.Abs(determinant)<1e-10f)return Vector3.zero;
        return new Vector3(Vector3.Dot(shift,yz),Vector3.Dot(shift,Vector3.Cross(z,x)),Vector3.Dot(shift,Vector3.Cross(x,y)))/determinant;
    }
    void UpdateSkinning(LegSkirtCloth fold){
        for(int i=0;i<bones.Length;i++)if(bones[i]){
            world[i]=bones[i].localToWorldMatrix*bind[i];
            if(fold)folded[i]=fold.FoldedWorld(bones[i],world[i]);
        }
    }
    static Vector3 PelvisPoint(Vector3 delta,Vector3 x,Vector3 y,Vector3 z){
        return new Vector3(Vector3.Dot(delta,x),Vector3.Dot(delta,y),Vector3.Dot(delta,z));
    }
    public void Solve(Vector3 center,Vector3 up,Vector3 acrossHips,float thighLength,bool dragging,LegSkirtCloth fold,Vector3 bodyUp){
        if(lastFrame==Time.frameCount)return;
        lastFrame=Time.frameCount;current=dragging?wholeLegs:thighs;
        var x=(acrossHips-up*Vector3.Dot(acrossHips,up)).normalized;
        var z=Vector3.Cross(x,up).normalized;
        if(thighLength<.0001f || z.sqrMagnitude<.5f){WriteOffsets(false,20);return;}
        invLength=1/thighLength;UpdateSkinning(fold);
        if(dragging){
            foreach(int id in wholeLegs.Ids)legPoints[id]=(Map(id,basis[id],false,world)-center)*invLength;
            for(int i=0;i<nodes.Length;i++){
                var n=nodes[i];var native=Map(n.Id,basis[n.Id],false,world);
                nativeCloth[i]=(native-center)*invLength;
                guideCloth[i]=nativeCloth[i]+(fold?(Map(n.Id,basis[n.Id],false,folded)-native)*(n.Free*invLength):Vector3.zero);
            }
            fabric.Colliders(legPoints);fabric.Fit(nativeCloth,guideCloth,bodyUp);
            for(int i=0;i<nodes.Length;i++)nodes[i].Shift=(guideCloth[i]-nativeCloth[i])*thighLength;
            WriteOffsets(true,20,true);return;
        }
        for(int j=0;j<current.Ids.Length;j++){
            int id=current.Ids[j];current.Shape.Points[j]=PelvisPoint((Map(id,basis[id],false,world)-center)*invLength,x,up,z);
        }
        float low=0,high=0;
        foreach(var n in nodes){
            var native=Map(n.Id,basis[n.Id],false,world);
            n.Hinge=fold?(Map(n.Id,basis[n.Id],false,folded)-native)*n.Free:Vector3.zero;
            n.Point=PelvisPoint((native+n.Hinge-center)*invLength,x,up,z);
            low=Mathf.Min(low,n.Point.y);high=Mathf.Max(high,n.Point.y);
        }
        current.Shape.Build(low,high);
        for(int j=0;j<nodes.Length;j++)raw[j]=current.Shape.Gap(nodes[j].Point);
        // The rendered hem has long narrow triangles. Support their middles as well
        // as their corners, then carry each correction across the UV and trim seams.
        for(int j=0;j<clothTris.Length;j+=3){
            int a=clothTris[j],b=clothTris[j+1],c=clothTris[j+2];
            var p=nodes[a].Point;var q=nodes[b].Point;var r=nodes[c].Point;
            float d=Mathf.Max(Mathf.Max(current.Shape.Gap((p+q+r)/3),current.Shape.Gap((p+q)*.5f)),
                Mathf.Max(current.Shape.Gap((p+r)*.5f),current.Shape.Gap((q+r)*.5f)));
            if(d>0){raw[a]=Mathf.Max(raw[a],d);raw[b]=Mathf.Max(raw[b],d);raw[c]=Mathf.Max(raw[c],d);}
        }
        for(int j=0;j<nodes.Length;j++){
            var n=nodes[j];float d=raw[j];
            foreach(int k in n.Neighbors)d=Mathf.Max(d,raw[k]*.72f);
            n.Depth=d*n.Free*thighLength;
            n.Shift=n.Hinge+(n.Depth>0?(x*n.Point.x+z*n.Point.z).normalized*n.Depth:Vector3.zero);
        }
        WriteOffsets(true,20);
    }
    public bool Release(){
        if(!dirty || lastFrame==Time.frameCount)return dirty;
        lastFrame=Time.frameCount;
        return WriteOffsets(false,14);
    }
    bool WriteOffsets(bool active,float releaseSpeed,bool exact=false){
        bool changed=false;
        float fall=1-Mathf.Exp(-releaseSpeed*Mathf.Min(Time.unscaledDeltaTime,.16f));
        for(int j=0;j<nodes.Length;j++){
            var n=nodes[j];var target=active && n.Shift.sqrMagnitude>0?BindOffset(n.Id,n.Shift):Vector3.zero;
            var old=offsets[n.Id];
            var next=exact || target.sqrMagnitude>0 && Vector3.Dot(old,target)<=target.sqrMagnitude?target:Vector3.Lerp(old,target,fall);
            if(next.sqrMagnitude<1e-10f)next=Vector3.zero;
            if(next.sqrMagnitude>0)changed=true;
            offsets[n.Id]=next;buffer[n.Id]=basis[n.Id]+next;
        }
        if(changed || dirty){
            if(!copy){
                copy=UnityEngine.Object.Instantiate(original);copy.name=original.name;copy.MarkDynamic();
                var expression=new float[original.blendShapeCount];
                for(int i=0;i<expression.Length;i++)expression[i]=skin.GetBlendShapeWeight(i);
                skin.sharedMesh=copy;
                for(int i=0;i<expression.Length;i++)skin.SetBlendShapeWeight(i,expression[i]);
            }
            copy.SetVertices(buffer,0,buffer.Count,MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices);
        }
        dirty=changed;return dirty;
    }
    public void Reset()
    {
        if(!dirty)return;
        foreach(var n in nodes){offsets[n.Id]=Vector3.zero;buffer[n.Id]=basis[n.Id];}
        if(copy)copy.SetVertices(buffer,0,buffer.Count,MeshUpdateFlags.DontRecalculateBounds);
        dirty=false;
    }
    public void Dispose(){if(skin && copy && skin.sharedMesh==copy)skin.sharedMesh=original;if(copy)UnityEngine.Object.Destroy(copy);}
}
