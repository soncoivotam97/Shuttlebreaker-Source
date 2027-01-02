using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// Hot data update (không cài APK): tải bundle zip từ GitHub Release,
// verify SHA-256, giải nén an toàn vào persistentDataPath/hot, áp dụng ngay.
// Bundle chứa: config.json (tuning + nhân vật + map), Models/*.bytes (GLB),
// Weights/*.bytes, Textures/** (jpg/png). Code/logic mới vẫn cần APK.
public static class HotStore
{
    // Khớp ProjectSettings.asset (bundleVersion/AndroidBundleVersionCode);
    // BuildScript không ghi đè version nên hai nơi này phải tự khớp.
    public const int AppVersionCode = 75;
    public const string AppVersionName = "1.15.6";
    public const string ManifestUrl =
        "https://raw.githubusercontent.com/soncoivotam97/Shuttlebreaker/main/unity-hot.json";
    // Hot v4 (và cũ hơn) làm trắng nhân vật/đen map trên POCO: backdrop alpha
    // RGB đen + cache texture bị huỷ khi áp dụng. Chặn hẳn, rollback về dữ
    // liệu gốc trong APK; chỉ nhận bundle mới từ v5 trở lên.
    public const int BlockedContentVersion = 4;
    public static bool RolledBackBlocked { get; private set; }

    [Serializable] public class Manifest
    {
        public int contentVersion; public int minAppVersionCode;
        public string bundleUrl = ""; public string sha256 = "";
        public long size; public string notes = "";
    }
    [Serializable] public class Tuning
    {
        // vật lý đá cầu: gravity, tốc độ rơi cuối (lông hãm), drag bậc hai k, tốc độ hãm lông
        public float gravity = -8.6f, terminalVelocity = 3.7f;
        public float dragUp = .13f, dragDown = 2.4f;
        public float windScale = 1f, playerSpeedMul = 1f, aiSpeedMul = 1f, hypeGainMul = 1f;
    }
    [Serializable] public class CharCfg
    {
        public string name = "", cls = "", num = "", passive = "", hero = "", colorHex = "";
        public float speed, jump, power, control;
        public int heroType = -1; // nhân vật thêm: 0..3 = loại passive/hero có sẵn
    }
    [Serializable] public class MapCfg
    {
        public string name = "";
        public string grassHex = "", courtHex = "", lineHex = "", skyHex = "", fogHex = "",
            sunHex = "", waterHex = "", treeHex = "", trunkHex = "";
        public float fogDensity = -1f, windBase = -1f;
        public string grassTexture = "", courtTexture = "";
    }
    [Serializable] public class Config
    {
        public int contentVersion; public string notes = "";
        public Tuning tuning = new Tuning();
        public CharCfg[] chars; public MapCfg[] maps;
    }

    public static int InstalledVersion { get; private set; }
    public static string InstalledNotes { get; private set; } = "";
    public static Config Current { get; private set; }
    public static float[] WindBase = { .35f, .18f, .85f, .45f, .65f };

    static string Root => Path.Combine(Application.persistentDataPath, "hot");
    static string CurDir => Path.Combine(Root, "current");
    static string BakDir => Path.Combine(Root, "backup");
    static string StageDir => Path.Combine(Root, "staging");
    static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();
    static readonly HashSet<Texture2D> hotTextures = new HashSet<Texture2D>();
    static readonly Dictionary<string, byte[]> byteCache = new Dictionary<string, byte[]>();

    public static void ClearCaches()
    {
        // CHỈ huỷ texture nạp từ file hot. Texture Resources (nhân vật/logo/
        // icon/map gốc) mà Destroy thì Resources.Load trả lại object đã huỷ
        // -> nhân vật trắng, map đen. Đây là gốc lỗi khi áp hot v4.
        foreach (var t in hotTextures) if (t != null) UnityEngine.Object.Destroy(t);
        hotTextures.Clear();
        texCache.Clear(); byteCache.Clear();
    }
    static int ReadVersion(string dir)
    {
        try
        {
            string cfgPath = Path.Combine(dir, "config.json");
            if (!File.Exists(cfgPath)) return 0;
            var cfg = JsonUtility.FromJson<Config>(File.ReadAllText(cfgPath));
            return cfg != null ? cfg.contentVersion : 0;
        }
        catch { return 0; }
    }
    static void DeleteDir(string dir)
    {
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
    }

