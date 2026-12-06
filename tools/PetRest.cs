using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Kirurobo;
using UnityEngine;
using UniVRM10;

// The shipped Sleeping state has a 35-second looping humanoid clip. The normal taskbar
// detector only requests Sitting and the normal sleep timer only starts from Idle.
sealed class PetRest
{
    struct WinRect { public int Left,Top,Right,Bottom; }
    struct MonitorInfo { public int Size;public WinRect Monitor,Work;public uint Flags; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out WinRect bounds);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr window,uint fallback);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetMonitorInfoW(IntPtr monitor,ref MonitorInfo info);

    static readonly int Sleep=Animator.StringToHash("IsSleeping");
    readonly Animator actor;
    readonly Transform hips;
    readonly Transform[] outline;
    readonly AvatarSleepController timer;
    readonly Vrm10Instance vrm;
    // Extremal samples of the rigid parts of the actual skin, grouped in bone space.
    // Grounding reads these joints only. The spring solver receives a one-way floor.
    sealed class Contact
    {
        public Transform Bone;
        public Vector3[] Points;
    }
    Contact[] supports;
    Transform hairFloor;
    Camera view;
    bool projected;
    const float Clearance=16f;
    bool timerWasEnabled,docked;
    Vector2 previousWindow,restWindow;
    public bool Active {get;private set;}

    public PetRest(Animator actor)
    {
        this.actor=actor;timer=actor.GetComponent<AvatarSleepController>();vrm=actor.GetComponentInChildren<Vrm10Instance>();
        hips=actor.GetBoneTransform(HumanBodyBones.Hips);
        var bones=new[]{HumanBodyBones.Head,HumanBodyBones.LeftUpperArm,HumanBodyBones.RightUpperArm,
            HumanBodyBones.LeftLowerArm,HumanBodyBones.RightLowerArm,HumanBodyBones.LeftHand,HumanBodyBones.RightHand,
            HumanBodyBones.LeftLowerLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot,
            HumanBodyBones.LeftToes,HumanBodyBones.RightToes,HumanBodyBones.Hips};
        outline=Array.ConvertAll(bones,actor.GetBoneTransform);
    }

    static bool WindowBounds(out WinRect window,out WinRect work)
    {
        window=work=default(WinRect);
        IntPtr handle;
        using(var process=Process.GetCurrentProcess())handle=process.MainWindowHandle;
        if(handle==IntPtr.Zero || !GetWindowRect(handle,out window))return false;
        var info=new MonitorInfo{Size=Marshal.SizeOf(typeof(MonitorInfo))};
        if(!GetMonitorInfoW(MonitorFromWindow(handle,2),ref info))return false;
        work=info.Work;return true;
    }

    internal static int BottomGap()
    {
        WinRect window,work;
        return WindowBounds(out window,out work) ? work.Bottom-window.Bottom : -1000000;
    }

    void Dock()
    {
        var win=UniWindowController.current;
        WinRect bounds,work;
        if(!win || !WindowBounds(out bounds,out work))return;
        previousWindow=win.windowPosition;
        // Offset native window edges, keeping all pixels in this monitor's work area when possible.
        // Win32 Y grows downwards while UniWindowController Y grows upwards.
        int width=bounds.Right-bounds.Left;
        int left=Math.Max(work.Left,Math.Min(bounds.Left,work.Right-width));
        restWindow=previousWindow+new Vector2(left-bounds.Left,bounds.Bottom-work.Bottom);
        win.windowPosition=restWindow;
        restWindow=win.windowPosition;docked=true;
    }

    public void Begin()
    {
        Active=true;
        if(timer){timerWasEnabled=timer.enabled;timer.enabled=false;}
        actor.SetBool(Sleep,true);
        actor.CrossFadeInFixedTime("Base Layer.Sleeping",.24f,0);
        if(supports==null)BuildContacts();
        if(!hairFloor && vrm)InstallHairFloor();
        Camera.onPreCull+=BeforeRender;
        Dock();
    }

    internal static bool ContactMaterial(Material material)
    {
        if(!material)return false;
        switch(material.name.Split(' ')[0]) {
            case "face2":case "Body01":case "Body02":case "Black02":case "Black03":
            case "Shoes":case "Clothes01":return true;
        }
        return false;
    }

    static Vector3[] Extremes(List<Vector3> points)
    {
        var indices=new HashSet<int>();
        for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)for(int z=-1;z<=1;z++){
            if(x==0 && y==0 && z==0)continue;
            var dir=new Vector3(x,y,z);
            int best=0;float max=Vector3.Dot(dir,points[0]);
            for(int i=1;i<points.Count;i++){
                float d=Vector3.Dot(dir,points[i]);
                if(d>max){best=i;max=d;}
            }
            indices.Add(best);
        }
        var result=new List<Vector3>(indices.Count);
        foreach(int i in indices)result.Add(points[i]);
        return result.ToArray();
    }

    void BuildContacts()
    {
        var result=new List<Contact>();
        var isSpring=new HashSet<Transform>();
        if(vrm) {
            foreach(var spring in vrm.SpringBone.Springs)
                foreach(var j in spring.Joints)if(j)isSpring.Add(j.transform);
            foreach(var skin in vrm.GetComponentsInChildren<SkinnedMeshRenderer>()) {
                var mesh=skin.sharedMesh;
                if(!mesh)continue;
                var bones=skin.bones;var poses=mesh.bindposes;var weights=mesh.boneWeights;
                var points=mesh.vertices;var materials=skin.sharedMaterials;
                var perBone=new Dictionary<int,List<Vector3>>();
                var visited=new HashSet<int>();
                for(int sub=0;sub<Math.Min(mesh.subMeshCount,materials.Length);sub++){
                    if(!ContactMaterial(materials[sub]))continue;
                    foreach(int id in mesh.GetTriangles(sub)){
                        if(!visited.Add(id))continue;
                        var w=weights[id];int bone=w.boneIndex0;
                        // Exclude loose cloth, necktie and articulation seams. Each
                        // retained point moves with one actual bone of the rendered skin.
                        if(w.weight0<.92f || !bones[bone] || isSpring.Contains(bones[bone]))continue;
                        List<Vector3> list;
                        if(!perBone.TryGetValue(bone,out list))perBone.Add(bone,list=new List<Vector3>());
                        list.Add(poses[bone].MultiplyPoint3x4(points[id]));
                    }
                }
                foreach(var pair in perBone)result.Add(new Contact{Bone=bones[pair.Key],Points=Extremes(pair.Value)});
            }
        }
        supports=result.ToArray();
    }

    void InstallHairFloor()
    {
        var node=new GameObject("YYB Rest Hair Floor");hairFloor=node.transform;
        hairFloor.SetParent(vrm.transform,false);
        hairFloor.position=vrm.transform.position-Vector3.up*1000;
        var plane=node.AddComponent<VRM10SpringBoneCollider>();
        plane.ColliderType=VRM10SpringBoneColliderTypes.Plane;plane.Normal=Vector3.up;
        var group=node.AddComponent<VRM10SpringBoneColliderGroup>();
        group.Name="Resting twin tails";group.Colliders.Add(plane);
        vrm.SpringBone.ColliderGroups.Add(group);
        foreach(var spring in vrm.SpringBone.Springs)
            if(spring.Name!=null && spring.Name.IndexOf("twin tail",StringComparison.OrdinalIgnoreCase)>=0)
                spring.ColliderGroups.Add(group);
        vrm.Runtime.SpringBone.ReconstructSpringBone();
    }

    Vector3 BodyFloor(Camera cam)
    {
        float bottom=1e30f;
        Vector3 point=hips.position;
        var viewMatrix=cam.projectionMatrix*cam.worldToCameraMatrix;
        foreach(var part in supports){
            if(!part.Bone)continue;
            var world=part.Bone.localToWorldMatrix;
            var m=viewMatrix*world;
            foreach(var v in part.Points){
                float w=m.m30*v.x+m.m31*v.y+m.m32*v.z+m.m33;
                if(w<=0)continue;
                float y=(m.m10*v.x+m.m11*v.y+m.m12*v.z+m.m13)/w;
                if(y<bottom){bottom=y;point=world.MultiplyPoint3x4(v);}
            }
        }
        if(bottom==1e30f)foreach(var t in outline)if(t){
            float y=cam.WorldToScreenPoint(t.position).y;
            if(y<bottom){bottom=y;point=t.position;}
        }
        return point;
    }

    void RestoreView()
    {
        if(projected && view)view.ResetProjectionMatrix();
        projected=false;
    }
    void BeforeRender(Camera cam)
    {
        if(!Active)return;
        if(!actor || !actor.isActiveAndEnabled || !hips){End(true);return;}
        if(view!=cam || supports==null)return;
        RestoreView();
        if(!actor.GetCurrentAnimatorStateInfo(0).IsName("Sleeping"))return;
        var center=cam.WorldToScreenPoint(hips.position);
        if(center.z<=0)return;
        float left=center.x,right=center.x;
        foreach(var bone in outline)if(bone) {
            float x=cam.WorldToScreenPoint(bone.position).x;left=Mathf.Min(left,x);right=Mathf.Max(right,x);
        }
        float margin=Mathf.Clamp((right-left)*.085f,12,40);
        float dx=Mathf.Clamp(0,margin-left,Mathf.Max(margin-left,Screen.width-margin-right));
        var contact=BodyFloor(cam);
        var screenContact=cam.WorldToScreenPoint(contact);
        float dy=Clearance-screenContact.y;
        if(hairFloor) {
            // For perspective cameras a horizontal screen row is a plane through
            // the lens. Springs at the back of the head must meet the same row.
            var hairContact=screenContact+Vector3.up*5f;
            var ray=cam.ScreenPointToRay(hairContact);
            var normal=Vector3.Cross(ray.direction,cam.transform.right).normalized;
            hairFloor.rotation=Quaternion.FromToRotation(Vector3.up,normal);
            hairFloor.position=cam.ScreenToWorldPoint(hairContact);
        }
        var m=cam.projectionMatrix;
        float xShift=2*dx/Screen.width,yShift=2*dy/Screen.height;
        m.m00+=xShift*m.m30;m.m01+=xShift*m.m31;m.m02+=xShift*m.m32;m.m03+=xShift*m.m33;
        m.m10+=yShift*m.m30;m.m11+=yShift*m.m31;m.m12+=yShift*m.m32;m.m13+=yShift*m.m33;
        cam.projectionMatrix=m;projected=true;
    }

    public void Frame(Camera camera)
    {
        if(!Active || !camera || !hips)return;
        if(view!=camera){RestoreView();view=camera;}
    }

    public void End(bool restoreWindow)
    {
        if(!Active)return;
        Active=false;Camera.onPreCull-=BeforeRender;RestoreView();view=null;
        if(hairFloor)hairFloor.position=Vector3.down*1000;
        if(actor)actor.SetBool(Sleep,false);
        if(timer){timer.WakeUp();timer.enabled=timerWasEnabled;}
        var win=UniWindowController.current;
        if(docked && restoreWindow && win && (win.windowPosition-restWindow).sqrMagnitude<4)
            win.windowPosition=previousWindow;
        docked=false;
    }
}
