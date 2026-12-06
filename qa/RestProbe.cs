using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Kirurobo;
using UniVRM10;
using UnityEngine;
using UnityEngine.UI;

public static class RestProbe
{
    static readonly System.Reflection.FieldInfo phase=typeof(AnimatorStateInfo).GetField("m_NormalizedTime",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
    static float Phase(AnimatorStateInfo state){return (float)phase.GetValue(state);}
    static bool Click(string id)
    {
        var panel=GameObject.Find("YYB Action Panel");
        var button=panel ? panel.GetComponentsInChildren<Button>().FirstOrDefault(v=>v.name==id) : null;
        if(!button)return false;
        button.onClick.Invoke();return true;
    }
    static IEnumerator Pick(Xamin.CircleSelector circle,string id)
    {
        circle.Open();yield return new WaitForSecondsRealtime(.18f);
        var entry=circle.GetButtonWithId("yyb-actions");
        if(!entry){Debug.LogError("[YYB rest] missing action wheel");yield break;}
        entry.ExecuteAction();yield return null;
        if(!Click("tab-rest")){Debug.LogError("[YYB rest] missing rest tab");yield break;}
        yield return null;
        Debug.Log("[YYB rest] menu "+id+"="+Click(id));
    }
    // Independent reference uses the whole posed contact surface, not the sparse runtime samples.
    sealed class ContactCheck
    {
        public SkinnedMeshRenderer Skin;
        public int[] Vertices;
        Vector3[] source;
        BoneWeight[] weights;
        Transform[] bones;
        Matrix4x4[] poses,world;
        Vector3 SkinPoint(int id)
        {
            var w=weights[id];var p=source[id];
            Vector3 result=world[w.boneIndex0].MultiplyPoint3x4(p)*w.weight0;
            if(w.weight1>0)result+=world[w.boneIndex1].MultiplyPoint3x4(p)*w.weight1;
            if(w.weight2>0)result+=world[w.boneIndex2].MultiplyPoint3x4(p)*w.weight2;
            if(w.weight3>0)result+=world[w.boneIndex3].MultiplyPoint3x4(p)*w.weight3;
            return result;
        }
        public static ContactCheck[] Prepare(Vrm10Instance avatar)
        {
            var springs=new HashSet<Transform>(avatar.SpringBone.Springs.SelectMany(s=>s.Joints).Where(j=>j).Select(j=>j.transform));
            var result=new List<ContactCheck>();
            foreach(var r in avatar.GetComponentsInChildren<SkinnedMeshRenderer>()){
                var mesh=r.sharedMesh;if(!mesh)continue;
                var materials=r.sharedMaterials;var weights=mesh.boneWeights;var bones=r.bones;
                var indices=new HashSet<int>();
                for(int i=0;i<System.Math.Min(mesh.subMeshCount,materials.Length);i++)
                    if(PetRest.ContactMaterial(materials[i]))foreach(int v in mesh.GetTriangles(i)){
                        var w=weights[v];if(w.weight0>=.92f && !springs.Contains(bones[w.boneIndex0]))indices.Add(v);
                    }
                if(indices.Count>0)result.Add(new ContactCheck{Skin=r,Vertices=indices.ToArray(),source=mesh.vertices,weights=weights,bones=bones,poses=mesh.bindposes,world=new Matrix4x4[bones.Length]});
            }
            return result.ToArray();
        }
        public static float Floor(Camera camera,ContactCheck[] checks,Mesh scratch,bool diagnose=false)
        {
            float low=1e20f;int minId=-1;ContactCheck lowest=null;
            foreach(var check in checks){
                for(int i=0;i<check.bones.Length;i++)
                    if(check.bones[i])check.world[i]=check.bones[i].localToWorldMatrix*check.poses[i];
                foreach(int id in check.Vertices){
                    var screen=camera.WorldToScreenPoint(check.SkinPoint(id));
                    if(screen.z<=0)continue;
                    float px=screen.y;
                    if(px<low){low=px;minId=id;lowest=check;}
                }
            }
            if(diagnose && lowest!=null){
                var skin=lowest.Skin;skin.BakeMesh(scratch,false);
                var baked=skin.transform.TransformPoint(scratch.vertices[minId]);
                var mesh=skin.sharedMesh;var v=mesh.vertices[minId];var wt=mesh.boneWeights[minId];var bones=skin.bones;var poses=mesh.bindposes;
                int j=wt.boneIndex0;
                var rigid=bones[j].TransformPoint(poses[j].MultiplyPoint3x4(v));
                var skinned=rigid*wt.weight0;
                foreach(var i in new[]{1,2,3}){
                    int b=i==1?wt.boneIndex1:i==2?wt.boneIndex2:wt.boneIndex3;
                    float a=i==1?wt.weight1:i==2?wt.weight2:wt.weight3;
                    if(a>0)skinned+=bones[b].TransformPoint(poses[b].MultiplyPoint3x4(v))*a;
                }
                var mat=skin.sharedMaterials;var names=new List<string>();
                for(int i=0;i<mat.Length;i++)if(mesh.GetTriangles(i).Contains(minId))names.Add(mat[i].name);
                Debug.Log("[YYB floor reference] id="+minId+" skin="+skin.name+" mat="+string.Join(",",names.ToArray())+
                    " bone="+bones[j].name+" rigid="+camera.WorldToScreenPoint(rigid)+" skinned="+camera.WorldToScreenPoint(skinned)+
                    " bake="+camera.WorldToScreenPoint(baked)+" shaderY="+low+" size="+skin.transform.lossyScale+" pixelRect="+camera.pixelRect);
            }
            return low;
        }
    }
    public static IEnumerator Run(Vrm10Instance avatar)
    {
        var actions=PetActions.Current;
        if(actions==null || !avatar){Debug.LogError("[YYB rest] missing avatar");yield break;}
        var menu=Object.FindObjectsByType<MenuActions>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)
            .FirstOrDefault(m=>m.enabled && m.radialMenuObject && m.radialMenuObject.activeInHierarchy);
        var circle=menu ? menu.radialMenuObject.GetComponent<Xamin.CircleSelector>() : null;
        if(!circle){Debug.LogError("[YYB rest] missing radial");yield break;}
        var win=UniWindowController.current;
        Vector2 original=win ? win.windowPosition : Vector2.zero;
        var scratch=new Mesh();
        try {
            yield return Pick(circle,"lie");
            yield return new WaitForSecondsRealtime(1.4f);yield return new WaitForEndOfFrame();
            var cam=Camera.main;
            Vector2 head=cam.WorldToScreenPoint(avatar.Humanoid.GetBoneTransform(HumanBodyBones.Head).position);
            Vector2 hips=cam.WorldToScreenPoint(avatar.Humanoid.GetBoneTransform(HumanBodyBones.Hips).position);
            Vector2 foot=cam.WorldToScreenPoint(avatar.Humanoid.GetBoneTransform(HumanBodyBones.LeftFoot).position);
            var clips=actions.Actor.GetCurrentAnimatorClipInfo(0);
            int gap=PetRest.BottomGap();
            bool native=actions.Active=="lie" && actions.Actor.GetCurrentAnimatorStateInfo(0).IsName("Sleeping") &&
                clips.Any(x=>x.clip && x.clip.name=="PET_SLEEPING");
            bool horizontal=Mathf.Abs(head.x-hips.x)>Mathf.Abs(head.y-hips.y);
            bool inside=new[]{head,hips,foot}.All(p=>p.x>0 && p.x<Screen.width && p.y>0 && p.y<Screen.height);
            bool low=Mathf.Min(head.y,Mathf.Min(hips.y,foot.y))<Screen.height*.32f;
            var checks=ContactCheck.Prepare(avatar);
            float visibleGap=ContactCheck.Floor(cam,checks,scratch,true);
            bool edgeClear=visibleGap>=4 && visibleGap<=27;
            Debug.Log("[YYB rest] native="+native+" horizontal="+horizontal+" inside="+inside+" low="+low+
                " bodyEdgeClear="+edgeClear+" bodyGap="+visibleGap+" bottomGap="+gap+" head="+head+" hips="+hips+" foot="+foot);
            MenuProbe.FramePicture("pet-lying",new Rect(0,0,Screen.width,Screen.height));
            var hip=avatar.Humanoid.GetBoneTransform(HumanBodyBones.Hips);
            var tail=avatar.GetComponentsInChildren<Transform>().First(t=>t.name=="左hair1_18_1");
            float normalized=Phase(actions.Actor.GetCurrentAnimatorStateInfo(0)),last=normalized;
            float deadline=Time.realtimeSinceStartup+65, minGap=visibleGap,maxGap=visibleGap,rotation=0,tailTravel=0;
            var tailSprings=avatar.SpringBone.Springs.Where(s=>s.Name!=null && s.Name.Contains("twin tail")).ToArray();
            var floorGroup=avatar.SpringBone.ColliderGroups.FirstOrDefault(g=>g && g.Name=="Resting twin tails");
            bool hairPlane=floorGroup && tailSprings.Length==10 && tailSprings.All(s=>s.ColliderGroups.Contains(floorGroup));
            var tails=tailSprings.SelectMany(s=>s.Joints).Select(j=>j.transform).ToArray();
            float lowestHair=1e30f;
            var firstRotation=hip.rotation;var firstTail=hip.InverseTransformPoint(tail.position);
            var sampleWait=new WaitForSecondsRealtime(.48f);
            int samples=0;
            while(last-normalized<1f && Time.realtimeSinceStartup<deadline) {
                yield return sampleWait;yield return new WaitForEndOfFrame();
                var state=actions.Actor.GetCurrentAnimatorStateInfo(0);
                if(!state.IsName("Sleeping"))break;
                last=Phase(state);
                float floor=ContactCheck.Floor(cam,checks,scratch);minGap=Mathf.Min(minGap,floor);maxGap=Mathf.Max(maxGap,floor);
                rotation=Mathf.Max(rotation,2*Mathf.Acos(Mathf.Min(1,Mathf.Abs(Quaternion.Dot(firstRotation,hip.rotation))))*57.29578f);
                tailTravel=Mathf.Max(tailTravel,Vector3.Distance(firstTail,hip.InverseTransformPoint(tail.position)));
                foreach(var joint in tails)lowestHair=Mathf.Min(lowestHair,cam.WorldToScreenPoint(joint.position).y);
                samples++;
            }
            float settledHip=cam.WorldToScreenPoint(hip.position).y;
            float settledGap=ContactCheck.Floor(cam,checks,scratch);
            bool held=actions.Active=="lie" && actions.Actor.GetCurrentAnimatorStateInfo(0).IsName("Sleeping") &&
                settledHip<Screen.height*.38f && last-normalized>=1 && samples>=25 && hairPlane && minGap>=3 && maxGap<=28;
            Debug.Log("[YYB rest roll] loops="+(last-normalized)+" framesSampled="+samples+" hipRotation="+rotation+
                " tailExcursion="+tailTravel+" hairPlane="+hairPlane+" minHairJoint="+lowestHair+" bodyFloorRange="+minGap+".."+maxGap+" held="+held);
            yield return Pick(circle,"rise");yield return new WaitForSecondsRealtime(.8f);
            bool woke=actions.Active=="" && !actions.Actor.GetBool("IsSleeping") &&
                !actions.Actor.GetCurrentAnimatorStateInfo(0).IsName("Sleeping");
            bool restored=!win || (win.windowPosition-original).sqrMagnitude<4;
            actions.Choose("lie");yield return new WaitForSecondsRealtime(.45f);
            actions.Tick(false,true);
            bool dragReleased=actions.Active=="" && !actions.Actor.GetBool("IsSleeping");
            Debug.Log("[YYB rest] held="+held+" settledHip="+settledHip+" settledGap="+settledGap+" wake="+woke+" restore="+restored+" dragRelease="+dragReleased+
                " pass="+(native && horizontal && inside && low && edgeClear && Mathf.Abs(gap)<=2 && held && woke && restored && dragReleased));
        } finally {
            Object.Destroy(scratch);
            actions.Choose("stop");
            if(win)win.windowPosition=original;
        }
    }
}
