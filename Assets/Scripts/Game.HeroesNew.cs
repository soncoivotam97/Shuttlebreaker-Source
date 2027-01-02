using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Runtime helper cho 4 hero moi (roster v1.15.5):
//   ci 0 = Son Ca, 1 = Ho Vang, 2 = Anh Bay, 3 = Tieu Mai (thay Chi Dai).
// Asset o Assets/Resources/HeroesNew/<Id>/ (prefab + controller + FBX + material/texture).
//
// Cach animation chay: controller YAML chua the tham chieu clip sub-asset trong FBX
// (fileID chi co sau khi Unity import that), nen moi state Idle/Run/01..12 dang giu
// 1 placeholder clip rong cung ten o HeroesNew/Placeholders. Luc dung model,
// AnimatorOverrideController de clip that (Resources.LoadAll<AnimationClip> tu FBX)
// len dung placeholder do. AnimatorOverrideController chi override theo clip goc,
// khong theo ten state, nen thieu placeholder la khong map duoc.
//
// Model tra ve: root o mat dat giua hai chan, mat huong +Z, caller tu dat
// position/rotation (dung ghi de localScale, scale da tinh theo targetHeight).
public partial class Game
{
    // v1.15.3: logcat xac nhan den man hinh do component Game loi
    // serialization layout, khong phai HeroesNew. Bat lai model hero moi.
    public const bool EnableNewHeroModels = true;
    static readonly string[] NewHeroIds = { "SonCa", "HoVang", "AnhBay", "TieuMai" };

    // Chieu cao trong game o scale prefab goc. Tieu Mai FBX rest cao 1.00m,
    // root o chan; BuildHeroModel scale len 1.18 tran / 1.88 lobby nhu hero khac,
    // AlignHeroFeet can day mesh ve goc wrapper de chan cham buc/san.
    static readonly float[] NewHeroBaseHeights = { 1.18f, 1.35f, 1.18f, 1.00f };

    // Ten state trong controller = ten clip chieu; Idle/Run la state rieng
    // (clip goc trong FBX la 13_Idle/14_Run hoac 00_Idle/00_Run tuy hero).
    public static readonly string[] NewHeroClipStates =
    {
        "Idle", "Run",
        "01_TangThap", "02_TangCao", "03_DaThuong", "04_PhatCau",
        "05_MocTrenKhong", "06_DapSan", "07_QuetCau", "08_CupCau",
        "09_XoaySatLuoi", "10_CuuCau", "11_PhanCong", "12_Ultimate",
    };

    static readonly Dictionary<int, Dictionary<string, AnimationClip>> newHeroClipCache =
        new Dictionary<int, Dictionary<string, AnimationClip>>();
    static readonly Texture2D[] heroAvatarCache = new Texture2D[8];

    public bool IsNewHero(int ci) => EnableNewHeroModels && ci >= 0 && ci < NewHeroIds.Length;

    // Chieu cao chuan cua hero o scale prefab; truyen vao BuildHeroModel khi
    // muon dung dung ti le goc (tran: Son/Anh 1.18, Ho 1.35).
    public float HeroBaseHeight(int ci) => IsNewHero(ci) ? NewHeroBaseHeights[ci] : 1.18f;

    // Do dai clip that (giay) de gameplay tinh nhip; 0 neu khong phai hero moi/khong co clip.
    public float HeroClipDuration(int ci, string state)
    {
        if (!IsNewHero(ci)) return 0f;
        string s = StateForClipName(state);
        var clips = LoadNewHeroClips(ci);
        return s != null && clips != null && clips.TryGetValue(s, out var clip) && clip != null
            ? clip.length : 0f;
    }