    // Đọc bundle đã cài (nếu có). Watchdog: bản vừa áp dụng mà lần mở sau
    // crash trước khi boot xong -> tự rollback về backup.
    public static void LoadInstalled()
    {
        try
        {
            RolledBackBlocked = false;
            int curVer = ReadVersion(CurDir);
            if (curVer > 0 && curVer <= BlockedContentVersion)
            {
                // Rollback gói lỗi đã áp trên máy: xoá current/backup/staging,
                // dùng dữ liệu gốc trong APK. Không giữ backup v<=4 để watchdog
                // không khôi phục lại gói đen/trắng.
                Debug.Log("HOT rollback blocked v" + curVer + " -> APK data");
                DeleteDir(CurDir); DeleteDir(BakDir); DeleteDir(StageDir);
                ClearCaches();
                PlayerPrefs.SetInt("hotPendingBoot", 0);
                PlayerPrefs.SetInt("hotBootTried", 0);
                PlayerPrefs.SetInt("hotBlockedVersion", BlockedContentVersion);
                PlayerPrefs.Save();
                RolledBackBlocked = true;
            }
            else
            {
                if (ReadVersion(BakDir) <= BlockedContentVersion) DeleteDir(BakDir);
                if (ReadVersion(StageDir) <= BlockedContentVersion) DeleteDir(StageDir);
            }
            int pending = PlayerPrefs.GetInt("hotPendingBoot", 0);
            int tried = PlayerPrefs.GetInt("hotBootTried", 0);
            if (pending > 0 && tried == 1 && Directory.Exists(BakDir))
            {
                Debug.Log("HOT watchdog rollback pending=" + pending);
                if (Directory.Exists(CurDir)) Directory.Delete(CurDir, true);
                Directory.Move(BakDir, CurDir);
                PlayerPrefs.SetInt("hotPendingBoot", 0);
                PlayerPrefs.SetInt("hotBootTried", 0); PlayerPrefs.Save();
            }
            else if (pending > 0)
            {
                PlayerPrefs.SetInt("hotBootTried", 1); PlayerPrefs.Save();
            }
            ReadCurrent();
        }
        catch (Exception e) { Debug.Log("HOT load failed: " + e.Message); InstalledVersion = 0; Current = null; }
    }
    static void ReadCurrent()
    {
        InstalledVersion = 0; Current = null; InstalledNotes = "";
        string cfgPath = Path.Combine(CurDir, "config.json");
        if (!File.Exists(cfgPath)) return;
        var cfg = JsonUtility.FromJson<Config>(File.ReadAllText(cfgPath));
        if (cfg == null || cfg.contentVersion <= 0) return;
        Current = cfg; InstalledVersion = cfg.contentVersion; InstalledNotes = cfg.notes ?? "";
        Debug.Log("HOT installed data v" + InstalledVersion);
    }
    public static void MarkBootOk()
    {
        if (PlayerPrefs.GetInt("hotPendingBoot", 0) > 0)
        {
            PlayerPrefs.SetInt("hotPendingBoot", 0);
            PlayerPrefs.SetInt("hotBootTried", 0); PlayerPrefs.Save();
        }
    }

