using System.Collections.Generic;
using UnityEngine;

public static class World
{
    public static Material Mat(Color c, float gloss = .25f, Texture2D tex = null)
    {
        var sh = Shader.Find("Standard") ?? Shader.Find("Sprites/Default")
            ?? Shader.Find("Unlit/Texture");
        var m = new Material(sh);
        m.color = c; m.SetFloat("_Glossiness", gloss); m.SetFloat("_Metallic", 0f);
        if (tex != null) m.mainTexture = tex;
        return m;
    }
    static Texture2D noiseTex;
    public static Texture2D NoiseTex()
    {
        if (noiseTex != null) return noiseTex;
        int S = 256; noiseTex = new Texture2D(S, S);
        var px = new Color[S * S];
        var rnd = new System.Random(42);
        float[,] g = new float[33, 33];
        for (int i = 0; i < 33; i++) for (int j = 0; j < 33; j++) g[i, j] = (float)rnd.NextDouble();
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
        {
            float fx = x / 8f, fy = y / 8f;
            int ix = (int)fx, iy = (int)fy; float tx = fx - ix, ty = fy - iy;
            float v = Mathf.Lerp(Mathf.Lerp(g[ix, iy], g[ix + 1, iy], tx),
                                 Mathf.Lerp(g[ix, iy + 1], g[ix + 1, iy + 1], tx), ty);
            float v2 = (float)rnd.NextDouble() * .18f;
            float b = .78f + v * .34f + v2;
            px[y * S + x] = new Color(b, b, b);
        }
        noiseTex.SetPixels(px); noiseTex.Apply();
        noiseTex.wrapMode = TextureWrapMode.Repeat;
        return noiseTex;
    }
    static Texture2D grassTex;
    public static Texture2D GrassTex()
    {
        if (grassTex != null) return grassTex;
        int S = 512; grassTex = new Texture2D(S, S);
        var px = new Color[S * S];
        var rnd = new System.Random(1234);
        // multi-octave value noise (tileable) for natural patchiness
        float Noise(float x, float y, int cells, float[,] g)
        {
            float fx = x / S * cells, fy = y / S * cells;
            int ix = (int)fx % cells, iy = (int)fy % cells;
            int jx = (ix + 1) % cells, jy = (iy + 1) % cells;
            float tx = fx - (int)fx, ty = fy - (int)fy;
            tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
            return Mathf.Lerp(Mathf.Lerp(g[ix, iy], g[jx, iy], tx),
                              Mathf.Lerp(g[ix, jy], g[jx, jy], tx), ty);
        }
        var grids = new float[4][,];
        int[] cellsArr = { 4, 8, 16, 32 };
        for (int o = 0; o < 4; o++)
        {
            grids[o] = new float[cellsArr[o], cellsArr[o]];
            for (int i = 0; i < cellsArr[o]; i++)
                for (int j = 0; j < cellsArr[o]; j++)
                    grids[o][i, j] = (float)rnd.NextDouble();
        }
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
        {
            float v = Noise(x, y, 4, grids[0]) * .42f + Noise(x, y, 8, grids[1]) * .28f
                    + Noise(x, y, 16, grids[2]) * .19f + Noise(x, y, 32, grids[3]) * .11f;
            float b = .72f + v * .52f;
            // slight yellow-green variation, no checker pattern
            px[y * S + x] = new Color(b * (.92f + v * .14f), b, b * (.82f + v * .10f));
        }
        // thousands of tiny blade strokes
        for (int i = 0; i < 26000; i++)
        {
            int x = rnd.Next(S), y = rnd.Next(S);
            int len = 3 + rnd.Next(6);
            float b = .62f + (float)rnd.NextDouble() * .75f;
            var c = new Color(b * .85f, b, b * .72f);
            for (int k = 0; k < len; k++)
            {
                int yy = (y + k) % S, xx = (x + k / 3) % S;
                px[yy * S + xx] = Color.Lerp(px[yy * S + xx], c, .65f);
            }
        }
        grassTex.SetPixels(px); grassTex.Apply();
        grassTex.wrapMode = TextureWrapMode.Repeat;
        grassTex.anisoLevel = 8;
        return grassTex;
    }
    public static GameObject Box(Transform parent, Vector3 pos, Vector3 scale, Material mat, float rotY = 0)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos; g.transform.localScale = scale;
        g.transform.localRotation = Quaternion.Euler(0, rotY, 0);
        g.GetComponent<Renderer>().sharedMaterial = mat;
        Object.Destroy(g.GetComponent<Collider>());
        return g;
    }
    public static GameObject Sphere(Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos; g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        Object.Destroy(g.GetComponent<Collider>());
        return g;
    }
    public static GameObject Cyl(Transform parent, Vector3 pos, float r, float h, Material mat, Vector3 euler = default)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos; g.transform.localScale = new Vector3(r * 2, h / 2, r * 2);
        g.transform.localRotation = Quaternion.Euler(euler);
        g.GetComponent<Renderer>().sharedMaterial = mat;
        Object.Destroy(g.GetComponent<Collider>());
        return g;
    }
    public static GameObject Cone(Transform parent, Vector3 pos, float r, float h, Material mat)
    {
        // cone via cylinder mesh trick: use capsule scaled? build custom
        var g = new GameObject("cone");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        int seg = 14;
        var verts = new List<Vector3>(); var tris = new List<int>(); var uvs = new List<Vector2>();
        verts.Add(new Vector3(0, h, 0)); uvs.Add(new Vector2(.5f, 1));
        for (int i = 0; i <= seg; i++)
        {
            float a = i / (float)seg * Mathf.PI * 2;
            verts.Add(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
            uvs.Add(new Vector2(i / (float)seg, 0));
        }
        for (int i = 0; i < seg; i++) { tris.Add(0); tris.Add(i + 2); tris.Add(i + 1); }
        var mesh = new Mesh(); mesh.vertices = verts.ToArray(); mesh.uv = uvs.ToArray();
        mesh.triangles = tris.ToArray(); mesh.RecalculateNormals(); mesh.RecalculateTangents();
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        return g;
    }

    public class Theme
    {
        public string name; public Color grass, court, line, sky, fog, sun, water, tree, trunk;
        public float fogDensity; public bool snow, neon, beach, school;
    }
    public static readonly Theme[] Themes = {
        new Theme{ name="Sông quê", grass=new Color(.28f,.74f,.27f), court=new Color(.80f,.57f,.33f),
            line=Color.white, sky=new Color(.42f,.78f,.98f), fog=new Color(.75f,.88f,.95f),
            sun=new Color(1f,.95f,.85f), water=new Color(.10f,.65f,.78f), tree=new Color(.16f,.52f,.24f),
            trunk=new Color(.42f,.28f,.16f), fogDensity=.006f },
        new Theme{ name="Sân trường", grass=new Color(.42f,.70f,.34f), court=new Color(.72f,.50f,.36f),
            line=Color.white, sky=new Color(.48f,.80f,1f), fog=new Color(.78f,.89f,.96f),
            sun=new Color(1f,.96f,.88f), water=new Color(.2f,.6f,.8f), tree=new Color(.2f,.55f,.26f),
            trunk=new Color(.45f,.3f,.18f), fogDensity=.005f, school=true },
        new Theme{ name="Biển hoàng hôn", grass=new Color(.92f,.80f,.55f), court=new Color(.85f,.66f,.42f),
            line=Color.white, sky=new Color(1f,.52f,.36f), fog=new Color(.98f,.72f,.55f),
            sun=new Color(1f,.72f,.45f), water=new Color(.12f,.55f,.72f), tree=new Color(.18f,.58f,.34f),
            trunk=new Color(.5f,.36f,.22f), fogDensity=.007f, beach=true },
        new Theme{ name="Phố neon", grass=new Color(.16f,.18f,.28f), court=new Color(.24f,.26f,.38f),
            line=new Color(.4f,.95f,1f), sky=new Color(.05f,.07f,.22f), fog=new Color(.12f,.14f,.30f),
            sun=new Color(.75f,.85f,1f), water=new Color(.1f,.3f,.6f), tree=new Color(.12f,.3f,.3f),
            trunk=new Color(.25f,.2f,.3f), fogDensity=.009f, neon=true },
        new Theme{ name="Tuyết trắng", grass=new Color(.93f,.96f,1f), court=new Color(.82f,.88f,.96f),
            line=new Color(.25f,.5f,.9f), sky=new Color(.60f,.78f,.97f), fog=new Color(.88f,.93f,.99f),
            sun=new Color(1f,.98f,.94f), water=new Color(.55f,.78f,.92f), tree=new Color(.20f,.42f,.34f),
            trunk=new Color(.36f,.26f,.18f), fogDensity=.010f, snow=true },
    };

    static Material GlowBorder()
    {
        var m = Mat(new Color(.2f,.9f,1f), .6f);
        m.SetColor("_EmissionColor", new Color(.2f,.9f,1f) * 1.5f);
        m.EnableKeyword("_EMISSION");
        return m;
    }
    public static Material waterMat;
    public static readonly List<Transform> swayTrees = new List<Transform>();
    public static readonly List<Transform> boats = new List<Transform>();

    public static GameObject BuildMap(int ti)
    {
        var T = Themes[ti];
        swayTrees.Clear(); boats.Clear();
        var root = new GameObject("Map");
        var mapCfg = HotStore.Current != null && HotStore.Current.maps != null &&
                     ti < HotStore.Current.maps.Length ? HotStore.Current.maps[ti] : null;
        var grassOverride = mapCfg != null && !string.IsNullOrEmpty(mapCfg.grassTexture)
            ? HotStore.LoadTexture("Textures/" + mapCfg.grassTexture) : null;
        var courtOverride = mapCfg != null && !string.IsNullOrEmpty(mapCfg.courtTexture)
            ? HotStore.LoadTexture("Textures/" + mapCfg.courtTexture) : null;
        // texture map thật vẽ riêng từng mặt sân (Resources/Textures/maps)
        string[] groundTex = { "grass", "concrete", "sand", "asphalt", "snow" };
        // mặt sân riêng 1024x2048 từng map: bóng lá/dấu chân/cánh phượng+logo/
        // vỏ sò/vũng nước neon/bóng tuyết xanh như ảnh vẽ, không lặp texture
        string[] courtTex = { "court0", "court1", "court2", "court3", "court4" };
        float[] courtGloss = { .10f, .24f, .08f, .62f, .30f };
        var grassMat = grassOverride != null ? Mat(Color.white, .08f, grassOverride)
            : MapModels.M(groundTex[ti], Color.white,
                          ti == 3 ? .55f : .14f,
                          ti == 0 || ti == 4 ? 18 : ti == 2 ? 16 : 14,
                          ti == 0 || ti == 4 ? 16 : ti == 2 ? 14 : 12);
        var dirtMat = courtOverride != null ? Mat(Color.white, courtGloss[ti], courtOverride)
            : MapModels.M(courtTex[ti],
                          ti == 1 ? new Color(1.02f,.98f,.92f) :
                          ti == 2 ? new Color(1.05f,.98f,.88f) :
                          ti == 3 ? new Color(1.02f,1.04f,1.18f) : Color.white,
                          courtGloss[ti], 1, 1);
        var lineMat = Mat(T.line, .3f);
        var woodMat = MapModels.M("wood", Color.white, .2f, 3, 1);
        var darkWood = MapModels.M("wood-dark", Color.white, .2f, 2, 1);
        var treeMat = Mat(T.tree, .15f, NoiseTex()); treeMat.mainTextureScale = new Vector2(2, 2);
        var treeMat2 = Mat(T.tree * 1.18f, .15f, NoiseTex());
        var trunkMat = Mat(T.trunk, .2f, NoiseTex());
        var whiteMat = Mat(Color.white, .35f);
        var rnd = new System.Random(7 + ti * 13);

        // ground + court (court: x[-2.3,2.3], z[-4.6,4.6], lines inside)
        var ground = Box(root.transform, new Vector3(0, -.06f, -2), new Vector3(46, .1f, 40), grassMat);
        ground.GetComponent<Renderer>().receiveShadows = true;
        // đế sân nổi nhẹ + mặt sân texture riêng (bóng lá/dấu chân từng map)
        Box(root.transform, new Vector3(0, -.035f, 0), new Vector3(5.95f, .09f, 10.95f),
            MapModels.M(ti == 4 ? "wood-dark" : "stone", Color.white, .35f, 3, 5));
        Box(root.transform, new Vector3(0, .005f, 0), new Vector3(5.6f, .05f, 10.6f), dirtMat);
        // court lines
        float lw = .07f;
        Box(root.transform, new Vector3(-2.0f, .04f, 0), new Vector3(lw, .02f, 8.4f), lineMat);
        Box(root.transform, new Vector3(2.0f, .04f, 0), new Vector3(lw, .02f, 8.4f), lineMat);
        Box(root.transform, new Vector3(0, .04f, -4.2f), new Vector3(4.07f, .02f, lw), lineMat);
        Box(root.transform, new Vector3(0, .04f, 4.2f), new Vector3(4.07f, .02f, lw), lineMat);
        Box(root.transform, new Vector3(0, .04f, -1.55f), new Vector3(4.0f, .02f, lw * .8f), lineMat);
        Box(root.transform, new Vector3(0, .04f, 1.55f), new Vector3(4.0f, .02f, lw * .8f), lineMat);
        Box(root.transform, new Vector3(0, .04f, 0), new Vector3(4.0f, .02f, lw * .7f), lineMat);
        // viền sân: gỗ (sông/tuyết), sơn màu (trường/biển/neon)
        var borderMat = ti == 0 || ti == 4 ? woodMat
            : ti == 1 ? Mat(new Color(.3f,.55f,.9f), .35f)
            : ti == 2 ? Mat(new Color(.95f,.8f,.55f), .3f)
            : GlowBorder();
        Box(root.transform, new Vector3(-2.85f, .09f, 0), new Vector3(.14f, .18f, 10.7f), borderMat);
        Box(root.transform, new Vector3(2.85f, .09f, 0), new Vector3(.14f, .18f, 10.7f), borderMat);
        Box(root.transform, new Vector3(0, .09f, -5.35f), new Vector3(5.85f, .18f, .14f), borderMat);
        Box(root.transform, new Vector3(0, .09f, 5.35f), new Vector3(5.85f, .18f, .14f), borderMat);

        // net: posts + mesh lines + top tape
        var postMat = ti == 4 ? MapModels.M("umbrella-red", Color.white, .45f, 3, 2)
            : ti == 3 ? Mat(new Color(.15f,.75f,.85f), .5f)
            : ti == 2 ? MapModels.M("wood-dark", Color.white, .3f)
            : Mat(new Color(.16f, .5f, .32f), .4f);
        Cyl(root.transform, new Vector3(-2.45f, .8f, 0), .045f, 1.6f, postMat);
        Cyl(root.transform, new Vector3(2.45f, .8f, 0), .045f, 1.6f, postMat);
        Box(root.transform, new Vector3(0, 1.52f, 0), new Vector3(4.95f, .07f, .03f), whiteMat);
        // lưới sợi thật: chỉ có dây, lỗ trống thật 100% (không mặt phẳng/texture)
        var cordMat = Mat(new Color(.96f, .99f, 1f), .25f);
        cordMat.SetColor("_EmissionColor", new Color(.35f, .4f, .45f));
        cordMat.EnableKeyword("_EMISSION");
        for (int i = 0; i <= 24; i++)
        {
            float x = -2.4f + i * .2f;
            var v = Box(root.transform, new Vector3(x, 1.12f, 0),
                new Vector3(.012f, .76f, .012f), cordMat);
            v.GetComponent<Renderer>().shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        for (int i = 0; i <= 4; i++)
        {
            float y = .76f + i * .18f;
            var h = Box(root.transform, new Vector3(0, y, 0),
                new Vector3(4.9f, .012f, .012f), cordMat);
            h.GetComponent<Renderer>().shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // MODEL MAP 3D THẬT + texture vẽ riêng (MapModels.cs)
        MapModels.Build(root, ti, rnd);
        return root;
        // fences differ per map: wood (river/snow), metal (school), rope (beach), barriers (neon)
        var fenceMat = ti == 1 ? Mat(new Color(.55f, .6f, .65f), .6f)
            : ti == 2 ? Mat(Color.white, .3f) : darkWood;
        for (int s = -1; s <= 1; s += 2)
        {
            if (ti == 3)
            {
                for (float z = -5.2f; z <= 5.21f; z += 1.75f)
                {
                    Box(root.transform, new Vector3(s * 3.6f, .3f, z), new Vector3(.34f, .6f, 1.6f),
                        Mat(new Color(.32f, .34f, .44f), .4f, NoiseTex()));
                    var strip = Box(root.transform, new Vector3(s * 3.42f, .52f, z),
                        new Vector3(.03f, .07f, 1.5f), Mat(new Color(.2f, .9f, 1f), .9f));
                    strip.GetComponent<Renderer>().material.SetColor("_EmissionColor",
                        new Color(.2f, .9f, 1f) * 1.8f);
                    strip.GetComponent<Renderer>().material.EnableKeyword("_EMISSION");
                }
            }
            else
            {
                for (float z = -5.2f; z <= 5.21f; z += 1.3f)
                    Box(root.transform, new Vector3(s * 3.6f, .42f, z), new Vector3(.09f, .84f, .09f), fenceMat);
                Box(root.transform, new Vector3(s * 3.6f, .68f, 0), new Vector3(.06f, .09f, 10.6f),
                    ti == 1 || ti == 2 ? fenceMat : woodMat);
                if (ti != 2)
                    Box(root.transform, new Vector3(s * 3.6f, .34f, 0), new Vector3(.06f, .09f, 10.6f),
                        ti == 1 ? fenceMat : woodMat);
            }
            // benches (not on neon street)
            foreach (float bz in ti == 3 ? new float[0] : new[] { -2.6f, 2.6f })
            {
                Box(root.transform, new Vector3(s * 3.25f, .42f, bz), new Vector3(.42f, .07f, 1.7f), woodMat);
                Box(root.transform, new Vector3(s * 3.25f, .2f, bz - .7f), new Vector3(.36f, .4f, .09f), darkWood);
                Box(root.transform, new Vector3(s * 3.25f, .2f, bz + .7f), new Vector3(.36f, .4f, .09f), darkWood);
            }
        }
        // trees
        var treeSpots = new List<Vector3>();
        for (int i = 0; i < 16; i++)
        {
            float side = i % 2 == 0 ? -1 : 1;
            float x = side * (4.6f + (float)rnd.NextDouble() * 3.4f);
            float z = -7.5f + (float)rnd.NextDouble() * 14f;
            treeSpots.Add(new Vector3(x, 0, z));
        }
        treeSpots.Add(new Vector3(-5.4f, 0, -6.4f)); treeSpots.Add(new Vector3(5.6f, 0, -6.8f));
        treeSpots.Add(new Vector3(-6.8f, 0, 3.8f)); treeSpots.Add(new Vector3(6.9f, 0, 4.2f));
        if (ti == 1) treeMat2 = Mat(new Color(.88f, .30f, .16f), .15f, NoiseTex());
        foreach (var p in ti <= 1 ? treeSpots : new List<Vector3>())
        {
            float sc = .85f + (float)rnd.NextDouble() * .55f;
            var tree = new GameObject("tree");
            tree.transform.SetParent(root.transform, false);
            tree.transform.localPosition = p; tree.transform.localScale = Vector3.one * sc;
            Cyl(tree.transform, new Vector3(0, .75f, 0), .13f, 1.5f, trunkMat);
            var canopy = new GameObject("canopy"); canopy.transform.SetParent(tree.transform, false);
            canopy.transform.localPosition = new Vector3(0, 1.9f, 0);
            Sphere(canopy.transform, Vector3.zero, new Vector3(1.9f, 1.55f, 1.9f), treeMat);
            Sphere(canopy.transform, new Vector3(.62f, .38f, .2f), new Vector3(1.25f, 1.05f, 1.25f), treeMat2);
            Sphere(canopy.transform, new Vector3(-.6f, .3f, -.25f), new Vector3(1.15f, .95f, 1.15f), treeMat);
            Sphere(canopy.transform, new Vector3(.1f, .72f, -.15f), new Vector3(1.1f, .9f, 1.1f), treeMat2);
            if (T.snow) Sphere(canopy.transform, new Vector3(0, .62f, 0), new Vector3(1.5f, .5f, 1.5f), whiteMat);
            swayTrees.Add(canopy.transform);
        }
        // bushes + flowers + grass tufts
        var bushMat = Mat(T.tree * 1.1f, .15f, NoiseTex());
        for (int i = 0; i < (ti <= 1 ? 34 : 0); i++)
        {
            float side = rnd.NextDouble() < .5 ? -1 : 1;
            float x = side * (3.0f + (float)rnd.NextDouble() * 4.6f);
            float z = -7f + (float)rnd.NextDouble() * 13.5f;
            float s = .32f + (float)rnd.NextDouble() * .4f;
            Sphere(root.transform, new Vector3(x, s * .42f, z), new Vector3(s * 1.5f, s, s * 1.5f), bushMat);
        }
        var flowerCols = new[] { new Color(1f, .45f, .6f), new Color(1f, .85f, .3f), Color.white, new Color(.75f, .5f, 1f) };
        for (int i = 0; i < (ti <= 1 ? 90 : 0); i++)
        {
            float side = rnd.NextDouble() < .5 ? -1 : 1;
            float x = side * (2.95f + (float)rnd.NextDouble() * 4.2f);
            float z = -6.5f + (float)rnd.NextDouble() * 12.5f;
            var fm = Mat(flowerCols[rnd.Next(flowerCols.Length)], .3f);
            Sphere(root.transform, new Vector3(x, .09f, z), Vector3.one * .09f, fm);
        }
        // grass tufts (small cones, varied greens) outside the court
        if (ti == 0)
        {
            var tuftMats = new[] { Mat(T.tree * 1.25f, .1f), Mat(T.grass * 1.15f, .1f),
                                   Mat(T.tree * .95f, .1f) };
            for (int i = 0; i < 170; i++)
            {
                float side = rnd.NextDouble() < .5 ? -1 : 1;
                float x = side * (3.0f + (float)rnd.NextDouble() * 5.2f);
                float z = -7.5f + (float)rnd.NextDouble() * 14.5f;
                float h = .14f + (float)rnd.NextDouble() * .20f;
                var tuft = Cone(root.transform, new Vector3(x, 0, z),
                    .07f + (float)rnd.NextDouble() * .06f, h, tuftMats[rnd.Next(3)]);
                tuft.GetComponent<Renderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        // distant hills + mountains
        var hillMat = Mat(T.snow ? new Color(.85f, .9f, .98f) : T.tree * .85f, .1f, NoiseTex());
        if (ti == 0 || ti == 4)
        {
            Sphere(root.transform, new Vector3(-11, -1.2f, -17), new Vector3(15, 5.5f, 8), hillMat);
            Sphere(root.transform, new Vector3(10, -1.4f, -18), new Vector3(16, 6.5f, 9), hillMat);
            Sphere(root.transform, new Vector3(0, -2.2f, -21), new Vector3(20, 7.5f, 9), hillMat);
        }
        if (T.snow || ti == 0)
        {
            var mMat = Mat(new Color(.55f, .65f, .8f), .1f);
            Cone(root.transform, new Vector3(-15, 0, -24), 6.5f, 7.5f, mMat);
            Cone(root.transform, new Vector3(15.5f, 0, -25), 7.5f, 8.5f, mMat);
            Cone(root.transform, new Vector3(-15, 5.4f, -24), 2.1f, 2.1f, whiteMat);
            Cone(root.transform, new Vector3(15.5f, 6.2f, -25), 2.4f, 2.3f, whiteMat);
        }
        // river / sea behind (z < -8.2)
        waterMat = Mat(T.water, .85f, NoiseTex());
        waterMat.mainTextureScale = new Vector2(8, 3);
        if (ti == 0 || ti == 2)
        {
            var water = Box(root.transform, new Vector3(0, -.02f, ti == 2 ? -13.4f : -12.6f),
                new Vector3(46, .06f, ti == 2 ? 10.4f : 8.6f), waterMat);
            water.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Box(root.transform, new Vector3(0, .01f, -8.05f), new Vector3(46, .05f, .8f),
                Mat(new Color(.93f, .85f, .62f), .15f, NoiseTex()));
            if (ti == 2) // foam wave strips on the shore
                for (int i = 0; i < 3; i++)
                    Box(root.transform, new Vector3(0, .03f, -8.7f - i * 1.1f),
                        new Vector3(46, .03f, .34f), Mat(new Color(1, 1, 1, .9f), .5f));
        }
        if (ti == 4) // frozen pond behind
        {
            var pond = Cyl(root.transform, new Vector3(0, .02f, -11.5f), 4.6f, .05f,
                Mat(new Color(.68f, .85f, .96f), .9f));
            pond.transform.localScale = new Vector3(13f, .025f, 5.4f);
        }
        // boats
        if (ti == 0)
        {
            var boatCols = new[] { new Color(.62f, .34f, .18f), new Color(.2f, .45f, .7f), new Color(.75f, .3f, .22f), new Color(.3f, .6f, .4f) };
            float[] bx = { -7.5f, -2.8f, 3.2f, 8.2f };
            for (int i = 0; i < 4; i++)
            {
                var boat = new GameObject("boat");
                boat.transform.SetParent(root.transform, false);
                boat.transform.localPosition = new Vector3(bx[i], .06f, -11.2f - (i % 2) * 1.7f);
                boat.transform.localRotation = Quaternion.Euler(0, (i % 2 == 0 ? 8 : -10), 0);
                var hullMat = Mat(boatCols[i], .35f, NoiseTex());
                Box(boat.transform, new Vector3(0, .16f, 0), new Vector3(2.3f, .3f, .62f), hullMat);
                var bow = Box(boat.transform, new Vector3(1.32f, .2f, 0), new Vector3(.55f, .26f, .5f), hullMat);
                bow.transform.localRotation = Quaternion.Euler(0, 0, 18);
                var stern = Box(boat.transform, new Vector3(-1.28f, .22f, 0), new Vector3(.5f, .3f, .55f), hullMat);
                stern.transform.localRotation = Quaternion.Euler(0, 0, -14);
                // canopy
                var canMat = Mat(new Color(.85f, .62f, .35f), .2f, NoiseTex());
                var canopy = Cyl(boat.transform, new Vector3(-.15f, .62f, 0), .42f, 1.15f, canMat, new Vector3(0, 0, 90));
                canopy.transform.localScale = new Vector3(.84f, .58f, .84f);
                Cyl(boat.transform, new Vector3(.85f, .85f, 0), .025f, 1.5f, darkWood);
                var flag = Box(boat.transform, new Vector3(1.02f, 1.42f, 0), new Vector3(.34f, .2f, .02f),
                    Mat(new Color(.9f, .2f, .2f), .3f));
                boats.Add(boat.transform);
            }
        }
        // theme extras
        if (T.school)
        {
            var wallMat = Mat(new Color(.96f, .88f, .72f), .2f, NoiseTex());
            var roofMat = Mat(new Color(.75f, .3f, .22f), .25f);
            Box(root.transform, new Vector3(-8.6f, 1.6f, -7.6f), new Vector3(5.4f, 3.2f, .5f), wallMat);
            var roof = Box(root.transform, new Vector3(-8.6f, 3.45f, -7.6f), new Vector3(5.9f, .35f, 1.1f), roofMat);
            for (int i = 0; i < 4; i++)
                Box(root.transform, new Vector3(-10.4f + i * 1.2f, 1.9f, -7.32f), new Vector3(.8f, 1.1f, .06f),
                    Mat(new Color(.45f, .7f, .9f), .7f));
            // small flags high at sides only
            var flagCols = new[] { Color.red, new Color(1f, .8f, .2f), new Color(.2f, .7f, 1f), new Color(.3f, .9f, .4f), new Color(1f, .45f, .7f) };
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 7; i++)
                {
                    float z = -4.8f + i * 1.6f;
                    var f = Cone(root.transform, new Vector3(s * 4.35f, 2.55f, z), .16f, .34f, Mat(flagCols[i % 5], .3f));
                    f.transform.localRotation = Quaternion.Euler(180, 0, 0);
                }
        }
        if (T.beach)
        {
            foreach (float px in new[] { -5.2f, 5.4f, -7.6f, 7.8f })
            {
                var palm = new GameObject("palm"); palm.transform.SetParent(root.transform, false);
                palm.transform.localPosition = new Vector3(px, 0, -5.6f - Mathf.Abs(px) * .12f);
                palm.transform.localRotation = Quaternion.Euler(0, 0, px > 0 ? -9 : 9);
                Cyl(palm.transform, new Vector3(0, 1.5f, 0), .11f, 3f, trunkMat);
                for (int i = 0; i < 6; i++)
                {
                    float a = i / 6f * Mathf.PI * 2;
                    var leaf = Box(palm.transform, new Vector3(Mathf.Cos(a) * .85f, 3.15f, Mathf.Sin(a) * .85f),
                        new Vector3(1.8f, .05f, .34f), treeMat);
                    leaf.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, -16);
                }
            }
            Sphere(root.transform, new Vector3(7.5f, 4.6f, -19), Vector3.one * 2.6f,
                Mat(new Color(1f, .62f, .3f), .1f));
        }
        if (T.neon)
        {
            var neonCols = new[] { new Color(1f, .25f, .7f), new Color(.2f, .9f, 1f), new Color(.65f, .4f, 1f), new Color(1f, .8f, .25f) };
            for (int i = 0; i < 9; i++)
            {
                float x = -13f + i * 3.2f; float h = 3.4f + (float)rnd.NextDouble() * 3.6f;
                Box(root.transform, new Vector3(x, h / 2, -10.5f - (i % 3)), new Vector3(2.4f, h, 2f),
                    Mat(new Color(.13f, .15f, .26f), .3f));
                var sign = Box(root.transform, new Vector3(x, h * .72f, -9.42f - (i % 3)), new Vector3(1.5f, .5f, .06f),
                    Mat(neonCols[i % 4], .9f));
                sign.GetComponent<Renderer>().material.SetColor("_EmissionColor", neonCols[i % 4] * 1.6f);
                sign.GetComponent<Renderer>().material.EnableKeyword("_EMISSION");
            }
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 4; i++)
                {
                    float z = -4.5f + i * 3f;
                    Cyl(root.transform, new Vector3(s * 4.1f, 1.5f, z), .05f, 3f, Mat(new Color(.3f, .32f, .42f), .5f));
                    var lamp = Sphere(root.transform, new Vector3(s * 4.1f, 3.1f, z), Vector3.one * .3f,
                        Mat(neonCols[i % 4], .9f));
                    lamp.GetComponent<Renderer>().material.SetColor("_EmissionColor", neonCols[i % 4] * 2f);
                    lamp.GetComponent<Renderer>().material.EnableKeyword("_EMISSION");
                }
        }
        if (T.snow)
        {
            for (int i = 0; i < 12; i++)
            {
                float side = rnd.NextDouble() < .5 ? -1 : 1;
                float x = side * (3.4f + (float)rnd.NextDouble() * 4.5f);
                float z = -6.5f + (float)rnd.NextDouble() * 12f;
                float h = 1.1f + (float)rnd.NextDouble() * 1.1f;
                Cone(root.transform, new Vector3(x, 0, z), .55f, h, treeMat);
                Cone(root.transform, new Vector3(x, h * .55f, z), .38f, h * .7f, treeMat2);
                Cone(root.transform, new Vector3(x, h * 1.02f, z), .2f, h * .38f, whiteMat);
            }
        }

        // ---- distinct scenery per map (not recolors) ----
        if (ti == 0) // river: bamboo groves, haystacks, rice strips, wooden bridge, lanterns
        {
            var bamboo = Mat(new Color(.30f, .62f, .30f), .35f);
            foreach (float bx in new[] { -6.4f, 6.6f, -8.2f, 8.4f })
                for (int i = 0; i < 7; i++)
                {
                    float x = bx + (float)rnd.NextDouble() * 1.1f - .55f;
                    float z = -6.8f + (float)rnd.NextDouble() * 2.2f;
                    float h = 3.2f + (float)rnd.NextDouble() * 1.4f;
                    Cyl(root.transform, new Vector3(x, h / 2, z), .045f, h, bamboo);
                    Sphere(root.transform, new Vector3(x, h + .25f, z),
                        new Vector3(.85f, .65f, .85f), treeMat2);
                }
            var hay = Mat(new Color(.88f, .72f, .38f), .15f, NoiseTex());
            foreach (var hp in new[] { new Vector3(-5.6f, 0, 1.8f), new Vector3(5.8f, 0, -1.4f) })
            {
                Cone(root.transform, hp, .95f, 1.7f, hay);
                Cyl(root.transform, hp + new Vector3(0, 1.85f, 0), .04f, .5f, darkWood);
            }
            var rice = Mat(new Color(.55f, .82f, .34f), .2f, NoiseTex());
            for (int sd = -1; sd <= 1; sd += 2)
                for (int i = 0; i < 3; i++)
                    Box(root.transform, new Vector3(sd * (8.6f + i * 2.4f), .02f, -3.5f),
                        new Vector3(2.1f, .06f, 7.5f), rice);
            // arched wooden bridge over the river
            for (int i = 0; i < 9; i++)
            {
                float t = i / 8f, x = Mathf.Lerp(-4.4f, 4.4f, t);
                float y = .35f + Mathf.Sin(t * Mathf.PI) * .85f;
                var plank = Box(root.transform, new Vector3(x, y, -9.6f),
                    new Vector3(1.15f, .09f, 1.25f), woodMat);
                plank.transform.localRotation = Quaternion.Euler(0, 0,
                    Mathf.Cos(t * Mathf.PI) * 17f);
                Cyl(root.transform, new Vector3(x, y + .42f, -10.18f), .035f, .8f, darkWood);
                Cyl(root.transform, new Vector3(x, y + .42f, -9.02f), .035f, .8f, darkWood);
            }
            foreach (float lx in new[] { -4.3f, 4.3f })
            {
                Cyl(root.transform, new Vector3(lx, 1.15f, -6.2f), .05f, 2.3f, darkWood);
                var lamp = Sphere(root.transform, new Vector3(lx, 2.45f, -6.2f),
                    new Vector3(.42f, .52f, .42f), Mat(new Color(1f, .55f, .2f), .6f));
                lamp.GetComponent<Renderer>().material.SetColor("_EmissionColor",
                    new Color(1f, .5f, .15f) * 1.2f);
                lamp.GetComponent<Renderer>().material.EnableKeyword("_EMISSION");
            }
        }
        if (ti == 1) // school: big classroom block, flag pole, basketball hoop, bike rack
        {
            var wall = Mat(new Color(.97f, .90f, .74f), .2f, NoiseTex());
            var roofM = Mat(new Color(.72f, .28f, .20f), .25f);
            var winM = Mat(new Color(.42f, .68f, .90f), .75f);
            Box(root.transform, new Vector3(0, 2.6f, -11.6f), new Vector3(17f, 5.2f, 1.2f), wall);
            Box(root.transform, new Vector3(0, 5.45f, -11.6f), new Vector3(17.8f, .5f, 2.0f), roofM);
            Box(root.transform, new Vector3(0, .55f, -10.95f), new Vector3(17f, 1.1f, .18f),
                Mat(new Color(.85f, .45f, .30f), .3f));
            for (int r = 0; r < 2; r++)
                for (int i = 0; i < 9; i++)
                    Box(root.transform, new Vector3(-7.2f + i * 1.8f, 2.1f + r * 2.0f, -10.96f),
                        new Vector3(1.15f, 1.25f, .08f), winM);
            Box(root.transform, new Vector3(0, 4.62f, -10.94f), new Vector3(6.4f, .62f, .08f),
                Mat(new Color(.85f, .16f, .16f), .35f)); // school banner board
            // flag pole with red flag
            Cyl(root.transform, new Vector3(-5.6f, 3.1f, -7.4f), .05f, 6.2f,
                Mat(new Color(.8f, .82f, .85f), .6f));
            Box(root.transform, new Vector3(-4.95f, 5.75f, -7.4f), new Vector3(1.3f, .8f, .04f),
                Mat(new Color(.88f, .14f, .14f), .35f));
            Sphere(root.transform, new Vector3(-4.95f, 5.75f, -7.36f),
                new Vector3(.34f, .34f, .05f), Mat(new Color(1f, .85f, .2f), .4f));
            // basketball hoop right side
            Cyl(root.transform, new Vector3(6.2f, 1.9f, -4.6f), .07f, 3.8f,
                Mat(new Color(.3f, .45f, .65f), .5f));
            Box(root.transform, new Vector3(6.2f, 3.85f, -4.6f), new Vector3(1.5f, 1.0f, .07f), whiteMat);
            Box(root.transform, new Vector3(6.2f, 3.85f, -4.55f), new Vector3(.62f, .45f, .03f),
                Mat(new Color(.9f, .3f, .2f), .4f));
            var rim = Cyl(root.transform, new Vector3(6.2f, 3.42f, -4.18f), .24f, .05f,
                Mat(new Color(.9f, .45f, .15f), .5f));
            // bicycle rack left side: simple bike silhouettes
            for (int i = 0; i < 3; i++)
            {
                float x = -6.6f + i * .85f;
                foreach (float wz in new[] { -.42f, .42f })
                {
                    var wheel = Cyl(root.transform, new Vector3(x, .34f, 2.6f + wz), .34f, .045f,
                        Mat(new Color(.16f, .16f, .18f), .5f), new Vector3(0, 0, 90));
                }
                Box(root.transform, new Vector3(x, .62f, 2.6f), new Vector3(.06f, .06f, .85f),
                    Mat(new Color(.25f, .55f, .85f), .5f));
            }
            // concrete yard slabs around court
            for (int i = 0; i < 5; i++)
                Box(root.transform, new Vector3(-6.4f + i * 3.2f, .015f, 6.6f),
                    new Vector3(3.0f, .04f, 2.2f), Mat(new Color(.78f, .80f, .78f), .25f, NoiseTex()));
        }
        if (ti == 2) // beach: umbrellas, loungers, lifeguard tower, sailboat, shells
        {
            var umbCols = new[] { new Color(.92f, .3f, .3f), new Color(.2f, .65f, .9f),
                                  new Color(1f, .75f, .25f), new Color(.95f, .5f, .75f) };
            float[][] umb = { new[] { -5.4f, -3.4f }, new[] { 5.6f, -2.2f },
                              new[] { -6.2f, 1.6f }, new[] { 6.4f, 2.8f } };
            for (int i = 0; i < umb.Length; i++)
            {
                float x = umb[i][0], z = umb[i][1];
                Cyl(root.transform, new Vector3(x, 1.05f, z), .04f, 2.1f, whiteMat);
                Cone(root.transform, new Vector3(x, 1.95f, z), 1.25f, .55f, Mat(umbCols[i], .35f));
                var chair = Box(root.transform, new Vector3(x + .8f, .22f, z + .5f),
                    new Vector3(.55f, .08f, 1.5f), Mat(umbCols[(i + 1) % 4], .4f));
                chair.transform.localRotation = Quaternion.Euler(-14, 20, 0);
            }
            // lifeguard tower
            var tower = new GameObject("lifeguard"); tower.transform.SetParent(root.transform, false);
            tower.transform.localPosition = new Vector3(7.6f, 0, -6.4f);
            foreach (var sx in new[] { -.5f, .5f }) foreach (var sz in new[] { -.5f, .5f })
                Cyl(tower.transform, new Vector3(sx, 1.1f, sz), .06f, 2.2f, woodMat);
            Box(tower.transform, new Vector3(0, 2.35f, 0), new Vector3(1.5f, .12f, 1.5f), woodMat);
            Box(tower.transform, new Vector3(0, 2.95f, -.45f), new Vector3(1.4f, 1.1f, .1f), whiteMat);
            Cone(tower.transform, new Vector3(0, 3.55f, 0), 1.25f, .6f,
                Mat(new Color(.9f, .3f, .25f), .35f));
            // sailboat on the sea
            var sail = new GameObject("sailboat"); sail.transform.SetParent(root.transform, false);
            sail.transform.localPosition = new Vector3(-6.8f, .1f, -14.6f);
            Box(sail.transform, new Vector3(0, .22f, 0), new Vector3(2.4f, .42f, .7f),
                Mat(new Color(.85f, .3f, .25f), .4f));
            Cyl(sail.transform, new Vector3(0, 1.7f, 0), .04f, 3.0f, darkWood);
            var tri = Cone(sail.transform, new Vector3(.55f, .45f, 0), 1.05f, 2.6f, whiteMat);
            tri.transform.localScale = new Vector3(1, 1, .06f);
            boats.Add(sail.transform);
            // shells + starfish on sand
            for (int i = 0; i < 26; i++)
            {
                float side = rnd.NextDouble() < .5 ? -1 : 1;
                float x = side * (3.1f + (float)rnd.NextDouble() * 4.6f);
                float z = -6.5f + (float)rnd.NextDouble() * 12f;
                Sphere(root.transform, new Vector3(x, .05f, z), new Vector3(.16f, .07f, .13f),
                    Mat(i % 3 == 0 ? new Color(1f, .6f, .35f) : new Color(1f, .9f, .85f), .45f));
            }
            // extra palms both sides
            foreach (var pp in new[] { new Vector3(-5.0f, 0, 3.6f), new Vector3(5.2f, 0, 4.4f),
                                       new Vector3(-7.4f, 0, -1.2f), new Vector3(7.6f, 0, .6f) })
            {
                var palm = new GameObject("palm"); palm.transform.SetParent(root.transform, false);
                palm.transform.localPosition = pp;
                palm.transform.localRotation = Quaternion.Euler(0, 0, pp.x > 0 ? -8 : 8);
                Cyl(palm.transform, new Vector3(0, 1.6f, 0), .12f, 3.2f, trunkMat);
                for (int i = 0; i < 7; i++)
                {
                    float a = i / 7f * Mathf.PI * 2;
                    var leaf = Box(palm.transform,
                        new Vector3(Mathf.Cos(a) * .95f, 3.35f, Mathf.Sin(a) * .95f),
                        new Vector3(2.0f, .05f, .36f), treeMat);
                    leaf.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, -18);
                }
                Sphere(palm.transform, new Vector3(.18f, 3.05f, .1f), Vector3.one * .22f,
                    Mat(new Color(.45f, .62f, .3f), .4f));
            }
        }
        if (ti == 3) // neon street: side buildings, lit windows, food stall, moon/stars
        {
            var neonCols2 = new[] { new Color(1f, .25f, .7f), new Color(.2f, .9f, 1f),
                                    new Color(.65f, .4f, 1f), new Color(1f, .8f, .25f) };
            var winLit = Mat(new Color(1f, .85f, .5f), .8f);
            winLit.SetColor("_EmissionColor", new Color(1f, .8f, .45f) * 1.1f);
            winLit.EnableKeyword("_EMISSION");
            for (int sd = -1; sd <= 1; sd += 2)
                for (int i = 0; i < 4; i++)
                {
                    float z = -6.5f + i * 4.1f;
                    float h = 4.2f + (float)rnd.NextDouble() * 3.4f;
                    Box(root.transform, new Vector3(sd * 8.6f, h / 2, z),
                        new Vector3(3.4f, h, 3.6f), Mat(new Color(.14f, .16f, .28f), .35f, NoiseTex()));
                    for (int wy = 0; wy < 4; wy++)
                        for (int wz = 0; wz < 3; wz++)
                            if (rnd.NextDouble() < .62)
                                Box(root.transform,
                                    new Vector3(sd * 6.86f, 1.0f + wy * (h - 1.6f) / 3.4f, z - 1.1f + wz * 1.1f),
                                    new Vector3(.06f, .52f, .62f), winLit);
                    var sign = Box(root.transform, new Vector3(sd * 6.82f, h * .8f, z),
                        new Vector3(.08f, .62f, 2.0f), Mat(neonCols2[(i + (sd > 0 ? 1 : 0)) % 4], .9f));
                    sign.GetComponent<Renderer>().material.SetColor("_EmissionColor",
                        neonCols2[(i + (sd > 0 ? 1 : 0)) % 4] * 1.9f);
                    sign.GetComponent<Renderer>().material.EnableKeyword("_EMISSION");
                }
            // road markings on asphalt beside court
            for (int sd = -1; sd <= 1; sd += 2)
                for (int i = 0; i < 6; i++)
                    Box(root.transform, new Vector3(sd * 4.7f, .02f, -6f + i * 2.3f),
                        new Vector3(.16f, .03f, 1.2f), Mat(new Color(1f, .85f, .3f), .4f));
            // street food stall with string bulbs
            var stall = new GameObject("stall"); stall.transform.SetParent(root.transform, false);
            stall.transform.localPosition = new Vector3(-5.6f, 0, 4.6f);
            Box(stall.transform, new Vector3(0, .55f, 0), new Vector3(2.2f, 1.1f, 1.0f),
                Mat(new Color(.55f, .38f, .24f), .3f, NoiseTex()));
            var awn = Box(stall.transform, new Vector3(0, 1.95f, .15f),
                new Vector3(2.6f, .08f, 1.6f), Mat(new Color(.9f, .35f, .3f), .35f));
            awn.transform.localRotation = Quaternion.Euler(12, 0, 0);
            foreach (var sx in new[] { -1.15f, 1.15f })
                Cyl(stall.transform, new Vector3(sx, .95f, .7f), .04f, 1.9f, darkWood);
            for (int i = 0; i < 6; i++)
            {
                var bulb = Sphere(stall.transform, new Vector3(-1.1f + i * .44f, 1.78f, .82f),
                    Vector3.one * .11f, Mat(neonCols2[i % 4], .9f));
                bulb.GetComponent<Renderer>().material.SetColor("_EmissionColor",
                    neonCols2[i % 4] * 2f);
                bulb.GetComponent<Renderer>().material.EnableKeyword("_EMISSION");
            }
            // moon + stars
            var moon = Sphere(root.transform, new Vector3(-11f, 10.5f, -24f), Vector3.one * 2.2f,
                Mat(new Color(.95f, .96f, .9f), .2f));
            moon.GetComponent<Renderer>().material.SetColor("_EmissionColor",
                new Color(.9f, .92f, .85f) * .8f);
            moon.GetComponent<Renderer>().material.EnableKeyword("_EMISSION");
            moon.GetComponent<Renderer>().shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            var starMat = Mat(Color.white, .9f);
            starMat.SetColor("_EmissionColor", Color.white * 1.6f);
            starMat.EnableKeyword("_EMISSION");
            for (int i = 0; i < 90; i++)
            {
                var st = Sphere(root.transform,
                    new Vector3(-22f + (float)rnd.NextDouble() * 44f,
                        7f + (float)rnd.NextDouble() * 8f, -26f),
                    Vector3.one * (.07f + (float)rnd.NextDouble() * .09f), starMat);
                st.GetComponent<Renderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        if (ti == 4) // snow: cabin, snowman, pine forest rows, snow piles
        {
            var cabin = new GameObject("cabin"); cabin.transform.SetParent(root.transform, false);
            cabin.transform.localPosition = new Vector3(-7.8f, 0, -7.8f);
            cabin.transform.localRotation = Quaternion.Euler(0, 24, 0);
            Box(cabin.transform, new Vector3(0, 1.15f, 0), new Vector3(3.4f, 2.3f, 2.8f),
                Mat(new Color(.52f, .36f, .22f), .25f, NoiseTex()));
            var roofL = Box(cabin.transform, new Vector3(-.95f, 2.95f, 0),
                new Vector3(2.3f, .14f, 3.3f), Mat(new Color(.4f, .26f, .16f), .3f));
            roofL.transform.localRotation = Quaternion.Euler(0, 0, 32);
            var roofR = Box(cabin.transform, new Vector3(.95f, 2.95f, 0),
                new Vector3(2.3f, .14f, 3.3f), Mat(new Color(.4f, .26f, .16f), .3f));
            roofR.transform.localRotation = Quaternion.Euler(0, 0, -32);
            var snowL = Box(cabin.transform, new Vector3(-.98f, 3.08f, 0),
                new Vector3(2.3f, .1f, 3.3f), whiteMat);
            snowL.transform.localRotation = Quaternion.Euler(0, 0, 32);
            var snowR = Box(cabin.transform, new Vector3(.98f, 3.08f, 0),
                new Vector3(2.3f, .1f, 3.3f), whiteMat);
            snowR.transform.localRotation = Quaternion.Euler(0, 0, -32);
            var winWarm = Mat(new Color(1f, .8f, .45f), .8f);
            winWarm.SetColor("_EmissionColor", new Color(1f, .75f, .4f) * 1.3f);
            winWarm.EnableKeyword("_EMISSION");
            Box(cabin.transform, new Vector3(-.85f, 1.35f, 1.42f), new Vector3(.8f, .8f, .06f), winWarm);
            Box(cabin.transform, new Vector3(.85f, 1.0f, 1.42f), new Vector3(.85f, 1.9f, .07f),
                Mat(new Color(.38f, .24f, .14f), .3f));
            Cyl(cabin.transform, new Vector3(1.1f, 3.6f, -.6f), .17f, 1.1f,
                Mat(new Color(.6f, .35f, .3f), .3f));
            for (int i = 0; i < 4; i++)
                Sphere(cabin.transform, new Vector3(1.1f + i * .14f, 4.35f + i * .42f, -.6f),
                    Vector3.one * (.34f + i * .13f), Mat(new Color(1, 1, 1, .85f), .1f));
            // snowman right side
            var sm = new GameObject("snowman"); sm.transform.SetParent(root.transform, false);
            sm.transform.localPosition = new Vector3(5.4f, 0, 3.2f);
            Sphere(sm.transform, new Vector3(0, .48f, 0), Vector3.one * 1.05f, whiteMat);
            Sphere(sm.transform, new Vector3(0, 1.28f, 0), Vector3.one * .72f, whiteMat);
            Sphere(sm.transform, new Vector3(0, 1.88f, 0), Vector3.one * .5f, whiteMat);
            var nose = Cone(sm.transform, new Vector3(0, 1.86f, .24f), .07f, .42f,
                Mat(new Color(.95f, .5f, .15f), .4f));
            nose.transform.localRotation = Quaternion.Euler(90, 0, 0);
            foreach (float ex in new[] { -.11f, .11f })
                Sphere(sm.transform, new Vector3(ex, 1.98f, .22f), Vector3.one * .07f,
                    Mat(new Color(.1f, .1f, .12f), .4f));
            Cyl(sm.transform, new Vector3(0, 2.22f, 0), .3f, .06f, Mat(new Color(.16f, .16f, .2f), .4f));
            Cyl(sm.transform, new Vector3(0, 2.42f, 0), .21f, .36f, Mat(new Color(.16f, .16f, .2f), .4f));
            var scarf = Cyl(sm.transform, new Vector3(0, 1.62f, 0), .3f, .16f,
                Mat(new Color(.88f, .2f, .25f), .4f));
            foreach (int sd in new[] { -1, 1 })
            {
                var arm = Cyl(sm.transform, new Vector3(sd * .62f, 1.42f, 0), .035f, .95f, darkWood);
                arm.transform.localRotation = Quaternion.Euler(0, 0, sd * 58f);
            }
            // pine forest rows behind + snow piles
            for (int i = 0; i < 14; i++)
            {
                float x = -13f + i * 2.0f + (float)rnd.NextDouble() * .8f;
                float h = 2.2f + (float)rnd.NextDouble() * 1.8f;
                Cone(root.transform, new Vector3(x, 0, -9.6f - (i % 3) * 1.3f), .85f, h, treeMat);
                Cone(root.transform, new Vector3(x, h * .62f, -9.6f - (i % 3) * 1.3f),
                    .55f, h * .62f, treeMat2);
                Cone(root.transform, new Vector3(x, h * 1.08f, -9.6f - (i % 3) * 1.3f),
                    .3f, h * .4f, whiteMat);
            }
            for (int i = 0; i < 16; i++)
            {
                float side = rnd.NextDouble() < .5 ? -1 : 1;
                float x = side * (3.2f + (float)rnd.NextDouble() * 4.4f);
                float z = -6.5f + (float)rnd.NextDouble() * 12.5f;
                float sc = .5f + (float)rnd.NextDouble() * .7f;
                Sphere(root.transform, new Vector3(x, sc * .22f, z),
                    new Vector3(sc * 1.6f, sc * .55f, sc * 1.6f), whiteMat);
            }
        }
        PaintedBackdrop(root, ti, T, rnd, whiteMat);
        // clouds
        var cloudMat = Mat(new Color(1, 1, 1, .92f), .05f);
        for (int i = 0; i < (ti == 3 ? 0 : 7); i++)
        {
            float x = -16f + (float)rnd.NextDouble() * 32f;
            float y = 8.5f + (float)rnd.NextDouble() * 3.5f;
            float z = -20f - (float)rnd.NextDouble() * 6f;
            var cl = new GameObject("cloud"); cl.transform.SetParent(root.transform, false);
            cl.transform.localPosition = new Vector3(x, y, z);
            Sphere(cl.transform, Vector3.zero, new Vector3(3.6f, 1.1f, 1.6f), cloudMat);
            Sphere(cl.transform, new Vector3(1.5f, .3f, 0), new Vector3(2.4f, .95f, 1.4f), cloudMat);
            Sphere(cl.transform, new Vector3(-1.6f, .22f, .2f), new Vector3(2.2f, .85f, 1.3f), cloudMat);
            foreach (var r in cl.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return root;
    }


    // ---- Phông nền "ảnh vẽ preview": bầu trời gradient, mặt trời/trăng phát
    // sáng, lớp cảnh xa, chim, cực quang/băng rôn/biển lấp lánh theo từng map ----
    static Material GlowMat(Color c, float emission = 1.4f)
    {
        var m = Mat(c, .1f);
        m.SetFloat("_Mode", 3);
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0); m.EnableKeyword("_ALPHABLEND_ON"); m.renderQueue = 2900;
        m.SetColor("_EmissionColor", new Color(c.r, c.g, c.b) * emission);
        m.EnableKeyword("_EMISSION");
        return m;
    }
    static void GradientSky(Transform root, Color top, Color bottom)
    {
        int rows = 12; float w = 90f, h = 34f;
        var verts = new List<Vector3>(); var cols = new List<Color>(); var tris = new List<int>();
        for (int r = 0; r <= rows; r++)
        {
            float t = r / (float)rows;
            verts.Add(new Vector3(-w / 2, t * h - 2f, 0));
            verts.Add(new Vector3(w / 2, t * h - 2f, 0));
            var c = Color.Lerp(bottom, top, Mathf.Pow(t, .8f));
            cols.Add(c); cols.Add(c);
        }
        for (int r = 0; r < rows; r++)
        {
            int a = r * 2;
            tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
            tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
        }
        var mesh = new Mesh(); mesh.vertices = verts.ToArray();
        mesh.colors = cols.ToArray(); mesh.triangles = tris.ToArray();
        var go = new GameObject("PaintedSky");
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(0, 0, -30f);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var sh = Shader.Find("Unlit/Transparent") ?? Shader.Find("Standard")
            ?? Shader.Find("Sprites/Default");
        var mat = new Material(sh); mat.SetInt("_ZWrite", 0); mat.renderQueue = 1000;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }
    static void GlowDisc(Transform root, Vector3 pos, float r, Color c)
    {
        var halo = Sphere(root, pos, new Vector3(r * 2.6f, r * 2.6f, .2f),
            GlowMat(new Color(c.r, c.g, c.b, .20f), .7f));
        halo.GetComponent<Renderer>().shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
        var disc = Sphere(root, pos + new Vector3(0, 0, .15f),
            new Vector3(r * 2f, r * 2f, .2f), GlowMat(c, 1.5f));
        disc.GetComponent<Renderer>().shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    static void PaintedBackdrop(GameObject root, int ti, Theme T, System.Random rnd,
                                Material whiteMat)
    {
        var rt = root.transform;
        // bầu trời chuyển màu như tranh vẽ
        Color top, bottom;
        switch (ti)
        {
            case 0: top = new Color(.30f, .68f, .98f); bottom = new Color(.82f, .95f, .92f); break;
            case 1: top = new Color(.35f, .72f, 1f); bottom = new Color(.88f, .96f, 1f); break;
            case 2: top = new Color(.98f, .42f, .45f); bottom = new Color(1f, .78f, .45f); break;
            case 3: top = new Color(.04f, .05f, .20f); bottom = new Color(.28f, .14f, .42f); break;
            default: top = new Color(.45f, .68f, .96f); bottom = new Color(.92f, .96f, 1f); break;
        }
        GradientSky(rt, top, bottom);
        // mặt trời / trăng phát sáng
        if (ti == 0) GlowDisc(rt, new Vector3(-13f, 11.5f, -28f), 1.7f, new Color(1f, .88f, .45f));
        if (ti == 1) GlowDisc(rt, new Vector3(13f, 12f, -28f), 1.55f, new Color(1f, .90f, .5f));
        if (ti == 2) GlowDisc(rt, new Vector3(6.5f, 4.2f, -27f), 2.5f, new Color(1f, .55f, .28f));
        if (ti == 4) GlowDisc(rt, new Vector3(12f, 11f, -28f), 1.35f, new Color(.96f, .98f, 1f));
        // chim bay xa (map ban ngày)
        if (ti == 0 || ti == 1 || ti == 2)
        {
            var birdMat = Mat(new Color(.16f, .22f, .34f, .85f), .1f);
            for (int i = 0; i < 9; i++)
            {
                float x = -14f + (float)rnd.NextDouble() * 28f;
                float y = 8f + (float)rnd.NextDouble() * 4.5f;
                float sc = .55f + (float)rnd.NextDouble() * .5f;
                foreach (int sd in new[] { -1, 1 })
                {
                    var wing = Box(rt, new Vector3(x + sd * .28f * sc, y, -25f),
                        new Vector3(.62f * sc, .045f, .05f), birdMat);
                    wing.transform.localRotation = Quaternion.Euler(0, 0, sd * 26f);
                    wing.GetComponent<Renderer>().shadowCastingMode =
                        UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }
        if (ti == 0) // sông: sen + vệt nắng lấp lánh trên mặt nước
        {
            var lotus = Mat(new Color(.24f, .62f, .34f), .35f);
            var lotusFlower = Mat(new Color(1f, .55f, .72f), .4f);
            for (int i = 0; i < 22; i++)
            {
                float x = -11f + (float)rnd.NextDouble() * 22f;
                float z = -9.2f - (float)rnd.NextDouble() * 5.5f;
                var pad = Cyl(rt, new Vector3(x, .045f, z),
                    .22f + (float)rnd.NextDouble() * .22f, .03f, lotus);
                pad.GetComponent<Renderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                if (i % 4 == 0)
                    Sphere(rt, new Vector3(x, .16f, z), new Vector3(.17f, .2f, .17f), lotusFlower);
            }
            var sparkle = GlowMat(new Color(1f, .92f, .6f, .55f), 1.1f);
            for (int i = 0; i < 26; i++)
            {
                var sp = Box(rt, new Vector3(-13f + (float)rnd.NextDouble() * 26f, .035f,
                    -9f - (float)rnd.NextDouble() * 6f),
                    new Vector3(.7f + (float)rnd.NextDouble() * 1.4f, .02f, .09f), sparkle);
                sp.GetComponent<Renderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        if (ti == 1) // trường: dây cờ tam giác nhiều màu giăng cao hai bên + bóng bay
        {
            var cols = new[] { Color.red, new Color(1f, .8f, .2f), new Color(.2f, .7f, 1f),
                               new Color(.3f, .9f, .4f), new Color(1f, .45f, .7f) };
            for (int sd = -1; sd <= 1; sd += 2)
                for (int i = 0; i < 11; i++)
                {
                    float z = -6.2f + i * 1.15f;
                    float y = 3.55f - Mathf.Sin(i / 10f * Mathf.PI) * .35f;
                    var f = Cone(rt, new Vector3(sd * 4.55f, y, z), .17f, .38f,
                        Mat(cols[i % 5], .35f));
                    f.transform.localRotation = Quaternion.Euler(180, 0, 0);
                }
            for (int i = 0; i < 5; i++)
            {
                float x = (i % 2 == 0 ? -1 : 1) * (5.2f + i * .7f);
                Sphere(rt, new Vector3(x, 4.6f + (i % 3) * .55f, -6.8f),
                    new Vector3(.52f, .64f, .52f), Mat(cols[i], .55f));
                Cyl(rt, new Vector3(x, 3.9f + (i % 3) * .55f, -6.8f), .012f, .85f,
                    Mat(new Color(.4f, .4f, .45f), .3f));
            }
        }
        if (ti == 2) // biển: vệt nắng hoàng hôn trên mặt biển + sóng bọt cong
        {
            var path = GlowMat(new Color(1f, .62f, .3f, .5f), 1.2f);
            for (int i = 0; i < 16; i++)
            {
                float z = -8.9f - i * .62f;
                var sp = Box(rt, new Vector3(6.5f + (float)(rnd.NextDouble() - .5) * (1f + i * .22f),
                    .04f, z), new Vector3(1.1f + i * .16f, .02f, .16f), path);
                sp.GetComponent<Renderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var foam = GlowMat(new Color(1, 1, 1, .75f), .5f);
            for (int i = 0; i < 20; i++)
            {
                float x = -14f + i * 1.45f;
                var f = Box(rt, new Vector3(x, .045f, -8.55f + Mathf.Sin(i * 1.3f) * .22f),
                    new Vector3(1.25f, .025f, .2f), foam);
                f.transform.localRotation = Quaternion.Euler(0, Mathf.Cos(i * 1.3f) * 14f, 0);
                f.GetComponent<Renderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        if (ti == 3) // phố neon: quầng sáng hồng/xanh sau dãy nhà
        {
            GlowDisc(rt, new Vector3(-12f, 7.5f, -27f), 2.6f, new Color(1f, .25f, .7f, .8f));
            GlowDisc(rt, new Vector3(12.5f, 8.5f, -27f), 2.3f, new Color(.2f, .85f, 1f, .8f));
        }
        if (ti == 4) // tuyết: cực quang xanh/tím + tuyết lấp lánh
        {
            var auroraCols = new[] { new Color(.3f, 1f, .72f, .34f),
                                     new Color(.45f, .75f, 1f, .30f),
                                     new Color(.72f, .45f, 1f, .26f) };
            for (int band = 0; band < 3; band++)
                for (int i = 0; i < 18; i++)
                {
                    float t = i / 17f;
                    float x = Mathf.Lerp(-19f, 19f, t);
                    float y = 12.5f - band * 1.15f + Mathf.Sin(t * Mathf.PI * 2.2f + band) * 1.1f;
                    var seg = Box(rt, new Vector3(x, y, -27f - band),
                        new Vector3(2.5f, 1.7f - band * .3f, .05f),
                        GlowMat(auroraCols[band], .9f));
                    seg.transform.localRotation = Quaternion.Euler(0, 0,
                        Mathf.Cos(t * Mathf.PI * 2.2f + band) * 16f);
                    seg.GetComponent<Renderer>().shadowCastingMode =
                        UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            var sparkle = GlowMat(new Color(1, 1, 1, .9f), 1.3f);
            for (int i = 0; i < 40; i++)
            {
                float side = rnd.NextDouble() < .5 ? -1 : 1;
                var sp = Sphere(rt, new Vector3(side * (3.1f + (float)rnd.NextDouble() * 5f),
                    .07f, -6.5f + (float)rnd.NextDouble() * 12.5f),
                    Vector3.one * .055f, sparkle);
                sp.GetComponent<Renderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }

    static Texture2D netTex;
    static Texture2D MakeNetTex()
    {
        if (netTex != null) return netTex;
        int S = 64; netTex = new Texture2D(S, S);
        var px = new Color[S * S];
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
        {
            bool line = x % 16 < 2 || y % 16 < 2;
            bool knot = x % 16 < 4 && y % 16 < 4;
            px[y * S + x] = line ? new Color(.94f, .98f, 1f, .92f)
                                 : new Color(0, 0, 0, 0f);
            if (knot) px[y * S + x] = new Color(1f, 1f, 1f, .95f);
        }
        netTex.SetPixels(px); netTex.Apply(); netTex.wrapMode = TextureWrapMode.Repeat;
        return netTex;
    }

    // Quả cầu Anh tạo (jianzi 25k, giữ nguyên dáng gốc): FBX từng màu ở
    // Resources/Shuttle, pivot tâm đáy đế, cao 1.671 đơn vị, lông dài cong.
    // style: 0 Trắng · 1 Vàng · 2 Hồng · 3 Đỏ · 4 Đỏ-đen (xen kẽ từng lông).
    // Vật lý/quỹ đạo không đổi: chỉ thay hình, scale con 0.225 để cao ~0.27m
    // trong trận (ShuttleSize 0.72 nhân ở Game), đế dẫn hướng như cầu cũ.
    static readonly string[] ShuttleModelNames = { "White", "Yellow", "Pink", "Red", "RedBlack" };
    // Màu trơn từng lớp đế + ống cắm theo bản Anh duyệt:
    // [đĩa trên, đĩa giữa, vành hoa văn, đáy, ống]
    static readonly Color[][] ShuttleBaseColors =
    {
        new[] { Hex(0xD9DEE6), Hex(0x2B3A55), Hex(0xC1272D), Hex(0x7A1620), Hex(0xF5A800) },
        new[] { Hex(0xFFF3D6), Hex(0x3A2A12), Hex(0xD97706), Hex(0x7A3E00), Hex(0xC1272D) },
        new[] { Hex(0xFFE3EE), Hex(0x4A1530), Hex(0xE75480), Hex(0x8E244D), Hex(0xF5A800) },
        new[] { Hex(0xF6E7D8), Hex(0x2A1215), Hex(0xB91C1C), Hex(0x5E0F16), Hex(0xF5A800) },
        new[] { Hex(0xEDE3D0), Hex(0x20242E), Hex(0xC1272D), Hex(0x5E0F16), Hex(0xF5A800) },
    };
    static Color Hex(int h) => new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f);
    static readonly Dictionary<string, Material> shuttleMatCache = new Dictionary<string, Material>();
    static Material ShuttleMat(string key, Color c, Texture2D tex)
    {
        if (shuttleMatCache.TryGetValue(key, out var m) && m != null) return m;
        m = Mat(c, .42f, tex);
        shuttleMatCache[key] = m;
        return m;
    }
    public static GameObject BuildShuttle(int style)
    {
        int i = Mathf.Clamp(style, 0, ShuttleModelNames.Length - 1);
        try
        {
            var prefab = Resources.Load<GameObject>("Shuttle/Jianzi_" + ShuttleModelNames[i]);
            if (prefab != null)
            {
                var root = new GameObject("Shuttle");
                var model = Object.Instantiate(prefab, root.transform, false);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one * .225f;
                var bc = ShuttleBaseColors[i];
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int k = 0; k < mats.Length; k++)
                    {
                        string n = mats[k] != null ? mats[k].name : "";
                        if (n.Contains("BaseTop")) mats[k] = ShuttleMat(i + "top", bc[0], null);
                        else if (n.Contains("BaseMiddle")) mats[k] = ShuttleMat(i + "mid", bc[1], null);
                        else if (n.Contains("BasePattern")) mats[k] = ShuttleMat(i + "pat", bc[2], null);
                        else if (n.Contains("BaseBottom")) mats[k] = ShuttleMat(i + "bot", bc[3], null);
                        else if (n.Contains("Tube")) mats[k] = ShuttleMat(i + "tube", bc[4], null);
                        else if (n.Contains("FeatherBlack"))
                            mats[k] = ShuttleMat("rbblack", Color.white,
                                Resources.Load<Texture2D>("Shuttle/feather_RedBlackBlack"));
                        else if (n.Contains("FeatherRed"))
                            mats[k] = ShuttleMat("rbred", Color.white,
                                Resources.Load<Texture2D>("Shuttle/feather_RedBlackRed"));
                        else
                            mats[k] = ShuttleMat(i + "feather", Color.white,
                                Resources.Load<Texture2D>("Shuttle/feather_" + ShuttleModelNames[i]));
                    }
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
                return root;
            }
        }
        catch (System.Exception e) { Debug.LogError("BuildShuttle model failed, fallback: " + e); }
        return BuildShuttleProcedural(style);
    }

    // Vietnamese đá cầu shuttle (dự phòng khi thiếu FBX): stacked-disc base + feather fan
    static GameObject BuildShuttleProcedural(int style)
    {
        var root = new GameObject("Shuttle");
        Color feather = style == 1 ? new Color(1f, .86f, .08f) : style == 2 ? new Color(1f, .55f, .75f) :
            style == 3 ? new Color(.95f, .08f, .1f) : Color.white;
        Color baseCol = style == 1 ? new Color(1f, .42f, .05f) : style == 2 ? new Color(1f, .75f, .2f) :
            style == 3 ? new Color(1f, .75f, .1f) : new Color(.15f, .65f, .45f);
        var fMat = Mat(feather, .45f);
        fMat.SetFloat("_Mode", 0);
        // stacked discs
        float[] radii = { .064f, .070f, .064f, .054f };
        for (int i = 0; i < 4; i++)
            Cyl(root.transform, new Vector3(0, .020f + i * .030f, 0), radii[i], .030f,
                Mat(i % 2 == 0 ? baseCol : Color.white, .5f));
        Sphere(root.transform, new Vector3(0, .010f, 0), new Vector3(.125f, .055f, .125f), Mat(baseCol, .5f));
        // feathers: flattened tapered boxes fanned + tilted, two rings
        for (int ring = 0; ring < 2; ring++)
        {
            int n = ring == 0 ? 9 : 7;
            float tilt = ring == 0 ? 31f : 18f;
            float len = ring == 0 ? .235f : .265f;
            for (int i = 0; i < n; i++)
            {
                float a = (i + ring * .5f) / n * Mathf.PI * 2;
                var pivot = new GameObject("feather");
                pivot.transform.SetParent(root.transform, false);
                pivot.transform.localPosition = new Vector3(0, .125f, 0);
                pivot.transform.localRotation = Quaternion.Euler(0, a * Mathf.Rad2Deg, 0) *
                    Quaternion.Euler(tilt, 0, 0);
                var f = Box(pivot.transform, new Vector3(0, len / 2, 0), new Vector3(.072f, len, .009f), fMat);
                // rounded tip
                Sphere(pivot.transform, new Vector3(0, len, 0), new Vector3(.072f, .075f, .011f), fMat);
                // vein
                Box(pivot.transform, new Vector3(0, len / 2, .006f), new Vector3(.008f, len * .92f, .004f),
                    Mat(feather * .82f, .4f));
            }
        }
        root.transform.localScale = Vector3.one * .82f;
        return root;
    }

    // Referee high chair + umbrella (model added by Game)
    public static GameObject BuildRefereeChair()
    {
        var root = new GameObject("RefChair");
        var frame = Mat(new Color(.18f, .42f, .78f), .45f);
        var wood = Mat(new Color(.6f, .42f, .26f), .25f, NoiseTex());
        foreach (var sx in new[] { -.26f, .26f }) foreach (var sz in new[] { -.26f, .26f })
            Cyl(root.transform, new Vector3(sx, .85f, sz), .035f, 1.7f, frame);
        Box(root.transform, new Vector3(0, 1.72f, 0), new Vector3(.66f, .07f, .66f), wood);
        Box(root.transform, new Vector3(0, 2.05f, -.30f), new Vector3(.62f, .62f, .06f), frame);
        for (int i = 0; i < 4; i++)
            Box(root.transform, new Vector3(0, .32f + i * .42f, .34f), new Vector3(.52f, .05f, .16f), wood);
        Box(root.transform, new Vector3(0, .95f, .30f), new Vector3(.56f, .05f, .3f), wood); // footrest
        Cyl(root.transform, new Vector3(0, 2.55f, -.1f), .025f, 1.5f, frame);
        // umbrella red/white sectors
        for (int i = 0; i < 8; i++)
        {
            float a = i / 8f * Mathf.PI * 2;
            var seg = Cone(root.transform, new Vector3(0, 3.02f, -.1f), .95f, .34f,
                Mat(i % 2 == 0 ? new Color(.9f, .22f, .22f) : Color.white, .35f));
            seg.transform.localRotation = Quaternion.Euler(0, a * Mathf.Rad2Deg, 0);
            seg.transform.localScale = new Vector3(1, 1, .42f);
        }
        return root;
    }
}
