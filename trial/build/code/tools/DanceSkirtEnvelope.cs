using System;
using UnityEngine;

// Sections through the final skinned leg surfaces, taken around the pelvis. Opposite
// rays share a section. Each height band records the outermost skin on that ray.
sealed class DanceSkirtEnvelope
{
    const int Directions=64,Half=Directions/2,Rows=32;
    const float Turn=6.2831853f;
    readonly float[] cosine=new float[Half],sine=new float[Half];
    readonly float[] raw=new float[Rows*Directions],outside=new float[Rows*Directions],rowMax=new float[Rows];
    readonly float[] signed,radius,height;
    readonly int[] triangles,nearHem;
    public readonly Vector3[] Points;
    float bottom,rowsPerUnit;
    public DanceSkirtEnvelope(int count,int[] triangles){
        this.triangles=triangles;nearHem=new int[triangles.Length];Points=new Vector3[count];
        signed=new float[count];radius=new float[count];height=new float[count];
        for(int i=0;i<Half;i++){float angle=i*Turn/Directions;cosine[i]=Mathf.Cos(angle);sine[i]=Mathf.Sin(angle);}
    }
    void Segment(int col,int odd,int b,int c){
        float da=signed[odd],t=da/(da-signed[b]),u=da/(da-signed[c]);
        float y0=height[odd]+t*(height[b]-height[odd]),y1=height[odd]+u*(height[c]-height[odd]);
        float r0=radius[odd]+t*(radius[b]-radius[odd]),r1=radius[odd]+u*(radius[c]-radius[odd]);
        if(y1<y0){float tmp=y0;y0=y1;y1=tmp;tmp=r0;r0=r1;r1=tmp;}
        int lo=Mathf.Max(0,Mathf.FloorToInt(y0)),hi=Mathf.Min(Rows-1,Mathf.FloorToInt(y1));
        float delta=y1-y0,slope=delta>.00001f?(r1-r0)/delta:0;
        for(int y=lo;y<=hi;y++){
            float a=r0+slope*(Mathf.Max(y,y0)-y0),beyond=delta>.00001f?r0+slope*(Mathf.Min(y+1,y1)-y0):r1;
            int k=y*Directions+col;
            raw[k]=Mathf.Max(raw[k],Mathf.Max(a,beyond));raw[k+Half]=Mathf.Max(raw[k+Half],-Mathf.Min(a,beyond));
        }
    }
    public void Build(float low,float high){
        bottom=low-.025f;rowsPerUnit=(Rows-1)/Mathf.Max(.08f,high+.025f-bottom);
        Array.Clear(raw,0,raw.Length);
        for(int i=0;i<Points.Length;i++)height[i]=(Points[i].y-bottom)*rowsPerUnit;
        // A straight shin and foot usually sit entirely below the skirt.
        int used=0;
        for(int i=0;i<triangles.Length;i+=3){
            int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
            if(height[a]<0 && height[b]<0 && height[c]<0 || height[a]>=Rows && height[b]>=Rows && height[c]>=Rows)continue;
            nearHem[used++]=a;nearHem[used++]=b;nearHem[used++]=c;
        }
        for(int col=0;col<Half;col++){
            float x=cosine[col],z=sine[col];
            for(int i=0;i<Points.Length;i++){
                var p=Points[i];signed[i]=p.z*x-p.x*z;radius[i]=p.x*x+p.z*z;
            }
            for(int i=0;i<used;i+=3){
                int a=nearHem[i],b=nearHem[i+1],c=nearHem[i+2];
                bool sa=signed[a]>=0,sb=signed[b]>=0,sc=signed[c]>=0;
                if(sa==sb){if(sa!=sc)Segment(col,c,a,b);}
                else if(sa==sc)Segment(col,b,a,c);
                else Segment(col,a,b,c);
            }
        }
        // Give the continuous cloth a conservative, interpolated surface between rays.
        for(int y=0;y<Rows;y++){
            float max=0;
            for(int col=0;col<Directions;col++){
                int l=(col+Directions-1)%Directions,r=(col+1)%Directions;
                float v=0;
                for(int j=Mathf.Max(0,y-1);j<=Mathf.Min(Rows-1,y+1);j++){
                    int k=j*Directions;v=Mathf.Max(v,Mathf.Max(raw[k+l],Mathf.Max(raw[k+col],raw[k+r])));
                }
                outside[y*Directions+col]=v;max=Mathf.Max(max,v);
            }
            rowMax[y]=max;
        }
    }
    public float Gap(Vector3 p){
        float gy=Mathf.Clamp((p.y-bottom)*rowsPerUnit,0,Rows-1.001f);
        int row=(int)gy;
        const float clearance=.014f; // in units of thigh length
        float limit=Mathf.Max(rowMax[row],rowMax[row+1])+clearance;
        float distance2=p.x*p.x+p.z*p.z;
        if(distance2>=limit*limit)return 0;
        float angle=Mathf.Atan2(p.z,p.x)*(Directions/Turn);
        if(angle<0)angle+=Directions;
        int baseCol=Mathf.FloorToInt(angle),col=baseCol%Directions,other=(col+1)%Directions;
        float f=angle-baseCol;int k=row*Directions;
        float lower=Mathf.Lerp(outside[k+col],outside[k+other],f);
        float upper=Mathf.Lerp(outside[k+Directions+col],outside[k+Directions+other],f);
        float surface=Mathf.Lerp(lower,upper,gy-row);
        return surface>0?Mathf.Max(0,surface+clearance-Mathf.Sqrt(distance2)):0;
    }
}
