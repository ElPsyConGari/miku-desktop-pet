using UnityEngine;

// Solve the two grips together. A crossing in the camera plane needs depth for both flared sleeves.
sealed class WotaArmPose
{
    internal struct Reach {
        public Vector3 Shoulder,Elbow,Wrist,Palm,Bend;
        public float Cost,Turn;
    }
    internal sealed class Arm {
        readonly bool left;
        readonly Transform upper,lower,hand,middle,leftEye,rightEye;
        readonly Reach[] options=new Reach[64];
        readonly Reach[] steps=new Reach[64];
        readonly bool[] stepClear=new bool[64];
        Vector3 wristPath,pathVelocity;
        int pathFrame=-1;
        internal int Count;
        internal Reach Previous,Chosen;
        internal bool HavePrevious;
        public Arm(bool left,Transform upper,Transform lower,Transform hand,Transform middle){
            this.left=left;this.upper=upper;this.lower=lower;this.hand=hand;this.middle=middle;
            var actor=upper?upper.GetComponentInParent<Animator>():null;
            if(actor && actor.isHuman){
                leftEye=actor.GetBoneTransform(HumanBodyBones.LeftEye);
                rightEye=actor.GetBoneTransform(HumanBodyBones.RightEye);
            }
        }
        public void Forget(){HavePrevious=false;pathFrame=-1;}
        public Reach At(int i){return options[i];}
        public Reach Step(int i){return steps[i];}
        public bool CanStep(int i){return stepClear[i];}
        public Vector3 Shoulder {get{return upper.position;}}
        public void Prepare(AvatarBodyHull hull,Vector3 mid,Vector3 side,Vector3 up,Vector3 front,Vector3 outside,Vector3 chestUp,Vector3 chestFront,float width,Vector3 pose,Vector3 blade){
            Count=0;if(!upper || !lower || !hand)return;
            var start=upper.position;float a=Vector3.Distance(start,lower.position),b=Vector3.Distance(lower.position,hand.position);
            float palmLength=middle?Vector3.Distance(hand.position,middle.position)*1.72f:width*.40f;
            float cross=Mathf.SmoothStep(0,1,Mathf.Clamp01((.68f-pose.x)/1.22f));
            float raise=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.55f,1.30f,pose.y));
            // The open sweep lies roughly in the plane of the shoulder. Bring a crossing
            // hand forward of the sternum and stagger the sleeves only while they cross.
            float depth=Mathf.Lerp(.64f,.45f,raise)+cross*(left?.53f:.93f);
            // The two tracks pass under the chin while crossing, and out past the
            // temples on the way overhead. Waist strokes finish beside the hip.
            float overhead=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,1.21f,pose.y));
            float low=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,-.82f,pose.y));
            float core=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.81f,.06f,pose.x));
            var cue=new Vector3(pose.x*1.14f+.20f+overhead*.42f+low*.18f,
                pose.y-.42f*low-.48f*core*(1-overhead),depth);
            float dt=Mathf.Clamp(Time.unscaledDeltaTime,.001f,.09f);
            if(!HavePrevious){wristPath=cue;pathVelocity=Vector3.zero;pathFrame=Time.frameCount;}
            else if(pathFrame!=Time.frameCount){
                // A critically damped path in shoulder-width units preserves momentum
                // through reversals. Its response is independent of render frame rate.
                const float rate=42;
                var error=wristPath-cue;var change=pathVelocity+rate*error;float decay=Mathf.Exp(-rate*dt);
                wristPath=cue+(error+change*dt)*decay;
                pathVelocity=(pathVelocity-rate*change*dt)*decay;pathFrame=Time.frameCount;
            }
            var wanted=mid+width*(side*wristPath.x+up*wristPath.y+front*wristPath.z);
            // Move the elbow on the cue, just ahead of the wrist. At waist height it
            // hangs by the ribs; as the hand rises it opens into the scapular plane.
            var preferred=(outside*(.48f+.39f*raise)-chestUp*(.95f-.45f*raise)
                +chestFront*(.23f+.29f*cross)).normalized;
            var face=leftEye && rightEye?(leftEye.position+rightEye.position)*.5f:mid+up*(width*.74f);
            Vector2 FacePoint(Vector3 p){
                var d=(p-face)/width;
                return new Vector2(Vector3.Dot(d,side)/.56f,Vector3.Dot(d,up)/.40f);
            }
            float OverEyes(Vector3 from,Vector3 to){
                var p=FacePoint(from);var line=FacePoint(to)-p;
                float t=Mathf.Clamp01(-Vector2.Dot(p,line)/Mathf.Max(.00001f,line.sqrMagnitude));
                float inside=Mathf.Clamp01(1-(p+t*line).sqrMagnitude);
                return inside*inside;
            }
            var step=HavePrevious?start-Previous.Shoulder:Vector3.zero;
            var oldWrist=Previous.Wrist+step;var oldElbow=Previous.Elbow+step;
            var oldUpper=(oldElbow-start).normalized;var oldFore=(oldWrist-oldElbow).normalized;
            float normalStep=Mathf.Min(dt,.075f);
            float upperRate=435*normalStep,foreRate=575*normalStep;
            float follow=1-Mathf.Exp(-30*dt);
            Reach MakeReach(Vector3 e,Vector3 w,Vector3 pole,float cost){
                var fore=(w-e).normalized;
                return new Reach{Shoulder=start,Elbow=e,Wrist=w,Palm=w+HandDirection(fore,front,side,blade)*palmLength,
                    Bend=pole,Cost=cost,Turn=HavePrevious?1-Mathf.Min(Vector3.Dot(oldUpper,(e-start).normalized),Vector3.Dot(oldFore,fore)):0};
            }
            void Consider(Vector3 elbow,Vector3 wrist,Vector3 pole){
                var difference=(wrist-wanted)/width;
                float z=Vector3.Dot(difference,front);
                var wristAxis=(wrist-start).normalized;
                var anatomical=preferred-wristAxis*Vector3.Dot(preferred,wristAxis);
                float cost=difference.sqrMagnitude-.66f*z*z+.21f*(1-Vector3.Dot(pole,anatomical.normalized));
                float elbowY=Vector3.Dot(elbow-start,up)/width;
                float highElbow=Mathf.Max(0,elbowY-Mathf.Lerp(-.38f,.53f,raise));
                float highWrist=Mathf.Max(0,Vector3.Dot(wrist-wanted,up)/width);
                cost+=(.45f+low)*highElbow*highElbow+.85f*low*highWrist*highWrist;
                cost+=1.5f*OverEyes(elbow,wrist)+1.15f*OverEyes(wrist,wrist+blade*width*.98f);
                if(HavePrevious)
                    cost+=(.33f*(elbow-oldElbow).sqrMagnitude+.15f*(wrist-oldWrist).sqrMagnitude)/(width*width);
                var destination=MakeReach(elbow,wrist,pole,cost);
                if(hull.HitsSleeve(start,elbow,wrist,destination.Palm,outside))return;
                int index=Count++;options[index]=steps[index]=destination;stepClear[index]=true;
                if(!HavePrevious)return;
                var upperDir=(elbow-start).normalized;var lowerDir=(wrist-elbow).normalized;
                float upperAngle=Mathf.Acos(Mathf.Clamp(Vector3.Dot(oldUpper,upperDir),-1,1))*GazeRange.DegreesPerRadian;
                float foreAngle=Mathf.Acos(Mathf.Clamp(Vector3.Dot(oldFore,lowerDir),-1,1))*GazeRange.DegreesPerRadian;
                if(Mathf.Max(upperAngle,foreAngle)<.55f)return;
                float stride=Mathf.Min(follow,Mathf.Min(upperRate/Mathf.Max(.01f,upperAngle),foreRate/Mathf.Max(.01f,foreAngle)));
                stepClear[index]=false;
                for(int trial=0;trial<7;trial++){
                    // A moving accessory can enter the previous arm position. Find the nearest
                    // clear pose beyond the usual step before falling back to the full swing.
                    float travel=Mathf.Min(1,stride*(trial<4?1f/(1<<trial):(trial-3)*.8f+1));
                    var u=Vector3.Slerp(oldUpper,upperDir,travel).normalized;
                    var f=Vector3.Slerp(oldFore,lowerDir,travel).normalized;
                    float cosine=Vector3.Dot(u,f),limit=Mathf.Clamp(cosine,-.63f,.95f);
                    if(limit!=cosine){
                        var bend=f-u*cosine;
                        if(bend.sqrMagnitude<.00001f)continue;
                        f=u*limit+bend.normalized*Mathf.Sqrt(1-limit*limit);
                    }
                    var e=start+a*u;var w=e+b*f;var axis=(w-start).normalized;
                    var intermediate=MakeReach(e,w,(u-axis*Vector3.Dot(u,axis)).normalized,cost);
                    if(hull.HitsSleeve(start,e,w,intermediate.Palm,outside))continue;
                    steps[index]=intermediate;stepClear[index]=trial<4;break;
                }
            }
            var home=start+width*(side*.81f+front*1.05f+up*Mathf.Clamp(pose.y,-1.27f,1.45f));
            var neutral=start+width*(side*.98f+front*.70f-up*.30f);
            for(int path=0;path<10;path++){
                Vector3 goal=wanted;
                switch(path){
                case 1:goal+=front*width*.32f;break;
                case 2:goal+=side*width*.38f+front*width*.30f;break;
                case 3:goal+=front*width*.75f;break;
                case 4:goal+=side*width*.73f+front*width*.46f;break;
                case 5:goal+=up*width*(left?.33f:-.36f)+front*width*.30f;break;
                case 6:goal=Vector3.Lerp(wanted,home,.65f);break;
                case 7:goal=home;break;
                case 8:goal=neutral;break;
                case 9:if(!HavePrevious)continue;goal=oldWrist;break;
                }
                var delta=goal-start;
                if(delta.sqrMagnitude<1e-8f)continue;
                var toward=delta.normalized;
                goal=start+toward*Mathf.Clamp(delta.magnitude,(a+b)*.43f,(a+b)*Mathf.Lerp(.945f,.975f,raise));
                for(int k=0;k<4;k++){
                    var bend=preferred;
                    if(k==0 && HavePrevious){
                        var previousAxis=(oldWrist-start).normalized;
                        var previousBend=oldUpper-previousAxis*Vector3.Dot(oldUpper,previousAxis);
                        if(previousBend.sqrMagnitude>.001f){
                            var transported=Quaternion.FromToRotation(previousAxis,toward)*previousBend.normalized;
                            bend=Vector3.Lerp(preferred,transported,.36f);
                        }
                    }
                    if(k==1)bend=outside*.76f+chestFront*.73f-chestUp*.35f;
                    if(k==2)bend=outside*.85f+chestUp*.43f+chestFront*.25f;
                    if(k==3){if(!HavePrevious)continue;bend=oldElbow-start;}
                    bend-=toward*Vector3.Dot(bend,toward);
                    if(bend.sqrMagnitude<.000001f)continue;
                    var pole=bend.normalized;Vector3 elbow,wrist;
                    if(!TwoBonePose.Solve(start,a,b,goal,pole,out elbow,out wrist))continue;
                    Consider(elbow,wrist,pole);
                }
            }
            // First place the upper arm clear of its own rib cage, then swing the forearm
            // toward the beat. This stays feasible when the whole chest turns across the camera.
            float elevation=Mathf.Clamp(Vector3.Dot(wanted-start,chestUp)/width,-1.7f,1.7f);
            for(int n=0;n<=20;n++){
                if(n>16 && raise>.78f)break;
                float lateral=n<4?.50f:n<8?.88f:n<12?1.22f:1.55f;
                float forward=n<4?.98f:n<8?.61f:n<12?.32f:0;
                float lift=n%4==0?elevation*.62f:n%4==1?elevation*.28f:n%4==2?.70f:-.64f;
                var upperDir=n==16?outside:(outside*lateral+chestFront*forward+chestUp*lift).normalized;
                if(n>16){
                    float spread=(n&1)==0?.48f:.76f;
                    float advance=n<19?.37f:.85f;
                    upperDir=(outside*spread+chestFront*advance-chestUp*1.08f).normalized;
                }
                var elbow=start+a*upperDir;
                var toWrist=(wanted-elbow).normalized;
                if(n>=12 && n<=16)toWrist=(outside*.67f+chestFront*.72f+chestUp*lift).normalized;
                if(n==16)toWrist=(outside*.70f+chestFront*.72f).normalized;
                float cosine=Mathf.Clamp(Vector3.Dot(upperDir,toWrist),-.62f,.92f);
                var normal=toWrist-upperDir*Vector3.Dot(upperDir,toWrist);
                if(normal.sqrMagnitude<1e-5f)normal=chestFront-upperDir*Vector3.Dot(chestFront,upperDir);
                var lowerDir=upperDir*cosine+normal.normalized*Mathf.Sqrt(1-cosine*cosine);
                var wrist=elbow+b*lowerDir;
                var axis=(wrist-start).normalized;
                var pole=(upperDir-axis*Vector3.Dot(upperDir,axis)).normalized;
                Consider(elbow,wrist,pole);
            }
        }
        public void Accept(Reach r){Chosen=Previous=r;HavePrevious=true;}
    }
    readonly AvatarBodyHull hull;
    readonly Arm left,right;
    public WotaArmPose(AvatarBodyHull hull,Arm left,Arm right){this.hull=hull;this.left=left;this.right=right;}
    public void Forget(){left.Forget();right.Forget();}
    // The knuckles continue the forearm as the shaft rises or falls.
    public static Vector3 HandDirection(Vector3 fore,Vector3 front,Vector3 side,Vector3 blade){
        // The grip's shaft exits at 69 degrees to the knuckles. Pick the point
        // on that cone nearest the forearm, within comfortable wrist flexion.
        var rest=(fore+front*.13f+side*.025f).normalized;
        var plane=rest-blade*Vector3.Dot(rest,blade);
        if(plane.sqrMagnitude<.001f)plane=front-blade*Vector3.Dot(front,blade);
        var ideal=blade*.355f+plane.normalized*.93486f;
        float angle=Mathf.Acos(Mathf.Clamp(Vector3.Dot(fore,ideal),-1,1));
        return Vector3.Slerp(fore,ideal,Mathf.Min(1,.52f/Mathf.Max(.001f,angle))).normalized;
    }
    static float SegmentDistance(Vector3 a,Vector3 b,Vector3 c,Vector3 d){
        var ab=b-a;var cd=d-c;var r=a-c;
        float aa=ab.sqrMagnitude,bb=cd.sqrMagnitude,ac=Vector3.Dot(ab,cd),ar=Vector3.Dot(ab,r),cr=Vector3.Dot(cd,r);
        if(aa<1e-9f && bb<1e-9f)return r.sqrMagnitude;
        float denom=aa*bb-ac*ac;
        float t=denom>1e-12f?Mathf.Clamp01((ac*cr-bb*ar)/denom):0;
        float u=bb>1e-9f?Mathf.Clamp01((ac*t+cr)/bb):0;
        t=aa>1e-9f?Mathf.Clamp01((ac*u-ar)/aa):0;
        return (r+t*ab-u*cd).sqrMagnitude;
    }
    static bool Overlap(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float gap){
        return SegmentDistance(a,b,c,d)<gap*gap;
    }
    static bool Crosses(Reach a,Reach b,float w){
        var ca=Vector3.Lerp(a.Elbow,a.Wrist,.53f);var cb=Vector3.Lerp(b.Elbow,b.Wrist,.53f);
        var edgeA=a.Wrist+(a.Wrist-a.Elbow).normalized*(w*.18f);var edgeB=b.Wrist+(b.Wrist-b.Elbow).normalized*(w*.18f);
        // The flared cuff projects beyond the wrist. Fingers also need space on the thumb side.
        return Overlap(a.Shoulder,a.Elbow,b.Shoulder,b.Elbow,w*.40f) ||
            Overlap(a.Shoulder,a.Elbow,b.Elbow,cb,w*.44f) || Overlap(b.Shoulder,b.Elbow,a.Elbow,ca,w*.44f) ||
            Overlap(a.Shoulder,a.Elbow,cb,edgeB,w*.59f) || Overlap(b.Shoulder,b.Elbow,ca,edgeA,w*.59f) ||
            Overlap(a.Shoulder,a.Elbow,b.Wrist,b.Palm,w*.47f) || Overlap(b.Shoulder,b.Elbow,a.Wrist,a.Palm,w*.47f) ||
            Overlap(a.Elbow,ca,b.Elbow,cb,w*.46f) || Overlap(a.Elbow,ca,cb,edgeB,w*.63f) ||
            Overlap(b.Elbow,cb,ca,edgeA,w*.63f) || Overlap(ca,edgeA,cb,edgeB,w*.78f) ||
            Overlap(a.Elbow,ca,b.Wrist,b.Palm,w*.51f) || Overlap(b.Elbow,cb,a.Wrist,a.Palm,w*.51f) ||
            Overlap(ca,edgeA,b.Wrist,b.Palm,w*.66f) || Overlap(cb,edgeB,a.Wrist,a.Palm,w*.66f) ||
            Overlap(a.Wrist,a.Palm,b.Wrist,b.Palm,w*.55f);
    }
    public static Vector3 Blade(Vector3 side,Vector3 up,float angle){
        float r=angle/GazeRange.DegreesPerRadian;return up*Mathf.Cos(r)+side*Mathf.Sin(r);
    }
    public bool Solve(Camera camera,Vector3 mid,Vector3 side,Vector3 chestUp,Vector3 facing,float width,Vector3 lp,Vector3 rp){
        hull.Refresh(true);
        var up=camera.transform.up;var front=-camera.transform.forward;
        var outside=(left.Shoulder-right.Shoulder).normalized;
        var chestFront=Vector3.Cross(chestUp,outside).normalized;
        if(Vector3.Dot(chestFront,facing)<0)chestFront=-chestFront;
        chestUp=(chestUp-outside*Vector3.Dot(chestUp,outside)).normalized;
        left.Prepare(hull,mid,side,up,front,outside,chestUp,chestFront,width,lp,Blade(side,up,lp.z));
        right.Prepare(hull,mid,-side,up,front,-outside,chestUp,chestFront,width,rp,Blade(-side,up,rp.z));
        int li=-1,ri=-1;float best=1e18f;
        for(int i=0;i<left.Count;i++){
            var l=left.At(i);if(l.Cost>=best)continue;
            for(int j=0;j<right.Count;j++){
                var r=right.At(j);float cost=l.Cost+r.Cost;
                if(cost>=best || Crosses(l,r,width))continue;
                if(!left.CanStep(i) || !right.CanStep(j) || Crosses(left.Step(i),right.Step(j),width))continue;
                best=cost;li=i;ri=j;
            }
        }
        if(li>=0){left.Accept(left.Step(li));right.Accept(right.Step(ri));return true;}
        // One sleeve may have to clear the moving tie. The other arm can continue
        // its small normal step instead of jumping to the end of its own gesture.
        Reach safeL=default(Reach),safeR=default(Reach);
        void Nearest(Reach l,Reach r){
            float cost=l.Cost+r.Cost+12*(2*Mathf.Max(l.Turn,r.Turn)+l.Turn+r.Turn);
            if(cost>=best || Crosses(l,r,width))return;
            best=cost;safeL=l;safeR=r;
        }
        for(int i=0;i<left.Count;i++)for(int j=0;j<right.Count;j++){
            Nearest(left.Step(i),right.Step(j));Nearest(left.Step(i),right.At(j));
            Nearest(left.At(i),right.Step(j));Nearest(left.At(i),right.At(j));
        }
        if(best==1e18f)return false;
        left.Accept(safeL);right.Accept(safeR);return true;
    }
}
