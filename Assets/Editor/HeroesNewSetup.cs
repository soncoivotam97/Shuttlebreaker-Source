using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Setup local cho 3 hero moi (Son Ca / Ho Vang / Anh Bay).
// Asset hero o Assets/Resources/HeroesNew (runtime Resources.Load), test scene
// Assets/Scenes/HeroesNewTest.unity, report o Assets/Models/HeroesNew/import-report.txt.
// Khong dung roster/UI/gameplay, khong them scene vao Build Settings.
// Chay tay: menu Shuttlebreaker > Heroes New > Build All
// Batchmode: -executeMethod HeroesNewSetup.BuildAll
public static class HeroesNewSetup
{
    class Hero
    {
        public string Id;          // SonCa / HoVang / AnhBay
        public string Display;     // ten hien thi
        public float Scale;        // scale prefab
        public string SingleTexture; // null neu nhieu texture (HoVang)
        public string IdleClip;    // ten clip idle trong FBX
        public string RunClip;
        public string Fbx => $"Assets/Resources/HeroesNew/{Id}/{Id}.fbx";
        public string Dir => $"Assets/Resources/HeroesNew/{Id}";
    }

    static readonly Hero[] Heroes =
    {
        new Hero { Id = "SonCa",  Display = "Sơn Ca",  Scale = 1.0f,
                   SingleTexture = "Assets/Resources/HeroesNew/SonCa/SonCa_Texture_1024.png",
                   IdleClip = "13_Idle", RunClip = "14_Run" },
        new Hero { Id = "HoVang", Display = "Hổ Vàng", Scale = 0.78f,
                   SingleTexture = null,
                   IdleClip = "00_Idle", RunClip = "00_Run" },
        new Hero { Id = "AnhBay", Display = "Anh Bảy", Scale = 1.18f,
                   SingleTexture = "Assets/Resources/HeroesNew/AnhBay/AnhBay_Texture-AnhVe-1024.png",
                   IdleClip = "13_Idle", RunClip = "14_Run" },
    };

    // 12 chieu: ten state = ten clip trong FBX (da ro nghia, giu nguyen de doi chieu README)
    static readonly string[] SkillClips =
    {
        "01_TangThap", "02_TangCao", "03_DaThuong", "04_PhatCau",
        "05_MocTrenKhong", "06_DapSan", "07_QuetCau", "08_CupCau",
        "09_XoaySatLuoi", "10_CuuCau", "11_PhanCong", "12_Ultimate",
    };

    static readonly StringBuilder Report = new StringBuilder();

