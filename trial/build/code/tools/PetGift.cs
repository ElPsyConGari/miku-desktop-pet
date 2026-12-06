using System.Collections.Generic;
using UnityEngine;

sealed class PetGift
{
    readonly Transform root,wrist,palm,hips,neck;
    readonly GuitarArm strumming,fretting;
    readonly Dictionary<string,GameObject> objects=new Dictionary<string,GameObject>();
    GameObject shown;
    static Material material;
    static readonly Dictionary<string,Mesh> models=new Dictionary<string,Mesh>();
    AudioSource amp;
    PetGuitar guitar;
    readonly PetWotagei sticks;
    readonly Transform shoulderR,shoulderL;
    string id="";
    bool leftReach;
    bool reachSideKnown;
    float accentUntil;
    public string Equipped {get{return id;}}
    readonly int layer;
    readonly float size,guitarSize;
    float equipped,lastStrum;
    int nextChord;
    static readonly string[] chords={"guitar-c","guitar-f","guitar-g"};
    public PetGift(Animator actor,PetWotagei sticks)
    {
        root=actor.transform;hips=actor.GetBoneTransform(HumanBodyBones.Hips);neck=actor.GetBoneTransform(HumanBodyBones.Neck);
        this.sticks=sticks;
        shoulderR=actor.GetBoneTransform(HumanBodyBones.RightUpperArm);shoulderL=actor.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        strumming=new GuitarArm(actor,false);fretting=new GuitarArm(actor,true);
        wrist=actor.GetBoneTransform(HumanBodyBones.RightHand);palm=actor.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();layer=skin ? skin.gameObject.layer : actor.gameObject.layer;
        size=Vector3.Distance(actor.transform.InverseTransformPoint(wrist.position),actor.transform.InverseTransformPoint(palm.position))*4.4f;
        guitarSize=Vector3.Distance(root.InverseTransformPoint(hips.position),root.InverseTransformPoint(neck.position))*1.50f;
    }
    public void Hide(){
        if(id=="lightstick"){sticks.Hide();sticks.CancelTechnique();}
        if(id=="guitar" || id=="leek"){strumming.Restore();fretting.Restore();if(amp)amp.Stop();}
        if(shown)shown.SetActive(false);shown=null;id="";
    }
    public void Show(string key,bool sound=true)
    {
        Hide();if(!MaterialReady())return;
        id=key;equipped=Time.unscaledTime;accentUntil=equipped+2;
        if(key=="lightstick")return;
        if(!objects.TryGetValue(key,out shown)) {
            shown=Model(key,key=="guitar"?root:wrist,layer,"YYB gift "+key);
            if(!shown){id="";return;}
            if(key=="guitar"){
                amp=shown.AddComponent<AudioSource>();amp.playOnAwake=false;
                guitar=shown.AddComponent<PetGuitar>();
            }
            objects.Add(key,shown);
        }
        shown.SetActive(true);equipped=Time.unscaledTime;
        if(key=="guitar"){nextChord=0;guitar.Chord();if(sound)Strum();}
    }
    public bool Accent {get{return Time.unscaledTime<accentUntil;}}
    public void Use(){
        if(id=="guitar"){Strum();return;}
        accentUntil=Time.unscaledTime+2.3f;
    }
    public static bool BladeHit(Transform tr,Camera cam,Vector2 p){
        if(!cam)return false;
        Vector3 a=cam.WorldToScreenPoint(tr.TransformPoint(new Vector3(0,-.2f,0)));
        Vector3 b=cam.WorldToScreenPoint(tr.TransformPoint(new Vector3(0,1.05f,0)));
        if(a.z<=0 || b.z<=0)return false;
        Vector2 line=(Vector2)(b-a),delta=p-(Vector2)a;
        return (delta-line*Mathf.Clamp01(Vector2.Dot(delta,line)/Mathf.Max(1,line.sqrMagnitude))).magnitude<Mathf.Clamp(line.magnitude*.11f,5,15);
    }
    public void EndReach(){if(reachSideKnown){strumming.Restore();fretting.Restore();}reachSideKnown=false;}
    public void Reach(Camera cam,Vector2 pointer){
        if(!cam || !shoulderL || !shoulderR)return;
        Vector3 l=cam.WorldToScreenPoint(shoulderL.position),r=cam.WorldToScreenPoint(shoulderR.position);
        float dl=Vector2.Distance(pointer,l),dr=Vector2.Distance(pointer,r);
        if(!reachSideKnown || Mathf.Abs(dl-dr)>Vector2.Distance(l,r)*.32f){
            bool next=dl<dr;
            if(reachSideKnown && leftReach!=next)(leftReach?fretting:strumming).Restore();
            leftReach=next;reachSideKnown=true;
        }
        var shoulder=leftReach?shoulderL:shoulderR;var far=leftReach?shoulderR:shoulderL;
        float span=Vector3.Distance(shoulder.position,far.position);
        var target=cam.ScreenToWorldPoint(new Vector3(pointer.x,pointer.y,cam.WorldToScreenPoint(shoulder.position).z));
        var side=(shoulder.position-far.position).normalized;
        (leftReach?fretting:strumming).Aim(target-cam.transform.forward*span*.9f,side-cam.transform.up*.6f,.94f);
    }
    public void Strum()
    {
        if(!shown || !amp || id!="guitar")return;
        var settings=SaveLoadHandler.Instance;
        amp.volume=(settings!=null && settings.data!=null?settings.data.petVolume:1)*.74f;
        guitar.Chord();
        PetAudio.Play(amp,chords[nextChord]);nextChord=(nextChord+1)%chords.Length;lastStrum=Time.unscaledTime;
    }
    public bool PlayingGuitar {get{return id=="guitar" && guitar && guitar.Playing;}}
    public void GuitarKeys(PetGiftCursor cursor,bool available){
        if(guitar && guitar.Keys(cursor,available))lastStrum=Time.unscaledTime;
    }
    public bool Hit(Camera cam,Vector2 screen)
    {
        if(id=="lightstick")return sticks.Hit(cam,screen);
        if(!shown || !cam)return false;
        if(id=="leek")return BladeHit(shown.transform,cam,screen);
        // Invert the on-screen axes of the guitar's face. The transparent cutaways stay clickable as avatar.
        var tr=shown.transform;
        Vector2 origin=cam.WorldToScreenPoint(tr.TransformPoint(new Vector3(0,0,-.04f)));
        Vector2 x=(Vector2)cam.WorldToScreenPoint(tr.TransformPoint(new Vector3(1,0,-.04f)))-origin;
        Vector2 y=(Vector2)cam.WorldToScreenPoint(tr.TransformPoint(new Vector3(0,1,-.04f)))-origin;
        Vector2 d=screen-origin;float determinant=x.x*y.y-x.y*y.x;
        if(Mathf.Abs(determinant)<.0001f)return false;
        float u=(d.x*y.y-d.y*y.x)/determinant,v=(x.x*d.y-x.y*d.x)/determinant;
        return Inside(BodyCentre,u,v) || Inside(HornTop,u,v) || Inside(HornBottom,u,v) ||
            Inside(Headstock,u,v) || (u>=.025f && u<=.60f && Mathf.Abs(v)<.030f);
    }
    static bool Inside(float[,] outline,float x,float y)
    {
        for(int i=1;i<outline.GetLength(0);i++) {
            float left=outline[i-1,0],right=outline[i,0];
            if(x<left || x>right)continue;
            float t=(x-left)/(right-left);
            return y>=Mathf.Lerp(outline[i-1,1],outline[i,1],t) && y<=Mathf.Lerp(outline[i-1,2],outline[i,2],t);
        }
        return false;
    }
    public void Pose(Camera cam,float time,bool animate,bool backGuitar=false)
    {
        if(!cam || id=="")return;
        bool accent=time<accentUntil;
        if(id=="lightstick")return;
        if(!shown)return;
        if(id=="guitar"){
            var tr=shown.transform;var view=cam.transform;
            if(backGuitar && shoulderL && shoulderR){
                if(tr.parent!=root)tr.SetParent(root,false);
                var right=(shoulderR.position-shoulderL.position).normalized;
                var torso=neck.position-hips.position;
                var front=Vector3.Cross(right,torso).normalized;
                tr.localScale=Vector3.one*guitarSize;
                tr.SetPositionAndRotation(hips.position+torso*.32f-front*torso.magnitude*.47f,
                    Quaternion.LookRotation(front,torso)*Quaternion.AngleAxis(55,Vector3.forward));
                return;
            }
            if(!animate){
                var grip=fretting.Grip;
                if(grip && tr.parent!=grip){
                    tr.SetParent(root,false);tr.localScale=Vector3.one*guitarSize;
                    tr.rotation=view.rotation*Quaternion.AngleAxis(28,Vector3.forward);
                    tr.position=grip.position-tr.TransformVector(new Vector3(.27f,.003f,-.076f));
                    tr.SetParent(grip,true);
                }
                return;
            }
            if(tr.parent!=root)tr.SetParent(root,true);
            float span=Vector3.Distance(hips.position,neck.position);
            tr.SetPositionAndRotation(Vector3.Lerp(hips.position,neck.position,.28f)-view.forward*span*.46f-view.right*span*.14f,
                view.rotation*Quaternion.AngleAxis(20,Vector3.forward));
            tr.localScale=Vector3.one*guitarSize;
            float beat=Mathf.Clamp01((time-lastStrum)/.42f);
            float pick=guitar.PickOffset(beat);
            float blend=Mathf.SmoothStep(0,1,Mathf.Clamp01((time-equipped)/.20f));
            strumming.Place(tr,new Vector3(-.067f,.026f+pick,-.07f),new Vector3(-.025f,-.03f+pick,-.064f),-view.right-view.up,blend);
            Vector2 fret=guitar.Fret;
            fretting.Place(tr,new Vector3(fret.x+.01f,fret.y-.053f,-.025f),new Vector3(fret.x,fret.y,-.076f),view.right*.55f-view.up,blend);
            return;
        }
        float phase=(time-equipped)*6.4f;
        float wave=Mathf.Sin(phase),m=accent?1:.59f;
        if(animate && shoulderR && shoulderL){
            var side=(shoulderR.position-shoulderL.position).normalized;float span=Vector3.Distance(shoulderR.position,shoulderL.position);
            var v=cam.transform;
            var target=shoulderR.position+span*(side*(.46f+.31f*wave*m)+v.up*(-.16f+.71f*wave*m)-v.forward*.9f);
            strumming.Aim(target,side*.8f-v.up,.95f);
        }
        var anchor=Vector3.Lerp(wrist.position,palm.position,.83f);
        var rotation=animate?cam.transform.rotation*Quaternion.AngleAxis(18+45f*wave*m,Vector3.forward):wrist.rotation;
        shown.transform.SetPositionAndRotation(anchor,rotation);
        shown.transform.localScale=Vector3.one*size;
    }
    sealed class GuitarArm
    {
        readonly AnimatedJoint upper,lower,hand;
        readonly Transform fingers;
        public GuitarArm(Animator actor,bool left){
            upper=new AnimatedJoint(actor.GetBoneTransform(left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm));
            lower=new AnimatedJoint(actor.GetBoneTransform(left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm));
            hand=new AnimatedJoint(actor.GetBoneTransform(left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand));
            fingers=actor.GetBoneTransform(left?HumanBodyBones.LeftMiddleProximal:HumanBodyBones.RightMiddleProximal);
        }
        public Transform Grip {get{return fingers?fingers:hand.Bone;}}
        public void Restore(){if(upper.Bone)upper.ReadAnimatedPose();if(lower.Bone)lower.ReadAnimatedPose();if(hand.Bone)hand.ReadAnimatedPose();}
        public void Aim(Vector3 goal,Vector3 pole,float blend){TwoBonePose.Aim(upper,lower,hand.Bone,goal,pole,blend);}
        public void Place(Transform tr,Vector3 wristTarget,Vector3 fingerTarget,Vector3 pole,float blend){
            if(!TwoBonePose.Aim(upper,lower,hand.Bone,tr.TransformPoint(wristTarget),pole,blend) || !fingers)return;
            hand.ReadAnimatedPose();
            var aim=tr.TransformPoint(fingerTarget)-hand.Bone.position;
            var turn=Quaternion.FromToRotation(fingers.position-hand.Bone.position,aim);
            hand.SetWorld(Quaternion.Slerp(hand.Bone.rotation,turn*hand.Bone.rotation,blend));
        }
    }
    // Cross sections of the offset double-cut body and the six-in-line headstock, in the fretboard plane.
    static readonly float[,] BodyCentre={{-.35f,-.033f,.043f},{-.33f,-.112f,.135f},{-.28f,-.158f,.178f},{-.21f,-.178f,.193f},{-.15f,-.173f,.18f},{-.075f,-.139f,.138f},{-.005f,-.124f,.151f},{.044f,-.105f,.126f},{.085f,-.073f,.09f},{.103f,-.032f,.061f}};
    static readonly float[,] HornTop={{-.01f,.065f,.151f},{.044f,.077f,.174f},{.094f,.087f,.188f},{.151f,.117f,.189f},{.192f,.153f,.176f},{.198f,.166f,.17f}};
    static readonly float[,] HornBottom={{.0f,-.124f,-.066f},{.056f,-.137f,-.064f},{.111f,-.137f,-.093f},{.153f,-.124f,-.111f},{.157f,-.119f,-.117f}};
    static readonly float[,] Headstock={{.564f,-.021f,.021f},{.595f,-.031f,.046f},{.632f,-.035f,.059f},{.70f,-.016f,.055f},{.745f,.015f,.047f},{.754f,.028f,.04f}};
    static Color32 Rgb(byte r,byte g,byte b){return new Color32(r,g,b,255);}
    static bool MaterialReady(){
        if(material)return true;
        var shader=Shader.Find("Sprites/Default");if(!shader)shader=Shader.Find("UI/Default");
        if(!shader)return false;
        material=new Material(shader);return true;
    }
    internal static GameObject Model(string id,Transform parent,int layer,string name){
        if(!MaterialReady())return null;
        Mesh mesh;
        if(!models.TryGetValue(id,out mesh) || !mesh){
            var d=new Drawing();
            if(id=="guitar")DrawGuitar(d);
            else if(id=="lightstick")DrawLightstick(d);
            else if(id=="leek"){
                d.Stem(new Vector3(0,-.19f,0),new Vector3(0,.50f,0),.063f,.050f,Color.white,new Color32(159,213,100,255));
                d.Stem(new Vector3(0,.42f,0),new Vector3(-.15f,1.0f,.03f),.052f,.020f,new Color32(150,211,100,255),new Color32(29,145,74,255));
                d.Stem(new Vector3(.018f,.40f,0),new Vector3(.14f,.88f,-.02f),.052f,.018f,new Color32(157,219,102,255),new Color32(50,170,91,255));
            }else return null;
            mesh=d.Build();mesh.name="YYB prop/"+id;models[id]=mesh;
        }
        var prop=new GameObject(name);prop.layer=layer;prop.transform.SetParent(parent,false);
        prop.AddComponent<MeshFilter>().sharedMesh=mesh;prop.AddComponent<MeshRenderer>().sharedMaterial=material;
        return prop;
    }
    static void DrawGuitar(Drawing d){
        var teal=Rgb(33,193,187);var rim=Rgb(17,76,90);var ivory=Rgb(238,252,229);var dark=Rgb(42,51,64);
        foreach(var piece in new[]{BodyCentre,HornTop,HornBottom})d.Profile(piece,-.031f,.035f,teal,rim);
        d.Profile(new float[,]{{-.24f,-.021f,.022f},{-.20f,-.067f,.058f},{-.13f,-.074f,.075f},{-.055f,-.089f,.063f},{.036f,-.102f,.082f},{.093f,-.034f,.053f}},-.036f,-.031f,ivory,ivory);
        d.Profile(new float[,]{{.025f,-.032f,.032f},{.57f,-.021f,.021f}},-.045f,.014f,Rgb(92,63,60),Rgb(211,161,106));
        d.Profile(Headstock,-.044f,.006f,Rgb(225,180,122),Rgb(154,107,76));
        d.Rect(.56f,-.022f,.568f,.022f,-.05f,ivory);
        for(int i=1;i<=19;i++){
            float x=.568f-.765f*(1-Mathf.Pow(.9438743f,i)),w=Mathf.Lerp(.021f,.033f,(.57f-x)/.55f);
            d.Rect(x-.0015f,-w,x+.0015f,w,-.047f,Rgb(211,203,193));
            if(i==3 || i==5 || i==7 || i==9 || i==12 || i==15 || i==17)d.Disc(x+.011f,0,.0055f,-.048f,ivory);
        }
        foreach(float x in new[]{-.108f,-.015f})d.Rect(x-.013f,-.049f,x+.013f,.049f,-.049f,dark);
        d.Rect(-.191f,-.045f,-.169f,.045f,-.05f,Rgb(117,144,156));
        for(int i=0;i<6;i++){
            float y=(i-2.5f)*.0074f;
            d.Rect(-.187f,y-.0010f,.573f,y+.0010f,-.053f,Rgb(221,224,215));
            float x=.603f+i*.025f;
            d.Rect(x-.004f,.034f,x+.004f,.07f,-.032f,Rgb(164,185,191));
            d.Disc(x,.071f,.007f,-.034f,ivory);
            d.Disc(x,.032f,.0049f,-.048f,dark);
        }
        d.Disc(-.132f,-.086f,.013f,-.047f,Rgb(245,201,116));d.Disc(-.087f,-.103f,.012f,-.047f,Rgb(245,201,116));
    }
    static void DrawLightstick(Drawing d){
        var grip=Rgb(45,59,77);var band=Rgb(43,191,169);var core=Rgb(205,255,196);var lime=Rgb(82,255,143);
        d.Halo(.22f,1.13f,.064f,.141f,new Color32(102,255,157,92));
        d.Stem(new Vector3(0,-.28f,0),new Vector3(0,-.23f,0),.043f,.054f,band,grip);
        d.Stem(new Vector3(0,-.23f,0),new Vector3(0,.16f,0),.054f,.052f,grip,grip);
        d.Stem(new Vector3(0,.14f,0),new Vector3(0,.23f,0),.058f,.090f,band,core);
        d.Stem(new Vector3(0,.23f,0),new Vector3(0,1.10f,0),.085f,.077f,lime,lime);
        d.Stem(new Vector3(0,1.10f,0),new Vector3(0,1.14f,0),.077f,.047f,lime,core);
        d.Rect(-.036f,.24f,-.012f,1.097f,-.082f,core);d.Disc(0,.07f,.021f,-.054f,band);
    }
    sealed class Drawing
    {
        readonly List<Vector3> v=new List<Vector3>();readonly List<Color32> c=new List<Color32>();readonly List<int> idx=new List<int>();
        public void Rect(float left,float low,float right,float high,float z,Color color){
            Quad(new Vector3(left,low,z),new Vector3(left,high,z),new Vector3(right,high,z),new Vector3(right,low,z),color);
        }
        void Quad(Vector3 a,Vector3 b,Vector3 e,Vector3 f,Color color){Tri(a,b,e,color);Tri(a,e,f,color);}
        public void Disc(float x,float y,float radius,float z,Color color){
            var center=new Vector3(x,y,z);
            for(int i=0;i<12;i++){
                float a=i*.5235988f,b=(i+1)*.5235988f;
                Tri(center,center+new Vector3(Mathf.Cos(b),Mathf.Sin(b),0)*radius,center+new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*radius,color);
            }
        }
        public void Profile(float[,] shape,float front,float back,Color face,Color side){
            var offset=new Vector3(0,0,back-front);
            for(int i=1;i<shape.GetLength(0);i++){
                var a=new Vector3(shape[i-1,0],shape[i-1,1],front);var b=new Vector3(a.x,shape[i-1,2],front);
                var e=new Vector3(shape[i,0],shape[i,2],front);var f=new Vector3(e.x,shape[i,1],front);
                Quad(a+offset,f+offset,e+offset,b+offset,side);Quad(a,f,f+offset,a+offset,side);Quad(b,b+offset,e+offset,e,side);
                if(i==1)Quad(a,a+offset,b+offset,b,side);
                if(i==shape.GetLength(0)-1)Quad(e,e+offset,f+offset,f,side);
                Quad(a,b,e,f,face);
            }
        }
        public void Halo(float bottom,float top,float inside,float outside,Color32 tint){
            var fade=tint;fade.a=0;
            int start=v.Count;
            // A capsule-shaped fade hugs the tube and rounds off at both ends.
            for(int i=0;i<18;i++){
                bool cap=i<9;float a=((i%9)*22.5f+(cap?0:180))/GazeRange.DegreesPerRadian,y=cap?top:bottom;
                float x=Mathf.Cos(a),dy=Mathf.Sin(a);
                v.Add(new Vector3(x*inside,y+dy*.021f,.022f));v.Add(new Vector3(x*outside,y+dy*.071f,.022f));
                c.Add(tint);c.Add(fade);
            }
            for(int i=0;i<18;i++){
                int n=start+2*i,next=start+2*((i+1)%18);
                idx.AddRange(new[]{n,next,n+1,n+1,next,next+1});
            }
        }
        public void Tri(Vector3 a,Vector3 b,Vector3 d,Color color)
        {
            int n=v.Count;v.Add(a);v.Add(b);v.Add(d);c.Add(color);c.Add(color);c.Add(color);idx.Add(n);idx.Add(n+1);idx.Add(n+2);
        }
        public void Stem(Vector3 a,Vector3 b,float r,float s,Color bottom,Color top)
        {
            for(int i=0;i<12;i++){
                float p=i*.5235988f,q=(i+1)*.5235988f;
                var u=new Vector3(Mathf.Cos(p),0,Mathf.Sin(p));var v=new Vector3(Mathf.Cos(q),0,Mathf.Sin(q));
                float shade=.84f+.16f*Mathf.Cos(p+.85f);
                Color baseColor=new Color(bottom.r*shade,bottom.g*shade,bottom.b*shade,bottom.a);
                Color tipColor=new Color(top.r*shade,top.g*shade,top.b*shade,top.a);
                int first=this.v.Count;
                this.v.Add(a+u*r);this.v.Add(b+u*s);this.v.Add(b+v*s);this.v.Add(a+v*r);
                c.Add(baseColor);c.Add(tipColor);c.Add(tipColor);c.Add(baseColor);
                idx.AddRange(new[]{first,first+1,first+3,first+1,first+2,first+3});
                Tri(b,b+v*s,b+u*s,top);Tri(a,a+u*r,a+v*r,bottom);
            }
        }
        public Mesh Build()
        {
            var mesh=new Mesh();mesh.SetVertices(v);mesh.SetColors(c);mesh.SetTriangles(idx,0);mesh.RecalculateBounds();
            return mesh;
        }
    }
}