    static string FindFile(string relNoExt, string[] exts)
    {
        if (InstalledVersion <= 0) return null;
        foreach (var e in exts)
        {
            string p = Path.Combine(CurDir, relNoExt + e);
            if (File.Exists(p)) return p;
        }
        return null;
    }
    // Texture roster gốc 0..7 (avatar) + nút HERO ultimate 0..3 luôn
    // lấy trong APK: bundle hot cũ không được đè avatar roster 8.
    // Hero dữ liệu 8+ vẫn override avatar bằng hot được.
    static bool IsRosterTexture(string resPath)
    {
        for (int i = 0; i < 8; i++)
            if (resPath == "Textures/MenuV2/avatar_char" + i) return true;
        for (int i = 0; i < 4; i++)
            if (resPath == "Textures/MenuV2/skill_ulti_" + i) return true;
        for (int i = 0; i < 8; i++)
            if (resPath == "Textures/MenuV2/cardart_char" + i) return true;
        return false;
    }
    // Texture override: "Textures/char0-0" -> hot/current/Textures/char0-0.(png|jpg)
    public static Texture2D LoadTexture(string resPath)
    {
        if (string.IsNullOrEmpty(resPath)) return null;
        if (texCache.TryGetValue(resPath, out var cached) && cached != null) return cached;
        Texture2D tex = null;
        string file = IsRosterTexture(resPath) ? null
            : FindFile(resPath, new[] { ".png", ".jpg", ".jpeg" });
        if (file != null)
        {
            try
            {
                tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (!tex.LoadImage(File.ReadAllBytes(file))) { UnityEngine.Object.Destroy(tex); tex = null; }
                else { tex.wrapMode = TextureWrapMode.Repeat; tex.anisoLevel = 8; tex.name = "hot:" + resPath; hotTextures.Add(tex); }
            }
            catch (Exception e) { Debug.Log("HOT tex fail " + resPath + ": " + e.Message); tex = null; }
        }
        if (tex == null) tex = Resources.Load<Texture2D>(resPath);
        if (tex != null) texCache[resPath] = tex;
        return tex;
    }
    // Giải phóng texture đã nạp bằng LoadTexture (vd nền menu cũ sau khi
    // crossfade xong) để không giữ nhiều texture 2048 trong RAM.
    // Texture hot: Destroy. Texture Resources: UnloadAsset (không Destroy,
    // Destroy xong Resources.Load trả object đã huỷ — xem ClearCaches).
    // Lần LoadTexture sau sẽ nạp lại bình thường. Ai còn giữ tham chiếu
    // tới texture này thì không được vẽ nữa sau khi gọi.
    public static void UnloadTexture(string resPath)
    {
        if (!texCache.TryGetValue(resPath, out var tex)) return;
        texCache.Remove(resPath);
        if (tex == null) return;
        if (hotTextures.Remove(tex)) UnityEngine.Object.Destroy(tex);
        else Resources.UnloadAsset(tex);
    }
    // Model/weights override: "Models/char0.bytes"
    public static byte[] LoadBytes(string relPath, string resPath)
    {
        if (string.IsNullOrEmpty(relPath) || string.IsNullOrEmpty(resPath)) return null;
        if (byteCache.TryGetValue(relPath, out var cached)) return cached;
        byte[] data = null;
        string file = FindFile(relPath, new[] { "" });
        if (file != null)
        {
            try { data = File.ReadAllBytes(file); }
            catch (Exception e) { Debug.Log("HOT bytes fail " + relPath + ": " + e.Message); }
        }
        if (data == null)
        {
            var ta = Resources.Load<TextAsset>(resPath);
            if (ta != null) data = ta.bytes;
        }
        if (data != null) byteCache[relPath] = data;
        return data;
    }