    [MenuItem("Shuttlebreaker/Heroes New/Build All")]
    public static void BuildAll()
    {
        Report.Clear();
        Report.AppendLine("HeroesNew import report — " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        AssetDatabase.Refresh();
        foreach (var h in Heroes) SetupHero(h);
        BuildTestScene();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        File.WriteAllText("Assets/Models/HeroesNew/import-report.txt", Report.ToString());
        AssetDatabase.Refresh();
        Debug.Log("[HeroesNew] DONE\n" + Report);
    }

    static void SetupHero(Hero h)
    {
        Report.AppendLine($"\n== {h.Id} ({h.Display}) scale prefab {h.Scale} ==");
        ConfigureTextures(h);
        string rig = ConfigureImporter(h);
        Report.AppendLine("Rig: " + rig);

        var clips = LoadClips(h);
        Report.AppendLine("Clips: " + string.Join(", ",
            clips.OrderBy(c => c.Key).Select(c => $"{c.Key}({c.Value.length:0.00}s)")));

        var materials = BuildMaterials(h);
        var controller = BuildController(h, clips);
        BuildPrefab(h, materials, controller);
    }

    static void ConfigureTextures(Hero h)
    {
        var paths = new List<string>();
        if (h.SingleTexture != null) paths.Add(h.SingleTexture);
        else paths.AddRange(Directory.GetFiles(h.Dir + "/Textures", "*.png")
            .Select(p => p.Replace('\\', '/')));
        foreach (var p in paths)
        {
            var ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (ti == null) { Report.AppendLine("WARN texture importer null: " + p); continue; }
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.maxTextureSize = 1024;
            ti.alphaIsTransparency = p.Contains("Hair") || p.Contains("Eyelash");
            ti.SaveAndReimport();
        }
    }

    // Thu Humanoid truoc; neu avatar khong valid hoac thieu xuong bat buoc thi Generic.
    static string ConfigureImporter(Hero h)
    {
        var mi = AssetImporter.GetAtPath(h.Fbx) as ModelImporter;
        if (mi == null) throw new Exception("ModelImporter null: " + h.Fbx);
        mi.importAnimation = true;
        mi.importBlendShapes = true;
        mi.importCameras = false;
        mi.importLights = false;
        mi.importVisibility = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        // Material external dat ten dung material goc trong FBX (Materials/<ten>.mat)
        // de Unity tu map khi import, ke ca nested prefab chua chay script nay.
        mi.materialName = ModelImporterMaterialName.BasedOnMaterialName;
        mi.materialSearch = ModelImporterMaterialSearch.Everywhere;
        mi.materialLocation = ModelImporterMaterialLocation.External;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        ApplyClipSettings(mi, h);
        mi.SaveAndReimport();

        var avatar = AssetDatabase.LoadAllAssetsAtPath(h.Fbx).OfType<Avatar>().FirstOrDefault();
        var mapped = (mi.humanDescription.human ?? new HumanBone[0])
            .Select(b => b.humanName).ToList();
        string[] required = { "Hips", "Spine", "Head",
            "LeftUpperArm", "LeftLowerArm", "LeftHand",
            "RightUpperArm", "RightLowerArm", "RightHand",
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
            "RightUpperLeg", "RightLowerLeg", "RightFoot" };
        var missing = required.Where(r => !mapped.Contains(r)).ToList();
        bool ok = avatar != null && avatar.isValid && avatar.isHuman && missing.Count == 0;
        Report.AppendLine($"Humanoid attempt: avatar={(avatar == null ? "null" : $"valid={avatar.isValid} human={avatar.isHuman}")}, mapped={mapped.Count} bones [{string.Join(",", mapped)}], missing=[{string.Join(",", missing)}]");
        if (ok) return "Humanoid (avatar valid, du xuong bat buoc)";

        mi.animationType = ModelImporterAnimationType.Generic;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        ApplyClipSettings(mi, h);
        mi.SaveAndReimport();
        return "Generic (Humanoid khong map sach — xem dong tren)";
    }

    static void ApplyClipSettings(ModelImporter mi, Hero h)
    {
        var clips = mi.defaultClipAnimations;
        foreach (var c in clips)
        {
            // Ten take dang "Boy_Armature|01_TangThap" -> "01_TangThap"
            int bar = c.name.LastIndexOf('|');
            if (bar >= 0) c.name = c.name.Substring(bar + 1);
            bool loop = c.name == h.IdleClip || c.name == h.RunClip;
            c.loopTime = loop;
            c.loopPose = loop;
            // In-place: khoa root XZ/rotation, giu cao do goc (nhay len duoc)
            c.lockRootPositionXZ = true;
            c.keepOriginalPositionXZ = false;
            c.lockRootRotation = true;
            c.keepOriginalOrientation = false;
            c.lockRootHeightY = false;
            c.keepOriginalPositionY = true;
            c.heightFromFeet = false;
        }
        mi.clipAnimations = clips;
    }

    static Dictionary<string, AnimationClip> LoadClips(Hero h)
    {
        var dict = new Dictionary<string, AnimationClip>();
        foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(h.Fbx).OfType<AnimationClip>())
        {
            if (clip.name.StartsWith("__preview__")) continue;
            dict[clip.name] = clip;
        }
        foreach (var name in SkillClips.Concat(new[] { h.IdleClip, h.RunClip }))
            if (!dict.ContainsKey(name))
                Report.AppendLine("WARN thieu clip: " + name + " (co: " + string.Join(",", dict.Keys) + ")");
        return dict;
    }

