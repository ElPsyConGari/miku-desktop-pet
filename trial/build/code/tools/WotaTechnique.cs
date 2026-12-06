using UnityEngine;

static class WotaTechnique
{
    public static readonly string[] Names={"OAD","十字 Rosario","雷蛇 Thunder Snake","浪漫 Romance"};
    public static int Beats(int move){return move==2?16:8;}

    internal struct Motion
    {
        // Wrist targets are measured in shoulder widths. The third value is the blade angle.
        public Vector3 Left,Right,Chest;
        // Lateral weight shift, fraction of leg length to lower, and hip turn in degrees.
        public Vector3 Hips;
        // Step out, lift off the floor and step toward the audience, in shoulder widths.
        public Vector3 LeftFoot,RightFoot;
        static Vector3 Wrist(Vector3 a,Vector3 b,float t){
            float delta=b.z-a.z;delta-=360*Mathf.Floor((delta+180)/360);
            var result=Vector3.Lerp(a,b,t);result.z=a.z+delta*t;return result;
        }
        public static Motion Mix(Motion a,Motion b,float t){
            return new Motion{Left=Wrist(a.Left,b.Left,t),Right=Wrist(a.Right,b.Right,t),Chest=Vector3.Lerp(a.Chest,b.Chest,t),
                Hips=Vector3.Lerp(a.Hips,b.Hips,t),LeftFoot=Vector3.Lerp(a.LeftFoot,b.LeftFoot,t),RightFoot=Vector3.Lerp(a.RightFoot,b.RightFoot,t)};
        }
    }
    const float Pi=3.14159265f;
    static float Ease(float t){return Mathf.SmoothStep(0,1,Mathf.Clamp01(t));}
    static Vector3 Pose(float x,float y,float angle){return new Vector3(x,y,angle);}
    static Vector3 Step(float t,float open,float close,float width,float depth,float travel=.82f){
        float a=Mathf.Clamp01((t-open)/travel),b=Mathf.Clamp01((t-close)/travel);
        float outwards=Ease(a)*(1-Ease(b));
        float lift=Mathf.Sin(Pi*a)+Mathf.Sin(Pi*b);
        return new Vector3(width*outwards,Mathf.Max(0,lift)*.31f,depth*outwards);
    }
    static readonly int[] medley={0,1,2,2,3,1,2,2};
    public static int MusicPhrase(float beat,out float local){
        float cycle=Mathf.Repeat(Mathf.Max(0,beat),64);
        int bar=Mathf.Min(7,Mathf.FloorToInt(cycle/8));
        int start=(bar==3 || bar==7)?bar-1:bar;
        local=cycle-8*start;return medley[bar];
    }

    // Keys are written in each arm's own outward direction. A returning hand can take
    // a lower, shorter path while the striking hand continues beyond the beat.
    struct Key
    {
        public float Beat;
        public Vector3 Left,Right,Weight;
        public Key(float beat,float lx,float ly,float la,float rx,float ry,float ra,float side,float sink){
            Beat=beat;Left=Pose(lx,ly,la);Right=Pose(rx,ry,ra);Weight=new Vector3(side,sink,0);
        }
        public void Mirror(){
            var old=Left;Left=Right;Right=old;Weight.x=-Weight.x;
        }
    }