    public static bool HasHotFile(string relPath) => FindFile(relPath, new[] { "" }) != null;
    public static string AudioFilePath(string name)
    {
        return FindFile("Audio/" + name, new[] { ".mp3", ".ogg", ".wav" });
    }
    public static bool TryHex(string hex, out Color c)
    {
        c = Color.white;
        if (string.IsNullOrEmpty(hex)) return false;
        return ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out c);
    }

    public static string Sha256Hex(byte[] data)
    {
        using (var sha = SHA256.Create())
        {
            var h = sha.ComputeHash(data);
            var sb = new StringBuilder(h.Length * 2);
            foreach (var b in h) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }

    // Giải nén bundle vào staging với guard: chống zip-slip, allowlist,
    // giới hạn số file + tổng dung lượng giải nén.
    public static bool ExtractBundle(byte[] zip, out string error)
    {
        error = "";
        try
        {
            if (Directory.Exists(StageDir)) Directory.Delete(StageDir, true);
            Directory.CreateDirectory(StageDir);
            long total = 0; int count = 0;
            using (var ms = new MemoryStream(zip))
            using (var archive = new ZipArchive(ms, ZipArchiveMode.Read))
            {
                foreach (var entry in archive.Entries)
                {
                    string name = entry.FullName.Replace('\\', '/');
                    if (name.EndsWith("/")) continue;
                    if (++count > 300) { error = "bundle quá nhiều file"; return false; }
                    if (!IsAllowed(name)) { error = "file không được phép: " + name; return false; }
                    total += entry.Length;
                    if (entry.Length > 32L * 1024 * 1024 || total > 160L * 1024 * 1024)
                    { error = "bundle quá lớn"; return false; }
                    // chuẩn hoá hoa/thường thư mục gốc (models/ -> Models/):
                    // Android phân biệt hoa thường, FindFile tìm "Models/..."
                    int slash = name.IndexOf('/');
                    if (slash > 0)
                    {
                        string top = name.Substring(0, slash).ToLowerInvariant();
                        string canon = top == "models" ? "Models" : top == "weights" ? "Weights"
                                     : top == "textures" ? "Textures" : top == "audio" ? "Audio" : null;
                        if (canon != null) name = canon + name.Substring(slash);
                    }
                    string dest = Path.GetFullPath(Path.Combine(StageDir, name));
                    string rootFull = Path.GetFullPath(StageDir) + Path.DirectorySeparatorChar;
                    if (!dest.StartsWith(rootFull)) { error = "đường dẫn nguy hiểm: " + name; return false; }
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    using (var src = entry.Open())
                    using (var dst = File.Create(dest)) src.CopyTo(dst);
                }
            }
            // validate config + model parse được trước khi áp dụng
            string cfgPath = Path.Combine(StageDir, "config.json");
            if (!File.Exists(cfgPath)) { error = "thiếu config.json"; return false; }
            var cfg = JsonUtility.FromJson<Config>(File.ReadAllText(cfgPath));
            if (cfg == null || cfg.contentVersion <= 0) { error = "config.json không hợp lệ"; return false; }
            if (cfg.contentVersion <= BlockedContentVersion)
            {
                error = "gói dữ liệu v" + cfg.contentVersion + " lỗi texture đã bị chặn";
                DeleteDir(StageDir);
                return false;
            }
            // Models là TUỲ CHỌN: bundle chỉ texture/config (hot v2/v3/v4)
            // không có thư mục Models — GetFiles trên thư mục không tồn tại
            // ném DirectoryNotFoundException làm gói bị từ chối khi mở game.
            string modelsDir = Path.Combine(StageDir, "Models");
            if (Directory.Exists(modelsDir))
                foreach (var f in Directory.GetFiles(modelsDir, "*.bytes"))
                {
                    var md = Glb.Parse(File.ReadAllBytes(f));
                    if (md.pos == null || md.pos.Length < 100 || md.idx == null || md.idx.Length < 300)
                    { error = "model lỗi: " + Path.GetFileName(f); return false; }
                }
            return true;
        }
        catch (Exception e) { error = e.Message; return false; }
    }
    static bool IsAllowed(string name)
    {
        if (name == "config.json") return true;
        string lower = name.ToLowerInvariant();
        if (lower.StartsWith("models/") || lower.StartsWith("weights/"))
            return lower.EndsWith(".bytes") && !name.Contains("..");
        if (lower.StartsWith("textures/"))
            return (lower.EndsWith(".png") || lower.EndsWith(".jpg") || lower.EndsWith(".jpeg"))
                   && !name.Contains("..");
        if (lower.StartsWith("audio/"))
            return (lower.EndsWith(".mp3") || lower.EndsWith(".ogg") || lower.EndsWith(".wav"))
                   && !name.Contains("..");
        return false;
    }
    // staging -> current (giữ backup để rollback), đặt watchdog boot.
    public static bool CommitStaging(int version, out string error)
    {
        error = "";
        if (version <= BlockedContentVersion)
        { error = "gói dữ liệu v" + version + " lỗi texture đã bị chặn"; return false; }
        try
        {
            Directory.CreateDirectory(Root);
            if (Directory.Exists(BakDir)) Directory.Delete(BakDir, true);
            if (Directory.Exists(CurDir)) Directory.Move(CurDir, BakDir);
            Directory.Move(StageDir, CurDir);
            PlayerPrefs.SetInt("hotPendingBoot", version);
            PlayerPrefs.SetInt("hotBootTried", 0); PlayerPrefs.Save();
            ClearCaches();
            ReadCurrent();
            return InstalledVersion == version;
        }
        catch (Exception e) { error = e.Message; return false; }
    }
    public static void DiscardStaging()
    {
        try { if (Directory.Exists(StageDir)) Directory.Delete(StageDir, true); } catch { }
    }
}

