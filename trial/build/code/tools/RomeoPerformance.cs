using System;
using System.Collections.Generic;
using System.IO;
using UniVRM10;
using UnityEngine;

// The accessory and facial curves use the same sampled MMD frame as DeskDance.
public sealed class RomeoPerformance : MonoBehaviour
{
    struct Frame
    {
        public Vector3 Grip, Forward, Up;
    }

    static readonly ExpressionKey[] Keys = { ExpressionKey.Aa, ExpressionKey.Ih, ExpressionKey.Ou, ExpressionKey.Oh, ExpressionKey.Blink };
    static readonly Dictionary<Vrm10Instance,RomeoPerformance> faces = new Dictionary<Vrm10Instance,RomeoPerformance>();
    readonly float[] saved = new float[Keys.Length], written = new float[Keys.Length];
    Frame[] frames;
    float[] weights;
    bool ownsFace;
    float rigHeight;
    Transform finger, rig;
    Vrm10Instance avatar;
    Mesh mesh;
    Material glass;
    MeshRenderer display;

    public static RomeoPerformance Create(Animator rig, Vrm10Instance avatar, float height, int count, int rate)
    {
        var obj = new GameObject("YYB Romeo microphone");
        obj.transform.SetParent(rig.transform,false);
        var performance = obj.AddComponent<RomeoPerformance>();
        try {
            performance.rig = rig.transform;
            performance.rigHeight = height;
            performance.finger = rig.GetBoneTransform(HumanBodyBones.LeftMiddleIntermediate);
            performance.avatar = avatar;
            var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>();
            obj.layer = skin ? skin.gameObject.layer : rig.gameObject.layer;
            string folder = TrialMedia.Folder("YYBDances");
            using (var data = new BinaryReader(File.OpenRead(Path.Combine(folder,"romeo.performance")))) {
                if (new string(data.ReadChars(4)) != "RMP1" || data.ReadInt32() != rate || data.ReadInt32() != count ||
                    data.BaseStream.Length != 16L + count * 56L) throw new InvalidDataException("Romeo performance dimensions");
                float scale = data.ReadSingle();
                obj.transform.localScale = Vector3.one * (scale * height);
                performance.frames = new Frame[count];
                performance.weights = new float[count * Keys.Length];
                for (int i = 0; i < count; i++) {
                    performance.frames[i] = new Frame { Grip = ReadPoint(data), Forward = ReadPoint(data), Up = ReadPoint(data) };
                    for (int k = 0; k < Keys.Length; k++) performance.weights[i*Keys.Length+k] = data.ReadSingle();
                }
            }
            performance.MakeMesh(folder);
            return performance;
        } catch (Exception ex) {
            Debug.LogWarning("[YYB Romeo performance] " + ex.Message);
            Destroy(obj);
            return null;
        }
    }

    static Vector3 ReadPoint(BinaryReader reader)
    {
        return new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
    }

    void MakeMesh(string directory)
    {
        using (var data = new BinaryReader(File.OpenRead(Path.Combine(directory,"romeo-microphone.mesh")))) {
            if (new string(data.ReadChars(4)) != "RMC1") throw new InvalidDataException("Microphone header");
            int n = data.ReadInt32(), facesCount = data.ReadInt32();
            if (n <= 0 || n > 65000 || facesCount <= 0 || data.BaseStream.Length != 12L+12L*n+6L*facesCount)
                throw new InvalidDataException("Microphone mesh dimensions");
            var vertices = new Vector3[n];
            for (int i = 0; i < n; i++) vertices[i] = ReadPoint(data);
            var triangles = new int[3 * facesCount];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = data.ReadUInt16();
            mesh = new Mesh { name="ノーザンP glass microphone", vertices=vertices, triangles=triangles };
        }
        mesh.RecalculateNormals();
        var normals = mesh.normals;
        var colors = new Color32[normals.Length];
        Vector3 light = new Vector3(-.5f,.75f,-.42f).normalized;
        for (int i = 0; i < normals.Length; i++) {
            float v = Mathf.Clamp01(.46f + .55f*Vector3.Dot(normals[i],light));
            colors[i] = Color.Lerp(new Color(.31f,.54f,.67f,.89f),new Color(.95f,1f,1f,.94f),v);
        }
        mesh.colors32 = colors;
        mesh.RecalculateBounds();
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var shader = Shader.Find("Sprites/Default");
        if (!shader) shader = Shader.Find("UI/Default");
        if (!shader) throw new InvalidDataException("Microphone material");
        glass = new Material(shader);
        display = gameObject.AddComponent<MeshRenderer>();
        display.sharedMaterial = glass;
        display.receiveShadows = false;
        display.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        display.enabled = false;
    }

    public void Pose(int frame, float subframe, float blend, Camera camera, bool showMic)
    {
        var a = frames[frame];
        var b = frames[frame+1];
        var basis = Quaternion.LookRotation(-camera.transform.forward,camera.transform.up);
        display.enabled = showMic && finger;
        if (display.enabled) {
            float height = rig.TransformVector(Vector3.up).magnitude * rigHeight;
            Vector3 grip = Vector3.Lerp(a.Grip,b.Grip,subframe);
            transform.SetPositionAndRotation(finger.position + basis*grip*height,
                basis * Quaternion.LookRotation(Vector3.Lerp(a.Forward,b.Forward,subframe), Vector3.Lerp(a.Up,b.Up,subframe)));
        }
        var expr = avatar.Runtime.Expression;
        for (int k = 0; k < Keys.Length; k++) {
            float native = expr.GetWeight(Keys[k]);
            if (!ownsFace || Mathf.Abs(native-written[k])>.0001f) saved[k] = native;
            float value = Mathf.Lerp(weights[frame*Keys.Length+k],weights[(frame+1)*Keys.Length+k],subframe);
            written[k] = Mathf.Lerp(saved[k],value,blend);
            expr.SetWeight(Keys[k],written[k]);
        }
        if (!ownsFace) { faces[avatar]=this; ownsFace=true; }
    }

    // Preserve the song's phoneme when the native face controller writes later in LateUpdate.
    public static float NativeWeight(Vrm10Instance model, ExpressionKey key, float value)
    {
        RomeoPerformance song;
        if (model && faces.TryGetValue(model,out song)) {
            int k=Array.IndexOf(Keys,key);
            if (k>=0) { song.saved[k]=value; return song.written[k]; }
        }
        return value;
    }

    public void Release()
    {
        if (display) display.enabled = false;
        if (!ownsFace) return;
        faces.Remove(avatar);
        ownsFace = false;
        if (!avatar || avatar.Runtime == null) return;
        var expr = avatar.Runtime.Expression;
        for (int i = 0; i < Keys.Length; i++)
            if (Mathf.Abs(expr.GetWeight(Keys[i])-written[i])<.0001f) expr.SetWeight(Keys[i],saved[i]);
    }

    void OnDestroy()
    {
        Release();
        if (mesh) Destroy(mesh);
        if (glass) Destroy(glass);
    }
}