    // From the open guard, collect low on one hip, then cast both sticks diagonally.
    static readonly Key[] oad={
        new Key(0      ,   .92f,  -.58f,   47,   .82f,  -.36f,   34,  .03f,  .26f),
        new Key(.68f   ,  1.32f, -1.01f,   87,   .30f,  -.78f,  -60,  .69f,  .65f),
        new Key(1.17f  ,  1.16f, -1.24f,  116,   .13f,  -.95f,  -84,  .88f,  .91f),
        new Key(1.85f  ,   .24f,  -.63f,  -38,   .99f,   .10f,   45, -.23f,  .52f),
        new Key(2.38f  ,  -.18f,  -.69f,  -82,  1.48f,  1.09f,   36, -.86f,  .17f),
        new Key(2.72f  ,  -.09f,  -.73f,  -87,  1.51f,  1.01f,   48, -.89f,  .12f),
        new Key(3.37f  ,   .44f,  -.78f,  -20,  1.26f,  -.02f,   64, -.43f,  .28f),
        new Key(4      ,   .82f,  -.36f,   34,   .92f,  -.58f,   47, -.03f,  .26f)
    };
    // One forearm draws across the chest while the other prepares the vertical cut.
    // They recoil at different heights and exchange roles on the next measure.
    static readonly Key[] rosario={
        new Key(0      ,   .93f,  -.43f,   48,   .90f,  -.75f,   69,  .11f,  .34f),
        new Key(.53f   ,  1.48f,  -.27f,   74,   .87f,  -.73f,   71,  .72f,  .65f),
        new Key(1.13f  ,   .72f,  -.38f,   35,  1.04f,   .43f,   38, -.05f,  .42f),
        new Key(1.53f  ,  -.43f,  -.55f,  -86,  1.20f,  1.26f,   26, -.74f,  .22f),
        new Key(1.89f  ,  -.34f,  -.60f,  -98,  1.30f,  1.34f,   32, -.81f,  .12f),
        new Key(2.38f  ,   .13f,  -.66f,  -64,   .99f,   .34f,   68, -.19f,  .52f),
        new Key(2.84f  ,   .96f,  -.24f,   39,   .74f, -1.12f,  121,  .52f,  .89f),
        new Key(3.19f  ,  1.12f,  -.34f,   53,   .89f, -1.37f,  142,  .62f,  .94f),
        new Key(3.65f  ,  1.06f,  -.61f,   68,  1.10f,  -.88f,   92,  .14f,  .58f),
        new Key(4      ,   .90f,  -.75f,   69,   .93f,  -.43f,   48, -.11f,  .34f)
    };
    // Two coiling sweeps gather momentum; the middle figure-eight narrows before
    // the overhead lift. The downward diagonal has a follow-through and a recovery.
    static readonly Key[] thunder={
        new Key(0      ,   .95f,  -.68f,   61,   .83f,  -.42f,   43,  .12f,  .42f),
        new Key(.72f   ,  1.30f, -1.18f,  108,   .49f,  -.84f,   45,  .82f,  .93f),
        new Key(1.52f  ,  1.57f,   .17f,   58,   .87f, -1.17f,  101,  .66f,  .56f),
        new Key(2.28f  ,  1.31f,  1.32f,   33,   .98f, -1.27f,  123, -.12f,  .19f),
        new Key(3.06f  ,  -.23f,  -.36f,  -68,  1.44f,   .53f,   44, -.86f,  .45f),
        new Key(3.84f  ,   .13f, -1.02f,  -96,  1.44f,  -.92f,  108, -.77f,  .92f),
        new Key(4.59f  ,   .85f,  -.83f,   35,   .75f, -1.20f,  116,  .20f,  .76f),
        new Key(5.40f  ,  1.52f,  1.12f,   35,   .82f,  -.90f,  103,  .78f,  .35f),
        new Key(6.17f  ,  1.28f,   .62f,   51,  1.06f,  -.69f,   68, -.07f,  .20f),
        new Key(7.00f  ,  -.16f,  -.49f,  -74,  1.39f,  1.09f,   37, -.74f,  .47f),
        new Key(7.78f  ,   .29f, -1.08f, -101,  1.42f,  -.60f,   85, -.60f,  .86f),
        new Key(8.57f  ,  1.41f,   .13f,   69,   .73f, -1.27f,  125,  .58f,  .64f),
        new Key(9.38f  ,  1.36f,  1.23f,   33,   .90f, -1.05f,  100,  .36f,  .36f),
        new Key(10.19f ,  -.18f,  -.47f,  -74,  1.49f,   .78f,   49, -.62f,  .62f),
        new Key(10.94f ,   .49f, -1.15f,  -59,  1.21f,  -.62f,   95, -.39f,  .88f),
        new Key(11.69f ,  1.39f,  -.23f,   71,   .84f, -1.11f,  115,  .63f,  .59f),
        new Key(12.49f ,  1.30f,  1.15f,   34,   .98f,  -.61f,   65,  .36f,  .22f),
        new Key(13.05f ,  1.21f,  1.49f,   29,  1.10f,  1.21f,   26,  .54f,  .08f),
        new Key(13.40f ,  1.27f,  1.47f,   36,  1.23f,  1.43f,   36,  .31f,  .20f),
        new Key(14.05f ,  -.22f,  -.67f,  -75,  1.16f,  -.48f,   79, -.77f,  .87f),
        new Key(14.46f ,   .04f, -1.49f, -120,  1.34f, -1.25f,  134, -.94f,     1),
        new Key(14.83f ,   .42f, -1.45f, -106,  1.45f, -1.07f,  137, -.87f,  .95f),
        new Key(15.45f ,  1.12f,  -.98f,   45,  1.24f,  -.25f,   67, -.21f,  .57f),
        new Key(16     ,   .95f,  -.68f,   61,   .83f,  -.42f,   43,  .12f,  .42f)
    };
    // Alternating diagonal cheers. The short double is played nearer the shoulders
    // so the forearms can actually complete it in the space of half a beat.
    static readonly Key[] romance={
        new Key(0      ,   .82f,  -.54f,   50,   .98f,  -.91f,   83, -.21f,  .51f),
        new Key(.61f   ,  1.39f,  1.13f,   36,   .69f, -1.21f,  110,  .70f,  .18f),
        new Key(.88f   ,  1.48f,  1.19f,   44,   .83f, -1.25f,  120,  .81f,  .19f),
        new Key(1.40f  ,   .77f,  -.64f,   49,  1.11f,   .36f,   49, -.18f,  .63f),
        new Key(1.75f  ,   .77f, -1.06f,  108,  1.37f,  1.07f,   40, -.78f,  .27f),
        new Key(2.09f  ,   .76f,  -.69f,   78,  1.25f,   .69f,   49, -.46f,  .55f),
        new Key(2.44f  ,  1.22f,   .61f,   39,   .86f,  -.52f,   73,  .43f,  .25f),
        new Key(2.78f  ,   .87f,  -.51f,   76,  1.15f,   .64f,   41, -.30f,  .48f),
        new Key(3.30f  ,  1.47f,  1.17f,   42,   .79f, -1.01f,  106,  .82f,  .17f),
        new Key(3.62f  ,  1.39f,   .51f,   58,   .64f,  -.94f,   91,  .63f,  .29f),
        new Key(4      ,   .98f,  -.91f,   83,   .82f,  -.54f,   50,  .21f,  .51f)
    };