public partial class Game
{
    [NonSerialized] public bool hotChecking;
    [NonSerialized] public string hotStatus = "";
    float hotGravity = -8.6f, hotTerminal = 3.7f, hotDragUp = .13f, hotDragDown = 2.4f;
    float hotWindScale = 1f, hotPlayerSpeedMul = 1f, hotAiSpeedMul = 1f, hotHypeGainMul = 1f;
    // snapshot mặc định để áp config mới đè sạch (không cộng dồn)
    bool hotDefaultsSaved;
    string[] defCharName, defCharCls, defCharNum, defCharPassive, defCharHero;
    Color[] defCharCol; float[] defCharSpeed, defCharJump, defCharPower, defCharControl;
    World.Theme[] defThemes;

    void SaveHotDefaults()
    {
        if (hotDefaultsSaved) return; hotDefaultsSaved = true;
        int n = BuiltinChars.Length;
        defCharName = new string[n]; defCharCls = new string[n]; defCharNum = new string[n];
        defCharPassive = new string[n]; defCharHero = new string[n]; defCharCol = new Color[n];
        defCharSpeed = new float[n]; defCharJump = new float[n];
        defCharPower = new float[n]; defCharControl = new float[n];
        for (int i = 0; i < n; i++)
        {
            defCharName[i] = BuiltinChars[i].name; defCharCls[i] = BuiltinChars[i].cls; defCharNum[i] = BuiltinChars[i].num;
            defCharPassive[i] = BuiltinChars[i].passive; defCharHero[i] = BuiltinChars[i].hero; defCharCol[i] = BuiltinChars[i].col;
            defCharSpeed[i] = BuiltinChars[i].speed; defCharJump[i] = BuiltinChars[i].jump;
            defCharPower[i] = BuiltinChars[i].power; defCharControl[i] = BuiltinChars[i].control;
        }
        defThemes = new World.Theme[World.Themes.Length];
        for (int i = 0; i < World.Themes.Length; i++)
        {
            var t = World.Themes[i];
            defThemes[i] = new World.Theme
            {
                name = t.name, grass = t.grass, court = t.court, line = t.line, sky = t.sky,
                fog = t.fog, sun = t.sun, water = t.water, tree = t.tree, trunk = t.trunk,
                fogDensity = t.fogDensity, snow = t.snow, neon = t.neon, beach = t.beach, school = t.school
            };
        }
    }
    void RestoreHotDefaults()
    {
        SaveHotDefaults();
        Chars = CloneChars(BuiltinChars); // bỏ nhân vật dữ liệu cũ, áp lại từ config bên dưới
        for (int i = 0; i < World.Themes.Length; i++)
        {
            var t = World.Themes[i]; var d = defThemes[i];
            t.name = d.name; t.grass = d.grass; t.court = d.court; t.line = d.line; t.sky = d.sky;
            t.fog = d.fog; t.sun = d.sun; t.water = d.water; t.tree = d.tree; t.trunk = d.trunk;
            t.fogDensity = d.fogDensity;
        }
        HotStore.WindBase = new float[] { .35f, .18f, .85f, .45f, .65f };
        hotGravity = -8.6f; hotTerminal = 3.7f; hotDragUp = .13f; hotDragDown = 2.4f;
        hotWindScale = 1f; hotPlayerSpeedMul = 1f; hotAiSpeedMul = 1f; hotHypeGainMul = 1f;
    }
    // Áp config data (tuning/nhân vật/map) — gọi lúc boot và sau khi tải bundle mới.
    void ApplyHotConfig()
    {
        RestoreHotDefaults();
        var cfg = HotStore.Current;
        if (cfg == null)
        {
            hotStatus = HotStore.RolledBackBlocked
                ? LS("Đã gỡ gói dữ liệu lỗi v4 — dùng dữ liệu gốc trong APK", "Removed faulty data v4 — using bundled data")
                : LS("Dữ liệu gốc trong APK", "Bundled data");
            selChar = Mathf.Clamp(selChar, 0, Chars.Length - 1);
            return;
        }
        var tu = cfg.tuning ?? new HotStore.Tuning();
        // config hot cũ (trước v1.5.8) dùng thang vật lý cũ: bỏ qua, giữ
        // mặc định đá cầu mới để bundle cũ không phá vật lý cầu
        bool legacyPhys = tu.terminalVelocity > 5f || tu.dragUp < .06f || tu.dragDown < .5f;
        if (!legacyPhys)
        {
            if (tu.gravity < -11f || tu.gravity > -6f) tu.gravity = -8.6f;
            hotGravity = tu.gravity;
            hotTerminal = Mathf.Clamp(tu.terminalVelocity, 2.6f, 5f);
            hotDragUp = Mathf.Clamp(tu.dragUp, .05f, .25f);
            hotDragDown = Mathf.Clamp(tu.dragDown, .8f, 5f);
        }
        hotWindScale = Mathf.Clamp(tu.windScale, 0f, 3f);
        hotPlayerSpeedMul = Mathf.Clamp(tu.playerSpeedMul, .5f, 1.8f);
        hotAiSpeedMul = Mathf.Clamp(tu.aiSpeedMul, .5f, 1.8f);
        hotHypeGainMul = Mathf.Clamp(tu.hypeGainMul, .2f, 3f);
        if (cfg.chars != null)
        {
            var roster = new System.Collections.Generic.List<CharDef>(Chars);
            for (int i = 0; i < Mathf.Min(cfg.chars.Length, 12); i++)
            {
                var c = cfg.chars[i]; if (c == null) { if (i >= BuiltinChars.Length) break; else continue; }
                // Roster gốc 0..7 cố định trong APK v1.15.5: config hot
                // cũ không được ghi đè tên/class/stats/heroType roster 8.
                // Chỉ nhân vật dữ liệu thêm 8.. mới áp config như trước.
                if (i < BuiltinChars.Length) continue;
                CharDef def;
                {
                    // Nhân vật MỚI chỉ bằng dữ liệu: cần đủ model + weights
                    // char8.. trong bundle (texture charN-0 nên có).
                    // Thiếu file -> dừng ở slot này, giữ roster hiện có.
                    if (!HotStore.HasHotFile("Models/char" + i + ".bytes") ||
                        !HotStore.HasHotFile("Weights/char" + i + ".bytes")) break;
                    def = new CharDef
                    {
                        name = "Nhân vật " + (i + 1), cls = "Class Toàn diện", num = "0" + i,
                        passive = "", hero = "Skill: —", col = new Color(.3f, .6f, 1f),
                        speed = 1f, jump = 1f, power = 1f, control = 1f,
                        heroType = c.heroType >= 0 ? Mathf.Clamp(c.heroType, 0, 3) : i % 4
                    };
                    roster.Add(def);
                }
                if (!string.IsNullOrEmpty(c.name)) def.name = c.name;
                if (!string.IsNullOrEmpty(c.cls)) def.cls = c.cls;
                if (!string.IsNullOrEmpty(c.num)) def.num = c.num;
                if (!string.IsNullOrEmpty(c.passive)) def.passive = c.passive;
                if (!string.IsNullOrEmpty(c.hero)) def.hero = c.hero;
                if (HotStore.TryHex(c.colorHex, out var col)) def.col = col;
                if (c.speed > 0) def.speed = Mathf.Clamp(c.speed, .5f, 2f);
                if (c.jump > 0) def.jump = Mathf.Clamp(c.jump, .5f, 2f);
                if (c.power > 0) def.power = Mathf.Clamp(c.power, .5f, 2f);
                if (c.control > 0) def.control = Mathf.Clamp(c.control, .5f, 2f);
                if (c.heroType >= 0) def.heroType = Mathf.Clamp(c.heroType, 0, 3);
            }
            Chars = roster.ToArray();
        }
        selChar = Mathf.Clamp(selChar, 0, Chars.Length - 1);
        if (cfg.maps != null)
            for (int i = 0; i < Mathf.Min(cfg.maps.Length, World.Themes.Length); i++)
            {
                var m = cfg.maps[i]; if (m == null) continue;
                var t = World.Themes[i];
                if (!string.IsNullOrEmpty(m.name)) t.name = m.name;
                if (HotStore.TryHex(m.grassHex, out var g)) t.grass = g;
                if (HotStore.TryHex(m.courtHex, out var co)) t.court = co;
                if (HotStore.TryHex(m.lineHex, out var li)) t.line = li;
                if (HotStore.TryHex(m.skyHex, out var sk)) t.sky = sk;
                if (HotStore.TryHex(m.fogHex, out var fo)) t.fog = fo;
                if (HotStore.TryHex(m.sunHex, out var su)) t.sun = su;
                if (HotStore.TryHex(m.waterHex, out var wa)) t.water = wa;
                if (HotStore.TryHex(m.treeHex, out var tr)) t.tree = tr;
                if (HotStore.TryHex(m.trunkHex, out var tk)) t.trunk = tk;
                if (m.fogDensity >= 0) t.fogDensity = Mathf.Clamp(m.fogDensity, 0f, .05f);
                if (m.windBase >= 0 && i < HotStore.WindBase.Length)
                    HotStore.WindBase[i] = Mathf.Clamp(m.windBase, 0f, 2f);
            }
        // Không hiện InstalledNotes (ghi chú tùy ý chưa dịch) trong UI.
        hotStatus = LS1("Dữ liệu v{0}", "Data v{0}", HotStore.InstalledVersion.ToString());
        Debug.Log("HOT config applied v" + HotStore.InstalledVersion + " chars=" + Chars.Length);
    }
    // Sau khi bundle mới áp dụng: nạp lại model/texture/map ngay, không cài APK.
    void RefreshAfterHotApply()
    {
        Glb.ClearCache();
        MapModels.ClearCaches();
        mapThumbs = new Texture2D[5];
        icons.Clear(); texLogo = null;
        if (musicSrc != null) musicSrc.Stop();
        StartCoroutine(LoadAudioClips());
        RebuildMap();
        if (refRoot != null) Destroy(refRoot);
        if (refChair != null) Destroy(refChair);
        BuildReferee();
        BuildShowcase();
        if (screen == Scr.Match || screen == Scr.VS || screen == Scr.Win)
            Toast(LS("Dữ liệu mới áp dụng từ trận sau", "New data applies from next match"));
    }