    // Dung model hero moi cao dung targetHeight (don vi game). Vi du:
    //   tran:  BuildHeroModel(ci, HeroBaseHeight(ci), out anim)
    //   lobby: BuildHeroModel(ci, 1.55f, out anim)  // ca 3 hero cung cao 1.55
    // Tra null (animator = null) neu ci khong phai hero moi hoac thieu
    // prefab/controller/clip, de caller fallback model cu (Glb.BuildCharacter).
    public GameObject BuildHeroModel(int ci, float targetHeight, out Animator animator)
    {
        animator = null;
        if (!IsNewHero(ci)) return null;
        string id = NewHeroIds[ci];
        GameObject go = null;
        try
        {
            // v1.15.6 FIX ANIMATION: dung FBX truc tiep, Animator PHAI o
            // goc FBX vi duong dan xuong trong clip tinh tu goc FBX.
            // Ban cu Animator o wrapper prefab (ngoai FBX) -> binding
            // khong khop -> 4 hero moi dung im truot san (video Anh test).
            var fbx = Resources.Load<GameObject>($"HeroesNew/{id}/{id}");
            var clips = LoadNewHeroClips(ci);
            if (fbx == null || clips == null || clips.Count < NewHeroClipStates.Length)
            {
                Debug.LogWarning($"[HeroesNew] Thieu asset {id}: fbx={fbx != null} " +
                    $"clips={(clips == null ? 0 : clips.Count)}/{NewHeroClipStates.Length}");
                return null;
            }
            var inner = Instantiate(fbx);
            inner.name = id + "_FBX";
            go = new GameObject(id);
            inner.transform.SetParent(go.transform, false);
            float want = targetHeight > 0f ? targetHeight : NewHeroBaseHeights[ci];
            float s = want / NewHeroBaseHeights[ci];
            go.transform.localScale = new Vector3(s, s, s);
            Animator chosen = inner.GetComponent<Animator>();
            if (chosen == null) chosen = inner.AddComponent<Animator>();
            foreach (var a in go.GetComponentsInChildren<Animator>(true))
                if (a != chosen) { a.enabled = false; Destroy(a); }
            chosen.runtimeAnimatorController = null;
            chosen.avatar = null;
            chosen.applyRootMotion = false;
            chosen.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            chosen.enabled = true;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                smr.updateWhenOffscreen = true;
            var driver = go.AddComponent<HeroAnimDriver>();
            driver.Init(chosen, clips);
            animator = chosen;
            driver.Play("Idle", 0f, 1f);
            AlignHeroFeet(go, chosen);
            return go;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[HeroesNew] BuildHeroModel({ci}) loi: {e.Message}");
            if (go != null) Destroy(go);
            animator = null;
            return null;
        }
    }

    // Phat 1 state ngay (khong crossfade, de dung nhip cham cau):
    //   state: "Idle" | "Run" | "01_TangThap" .. "12_Ultimate"
    //          (nhan ca ten clip goc 13_Idle/00_Run...).
    //   normalizedTime: 0..1 trong clip, vd frame cham 21/49 -> 0.4286;
    //          Idle/Run loop nen truyen pha lech nhau giua cac ghe duoc.
    //   speed: he so toc do Animator (1 = goc, 1.4-1.8 cho chieu danh,
    //          0 = dung yen o normalizedTime).
    public void PlayHeroClip(Animator animator, string state, float normalizedTime, float speed)
    {
        if (animator == null) return;
        string s = StateForClipName(state);
        if (s == null) return;
        var driver = animator.GetComponentInParent<HeroAnimDriver>();
        if (driver != null) { driver.Play(s, normalizedTime, speed); return; }
        animator.enabled = true;
        animator.applyRootMotion = false;
        animator.speed = Mathf.Max(0f, speed);
        animator.Play(s, 0, Mathf.Max(0f, normalizedTime));
        animator.Update(0f);
    }

    // Can inner FBX mot lan theo bounds Idle: day mesh = y0 cua wrapper,
    // tam XZ = 0. Wrapper la diem chan dat len buc/san, khong phu thuoc
    // root offset tung FBX (Son/Anh lun, Ho bay o lobby v1.15.4).
    static void AlignHeroFeet(GameObject go, Animator animator)
    {
        if (go == null || animator == null) return;
        go.transform.position = Vector3.zero;
        go.transform.rotation = Quaternion.identity;
        bool any = false; var b = new Bounds();
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        if (!any || b.size.y < .1f || b.size.y > 4f) return;
        Transform inner = animator.transform;
        if (inner == go.transform) return;
        Vector3 shift = new Vector3(-b.center.x, -b.min.y, -b.center.z);
        inner.position += shift;
    }

    // Avatar chan dung 512x512 (avatar_char0..7, roster 8).
    // UI thuong dung MenuTex("avatar_char"+ci) de an ban hot-update neu co;
    // ham nay doc thang Resources khi can ngoai UI.
    public Texture2D HeroAvatarTex(int ci)
    {
        if (ci < 0 || ci > 7) return null;
        if (heroAvatarCache[ci] == null)
            heroAvatarCache[ci] = Resources.Load<Texture2D>("Textures/MenuV2/avatar_char" + ci);
        return heroAvatarCache[ci];
    }