    static Key Frame(Key[] phrase,int index,bool mirrored,bool alternate){
        int end=phrase.Length-1;
        float offset=0;
        if(index<0){index=end-1;offset=-phrase[end].Beat;mirrored^=alternate;}
        else if(index>end){index=1;offset=phrase[end].Beat;mirrored^=alternate;}
        var k=phrase[index];k.Beat+=offset;if(mirrored)k.Mirror();return k;
    }
    // Time-weighted cubic Hermite. The incoming and outgoing segments share one
    // tangent at every key, including the change of lead hand between measures.
    static Vector3 Curve(Vector3 before,Vector3 start,Vector3 end,Vector3 after,float lead,float tail,float u){
        float u2=u*u,v=1-u;
        return start*(v*v*(1+2*u))+end*(u2*(3-2*u))
            +(end-before)*(lead*u*v*v)+(after-start)*(tail*u2*(u-1));
    }
    static Key SamplePhrase(Key[] phrase,float beat,bool alternate){
        int last=phrase.Length-1;float duration=phrase[last].Beat;
        int measure=Mathf.FloorToInt(beat/duration);float local=beat-duration*measure;
        bool mirror=alternate && (measure&1)!=0;
        int i=0;while(i<last-1 && phrase[i+1].Beat<=local)i++;
        var a=Frame(phrase,i-1,mirror,alternate);var b=Frame(phrase,i,mirror,alternate);
        var c=Frame(phrase,i+1,mirror,alternate);var d=Frame(phrase,i+2,mirror,alternate);
        float span=c.Beat-b.Beat,lead=span/(c.Beat-a.Beat),tail=span/(d.Beat-b.Beat),u=(local-b.Beat)/span;
        return new Key{Left=Curve(a.Left,b.Left,c.Left,d.Left,lead,tail,u),Right=Curve(a.Right,b.Right,c.Right,d.Right,lead,tail,u),
            Weight=Curve(a.Weight,b.Weight,c.Weight,d.Weight,lead,tail,u)};
    }
    public static Motion Sample(int move,float t){
        var phrase=move==0?oad:move==1?rosario:move==2?thunder:romance;
        bool alternate=move!=2;
        var wrists=SamplePhrase(phrase,t,alternate);
        var shafts=SamplePhrase(phrase,t-.085f,alternate);
        var chest=SamplePhrase(phrase,t+.10f,alternate).Weight;
        var hips=SamplePhrase(phrase,t+.21f,alternate).Weight;
        wrists.Left.z=shafts.Left.z;wrists.Right.z=shafts.Right.z;
        var m=new Motion{Left=wrists.Left,Right=wrists.Right,
            Chest=Pose(17*chest.y-4,15*chest.x,-10*chest.x),
            Hips=Pose(.60f*hips.x,.03f+.185f*Mathf.Clamp01(hips.y),15*hips.x)};
        m.LeftFoot=Step(t,0,move==2?14.80f:6.04f,.78f,move==3?-.12f:.23f);
        m.RightFoot=Step(t,1.02f,move==2?15.30f:7.08f,.71f,move==3?.21f:-.17f,.71f);
        return m;
    }
}
