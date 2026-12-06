using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Length constraints are evaluated on the sewn surface, with coincident UV vertices
// sharing a particle. Each collision volume encloses only a short section of one leg.
sealed class DragSkirtFabric
{
    struct Edge {internal int A,B;internal float Length;}
    sealed class Section {
        internal int[] Ids;
        internal readonly float[] Low=new float[Axes.Length],High=new float[Axes.Length];
        internal Vector3 Min,Max;
        internal bool Present;
    }
    static readonly Vector3[] Axes={
        Vector3.right,Vector3.up,Vector3.forward,new Vector3(1,1,0).normalized,new Vector3(1,-1,0).normalized,
        new Vector3(1,0,1).normalized,new Vector3(1,0,-1).normalized,new Vector3(0,1,1).normalized,new Vector3(0,1,-1).normalized,
        new Vector3(1,1,1).normalized,new Vector3(1,1,-1).normalized,new Vector3(1,-1,1).normalized,new Vector3(-1,1,1).normalized
    };
    const int Bands=6;
    readonly Section[] sections=new Section[2*Bands];
    readonly int[] index,representative,faces;
    readonly Edge[] edges;
    readonly float[] mass;
    readonly Vector3[] rest,posed,outside;
    readonly float[] restArea,drape;
    internal DragSkirtFabric(Vector3[] basis,int[] ids,int[] cloth,float[] free,List<int> legs,bool[] left,BoneWeight[] skin){
        var welded=new Dictionary<Vector3,int>();var reps=new List<int>();
        index=new int[ids.Length];
        for(int i=0;i<ids.Length;i++){
            var p=basis[ids[i]];
            var key=new Vector3(Mathf.Round(p.x*40000),Mathf.Round(p.y*40000),Mathf.Round(p.z*40000));
            int j;if(!welded.TryGetValue(key,out j)){j=reps.Count;welded[key]=j;reps.Add(i);}index[i]=j;
        }
        representative=reps.ToArray();mass=reps.Select(i=>free[i]).ToArray();
        rest=new Vector3[reps.Count];posed=new Vector3[reps.Count];faces=cloth.Select(i=>index[i]).ToArray();
        outside=new Vector3[reps.Count];drape=new float[reps.Count];restArea=new float[faces.Length/3];
        var links=new List<Edge>();var keys=new HashSet<long>();
        for(int i=0;i<faces.Length;i+=3)for(int k=0;k<3;k++){
            int a=faces[i+k],b=faces[i+(k+1)%3];
            if(a>b){int tmp=a;a=b;b=tmp;}
            if(a!=b && mass[a]+mass[b]>.0001f && keys.Add(((long)a<<32)+b))links.Add(new Edge{A=a,B=b});
        }
        edges=links.ToArray();
        var groups=new HashSet<int>[2*Bands];for(int i=0;i<groups.Length;i++)groups[i]=new HashSet<int>();
        float lo=basis[legs[0]].y,hi=lo;
        foreach(int id in legs){lo=Mathf.Min(lo,basis[id].y);hi=Mathf.Max(hi,basis[id].y);}
        for(int i=0;i<legs.Count;i+=3){
            int a=legs[i],b=legs[i+1],c=legs[i+2];float y=(basis[a].y+basis[b].y+basis[c].y)/3;
            int band=Mathf.Clamp(Mathf.FloorToInt((y-lo)/(hi-lo)*Bands),0,Bands-1);
            int side=left[skin[a].boneIndex0] || left[skin[b].boneIndex0] || left[skin[c].boneIndex0]?0:Bands;
            groups[side+band].Add(a);groups[side+band].Add(b);groups[side+band].Add(c);
        }
        for(int i=0;i<groups.Length;i++)sections[i]=new Section{Ids=groups[i].ToArray()};
    }
    internal void Colliders(Vector3[] legPoints){
        for(int s=0;s<sections.Length;s++){
            var h=sections[s];h.Present=h.Ids.Length>0;if(!h.Present)continue;
            for(int k=0;k<Axes.Length;k++){h.Low[k]=1e10f;h.High[k]=-1e10f;}
            foreach(int id in h.Ids){
                var p=legPoints[id];
                for(int k=0;k<Axes.Length;k++){float d=Vector3.Dot(p,Axes[k]);h.Low[k]=Mathf.Min(h.Low[k],d);h.High[k]=Mathf.Max(h.High[k],d);}
            }
            const float skin=.012f;
            for(int k=0;k<Axes.Length;k++){h.Low[k]-=skin;h.High[k]+=skin;}
            h.Min=new Vector3(h.Low[0],h.Low[1],h.Low[2]);h.Max=new Vector3(h.High[0],h.High[1],h.High[2]);
        }
    }
    Vector3 Push(Vector3 p,Vector3 normal){
        float travel=0;
        foreach(var h in sections){
            var at=p+normal*travel;
            if(!h.Present || at.x<=h.Min.x || at.x>=h.Max.x || at.y<=h.Min.y || at.y>=h.Max.y || at.z<=h.Min.z || at.z>=h.Max.z)continue;
            float exit=1e10f;bool inside=true;
            for(int k=0;k<Axes.Length;k++){
                float d=Vector3.Dot(at,Axes[k]),lo=d-h.Low[k],hi=h.High[k]-d;
                if(lo<=0 || hi<=0){inside=false;break;}
                float along=Vector3.Dot(normal,Axes[k]);
                if(along>.001f)exit=Mathf.Min(exit,hi/along);
                else if(along<-.001f)exit=Mathf.Min(exit,-lo/along);
            }
            if(inside)travel+=exit+.002f;
        }
        return normal*Mathf.Min(travel,.045f);
    }
    void FitAreas(){
        for(int j=0;j<faces.Length;j+=3){
            int a=faces[j],b=faces[j+1],c=faces[j+2];
            var ab=posed[b]-posed[a];var ac=posed[c]-posed[a];
            var n=Vector3.Cross(ab,ac);float area=n.magnitude,wanted=restArea[j/3];
            if(area<1e-9f || wanted<1e-10f)continue;
            float diff=area-Mathf.Clamp(area,.98f*wanted,1.02f*wanted);if(diff==0)continue;
            n/=area;
            var gb=Vector3.Cross(ac,n);var gc=Vector3.Cross(n,ab);var ga=-gb-gc;
            float d=mass[a]*ga.sqrMagnitude+mass[b]*gb.sqrMagnitude+mass[c]*gc.sqrMagnitude;
            if(d<1e-9f)continue;
            float k=.85f*diff/d;
            posed[a]-=ga*(k*mass[a]);posed[b]-=gb*(k*mass[b]);posed[c]-=gc*(k*mass[c]);
        }
    }
    void FitEdges(int iteration){
        for(int j=0;j<edges.Length;j++){
            var e=edges[(iteration&1)==0?j:edges.Length-1-j];int a=e.A,b=e.B;
            var delta=posed[b]-posed[a];float length=delta.magnitude;
            if(length<1e-7f)continue;
            float error=length-Mathf.Clamp(length,e.Length*.986f,e.Length*1.014f);
            var correction=delta*(error/(length*(mass[a]+mass[b])));
            posed[a]+=correction*mass[a];posed[b]-=correction*mass[b];
        }
    }
    void FaceContact(int a,int b,int c,float wa,float wb,float wc){
        var correction=Push(posed[a]*wa+posed[b]*wb+posed[c]*wc,(outside[a]*wa+outside[b]*wb+outside[c]*wc).normalized);
        if(correction.sqrMagnitude<1e-10f)return;
        float w=wa*wa*mass[a]+wb*wb*mass[b]+wc*wc*mass[c];if(w<.0001f)return;
        correction/=w;posed[a]+=correction*(mass[a]*wa);posed[b]+=correction*(mass[b]*wb);posed[c]+=correction*(mass[c]*wc);
    }
    internal void Fit(Vector3[] native,Vector3[] guide,Vector3 up){
        for(int j=0;j<representative.Length;j++){int i=representative[j];rest[j]=native[i];posed[j]=guide[i];}
        for(int j=0;j<posed.Length;j++){
            var radial=rest[j]-up*Vector3.Dot(rest[j],up);
            float lift=Mathf.Max(0,Vector3.Dot(posed[j]-rest[j],up));
            outside[j]=(radial.normalized*Mathf.Max(.10f,.82f-lift*2)+up*(.42f+lift*2)).normalized;
            float support=(posed[j]-rest[j]).magnitude;
            drape[j]=Push(rest[j],outside[j]).sqrMagnitude>1e-9f?0:.13f*mass[j]*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01(support/.035f)));
        }
        for(int j=0;j<faces.Length;j+=3)restArea[j/3]=Vector3.Cross(rest[faces[j+1]]-rest[faces[j]],rest[faces[j+2]]-rest[faces[j]]).magnitude;
        for(int i=0;i<edges.Length;i++){var e=edges[i];e.Length=Vector3.Distance(rest[e.A],rest[e.B]);edges[i]=e;}
        for(int it=0;it<24;it++){
            FitEdges(it);
            if(it%3==1)FitAreas();
            if(it%3!=2)continue;
            // Unloaded folds retain their animated drape while the touched side borrows slack.
            for(int j=0;j<posed.Length;j++)if(mass[j]>.0001f){
                var p=Vector3.Lerp(posed[j],rest[j],drape[j]);
                posed[j]=p+Push(p,outside[j])*mass[j];
            }
            if(it!=11 && it!=23)continue;
            for(int j=0;j<faces.Length;j+=3){
                int a=faces[j],b=faces[j+1],c=faces[j+2];if(mass[a]+mass[b]+mass[c]<.0001f)continue;
                FaceContact(a,b,c,.5f,.5f,0);FaceContact(a,b,c,0,.5f,.5f);FaceContact(a,b,c,.5f,0,.5f);
                FaceContact(a,b,c,1f/3,1f/3,1f/3);
            }
        }
        FitEdges(0);FitAreas();
        for(int j=0;j<index.Length;j++)guide[j]=native[j]+posed[index[j]]-rest[index[j]];
    }
}