    static string Norm(string s) =>
        new string(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    static Texture2D PickTexture(Hero h, string materialName)
    {
        if (h.SingleTexture != null)
            return AssetDatabase.LoadAssetAtPath<Texture2D>(h.SingleTexture);
        // HoVang: map theo tu khoa trong ten material goc
        string m = Norm(materialName);
        var files = Directory.GetFiles(h.Dir + "/Textures", "*.png");
        // Uu tien khop dai nhat (Skin_Head truoc Skin, Eyelash truoc Eye)
        string best = null; int bestLen = -1;
        foreach (var f in files)
        {
            string key = Norm(Path.GetFileNameWithoutExtension(f).Replace("_Diffuse", ""));
            if (m.Contains(key) && key.Length > bestLen) { best = f; bestLen = key.Length; }
        }
        if (best == null)
        {
            // fallback theo tu khoa tho
            var map = new Dictionary<string, string>
            {
                ["eyelash"] = "Eyelash_Diffuse.png", ["eye"] = "Eye_Diffuse.png",
                ["hair"] = "Hair_Diffuse.png", ["hoodie"] = "Hoodie_Diffuse.png",
                ["nail"] = "Nails_Diffuse.png", ["pant"] = "Pants_Diffuse.png",
                ["sneaker"] = "Sneakers_Diffuse.png", ["shoe"] = "Sneakers_Diffuse.png",
                ["head"] = "Skin_Head_Diffuse.png", ["arm"] = "Skin_Arm_Diffuse.png",
                ["leg"] = "Skin_Leg_Diffuse.png", ["body"] = "Skin_Body_Diffuse.png",
                ["skin"] = "Skin_Body_Diffuse.png",
            };
            foreach (var kv in map)
                if (m.Contains(kv.Key)) { best = h.Dir + "/Textures/" + kv.Value; break; }
        }
        if (best == null) Report.AppendLine($"WARN khong map duoc texture cho material '{materialName}'");
        return best == null ? null
            : AssetDatabase.LoadAssetAtPath<Texture2D>(best.Replace('\\', '/'));
    }

    static Dictionary<string, Material> BuildMaterials(Hero h)
    {
        string matDir = h.Dir + "/Materials";
        Directory.CreateDirectory(matDir);
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(h.Fbx);
        var names = new SortedSet<string>();
        foreach (var r in src.GetComponentsInChildren<Renderer>(true))
            foreach (var m in r.sharedMaterials)
                if (m != null) names.Add(m.name);
        Report.AppendLine("Material goc trong FBX: " + string.Join(", ", names));

        var result = new Dictionary<string, Material>();
        var shader = Shader.Find("Standard");
        foreach (var name in names)
        {
            string safe = string.Concat(name.Select(ch =>
                char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' ? ch : '_'));
            string path = $"{matDir}/{safe}.mat"; // ten = material goc FBX, xem ConfigureImporter
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            var tex = PickTexture(h, name);
            mat.SetTexture("_MainTex", tex);
            mat.SetColor("_Color", Color.white);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Glossiness", 0.15f);
            bool cutout = Norm(name).Contains("hair") || Norm(name).Contains("eyelash");
            if (cutout)
            {
                mat.SetFloat("_Mode", 1f); // Cutout
                mat.SetFloat("_Cutoff", 0.5f);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = 2450;
            }
            else
            {
                mat.SetFloat("_Mode", 0f);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.renderQueue = -1;
            }
            EditorUtility.SetDirty(mat);
            result[name] = mat;
            Report.AppendLine($"  mat {name} -> {(tex == null ? "(khong texture)" : tex.name)}" +
                              (cutout ? " [alpha cutout]" : ""));
        }
        AssetDatabase.SaveAssets();
        return result;
    }

    // Luu y: controller YAML hien tai giu placeholder clip rong (HeroesNew/Placeholders)
    // de runtime AnimatorOverrideController map clip that tu FBX (Game.HeroesNew.cs).
    // Chay Build All se thay bang controller motion that; runtime map theo ten clip
    // goc (13_Idle/00_Run/01_...) nen van dung, placeholder thanh thua nhung vo hai.
    static AnimatorController BuildController(Hero h, Dictionary<string, AnimationClip> clips)
    {
        string path = $"{h.Dir}/{h.Id}_Controller.controller"; // hau to tranh trung duong dan Resources voi FBX
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null)
            AssetDatabase.DeleteAsset(path);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        var sm = ctrl.layers[0].stateMachine;
        AnimatorState idleState = null;
        var order = new List<(string state, string clip)>
        {
            ("Idle", h.IdleClip), ("Run", h.RunClip),
        };
        order.AddRange(SkillClips.Select(s => (s, s)));
        foreach (var (stateName, clipName) in order)
        {
            var st = sm.AddState(stateName);
            if (clips.TryGetValue(clipName, out var clip)) st.motion = clip;
            else Report.AppendLine("WARN controller thieu clip " + clipName);
            if (stateName == "Idle") idleState = st;
        }
        if (idleState != null) sm.defaultState = idleState;
        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        Report.AppendLine("Controller: " + path + " (states Idle/Run + 12 chieu, default Idle; code goi animator.Play(tenState))");
        return ctrl;
    }

    static void BuildPrefab(Hero h, Dictionary<string, Material> materials, AnimatorController ctrl)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(h.Fbx);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
        go.name = h.Id;
        go.transform.position = Vector3.zero;
        go.transform.rotation = Quaternion.identity;
        go.transform.localScale = Vector3.one * h.Scale;

        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && materials.TryGetValue(mats[i].name, out var replacement))
                    mats[i] = replacement;
            r.sharedMaterials = mats;
            if (r is SkinnedMeshRenderer smr)
            {
                smr.updateWhenOffscreen = true; // tranh mat mesh khi pose ra ngoai bounds
            }
        }

