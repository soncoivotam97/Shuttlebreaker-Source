using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Runtime GLB loader + real skeleton rig (ported from the Three.js v16 rig:
// 17 body bones + 4 hair bones, multi-bone skin weights, Laplacian smoothing).
public static class Glb
{
    // [name, parent, joint position in model space]  model: height 1, y in [-.5,.5], front +z
    public static readonly string[] BoneNames = {
        "hips","spine","chest","neck","head",
        "shL","elL","wrL","shR","elR","wrR",
        "thL","knL","ftL","thR","knR","ftR",
        "hair1","hair2","hairL","hairR" };
    static readonly int[] BoneParent = { -1,0,1,2,3, 2,5,6,2,8,9, 0,11,12,0,14,15, 4,17,4,4 };
    static readonly Vector3[] BonePos = {
        new Vector3(0,-.13f,0), new Vector3(0,-.03f,0), new Vector3(0,.05f,0),
        new Vector3(0,.145f,0), new Vector3(0,.19f,0),
        new Vector3(-.135f,.04f,0), new Vector3(-.16f,-.06f,.01f), new Vector3(-.17f,-.155f,.02f),
        new Vector3(.135f,.04f,0), new Vector3(.16f,-.06f,.01f), new Vector3(.17f,-.155f,.02f),
        new Vector3(-.062f,-.165f,0), new Vector3(-.068f,-.335f,0), new Vector3(-.068f,-.46f,.015f),
        new Vector3(.062f,-.165f,0), new Vector3(.068f,-.335f,0), new Vector3(.068f,-.46f,.015f),
        new Vector3(0,.34f,-.10f), new Vector3(0,.16f,-.16f),
        new Vector3(-.13f,.30f,-.04f), new Vector3(.13f,.30f,-.04f) };
    public const int NB = 21;
    public static int BI(string n) { return Array.IndexOf(BoneNames, n); }

    static float Smooth(float a, float b, float x)
    { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }
    static float Band(float y, float a, float b, float c, float d)
    { return Smooth(a, b, y) * Smooth(d, c, y); }
    static float Gauss(float y, float mu, float sig)
    { float t = (y - mu) / sig; return Mathf.Exp(-t * t); }

    public class ModelData
    {
        public Vector3[] pos; public Vector3[] nor; public Vector2[] uv; public int[] idx;
    }

    public static ModelData Parse(byte[] d)
    {
        int jsonLen = BitConverter.ToInt32(d, 12);
        string json = Encoding.UTF8.GetString(d, 20, jsonLen);
        int binOff = 20 + jsonLen + 8;
        // minimal JSON scraping for accessors/bufferViews of the single primitive
        var acc = ParseAccessors(json);
        var bvs = ParseBufferViews(json);
        // find attribute accessor indices
        int pAcc = FindAttr(json, "POSITION"),
            tAcc = FindAttr(json, "TEXCOORD_0"), iAcc = FindIndices(json);
        var md = new ModelData();
        md.pos = ReadVec3(d, binOff, acc, bvs, pAcc);
        // sharp TRELLIS models ship without NORMAL: compute smooth normals
        md.nor = json.Contains("\"NORMAL\"")
            ? ReadVec3(d, binOff, acc, bvs, FindAttr(json, "NORMAL"))
            : null;
        md.uv = ReadVec2(d, binOff, acc, bvs, tAcc);
        md.idx = ReadIndices(d, binOff, acc, bvs, iAcc);
        if (md.nor == null)
        {
            md.nor = new Vector3[md.pos.Length];
            for (int i = 0; i + 2 < md.idx.Length; i += 3)
            {
                int a = md.idx[i], b = md.idx[i + 1], c = md.idx[i + 2];
                var n = Vector3.Cross(md.pos[b] - md.pos[a], md.pos[c] - md.pos[a]);
                md.nor[a] += n; md.nor[b] += n; md.nor[c] += n;
            }
            for (int i = 0; i < md.nor.Length; i++)
                md.nor[i] = md.nor[i].sqrMagnitude > 1e-12f ? md.nor[i].normalized : Vector3.up;
        }
        return md;
    }


    static string ArraySegment(string j, string key)
    {
        int s = j.IndexOf("\"" + key + "\"");
        int open = j.IndexOf('[', s);
        int depth = 0;
        for (int i = open; i < j.Length; i++)
        {
            if (j[i] == '[') depth++;
            else if (j[i] == ']') { depth--; if (depth == 0) return j.Substring(open, i - open + 1); }
        }
        return "[]";
    }
    struct Acc { public int bv, off, comp, count; public string type; }
    struct BV { public int off, len, stride; }

    static List<Acc> ParseAccessors(string j)
    {
        var list = new List<Acc>();
        string seg = ArraySegment(j, "accessors");
        foreach (var part in SplitObjects(seg))
        {
            var a = new Acc();
            a.bv = GetInt(part, "bufferView"); a.off = GetInt(part, "byteOffset");
            a.comp = GetInt(part, "componentType"); a.count = GetInt(part, "count");
            a.type = GetStr(part, "type");
            list.Add(a);
        }
        return list;
    }
    static List<BV> ParseBufferViews(string j)
    {
        var list = new List<BV>();
        string seg = ArraySegment(j, "bufferViews");
        foreach (var part in SplitObjects(seg))
        {
            var b = new BV();
            b.off = GetInt(part, "byteOffset"); b.len = GetInt(part, "byteLength");
            b.stride = GetInt(part, "byteStride");
            list.Add(b);
        }
        return list;
    }
    static IEnumerable<string> SplitObjects(string seg)
    {
        int depth = 0, start = -1;
        for (int i = 0; i < seg.Length; i++)
        {
            if (seg[i] == '{') { if (depth == 0) start = i; depth++; }
            else if (seg[i] == '}') { depth--; if (depth == 0 && start >= 0) yield return seg.Substring(start, i - start + 1); }
        }
    }
    static int GetInt(string s, string key)
    {
        int i = s.IndexOf("\"" + key + "\""); if (i < 0) return 0;
        i = s.IndexOf(':', i) + 1;
        while (i < s.Length && (s[i] == ' ')) i++;
        int st = i; while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '-')) i++;
        return int.Parse(s.Substring(st, i - st));
    }
    static string GetStr(string s, string key)
    {
        int i = s.IndexOf("\"" + key + "\""); if (i < 0) return "";
        i = s.IndexOf('"', s.IndexOf(':', i) + 1) + 1;
        return s.Substring(i, s.IndexOf('"', i) - i);
    }
    static int FindAttr(string j, string name)
    {
        int i = j.IndexOf("\"" + name + "\"");
        i = j.IndexOf(':', i) + 1;
        while (j[i] == ' ') i++;
        int st = i; while (char.IsDigit(j[i])) i++;
        return int.Parse(j.Substring(st, i - st));
    }
    static int FindIndices(string j)
    {
        int i = j.IndexOf("\"indices\"");
        i = j.IndexOf(':', i) + 1;
        while (j[i] == ' ') i++;
        int st = i; while (char.IsDigit(j[i])) i++;
        return int.Parse(j.Substring(st, i - st));
    }
    static Vector3[] ReadVec3(byte[] d, int bin, List<Acc> acc, List<BV> bvs, int ai)
    {
        var a = acc[ai]; var bv = bvs[a.bv];
        int stride = bv.stride > 0 ? bv.stride : 12;
        var r = new Vector3[a.count];
        for (int i = 0; i < a.count; i++)
        {
            int o = bin + bv.off + a.off + i * stride;
            r[i] = new Vector3(BitConverter.ToSingle(d, o), BitConverter.ToSingle(d, o + 4), BitConverter.ToSingle(d, o + 8));
        }
        return r;
    }
    static Vector2[] ReadVec2(byte[] d, int bin, List<Acc> acc, List<BV> bvs, int ai)
    {
        var a = acc[ai]; var bv = bvs[a.bv];
        int stride = bv.stride > 0 ? bv.stride : 8;
        var r = new Vector2[a.count];
        for (int i = 0; i < a.count; i++)
        {
            int o = bin + bv.off + a.off + i * stride;
            r[i] = new Vector2(BitConverter.ToSingle(d, o), BitConverter.ToSingle(d, o + 4));
        }
        return r;
    }
    static int[] ReadIndices(byte[] d, int bin, List<Acc> acc, List<BV> bvs, int ai)
    {
        var a = acc[ai]; var bv = bvs[a.bv];
        var r = new int[a.count];
        int o0 = bin + bv.off + a.off;
        if (a.comp == 5125) for (int i = 0; i < a.count; i++) r[i] = BitConverter.ToInt32(d, o0 + i * 4);
        else if (a.comp == 5123) for (int i = 0; i < a.count; i++) r[i] = BitConverter.ToUInt16(d, o0 + i * 2);
        else for (int i = 0; i < a.count; i++) r[i] = d[o0 + i];
        return r;
    }

    // Skin weights in original model space (port of Three.js computeSkinWeights + hair)
    public static BoneWeight[] ComputeWeights(ModelData md, bool isRef)
    {
        int nv = md.pos.Length;
        var W = new float[nv * NB];
        for (int i = 0; i < nv; i++)
        {
            float x = md.pos[i].x, y = md.pos[i].y, z = md.pos[i].z, ax = Mathf.Abs(x);
            int w = i * NB; bool right = x >= 0;
            float armX = isRef ? Smooth(.125f, .175f, ax) : Smooth(.092f, .142f, ax);
            float armF = armX * Band(y, -.26f, -.18f, .075f, .12f) * Smooth(-.17f, -.07f, z);
            if (!isRef) armF *= Smooth(.30f, .245f, ax);
            float legF = Smooth(-.095f, -.165f, y) * Smooth(.235f, .17f, ax) * Smooth(-.19f, -.09f, z);
            if (y > -.25f && ax > .125f && z < .06f) legF *= .25f;
            float hairBack = Smooth(-.05f, -.16f, z);
            float headF = Smooth(.115f, .185f, y) * (1 - .6f * hairBack * Smooth(.22f, .10f, y));
            float torso = (1 - armF * .88f) * (1 - legF * .92f);
            W[w + 4] = headF * 2.2f * torso;
            W[w + 3] = Band(y, .06f, .12f, .17f, .23f) * .9f * torso;
            W[w + 2] = Band(y, -.015f, .035f, .10f, .16f) * 1.5f * torso;
            W[w + 1] = Band(y, -.14f, -.07f, .015f, .07f) * 1.5f * torso;
            W[w + 0] = (Band(y, -.26f, -.18f, -.045f, .015f) * 1.6f + .02f) * torso;
            if (armF > .001f)
            {
                int b0 = right ? 8 : 5; float a = armF * 2.4f;
                W[w + b0] += a * Gauss(y, .015f, .055f);
                W[w + b0 + 1] += a * Gauss(y, -.085f, .052f);
                W[w + b0 + 2] += a * Gauss(y, -.175f, .055f);
            }
            if (legF > .001f)
            {
                int b0 = right ? 14 : 11; float a = legF * 2.6f;
                W[w + b0] += a * Gauss(y, -.235f, .075f);
                W[w + b0 + 1] += a * Gauss(y, -.375f, .06f);
                W[w + b0 + 2] += a * Gauss(y, -.475f, .045f);
            }
            // hair bones: back/top hair region sways
            float hairF = Smooth(.16f, .30f, y) * Smooth(.02f, -.08f, z) + hairBack * Band(y, -.02f, .10f, .34f, .46f);
            if (hairF > .001f)
            {
                float a = Mathf.Min(hairF, 1.2f) * 1.5f * torso;
                W[w + 17] += a * Gauss(y, .34f, .10f);
                W[w + 18] += a * Gauss(y, .14f, .12f);
                W[w + (right ? 20 : 19)] += a * .45f * Smooth(.05f, .16f, ax);
                W[w + 4] *= .55f;
            }
        }
        // adjacency + Laplacian smoothing
        var adj = new List<int>[nv];
        for (int i = 0; i < nv; i++) adj[i] = new List<int>();
        for (int t = 0; t < md.idx.Length; t += 3)
            for (int e = 0; e < 3; e++)
            { int a = md.idx[t + e], b = md.idx[t + (e + 1) % 3]; adj[a].Add(b); adj[b].Add(a); }
        for (int i = 0; i < nv; i++)
        {
            float sum = 0; for (int b = 0; b < NB; b++) sum += W[i * NB + b];
            if (sum <= 0) { W[i * NB] = 1; sum = 1; }
            for (int b = 0; b < NB; b++) W[i * NB + b] /= sum;
        }
        for (int pass = 0; pass < 7; pass++)
        {
            var src = (float[])W.Clone();
            for (int i = 0; i < nv; i++)
            {
                if (adj[i].Count == 0) continue;
                for (int b = 0; b < NB; b++)
                {
                    float acc2 = 0; foreach (int j in adj[i]) acc2 += src[j * NB + b];
                    W[i * NB + b] = src[i * NB + b] * .55f + (acc2 / adj[i].Count) * .45f;
                }
            }
        }
        var result = new BoneWeight[nv];
        var order = new List<KeyValuePair<float, int>>();
        for (int i = 0; i < nv; i++)
        {
            order.Clear();
            for (int b = 0; b < NB; b++) if (W[i * NB + b] > .004f) order.Add(new KeyValuePair<float, int>(W[i * NB + b], b));
            order.Sort((p, q) => q.Key.CompareTo(p.Key));
            float sum = 0; for (int k = 0; k < Mathf.Min(4, order.Count); k++) sum += order[k].Key;
            var bw = new BoneWeight();
            if (sum <= 0) { bw.boneIndex0 = 0; bw.weight0 = 1; result[i] = bw; continue; }
            for (int k = 0; k < 4 && k < order.Count; k++)
            {
                float wt = order[k].Key / sum; int bi = order[k].Value;
                if (k == 0) { bw.boneIndex0 = bi; bw.weight0 = wt; }
                if (k == 1) { bw.boneIndex1 = bi; bw.weight1 = wt; }
                if (k == 2) { bw.boneIndex2 = bi; bw.weight2 = wt; }
                if (k == 3) { bw.boneIndex3 = bi; bw.weight3 = wt; }
            }
            result[i] = bw;
        }
        return result;
    }

    static readonly Dictionary<string, ModelData> cache = new Dictionary<string, ModelData>();
    static readonly Dictionary<string, BoneWeight[]> wcache = new Dictionary<string, BoneWeight[]>();
    public static void ClearCache() { cache.Clear(); wcache.Clear(); }

    // Build a skinned character. Root at feet, height = heightUnits, facing +Z.
    public static GameObject BuildCharacter(string modelName, Texture2D tex, float heightUnits,
        bool isRef, out Transform[] bones, Material matOverride = null)
    {
        try { return BuildCharacterInner(modelName, tex, heightUnits, isRef, out bones, matOverride); }
        catch (Exception e)
        {
            Debug.LogError("GLB BuildCharacter failed " + modelName + ": " + e.Message);
            cache.Remove(modelName); wcache.Remove(modelName);
            if (modelName != "char0")
            {
                try { return BuildCharacterInner("char0", tex, heightUnits, isRef, out bones, matOverride); }
                catch (Exception e2) { Debug.LogError("GLB fallback char0 failed: " + e2.Message); }
            }
            // Placeholder cuối: vẫn có root + đủ 21 xương để menu/lobby/trận
            // không chết vì model thiếu/hỏng (hot-data hoặc Resources).
            var root = new GameObject(modelName + "-placeholder");
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "mesh"; body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0, .5f, 0);
            body.transform.localScale = new Vector3(.42f, .5f, .42f);
            UnityEngine.Object.Destroy(body.GetComponent<Collider>());
            var sh = Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            var mat = matOverride != null ? matOverride : new Material(sh);
            if (matOverride == null && tex != null) mat.mainTexture = tex;
            body.GetComponent<Renderer>().sharedMaterial = mat;
            bones = new Transform[NB];
            for (int i = 0; i < NB; i++)
            {
                var bone = new GameObject(BoneNames[i]);
                bone.transform.SetParent(root.transform, false);
                bone.transform.localPosition = BonePos[i] + Vector3.up * .5f;
                bones[i] = bone.transform;
            }
            root.transform.localScale = Vector3.one * Mathf.Max(.01f, heightUnits);
            return root;
        }
    }
    static GameObject BuildCharacterInner(string modelName, Texture2D tex, float heightUnits,
        bool isRef, out Transform[] bones, Material matOverride = null)
    {
        if (string.IsNullOrEmpty(modelName)) throw new ArgumentException("modelName empty");
        if (!cache.ContainsKey(modelName) || cache[modelName] == null ||
            cache[modelName].pos == null || cache[modelName].pos.Length == 0)
        {
            var modelBytes = HotStore.LoadBytes("Models/" + modelName + ".bytes", "Models/" + modelName);
            if (modelBytes == null || modelBytes.Length < 32)
                throw new InvalidOperationException("missing model bytes " + modelName);
            Debug.Log("GLB parse start " + modelName); cache[modelName] = Parse(modelBytes); Debug.Log("GLB parsed " + modelName);
            var wb = HotStore.LoadBytes("Weights/" + modelName + ".bytes", "Weights/" + modelName);
            Debug.Log("GLB weights " + modelName + " null=" + (wb==null) + " len=" + (wb==null?-1:wb.Length) + " need=" + (cache[modelName].pos.Length*20));
            if (wb != null && wb.Length >= cache[modelName].pos.Length * 20)
            {
                var bw = new BoneWeight[cache[modelName].pos.Length];
                for (int i = 0; i < bw.Length; i++)
                {
                    int o = i * 20;
                    bw[i] = new BoneWeight
                    {
                        boneIndex0 = wb[o], weight0 = BitConverter.ToSingle(wb, o + 1),
                        boneIndex1 = wb[o + 5], weight1 = BitConverter.ToSingle(wb, o + 6),
                        boneIndex2 = wb[o + 10], weight2 = BitConverter.ToSingle(wb, o + 11),
                        boneIndex3 = wb[o + 15], weight3 = BitConverter.ToSingle(wb, o + 16)
                    };
                }
                wcache[modelName] = bw;
            }
            else wcache[modelName] = ComputeWeights(cache[modelName], isRef);
        }
        Debug.Log("GLB weights done " + modelName); var md = cache[modelName];
        var root = new GameObject(modelName);
        var meshGo = new GameObject("mesh");
        meshGo.transform.SetParent(root.transform, false);
        // vertices: model y[-.5,.5] -> [0,1], x mirrored for Unity handedness (front stays +z)
        int nv = md.pos.Length;
        var verts = new Vector3[nv]; var nors = new Vector3[nv]; var uvs = new Vector2[nv];
        for (int i = 0; i < nv; i++)
        {
            verts[i] = new Vector3(-md.pos[i].x, md.pos[i].y + .5f, md.pos[i].z);
            nors[i] = new Vector3(-md.nor[i].x, md.nor[i].y, md.nor[i].z);
            uvs[i] = new Vector2(md.uv[i].x, 1f - md.uv[i].y);
        }
        var tris = new int[md.idx.Length];
        for (int t = 0; t < md.idx.Length; t += 3)
        { tris[t] = md.idx[t]; tris[t + 1] = md.idx[t + 2]; tris[t + 2] = md.idx[t + 1]; }
        var mesh = new Mesh();
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = verts; mesh.normals = nors; mesh.uv = uvs; mesh.triangles = tris;
        mesh.boneWeights = wcache[modelName];
        mesh.bounds = new Bounds(new Vector3(0, .5f, 0), new Vector3(1.2f, 1.2f, 1.2f));
        // bones (converted space: x mirrored, y + .5)
        bones = new Transform[NB];
        for (int i = 0; i < NB; i++)
        {
            var b = new GameObject(BoneNames[i]);
            bones[i] = b.transform;
        }
        var bonePos = BonePos;
        for (int i = 0; i < NB; i++)
        {
            Vector3 p = new Vector3(-bonePos[i].x, bonePos[i].y + .5f, bonePos[i].z);
            int par = BoneParent[i];
            if (par >= 0)
            {
                bones[i].SetParent(bones[par], false);
                Vector3 pp = new Vector3(-bonePos[par].x, bonePos[par].y + .5f, bonePos[par].z);
                bones[i].localPosition = p - pp;
            }
            else
            {
                bones[i].SetParent(meshGo.transform, false);
                bones[i].localPosition = p;
            }
        }
        var bind = new Matrix4x4[NB];
        // bindposes computed after hierarchy placed (identity rotations)
        meshGo.transform.localScale = Vector3.one;
        root.transform.localScale = Vector3.one * heightUnits;
        // temporarily unscale for bindpose calc: use local matrices chain
        for (int i = 0; i < NB; i++)
        {
            // world matrix relative to meshGo (root scale excluded by using local chain)
            Matrix4x4 m = Matrix4x4.identity;
            Transform t = bones[i];
            var chain = new List<Transform>();
            while (t != null && t != meshGo.transform) { chain.Add(t); t = t.parent; }
            for (int k = chain.Count - 1; k >= 0; k--)
                m = m * Matrix4x4.TRS(chain[k].localPosition, chain[k].localRotation, chain[k].localScale);
            bind[i] = m.inverse;
        }
        Debug.Log("GLB bindposes " + modelName); mesh.bindposes = bind;
        var smr = meshGo.AddComponent<SkinnedMeshRenderer>();
        smr.sharedMesh = mesh;
        smr.bones = bones;
        smr.rootBone = bones[0];
        smr.updateWhenOffscreen = true;
        smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        smr.receiveShadows = true;
        if (matOverride != null) smr.sharedMaterial = matOverride;
        else
        {
            var mat = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            mat.mainTexture = tex;
            mat.SetFloat("_Glossiness", .32f);
            mat.SetFloat("_Metallic", 0f);
            smr.sharedMaterial = mat;
        }
        return root;
    }
}
