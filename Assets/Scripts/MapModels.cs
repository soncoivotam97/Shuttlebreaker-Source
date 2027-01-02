using System.Collections.Generic;
using UnityEngine;

// Model map 3D thật (mesh dựng hình riêng, không phải khối màu):
// nhà mái ngói/rơm, cầu cong, thuyền vỏ cong, cây tán lá, dừa cong,
// dãy lớp học, xe đạp, tháp cứu hộ, nhà phố neon, cabin gỗ, thông Noel...
// Texture vẽ riêng trong Resources/Textures/maps (gen_map_textures.py),
// hot-update ghi đè được qua HotStore.LoadTexture.
public static class MapModels
{
    static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
    public static Texture2D Tex(string name)
    {
        if (cache.TryGetValue(name, out var t) && t != null) return t;
        t = HotStore.LoadTexture("Textures/maps/" + name);
        if (t == null) t = Resources.Load<Texture2D>("Textures/maps/" + name);
        if (t != null) { t.wrapMode = TextureWrapMode.Repeat; t.anisoLevel = 16; t.filterMode = FilterMode.Trilinear; }
        cache[name] = t;
        return t;
    }
    static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();
    public static void ClearCaches()
    {
        // Material/texture map cũ có thể trỏ tới texture hot đã bị gỡ; bỏ
        // cache để RebuildMap nạp lại texture gốc/bundle mới sạch.
        foreach (var m in matCache.Values) if (m != null) Object.Destroy(m);
        matCache.Clear(); cache.Clear();
    }
    public static Material M(string tex, Color tint, float gloss = .18f, float sx = 1, float sy = 1)
    {
        string key = (tex ?? "-") + "|" + tint + "|" + gloss + "|" + sx + "|" + sy;
        if (matCache.TryGetValue(key, out var cached) && cached != null) return cached;
        var m = World.Mat(tint, gloss, tex != null ? Tex(tex) : null);
        m.mainTextureScale = new Vector2(sx, sy);
        if (tex != null)
        {
            var nrm = Resources.Load<Texture2D>("Textures/maps/" + tex + "_n");
            if (nrm != null)
            {
                nrm.wrapMode = TextureWrapMode.Repeat;
                m.SetTexture("_BumpMap", nrm);
                m.SetFloat("_BumpScale", tex == "water" ? .32f : .42f);
                m.EnableKeyword("_NORMALMAP");
            }
            m.SetFloat("_Metallic", tex == "water" ? .12f : tex == "asphalt" ? .05f : 0f);
        }
        matCache[key] = m;
        return m;
    }
    static Material Glow(Color c, float k = 1.6f)
    {
        string key = "glow|" + c + "|" + k;
        if (matCache.TryGetValue(key, out var cached) && cached != null) return cached;
        var m = World.Mat(c, .6f);
        m.SetColor("_EmissionColor", c * k); m.EnableKeyword("_EMISSION");
        matCache[key] = m;
        return m;
    }
    static Shader leafShader;
    static Material LeafCardMat(string card = "leaf-card")
    {
        if (matCache.TryGetValue("leafcard|" + card, out var cached) && cached != null) return cached;
        // Shader cutout riêng (Resources/Shaders/LeafCutout): clip() loại hẳn
        // pixel trong suốt. Standard _Mode=1 set lúc runtime bị strip variant
        // _ALPHATEST_ON trên POCO -> alpha bị bỏ qua, vùng trong suốt RGB đen
        // vẽ thành mảng đen thui (lỗi lá đen anh báo).
        if (leafShader == null)
            leafShader = Resources.Load<Shader>("Shaders/LeafCutout")
                ?? Shader.Find("DaCau/LeafCutout")
                ?? Shader.Find("Unlit/Transparent Cutout")
                ?? Shader.Find("Sprites/Default");
        var m = new Material(leafShader);
        m.mainTexture = Tex(card);
        m.color = Color.white;
        m.SetFloat("_Cutoff", .42f);
        m.renderQueue = 2450;
        matCache["leafcard|" + card] = m;
        return m;
    }