        var animator = go.GetComponent<Animator>();
        if (animator == null) animator = go.AddComponent<Animator>();
        animator.runtimeAnimatorController = ctrl;
        animator.applyRootMotion = false; // in-place, gameplay tu di chuyen root
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var avatar = AssetDatabase.LoadAllAssetsAtPath(h.Fbx).OfType<Avatar>().FirstOrDefault();
        if (avatar != null) animator.avatar = avatar;

        // Do chieu cao thuc te sau scale (bounds renderer o rest pose)
        var bounds = new Bounds(go.transform.position, Vector3.zero);
        bool first = true;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (first) { bounds = r.bounds; first = false; }
            else bounds.Encapsulate(r.bounds);
        }
        Report.AppendLine($"Prefab bounds (rest): size={bounds.size} minY={bounds.min.y:0.000} maxY={bounds.max.y:0.000}");

        string path = $"{h.Dir}/{h.Id}_Prefab.prefab"; // hau to tranh trung duong dan Resources voi FBX
        PrefabUtility.SaveAsPrefabAsset(go, path);
        UnityEngine.Object.DestroyImmediate(go);
        Report.AppendLine("Prefab: " + path);
    }

    // ---------- Test scene (khong vao Build Settings) ----------
    [MenuItem("Shuttlebreaker/Heroes New/Build Test Scene + Screenshot")]
    public static void BuildTestScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        scene.name = "HeroesNewTest";

        string matDir = "Assets/Models/HeroesNew/TestScene";
        Directory.CreateDirectory(matDir);
        Material SceneMat(string name, Color color, float alpha = 1f)
        {
            string p = $"{matDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, p); }
            color.a = alpha;
            m.SetColor("_Color", color);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Glossiness", 0.1f);
            if (alpha < 1f)
            {
                m.SetFloat("_Mode", 3f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_ALPHABLEND_ON");
                m.renderQueue = 3000;
            }
            EditorUtility.SetDirty(m);
            return m;
        }
        var courtMat = SceneMat("Court", new Color(0.16f, 0.55f, 0.45f));
        var lineMat = SceneMat("Line", Color.white);
        var netMat = SceneMat("Net", new Color(0.1f, 0.1f, 0.12f), 0.45f);
        var postMat = SceneMat("Post", new Color(0.85f, 0.25f, 0.2f));

        GameObject Box(string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = name; b.transform.position = pos; b.transform.localScale = scale;
            b.GetComponent<Renderer>().sharedMaterial = mat;
            return b;
        }
        // San + vach
        Box("Court", new Vector3(0, -0.05f, 0), new Vector3(11f, 0.1f, 7f), courtMat);
        Box("LineFront", new Vector3(0, 0.005f, 2.6f), new Vector3(8.4f, 0.01f, 0.08f), lineMat);
        Box("LineBack", new Vector3(0, 0.005f, -2.6f), new Vector3(8.4f, 0.01f, 0.08f), lineMat);
        Box("LineLeft", new Vector3(-4.2f, 0.005f, 0), new Vector3(0.08f, 0.01f, 5.2f), lineMat);
        Box("LineRight", new Vector3(4.2f, 0.005f, 0), new Vector3(0.08f, 0.01f, 5.2f), lineMat);
        Box("LineCenter", new Vector3(0, 0.005f, -1.5f), new Vector3(8.4f, 0.01f, 0.06f), lineMat);
        // Luoi phia sau hero
        Box("Net", new Vector3(0, 0.72f, -1.5f), new Vector3(7.6f, 1.15f, 0.02f), netMat);
        Box("NetTape", new Vector3(0, 1.32f, -1.5f), new Vector3(7.6f, 0.07f, 0.04f), lineMat);
        foreach (float x in new[] { -3.9f, 3.9f })
        {
            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.name = "NetPost"; post.transform.position = new Vector3(x, 0.75f, -1.5f);
            post.transform.localScale = new Vector3(0.07f, 0.75f, 0.07f);
            post.GetComponent<Renderer>().sharedMaterial = postMat;
        }

        // 3 hero: Son Ca Idle, Ho Vang pose Moc tren khong (frame cham 21/24fps), Anh Bay Idle
        var poses = new Dictionary<string, (string clip, float t)>
        {
            ["SonCa"] = ("13_Idle", 1.0f),
            ["HoVang"] = ("05_MocTrenKhong", 21f / 24f),
            ["AnhBay"] = ("13_Idle", 1.0f),
        };
        float[] xs = { -1.75f, 0f, 1.75f };
        for (int i = 0; i < Heroes.Length; i++)
        {
            var h = Heroes[i];
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{h.Dir}/{h.Id}_Prefab.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = h.Id;
            go.transform.position = new Vector3(xs[i], 0f, 0f);
            go.transform.rotation = Quaternion.identity; // FBX mat huong +Z, camera o +Z
            // Unpack de pose tinh duoc luu thang vao scene
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely,
                InteractionMode.AutomatedAction);
            var (clipName, t) = poses[h.Id];
            var clip = AssetDatabase.LoadAllAssetsAtPath(h.Fbx).OfType<AnimationClip>()
                .FirstOrDefault(c => c.name == clipName);
            if (clip != null)
            {
                clip.SampleAnimation(go, t);
                Report.AppendLine($"Scene pose {h.Id}: {clipName} @ {t:0.00}s");
            }
            else Report.AppendLine($"WARN scene pose thieu clip {clipName} cho {h.Id}");

            var label = new GameObject("Label_" + h.Id);
            label.transform.position = new Vector3(xs[i], 1.85f, 0f);
            var tm = label.AddComponent<TextMesh>();
            tm.text = h.Display;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.characterSize = 0.09f;
            tm.fontSize = 64;
            tm.color = new Color(0.05f, 0.15f, 0.35f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null) { tm.font = font; label.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
        }

        var lightGo = new GameObject("Directional Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.25f;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.65f);

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        camGo.transform.position = new Vector3(0f, 1.55f, 5.6f);
        camGo.transform.LookAt(new Vector3(0f, 0.85f, 0f));
        cam.fieldOfView = 42f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.8f, 0.92f);

        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/HeroesNewTest.unity");
        Report.AppendLine("Scene: Assets/Scenes/HeroesNewTest.unity (khong them vao Build Settings)");

        Screenshot(cam);
    }

    static void Screenshot(Camera cam)
    {
        string outPath = Environment.GetEnvironmentVariable("HEROES_SCREENSHOT");
        if (string.IsNullOrEmpty(outPath))
            outPath = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../../your_files/heroes-new-unity-test.png"));
        Directory.CreateDirectory(Path.GetDirectoryName(outPath));
        const int W = 1600, H = 900;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render(); // warmup shader compile
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(tex);
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);
        Report.AppendLine("Screenshot: " + outPath);
        Debug.Log("[HeroesNew] Screenshot -> " + outPath);
    }
}