    // "13_Idle"/"00_Run"/"Boy_Armature|05_MocTrenKhong" -> "Idle"/"Run"/"05_MocTrenKhong".
    // Tra null neu khong phai 14 state (vd clip timeline 00_Timeline_12Chieu, __preview__).
    static string StateForClipName(string clipName)
    {
        if (string.IsNullOrEmpty(clipName)) return null;
        string n = clipName.Trim();
        int bar = n.LastIndexOf('|');
        if (bar >= 0) n = n.Substring(bar + 1).Trim();
        foreach (var s in NewHeroClipStates)
            if (n == s) return s;
        if (n.EndsWith("_Idle")) return "Idle";
        if (n.EndsWith("_Run")) return "Run";
        foreach (var s in NewHeroClipStates)
            if (s.Length > 3 && n.EndsWith(s)) return s; // vd tien to armature con sot
        return null;
    }

    static Dictionary<string, AnimationClip> LoadNewHeroClips(int ci)
    {
        if (newHeroClipCache.TryGetValue(ci, out var cached) && cached != null && cached.Count > 0)
            return cached;
        string id = NewHeroIds[ci];
        var dict = new Dictionary<string, AnimationClip>();
        var all = Resources.LoadAll<AnimationClip>($"HeroesNew/{id}/{id}");
        if (all != null)
        {
            foreach (var clip in all)
            {
                if (clip == null || clip.name.StartsWith("__preview__")) continue;
                string state = StateForClipName(clip.name);
                if (state == null) continue;
                // Uu tien clip ten dung state, khong ghi de bang ban trung ten la
                if (!dict.ContainsKey(state) || clip.name == state)
                    dict[state] = clip;
            }
        }
        if (dict.Count > 0) newHeroClipCache[ci] = dict;
        return dict;
    }

}

// Phat AnimationClip FBX truc tiep qua PlayableGraph gan Animator.
// Moi lan Play tao graph moi (clip ngan, tan suat thap), huy graph cu.
public sealed class HeroAnimDriver : MonoBehaviour
{
    Animator animator;
    Dictionary<string, AnimationClip> clips;
    PlayableGraph graph;
    AnimationClipPlayable playable;
    string current = "";
    readonly List<KeyValuePair<Transform, float>> idleSpine =
        new List<KeyValuePair<Transform, float>>();

    public void Init(Animator anim, Dictionary<string, AnimationClip> map)
    {
        animator = anim; clips = map;
        idleSpine.Clear();
        if (animator == null) return;
        // Clip Idle goc ca 4 hero moi deu khom lung. Gom chuoi hong/lung/co
        // theo ten xuong tung rig de LateUpdate keo thang rieng khi Idle.
        foreach (var t in animator.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            float w = 0f;
            if (n.EndsWith("hips") || n == "hip" || n == "pelvis") w = .18f;
            else if (n.Contains("spine") || n == "waist") w = .62f;
            else if (n.Contains("neck") && !n.Contains("twist")) w = .20f;
            if (w > 0f) idleSpine.Add(new KeyValuePair<Transform, float>(t, w));
        }
        float sum = 0f;
        foreach (var p in idleSpine) sum += p.Value;
        if (sum > 0f)
            for (int i = 0; i < idleSpine.Count; i++)
                idleSpine[i] = new KeyValuePair<Transform, float>(
                    idleSpine[i].Key, idleSpine[i].Value / sum);
    }

    public void Play(string state, float normalizedTime, float speed)
    {
        if (animator == null || clips == null ||
            !clips.TryGetValue(state, out var clip) || clip == null) return;
        if (graph.IsValid()) graph.Destroy();
        animator.enabled = true;
        animator.applyRootMotion = false;
        playable = AnimationPlayableUtilities.PlayClip(animator, clip, out graph);
        graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        float t = Mathf.Clamp01(normalizedTime) * clip.length;
        playable.SetTime(t);
        playable.SetSpeed(Mathf.Max(0f, speed));
        if (state == "Idle" || state == "Run")
            playable.SetDuration(double.PositiveInfinity);
        graph.Evaluate(0f);
        current = state;
    }

    // Tu Evaluate moi frame: graph khong phu thuoc Animator controller
    // (controller null) nen khong bi dung im neu Animator khong tu cap nhat.
    void Update() { if (graph.IsValid()) graph.Evaluate(Time.deltaTime); }

    // Chi Idle: xoay chuoi lung nguoc huong khom tong 16 do quanh truc
    // phai cua nhan vat (mat huong +Z local). Graph Evaluate o Update da
    // dat lai pose clip moi frame nen khong cong don; Run/chieu khong sua.
    void LateUpdate()
    {
        if (current != "Idle" || idleSpine.Count == 0) return;
        Vector3 axis = transform.right;
        foreach (var p in idleSpine)
            if (p.Key != null)
                p.Key.rotation = Quaternion.AngleAxis(-16f * p.Value, axis) * p.Key.rotation;
    }

    void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }
}
