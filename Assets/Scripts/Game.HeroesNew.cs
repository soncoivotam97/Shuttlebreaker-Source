using System;
using System.Collections.Generic;
using UnityEngine;

// Runtime helper cho 3 hero moi (roster v1.15.0):
//   ci 0 = Son Ca, 1 = Ho Vang, 2 = Anh Bay, 3 = Chi Dai (model cu, khong qua day).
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
    // v1.15.2 isolation: HeroesNew is removed from Resources because
    // v1.15.0/v1.15.1 hang before Loading on both test phones. Keep the
    // roster/combo code, but use the old Glb fallback models until the
    // FBX/controller assets are re-imported and verified in Unity.
    public const bool EnableNewHeroModels = false;
    static readonly string[] NewHeroIds = { "SonCa", "HoVang", "AnhBay" };

    // Chieu cao trong game o scale prefab goc (Son Ca 1.0 / Ho Vang 0.78 / Anh Bay 1.18).
    // Ho Vang co tinh cao hon hai hero kia khi dung chieu cao chuan nay.
    static readonly float[] NewHeroBaseHeights = { 1.18f, 1.35f, 1.18f };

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
    static readonly Texture2D[] heroAvatarCache = new Texture2D[4];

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
            var prefab = Resources.Load<GameObject>($"HeroesNew/{id}/{id}_Prefab");
            var baseCtrl = Resources.Load<RuntimeAnimatorController>($"HeroesNew/{id}/{id}_Controller");
            var clips = LoadNewHeroClips(ci);
            if (prefab == null || baseCtrl == null || clips == null || clips.Count < NewHeroClipStates.Length)
            {
                Debug.LogWarning($"[HeroesNew] Thieu asset {id}: prefab={prefab != null} " +
                    $"controller={baseCtrl != null} clips={(clips == null ? 0 : clips.Count)}/{NewHeroClipStates.Length}");
                return null;
            }

            go = Instantiate(prefab);
            go.name = id;

            float baseScale = go.transform.localScale.x;
            if (Mathf.Abs(baseScale) < 0.0001f) baseScale = 1f;
            float want = targetHeight > 0f ? targetHeight : NewHeroBaseHeights[ci];
            float s = baseScale * want / NewHeroBaseHeights[ci];
            go.transform.localScale = new Vector3(s, s, s);

            // Prefab hien tai la wrapper + nested FBX: Animator dung duong dan
            // xuong cua clip nam o root FBX (con), khong phai wrapper. Neu sau
            // nay HeroesNewSetup dung lai prefab (root = FBX) thi lay root.
            Animator chosen = null;
            foreach (var a in go.GetComponentsInChildren<Animator>(true))
            {
                if (a.gameObject != go) { chosen = a; break; }
                if (chosen == null) chosen = a;
            }
            if (chosen == null)
            {
                Debug.LogWarning($"[HeroesNew] {id} khong co Animator trong prefab/FBX");
                Destroy(go);
                return null;
            }
            foreach (var a in go.GetComponentsInChildren<Animator>(true))
                if (a != chosen) { a.enabled = false; Destroy(a); }

            if (chosen.avatar == null)
            {
                var avatars = Resources.LoadAll<Avatar>($"HeroesNew/{id}/{id}");
                if (avatars != null && avatars.Length > 0) chosen.avatar = avatars[0];
            }

            var ov = new AnimatorOverrideController(baseCtrl);
            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            ov.GetOverrides(overrides);
            int mapped = 0;
            for (int i = 0; i < overrides.Count; i++)
            {
                var original = overrides[i].Key;
                if (original == null) continue;
                string state = StateForClipName(original.name);
                if (state != null && clips.TryGetValue(state, out var real) && real != null)
                {
                    overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(original, real);
                    mapped++;
                }
            }
            ov.ApplyOverrides(overrides);
            if (mapped < NewHeroClipStates.Length)
            {
                Debug.LogWarning($"[HeroesNew] {id} chi map duoc {mapped}/{NewHeroClipStates.Length} clip, fallback model cu");
                Destroy(ov);
                Destroy(go);
                return null;
            }

            chosen.runtimeAnimatorController = ov;
            chosen.applyRootMotion = false; // clip in-place, gameplay tu di chuyen root
            chosen.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            chosen.enabled = true;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                smr.updateWhenOffscreen = true; // pose ra ngoai bounds khong mat mesh

            var cleanup = go.AddComponent<HeroOverrideCleanup>();
            cleanup.ctrl = ov;

            animator = chosen;
            animator.Play("Idle", 0, 0f);
            animator.Update(0f); // pose Idle ngay de bounds/chan dung truoc frame dau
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
        animator.enabled = true;
        animator.applyRootMotion = false;
        animator.speed = Mathf.Max(0f, speed);
        animator.Play(s, 0, Mathf.Max(0f, normalizedTime));
        animator.Update(0f);
    }

    // Avatar chan dung 512x512 (avatar_char0..3, chi 3 hero moi + Chi Dai).
    // UI thuong dung MenuTex("avatar_char"+ci) de an ban hot-update neu co;
    // ham nay doc thang Resources khi can ngoai UI.
    public Texture2D HeroAvatarTex(int ci)
    {
        if (ci < 0 || ci > 3) return null;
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

// AnimatorOverrideController tao luc runtime khong tu huy theo GameObject,
// nen gan component nay vao root model de huy cung luc Destroy(model).
public sealed class HeroOverrideCleanup : MonoBehaviour
{
    public AnimatorOverrideController ctrl;
    void OnDestroy() { if (ctrl != null) Destroy(ctrl); }
}
