using System;
using System.Collections.Generic;
using UnityEngine;
using UniVRM10;

// Only sampled on mouse-down. Resolve the nearest opaque triangle of the posed avatar,
// so an arm crossing a shirt still belongs to the arm and gaps between strands stay free.
sealed class PetDragSurface
{
    sealed class Section
    {
        public int[] Indices;
        public PetPart Override;
        public Texture2D Texture;
        public Vector2 Scale,Offset;
        public float Cutoff;
        public Bounds Bounds;
    }
    sealed class Skin
    {
        struct Delta { public int Vertex; public Vector3 Value; }
        public SkinnedMeshRenderer Renderer;
        public Vector2[] UV;
        public PetPart[] Regions;
        public Section[] Sections;
        Mesh mesh;
        Transform[] bones;
        BoneWeight[] weights;
        Matrix4x4[] bind,world;
        Vector3[] source,withMorphs;
        Delta[][][] frames;
        int frame=-1,poseVersion;
        public Vector3[] Posed;

        public void Bind(BoneWeight[] originalWeights,Transform[] joints)
        {
            mesh=Renderer.sharedMesh;bones=joints;weights=originalWeights;bind=mesh.bindposes;
            world=new Matrix4x4[bones.Length];source=mesh.vertices;
            withMorphs=new Vector3[source.Length];Posed=new Vector3[source.Length];
            frames=new Delta[mesh.blendShapeCount][][];
        }
        void MixFrame(int shape,int index,float factor)
        {
            if(Mathf.Abs(factor)<.00001f)return;
            if(frames[shape]==null)frames[shape]=new Delta[mesh.GetBlendShapeFrameCount(shape)][];
            var sparse=frames[shape][index];
            if(sparse==null){
                var deltas=new Vector3[source.Length];
                mesh.GetBlendShapeFrameVertices(shape,index,deltas,null,null);
                var affected=new List<Delta>();
                for(int i=0;i<deltas.Length;i++)if(deltas[i].sqrMagnitude>1e-14f)
                    affected.Add(new Delta{Vertex=i,Value=deltas[i]});
                frames[shape][index]=sparse=affected.ToArray();
            }
            foreach(var delta in sparse)withMorphs[delta.Vertex]+=factor*delta.Value;
        }
        void MixShapes()
        {
            Array.Copy(source,withMorphs,source.Length);
            for(int i=0;i<frames.Length;i++){
                float w=Renderer.GetBlendShapeWeight(i);
                if(Mathf.Abs(w)<.00001f)continue;
                int count=mesh.GetBlendShapeFrameCount(i);
                if(count==0)continue;
                int end=0;
                while(end+1<count && w>mesh.GetBlendShapeFrameWeight(i,end))end++;
                float low=end==0?0:mesh.GetBlendShapeFrameWeight(i,end-1);
                float high=mesh.GetBlendShapeFrameWeight(i,end);
                float t=Mathf.Abs(high-low)>.00001f?(w-low)/(high-low):1;
                if(end>0)MixFrame(i,end-1,1-t);
                MixFrame(i,end,t);
            }
        }
        public void UpdatePose(LegSkirtCloth cloth)
        {
            int version=cloth ? cloth.DisplayVersion : 0;
            if(frame==Time.frameCount && version==poseVersion)return;
            MixShapes();
            bool folded=cloth && cloth.enabled;
            var offsets=folded?cloth.DisplayOffsets(Renderer):null;
            for(int i=0;i<world.Length;i++){
                var bone=bones[i];
                world[i]=bone ? bone.localToWorldMatrix*bind[i] : Renderer.transform.localToWorldMatrix;
            }
            for(int i=0;i<Posed.Length;i++){
                var point=withMorphs[i];
                if(offsets!=null)point+=offsets[i];
                if(i>=weights.Length || weights[i].weight0<=0){Posed[i]=Renderer.transform.TransformPoint(point);continue;}
                var w=weights[i];
                var p=world[w.boneIndex0].MultiplyPoint3x4(point)*w.weight0;
                if(w.weight1>0)p+=world[w.boneIndex1].MultiplyPoint3x4(point)*w.weight1;
                if(w.weight2>0)p+=world[w.boneIndex2].MultiplyPoint3x4(point)*w.weight2;
                if(w.weight3>0)p+=world[w.boneIndex3].MultiplyPoint3x4(point)*w.weight3;
                Posed[i]=p;
            }
            foreach(var section in Sections){
                var tri=section.Indices;
                if(tri.Length==0)continue;
                var box=new Bounds(Posed[tri[0]],Vector3.zero);
                foreach(int i in tri)box.Encapsulate(Posed[i]);
                section.Bounds=box;
            }
            frame=Time.frameCount;poseVersion=version;
        }
    }
    readonly List<Skin> skins=new List<Skin>();
    readonly Dictionary<Texture2D,Alpha> unreadable=new Dictionary<Texture2D,Alpha>();
    readonly LegSkirtCloth cloth;
    int lastFrame=-1,lastVersion;
    Camera lastCam;
    Vector2 lastPoint;
    PetPart lastHit;
    public PetDragSurface(Vrm10Instance avatar)
    {
        cloth=avatar.GetComponent<LegSkirtCloth>();
        var regions=new Dictionary<Transform,PetPart>();
        var h=avatar.Humanoid;
        Action<HumanBodyBones,PetPart> bind=(id,part)=>{
            var t=h.GetBoneTransform(id);if(t)regions[t]=part;
        };
        bind(HumanBodyBones.Head,PetPart.Crown);
        bind(HumanBodyBones.LeftUpperArm,PetPart.LeftHand);bind(HumanBodyBones.RightUpperArm,PetPart.RightHand);
        bind(HumanBodyBones.LeftUpperLeg,PetPart.LeftLeg);bind(HumanBodyBones.RightUpperLeg,PetPart.RightLeg);
        bind(HumanBodyBones.Chest,PetPart.Chest);
        bind(HumanBodyBones.Neck,PetPart.Torso);
        bind(HumanBodyBones.LeftShoulder,PetPart.Torso);bind(HumanBodyBones.RightShoulder,PetPart.Torso);
        foreach(var renderer in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            var mesh=renderer.sharedMesh;
            if(!mesh || mesh.vertexCount==0)continue;
            var bones=renderer.bones;
            var parts=new PetPart[bones.Length];
            for(int i=0;i<bones.Length;i++)parts[i]=Bone(bones[i],regions);
            var weights=mesh.boneWeights;
            var vertices=new PetPart[mesh.vertexCount];
            for(int i=0;i<vertices.Length;i++){
                if(i>=weights.Length){vertices[i]=PetPart.Torso;continue;}
                var w=weights[i];
                var a=parts[w.boneIndex0];
                var b=w.weight1>0?parts[w.boneIndex1]:a;
                var c=w.weight2>0?parts[w.boneIndex2]:a;
                var d=w.weight3>0?parts[w.boneIndex3]:a;
                float wa=w.weight0+(a==b?w.weight1:0)+(a==c?w.weight2:0)+(a==d?w.weight3:0);
                float wb=w.weight1+(b==c?w.weight2:0)+(b==d?w.weight3:0);
                float wc=w.weight2+(c==d?w.weight3:0);
                vertices[i]=wa>=wb && wa>=wc?a:wb>=wc?b:c;
            }
            var materials=renderer.sharedMaterials;
            var ss=new List<Section>();
            for(int i=0;i<Math.Min(materials.Length,mesh.subMeshCount);i++){
                var m=materials[i];if(!m)continue;
                string name=m.name.Replace(" (Instance)","");
                if(name=="Hair shadow")continue; // translucent shadow decal on the face
                var category=PetPart.None;
                if(name.StartsWith("face") || name.StartsWith("eye") || name.StartsWith("Glasses"))category=PetPart.Face;
                else if(name=="Skirt" || name=="luminous02")category=PetPart.Skirt;
                else if(name.StartsWith("Hair") && name!="Hair01")category=PetPart.Crown;
                float cutoff=m.HasProperty("_Cutoff")?m.GetFloat("_Cutoff"):.37f;
                if(name.StartsWith("Glasses"))cutoff=.05f;
                ss.Add(new Section{Indices=mesh.GetTriangles(i),Override=category,Texture=m.mainTexture as Texture2D,
                    Scale=m.mainTextureScale,Offset=m.mainTextureOffset,Cutoff=cutoff});
            }
            var skin=new Skin{Renderer=renderer,UV=mesh.uv,Regions=vertices,Sections=ss.ToArray()};
            skin.Bind(weights,bones);skins.Add(skin);
        }
    }
    static PetPart Bone(Transform bone,Dictionary<Transform,PetPart> regions)
    {
        for(var t=bone;t;t=t.parent){
            string name=t.name;
            if(name.StartsWith("左hair",StringComparison.Ordinal))return PetPart.LeftTail;
            if(name.StartsWith("右hair",StringComparison.Ordinal))return PetPart.RightTail;
            if(name.StartsWith("ﾈｸﾀｲ",StringComparison.Ordinal))return PetPart.Tie;
            if(name.StartsWith("スカート",StringComparison.Ordinal))return PetPart.Skirt;
            PetPart part;if(regions.TryGetValue(t,out part))return part;
        }
        return PetPart.Torso;
    }