    // ---------- mesh helpers ----------
    static GameObject MeshGo(Transform parent, Vector3 pos, List<Vector3> v,
        List<int> tris, List<Vector2> uv, Material mat, Vector3 euler = default)
    {
        var g = new GameObject("mesh");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(euler);
        var mesh = new Mesh();
        mesh.vertices = v.ToArray(); mesh.uv = uv.ToArray();
        mesh.triangles = tris.ToArray(); mesh.RecalculateNormals(); mesh.RecalculateTangents();
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
        return g;
    }
    // mái nhà chóp (ridge chạy theo z), gốc ở mặt phẳng y=0
    static GameObject Prism(Transform p, Vector3 pos, float w, float h, float d,
        Material mat, float rotY = 0)
    {
        float x = w / 2, z = d / 2;
        var v = new List<Vector3> {
            new Vector3(-x,0,-z), new Vector3(x,0,-z), new Vector3(0,h,-z),
            new Vector3(-x,0,z),  new Vector3(x,0,z),  new Vector3(0,h,z) };
        var uv = new List<Vector2> {
            new Vector2(0,0), new Vector2(2,0), new Vector2(1,1),
            new Vector2(0,2), new Vector2(2,2), new Vector2(1,3) };
        var t = new List<int> { 0,2,1, 3,4,5, 0,3,5, 0,5,2, 1,2,5, 1,5,4, 0,1,4, 0,4,3 };
        return MeshGo(p, pos, v, t, uv, mat, new Vector3(0, rotY, 0));
    }
    // vật thể tròn xoay: đèn lồng, chum, đống rơm, ô, nón...
    static GameObject Lathe(Transform p, Vector3 pos, Vector2[] profile, Material mat,
        int seg = 18, Vector3 euler = default)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int i = 0; i < profile.Length; i++)
            for (int j = 0; j <= seg; j++)
            {
                float a = j / (float)seg * Mathf.PI * 2;
                v.Add(new Vector3(Mathf.Cos(a) * profile[i].x, profile[i].y, Mathf.Sin(a) * profile[i].x));
                uv.Add(new Vector2(j / (float)seg * 3, i / (float)(profile.Length - 1)));
            }
        for (int i = 0; i < profile.Length - 1; i++)
            for (int j = 0; j < seg; j++)
            {
                int a = i * (seg + 1) + j, b = a + seg + 1;
                t.Add(a); t.Add(b); t.Add(a + 1); t.Add(a + 1); t.Add(b); t.Add(b + 1);
            }
        return MeshGo(p, pos, v, t, uv, mat, euler);
    }
    static void CylBetween(Transform p, Vector3 a, Vector3 b, float r, Material mat)
    {
        var d = b - a; float len = d.magnitude;
        if (len < .001f) return;
        var g = World.Cyl(p, (a + b) / 2, r, len, mat);
        g.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
    }
    static void Tube(Transform p, List<Vector3> pts, float r, Material mat)
    {
        for (int i = 0; i < pts.Count - 1; i++) CylBetween(p, pts[i], pts[i + 1], r, mat);
    }
    static List<Vector3> Arc(Vector3 a, Vector3 b, float sag, int n = 10)
    {
        var pts = new List<Vector3>();
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            pts.Add(Vector3.Lerp(a, b, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * sag));
        }
        return pts;
    }
    static void Ring(Transform p, Vector3 pos, float r, float tube, Material mat, Vector3 euler)
    {
        var pts = new List<Vector3>();
        for (int i = 0; i <= 20; i++)
        {
            float a = i / 20f * Mathf.PI * 2;
            pts.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0));
        }
        var holder = new GameObject("ring"); holder.transform.SetParent(p, false);
        holder.transform.localPosition = pos; holder.transform.localRotation = Quaternion.Euler(euler);
        Tube(holder.transform, pts, tube, mat);
    }
    // vỏ thuyền cong theo mặt cắt
    static GameObject Hull(Transform p, Vector3 pos, float len, float wid, float dep,
        Material mat, float rotY = 0)
    {
        int sec = 9, ring = 7;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int i = 0; i < sec; i++)
        {
            float u = i / (float)(sec - 1);            // 0 đuôi -> 1 mũi
            float taper = Mathf.Sin(Mathf.Lerp(.18f, Mathf.PI * .94f, u));
            float lift = Mathf.Pow(Mathf.Abs(u - .45f) * 2, 2.2f) * dep * .9f;
            for (int j = 0; j < ring; j++)
            {
                float s = j / (float)(ring - 1) * 2 - 1;   // -1..1 ngang thuyền
                float y = -dep * (1 - s * s) + lift;
                v.Add(new Vector3((u - .5f) * len, y, s * wid * .5f * taper));
                uv.Add(new Vector2(u * 3, j / (float)(ring - 1)));
            }
        }
        for (int i = 0; i < sec - 1; i++)
            for (int j = 0; j < ring - 1; j++)
            {
                int a = i * ring + j, b = a + ring;
                t.Add(a); t.Add(a + 1); t.Add(b); t.Add(a + 1); t.Add(b + 1); t.Add(b);
            }
        var g = MeshGo(p, pos, v, t, uv, mat, new Vector3(0, rotY, 0));
        var hullMat = new Material(mat); hullMat.SetInt("_Cull", 0);
        g.GetComponent<MeshRenderer>().sharedMaterial = hullMat;
        return g;
    }
    // Tán lá ĐẶC 100% (khối cầu dẹt gộp 1 mesh, texture foliage):
    // KHÔNG dùng card alpha nữa — card trong suốt là nguồn mảng đen trên POCO
    // (alpha bị bỏ qua/strip variant -> vùng trong suốt RGB đen vẽ đen thui).
    // Khối đặc không có pixel trong suốt nên không thể đen kiểu đó.
    static void LeafCards(Transform p, Vector3 pos, float size, int n, System.Random rnd,
        string card = "leaf-card")
    {
        string tex = card == "leaf-card-red" ? "foliage-red" : "foliage";
        // lá màu trơn: texture cũ nhìn nhiễu
        // màu dịu để cầu và nhân vật nổi lên
        var mat = M(null, tex == "foliage-red" ? new Color(.80f, .46f, .34f) : new Color(.36f, .58f, .34f), .1f);
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        const int lon = 9, lat = 7;
        for (int i = 0; i < n; i++)
        {
            var c = pos + new Vector3(
                (float)(rnd.NextDouble() - .5) * size * .62f,
                (float)(rnd.NextDouble() - .5) * size * .42f,
                (float)(rnd.NextDouble() - .5) * size * .62f);
            float sc = size * (.34f + (float)rnd.NextDouble() * .3f);
            var rot = Quaternion.Euler((float)rnd.NextDouble() * 50 - 25,
                (float)rnd.NextDouble() * 180, (float)rnd.NextDouble() * 40 - 20);
            var scl = new Vector3(sc, sc * .72f, sc);
            int b = v.Count;
            for (int j = 0; j <= lat; j++)
            {
                float th = j / (float)lat * Mathf.PI;
                for (int k = 0; k <= lon; k++)
                {
                    float ph = k / (float)lon * Mathf.PI * 2;
                    var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph),
                                        Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    // gồ ghề nhẹ cho giống cụm lá, không trơn như bóng
                    float bump = 1f + .16f * Mathf.Sin(ph * 3 + i * 1.7f) * Mathf.Cos(th * 2 + i);
                    v.Add(c + rot * Vector3.Scale(d * bump, scl));
                    uv.Add(new Vector2(k / (float)lon * 2, j / (float)lat));
                }
            }
            for (int j = 0; j < lat; j++)
                for (int k = 0; k < lon; k++)
                {
                    int a = b + j * (lon + 1) + k, bb = a + lon + 1;
                    t.Add(a); t.Add(bb); t.Add(a + 1);
                    t.Add(a + 1); t.Add(bb); t.Add(bb + 1);
                }
        }
        var g = MeshGo(p, Vector3.zero, v, t, uv, mat);
        g.name = "leafblobs";
        g.GetComponent<MeshRenderer>().shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // ---------- props ----------
    static void Tree(Transform p, Vector3 pos, float sc, string foliage,
        System.Random rnd, bool sway = true)
    {
        sc *= .72f; pos.x *= 1.18f; // cây gọn, lùi xa sân
        var tree = new GameObject("tree"); tree.transform.SetParent(p, false);
        tree.transform.localPosition = pos; tree.transform.localScale = Vector3.one * sc;
        var bark = M("bark", Color.white, .15f, 1, 2);
        CylBetween(tree.transform, new Vector3(0, 0, 0), new Vector3(.12f, 1.5f, .05f), .15f, bark);
        CylBetween(tree.transform, new Vector3(.08f, 1.1f, 0), new Vector3(-.65f, 1.95f, .2f), .07f, bark);
        CylBetween(tree.transform, new Vector3(.1f, 1.3f, 0), new Vector3(.75f, 2.1f, -.15f), .07f, bark);
        CylBetween(tree.transform, new Vector3(.12f, 1.5f, .05f), new Vector3(.15f, 2.35f, .1f), .06f, bark);
        var canopy = new GameObject("canopy"); canopy.transform.SetParent(tree.transform, false);
        canopy.transform.localPosition = new Vector3(0, 2.35f, 0);
        var leaf = M(foliage, new Color(.98f, 1.05f, .92f), .12f, 2, 2);
        World.Sphere(canopy.transform, Vector3.zero, new Vector3(1.65f, 1.3f, 1.65f), leaf);
        World.Sphere(canopy.transform, new Vector3(.62f, .3f, .2f), new Vector3(1.1f, .9f, 1.1f), leaf);
        World.Sphere(canopy.transform, new Vector3(-.6f, .26f, -.16f), new Vector3(1.05f, .85f, 1.05f), leaf);
        string card = foliage == "foliage-red" ? "leaf-card-red" : "leaf-card";
        LeafCards(canopy.transform, Vector3.zero, 2.6f, 9, rnd, card);
        if (sway) World.swayTrees.Add(canopy.transform);
    }
    static void Pine(Transform p, Vector3 pos, float sc, bool snowCap, bool decorated,
        System.Random rnd)
    {
        var pine = new GameObject("pine"); pine.transform.SetParent(p, false);
        pine.transform.localPosition = pos; pine.transform.localScale = Vector3.one * sc;
        World.Cyl(pine.transform, new Vector3(0, .35f, 0), .11f, .7f,
            M("wood-dark", new Color(.7f, .55f, .42f), .15f));
        var leaf = M("pine", Color.white, .12f, 3, 2);
        var snow = M("snow", Color.white, .3f, 2, 1);
        float[] rs = { 1.05f, .84f, .62f, .4f };
        for (int i = 0; i < 4; i++)
        {
            float y = .55f + i * .62f;
            World.Cone(pine.transform, new Vector3(0, y, 0), rs[i], 1.05f, leaf);
            if (snowCap)
                World.Cone(pine.transform, new Vector3(0, y + .34f, 0), rs[i] * .72f, .62f, snow);
        }
        if (decorated)
        {
            var cols = new[] { Color.red, new Color(1f, .8f, .25f), new Color(.3f, .8f, 1f),
                               new Color(1f, .45f, .75f), new Color(.45f, 1f, .55f) };
            for (int i = 0; i < 42; i++)
            {
                float t = (float)rnd.NextDouble();
                float a = t * Mathf.PI * 7 + (float)rnd.NextDouble();
                float r = Mathf.Lerp(1.0f, .22f, t);
                var o = World.Sphere(pine.transform,
                    new Vector3(Mathf.Cos(a) * r, .75f + t * 2.5f, Mathf.Sin(a) * r),
                    Vector3.one * .11f, Glow(cols[i % cols.Length], 1.5f));
                o.GetComponent<Renderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var star = World.Sphere(pine.transform, new Vector3(0, 3.62f, 0),
                new Vector3(.3f, .3f, .08f), Glow(new Color(1f, .85f, .3f), 2.2f));
            star.transform.localRotation = Quaternion.Euler(0, 0, 45);
        }
    }
    static void Palm(Transform p, Vector3 pos, float sc, float lean, System.Random rnd)
    {
        sc *= .85f; pos.x *= 1.12f;
        var palm = new GameObject("palm"); palm.transform.SetParent(p, false);
        palm.transform.localPosition = pos; palm.transform.localScale = Vector3.one * sc;
        var bark = M("bark", Color.white, .2f, 1, 3);
        var pts = new List<Vector3>();
        for (int i = 0; i <= 6; i++)
        {
            float t = i / 6f;
            pts.Add(new Vector3(lean * t * t * 1.1f, t * 3.1f, 0));
        }
        Tube(palm.transform, pts, .13f, bark);
        var top = pts[pts.Count - 1];
        World.Sphere(palm.transform, top + new Vector3(.14f, -.12f, .1f),
            Vector3.one * .3f, M(null, new Color(.45f, .62f, .3f), .3f));
        World.Sphere(palm.transform, top + new Vector3(-.1f, -.16f, -.08f),
            Vector3.one * .26f, M(null, new Color(.4f, .58f, .28f), .3f));
        var leaf = M("foliage", new Color(.9f, 1.05f, .85f), .15f, 2, 1);
        for (int i = 0; i < 8; i++)
        {
            float a = i / 8f * Mathf.PI * 2 + .4f;
            var frond = new List<Vector3>();
            for (int k = 0; k <= 5; k++)
            {
                float t = k / 5f;
                frond.Add(top + new Vector3(Mathf.Cos(a) * t * 1.9f,
                    .55f * Mathf.Sin(t * Mathf.PI * .8f) - t * t * .85f,
                    Mathf.Sin(a) * t * 1.9f));
            }
            Tube(palm.transform, frond, .045f, leaf);
            LeafCards(palm.transform, frond[3], 1.5f, 1, rnd);
        }
    }
    static void Bench(Transform p, Vector3 pos, float rotY, Material mat)
    {
        var b = new GameObject("bench"); b.transform.SetParent(p, false);
        b.transform.localPosition = pos; b.transform.localRotation = Quaternion.Euler(0, rotY, 0);
        for (int i = 0; i < 3; i++)
            World.Box(b.transform, new Vector3(0, .44f, -.16f + i * .16f),
                new Vector3(1.7f, .06f, .13f), mat);
        for (int i = 0; i < 2; i++)
        {
            var back = World.Box(b.transform, new Vector3(0, .72f + i * .24f, -.3f - i * .05f),
                new Vector3(1.7f, .14f, .05f), mat);
            back.transform.localRotation = Quaternion.Euler(-12, 0, 0);
        }
        foreach (float sx in new[] { -.72f, .72f })
        {
            World.Box(b.transform, new Vector3(sx, .22f, .14f), new Vector3(.08f, .44f, .08f), mat);
            World.Box(b.transform, new Vector3(sx, .34f, -.3f), new Vector3(.08f, .68f, .08f), mat);
            World.Box(b.transform, new Vector3(sx, .62f, -.02f), new Vector3(.07f, .05f, .55f), mat);
        }
    }
    static void Lantern(Transform p, Vector3 pos, float h = 2.3f)
    {
        var post = M("wood-dark", new Color(.65f, .5f, .38f), .2f);
        World.Cyl(p, pos + new Vector3(0, h / 2, 0), .05f, h, post);
        CylBetween(p, pos + new Vector3(0, h, 0), pos + new Vector3(.55f, h, 0), .035f, post);
        var lamp = Lathe(p, pos + new Vector3(.55f, h - .62f, 0),
            new[] { new Vector2(.02f, 0), new Vector2(.17f, .1f), new Vector2(.23f, .3f),
                    new Vector2(.17f, .5f), new Vector2(.02f, .6f) },
            Glow(new Color(1f, .58f, .22f), 1.35f));
        lamp.GetComponent<Renderer>().shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
        World.Cone(p, pos + new Vector3(.55f, h - .04f, 0), .2f, .14f, post);
    }
    static void House(Transform p, Vector3 pos, float w, float h, float d,
        string wallTex, string roofTex, float rotY, bool warmWindows)
    {
        var house = new GameObject("house"); house.transform.SetParent(p, false);
        house.transform.localPosition = pos; house.transform.localRotation = Quaternion.Euler(0, rotY, 0);
        World.Box(house.transform, new Vector3(0, h / 2, 0), new Vector3(w, h, d),
            M(wallTex, Color.white, .15f, 2, 1));
        Prism(house.transform, new Vector3(0, h, 0), w * 1.22f, h * .52f, d * 1.18f,
            M(roofTex, Color.white, .2f, 3, 2), 90);
        var win = warmWindows ? Glow(new Color(1f, .78f, .45f), 1.25f)
                              : M(null, new Color(.55f, .78f, .95f), .7f);
        int n = Mathf.Max(2, Mathf.RoundToInt(w / 1.1f));
        for (int i = 0; i < n; i++)
        {
            float x = -w / 2 + (i + .5f) * w / n;
            if (i == n / 2)
                World.Box(house.transform, new Vector3(x, h * .32f, d / 2 + .03f),
                    new Vector3(.62f, h * .64f, .06f), M("wood-dark", Color.white, .25f));
            else
                World.Box(house.transform, new Vector3(x, h * .58f, d / 2 + .03f),
                    new Vector3(.58f, .72f, .06f), win);
        }
        World.Box(house.transform, new Vector3(0, .09f, d / 2 + .42f),
            new Vector3(w * .7f, .18f, .8f), M("stone", Color.white, .3f, 2, 1));
    }
    static void Fence(Transform p, int ti)
    {
        var wood = M("wood", Color.white, .2f, 2, 1);
        var dark = M("wood-dark", Color.white, .2f, 2, 1);
        for (int s = -1; s <= 1; s += 2)
        {
            if (ti == 2) // rope fence beach
            {
                Vector3 prev = default; bool first = true;
                for (float z = -5.4f; z <= 5.41f; z += 1.35f)
                {
                    var postPos = new Vector3(s * 3.65f, 0, z);
                    World.Cyl(p, postPos + new Vector3(0, .42f, 0), .075f, .84f, dark);
                    World.Sphere(p, postPos + new Vector3(0, .86f, 0),
                        Vector3.one * .17f, dark);
                    var top = postPos + new Vector3(0, .74f, 0);
                    if (!first) Tube(p, Arc(prev, top, .16f), .028f,
                        M(null, new Color(.85f, .72f, .52f), .35f));
                    prev = top; first = false;
                }
            }
            else if (ti == 3) // neon barriers with light strip
            {
                for (float z = -5.2f; z <= 5.21f; z += 1.75f)
                {
                    World.Box(p, new Vector3(s * 3.65f, .3f, z), new Vector3(.34f, .6f, 1.6f),
                        M("asphalt", new Color(1.02f, 1.02f, 1.18f), .4f));
                    var strip = World.Box(p, new Vector3(s * 3.46f, .52f, z),
                        new Vector3(.03f, .07f, 1.5f), Glow(new Color(.2f, .9f, 1f), 1.9f));
                    strip.GetComponent<Renderer>().shadowCastingMode =
                        UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else
            {
                var mat = ti == 1 ? M(null, new Color(.18f, .5f, .42f), .55f) : wood;
                for (float z = -5.4f; z <= 5.41f; z += 1.08f)
                {
                    World.Box(p, new Vector3(s * 3.65f, .42f, z), new Vector3(.1f, .84f, .1f), mat);
                    World.Sphere(p, new Vector3(s * 3.65f, .88f, z), Vector3.one * .13f, mat);
                }
                World.Box(p, new Vector3(s * 3.65f, .68f, 0), new Vector3(.06f, .1f, 10.9f), mat);
                World.Box(p, new Vector3(s * 3.65f, .34f, 0), new Vector3(.06f, .1f, 10.9f), mat);
                if (ti == 4) // snow on rails + garland lights
                {
                    World.Box(p, new Vector3(s * 3.65f, .76f, 0), new Vector3(.14f, .07f, 10.9f),
                        M("snow", Color.white, .35f, 6, 1));
                    var cols = new[] { Color.red, new Color(1f, .8f, .3f), new Color(.4f, 1f, .6f) };
                    for (int i = 0; i < 22; i++)
                    {
                        float z = -5.2f + i * .5f;
                        var o = World.Sphere(p, new Vector3(s * 3.56f, .6f - Mathf.Sin(i * 1.4f) * .07f, z),
                            Vector3.one * .075f, Glow(cols[i % 3], 1.7f));
                        o.GetComponent<Renderer>().shadowCastingMode =
                            UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
            }
            if (ti != 3)
                foreach (float bz in new[] { -2.7f }) // một ghế mỗi bên cho thoáng
                    Bench(p, new Vector3(s * 3.28f, 0, bz), s > 0 ? -90 : 90,
                        ti == 1 ? M(null, new Color(.2f, .55f, .45f), .4f) : wood);
        }
    }
    static void Backdrop(Transform p, int ti)
    {
        // phông xa vẽ (núi/sông/biển/thành phố) trên mặt cong, model 3D ở trước
        var tex = Tex("backdrop" + ti);
        if (tex == null) return;
        int seg = 40; float R = 34f, h = 7f;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float a = Mathf.Lerp(-.80f, .80f, i / (float)seg);
            float x = Mathf.Sin(a) * R, z = -Mathf.Cos(a) * R + 18f;
            v.Add(new Vector3(x, -.6f, z)); uv.Add(new Vector2(i / (float)seg, 0));
            v.Add(new Vector3(x, h, z)); uv.Add(new Vector2(i / (float)seg, 1));
        }
        for (int i = 0; i < seg; i++)
        {
            int a = i * 2;
            t.Add(a); t.Add(a + 2); t.Add(a + 1); t.Add(a + 1); t.Add(a + 2); t.Add(a + 3); // mặt phông quay về camera
        }
        var mat = new Material(Shader.Find("Unlit/Texture")); // đặc 100%, không alpha
        tex.wrapMode = TextureWrapMode.Clamp;
        mat.mainTexture = tex;
        mat.color = Color.white;
        mat.SetInt("_Cull", 0);
        var g = MeshGo(p, Vector3.zero, v, t, uv, mat);
        g.name = "paintedBackdrop";
        g.GetComponent<MeshRenderer>().shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
        g.GetComponent<MeshRenderer>().receiveShadows = false;
    }
    static GameObject RockMesh(Transform p, Vector3 pos, float s, Material mat,
        System.Random rnd)
    {
        int lon = 11, lat = 7;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        float ph1 = (float)rnd.NextDouble() * 9, ph2 = (float)rnd.NextDouble() * 9;
        for (int j = 0; j <= lat; j++)
        {
            float th = j / (float)lat * Mathf.PI;
            for (int i = 0; i <= lon; i++)
            {
                float ph = i / (float)lon * Mathf.PI * 2;
                float r = s * (0.78f + .22f * Mathf.Sin(ph * 3 + ph1) *
                               Mathf.Cos(th * 2 + ph2) + .1f * Mathf.Sin(ph * 5 + th * 4));
                v.Add(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph) * r * 1.25f,
                                  Mathf.Cos(th) * r * .68f,
                                  Mathf.Sin(th) * Mathf.Sin(ph) * r));
                uv.Add(new Vector2(i / (float)lon * 2, j / (float)lat));
            }
        }
        for (int j = 0; j < lat; j++)
            for (int i = 0; i < lon; i++)
            {
                int a = j * (lon + 1) + i, b = a + lon + 1;
                t.Add(a); t.Add(b); t.Add(a + 1); t.Add(a + 1); t.Add(b); t.Add(b + 1);
            }
        var g = MeshGo(p, pos, v, t, uv, mat,
            new Vector3(0, (float)rnd.NextDouble() * 180, 0));
        g.name = "rock";
        return g;
    }
    static void Rocks(Transform p, System.Random rnd, int n, bool snow)
    {
        var stone = M("stone", Color.white, .3f, 1.5f, 1.5f);
        n = (n + 1) / 3;
        for (int i = 0; i < n; i++)
        {
            float side = rnd.NextDouble() < .5 ? -1 : 1;
            float x = side * (5.0f + (float)rnd.NextDouble() * 3.0f);
            float z = -6.8f + (float)rnd.NextDouble() * 13.5f;
            float s = .35f + (float)rnd.NextDouble() * .75f;
            RockMesh(p, new Vector3(x, s * .3f, z), s, stone, rnd);
            if (snow)
                World.Sphere(p, new Vector3(x, s * .58f, z),
                    new Vector3(s * 1.1f, s * .3f, s * .85f), M("snow", Color.white, .35f));
        }
    }
    static void FlowerBeds(Transform p, System.Random rnd, int n)
    {
        var leaf = M("foliage", Color.white, .15f, 2, 1);
        var cols = new[] { new Color(1f, .45f, .62f), new Color(1f, .85f, .3f),
                           Color.white, new Color(.78f, .5f, 1f), new Color(1f, .55f, .3f) };
        n = (n + 2) / 3;
        for (int i = 0; i < n; i++)
        {
            float side = rnd.NextDouble() < .5 ? -1 : 1;
            float x = side * (4.8f + (float)rnd.NextDouble() * 3.2f);
            float z = -6.6f + (float)rnd.NextDouble() * 13.2f;
            float s = .45f + (float)rnd.NextDouble() * .55f;
            World.Sphere(p, new Vector3(x, s * .3f, z), new Vector3(s * 1.25f, s * .62f, s), leaf);
            LeafCards(p, new Vector3(x, s * .48f, z), s * 1.9f, 6, rnd);
            for (int k = 0; k < 7; k++)
            {
                var f = World.Sphere(p, new Vector3(
                    x + (float)(rnd.NextDouble() - .5) * s * 1.3f, s * .62f,
                    z + (float)(rnd.NextDouble() - .5) * s),
                    Vector3.one * .1f, M(null, cols[rnd.Next(cols.Length)], .35f));
                f.GetComponent<Renderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }

    // ---------- từng map ----------
    static void River(Transform p, System.Random rnd)
    {
        // sông + ruộng lúa + bờ
        var water = M("water", Color.white, .85f, 7, 3);
        World.waterMat = water;
        var river = World.Box(p, new Vector3(0, -.03f, -12.4f), new Vector3(48, .06f, 8.8f), water);
        river.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var rice = M("grass", new Color(1.15f, 1.1f, .75f), .2f, 5, 5);
        foreach (float rx in new[] { -9.5f, 9.5f })
        {
            World.Box(p, new Vector3(rx, .02f, -7.6f), new Vector3(9.5f, .07f, 3.6f), rice);
            for (int i = 0; i < 4; i++)
                World.Box(p, new Vector3(rx - 3.6f + i * 2.4f, .07f, -7.6f),
                    new Vector3(.16f, .05f, 3.6f), M("dirt", Color.white, .2f, 1, 4));
        }
        // cầu gỗ cong qua sông
        var wood = M("wood", Color.white, .25f, 2, 1);
        var dark = M("wood-dark", Color.white, .25f);
        var railL = new List<Vector3>(); var railR = new List<Vector3>();
        for (int i = 0; i <= 12; i++)
        {
            float t = i / 12f, x = Mathf.Lerp(2.2f, 10.6f, t);
            float y = .3f + Mathf.Sin(t * Mathf.PI) * 1.15f;
            var plank = World.Box(p, new Vector3(x, y, -11.6f), new Vector3(.78f, .09f, 1.5f), wood);
            plank.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Cos(t * Mathf.PI) * 19f);
            railL.Add(new Vector3(x, y + .62f, -12.28f));
            railR.Add(new Vector3(x, y + .62f, -10.92f));
            if (i % 2 == 0)
            {
                World.Cyl(p, new Vector3(x, y + .3f, -12.28f), .04f, .66f, dark);
                World.Cyl(p, new Vector3(x, y + .3f, -10.92f), .04f, .66f, dark);
            }
        }
        Tube(p, railL, .045f, M(null, new Color(.72f, .3f, .22f), .35f));
        Tube(p, railR, .045f, M(null, new Color(.72f, .3f, .22f), .35f));
        foreach (float px in new[] { 3.4f, 6.4f, 9.4f })
            World.Cyl(p, new Vector3(px, .1f, -11.6f), .14f, 1.4f, dark);
        // thuyền nan có mui
        foreach (var bp in new[] { new Vector3(-4.6f, .16f, -10.6f), new Vector3(5.6f, .16f, -13.4f),
                                   new Vector3(-9.8f, .16f, -13.8f) })
        {
            var boat = new GameObject("boat"); boat.transform.SetParent(p, false);
            boat.transform.localPosition = bp;
            boat.transform.localRotation = Quaternion.Euler(0, (float)rnd.NextDouble() * 24 - 12, 0);
            Hull(boat.transform, new Vector3(0, .34f, 0), 3.1f, 1.05f, .42f,
                M("wood-dark", new Color(1.1f, .9f, .75f), .3f, 2, 1));
            World.Box(boat.transform, new Vector3(0, .36f, 0), new Vector3(2.2f, .07f, .72f), wood);
            var canopy = Lathe(boat.transform, new Vector3(-.25f, .42f, 0),
                new[] { new Vector2(.52f, 0), new Vector2(.5f, .3f), new Vector2(.34f, .52f),
                        new Vector2(.05f, .62f) },
                M("thatch", Color.white, .2f, 3, 1), 14, new Vector3(0, 0, 90));
            canopy.transform.localScale = new Vector3(1.5f, 1, 1);
            CylBetween(boat.transform, new Vector3(1.15f, .4f, .2f),
                new Vector3(1.85f, -.15f, .75f), .035f, dark);
            World.boats.Add(boat.transform);
        }
        // nhà mái rơm + mái ngói xa
        House(p, new Vector3(-9.6f, 0, -8.6f), 3.6f, 1.9f, 2.6f, "thatch", "thatch", 14, true);
        House(p, new Vector3(11.4f, 0, -8.2f), 3.4f, 1.8f, 2.5f, "wood", "thatch", -16, true);
        House(p, new Vector3(-13.5f, 0, -12.5f), 4.2f, 2.1f, 3f, "facade-school", "roof-tile", 8, false);
        // đống rơm, xe bò, chum
        foreach (var hp in new[] { new Vector3(-5.7f, 0, 2.2f), new Vector3(6.1f, 0, -2.2f) })
        {
            Lathe(p, hp, new[] { new Vector2(1.05f, 0), new Vector2(.92f, .55f),
                new Vector2(.55f, 1.25f), new Vector2(.16f, 1.75f), new Vector2(.02f, 1.9f) },
                M("thatch", Color.white, .15f, 4, 2), 20);
            World.Cyl(p, hp + new Vector3(0, 2.0f, 0), .035f, .55f, dark);
        }
        var cart = new GameObject("cart"); cart.transform.SetParent(p, false);
        cart.transform.localPosition = new Vector3(-6.3f, 0, -3.4f);
        cart.transform.localRotation = Quaternion.Euler(0, 24, 0);
        World.Box(cart.transform, new Vector3(0, .78f, 0), new Vector3(1.9f, .5f, 1.05f), wood);
        foreach (float sz in new[] { -.58f, .58f })
        {
            Ring(cart.transform, new Vector3(-.45f, .55f, sz), .55f, .06f, dark, Vector3.zero);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI / 4;
                CylBetween(cart.transform, new Vector3(-.45f, .55f, sz),
                    new Vector3(-.45f + Mathf.Cos(a) * .52f, .55f + Mathf.Sin(a) * .52f, sz), .03f, dark);
            }
        }
        CylBetween(cart.transform, new Vector3(.8f, .7f, -.3f), new Vector3(1.9f, .25f, -.45f), .045f, dark);
        CylBetween(cart.transform, new Vector3(.8f, .7f, .3f), new Vector3(1.9f, .25f, .45f), .045f, dark);
        foreach (var pp in new[] { new Vector3(-4.5f, 0, -4.6f), new Vector3(4.6f, 0, 3.9f),
                                   new Vector3(-4.4f, 0, 4.8f) })
            Lathe(p, pp, new[] { new Vector2(.2f, 0), new Vector2(.34f, .22f),
                new Vector2(.3f, .48f), new Vector2(.19f, .62f), new Vector2(.23f, .7f) },
                M("stone", new Color(1.25f, .72f, .55f), .35f, 2, 1), 16);
        // tre + cây + đèn lồng + sen
        foreach (float bx in new[] { -7.4f, 7.6f, -9.2f, 9.4f })
            for (int i = 0; i < 4; i++)
            {
                float x = bx + (float)rnd.NextDouble() * 1.3f - .65f;
                float z = -5.6f + (float)rnd.NextDouble() * 4.6f;
                float h = 3.4f + (float)rnd.NextDouble() * 1.7f;
                var stalk = M(null, new Color(.34f, .66f, .34f), .4f);
                World.Cyl(p, new Vector3(x, h / 2, z), .045f, h, stalk);
                for (int r = 1; r < 5; r++)
                    World.Cyl(p, new Vector3(x, h * r / 5f, z), .058f, .05f,
                        M(null, new Color(.5f, .78f, .42f), .4f));
                LeafCards(p, new Vector3(x, h + .25f, z), 1.35f, 2, rnd);
            }
        Tree(p, new Vector3(-6.2f, 0, 5.6f), 1.25f, "foliage", rnd);
        Tree(p, new Vector3(6.6f, 0, 5.9f), 1.1f, "foliage", rnd);
        Tree(p, new Vector3(-8.8f, 0, -1.5f), 1.35f, "foliage", rnd);
        Tree(p, new Vector3(9.0f, 0, .8f), 1.2f, "foliage", rnd);
        foreach (var lp in new[] { new Vector3(-4.4f, 0, -5.9f), new Vector3(4.4f, 0, -5.9f),
                                   new Vector3(-4.4f, 0, 5.9f), new Vector3(4.4f, 0, 5.9f) })
            Lantern(p, lp);
        var lotus = M("foliage", Color.white, .35f);
        for (int i = 0; i < 26; i++)
        {
            float x = -12f + (float)rnd.NextDouble() * 24f;
            float z = -9.4f - (float)rnd.NextDouble() * 5.6f;
            World.Cyl(p, new Vector3(x, .05f, z), .24f + (float)rnd.NextDouble() * .24f, .035f, lotus);
            if (i % 4 == 0)
                World.Sphere(p, new Vector3(x, .2f, z), new Vector3(.18f, .24f, .18f),
                    M(null, new Color(1f, .58f, .74f), .4f));
        }
        FlowerBeds(p, rnd, 12); Rocks(p, rnd, 8, false);
    }
    static void School(Transform p, System.Random rnd)
    {
        // dãy lớp học 2 tầng mái ngói
        var block = new GameObject("school"); block.transform.SetParent(p, false);
        block.transform.localPosition = new Vector3(1.2f, 0, -11.8f);
        World.Box(block.transform, new Vector3(0, 2.7f, 0), new Vector3(19f, 5.4f, 2.6f),
            M("facade-school", Color.white, .18f, 2.4f, 1));
        Prism(block.transform, new Vector3(0, 5.4f, 0), 20.2f, 1.7f, 3.6f,
            M("roof-tile", Color.white, .25f, 7, 2), 90);
        World.Box(block.transform, new Vector3(0, .32f, 1.45f), new Vector3(19f, .64f, .3f),
            M("stone", new Color(1.1f, .95f, .85f), .3f, 8, 1));
        for (int i = 0; i < 7; i++)
            World.Box(block.transform, new Vector3(-7.8f + i * 2.6f, .16f, 1.95f),
                new Vector3(1.5f, .32f, .7f), M("stone", Color.white, .3f, 2, 1));
        // cột cờ + cờ đỏ sao vàng + bục
        World.Cyl(p, new Vector3(-5.9f, .18f, -7.6f), 1.25f, .36f, M("stone", Color.white, .3f, 3, 1));
        World.Cyl(p, new Vector3(-5.9f, .45f, -7.6f), .9f, .3f, M("stone", Color.white, .3f, 3, 1));
        World.Cyl(p, new Vector3(-5.9f, 3.6f, -7.6f), .05f, 6.6f,
            M(null, new Color(.82f, .85f, .88f), .65f));
        var flagPts = new List<Vector3>();
        var fv = new List<Vector3>(); var fuv = new List<Vector2>(); var ft = new List<int>();
        for (int i = 0; i <= 8; i++)
        {
            float t = i / 8f;
            float wave = Mathf.Sin(t * 5.2f) * .13f * t;
            fv.Add(new Vector3(t * 1.7f, .95f, wave)); fuv.Add(new Vector2(t, 1));
            fv.Add(new Vector3(t * 1.7f, 0, wave)); fuv.Add(new Vector2(t, 0));
        }
        for (int i = 0; i < 8; i++)
        {
            int a = i * 2;
            ft.Add(a); ft.Add(a + 2); ft.Add(a + 1); ft.Add(a + 1); ft.Add(a + 2); ft.Add(a + 3);
        }
        var flagMat = M(null, new Color(.88f, .13f, .13f), .35f);
        flagMat.SetInt("_Cull", 0);
        MeshGo(p, new Vector3(-5.85f, 5.75f, -7.6f), fv, ft, fuv, flagMat);
        var star = World.Sphere(p, new Vector3(-5.0f, 6.22f, -7.52f),
            new Vector3(.4f, .4f, .06f), Glow(new Color(1f, .85f, .22f), .8f));
        star.transform.localRotation = Quaternion.Euler(0, 0, 45);
        // cây phượng đỏ + cây xanh
        Tree(p, new Vector3(-7.6f, 0, 3.4f), 1.45f, "foliage-red", rnd);
        Tree(p, new Vector3(7.8f, 0, -3.2f), 1.3f, "foliage-red", rnd);
        Tree(p, new Vector3(-8.6f, 0, -4.8f), 1.15f, "foliage", rnd);
        Tree(p, new Vector3(9.2f, 0, 3.8f), 1.25f, "foliage", rnd);
        Tree(p, new Vector3(-3.4f, 0, -8.3f), .95f, "foliage-red", rnd);
        // rổ bóng rổ
        var hoop = new GameObject("hoop"); hoop.transform.SetParent(p, false);
        hoop.transform.localPosition = new Vector3(6.4f, 0, -5.2f);
        hoop.transform.localRotation = Quaternion.Euler(0, -24, 0);
        World.Cyl(hoop.transform, new Vector3(0, 1.9f, 0), .08f, 3.8f,
            M(null, new Color(.2f, .55f, .45f), .5f));
        World.Box(hoop.transform, new Vector3(0, .25f, -.25f), new Vector3(.7f, .5f, .9f),
            M("stone", Color.white, .3f));
        World.Box(hoop.transform, new Vector3(0, 3.85f, .18f), new Vector3(1.55f, 1.05f, .07f),
            M(null, Color.white, .4f));
        World.Box(hoop.transform, new Vector3(0, 3.78f, .23f), new Vector3(.62f, .48f, .03f),
            M(null, new Color(.9f, .3f, .2f), .4f));
        Ring(hoop.transform, new Vector3(0, 3.42f, .58f), .25f, .028f,
            M(null, new Color(.92f, .42f, .18f), .5f), new Vector3(90, 0, 0));
        for (int i = 0; i < 6; i++)
        {
            float a = i / 6f * Mathf.PI * 2;
            CylBetween(hoop.transform,
                new Vector3(Mathf.Cos(a) * .24f, 3.42f, .58f + Mathf.Sin(a) * .24f),
                new Vector3(Mathf.Cos(a + .5f) * .13f, 3.05f, .58f + Mathf.Sin(a + .5f) * .13f),
                .012f, M(null, Color.white, .4f));
        }
        // nhà xe + xe đạp
        var shelter = new GameObject("bikes"); shelter.transform.SetParent(p, false);
        shelter.transform.localPosition = new Vector3(9.4f, 0, -1.6f);
        shelter.transform.localRotation = Quaternion.Euler(0, 90, 0);
        var roof = World.Box(shelter.transform, new Vector3(0, 2.15f, 0),
            new Vector3(5.6f, .09f, 1.7f), M("stone", new Color(.75f, .95f, .9f), .45f, 5, 1));
        roof.transform.localRotation = Quaternion.Euler(7, 0, 0);
        foreach (float px in new[] { -2.6f, 0f, 2.6f })
            World.Cyl(shelter.transform, new Vector3(px, 1.05f, -.65f), .05f, 2.1f,
                M(null, new Color(.18f, .5f, .42f), .55f));
        var bikeCols = new[] { new Color(.25f, .55f, .9f), new Color(.9f, .45f, .65f),
                               new Color(.3f, .75f, .6f), new Color(.95f, .7f, .3f) };
        for (int i = 0; i < 4; i++)
            Bike(shelter.transform, new Vector3(-2f + i * 1.35f, 0, .15f), bikeCols[i]);
        FlowerBeds(p, rnd, 14); Rocks(p, rnd, 5, false);
        foreach (var lp in new[] { new Vector3(-4.5f, 0, -6.4f), new Vector3(4.5f, 0, -6.4f) })
        {
            World.Cyl(p, lp + new Vector3(0, 1.7f, 0), .05f, 3.4f,
                M(null, new Color(.45f, .5f, .58f), .6f));
            World.Box(p, lp + new Vector3(0, 3.45f, 0), new Vector3(.75f, .14f, .3f),
                Glow(new Color(1f, .95f, .82f), .9f));
        }
    }
    static void Bike(Transform p, Vector3 pos, Color col)
    {
        var bike = new GameObject("bike"); bike.transform.SetParent(p, false);
        bike.transform.localPosition = pos;
        var frame = M(null, col, .55f);
        var tire = M(null, new Color(.16f, .16f, .2f), .3f);
        foreach (float wx in new[] { -.42f, .42f })
        {
            Ring(bike.transform, new Vector3(wx, .34f, 0), .34f, .028f, tire, Vector3.zero);
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI / 3;
                CylBetween(bike.transform, new Vector3(wx, .34f, 0),
                    new Vector3(wx + Mathf.Cos(a) * .32f, .34f + Mathf.Sin(a) * .32f, 0),
                    .01f, M(null, new Color(.8f, .82f, .85f), .6f));
            }
        }
        CylBetween(bike.transform, new Vector3(-.42f, .34f, 0), new Vector3(-.08f, .82f, 0), .03f, frame);
        CylBetween(bike.transform, new Vector3(-.08f, .82f, 0), new Vector3(.34f, .78f, 0), .03f, frame);
        CylBetween(bike.transform, new Vector3(.34f, .78f, 0), new Vector3(.42f, .34f, 0), .03f, frame);
        CylBetween(bike.transform, new Vector3(-.42f, .34f, 0), new Vector3(.02f, .38f, 0), .03f, frame);
        CylBetween(bike.transform, new Vector3(.02f, .38f, 0), new Vector3(-.08f, .82f, 0), .03f, frame);
        World.Box(bike.transform, new Vector3(-.12f, .9f, 0), new Vector3(.3f, .06f, .16f),
            M("wood-dark", Color.white, .35f));
        CylBetween(bike.transform, new Vector3(.34f, .78f, -.2f), new Vector3(.34f, .86f, .2f), .025f, frame);
        World.Box(bike.transform, new Vector3(.52f, .68f, 0), new Vector3(.26f, .3f, .34f),
            M("thatch", Color.white, .3f, 2, 1));
    }
    static void Beach(Transform p, System.Random rnd)
    {
        var sea = M("water", new Color(.85f, 1.05f, 1.1f), .9f, 9, 4);
        World.waterMat = sea;
        var ocean = World.Box(p, new Vector3(0, -.04f, -13.6f), new Vector3(52, .07f, 11.5f), sea);
        ocean.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // sóng bọt cong
        for (int row = 0; row < 3; row++)
        {
            var pts = new List<Vector3>();
            for (int i = 0; i <= 28; i++)
            {
                float x = -17f + i * 1.22f;
                pts.Add(new Vector3(x, .05f, -8.35f - row * 1.05f + Mathf.Sin(i * .85f + row) * .3f));
            }
            Tube(p, pts, .075f - row * .015f, M(null, new Color(1, 1, 1, .95f), .5f));
        }
        // thuyền buồm + thuyền gỗ
        foreach (var sp in new[] { new Vector3(-6.8f, .1f, -14.6f), new Vector3(4.9f, .1f, -15.8f),
                                   new Vector3(10.5f, .1f, -12.8f) })
        {
            var sail = new GameObject("sailboat"); sail.transform.SetParent(p, false);
            sail.transform.localPosition = sp;
            sail.transform.localRotation = Quaternion.Euler(0, (float)rnd.NextDouble() * 30 - 15, 0);
            Hull(sail.transform, new Vector3(0, .32f, 0), 2.6f, .85f, .38f,
                M("wood", new Color(1.15f, 1.05f, .95f), .35f, 2, 1));
            World.Cyl(sail.transform, new Vector3(0, 1.55f, 0), .04f, 2.9f,
                M("wood-dark", Color.white, .3f));
            var sv = new List<Vector3> { new Vector3(.08f, .55f, 0), new Vector3(.08f, 2.85f, 0),
                                         new Vector3(1.25f, .6f, 0) };
            var suv = new List<Vector2> { new Vector2(0,0), new Vector2(0,1), new Vector2(1,0) };
            var sailMat = M("umbrella-red", Color.white, .3f, 1, 1); sailMat.SetInt("_Cull", 0);
            MeshGo(sail.transform, Vector3.zero, sv, new List<int>{0,1,2, 0,2,1}, suv, sailMat);
            var sv2 = new List<Vector3> { new Vector3(-.08f, .6f, 0), new Vector3(-.08f, 2.5f, 0),
                                          new Vector3(-.95f, .65f, 0) };
            var sailMat2 = M(null, Color.white, .3f); sailMat2.SetInt("_Cull", 0);
            MeshGo(sail.transform, Vector3.zero, sv2, new List<int>{0,1,2, 0,2,1}, suv, sailMat2);
            World.boats.Add(sail.transform);
        }
        // dừa, ô, ghế tắm
        Palm(p, new Vector3(-6.4f, 0, 3.6f), 1.25f, .8f, rnd);
        Palm(p, new Vector3(6.8f, 0, 4.4f), 1.15f, -.8f, rnd);
        Palm(p, new Vector3(-8.2f, 0, -4.6f), 1.35f, .7f, rnd);
        Palm(p, new Vector3(8.6f, 0, -5.4f), 1.2f, -.7f, rnd);
        foreach (var up in new[] { new Vector3(-5.1f, 0, -1.8f), new Vector3(5.3f, 0, .6f),
                                   new Vector3(-5.4f, 0, 2.4f), new Vector3(5.6f, 0, -3.6f) })
        {
            bool red = up.x < 0;
            World.Cyl(p, up + new Vector3(0, .95f, 0), .04f, 1.9f, M("wood", Color.white, .3f));
            Lathe(p, up + new Vector3(0, 1.72f, 0),
                new[] { new Vector2(1.25f, 0), new Vector2(1.05f, .22f),
                        new Vector2(.62f, .42f), new Vector2(.08f, .56f) },
                M(red ? "umbrella-red" : "umbrella-teal", Color.white, .3f, 2, 1), 24);
            DeckChair(p, up + new Vector3(up.x < 0 ? -.85f : .85f, 0, .75f),
                up.x < 0 ? 55 : -55, red ? "umbrella-teal" : "umbrella-red");
            DeckChair(p, up + new Vector3(up.x < 0 ? .55f : -.55f, 0, 1.15f),
                up.x < 0 ? 80 : -80, red ? "umbrella-red" : "umbrella-teal");
        }
        // tháp cứu hộ
        var tower = new GameObject("lifeguard"); tower.transform.SetParent(p, false);
        tower.transform.localPosition = new Vector3(8.9f, 0, -7.4f);
        tower.transform.localRotation = Quaternion.Euler(0, -18, 0);
        var tw = M("wood", new Color(1.15f, 1.05f, .95f), .3f, 2, 1);
        foreach (float sx in new[] { -.75f, .75f }) foreach (float sz in new[] { -.6f, .6f })
            CylBetween(tower.transform, new Vector3(sx * 1.25f, 0, sz * 1.25f),
                new Vector3(sx, 2.3f, sz), .07f, tw);
        World.Box(tower.transform, new Vector3(0, 2.38f, 0), new Vector3(2.1f, .14f, 1.7f), tw);
        World.Box(tower.transform, new Vector3(0, 3.05f, -.25f), new Vector3(1.7f, 1.25f, 1.15f),
            M(null, Color.white, .35f));
        World.Box(tower.transform, new Vector3(0, 3.2f, .35f), new Vector3(1.3f, .7f, .06f),
            M(null, new Color(.55f, .8f, .95f), .7f));
        Prism(tower.transform, new Vector3(0, 3.68f, -.25f), 2.2f, .75f, 1.7f,
            M("umbrella-red", Color.white, .3f, 2, 1), 90);
        for (int i = 0; i < 6; i++)
            World.Cyl(tower.transform, new Vector3(-.95f + i * .38f, 2.85f, .8f), .03f, .85f, tw);
        World.Box(tower.transform, new Vector3(0, 3.28f, .8f), new Vector3(2.05f, .06f, .06f), tw);
        Ring(tower.transform, new Vector3(-1.05f, 2.9f, .55f), .34f, .11f,
            M("umbrella-red", Color.white, .4f, 3, 1), new Vector3(0, 20, 0));
        World.Cyl(tower.transform, new Vector3(0, 4.75f, -.25f), .03f, 1.1f, tw);
        World.Box(tower.transform, new Vector3(.32f, 5.12f, -.25f), new Vector3(.62f, .36f, .03f),
            M(null, new Color(.9f, .22f, .22f), .35f));
        // vỏ sò, sao biển, bóng
        for (int i = 0; i < 26; i++)
        {
            float side = rnd.NextDouble() < .5 ? -1 : 1;
            float x = side * (4.1f + (float)rnd.NextDouble() * 3.4f);
            float z = -6.4f + (float)rnd.NextDouble() * 12.6f;
            if (i % 5 == 0)
            {
                var star = World.Cone(p, new Vector3(x, .02f, z), .22f, .09f,
                    M(null, new Color(1f, .62f, .38f), .4f));
                star.transform.localScale = new Vector3(1, 1, .55f);
            }
            else
                World.Sphere(p, new Vector3(x, .05f, z), new Vector3(.2f, .09f, .16f),
                    M(null, rnd.NextDouble() < .5 ? new Color(1f, .85f, .82f)
                                                  : new Color(1f, .95f, .88f), .45f));
        }
        var ball = World.Sphere(p, new Vector3(-4.7f, .34f, 5.6f), Vector3.one * .68f,
            M("umbrella-teal", Color.white, .45f, 2, 1));
        ball.transform.localRotation = Quaternion.Euler(0, 0, 90);
        FlowerBeds(p, rnd, 8); Rocks(p, rnd, 7, false);
    }
    static void DeckChair(Transform p, Vector3 pos, float rotY, string tex)
    {
        var c = new GameObject("deckchair"); c.transform.SetParent(p, false);
        c.transform.localPosition = pos; c.transform.localRotation = Quaternion.Euler(0, rotY, 0);
        var fabric = M(tex, Color.white, .35f, 1, 1);
        var seat = World.Box(c.transform, new Vector3(0, .32f, .18f), new Vector3(.62f, .05f, .85f), fabric);
        seat.transform.localRotation = Quaternion.Euler(9, 0, 0);
        var back = World.Box(c.transform, new Vector3(0, .68f, -.42f), new Vector3(.62f, .85f, .05f), fabric);
        back.transform.localRotation = Quaternion.Euler(-32, 0, 0);
        var wood = M("wood", Color.white, .3f);
        foreach (float sx in new[] { -.3f, .3f })
        {
            CylBetween(c.transform, new Vector3(sx, 0, .55f), new Vector3(sx, .42f, -.1f), .03f, wood);
            CylBetween(c.transform, new Vector3(sx, 0, -.55f), new Vector3(sx, 1.0f, -.62f), .03f, wood);
        }
    }
    static void Neon(Transform p, System.Random rnd)
    {
        var cols = new[] { new Color(1f, .28f, .72f), new Color(.22f, .92f, 1f),
                           new Color(.68f, .42f, 1f), new Color(1f, .8f, .28f) };
        // nhà cao tầng hai bên + sau
        for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 4; i++)
            {
                float z = -8.5f + i * 4.6f;
                float h = 6.5f + (float)rnd.NextDouble() * 4.5f;
                var b = World.Box(p, new Vector3(s * 9.3f, h / 2, z),
                    new Vector3(4.6f, h, 4.1f), M("facade-neon", Color.white, .35f, 1, h / 5f));
                b.GetComponent<Renderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                // ban công + viền neon dọc
                for (int f = 0; f < 3; f++)
                    World.Box(p, new Vector3(s * 6.9f, 2.2f + f * 2.3f, z),
                        new Vector3(.5f, .12f, 3.2f), M("asphalt", new Color(1.05f, 1.05f, 1.22f), .4f));
                var edge = World.Box(p, new Vector3(s * 6.98f, h / 2, z - 1.95f),
                    new Vector3(.07f, h, .07f), Glow(cols[(i + (s > 0 ? 1 : 0)) % 4], 2.0f));
                edge.GetComponent<Renderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        for (int i = 0; i < 5; i++)
        {
            float x = -11f + i * 5.5f; float h = 5.5f + (float)rnd.NextDouble() * 5f;
            World.Box(p, new Vector3(x, h / 2, -14.5f), new Vector3(4.4f, h, 3.4f),
                M("facade-neon", Color.white, .35f, 1, h / 5f));
        }
        // biển neon hình sóng / tim / trăng
        NeonWave(p, new Vector3(-6.85f, 3.4f, -2.2f), cols[0], 90);
        NeonWave(p, new Vector3(6.85f, 3.9f, 1.8f), cols[1], -90);
        var moonPts = new List<Vector3>();
        for (int i = 0; i <= 20; i++)
        {
            float a = Mathf.Lerp(-2.25f, 2.25f, i / 20f);
            moonPts.Add(new Vector3(-6.85f, 5.6f + Mathf.Sin(a) * 1.05f, -6.4f + Mathf.Cos(a) * 1.05f));
        }
        Tube(p, moonPts, .05f, Glow(cols[1], 2.2f));
        var heartPts = new List<Vector3>();
        for (int i = 0; i <= 28; i++)
        {
            float t = i / 28f * Mathf.PI * 2;
            float hx = 16 * Mathf.Pow(Mathf.Sin(t), 3);
            float hy = 13 * Mathf.Cos(t) - 5 * Mathf.Cos(2 * t) - 2 * Mathf.Cos(3 * t) - Mathf.Cos(4 * t);
            heartPts.Add(new Vector3(6.85f, 5.9f + hy * .055f, -5.2f + hx * .055f));
        }
        Tube(p, heartPts, .045f, Glow(cols[0], 2.2f));
        // quầy ăn vỉa hè + đèn dây + ghế nhựa + xe máy
        foreach (var sp in new[] { new Vector3(-5.9f, 0, 2.8f), new Vector3(5.9f, 0, -1.6f),
                                   new Vector3(-5.9f, 0, -4.9f), new Vector3(5.9f, 0, 4.6f) })
        {
            var stall = new GameObject("stall"); stall.transform.SetParent(p, false);
            stall.transform.localPosition = sp;
            stall.transform.localRotation = Quaternion.Euler(0, sp.x < 0 ? 90 : -90, 0);
            World.Box(stall.transform, new Vector3(0, .55f, 0), new Vector3(2.3f, 1.1f, 1.0f),
                M("wood", Color.white, .3f, 2, 1));
            World.Box(stall.transform, new Vector3(0, 1.14f, 0), new Vector3(2.4f, .07f, 1.15f),
                M("stone", Color.white, .4f, 3, 1));
            Prism(stall.transform, new Vector3(0, 1.95f, 0), 2.7f, .5f, 1.5f,
                M(sp.x < 0 ? "umbrella-teal" : "umbrella-red", Color.white, .35f, 2, 1), 90);
            foreach (float sx in new[] { -1.15f, 1.15f })
                World.Cyl(stall.transform, new Vector3(sx, 1.0f, .62f), .04f, 2.0f,
                    M("wood-dark", Color.white, .3f));
            for (int i = 0; i < 6; i++)
            {
                var bulb = World.Sphere(stall.transform,
                    new Vector3(-1.15f + i * .46f, 1.82f - Mathf.Sin(i / 5f * Mathf.PI) * .14f, .72f),
                    Vector3.one * .13f, Glow(new Color(1f, .82f, .45f), 2.0f));
                bulb.GetComponent<Renderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            for (int i = 0; i < 3; i++)
                World.Box(stall.transform, new Vector3(-.8f + i * .8f, .24f, 1.05f),
                    new Vector3(.42f, .48f, .42f),
                    M(null, cols[i % 4] * .85f, .4f));
        }
        Scooter(p, new Vector3(-5.2f, 0, -.6f), 78, new Color(.85f, .25f, .3f));
        Scooter(p, new Vector3(5.3f, 0, 2.9f), -102, new Color(.25f, .75f, .8f));
        // đèn đường + dây đèn giăng qua sân sau
        foreach (int s in new[] { -1, 1 })
            for (int i = 0; i < 3; i++)
            {
                float z = -4.6f + i * 4.6f;
                World.Cyl(p, new Vector3(s * 4.35f, 1.6f, z), .05f, 3.2f,
                    M(null, new Color(.35f, .4f, .52f), .55f));
                var lamp = World.Sphere(p, new Vector3(s * 4.35f, 3.3f, z),
                    Vector3.one * .3f, Glow(new Color(1f, .85f, .55f), 2.0f));
                lamp.GetComponent<Renderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        for (int row = 0; row < 2; row++)
        {
            float z = -6.6f + row * 1.4f;
            var pts = Arc(new Vector3(-6.6f, 4.3f, z), new Vector3(6.6f, 4.3f, z), .8f, 22);
            Tube(p, pts, .018f, M(null, new Color(.2f, .2f, .3f), .4f));
            for (int i = 1; i < pts.Count - 1; i += 2)
            {
                var bulb = World.Sphere(p, pts[i] + Vector3.down * .12f,
                    Vector3.one * .13f, Glow(new Color(1f, .8f, .45f), 2.1f));
                bulb.GetComponent<Renderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        Tree(p, new Vector3(-5.6f, 0, 6.2f), 1.05f, "foliage", rnd);
        Tree(p, new Vector3(5.8f, 0, -6.6f), 1.0f, "foliage", rnd);
        FlowerBeds(p, rnd, 8);
    }
    static void NeonWave(Transform p, Vector3 pos, Color col, float rotY)
    {
        var holder = new GameObject("neon"); holder.transform.SetParent(p, false);
        holder.transform.localPosition = pos; holder.transform.localRotation = Quaternion.Euler(0, rotY, 0);
        for (int row = 0; row < 2; row++)
        {
            var pts = new List<Vector3>();
            for (int i = 0; i <= 24; i++)
            {
                float x = -1.15f + i * .096f;
                pts.Add(new Vector3(x, row * .42f + Mathf.Sin(i * .9f + row * 1.6f) * .17f, 0));
            }
            Tube(holder.transform, pts, .04f, Glow(col, 2.2f));
        }
    }
    static void Scooter(Transform p, Vector3 pos, float rotY, Color col)
    {
        var sc = new GameObject("scooter"); sc.transform.SetParent(p, false);
        sc.transform.localPosition = pos; sc.transform.localRotation = Quaternion.Euler(0, rotY, 0);
        var body = M(null, col, .55f);
        foreach (float wx in new[] { -.52f, .52f })
            Ring(sc.transform, new Vector3(wx, .27f, 0), .27f, .075f,
                M(null, new Color(.14f, .14f, .18f), .3f), Vector3.zero);
        var deck = World.Sphere(sc.transform, new Vector3(0, .42f, 0),
            new Vector3(1.25f, .42f, .42f), body);
        World.Sphere(sc.transform, new Vector3(-.42f, .72f, 0), new Vector3(.72f, .4f, .44f), body);
        World.Box(sc.transform, new Vector3(-.38f, .95f, 0), new Vector3(.78f, .14f, .4f),
            M(null, new Color(.16f, .16f, .2f), .4f));
        CylBetween(sc.transform, new Vector3(.48f, .4f, 0), new Vector3(.62f, 1.05f, 0), .05f, body);
        CylBetween(sc.transform, new Vector3(.62f, 1.08f, -.3f), new Vector3(.62f, 1.08f, .3f), .035f,
            M(null, new Color(.7f, .72f, .78f), .6f));
        World.Sphere(sc.transform, new Vector3(.66f, .92f, 0), Vector3.one * .2f,
            Glow(new Color(1f, .92f, .7f), 1.6f));
    }
    static void Snow(Transform p, System.Random rnd)
    {
        // hồ băng + núi tuyết
        var ice = M("water", new Color(1.35f, 1.45f, 1.55f), .95f, 6, 3);
        World.waterMat = ice;
        var lake = World.Cyl(p, new Vector3(3.5f, .015f, -12.2f), 5.2f, .05f, ice);
        lake.transform.localScale = new Vector3(17f, .025f, 6.4f);
        lake.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        for (int i = 0; i < 7; i++)
        {
            float x = -14f + i * 4.7f, h = 4.6f + (float)rnd.NextDouble() * 3.4f;
            World.Cone(p, new Vector3(x, 0, -19.5f - (i % 2) * 2.2f), 3.6f, h,
                M("stone", new Color(1.15f, 1.22f, 1.38f), .25f, 3, 2));
            World.Cone(p, new Vector3(x, h * .58f, -19.5f - (i % 2) * 2.2f), 1.55f, h * .44f,
                M("snow", Color.white, .35f, 2, 1));
        }
        // cabin gỗ mái tuyết, ống khói khói
        var cabin = new GameObject("cabin"); cabin.transform.SetParent(p, false);
        cabin.transform.localPosition = new Vector3(-7.9f, 0, -8.4f);
        cabin.transform.localRotation = Quaternion.Euler(0, 18, 0);
        World.Box(cabin.transform, new Vector3(0, 1.25f, 0), new Vector3(4.4f, 2.5f, 3.4f),
            M("cabin-log", Color.white, .2f, 2.5f, 1.4f));
        Prism(cabin.transform, new Vector3(0, 2.5f, 0), 5.3f, 1.7f, 4.2f,
            M("wood-dark", Color.white, .25f, 3, 2), 90);
        Prism(cabin.transform, new Vector3(0, 2.78f, 0), 5.45f, 1.62f, 4.35f,
            M("snow", Color.white, .35f, 4, 2), 90);
        var winWarm = Glow(new Color(1f, .76f, .42f), 1.5f);
        foreach (float wx in new[] { -1.45f, 1.45f })
        {
            World.Box(cabin.transform, new Vector3(wx, 1.45f, 1.73f), new Vector3(.85f, .95f, .07f), winWarm);
            World.Box(cabin.transform, new Vector3(wx, 1.45f, 1.78f), new Vector3(.07f, .95f, .04f),
                M("wood-dark", Color.white, .3f));
            World.Box(cabin.transform, new Vector3(wx, 1.45f, 1.78f), new Vector3(.85f, .07f, .04f),
                M("wood-dark", Color.white, .3f));
        }
        World.Box(cabin.transform, new Vector3(0, .95f, 1.73f), new Vector3(.95f, 1.9f, .08f),
            M("wood-dark", Color.white, .3f));
        Ring(cabin.transform, new Vector3(0, 1.62f, 1.82f), .3f, .09f,
            M("pine", Color.white, .3f, 3, 1), Vector3.zero);
        World.Sphere(cabin.transform, new Vector3(0, 1.34f, 1.86f), Vector3.one * .16f,
            Glow(Color.red, 1.2f));
        World.Box(cabin.transform, new Vector3(1.35f, 3.9f, -.7f), new Vector3(.55f, 1.5f, .55f),
            M("stone", Color.white, .3f, 1, 2));
        for (int i = 0; i < 5; i++)
        {
            var puff = World.Sphere(cabin.transform,
                new Vector3(1.35f + i * .22f, 4.85f + i * .5f, -.7f),
                Vector3.one * (.42f + i * .17f),
                M(null, new Color(1, 1, 1, .82f), .1f));
            puff.GetComponent<Renderer>().shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        World.Box(cabin.transform, new Vector3(0, .14f, 2.25f), new Vector3(3.4f, .28f, 1.1f),
            M("wood", Color.white, .3f, 3, 1));
        // thông Noel lớn + rừng thông
        Pine(p, new Vector3(-6.6f, 0, 2.6f), 1.55f, true, true, rnd);
        Pine(p, new Vector3(6.9f, 0, 5.4f), 1.15f, true, true, rnd);
        foreach (var pp in new[] { new Vector3(-9.4f, 0, -3.4f), new Vector3(9.6f, 0, -4.2f),
                                   new Vector3(-9.8f, 0, 4.6f), new Vector3(10.2f, 0, 1.8f),
                                   new Vector3(-5.4f, 0, -7.8f), new Vector3(6.2f, 0, -8.0f),
                                   new Vector3(-12.5f, 0, -8.5f), new Vector3(13f, 0, -9f) })
            Pine(p, pp, 1.15f + (float)rnd.NextDouble() * .8f, true, false, rnd);
        // người tuyết
        var sm = new GameObject("snowman"); sm.transform.SetParent(p, false);
        sm.transform.localPosition = new Vector3(-5.2f, 0, -3.9f);
        var snowMat = M("snow", Color.white, .4f, 2, 1);
        World.Sphere(sm.transform, new Vector3(0, .52f, 0), Vector3.one * 1.15f, snowMat);
        World.Sphere(sm.transform, new Vector3(0, 1.38f, 0), Vector3.one * .82f, snowMat);
        World.Sphere(sm.transform, new Vector3(0, 2.02f, 0), Vector3.one * .56f, snowMat);
        foreach (float ex in new[] { -.12f, .12f })
            World.Sphere(sm.transform, new Vector3(ex, 2.12f, .25f), Vector3.one * .07f,
                M(null, new Color(.1f, .1f, .14f), .4f));
        var nose = World.Cone(sm.transform, new Vector3(0, 1.98f, .3f), .07f, .42f,
            M(null, new Color(1f, .55f, .2f), .4f));
        nose.transform.localRotation = Quaternion.Euler(90, 0, 0);
        World.Cyl(sm.transform, new Vector3(0, 2.36f, 0), .34f, .07f,
            M(null, new Color(.14f, .14f, .2f), .4f));
        World.Cyl(sm.transform, new Vector3(0, 2.58f, 0), .24f, .42f,
            M(null, new Color(.14f, .14f, .2f), .4f));
        World.Cyl(sm.transform, new Vector3(0, 1.72f, 0), .34f, .2f,
            M("umbrella-red", Color.white, .4f, 3, 1));
        foreach (int sd in new[] { -1, 1 })
            CylBetween(sm.transform, new Vector3(sd * .34f, 1.5f, 0),
                new Vector3(sd * .95f, 1.95f, 0), .035f, M("wood-dark", Color.white, .3f));
        // hộp quà + kẹo gậy + đèn
        foreach (var gp in new[] { new Vector3(-5.5f, 0, 4.9f), new Vector3(5.6f, 0, -5.1f),
                                   new Vector3(-4.6f, 0, -6.1f), new Vector3(4.8f, 0, 6.2f) })
        {
            World.Box(p, gp + new Vector3(0, .3f, 0), new Vector3(.62f, .6f, .62f),
                M("umbrella-red", Color.white, .4f, 2, 1));
            World.Box(p, gp + new Vector3(0, .62f, 0), new Vector3(.68f, .1f, .68f),
                M(null, new Color(.78f, .16f, .2f), .4f));
            World.Box(p, gp + new Vector3(0, .34f, 0), new Vector3(.14f, .66f, .66f),
                Glow(new Color(1f, .82f, .35f), .7f));
            World.Box(p, gp + new Vector3(0, .34f, 0), new Vector3(.66f, .66f, .14f),
                Glow(new Color(1f, .82f, .35f), .7f));
        }
        foreach (var cp in new[] { new Vector3(-4.35f, 0, -5.9f), new Vector3(4.35f, 0, -5.9f),
                                   new Vector3(-4.35f, 0, 5.9f), new Vector3(4.35f, 0, 5.9f) })
        {
            World.Cyl(p, cp + new Vector3(0, .75f, 0), .09f, 1.5f,
                M("umbrella-red", Color.white, .45f, 3, 2));
            var hook = new List<Vector3>();
            for (int i = 0; i <= 10; i++)
            {
                float a = i / 10f * Mathf.PI;
                hook.Add(cp + new Vector3(Mathf.Sin(a) * .3f, 1.5f + Mathf.Cos(a) * .0f +
                    Mathf.Sin(a) * .3f, 0) + new Vector3(0, (1 - Mathf.Cos(a)) * .0f, 0));
            }
            // móc cong đơn giản phía trên
            var hook2 = new List<Vector3>();
            for (int i = 0; i <= 10; i++)
            {
                float a = i / 10f * Mathf.PI;
                hook2.Add(cp + new Vector3(.3f - Mathf.Cos(a) * .3f, 1.5f + Mathf.Sin(a) * .3f, 0));
            }
            Tube(p, hook2, .085f, M("umbrella-red", Color.white, .45f, 3, 1));
            Lantern(p, cp + new Vector3(cp.x < 0 ? -.55f : .55f, 0, 0), 2.0f);
        }
        // thuyền trên hồ băng + cầu gỗ nhỏ
        Hull(p, new Vector3(7.8f, .3f, -11.2f), 2.7f, .95f, .4f,
            M("wood-dark", Color.white, .3f, 2, 1), 18);
        Rocks(p, rnd, 10, true);
    }


    // ---------- địa hình + chi tiết mặt đất (v1.5.2) ----------
    static float TerrainH(float x, float z, int ti)
    {
        float dx = Mathf.Max(Mathf.Abs(x) - 4.4f, 0f);
        float dz = Mathf.Max(Mathf.Abs(z) - 6.1f, 0f);
        float d = Mathf.Sqrt(dx * dx + dz * dz);
        float k = Mathf.Clamp01(d / 4.5f); k = k * k * (3 - 2 * k);
        float n = Mathf.Sin(x * .55f + ti * 2.1f) * .5f + Mathf.Sin(z * .7f - x * .3f) * .35f
                + Mathf.Sin((x + z) * 1.7f) * .15f;
        float h = k * (.16f + .3f * (n * .5f + .5f));
        if (z < -8.2f) h *= Mathf.Clamp01(1f - (-8.2f - z) / 2.5f);
        if ((ti == 0 || ti == 2) && z < -8.2f) h = 0; // phẳng để lộ mặt nước
        if (z > 6.2f && Mathf.Abs(x) < 3.2f) h *= .25f;             // không che sân phía camera
        return h;
    }
    static void Terrain(Transform p, int ti)
    {
        string[] groundTex = { "grass", "concrete", "sand", "asphalt", "snow" };
        var mat = M(groundTex[ti], Color.white,
                    ti == 3 ? .55f : .14f, 1, 1);
        int nx = 56, nz = 44; float w = 30f, d = 24f, z0 = -3f;
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int j = 0; j <= nz; j++)
            for (int i = 0; i <= nx; i++)
            {
                float x = -w / 2 + w * i / nx, z = z0 - d / 2 + d * j / nz;
                v.Add(new Vector3(x, .012f + TerrainH(x, z, ti), z));
                float tile = ti == 0 || ti == 4 ? 2.2f : ti == 2 ? 2.6f : 2.8f;
                uv.Add(new Vector2(x / tile, z / tile));
            }
        for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                int a = j * (nx + 1) + i, b = a + nx + 1;
                t.Add(a); t.Add(b); t.Add(a + 1); t.Add(a + 1); t.Add(b); t.Add(b + 1);
            }
        var g = MeshGo(p, Vector3.zero, v, t, uv, mat);
        g.name = "terrain";
        g.GetComponent<MeshRenderer>().receiveShadows = true;
        g.GetComponent<MeshRenderer>().shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    static Material SpriteMat(string tex, Color tint)
    {
        string key = "sprite|" + tex + "|" + tint;
        if (matCache.TryGetValue(key, out var cached) && cached != null) return cached;
        if (leafShader == null)
            leafShader = Resources.Load<Shader>("Shaders/LeafCutout")
                ?? Shader.Find("DaCau/LeafCutout")
                ?? Shader.Find("Unlit/Transparent Cutout")
                ?? Shader.Find("Sprites/Default");
        var m = new Material(leafShader);
        if (tex != null) m.mainTexture = Tex(tex);
        m.color = tint; m.SetFloat("_Cutoff", .38f); m.renderQueue = 2450;
        matCache[key] = m;
        return m;
    }
    static GameObject Combined(Transform p, string name, List<Vector3> v, List<int> t,
        List<Vector2> uv, List<Color> cols, Material mat)
    {
        var g = new GameObject(name); g.transform.SetParent(p, false);
        var mesh = new Mesh();
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = v.ToArray(); mesh.uv = uv.ToArray();
        mesh.colors = cols.ToArray(); mesh.triangles = t.ToArray();
        mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return g;
    }
    static bool ScatterPos(System.Random rnd, int ti, out Vector3 pos)
    {
        for (int k = 0; k < 12; k++)
        {
            float x = (float)(rnd.NextDouble() * 19 - 9.5);
            float z = (float)(rnd.NextDouble() * 14.6 - 7.4);
            if (Mathf.Abs(x) < 3.95f && Mathf.Abs(z) < 5.95f) continue; // ngoài hàng rào
            pos = new Vector3(x, .02f + TerrainH(x, z, ti), z);
            return true;
        }
        pos = Vector3.zero; return false;
    }
    static void GroundDetail(Transform p, int ti, System.Random rnd)
    {
        // cỏ 3D ĐẶC: chóp nón 5 mặt gộp 1 mesh, màu vertex, KHÔNG card alpha
        // (card cỏ trong suốt cũng là nguồn vệt đen trên POCO).
        int grassN = new[]{ 60, 20, 16, 0, 12 }[ti];
        {
            var v = new List<Vector3>(); var t = new List<int>();
            var uv = new List<Vector2>(); var cols = new List<Color>();
            for (int i = 0; i < grassN; i++)
            {
                if (!ScatterPos(rnd, ti, out var pos)) continue;
                float h = .2f + (float)rnd.NextDouble() * .3f;
                float r = h * (.3f + (float)rnd.NextDouble() * .16f);
                float a0 = (float)rnd.NextDouble() * Mathf.PI * 2;
                var baseCol = ti == 4 ? new Color(.45f, .62f, .5f)
                    : ti == 2 ? new Color(.62f, .66f, .34f)
                    : new Color(.3f, .62f, .28f);
                baseCol *= .8f + (float)rnd.NextDouble() * .45f;
                var tipCol = baseCol * 1.35f; tipCol.a = 1f; baseCol.a = 1f;
                int b = v.Count;
                v.Add(pos + Vector3.up * h); uv.Add(new Vector2(.5f, 1)); cols.Add(tipCol);
                for (int k = 0; k < 5; k++)
                {
                    float a = a0 + k / 5f * Mathf.PI * 2;
                    v.Add(pos + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
                    uv.Add(new Vector2(k / 5f, 0)); cols.Add(baseCol);
                }
                for (int k = 0; k < 5; k++)
                {
                    t.Add(b); t.Add(b + 1 + (k + 1) % 5); t.Add(b + 1 + k);
                }
            }
            Combined(p, "grass3d", v, t, uv, cols, SpriteMat(null, Color.white));
        }
        // hoa / cánh phượng / vỏ sò / lá rụng / sỏi — quad phẳng màu vertex
        {
            var palettes = new[]{
                new[]{ new Color(1f,.5f,.65f), Color.white, new Color(1f,.85f,.3f), new Color(.8f,.55f,1f) },
                new[]{ new Color(.95f,.38f,.18f), new Color(1f,.55f,.28f), new Color(.9f,.3f,.16f) },
                new[]{ Color.white, new Color(1f,.8f,.75f), new Color(1f,.65f,.5f), new Color(.95f,.85f,.7f) },
                new[]{ new Color(.45f,.5f,.65f), new Color(.35f,.8f,.95f), new Color(.95f,.45f,.8f) },
                new[]{ Color.white, new Color(.85f,.92f,1f), new Color(1f,.6f,.55f) } };
            var pal = palettes[ti];
            int n = new[]{ 36, 30, 24, 0, 20 }[ti];
            var v = new List<Vector3>(); var t = new List<int>();
            var uv = new List<Vector2>(); var cols = new List<Color>();
            for (int i = 0; i < n; i++)
            {
                if (!ScatterPos(rnd, ti, out var pos)) continue;
                pos.y += .015f;
                float r = .035f + (float)rnd.NextDouble() * .075f;
                float a = (float)rnd.NextDouble() * Mathf.PI;
                var d1 = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
                var d2 = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * r * .65f;
                int b = v.Count;
                v.Add(pos - d1 - d2); v.Add(pos + d1 - d2);
                v.Add(pos + d1 + d2); v.Add(pos - d1 + d2);
                uv.Add(new Vector2(0,0)); uv.Add(new Vector2(1,0));
                uv.Add(new Vector2(1,1)); uv.Add(new Vector2(0,1));
                var c = pal[rnd.Next(pal.Length)];
                for (int k = 0; k < 4; k++) cols.Add(c);
                t.Add(b); t.Add(b+2); t.Add(b+1); t.Add(b); t.Add(b+3); t.Add(b+2);
            }
            Combined(p, "ground-speckle", v, t, uv, cols, SpriteMat(null, Color.white));
        }
        // (đã bỏ AO blob alpha đen — nguồn mảng đen, bóng thật đã đủ)
    }

    public static void Build(GameObject root, int ti, System.Random rnd)
    {
        var p = root.transform;
        Backdrop(p, ti);
        Terrain(p, ti);
        Fence(p, ti);
        switch (ti)
        {
            case 0: River(p, rnd); break;
            case 1: School(p, rnd); break;
            case 2: Beach(p, rnd); break;
            case 3: Neon(p, rnd); break;
            default: Snow(p, rnd); break;
        }
        GroundDetail(p, ti, rnd);
        // ẩn đồ 3D phía xa để lộ tranh phông nền
        if (Tex("backdrop" + ti) != null)
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r.name != "paintedBackdrop" && r.bounds.center.z < -9f) r.enabled = false;
        if (ti == 0) WaterFlow.Add(p, new Color(.20f, .62f, .66f), new Vector2(.12f, .02f));
        if (ti == 0) Floating.AddRiver(p);
        if (ti == 2) Floating.AddSea(p);
        if (ti == 2) WaterFlow.Add(p, new Color(.16f, .66f, .78f), new Vector2(.02f, -.14f));
        var still = new List<GameObject>();
        foreach (var tr in root.GetComponentsInChildren<Transform>(true))
        {
            bool moving = false;
            for (var a = tr; a != null && a != p; a = a.parent)
                if (a.name == "boat" || a.name == "sailboat" || a.name == "canopy")
                { moving = true; break; }
            var mr = tr.GetComponent<MeshRenderer>();
            if (!moving && mr != null && mr.enabled && tr.name != "paintedBackdrop") still.Add(tr.gameObject);
        }
        StaticBatchingUtility.Combine(still.ToArray(), root); // ít draw call hơn
    }
}
