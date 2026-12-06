using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UniVRM10;
using UnityEngine;

public static class LegClothProbe
{
    internal sealed class ContactGeometry
    {
        struct Face {public Vector3 A,B,C,Min,Max;}
        Transform[] bones;Matrix4x4[] bind;BoneWeight[] weights;Vector3[] points,world;
        int[] thigh,cloth,used;
        SkinnedMeshRenderer renderer;
        int[] sampledCloth,pins;
        internal float MaxShift,WaistShift,Width;
        Vector3[] flatCloth;
        internal float AreaRatio,StretchedFraction;
        void MeasureFabric(bool drawn){
            if(flatCloth==null)return;
            if(!drawn){foreach(int id in sampledCloth)flatCloth[id]=world[id];return;}
            float nativeArea=0,shownArea=0,stretched=0;
            for(int i=0;i<cloth.Length;i+=3){
                int a=cloth[i],b=cloth[i+1],c=cloth[i+2];
                var ab=flatCloth[b]-flatCloth[a];var ac=flatCloth[c]-flatCloth[a];
                float area=Vector3.Cross(ab,ac).magnitude;
                if(area<1e-12f)continue;
                var u=world[b]-world[a];var v=world[c]-world[a];
                shownArea+=Vector3.Cross(u,v).magnitude;nativeArea+=area;
                const float stretch=1.25f*1.25f;
                if(u.sqrMagnitude>stretch*ab.sqrMagnitude || v.sqrMagnitude>stretch*ac.sqrMagnitude ||
                    (u-v).sqrMagnitude>stretch*(ab-ac).sqrMagnitude)stretched+=area;
            }
            AreaRatio=shownArea/nativeArea;StretchedFraction=stretched/nativeArea;
        }
        public string Sectors {get;private set;}
        public int[] Example;
        public static ContactGeometry Build(Vrm10Instance avatar,bool left,bool includeTrim=false,bool wholeLeg=false)
        {
            foreach(var skin in avatar.GetComponentsInChildren<SkinnedMeshRenderer>()){
                var mats=skin.sharedMaterials;
                int c=Array.FindIndex(mats,m=>m && m.name.Split(' ')[0]=="Skirt");
                int b=Array.FindIndex(mats,m=>m && m.name.Split(' ')[0]=="Body02");
                if(c<0 || b<0)continue;
                var mesh=skin.sharedMesh;
                var g=new ContactGeometry{renderer=skin,bones=skin.bones,bind=mesh.bindposes,weights=mesh.boneWeights,points=mesh.vertices};
                g.world=new Vector3[g.points.Length];g.cloth=mesh.GetTriangles(c);
                int trim=Array.FindIndex(mats,m=>m && m.name.Split(' ')[0]=="luminous02");
                if(includeTrim && trim>=0)g.cloth=g.cloth.Concat(mesh.GetTriangles(trim)).ToArray();
                if(includeTrim){
                    g.sampledCloth=g.cloth.Distinct().ToArray();
                    var lo=g.points[g.sampledCloth[0]];var hi=lo;
                    foreach(int j in g.sampledCloth){lo=Vector3.Min(lo,g.points[j]);hi=Vector3.Max(hi,g.points[j]);}
                    g.Width=hi.x-lo.x;
                    g.pins=g.sampledCloth.Where(j=>g.points[j].y>=Mathf.Lerp(lo.y,hi.y,.91f)).ToArray();
                }
                if(wholeLeg && left)g.flatCloth=new Vector3[g.points.Length];
                var skinTris=mesh.GetTriangles(b);var picked=new List<int>();
                string leg=left?"左足D":"右足D";
                var belongs=g.bones.Select(bone=>{
                    for(var t=bone;t;t=t.parent)if(t.name==leg)return true;
                    return false;
                }).ToArray();
                if(wholeLeg){
                    var outer=new List<int>(skinTris);
                    foreach(string name in new[]{"Black02","Black03","luminous04","luminous01","Shoes"}){
                        int slot=Array.FindIndex(mats,m=>m && m.name.Split(' ')[0]==name);
                        if(slot>=0)outer.AddRange(mesh.GetTriangles(slot));
                    }
                    skinTris=outer.ToArray();
                }
                for(int i=0;i<skinTris.Length;i+=3){
                    if(!Enumerable.Range(0,3).Any(j=>wholeLeg?belongs[g.weights[skinTris[i+j]].boneIndex0]:g.bones[g.weights[skinTris[i+j]].boneIndex0].name==leg))continue;
                    picked.Add(skinTris[i]);picked.Add(skinTris[i+1]);picked.Add(skinTris[i+2]);
                }
                g.thigh=picked.ToArray();g.used=g.cloth.Concat(g.thigh).Distinct().ToArray();return g;
            }
            return null;
        }
        Face[] Project(int[] indices)
        {
            var tris=new Face[indices.Length/3];
            for(int i=0;i<tris.Length;i++){
                Vector3 a=world[indices[3*i]],b=world[indices[3*i+1]],c=world[indices[3*i+2]];
                tris[i]=new Face{A=a,B=b,C=c,Min=Vector3.Min(a,Vector3.Min(b,c)),Max=Vector3.Max(a,Vector3.Max(b,c))};
            }
            return tris;
        }
        internal string SavePose(ContactGeometry other,Animator actor,string track,int frame){
            var l=actor.GetBoneTransform(HumanBodyBones.LeftUpperLeg);var r=actor.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            var up=(actor.GetBoneTransform(HumanBodyBones.Spine).position-actor.GetBoneTransform(HumanBodyBones.Hips).position).normalized;
            var side=r.position-l.position;var x=(side-up*Vector3.Dot(side,up)).normalized;var z=Vector3.Cross(x,up);
            var center=(l.position+r.position)*.5f;
            float size=.5f*(Vector3.Distance(l.position,actor.GetBoneTransform(HumanBodyBones.LeftLowerLeg).position)+Vector3.Distance(r.position,actor.GetBoneTransform(HumanBodyBones.RightLowerLeg).position));
            var m=new Matrix4x4[bones.Length];for(int i=0;i<m.Length;i++)if(bones[i])m[i]=bones[i].localToWorldMatrix*bind[i];
            Func<int,Vector3,Vector3> q=(i,v)=>{
                var w=weights[i];
                var p=m[w.boneIndex0].MultiplyPoint3x4(v)*w.weight0;
                if(w.weight1>0)p+=m[w.boneIndex1].MultiplyPoint3x4(v)*w.weight1;
                if(w.weight2>0)p+=m[w.boneIndex2].MultiplyPoint3x4(v)*w.weight2;
                if(w.weight3>0)p+=m[w.boneIndex3].MultiplyPoint3x4(v)*w.weight3;
                p=(p-center)/size;return new Vector3(Vector3.Dot(p,x),Vector3.Dot(p,up),Vector3.Dot(p,z));
            };
            var dest=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"yyb-skirt-"+track+"-"+frame+".bin");
            using(var writer=new System.IO.BinaryWriter(System.IO.File.Create(dest))){
                var ids=cloth.Concat(thigh).Concat(other.thigh).Distinct().ToArray();
                var drawn=renderer.sharedMesh.vertices;
                writer.Write(ids.Length);
                foreach(int id in ids){
                    writer.Write(id);foreach(var v in new[]{points[id],q(id,points[id]),q(id,drawn[id])}){
                        writer.Write(v.x);writer.Write(v.y);writer.Write(v.z);
                    }
                }
                foreach(var tris in new[]{cloth,thigh,other.thigh}){writer.Write(tris.Length);foreach(int j in tris)writer.Write(j);}
            }
            return dest;
        }
        static bool Cross(Vector3 a,Vector3 b,Face tri)
        {
            var dir=b-a;var ab=tri.B-tri.A;var ac=tri.C-tri.A;
            var p=Vector3.Cross(dir,ac);float det=Vector3.Dot(ab,p);
            if(Mathf.Abs(det)<1e-13f)return false;
            var ab0=a-tri.A;float u=Vector3.Dot(ab0,p)/det;
            if(u<=.0001f || u>=.9999f)return false;
            var q=Vector3.Cross(ab0,ab);float v=Vector3.Dot(dir,q)/det;
            if(v<=.0001f || u+v>=.9999f)return false;
            float d=Vector3.Dot(ac,q)/det;return d>.0001f && d<.9999f;
        }
        public int Crossings(bool drawn=false)
        {
            var matrices=new Matrix4x4[bones.Length];
            var vertices=drawn?renderer.sharedMesh.vertices:points;
            if(drawn && pins!=null){
                foreach(int j in sampledCloth)MaxShift=Mathf.Max(MaxShift,(vertices[j]-points[j]).magnitude);
                foreach(int j in pins)WaistShift=Mathf.Max(WaistShift,(vertices[j]-points[j]).magnitude);
            }
            for(int i=0;i<bones.Length;i++)if(bones[i])matrices[i]=bones[i].localToWorldMatrix*bind[i];
            foreach(var id in used){
                var w=weights[id];var v=vertices[id];var p=matrices[w.boneIndex0].MultiplyPoint3x4(v)*w.weight0;
                if(w.weight1>0)p+=matrices[w.boneIndex1].MultiplyPoint3x4(v)*w.weight1;
                if(w.weight2>0)p+=matrices[w.boneIndex2].MultiplyPoint3x4(v)*w.weight2;
                if(w.weight3>0)p+=matrices[w.boneIndex3].MultiplyPoint3x4(v)*w.weight3;
                world[id]=p;
            }
            MeasureFabric(drawn);
            var outer=Project(cloth);var inner=Project(thigh);
            int crossed=0;var sectors=new Dictionary<string,int>();Example=null;
            for(int f=0;f<outer.Length;f++)foreach(var b in inner){
                var a=outer[f];
                if(a.Max.x<b.Min.x || a.Min.x>b.Max.x || a.Max.y<b.Min.y || a.Min.y>b.Max.y || a.Max.z<b.Min.z || a.Min.z>b.Max.z)continue;
                if(Cross(a.A,a.B,b)||Cross(a.B,a.C,b)||Cross(a.C,a.A,b)||Cross(b.A,b.B,a)||Cross(b.B,b.C,a)||Cross(b.C,b.A,a)){
                    if(Example==null)Example=new[]{cloth[3*f],cloth[3*f+1],cloth[3*f+2]};
                    string name=bones[weights[cloth[3*f]].boneIndex0].name;
                    int count;sectors.TryGetValue(name,out count);sectors[name]=count+1;
                    crossed++;break;
                }
            }
            Sectors=string.Join(",",sectors.OrderByDescending(x=>x.Value).Take(4).Select(x=>x.Key+"="+x.Value).ToArray());
            return crossed;
        }
    }
    // The lowest vertex in each group comes from the drawable Skirt submesh.
    // The native renderer evaluates the same bind poses and four bone weights.
    internal sealed class Hem
    {
        public Transform Root;
        BoneWeight weight;
        Transform[] bones;
        Matrix4x4[] bind;
        Vector3 position;
        SkinnedMeshRenderer renderer;
        int id;
        public Hem(SkinnedMeshRenderer renderer,int id,Transform[] bones,Matrix4x4[] bind,BoneWeight w,Vector3 v)
        {this.renderer=renderer;this.id=id;this.bones=bones;this.bind=bind;weight=w;position=v;Root=bones[w.boneIndex0];}
        Vector3 Bone(int index,Vector3 v)
        {
            var point=bind[index].MultiplyPoint3x4(v);
            return bones[index].TransformPoint(point);
        }
        public Vector3 World(LegSkirtCloth shape=null)
        {
            var offsets=shape?shape.DisplayOffsets(renderer):null;
            return Pose(offsets!=null?position+offsets[id]:position);
        }
        public Vector3[] DisplayedVertices(){return renderer.sharedMesh.vertices;}
        public Vector3 Rendered(Vector3[] vertices){return Pose(vertices[id]);}
        Vector3 Pose(Vector3 v)
        {
            var p=weight.weight0*Bone(weight.boneIndex0,v);
            if(weight.weight1>0)p+=weight.weight1*Bone(weight.boneIndex1,v);
            if(weight.weight2>0)p+=weight.weight2*Bone(weight.boneIndex2,v);
            if(weight.weight3>0)p+=weight.weight3*Bone(weight.boneIndex3,v);
            return p;
        }
        public static Hem[] Find(Vrm10Instance vrm)
        {
            foreach(var skin in vrm.GetComponentsInChildren<SkinnedMeshRenderer>()){
                var mesh=skin.sharedMesh;if(!mesh)continue;
                var materials=skin.sharedMaterials;
                int sub=Array.FindIndex(materials,m=>m && m.name.Split(' ')[0]=="Skirt");
                if(sub<0)continue;
                var points=mesh.vertices;var weights=mesh.boneWeights;var bones=skin.bones;var bind=mesh.bindposes;
                return mesh.GetTriangles(sub).Distinct().Where(i=>weights[i].weight0>.55f &&
                    bones[weights[i].boneIndex0].name.StartsWith("スカート_0_",StringComparison.Ordinal))
                    .GroupBy(i=>weights[i].boneIndex0)
                    .Select(group=>group.OrderBy(i=>points[i].y).First())
                    .Select(i=>new Hem(skin,i,bones,bind,weights[i],points[i])).ToArray();
            }
            return new Hem[0];
        }
    }
    public static IEnumerator Run(Vrm10Instance vrm,BodyTouch touch)
    {
        var cam=Camera.main;var h=vrm.Humanoid;var cloth=touch.Limbs.Cloth;
        var hem=Hem.Find(vrm);
        if(hem.Length!=16){Debug.LogError("[YYB leg cloth] missing garment sectors="+hem.Length+" pass=False");yield break;}
        try{
            foreach(bool left in new[]{true,false}){
                yield return new WaitForSecondsRealtime(.25f);yield return new WaitForEndOfFrame();
                var part=left?PetPart.LeftLeg:PetPart.RightLeg;
                var hip=h.GetBoneTransform(HumanBodyBones.Hips);
                var spine=h.GetBoneTransform(HumanBodyBones.Spine);
                var a=h.GetBoneTransform(left?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg);
                var b=h.GetBoneTransform(left?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg);
                var other=h.GetBoneTransform(left?HumanBodyBones.RightUpperLeg:HumanBodyBones.LeftUpperLeg);
                var toe=h.GetBoneTransform(left?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot);
                float length=Vector3.Distance(a.position,b.position);
                float size=Vector2.Distance(cam.WorldToScreenPoint(hip.position),cam.WorldToScreenPoint(
                    h.GetBoneTransform(HumanBodyBones.Head).position));
                Vector2 p=cam.WorldToScreenPoint(toe.position);
                if(touch.Pick(cam,p)!=part && !touch.TrySample(cam,part,out p)){
                    Debug.LogError("[YYB leg cloth] missing leg "+part+" pass=False");continue;
                }
                var side=(a.position-other.position).normalized;
                var localUp=hip.InverseTransformDirection((spine.position-hip.position).normalized);
                var before=new Vector3[hem.Length];
                var original=hem.Select(v=>hip.InverseTransformPoint(v.World())).ToArray();
                var selected=hem.Select(v=>Vector3.Dot(v.Root.position-(a.position+other.position)*.5f,side)/length).ToArray();
                var rendered=new Vector3[hem.Length];
                var geometry=ContactGeometry.Build(vrm,left);
                int neutralCross=geometry.Crossings(),nativeCross=-1,shownCross=-1;bool measure=false;string nativeSectors="",details="";
                int frames=0,renderFrame=-1,timed=0;float extra=0,away=0,rise=0;bool observing=true;
                double contactMs=0,maxContactMs=0;
                cloth.ObserveRender=pre=>{
                    if(measure){
                        if(pre){nativeCross=geometry.Crossings();nativeSectors=geometry.Sectors;}
                        else{shownCross=geometry.Crossings(true);measure=false;
                            if(geometry.Example!=null)details=string.Join(" / ",geometry.Example.Select(i=>cloth.DescribeVertex(i)).ToArray());
                        }
                    }
                    if(!observing){
                        if(!pre){var vertices=hem[0].DisplayedVertices();for(int i=0;i<hem.Length;i++)rendered[i]=hem[i].Rendered(vertices);renderFrame=Time.frameCount;}
                        return;
                    }
                    if(pre){for(int i=0;i<hem.Length;i++)before[i]=hem[i].World();return;}
                    var up=hip.TransformDirection(localUp);frames++;
                    if(frames>2){timed++;contactMs+=cloth.LastContactMs;maxContactMs=Math.Max(maxContactMs,cloth.LastContactMs);}
                    for(int i=0;i<hem.Length;i++){
                        var after=hem[i].World(cloth);
                        float lift=Vector3.Dot(after-before[i],up)/length;
                        if(selected[i]>.05f){
                            extra=Mathf.Max(extra,lift);
                            rise=Mathf.Max(rise,Vector3.Dot(after-hip.TransformPoint(original[i]),up)/length);
                        }else if(selected[i]<-.20f)away=Mathf.Max(away,Mathf.Abs(lift));
                    }
                };
                LimbProbe.PressAt(touch,p);
                yield return new WaitForSecondsRealtime(.13f);
                bool noMovement=!cloth.enabled;
                float sign=cam.WorldToScreenPoint(a.position).x>=cam.WorldToScreenPoint(other.position).x?1:-1;
                Vector2 offset=new Vector2(sign*size*.33f,size*.56f);
                for(int step=1;step<=5;step++){
                    LimbProbe.DragTo(p+offset*(step/5f));yield return new WaitForSecondsRealtime(.07f);
                }
                yield return new WaitForSecondsRealtime(.28f);
                measure=true;yield return null;yield return new WaitForEndOfFrame();
                Debug.Log("[YYB garment contact] side="+part+" neutralCross="+neutralCross+" nativeCross="+nativeCross+" shownCross="+shownCross+" sectors="+geometry.Sectors);
                Debug.Log("[YYB garment details] native="+nativeSectors+" shown="+details);
                Debug.Log(string.Format(CultureInfo.InvariantCulture,"[YYB garment time] side={0} meanMs={1:F3} maxMs={2:F3} samples={3}",part,contactMs/Math.Max(1,timed),maxContactMs,timed));
                if(left){
                    yield return new WaitForEndOfFrame();
                    Vector2 head=cam.WorldToScreenPoint(h.GetBoneTransform(HumanBodyBones.Head).position);
                    Vector2 feet=cam.WorldToScreenPoint(h.GetBoneTransform(HumanBodyBones.RightFoot).position);
                    float span=Vector2.Distance(head,feet);
                    int height=Mathf.Clamp(Mathf.CeilToInt(span*1.52f),32,Screen.height);
                    int width=Mathf.Clamp(Mathf.CeilToInt(span*1.25f),32,Screen.width);
                    var center=Vector2.Lerp(feet,head,.56f);
                    MenuProbe.FramePicture("pet-leg-cloth",new Rect(Mathf.Clamp((int)center.x-width/2,0,Screen.width-width),
                        Mathf.Clamp((int)center.y-height/2,0,Screen.height-height),width,height));
                }
                bool captured=touch.Limbs.Captured==part;observing=false;
                LimbProbe.LiftButton();
                int traced=0;float error=0;bool edgeHit=false;
                for(int j=0;j<4;j++){
                    yield return new WaitForEndOfFrame();
                    if(renderFrame!=Time.frameCount)continue;
                    for(int i=0;i<hem.Length;i++){
                        if(selected[i]<=.05f)continue;
                        Vector2 drawn=cam.WorldToScreenPoint(rendered[i]);
                        Vector2 picked=cam.WorldToScreenPoint(hem[i].World(cloth));
                        error=Mathf.Max(error,Vector2.Distance(drawn,picked));traced++;
                        if(edgeHit)continue;
                        // Sample just inside the measured hem at the material boundary.
                        Vector2 inward=((Vector2)cam.WorldToScreenPoint(hem[i].Root.position)-drawn).normalized;
                        edgeHit=touch.Pick(cam,drawn+inward*1.5f)==PetPart.Skirt;
                    }
                }
                yield return new WaitForSecondsRealtime(1.35f);
                bool settled=!cloth.enabled && touch.Limbs.Captured==PetPart.None;
                bool pass=noMovement && captured && frames>=3 && rise>.012f && away<.015f && settled && traced>0 && error<.25f && edgeHit && nativeCross>=0 && shownCross<=neutralCross;
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "[YYB leg cloth] side={0} unpressedFoldClear={1} captured={2} meshRise={3:F4} added={4:F4} opposite={5:F4} frames={6} settled={7} edgeSamples={8} edgeErrorPx={9:F4} edgeHit={10} pass={11}",
                    part,noMovement,captured,rise,extra,away,frames,settled,traced,error,edgeHit,pass));
                cloth.ObserveRender=null;LimbProbe.EndInput(touch);
            }
        }finally{cloth.ObserveRender=null;LimbProbe.EndInput(touch);}
    }
}