    public void CheckHotUpdate(bool manual)
    {
        if (hotChecking) return;
        hotChecking = true;
        if (manual) Toast(LS("Đang kiểm tra dữ liệu mới...", "Checking for new data..."));
        StartCoroutine(HotUpdateCo(manual));
    }
    IEnumerator HotUpdateCo(bool manual)
    {
        string url = HotStore.ManifestUrl + "?t=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        using (var req = UnityWebRequest.Get(url))
        {
            req.timeout = 20;
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                hotChecking = false;
                if (manual) Toast(LS("Không nối được GitHub — thử lại sau", "Cannot reach GitHub — try again later"));
                yield break;
            }
            HotStore.Manifest man = null;
            try { man = JsonUtility.FromJson<HotStore.Manifest>(req.downloadHandler.text); }
            catch { }
            if (man == null || man.contentVersion <= 0 || string.IsNullOrEmpty(man.bundleUrl))
            {
                hotChecking = false;
                if (manual) Toast(LS("Chưa có gói dữ liệu mới", "No new data package"));
                yield break;
            }
            if (man.contentVersion <= HotStore.BlockedContentVersion)
            {
                hotChecking = false;
                hotStatus = LS1("Gói dữ liệu v{0} lỗi texture đã bị chặn — dùng dữ liệu gốc trong APK",
                    "Data v{0} blocked for texture errors — using bundled data", man.contentVersion.ToString());
                if (manual) Toast(hotStatus);
                yield break;
            }
            if (man.minAppVersionCode > HotStore.AppVersionCode)
            {
                hotChecking = false;
                Toast(LS("Dữ liệu mới cần APK mới hơn — vào Cài đặt kiểm tra APK", "New data needs a newer APK — check APK in Settings"));
                yield break;
            }
            if (man.contentVersion <= HotStore.InstalledVersion)
            {
                hotChecking = false;
                if (manual) Toast(LS1("Dữ liệu đã mới nhất (v{0})", "Data is up to date (v{0})", HotStore.InstalledVersion.ToString()));
                yield break;
            }
            Toast(LS1("Có dữ liệu v{0} — đang tải, không cần cài APK...", "Data v{0} available — downloading, no APK needed...", man.contentVersion.ToString()));
            using (var dl = UnityWebRequest.Get(man.bundleUrl))
            {
                dl.timeout = 300;
                var op = dl.SendWebRequest();
                while (!op.isDone)
                {
                    hotStatus = LS1("Đang tải dữ liệu v{0}", "Downloading data v{0}",
                        man.contentVersion + " · " + Mathf.RoundToInt(dl.downloadProgress * 100) + "%");
                    yield return null;
                }
                if (dl.result != UnityWebRequest.Result.Success)
                {
                    hotChecking = false; hotStatus = LS("Tải dữ liệu thất bại — thử lại sau", "Data download failed — try again later");
                    Toast(hotStatus); yield break;
                }
                byte[] zip = dl.downloadHandler.data;
                if (!string.IsNullOrEmpty(man.sha256) &&
                    !string.Equals(HotStore.Sha256Hex(zip), man.sha256, StringComparison.OrdinalIgnoreCase))
                {
                    hotChecking = false; hotStatus = LS("Gói dữ liệu sai SHA-256 — đã hủy", "Data package SHA-256 mismatch — cancelled");
                    Toast(hotStatus); yield break;
                }
                hotStatus = LS1("Đang áp dụng dữ liệu v{0}...", "Applying data v{0}...", man.contentVersion.ToString());
                yield return null;
                if (!HotStore.ExtractBundle(zip, out string err))
                {
                    HotStore.DiscardStaging(); hotChecking = false;
                    Debug.Log("Hot bundle error: " + err); hotStatus = LS("Gói dữ liệu lỗi", "Data package error"); Toast(hotStatus); yield break;
                }
                if (!HotStore.CommitStaging(man.contentVersion, out err))
                {
                    Debug.Log("Hot apply error: " + err); hotChecking = false; hotStatus = LS("Áp dụng dữ liệu lỗi", "Failed to apply data");
                    Toast(hotStatus); yield break;
                }
            }
            ApplyHotConfig();
            RefreshAfterHotApply();
            HotStore.MarkBootOk(); // áp dụng xong trong phiên này coi như boot tốt
            hotChecking = false;
            Toast(LS1("Đã cập nhật dữ liệu v{0} — không cần cài APK!", "Data updated to v{0} — no APK needed!", HotStore.InstalledVersion.ToString()));
        }
    }
}