    // Imported VRM atlases may be GPU-only. Cache their alpha on first actual hit.
    sealed class Alpha
    {
        readonly byte[] alpha;
        readonly int w,h;
        readonly bool repeat;
        public Alpha(Texture2D source)
        {
            w=source.width;h=source.height;repeat=source.wrapMode==TextureWrapMode.Repeat;
            var target=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32);
            var active=RenderTexture.active;
            var copy=new Texture2D(w,h,TextureFormat.RGBA32,false);
            try {
                Graphics.Blit(source,target);RenderTexture.active=target;
                copy.ReadPixels(new Rect(0,0,w,h),0,0,false);copy.Apply();
                var pixels=copy.GetPixels32();
                // Fully opaque images do not need a retained copy.
                if(Array.Exists(pixels,p=>p.a<255)){
                    alpha=new byte[pixels.Length];
                    for(int i=0;i<pixels.Length;i++)alpha[i]=pixels[i].a;
                }
            }finally{
                RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);UnityEngine.Object.Destroy(copy);
            }
        }
        int Index(int p,int size){return repeat?(p%size+size)%size:Mathf.Clamp(p,0,size-1);}
        public float At(Vector2 uv)
        {
            if(alpha==null)return 1;
            float x=uv.x*w-.5f,y=uv.y*h-.5f;
            int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y);
            int l=Index(ix,w),r=Index(ix+1,w),b=Index(iy,h)*w,t=Index(iy+1,h)*w;
            return Mathf.Lerp(Mathf.Lerp(alpha[b+l],alpha[b+r],x-ix),Mathf.Lerp(alpha[t+l],alpha[t+r],x-ix),y-iy)/255;
        }
    }
    bool Opaque(Section s,Vector2[] uv,int a,int b,int c,float u,float v)
    {
        var tex=s.Texture;
        if(!tex || s.Cutoff<=0 || uv.Length==0)return true;
        Vector2 p=uv[a]+u*(uv[b]-uv[a])+v*(uv[c]-uv[a]);
        p=new Vector2(p.x*s.Scale.x+s.Offset.x,p.y*s.Scale.y+s.Offset.y);
        if(tex.isReadable)return tex.GetPixelBilinear(p.x,p.y).a>=s.Cutoff;
        Alpha map;
        if(!unreadable.TryGetValue(tex,out map)){map=new Alpha(tex);unreadable.Add(tex,map);}
        return map.At(p)>=s.Cutoff;
    }
    static PetPart Region(Section s,PetPart[] regions,int a,int b,int c,float u,float v)
    {
        if(s.Override!=PetPart.None)return s.Override;
        var pa=regions[a];var pb=regions[b];var pc=regions[c];
        float wa=1-u-v+(pa==pb?u:0)+(pa==pc?v:0);
        float wb=u+(pb==pc?v:0);
        return wa>=wb && wa>=v?pa:wb>=v?pb:pc;
    }
    public bool TryPick(Camera cam,Vector2 point,out PetPart part)
    {
        part=PetPart.None;
        if(!cam || !cam.pixelRect.Contains(point))return false;
        int version=cloth ? cloth.DisplayVersion : 0;
        if(lastFrame==Time.frameCount && lastVersion==version && lastCam==cam && (point-lastPoint).sqrMagnitude<.0001f){
            part=lastHit;return part!=PetPart.None;
        }
        var world=cam.ScreenPointToRay(point);
        float nearest=1e30f;
        foreach(var skin in skins){
            var r=skin.Renderer;if(!r || !r.enabled || !r.gameObject.activeInHierarchy)continue;
            skin.UpdatePose(cloth);
            var origin=world.origin;
            var dir=world.direction;
            foreach(var s in skin.Sections){
                if(!s.Bounds.IntersectRay(world))continue;
                var ii=s.Indices;var posed=skin.Posed;
                for(int t=0;t<ii.Length;t+=3){
                    int a=ii[t],b=ii[t+1],c=ii[t+2];
                    var ab=posed[b]-posed[a];var ac=posed[c]-posed[a];
                    var cross=Vector3.Cross(dir,ac);
                    float det=Vector3.Dot(ab,cross);
                    if(Mathf.Abs(det)<1e-12f)continue;
                    var offset=origin-posed[a];float u=Vector3.Dot(offset,cross)/det;
                    if(u<0 || u>1)continue;
                    var normal=Vector3.Cross(offset,ab);float v=Vector3.Dot(dir,normal)/det;
                    if(v<0 || u+v>1)continue;
                    float dist=Vector3.Dot(ac,normal)/det;
                    if(dist<0 || dist>=nearest || !Opaque(s,skin.UV,a,b,c,u,v))continue;
                    nearest=dist;part=Region(s,skin.Regions,a,b,c,u,v);
                }
            }
        }
        lastFrame=Time.frameCount;lastVersion=version;lastCam=cam;lastPoint=point;lastHit=part;
        return part!=PetPart.None;
    }

    public bool TrySample(Camera cam,PetPart part,out Vector2 point)
    {
        point=Vector2.zero;
        foreach(var skin in skins){
            var r=skin.Renderer;if(!r || !r.enabled || !r.gameObject.activeInHierarchy)continue;
            skin.UpdatePose(cloth);
            foreach(var s in skin.Sections){
                var ii=s.Indices;
                int step=Math.Max(1,ii.Length/(3*180));
                for(int i=0;i<ii.Length;i+=3*step){
                    int a=ii[i],b=ii[i+1],c=ii[i+2];
                    if(Region(s,skin.Regions,a,b,c,1f/3,1f/3)!=part)continue;
                    var p=cam.WorldToScreenPoint((skin.Posed[a]+skin.Posed[b]+skin.Posed[c])/3);
                    if(p.z<=0 || !cam.pixelRect.Contains(p))continue;
                    PetPart hit;if(TryPick(cam,p,out hit) && hit==part){point=p;return true;}
                }
            }
        }
        return false;
    }
}
