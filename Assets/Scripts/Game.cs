using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

public partial class Game : MonoBehaviour
{
    static Game bootInstance;

    // Main.unity chi la vo scene rong; component Game trong scene cu co the
    // loi serialization layout (log: Read 32 bytes but expected 392 bytes),
    // khien Awake/Start/OnGUI khong chay va treo xam truoc Loading.
    // AfterSceneLoad: neu component scene instantiate duoc thi dung no,
    // neu khong thi tu tao Game runtime (AddComponent khong doc serialized
    // layout scene), tranh hai Game trung nhau.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void BootstrapGame()
    {
        try
        {
            if (FindAnyObjectByType<Game>() != null) return;
            var go = new GameObject("GameBootstrap");
            DontDestroyOnLoad(go);
            go.AddComponent<Game>();
            Debug.Log("BOOTSTRAP Game created (scene Game missing/broken)");
        }
        catch (Exception e) { Debug.LogError("BOOTSTRAP Game failed: " + e); }
    }

    public enum Scr { Loading, Menu, Select, Setup, Settings, Profile, Online, VS, Match, Win }
    [NonSerialized] public Scr screen = Scr.Loading;
    public static string ShotMode = ""; public static string ShotOut = "";

    public class CharDef
    {
        public string name, cls, num, passive, hero; public Color col;
        public float speed, jump, power, control;
        public int heroType; // 0 curve/kiểm soát · 1 jump/móc · 2 slam/lực · 3 rescue/cứu
    }
    // Roster 8 v1.15.5: 0 Nhật Minh, 1 Kim Hổ, 2 Anh Bảy, 3 Nguyệt Mai
    // + 4 Xích Dương 07, 5 Mộc Miên 12, 6 Hải Đăng 09, 7 Tiểu Phượng 21.
    // Tên/nội tại/ultimate theo phương án Anh tick; cơ chế mượn nhánh gần nhất.
    // heroType giữ nguyên cơ chế cũ: 0 curve/kiểm soát, 1 jump/móc,
    // 2 slam/lực đập, 3 rescue/cứu cầu.
    public static readonly CharDef[] BuiltinChars = {
        new CharDef{ name="Nhật Minh", cls="Long Hồn Cuồng Nhiệt", num="", heroType=0,
            col=new Color(.20f,.48f,.92f), speed=1.05f, jump=1.00f, power=.96f, control=1.20f,
            passive="Chiến Cước — giảm hồi chiêu sau cú đá chính xác",
            hero="Ultimate: Long Hồn Giáng Thế — bật cao tung cú đá cầu uy lực" },
        new CharDef{ name="Kim Hổ", cls="Hổ Khiếu Thiên Không", num="", heroType=1,
            col=new Color(.95f,.72f,.10f), speed=1.18f, jump=1.20f, power=1.04f, control=.94f,
            passive="Hổ Bộ — tăng khả năng bật nhảy",
            hero="Ultimate: Hổ Khiếu Thiên Không — nhào lộn tung cú móc cầu" },
        new CharDef{ name="Anh Bảy", cls="Chiến Thần Sao Vàng", num="", heroType=2,
            col=new Color(.82f,.12f,.14f), speed=.96f, jump=.98f, power=1.24f, control=1.10f,
            passive="Lì Đòn — hồi thể lực nhanh hơn sau chuỗi cầu dài",
            hero="Ultimate: Long Trời Lở Đất — cú đập mạnh tạo hiệu ứng chấn động sân" },
        new CharDef{ name="Nguyệt Mai", cls="Mai Hoa Tiên Tử", num="", heroType=3,
            col=new Color(.96f,.45f,.55f), speed=1.08f, jump=1.04f, power=1.00f, control=1.12f,
            passive="Xuân Vũ — hồi thể lực nhanh hơn khi cầu ở xa",
            hero="Ultimate: Xuân Phong Phi Vũ — di chuyển nhanh và đá cầu trả về góc sân" },
        new CharDef{ name="Xích Dương", cls="Hỏa Long Thiếu Niên", num="07", heroType=0,
            col=new Color(.85f,.15f,.17f), speed=1.18f, jump=.95f, power=.95f, control=1.00f,
            passive="Lôi Bộ — Dash hồi nhanh hơn", hero="Ultimate: Lôi Quang Bứt Phá — tăng tốc chạy và Dash" },
        new CharDef{ name="Mộc Miên", cls="Đào Hoa Tiên Tử", num="12", heroType=1,
            col=new Color(.91f,.35f,.62f), speed=1.00f, jump=1.22f, power=.92f, control=1.05f,
            passive="Hồng Nguyệt — tăng độ chính xác khi đón cầu rơi", hero="Ultimate: Tinh Linh Vũ Khúc — tăng nhịp di chuyển và khả năng căn Perfect" },
        new CharDef{ name="Hải Đăng", cls="Ảnh Cước Vô Song", num="09", heroType=2,
            col=new Color(.08f,.72f,.60f), speed=.96f, jump=1.00f, power=1.22f, control=.92f,
            passive="Lưu Thủy — giảm hao thể lực khi di chuyển liên tục", hero="Ultimate: Thủy Ảnh — cú chạm cầu đổi hướng ở khoảnh khắc cuối" },
        new CharDef{ name="Tiểu Phượng", cls="Nguyệt Ảnh Mỹ Nhân", num="21", heroType=3,
            col=new Color(.88f,.20f,.22f), speed=1.05f, jump=1.02f, power=1.00f, control=1.18f,
            passive="Hỏa Tâm — combo càng dài, HYPE tích càng nhanh", hero="Ultimate: Hồng Liên Hồi Toàn — cú đá xoáy đổi hướng bất ngờ" },
    };
    // Nhân vật đang dùng: 8 gốc + nhân vật thêm bằng dữ liệu hot
    // (config chars[8..] + Models/Weights/Textures char8..) — không cần APK mới.
    public static CharDef[] Chars = CloneChars(BuiltinChars);
    public static CharDef[] CloneChars(CharDef[] src)
    {
        if (src == null || src.Length == 0) return new CharDef[0];
        var r = new CharDef[src.Length];
        for (int i = 0; i < src.Length; i++)
        {
            var c = src[i];
            r[i] = new CharDef { name = c.name, cls = c.cls, num = c.num, passive = c.passive,
                hero = c.hero, col = c.col, speed = c.speed, jump = c.jump, power = c.power,
                control = c.control, heroType = c.heroType };
        }
        return r;
    }
    public int HeroTypeOf(int ci) =>
        ci >= 0 && ci < Chars.Length ? Mathf.Clamp(Chars[ci].heroType, 0, 3) : 0;
    // Hero cũ slot 4..7 dùng model/texture Glb char0..3 gốc.
    public static int LegacyCharIdx(int ci) => ci >= 4 && ci < 8 ? ci - 4 : ci;
    public Texture2D CharTex(int ci, int outfit)
    {
        int ti = LegacyCharIdx(ci);
        var tex = HotStore.LoadTexture("Textures/char" + ti + "-" + outfit);
        if (tex == null && outfit != 0) tex = HotStore.LoadTexture("Textures/char" + ti + "-0");
        if (tex == null) tex = HotStore.LoadTexture("Textures/char0-0");
        return tex;
    }
    public static readonly string[] OutfitNames = { "Gốc", "Lễ hội", "Neon" };
    public static readonly string[] ShuttleNames = { "Trắng", "Vàng", "Hồng", "Đỏ", "Đỏ-đen" };
    public static readonly string[] ShuttleNamesEn = { "White", "Yellow", "Pink", "Red", "Red-black" };
    public static readonly string[] DiffNames = { "Dễ", "Thường", "Khó" };
    public static readonly string[] ModeNames = { "1v1 với máy", "2v2 với máy", "Online phòng bạn bè" };

    // settings / profile (persisted)
    [NonSerialized] public int selChar, selOutfit, selShuttle, selMap, selMode, selDiff, maxTouches;
    [NonSerialized] public bool swipeMode, showButtons, soundOn, musicOn, langEN, replayOn, vibrateOn;
    [NonSerialized] public float musicVol = .8f, sfxVol = .9f; // slider âm lượng nhạc / hiệu ứng 0..1
    [NonSerialized] public int touchMode; // 0 Cổ điển (chỉ nút, tắt vuốt chạm) · 1 Vuốt chạm một ngón + 1 nút HERO
    public bool ButtonsOn => touchMode == 0 && showButtons; // bật nút thì tắt vuốt/tap điều khiển, tránh xung đột
    public static readonly string[] TouchModeNames = { "Cổ điển", "Vuốt thông minh" };
    [NonSerialized] public int quality; // 0 low 1 med 2 high
    // góc nhìn camera trong trận: 0 cao toàn sân · 1 gần thấp · 2 trên cao · 3 chéo sân
    [NonSerialized] public int camView;
    [NonSerialized] public float camHeight = .5f, camDist = .5f; // slider tinh chỉnh 0..1
    [NonSerialized] public float btnScale = .5f, btnOffX = .5f, btnOffY = .5f; // chỉnh cụm nút trong Cài đặt
    [NonSerialized] public float btnAlpha = 1f; // độ đậm nút 0.25..1 (slider Độ trong suốt)
    // chỉnh RIÊNG từng nút (thứ tự BtnLayout: kick,juggle,spin,rescue,hero):
    // lệch vị trí theo đơn vị UI + cỡ riêng 0..1 (.5 = 100%)
    [NonSerialized] public float[] btnPerX = new float[5], btnPerY = new float[5];
    [NonSerialized] public float[] btnPerSz = { .5f, .5f, .5f, .5f, .5f };
    public static readonly string[] CamViewNames = { "Cao toàn sân", "Gần thấp", "Trên cao", "Chéo sân" };
    public static readonly string[] CamViewNamesEn = { "High full court", "Low close", "Top down", "Diagonal" };
    [NonSerialized] public string playerName; public int level, xp, wins, matches;
    [NonSerialized] public bool settingsFromMatch;

    Camera cam; Light sun; GameObject mapRoot, shuttleGo, refRoot, refChair;
    int builtMap = -1; // map đang dựng trong cảnh, để chốt khớp selMap khi vào trận
    Transform[] refBones;
    int refSignalTeam = -1; float refSignalT, refSignalBlend; // giơ tay chỉ bên ăn điểm
    AudioSource audioSrc, musicSrc, crowdSrc;
    AudioClip musicClip, crowdPointClip, crowdHighlightClip;
    AudioClip[] musicMapClips = new AudioClip[5]; // nhạc riêng từng map (hot: Audio/music-map0..4.mp3)
    AudioLowPassFilter musicFilter;
    float crowdT, crowdDur, crowdVol;
    float time;
    string toast = ""; float toastT;
    public void Toast(string s) { toast = s; toastT = 2.6f; }

    public class Player
    {
        public GameObject root; public Transform[] bones;
        public int charIdx, team; public bool isAI, isMate, remote;
        public Vector3 pos; public float face, faceTarget, speedStat = 1, powerStat = 1, jumpStat = 1;
        public Vector2 moveVec; public float runPhase, moveAmt;
        public string clip = ""; public float clipT, clipDur;
        // Hero mới (Sơn Ca/Hổ Vàng/Anh Bảy): model thật + Animator, bones=null.
        // heroState = state đang phát (01_TangThap.../Idle/Run), heroNorm =
        // normalizedTime ước tính để ghi replay/scrub slow-mo.
        public Animator animator;
        public string heroState = ""; public float heroNorm, heroSpeed = 1f, heroEstDur = 1f;
        public Pose pose, poseTarget;
        public float hairX, hairZ, hairVX, hairVZ;
        public float jumpY, jumpV;
        public float aiThink, aiErrX, aiErrZ; public bool aiDecided, aiWillMiss;
        public Vector3 prevPos, vel; public bool aiLetOut;
        // bot brain v1.5.7: plan cam kết + chuyển động gia tốc, không giật dest
        public Vector3 aiVel, aiDest, aiPlanPos, aiAimRead;
        public float aiPlanT, aiPlanY, aiReplanT, aiReactT;
        public bool aiHasPlan; public int aiPlanTouch;
        public int aiJuggled, aiJuggleGoal; public float aiSkillCd;
        public bool leftFoot; // đang tâng bằng chân trái
        public bool aiGuessed, aiFooled; public float aiGuessX; // đoán hướng khi đối thủ vung chân
        public Vector3 aiRawPos; // điểm đón gốc (chưa cộng offset/sai số) để so khi replan
        public Vector3 home;
        public GameObject jersey;
    }
    public struct Pose
    {
        public float hipY, lean, roll, twist, headP, headY;
        public float armSL, armSR, armPL, armPR, elbL, elbR;
        public float legSL, legSR, kneeL, kneeR;
        public float openR, openL; // mở gối phải/trái ra ngoài: đá má trong
        public static Pose Lerp(Pose a, Pose b, float t)
        {
            Pose r;
            r.hipY = Mathf.Lerp(a.hipY, b.hipY, t); r.lean = Mathf.Lerp(a.lean, b.lean, t);
            r.roll = Mathf.Lerp(a.roll, b.roll, t); r.twist = Mathf.Lerp(a.twist, b.twist, t);
            r.headP = Mathf.Lerp(a.headP, b.headP, t); r.headY = Mathf.Lerp(a.headY, b.headY, t);
            r.armSL = Mathf.Lerp(a.armSL, b.armSL, t); r.armSR = Mathf.Lerp(a.armSR, b.armSR, t);
            r.armPL = Mathf.Lerp(a.armPL, b.armPL, t); r.armPR = Mathf.Lerp(a.armPR, b.armPR, t);
            r.elbL = Mathf.Lerp(a.elbL, b.elbL, t); r.elbR = Mathf.Lerp(a.elbR, b.elbR, t);
            r.legSL = Mathf.Lerp(a.legSL, b.legSL, t); r.legSR = Mathf.Lerp(a.legSR, b.legSR, t);
            r.kneeL = Mathf.Lerp(a.kneeL, b.kneeL, t); r.kneeR = Mathf.Lerp(a.kneeR, b.kneeR, t);
            r.openR = Mathf.Lerp(a.openR, b.openR, t);
            r.openL = Mathf.Lerp(a.openL, b.openL, t);
            return r;
        }
    }

    List<Player> players = new List<Player>();
    Player me;
    // match state
    [NonSerialized] public int scoreMe, scoreAi, touches, lastTouchTeam = -1, rallyHits;
    [NonSerialized] public int bestOf = 1, setsMe, setsAi; // BO1 / BO3 và số ván đã thắng
    int preSetsMe, preSetsAi; // số ván trước điểm đang diễn ra
    [NonSerialized] public string phase = "idle"; // serve, rally, point, over
    float phaseT; int serveTeam; bool serveWhistled; // chưa thổi còi thì chưa được giao/tâng
    Vector3 shuttlePos, shuttleVel; bool shuttleLive;
    float shuttleSpin, curveAmt;
    Quaternion shuttleRot = Quaternion.identity; // hướng đế cầu (lật theo bay)
    string banner = ""; float bannerT; Color bannerCol = Color.white;
    [NonSerialized] public float stamina = 1, energy = .5f, hype;
    [NonSerialized] public int combo; public float comboT, heroCd, heroBuffT;
    [NonSerialized] public Vector2 wind; float windT, windTargetX, windTargetZ;
    float dashT; Vector3 dashDest; bool dashRescue;
    float lastLeftTapT = -9; bool pendPerfect; [NonSerialized] public bool aimAssistOn;
    [NonSerialized] public string lastReceiveKind = "";
    float[] skillCd = new float[4];
    // combo 5 nút + ultimate
    string comboKind = ""; float comboWindow, spinPrimeT, rescuePrimeT, curveNextT;
    float fireZoneT, rescueRingT; Vector3 fireZonePos; int fireZoneTeam; // vùng sao/lửa: đội đặt vùng
    readonly Vector3[] ghostPos = new Vector3[10]; readonly float[] ghostT = new float[10]; int ghostNext; float ghostEmit;
    // bot học thói quen người chơi: 6 vùng hay đá tới (trái/giữa/phải x ngắn/sâu)
    float[] zonePref = new float[6]; int myShotsSeen;
    float botCoyoteT; int lastBlockRally = -1;
    Vector3 lastBotTarget; bool hasLastBotTarget;
    bool paused; float vsT;
    // pending kick (shuttle falls to foot first)
    Player pendPlayer; Vector3 pendTarget; float pendPower, pendT; string pendKind; int pendHero = -1; string pendFxKind = "";
    float juggleBufferT; // tap sớm: chờ cầu rơi tới chân rồi tự tâng
    // aim swipe
    [NonSerialized] public bool aiming; public Vector2 aimStart, aimCur; public Vector3 aimTarget; public float aimPower;
    Vector2 aimSmoothCur; Vector3 aimTargetRaw; bool aimSnap; // vuốt mượt, chống giật khi trúng bot
    [NonSerialized] public string chargeKind = ""; float chargeT;
    readonly List<Vector2> aimPath = new List<Vector2>(); // đường vuốt để nhận vuốt cong xoáy
    // joystick
    [NonSerialized] public bool joyActive; public Vector2 joyBase, joyCur; int joyPointer = -1, aimPointer = -1;
    float loadT;
    bool bootWorldDone;
    GameObject showcase, showcase2; Transform[] showcaseBones, showcase2Bones; float showcaseRot, showcaseVel;
    ParticleSystem confetti;
    float camShake;
    // highlight + point cutscene: zoom scorer -> point banner -> slow replay (skip)
    string lastMyKind = ""; float lastMyPower; bool blockFlag, rescueFlag;
    // Cú chạm cuối của đội mình (kể cả đồng đội/ultimate) để xét highlight
    // đúng chiêu vừa đánh, không chỉ fire/jump của riêng người chơi.
    string lastShotKind = ""; float lastShotPower; int lastShotHero = -1; bool lastShotPerfect;
    [NonSerialized] public float highlightT;
    int cutStage = -1; float cutStageT; Vector3 cutFocus; int cutTeam; string cutWhy = ""; // LS() mã hoá Việt/Anh, Tr() chọn khi vẽ
    bool cutHighlight; float cutElapsed; bool cutSkipArmed; bool cutCamSnap;
    // replay recording ring (30 Hz) of shuttle + players during serve/rally
    class RecFrame
    {
        public float t; public Vector3 shuttle, shuttleVel;
        public Vector3[] pos; public float[] face, jumpY, moveAmt, runPhase, clipT, clipDur;
        public string[] clip, footKind;
        public string[] heroState; public float[] heroNorm; // scrub Animator hero mới trong replay
        // Hiệu ứng đúng chiêu tại khung này: replay/highlight phát lại nguyên
        // texture vệt sáng, màu hạt, impact của chiêu/ultimate đã đánh.
        public string fxKind = ""; public int fxHero = -1, fxSerial;
        public float fxPower; public bool fxPerfect;
    }
    List<RecFrame> rec = new List<RecFrame>(); float recTimer, recClock;
    List<RecFrame> replayFrames; float replayT, replayDur;
    const float ReplaySpeed = .55f;          // replay điểm thường
    const float HighlightReplaySpeed = .38f; // highlight quay chậm rõ vệt sáng
    float replaySpeed = ReplaySpeed;
    int replayFxSerial = int.MinValue;       // serial hiệu ứng đang phát trong replay
    bool replayCastDone;                     // vòng cast ultimate chỉ hiện một lần/replay
    public bool InCutscene => cutStage >= 0;
    GameObject aimRing, aimArrow, dropRing; GameObject[] aimDots;
    GameObject[] footRings; Material[][] footRingMats; // vòng lực dưới chân
    float magnusT, hitstopT, coyoteT; bool grazeSave;
    // v1.5.9 (chọn lọc từ 2 txt anh gửi): profile bot theo độ khó+class,
    // HYPE/ulti của bot, squash-stretch + trail theo tốc độ của cầu.
    // Vật lý StepShuttle v1.5.8 giữ nguyên (drag bậc hai tốt hơn txt).
    [NonSerialized] public float botHype;
    Vector3 shuttleSquash = Vector3.one; TrailRenderer shuttleTrail;
    const float ShuttleSize = .72f; // cỡ quả cầu: đổi số này nếu muốn to/nhỏ hơn
    const float ServeLineZ = 4.3f;   // giao cầu phải đứng sau vạch cuối sân (4.2)
    const float ServeMinPower = .5f; // yếu hơn mức này thì cầu không qua lưới
    const float OverPower = .92f;    // mạnh hơn mức này (tự ngắm) thì cầu bay ra ngoài
    bool shotDone;
    // online friend room (real, MQTT broker relay, host authoritative)
    [NonSerialized] public bool netHost, netStarted; public string netCode = "", netJoinCode = "";
    [NonSerialized] public string netStatus = ""; int remoteChar = 1; float netTimer, netHelloT;
    ParticleSystem snowPs;
    static Texture2D softDot, flakeTex;
    static Texture2D FlakeTex() // bông tuyết 6 cánh mềm
    {
        if (flakeTex != null) return flakeTex;
        int S = 128; flakeTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color[S * S];
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
        {
            Vector2 q = new Vector2(x - S/2f, y - S/2f) / (S/2f);
            float r = q.magnitude;
            float ang = Mathf.Atan2(q.y, q.x);
            float arm = Mathf.Abs(Mathf.Sin(ang * 3f)); // 6 cánh
            float spoke = Mathf.Clamp01(1f - arm * 6f) * Mathf.Clamp01(1f - r);
            float branch = Mathf.Clamp01(1f - Mathf.Abs(r - .55f) * 7f) *
                           Mathf.Clamp01(1f - Mathf.Abs(Mathf.Sin(ang * 3f + .7f)) * 4f);
            float core = Mathf.Clamp01(1f - r * 4f);
            float a = Mathf.Clamp01(Mathf.Max(spoke, Mathf.Max(branch * .8f, core)));
            a *= Mathf.Clamp01((1f - r) * 3f); // mềm ở rìa
            px[y * S + x] = new Color(1, 1, 1, a);
        }
        flakeTex.SetPixels(px); flakeTex.Apply();
        return flakeTex;
    }
    static Texture2D SoftDot()
    {
        if (softDot != null) return softDot;
        int S = 128; softDot = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color[S * S];
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(S/2f, S/2f)) / (S/2f);
            float a = Mathf.Clamp01(1f - d); a = a * a * (3f - 2f * a); // soft round falloff
            px[y * S + x] = new Color(1, 1, 1, a);
        }
        softDot.SetPixels(px); softDot.Apply();
        return softDot;
    }

    // alpha-blended particle material: texture alpha shapes the sprite (round/flake, never square)
    static Material ParticleMat(Texture2D tex)
    {
        var sh = Shader.Find("Unlit/Transparent") ?? Shader.Find("Particles/Standard Unlit")
            ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
        var m = new Material(sh);
        m.mainTexture = tex;
        m.color = Color.white;
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_ALPHABLEND_ON");
        m.renderQueue = 3000;
        return m;
    }

    void Awake()
    {
        if (bootInstance != null && bootInstance != this)
        {
            Destroy(gameObject);
            return;
        }
        bootInstance = this;
        screen = Scr.Loading;
        Debug.Log("AWAKE START");
        var bootArgs = Environment.GetCommandLineArgs();
        for (int i = 0; i < bootArgs.Length; i++)
        {
            if (bootArgs[i] == "-shot" && i + 1 < bootArgs.Length) ShotMode = bootArgs[i + 1];
            if (bootArgs[i] == "-shotout" && i + 1 < bootArgs.Length) ShotOut = bootArgs[i + 1];
        }
        // Camera nền sáng phải có trước mọi nạp dữ liệu: nếu Hot/prefs/
        // config lỗi, frame đầu vẫn hiện Loading/fallback thay vì đen.
        var camGo = new GameObject("Camera");
        cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 42; cam.nearClipPlane = .1f; cam.farClipPlane = 120;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.36f, .62f, .86f);
        camGo.AddComponent<AudioListener>();
        try { HotStore.LoadInstalled(); } // dữ liệu hot đã tải (model/map/texture/config)
        catch (Exception e) { Debug.LogError("AWAKE HotStore.LoadInstalled failed: " + e); }
        try { LoadPrefs(); }
        catch (Exception e) { Debug.LogError("AWAKE LoadPrefs failed: " + e); }
        try { ApplyHotConfig(); }
        catch (Exception e) { Debug.LogError("AWAKE ApplyHotConfig failed: " + e); }
        Application.targetFrameRate = 60; // GDD: khóa 60 FPS
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Screen.orientation = ScreenOrientation.LandscapeLeft;
        QualitySettings.vSyncCount = 0;
        ApplyQuality();
        // light (camera đã tạo ở đầu Awake)
        var sunGo = new GameObject("Sun");
        sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = .88f;
        sun.shadowBias = .02f; sun.shadowNormalBias = .35f;
        sun.shadowNearPlane = .2f;
        sunGo.transform.rotation = Quaternion.Euler(52, -38, 0);
        var fillGo = new GameObject("Fill");
        var fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Directional; fill.intensity = .32f;
        fill.color = new Color(.75f, .85f, 1f);
        fillGo.transform.rotation = Quaternion.Euler(38, 140, 0);
        // warm rim/back light for character pop (max graphics)
        var rimGo = new GameObject("Rim");
        var rim = rimGo.AddComponent<Light>();
        rim.type = LightType.Directional; rim.intensity = .85f;
        rim.color = new Color(1f, .82f, .58f);
        rimGo.transform.rotation = Quaternion.Euler(24, 178, 0);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.72f, .82f, .95f);
        RenderSettings.ambientEquatorColor = new Color(.62f, .72f, .58f);
        RenderSettings.ambientGroundColor = new Color(.45f, .38f, .3f);
        RenderSettings.fog = true;
        // v1.15.2: không dựng map/model/audio đồng bộ trong Awake.
        // Frame Loading phải được vẽ trước; nếu một bước dựng thế giới
        // treo native thì người dùng vẫn thấy Loading thay vì đen sau logo.
        if (ShotMode != "") BuildBootWorld();
        else StartCoroutine(BuildBootWorldAfterLoading());
    }
    System.Collections.IEnumerator BuildBootWorldAfterLoading()
    {
        yield return null;
        yield return null;
        BuildBootWorld();
    }
    void BuildBootWorld()
    {
        if (bootWorldDone) return;
        bootWorldDone = true;
        try
        {
            audioSrc = gameObject.AddComponent<AudioSource>();
            var musicGo = new GameObject("Music");
            musicGo.transform.SetParent(transform, false);
            musicSrc = musicGo.AddComponent<AudioSource>();
            musicSrc.loop = true; musicSrc.playOnAwake = false; musicSrc.volume = 0f;
            musicFilter = musicGo.AddComponent<AudioLowPassFilter>();
            musicFilter.cutoffFrequency = 22000f;
            crowdSrc = gameObject.AddComponent<AudioSource>();
            crowdSrc.loop = false; crowdSrc.playOnAwake = false;
            try { StartCoroutine(LoadAudioClips()); }
            catch (Exception e) { Debug.LogError("AWAKE LoadAudioClips start failed: " + e); }
            try { BuildConfetti(); }
            catch (Exception e) { Debug.LogError("AWAKE BuildConfetti failed: " + e); }
            // aim ring (red) + arrow
            aimRing = new GameObject("AimRing");
            var ringMat = World.Mat(new Color(1f, .16f, .16f, .92f), .4f);
            ringMat.SetFloat("_Mode", 3);
            ringMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            ringMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            ringMat.SetInt("_ZWrite", 0); ringMat.EnableKeyword("_ALPHABLEND_ON"); ringMat.renderQueue = 3200;
            ringMat.SetColor("_EmissionColor", new Color(.9f, .1f, .1f));
            ringMat.EnableKeyword("_EMISSION");
            for (int i = 0; i < 28; i++)
            {
                float a = i / 28f * Mathf.PI * 2;
                var seg = World.Box(aimRing.transform,
                    new Vector3(Mathf.Cos(a) * .42f, 0, Mathf.Sin(a) * .42f),
                    new Vector3(.11f, .03f, .05f), ringMat);
                seg.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
                seg.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            World.Cyl(aimRing.transform, Vector3.zero, .07f, .035f, ringMat);
            aimRing.SetActive(false);
            dropRing = new GameObject("DropRing");
            for (int i = 0; i < 24; i++)
            {
                float a = i / 24f * Mathf.PI * 2;
                var seg = World.Box(dropRing.transform,
                    new Vector3(Mathf.Cos(a) * .42f, 0, Mathf.Sin(a) * .42f),
                    new Vector3(.10f, .025f, .045f), ringMat);
                seg.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
                seg.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            dropRing.SetActive(false);
            aimArrow = new GameObject("AimArrow");
            var arrowMat = World.Mat(new Color(1f, .8f, .15f, .9f), .4f);
            arrowMat.SetColor("_EmissionColor", new Color(.8f, .55f, .05f));
            arrowMat.EnableKeyword("_EMISSION");
            // dotted arc trajectory dots (world-space, positioned each frame)
            aimDots = new GameObject[22];
            for (int i = 0; i < aimDots.Length; i++)
            {
                aimDots[i] = World.Sphere(aimArrow.transform, Vector3.zero,
                    Vector3.one * .075f, arrowMat);
                aimDots[i].GetComponent<Renderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            aimArrow.SetActive(false);
            try { BuildFootRings(); }
            catch (Exception e) { Debug.LogError("AWAKE BuildFootRings failed: " + e); }
            try { RebuildMap(); }
            catch (Exception e) { Debug.LogError("AWAKE RebuildMap failed: " + e); }
            try { BuildReferee(); }
            catch (Exception e) { Debug.LogError("AWAKE BuildReferee failed: " + e); }
            try { shuttleGo = World.BuildShuttle(selShuttle); }
            catch (Exception e) { Debug.LogError("AWAKE BuildShuttle failed: " + e); }
            shuttlePos = new Vector3(0, .4f, 2.6f);
            try { BuildShowcase(); }
            catch (Exception e) { Debug.LogError("AWAKE BuildShowcase failed: " + e); }
            if (ShotMode == "match") { StartMatch(); phase = "rally"; shuttleLive = true;
                shuttlePos = new Vector3(.4f, 1.7f, 1.2f); shuttleVel = new Vector3(0, 1.2f, -2.2f);
                scoreMe = 6; scoreAi = 5; touches = 2; PlayClip(me, "kick"); }
            else if (ShotMode.StartsWith("cut"))
            {
                StartMatch(); screen = Scr.Match; phase = "point";
                scoreMe = 6; scoreAi = 5; cutTeam = 0; cutWhy = LS("RA NGOÀI!", "OUT!");
                cutFocus = me.pos; PlayClip(me, "celebrate");
                if (ShotMode == "cutzoom") { cutStage = 0; cutStageT = .8f; }
                else if (ShotMode == "cutbanner") { cutStage = 1; cutStageT = .5f; }
                else
                {
                    cutStage = 2; replayDur = 3f; replayT = 1.4f; cutCamSnap = true;
                    replayFrames = new List<RecFrame>();
                    for (int i = 0; i <= 30; i++)
                    {
                        float ft = i / 30f;
                        var f = new RecFrame { t = ft,
                            shuttle = new Vector3(.3f, .4f + Mathf.Sin(ft * 3.1f) * 1.1f, 2.2f - ft * 4.4f),
                            pos = new Vector3[players.Count], face = new float[players.Count],
                            jumpY = new float[players.Count], moveAmt = new float[players.Count],
                            runPhase = new float[players.Count], clip = new string[players.Count],
                            clipT = new float[players.Count], clipDur = new float[players.Count],
                            footKind = new string[players.Count],
                            heroState = new string[players.Count], heroNorm = new float[players.Count],
                            shuttleVel = new Vector3(0, 1.2f, -4.4f),
                            fxKind = "fire", fxPower = .9f, fxSerial = 1 };
                        for (int k = 0; k < players.Count; k++)
                        { f.pos[k] = players[k].pos; f.face[k] = players[k].face; f.clip[k] = ""; f.footKind[k] = ""; f.heroState[k] = "Idle"; }
                        replayFrames.Add(f);
                    }
                }
            }
            else if (ShotMode == "select") screen = Scr.Select;
            else if (ShotMode == "menu") screen = Scr.Menu;
            if (ShotMode != "") { sun.shadows = LightShadows.None; QualitySettings.antiAliasing = 0; }
        }
        catch (Exception e) { Debug.LogError("BOOT world failed, menu fallback: " + e); }
        try { HotStore.MarkBootOk(); } catch (Exception e) { Debug.LogError("BOOT MarkBootOk failed: " + e); }
        Debug.Log("AWAKE DONE screen=" + screen);
    }
    void Start()
    {
        Debug.Log("START");
        try { CleanupOldObb(); }
        catch (Exception e) { Debug.LogError("START CleanupOldObb failed: " + e); }
        try { InitGoogle(); }
        catch (Exception e) { Debug.LogError("START InitGoogle failed: " + e); }
        // test hook: -hotbundle <zip> áp bundle local (kiểm chứng extract/apply)
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (args[i] == "-hotbundle")
            {
                try
                {
                    byte[] zip = System.IO.File.ReadAllBytes(args[i + 1]);
                    bool ok = HotStore.ExtractBundle(zip, out string err);
                    int ver = 0;
                    if (ok)
                    {
                        var cfg = JsonUtility.FromJson<HotStore.Config>(System.IO.File.ReadAllText(
                            System.IO.Path.Combine(Application.persistentDataPath, "hot/staging/config.json")));
                        ver = cfg.contentVersion;
                        ok = HotStore.CommitStaging(ver, out err);
                    }
                    if (ok) { ApplyHotConfig(); RefreshAfterHotApply(); HotStore.MarkBootOk(); }
                    Debug.Log("HOT_TEST " + (ok ? "OK" : "FAIL") + " v=" + HotStore.InstalledVersion +
                              " char0=" + Chars[0].name + " map0=" + World.Themes[0].name + " err=" + err);
                }
                catch (Exception e) { Debug.Log("HOT_TEST FAIL ex=" + e.Message); }
                return;
            }
        if (ShotMode == "")
            try { CheckHotUpdate(false); }
            catch (Exception e) { Debug.LogError("START CheckHotUpdate failed: " + e); }
    }

    // Xoá OBB bản cũ (main.<code cũ>.obb) giữ đúng bản hiện tại; best-effort, không xin quyền
    void CleanupOldObb()
    {
        try
        {
            if (Application.platform != RuntimePlatform.Android) return;
            string keep = "main." + HotStore.AppVersionCode + ".com.shuttlebreaker.game.obb";
            string[] roots = { "/storage/emulated/0/Android/obb/com.shuttlebreaker.game",
                               Application.persistentDataPath + "/../../obb/com.shuttlebreaker.game" };
            foreach (var dir in roots)
            {
                try
                {
                    if (!System.IO.Directory.Exists(dir)) continue;
                    foreach (var f in System.IO.Directory.GetFiles(dir, "main.*.obb"))
                        if (System.IO.Path.GetFileName(f) != keep)
                            try { System.IO.File.Delete(f); } catch { }
                }
                catch { }
            }
        }
        catch { }
    }

    void LoadPrefs()
    {
        selChar = Mathf.Clamp(PlayerPrefs.GetInt("char", 0), 0, 7); // kẹp lại sau ApplyHotConfig
        selOutfit = Mathf.Clamp(PlayerPrefs.GetInt("outfit", 0), 0, OutfitNames.Length - 1);
        selShuttle = Mathf.Clamp(PlayerPrefs.GetInt("shuttle", 0), 0, ShuttleNames.Length - 1);
        selMap = Mathf.Clamp(PlayerPrefs.GetInt("map", 0), 0, World.Themes.Length - 1);
        selMode = Mathf.Clamp(PlayerPrefs.GetInt("mode", 0), 0, 1);
        selDiff = Mathf.Clamp(PlayerPrefs.GetInt("diff", 1), 0, DiffNames.Length - 1);
        maxTouches = PlayerPrefs.GetInt("touches", 5);
        if (maxTouches != 0 && maxTouches != 3 && maxTouches != 5 && maxTouches != 6) maxTouches = 5;
        bestOf = PlayerPrefs.GetInt("bestOf", 1) == 3 ? 3 : 1;
        swipeMode = PlayerPrefs.GetInt("swipe", 1) == 1;
        showButtons = PlayerPrefs.GetInt("buttons", 1) == 1;
        soundOn = PlayerPrefs.GetInt("sound", 1) == 1;
        musicOn = PlayerPrefs.GetInt("music", 1) == 1;
        musicVol = PlayerPrefs.GetFloat("musicVol", .8f);
        sfxVol = PlayerPrefs.GetFloat("sfxVol", .9f);
        lang = Mathf.Clamp(PlayerPrefs.GetInt("lang", 0), 0, 3); langEN = lang != 0;
        replayOn = PlayerPrefs.GetInt("replay", 1) == 1;
        vibrateOn = PlayerPrefs.GetInt("vibrate", 1) == 1;
        quality = Mathf.Clamp(PlayerPrefs.GetInt("quality", 1), 0, 2);
        touchMode = Mathf.Clamp(PlayerPrefs.GetInt("touchMode", 0), 0, TouchModeNames.Length - 1);
        camView = Mathf.Clamp(PlayerPrefs.GetInt("camView", 0), 0, 3);
        camHeight = Mathf.Clamp01(PlayerPrefs.GetFloat("camHeight", .5f));
        camDist = Mathf.Clamp01(PlayerPrefs.GetFloat("camDist", .5f));
        btnScale = Mathf.Clamp01(PlayerPrefs.GetFloat("btnScale", .5f));
        btnOffX = Mathf.Clamp01(PlayerPrefs.GetFloat("btnOffX", .5f));
        btnOffY = Mathf.Clamp01(PlayerPrefs.GetFloat("btnOffY", .5f));
        btnAlpha = Mathf.Clamp(PlayerPrefs.GetFloat("btnAlpha", 1f), .25f, 1f);
        for (int i = 0; i < 5; i++)
        {
            btnPerX[i] = Mathf.Clamp(PlayerPrefs.GetFloat("btnPerX" + i, 0f), -340f, 340f);
            btnPerY[i] = Mathf.Clamp(PlayerPrefs.GetFloat("btnPerY" + i, 0f), -300f, 300f);
            btnPerSz[i] = Mathf.Clamp01(PlayerPrefs.GetFloat("btnPerSz" + i, .5f));
        }
        playerName = PlayerPrefs.GetString("name", "Khách");
        if (string.IsNullOrEmpty(playerName)) playerName = "Khách";
        level = Mathf.Max(1, PlayerPrefs.GetInt("level", 1));
        xp = Mathf.Max(0, PlayerPrefs.GetInt("xp", 0));
        wins = Mathf.Max(0, PlayerPrefs.GetInt("wins", 0));
        matches = Mathf.Max(0, PlayerPrefs.GetInt("matches", 0));
    }
    public void SavePrefs()
    {
        PlayerPrefs.SetInt("char", selChar); PlayerPrefs.SetInt("outfit", selOutfit);
        PlayerPrefs.SetInt("shuttle", selShuttle); PlayerPrefs.SetInt("map", selMap);
        PlayerPrefs.SetInt("mode", selMode); PlayerPrefs.SetInt("diff", selDiff);
        PlayerPrefs.SetInt("touches", maxTouches);
        PlayerPrefs.SetInt("bestOf", bestOf);
        PlayerPrefs.SetInt("swipe", swipeMode ? 1 : 0);
        PlayerPrefs.SetInt("buttons", showButtons ? 1 : 0);
        PlayerPrefs.SetInt("sound", soundOn ? 1 : 0);
        PlayerPrefs.SetInt("music", musicOn ? 1 : 0);
        PlayerPrefs.SetFloat("musicVol", musicVol);
        PlayerPrefs.SetFloat("sfxVol", sfxVol);
        PlayerPrefs.SetInt("lang", lang);
        PlayerPrefs.SetInt("replay", replayOn ? 1 : 0);
        PlayerPrefs.SetInt("vibrate", vibrateOn ? 1 : 0);
        PlayerPrefs.SetInt("quality", quality);
        PlayerPrefs.SetInt("touchMode", touchMode);
        PlayerPrefs.SetInt("camView", camView);
        PlayerPrefs.SetFloat("camHeight", camHeight);
        PlayerPrefs.SetFloat("camDist", camDist);
        PlayerPrefs.SetFloat("btnScale", btnScale);
        PlayerPrefs.SetFloat("btnOffX", btnOffX);
        PlayerPrefs.SetFloat("btnOffY", btnOffY);
        PlayerPrefs.SetFloat("btnAlpha", btnAlpha);
        for (int i = 0; i < 5; i++)
        {
            PlayerPrefs.SetFloat("btnPerX" + i, btnPerX[i]);
            PlayerPrefs.SetFloat("btnPerY" + i, btnPerY[i]);
            PlayerPrefs.SetFloat("btnPerSz" + i, btnPerSz[i]);
        }
        PlayerPrefs.SetString("name", playerName);
        PlayerPrefs.SetInt("level", level); PlayerPrefs.SetInt("xp", xp);
        PlayerPrefs.SetInt("wins", wins); PlayerPrefs.SetInt("matches", matches);
        PlayerPrefs.Save();
    }
    static int nativeW, nativeH;
    Renderer[] dropRends, aimRends;
    // nhớ danh sách renderer, khỏi cấp phát lại mỗi frame
    static Renderer[] Rends(GameObject go, ref Renderer[] cache)
    {
        if (cache == null || cache.Length == 0 || cache[0] == null || !cache[0].transform.IsChildOf(go.transform))
            cache = go.GetComponentsInChildren<Renderer>(true);
        return cache;
    }
    void ApplyQuality()
    {
        QualitySettings.antiAliasing = quality == 2 ? 4 : quality == 1 ? 2 : 0;
        // điện thoại: giảm độ phân giải dựng hình ở mức Thấp/Vừa cho đỡ nóng máy
        if (Application.isMobilePlatform)
        {
            if (nativeW == 0) { nativeW = Screen.width; nativeH = Screen.height; }
            float k = quality == 2 ? 1f : quality == 1 ? .8f : .65f;
            Screen.SetResolution(Mathf.RoundToInt(nativeW * k), Mathf.RoundToInt(nativeH * k), true);
        }
        QualitySettings.shadowResolution = quality == 2 ? ShadowResolution.High :
            quality == 1 ? ShadowResolution.Medium : ShadowResolution.Low;
        QualitySettings.shadowDistance = 28;
        QualitySettings.shadowCascades = quality == 2 ? 2 : 1;
        QualitySettings.shadowProjection = ShadowProjection.CloseFit;
        QualitySettings.lodBias = quality == 2 ? 2.2f : 1.4f;
        QualitySettings.maximumLODLevel = 0;
        QualitySettings.pixelLightCount = 3;
        QualitySettings.softParticles = quality > 0;
        QualitySettings.realtimeReflectionProbes = quality == 2;
        QualitySettings.globalTextureMipmapLimit = quality == 0 ? 1 : 0;
        QualitySettings.anisotropicFiltering = quality == 0 ? AnisotropicFiltering.Disable : AnisotropicFiltering.ForceEnable;
        if (sun != null) sun.shadows = quality == 2 ? LightShadows.Soft : LightShadows.Hard;
    }

    void RebuildMap()
    {
        selMap = Mathf.Clamp(selMap, 0, World.Themes.Length - 1);
        if (mapRoot != null) { Destroy(mapRoot); Resources.UnloadUnusedAssets(); }
        mapRoot = World.BuildMap(selMap);
        builtMap = selMap;
        var T = World.Themes[selMap];
        cam.backgroundColor = T.sky;
        RenderSettings.fogColor = T.fog;
        RenderSettings.fogDensity = T.fogDensity * .5f; // phông xa rõ, không bị sương rửa màu
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        // ánh sáng điện ảnh riêng từng map như ảnh minh hoạ
        var ambSky = new[]{ new Color(.62f,.78f,.98f), new Color(.66f,.80f,1f),
            new Color(.98f,.62f,.52f), new Color(.30f,.34f,.62f), new Color(.72f,.84f,1f) };
        var ambEq = new[]{ new Color(.48f,.68f,.42f), new Color(.55f,.68f,.50f),
            new Color(.92f,.66f,.46f), new Color(.34f,.30f,.52f), new Color(.78f,.86f,.98f) };
        var ambGnd = new[]{ new Color(.42f,.32f,.20f), new Color(.46f,.42f,.34f),
            new Color(.58f,.42f,.28f), new Color(.20f,.18f,.30f), new Color(.72f,.80f,.92f) };
        RenderSettings.ambientSkyColor = ambSky[selMap];
        RenderSettings.ambientEquatorColor = ambEq[selMap];
        RenderSettings.ambientGroundColor = ambGnd[selMap];
        RenderSettings.ambientIntensity = selMap == 3 ? .85f : 1.05f;
        RenderSettings.reflectionIntensity = selMap == 3 ? 1.2f : .8f;
        sun.color = T.sun;
        sun.intensity = new[]{ 1.65f, 1.6f, 1.5f, 1.05f, 1.45f }[selMap];
        sun.shadowStrength = selMap == 3 ? .55f : .92f;
        sun.transform.rotation = Quaternion.Euler(
            new[]{ 50f, 54f, 34f, 58f, 46f }[selMap],
            new[]{ -42f, -30f, -68f, -20f, -36f }[selMap], 0);
        if (snowPs != null)
        {
            if (T.snow && !snowPs.isPlaying) snowPs.Play();
            if (!T.snow && snowPs.isPlaying)
                snowPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        if (refChair != null) { /* chair persists */ }
    }
    void BuildReferee()
    {
        refChair = World.BuildRefereeChair();
        refChair.transform.position = new Vector3(3.35f, 0, 0);
        refChair.transform.rotation = Quaternion.Euler(0, -90, 0);
        var tex = HotStore.LoadTexture("Textures/ref-0");
        refRoot = Glb.BuildCharacter("ref", tex, 1.02f, true, out refBones);
        // Mặt ghế cao 1.755 (tâm 1.72 + nửa dày .035); xương hông ở .37*1.02
        // trên gốc model, mông thấp hơn hông ~.085 -> gốc 1.46 thì mông chạm
        // đúng mặt ghế. Lùi +x .10 cho lưng tựa sát lưng ghế (phía +x).
        refRoot.transform.position = new Vector3(3.38f, 1.46f, 0);
        refRoot.transform.rotation = Quaternion.Euler(0, -90, 0);
        // whistle in mouth
        var whistle = World.Box(refBones[Glb.BI("head")], new Vector3(0, .055f, .16f),
            new Vector3(.035f, .025f, .06f), World.Mat(new Color(.12f, .12f, .16f), .6f));
    }
    void BuildShowcase()
    {
        if (showcase != null) DestroyImmediate(showcase);
        var tex = CharTex(selChar, selOutfit);
        Debug.Log("SHOWCASE tex=" + (tex != null));
        showcase = Glb.BuildCharacter("char" + LegacyCharIdx(selChar), tex, 1.18f, false, out showcaseBones);
        Debug.Log("SHOWCASE built");
        // jersey number is printed on the model texture
        Debug.Log("SHOWCASE jersey");
        showcase.transform.position = new Vector3(0, 0, 2.7f); // menu 1 nhân vật ở giữa sân
        if (showcase2 != null) DestroyImmediate(showcase2);
        showcase2 = null; showcase2Bones = null;
    }
    GameObject AddJersey(GameObject root, Transform[] bones, int ci)
    {
        var tex = HotStore.LoadTexture("Textures/jersey" + ci);
        var mat = new Material(Shader.Find("Standard"));
        mat.mainTexture = tex; mat.SetFloat("_Mode", 3);
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0); mat.EnableKeyword("_ALPHABLEND_ON"); mat.renderQueue = 3100;
        mat.SetFloat("_Glossiness", .3f);
        // curved plane on the back (-z), attached to chest bone
        var go = new GameObject("jersey");
        go.transform.SetParent(bones[Glb.BI("chest")], false);
        go.transform.localPosition = new Vector3(0, -.02f, -.145f);
        go.transform.localRotation = Quaternion.Euler(0, 180, 0);
        int seg = 12; float w = .30f, h = .34f, curve = .10f;
        var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
        for (int r = 0; r <= 1; r++) for (int i = 0; i <= seg; i++)
        {
            float t = i / (float)seg; float x = (t - .5f) * w;
            float z = -curve * (1 - Mathf.Pow((t - .5f) * 2, 2));
            verts.Add(new Vector3(x, (r - .5f) * h, z));
            uvs.Add(new Vector2(t, r));
        }
        for (int i = 0; i < seg; i++)
        {
            int a = i, b = i + 1, c = i + seg + 1, d = i + seg + 2;
            tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d);
        }
        var mesh = new Mesh(); mesh.vertices = verts.ToArray(); mesh.uv = uvs.ToArray();
        mesh.triangles = tris.ToArray(); mesh.RecalculateNormals();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }
    void BuildConfetti()
    {
        var go = new GameObject("Confetti");
        confetti = go.AddComponent<ParticleSystem>();
        confetti.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = confetti.main;
        main.duration = 1.4f; main.loop = false; main.startLifetime = 1.6f;
        main.startSpeed = 3.2f; main.startSize = .07f; main.maxParticles = 260;
        main.gravityModifier = .55f; main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = confetti.emission; em.enabled = false;
        var shape = confetti.shape; shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 42; shape.radius = .4f;
        var col = confetti.colorOverLifetime; col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(new Color(1f, .8f, .2f), 0),
                             new GradientColorKey(new Color(1f, .35f, .55f), .5f),
                             new GradientColorKey(new Color(.3f, .85f, 1f), 1) },
                     new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .7f), new GradientAlphaKey(0, 1) });
        col.color = grad;
        var rend = confetti.GetComponent<ParticleSystemRenderer>();
        var psh = Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Standard");
        rend.material = ParticleMat(SoftDot());
        go.transform.position = new Vector3(0, 2.2f, 2.4f);
        go.transform.rotation = Quaternion.Euler(-90, 0, 0);
        // floating golden motes drifting over the court
        var moteGo = new GameObject("Motes");
        var motes = moteGo.AddComponent<ParticleSystem>();
        var mm = motes.main;
        mm.duration = 6f; mm.loop = true; mm.startLifetime = 5f;
        mm.startSpeed = .16f; mm.startSize = .035f; mm.maxParticles = 130;
        mm.simulationSpace = ParticleSystemSimulationSpace.World;
        mm.startColor = new Color(1f, .88f, .55f, .55f);
        var mem = motes.emission; mem.rateOverTime = 16f;
        var mshape = motes.shape; mshape.shapeType = ParticleSystemShapeType.Box;
        mshape.scale = new Vector3(9f, 2.6f, 11f);
        var mrend = motes.GetComponent<ParticleSystemRenderer>();
        mrend.material = ParticleMat(SoftDot());
        // tuyết rơi hạt tròn mềm (chỉ bật ở map tuyết)
        var snowGo = new GameObject("Snow");
        snowPs = snowGo.AddComponent<ParticleSystem>();
        var sm = snowPs.main;
        sm.duration = 8f; sm.loop = true; sm.startLifetime = 6f;
        sm.startSpeed = .55f; sm.startSize = .11f; sm.maxParticles = 800;
        sm.simulationSpace = ParticleSystemSimulationSpace.World;
        sm.startColor = new Color(1, 1, 1, .92f);
        sm.gravityModifier = .06f;
        var sem = snowPs.emission; sem.rateOverTime = 120f;
        var sshape = snowPs.shape; sshape.shapeType = ParticleSystemShapeType.Box;
        sshape.scale = new Vector3(13f, .4f, 14f);
        var srend = snowPs.GetComponent<ParticleSystemRenderer>();
        srend.material = ParticleMat(FlakeTex());
        snowGo.transform.position = new Vector3(0, 5.6f, 0);
        snowGo.transform.rotation = Quaternion.Euler(90, 0, 0);
        snowPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        moteGo.transform.position = new Vector3(0, 1.5f, 0);
        motes.Play();
    }

    // ---------- match setup ----------
    Player MakePlayer(int ci, int team, bool ai, bool mate, Vector3 home)
    {
        ci = Mathf.Clamp(ci, 0, Chars.Length - 1);
        GameObject root; Transform[] bones = null; Animator anim = null;
        // Hero mới: model thật (Game.HeroesNew.cs), cao 1.18 như model cũ;
        // build lỗi/null thì fallback Glb cũ để trận không vỡ. Nhân vật
        // hot dữ liệu giữ model Glb + pose thủ tục như trước.
        if (IsNewHero(ci)) root = BuildHeroModel(ci, 1.18f, out anim);
        else root = null;
        if (root == null)
        {
            anim = null;
            var tex = CharTex(ci, ai ? 0 : selOutfit);
            root = Glb.BuildCharacter("char" + LegacyCharIdx(ci), tex, 1.18f, false, out bones);
        }
        var p = new Player
        {
            root = root, bones = bones, animator = anim, charIdx = ci, team = team, isAI = ai, isMate = mate,
            pos = home, home = home,
            speedStat = Chars[ci].speed, powerStat = Chars[ci].power, jumpStat = Chars[ci].jump,
            face = team == 0 ? 180 : 0, faceTarget = team == 0 ? 180 : 0
        };
        p.jersey = null;
        root.transform.position = home;
        return p;
    }
    int[] lobbyBots;
    int BotChar(int i) => lobbyBots != null && i < lobbyBots.Length ? lobbyBots[i] : (selChar + i) % Chars.Length;
    public void StartMatch()
    {
        if (builtMap != selMap) RebuildMap(); // chốt: map trong trận = map đã chọn
        foreach (var p in players) Destroy(p.root);
        players.Clear();
        if (showcase != null) showcase.SetActive(false);
        if (showcase2 != null) showcase2.SetActive(false);
        if (shuttleGo != null) Destroy(shuttleGo);
        shuttleGo = World.BuildShuttle(selShuttle);
        var trail = shuttleGo.AddComponent<TrailRenderer>(); shuttleTrail = trail;
        trail.time = .45f; trail.startWidth = .14f; trail.endWidth = 0f;
        trail.minVertexDistance = .015f; trail.numCornerVertices = 4; trail.numCapVertices = 4;
        ClearFlightFx();
        trail.material = ParticleMat(SoftDot());
        trail.startColor = new Color(1f, .85f, .35f, .85f);
        trail.endColor = new Color(1f, .45f, .15f, 0f);
        if (selMode == 2) SetupOnlinePlayers();
        else
        {
        me = MakePlayer(selChar, 0, false, false, new Vector3(0, 0, 2.9f));
        players.Add(me);
        int opp = BotChar(1);
        players.Add(MakePlayer(opp, 1, true, false, new Vector3(0, 0, -2.9f)));
        if (selMode == 1)
        {
            players.Add(MakePlayer(BotChar(2), 0, true, true, new Vector3(-1.1f, 0, 1.5f)));
            players.Add(MakePlayer(BotChar(3), 1, true, false, new Vector3(1.1f, 0, -1.5f)));
            me.home = new Vector3(.7f, 0, 3.1f); me.pos = me.home;
        }
        }
        scoreMe = 0; scoreAi = 0; setsMe = setsAi = preSetsMe = preSetsAi = 0; stamina = 1; energy = .5f; hype = 0; botHype = 0;
        shuttleSquash = Vector3.one;
        combo = 0; comboT = 0; heroCd = 0; heroBuffT = 0; dashT = 0;
        comboKind = ""; comboWindow = spinPrimeT = rescuePrimeT = curveNextT = fireZoneT = rescueRingT = 0;
        wind = new Vector2(HotStore.WindBase[selMap] * hotWindScale, 0); windTargetX = wind.x; windTargetZ = 0; windT = 6;
        skillCd = new float[4]; paused = false;
        if (Doubles && maxTouches == 5) maxTouches = 6; // GDD TouchRule 2v2: 6 chạm
        // Chủ phòng (ghế 0) giao cầu đầu trận. Máy khách lật sân nên đội
        // giao cầu theo góc nhìn local là 1 nếu khách ở ghế lẻ; trước đây
        // mọi máy đều tự đặt serveTeam=0 nên cả hai bên cùng hiện
        // "Bạn giao cầu" cho tới khi snapshot đầu tiên tới (video 2 máy
        // v1.14.0: khách kẹt giao cầu, tỉ số không cập nhật).
        serveTeam = selMode == 2 && !netHost && (mySeat & 1) == 1 ? 1 : 0;
        SetupServe();
        screen = Scr.VS; vsT = 2.4f;
        Whistle(2, false, true); // vào trận: còi phát cầu
    }
    void SetupServe()
    {
        phase = "serve"; phaseT = 0; serveWhistled = false; touches = 0; rallyHits = 0; lastTouchTeam = -1;
        combo = 0; comboT = 0; lastReceiveKind = ""; botCoyoteT = 0; lastBlockRally = -1;
        lastShotKind = ""; lastShotPower = 0; lastShotHero = -1; lastShotPerfect = false;
        rec.Clear(); replayFrames = null; cutStage = -1; cutSkipArmed = false; Time.timeScale = 1f;
        shuttleLive = false; pendPlayer = null; ClearFlightFx();
        var holder = Server(serveTeam);
        if (holder != null)
        {
            holder.pos = new Vector3(0, 0, serveTeam == 0 ? 4.45f : -4.45f); // giao từ cuối sân
            shuttlePos = FootPoint(holder) + new Vector3(0, .25f, 0);
        }
        foreach (var p in players) { p.aiDecided = false; p.aiHasPlan = false; p.aiVel = Vector3.zero; }
    }
    Vector3 FootPoint(Player p)
    {
        float dir = p.team == 0 ? -1 : 1;
        return p.pos + new Vector3(0, .34f, dir * .34f);
    }
    // Vị trí bàn chân đá (xương chân phải) ở tư thế hiện tại
    Vector3 ContactPoint(Player p)
    {
        if (p.bones == null || p.bones.Length <= 16) return FootPoint(p);
        Vector3 c = p.bones[p.leftFoot ? 13 : 16].position + Vector3.up * .06f;
        c.y = Mathf.Max(c.y, .15f);
        return c;
    }
    // Hết một ván: đủ số ván thì kết thúc trận, chưa đủ thì sang ván mới
    void FinishSet(bool won)
    {
        // gán từ số ván trước điểm này (không cộng dồn) để khách online không đếm 2 lần
        int w = (won ? preSetsMe : preSetsAi) + 1;
        if (won) setsMe = w; else setsAi = w;
        if (w > bestOf / 2) { EndMatch(won); return; }
        Toast(LS1("Tỉ số ván {0}", "Sets {0}", setsMe + " — " + setsAi));
        // khách online giữ điểm, chờ chủ phòng gửi 0-0
        if (!(netStarted && !netHost)) { scoreMe = 0; scoreAi = 0; serveTeam = won ? 1 : 0; }
        SetupServe();
        Whistle(2, false, true);
    }
    void EndMatch(bool won)
    {
        phase = "over"; screen = Scr.Win; LockPointState(); shuttleVel = Vector3.zero;
        matches++; if (won) wins++;
        xp += won ? 60 : 25;
        while (xp >= level * 100) { xp -= level * 100; level++; }
        SavePrefs();
        PlayClip(me, won ? "celebrate" : "lose");
        if (won) { confetti.transform.position = me.pos + Vector3.up * 1.6f; confetti.Emit(220); }
        PlayCrowd(won, won);
        Whistle(3, true); // hết trận: 2 ngắn + 1 dài
    }
    public bool PointLocked => phase == "point" || phase == "over" || cutStage >= 0;
    void LockPointState()
    {
        // Khóa cứng sau điểm: hủy cú đá đang chờ (nguyên nhân "tính điểm rồi
        // vẫn đá sang"), buffer, dash, aim/charge, joystick; cầu đứng yên.
        pendPlayer = null; pendPerfect = false; juggleBufferT = 0;
        dashT = 0; dashRescue = false; coyoteT = 0; grazeSave = false;
        aiming = false; chargeKind = ""; joyActive = false;
        joyPointer = -1; aimPointer = -1;
        shuttleLive = false; curveAmt = 0; magnusT = 0;
        foreach (var q in players) q.moveAmt = 0;
    }
    void AwardPoint(int team, string why)
    {
        if (phase == "point" || phase == "over") return;
        if (TutActive) return; // đang tập: không tính điểm
        preSetsMe = setsMe; preSetsAi = setsAi;
        if (team == 0) scoreMe++; else scoreAi++;
#if UNITY_ANDROID || UNITY_IOS
        if (vibrateOn) Handheld.Vibrate(); // rung ngắn khi có điểm
#endif
        phase = "point"; phaseT = 999f;
        LockPointState();
        bool highlight = team == 0 && (rallyHits >= 9 || blockFlag ||
            ((lastMyKind == "fire" || lastMyKind == "jump") && lastMyPower > .8f) ||
            (rescueFlag && rallyHits >= 5) ||
            // Chiêu kết thúc mạnh/đẹp cũng là highlight: ultimate, đập sàn,
            // móc, xoáy PERFECT — replay sẽ phát đúng hiệu ứng của chiêu đó.
            lastShotHero >= 0 || lastShotKind == "slam" ||
            ((lastShotKind == "fire" || lastShotKind == "spin" || lastShotKind == "jump" ||
              lastShotKind == "sweep" || lastShotKind == "cup" || lastShotKind == "counter") &&
             (lastShotPerfect || lastShotPower > .8f)));
        banner = highlight ? LS("PHA BÓNG ĐẸP!", "GREAT RALLY!") : ""; bannerT = highlight ? 1.15f : 0f;
        highlightT = highlight ? 1.6f : 0f;
        cutStage = 0; cutStageT = 0; cutTeam = team; cutWhy = why; cutHighlight = highlight;
        cutElapsed = 0; cutSkipArmed = false;
        // A finger still held from the scoring kick must not fall through onto
        // the Skip button that appears in the same bottom-right corner.
        aiming = false; chargeKind = ""; joyActive = false;
        joyPointer = -1; aimPointer = -1;
        var focusP = players.Find(q => q.team == team && !q.isMate);
        cutFocus = focusP != null ? focusP.pos : Vector3.zero;
        // Highlight always gets the full slow replay, even for a short rally
        // or when the ordinary point-replay toggle is off.
        replayFrames = null; replayT = 0; replayDur = 0;
        replaySpeed = highlight ? HighlightReplaySpeed : ReplaySpeed;
        replayFxSerial = int.MinValue;
        if (replayOn || highlight)
        {
            // Highlight lấy gọn pha kết thúc rồi quay chậm .38x: đủ thấy cú
            // tâng/dựng bóng + chiêu cuối mà không kéo replay quá dài.
            float window = highlight ? 2.1f : 1.9f;
            var frames = rec.FindAll(f => f.t >= recClock - window);
            if (frames.Count < 3 && rec.Count >= 3)
                frames = rec.GetRange(Mathf.Max(0, rec.Count - 45),
                    Mathf.Min(45, rec.Count));
            if (frames.Count >= 2)
            {
                replayFrames = frames;
                replayDur = Mathf.Max(.9f,
                    (frames[frames.Count - 1].t - frames[0].t) / replaySpeed);
            }
        }
        Time.timeScale = highlight ? .42f : .55f; // slow-mo zoom stage
        bannerCol = team == 0 ? new Color(1f, .85f, .25f) : new Color(1f, .45f, .45f);
        serveTeam = team;
        // Trọng tài thổi còi + giơ tay chỉ về bên ăn điểm (team 0 phía +z
        // là tay phải của trọng tài, team 1 phía -z là tay trái).
        refSignalTeam = team; refSignalT = 1.7f;
        Whistle(why != null && why.Contains("NGOÀI") ? 2 : 1); // ra ngoài: 2 hồi còi
        var scorer = players.Find(p => p.team == team && !p.isMate);
        if (scorer != null) PlayClip(scorer, "celebrate");
        if (team == 0) { confetti.transform.position = me.pos + Vector3.up * 1.7f;
            confetti.Emit(highlightT > 0 ? 260 : 150); if (highlightT > 0) camShake = .22f; }
        PlayCrowd(highlight, team == 0); // khán giả reo ăn điểm / highlight
        blockFlag = false; rescueFlag = false; lastMyKind = ""; lastMyPower = 0;
        lastShotKind = ""; lastShotPower = 0; lastShotHero = -1; lastShotPerfect = false;
        energy = Mathf.Clamp01(energy + .18f);
        if (team == 0) AddHype(highlight ? 28 : 14, highlight);
        else botHype = Mathf.Min(100f, botHype + 16f);
    }

    public void AddHype(float amount, bool big)
    {
        float before = hype;
        hype = Mathf.Clamp(hype + amount * hotHypeGainMul, 0, 100);
        energy = Mathf.Clamp01(energy + amount * .004f);
        if (before < 50 && hype >= 50) { Toast(LS("Khán giả HYPE! Skill hero sẵn sàng", "Crowd HYPE! Hero skill ready")); }
        if (before < 100 && hype >= 100)
        {
            banner = LS("HYPE MAX!", "HYPE MAX!"); bannerT = 1.3f; bannerCol = new Color(1f, .55f, .1f);
            confetti.transform.position = (me != null ? me.pos : Vector3.zero) + Vector3.up * 1.8f;
            confetti.Emit(180);
            PlayCrowd(true, true);
        }
        else if (big && hype >= 70) Toast("HYPE " + Mathf.RoundToInt(hype) + "%");
    }
    bool IncomingToMe()
    {
        return phase == "rally" && shuttleLive && shuttlePos.z > -.65f &&
            (lastTouchTeam == 1 || shuttleVel.z > .8f);
    }
    public string ReceiveLabel() { return IncomingToMe() ? L("ĐỠ", "RECEIVE") : L("TÂNG", "JUGGLE"); }

    // ---------- kicking ----------
    float Grav => hotGravity; // -8.6
    // Vật lý đá cầu thật: cầu nhẹ + lông cản gió rất lớn.
    // - Drag bậc hai a=-k|v|v (k=hotDragUp~0.13): đá mạnh cầu lao nhanh
    //   lúc đầu rồi chậm dần rõ rệt, không bay thẳng như quả bóng.
    // - Khi rơi đế xuống, lông xòe như chiếc dù: hãm tốc độ rơi về
    //   -hotTerminal (~3.7 m/s) nên cầu lơ lửng, rơi chậm, dễ đỡ/tâng.
    // Mọi nơi (cầu thật, dự đoán điểm rơi/đón, solver, đường ngắm) dùng
    // chung StepShuttle để bot + vòng rơi khớp quỹ đạo thật.
    void StepShuttle(ref Vector3 p, ref Vector3 v, float dt, float curve, ref float magT)
    {
        float sp = v.magnitude;
        v -= v * (hotDragUp * sp * dt); // drag bậc hai
        v.y += Grav * dt;
        if (v.y < -hotTerminal) // lông hãm khi rơi: tiến dần về tốc độ rơi cuối
            v.y += (-hotTerminal - v.y) * Mathf.Min(1f, hotDragDown * dt);
        float magnus = magT > 0 ? curve : curve * .25f;
        if (magT > 0) magT -= dt;
        v.x += (magnus + wind.x) * dt;
        v.z += wind.y * dt;
        p += v * dt;
    }
    Vector3 LaunchVel(Vector3 from, Vector3 target, float flight)
    {
        return new Vector3((target.x - from.x) / flight,
            (target.y - from.y - .5f * Grav * flight * flight) / flight,
            (target.z - from.z) / flight);
    }
    // Solver quỹ đạo có drag/gió/xoáy: mô phỏng bằng StepShuttle rồi chỉnh
    // vận tốc (ngang theo sai số điểm rơi, dọc theo độ cao qua lưới + thời
    // gian bay) để cầu rơi đúng điểm ngắm, qua lưới thật, cắm xuống cuối sân.
    Vector3 SolveLaunch(Vector3 from, Vector3 target, float flight, string kind, float curveMag = 0f)
    {
        float mag = curveMag > 0f ? curveMag : kind == "spin" ? 2.6f : kind == "cup" ? 3.0f : 0f;
        float curve = mag > 0f ? (target.x >= from.x ? mag : -mag) : 0f;
        bool crossNet = (from.z > 0) != (target.z > 0) &&
                        kind != "juggle" && kind != "receive" && kind != "chest" && kind != "pass";
        var vel = LaunchVel(from, target, flight);
        for (int iter = 0; iter < 20; iter++)
        {
            Vector3 q = from, v = vel; float dt = 1f / 120f;
            float magT = kind == "cup" ? .85f : mag > 0f ? .5f : 0f;
            float netH = 99f, t = 0f; Vector3 prev = q;
            while (t < flight + 2f)
            {
                prev = q; StepShuttle(ref q, ref v, dt, curve, ref magT); t += dt;
                if (prev.z * q.z < 0 && netH > 90f) netH = q.y;
                if (t > flight * .4f && q.y <= target.y && v.y < 0) break;
            }
            float errX = target.x - q.x, errZ = target.z - q.z;
            float netErr = crossNet && netH < 1.60f ? 1.60f - netH : 0f;
            if (errX * errX + errZ * errZ < .0016f && netErr <= 0f) break;
            float gain = 1.25f / Mathf.Max(t, .35f);
            vel.x += errX * gain; vel.z += errZ * gain;
            if (netErr > 0f) vel.y += netErr * 2.2f; // nâng cung qua lưới
            else vel.y -= (t - flight) * 1.1f; // bay lâu -> hạ cung, nhanh -> nâng
            vel.y = Mathf.Clamp(vel.y, -2f, 9f);
        }
        return vel;
    }
    void DoKick(Player p, Vector3 target, float power, string kind, int hero = -1, string fxKind = "",
                string clipOverride = "")
    {
        if (p == null || PointLocked) return; // sau điểm không ai đá nữa
        bool serveKind = kind == "serve" || kind == "servejuggle";
        if (serveKind && (phase != "serve" || !serveWhistled)) return;
        if (!serveKind && phase != "rally") return;
        // shuttle falls to the foot first, then flies
        footKind[p] = kind;
        pendPlayer = p; pendTarget = target; pendPower = power; pendKind = kind; pendHero = hero; pendFxKind = fxKind; pendT = 0;
        // Clip logic 12 chiêu: tâng thấp/cao theo lực, phát/móc/đập/quét/
        // cúp/xoáy/cứu/phản công/ultimate tách riêng (PlayClip map sang
        // state Animator của hero mới, pose thủ tục cho Chị Đại).
        PlayClip(p, clipOverride != "" ? clipOverride :
            kind == "juggle" || kind == "servejuggle" ? (power > .55f ? "juggleHigh" : "juggleLow") :
            kind == "receive" ? (shuttlePos.y < .48f ? "rescue" : "receive") :
            kind == "chest" ? "chest" : kind == "pass" ? "juggleLow" :
            kind == "serve" ? "serve" : kind == "fire" || kind == "jump" ? "fire" :
            kind == "slam" ? "slam" : kind == "sweep" ? "sweep" : kind == "cup" ? "cup" :
            kind == "counter" ? "counter" : kind == "heel" ? "heel" :
            kind == "spin" ? "spin" : "kick");
        // Không chữ/cut-in: chỉ khựng hình rất ngắn cho móc/đập sàn khi offline.
        if (p == me && selMode != 2 && (kind == "fire" || kind == "slam" || kind == "sweep"))
        { hitstopT = Mathf.Max(hitstopT, .035f); Time.timeScale = .12f; }
    }
    void FireKick()
    {
        if (PointLocked || pendPlayer == null) { pendPlayer = null; return; }
        var p = pendPlayer; var target = pendTarget; float power = pendPower; string kind = pendKind;
        int hero = pendHero; string fxKind = pendFxKind; pendPlayer = null; pendHero = -1; pendFxKind = "";
        bool wasPerfect = pendPerfect && (p.remote || p.team == 0 && !p.isMate);
        Vector3 from = ContactPoint(p);
        if (kind == "chest") from = p.pos + new Vector3(0, 1.02f, (p.team == 0 ? -1 : 1) * .30f);
        if (kind == "servejuggle" || ((kind == "receive" || kind == "chest" || kind == "juggle") && !p.isAI))
            target = FootPoint(p); // đỡ/tâng người chơi: cầu nảy ngay trước chân
        // bot đỡ tới điểm dựng bóng đã chọn (không nảy tại chỗ rồi loay hoay)
        // bot tâng dựng bóng tới vị trí đã chọn (gần lưới/phía trống) để đập tiếp
        botCoyoteT = 0;
        if (kind == "jump" || kind == "fire" || kind == "slam" || kind == "sweep" || kind == "counter")
            from.y = Mathf.Clamp(from.y, .9f, 1.45f);
        if (kind == "cup") from.y = Mathf.Clamp(from.y, .8f, 1.35f);
        shuttlePos = from;
        float dist = Vector3.Distance(new Vector3(from.x, 0, from.z), new Vector3(target.x, 0, target.z));
        float flight;
        if (kind == "receive" || kind == "chest") flight = Mathf.Lerp(.78f, 1.55f, Mathf.Clamp01(power));
        else if (kind == "juggle" || kind == "servejuggle") flight = Mathf.Lerp(.72f, 1.65f, Mathf.Clamp01(power)); // tâng chỉnh lực: giữ lâu cầu cao
        else if (kind == "pass") flight = Mathf.Clamp(dist / 4.4f, .55f, 1.05f);
        else if (kind == "fire") flight = Mathf.Clamp(dist / 7.5f, .55f, 1.0f);
        else if (kind == "slam") flight = Mathf.Clamp(dist / 9f, .42f, .8f); // đạp cắm sàn
        else if (kind == "sweep") flight = Mathf.Clamp(dist / 8.5f, .45f, .85f); // quét ngang nhanh, thấp
        else if (kind == "cup") flight = Mathf.Lerp(1.30f, 1.65f, Mathf.Clamp01(power)); // cúp cong cao, khó đoán
        else if (kind == "counter") flight = Mathf.Clamp(dist / 8f, .50f, .90f); // phản công nhanh sau cứu
        else if (kind == "serve") flight = Mathf.Clamp(dist / 6.2f, .80f, 1.25f); // phát cầu
        else flight = Mathf.Lerp(1.85f, 1.05f, power) * Mathf.Clamp(dist / 6.5f, .62f, 1.25f);
        if (wasPerfect) flight *= .82f; // PERFECT: nhanh, khó đỡ
        // Cong Magnus: Xoáy/Cúp luôn cong; Cúp Gió (hero 0 / Sơn Ca) cong
        // mạnh nhất. curveNextT là buff sau ultimate Sơn Ca cho cú kế tiếp.
        int ht = HeroTypeOf(p.charIdx);
        bool softKind = kind == "juggle" || kind == "servejuggle" || kind == "receive" ||
                        kind == "chest" || kind == "pass";
        bool curved = kind == "spin" || kind == "cup" ||
                      (p == me && curveNextT > 0 && !softKind);
        float curveMag = kind == "cup" ? (ht == 0 ? 3.6f : 3.0f)
                       : kind == "spin" ? (ht == 0 ? 3.2f : 2.6f)
                       : ht == 0 ? 3.4f : 2.6f;
        if (hero == 0) curveMag = Mathf.Max(curveMag, 3.8f); // ultimate Cúp Gió
        Vector3 vel;
        if (kind == "serve" && !p.isAI && power < ServeMinPower)
        {
            // thiếu lực: cầu rơi trước lưới bên mình -> mất điểm
            float side = p.team == 0 ? 1f : -1f;
            var shortT = new Vector3(target.x * .5f, .05f,
                side * Mathf.Lerp(2.2f, .25f, Mathf.Clamp01(power / ServeMinPower)));
            vel = SolveLaunch(from, shortT, .9f, "pass");
            Toast(LS("Giao cầu chưa đủ lực!", "Serve too weak!"));
        }
        else vel = SolveLaunch(from, target, flight, kind, curved ? curveMag : 0f);
        shuttleVel = vel; shuttleLive = kind != "servejuggle";
        phase = kind == "servejuggle" ? "serve" : "rally";
        curveAmt = curved ? (target.x >= from.x ? curveMag : -curveMag) : 0;
        magnusT = curved ? (kind == "cup" ? .85f : .5f) : 0;
        if (curved && kind != "spin" && kind != "cup") curveNextT = 0;
        // Anh Bảy: Đập sàn (passive) và Sao Vàng Cắm Sàn (ultimate) để lại
        // vùng sao tại điểm rơi làm chậm đội đối thủ.
        if (kind == "slam" && (ht == 2 || hero == 2))
        {
            fireZonePos = target; fireZoneTeam = p.team;
            fireZoneT = Mathf.Max(fireZoneT, hero == 2 ? 5f : 3f);
        }
        if (kind != "servejuggle")
        {
            if (lastTouchTeam != p.team) { touches = 0; }
            lastTouchTeam = p.team;
            if (grazeSave && (kind == "receive" || kind == "chest"))
            { grazeSave = false; Toast(LS("Chạm cứu mép — 0 chạm!", "Edge save — 0 touches!")); }
            else touches++;
            rallyHits++;
        }
        if (p.team == 0 && !p.isMate)
        {
            lastMyKind = kind; lastMyPower = power;
            if (target.z < -.3f && kind != "serve")
            {
                for (int zi = 0; zi < 6; zi++) zonePref[zi] *= .86f; // quên dần
                int zx = target.x < -.65f ? 0 : target.x > .65f ? 2 : 1;
                int zz = target.z > -2.3f ? 0 : 1;
                zonePref[zz * 3 + zx] += 1f; myShotsSeen++;
            }
            if (kind == "receive" || kind == "chest" || kind == "juggle")
            { combo++; comboT = 4f; AddHype(kind == "juggle" ? 3 : 7, false); }
            else if (kind != "serve")
            {
                if (combo >= 2) AddHype(6 + combo * 3, combo >= 4);
                combo = 0; comboT = 0;
            }
            if (pendPerfect)
            {
                AddHype(HeroTypeOf(selChar) == 2 ? 22 : HeroTypeOf(selChar) == 0 ? 20 : 16, true); camShake = .22f;
                hitstopT = .06f; Time.timeScale = .05f;
            }
            pendPerfect = false;
        }
        foreach (var q in players) { q.aiDecided = false; q.aiHasPlan = false; q.aiReplanT = 0; }
        StartFlightFx(p, from, power, fxKind != "" ? fxKind : kind, wasPerfect, hero);
        KickSound(kind == "juggle" || kind == "servejuggle" || kind == "pass" ||
            kind == "receive" || kind == "chest", power);
        // squash & stretch lúc chân chạm cầu: kéo dài theo trục cầu, hồi dần
        float sqI = Mathf.Clamp01(.25f + power * .85f);
        shuttleSquash = new Vector3(1f - .24f * sqI, 1f + .34f * sqI, 1f - .24f * sqI);
        if (p.isAI && p.team == 1 && kind != "servejuggle")
            botHype = Mathf.Min(100f, botHype + (kind == "receive" || kind == "chest" ? 7f : 10f));
        if (power > .78f && kind != "juggle") camShake = .14f;
        energy = Mathf.Clamp01(energy + .05f);
    }
    Vector3 PredictLanding() { return PredictLanding(out _); }
    Vector3 PredictLanding(out float tLand)
    {
        // mô phỏng đúng vật lý thật: drag bất đối xứng + gió + xoáy Magnus
        Vector3 p = shuttlePos, v = shuttleVel; float dt = 1f / 60f; tLand = 0;
        float magT = magnusT;
        for (int i = 0; i < 360; i++)
        {
            StepShuttle(ref p, ref v, dt, curveAmt, ref magT); tLand += dt;
            if (p.y <= .12f) break;
        }
        return p;
    }
    // Điểm đón cầu lý tưởng: nơi cầu hạ tới tầm đá (~0.85m) phía sân mình,
    // bot chạy tới đó thay vì chờ cầu chạm đất ở điểm rơi.
    Vector3 PredictIntercept(int team, out float tHit)
    {
        Vector3 p = shuttlePos, v = shuttleVel; float dt = 1f / 60f; tHit = 0;
        float magT = magnusT;
        Vector3 best = PredictLanding(out float tLand); float bestT = tLand;
        for (int i = 0; i < 360; i++)
        {
            StepShuttle(ref p, ref v, dt, curveAmt, ref magT); tHit += dt;
            bool mySide = team == 0 ? p.z > .15f : p.z < -.15f;
            if (mySide && v.y < 0 && p.y <= .95f && p.y >= .35f)
                return new Vector3(p.x, 0, p.z);
            if (p.y <= .12f) break;
        }
        tHit = bestT;
        return new Vector3(best.x, 0, best.z);
    }


	private void Update()
	{
		float num = Mathf.Min(Time.deltaTime, 0.05f);
		time += num;
		if (screen == Scr.Loading)
		{
			loadT += Time.unscaledDeltaTime;
			if (bootWorldDone && loadT > 1.5f && ShotMode == "") screen = Scr.Menu;
		}
		if (highlightT > 0f)
		{
			highlightT -= Time.unscaledDeltaTime;
		}
		if (hitstopT > 0f)
		{
			hitstopT -= Time.unscaledDeltaTime;
			if (hitstopT <= 0f && cutStage < 0)
			{
				Time.timeScale = 1f;
			}
		}
		UpdateCutscene();
		if (toastT > 0f)
		{
			toastT -= num;
		}
		if (bannerT > 0f)
		{
			bannerT -= num;
		}
		if (World.waterMat != null)
		{
			World.waterMat.mainTextureOffset = new Vector2(time * 0.015f, time * 0.008f);
		}
		for (int i = 0; i < World.swayTrees.Count; i++)
		{
			Transform transform = World.swayTrees[i];
			if (!(transform == null))
			{
				transform.localRotation = Quaternion.Euler(Mathf.Sin(time * 0.9f + (float)i * 1.7f) * 1.1f, 0f, Mathf.Cos(time * 0.7f + (float)i * 2.3f) * 1.1f);
			}
		}
		for (int j = 0; j < World.boats.Count; j++)
		{
			Transform transform2 = World.boats[j];
			if (!(transform2 == null))
			{
				transform2.localPosition = new Vector3(transform2.localPosition.x, 0.06f + Mathf.Sin(time * 1.1f + (float)j * 2f) * 0.045f, transform2.localPosition.z);
				transform2.localRotation = Quaternion.Euler(Mathf.Sin(time * 0.9f + (float)j) * 1.6f, transform2.localRotation.eulerAngles.y, Mathf.Cos(time * 0.8f + (float)j * 1.4f) * 1.8f);
			}
		}
		UpdateNet(num);
		UpdateCamera(num);
		UpdateReferee(num);
		if (ShotMode != "" && !shotDone && time > 0.25f)
		{
			shotDone = true;
			CaptureShot();
		}
		if (screen != Scr.Menu && screen != Scr.Select)
		{
			if (showcase != null && showcase.activeSelf)
			{
				showcase.SetActive(value: false);
			}
			if (showcase2 != null && showcase2.activeSelf)
			{
				showcase2.SetActive(value: false);
			}
		}
		if (screen == Scr.Menu || screen == Scr.Select)
		{
			if (showcase != null)
			{
				showcase.SetActive(value: true);
				bool flag = screen == Scr.Menu;
				if (showcase2 != null)
				{
					showcase2.SetActive(flag);
				}
				showcase.transform.position = new Vector3(0f, 0f, 2.7f); // menu/select: 1 nhân vật giữa sân
				DragShowcase();
				showcaseRot += showcaseVel * num;
				showcaseVel *= Mathf.Pow(0.02f, num);
				if (flag)
				{
					float num2 = Mathf.Sin(time * 0.9f) * 16f;
					showcase.transform.rotation = Quaternion.Euler(0f, num2, 0f);
					if (showcase2 != null)
					{
						showcase2.transform.rotation = Quaternion.Euler(0f, 0f - num2, 0f);
					}
				}
				else
				{
					showcase.transform.rotation = Quaternion.Euler(0f, showcaseRot, 0f);
				}
				AnimateShowcase(num);
			}
			ShowcaseJuggle(num);
		}
		if (screen == Scr.VS)
		{
			vsT -= num;
			UpdatePlayers(num);
			if (vsT <= 0f)
			{
				screen = Scr.Match;
			}
		}
		if (screen == Scr.Match && !paused)
		{
			UpdateMatch(num);
		}
		if (screen == Scr.Win)
		{
			UpdatePlayers(num);
		}
		if (shuttleGo != null && (screen == Scr.Match || screen == Scr.VS || screen == Scr.Win))
		{
			shuttleGo.transform.position = shuttlePos +
				(hitstopT > 0f ? UnityEngine.Random.insideUnitSphere * 0.022f : Vector3.zero);
			// Đế cầu luôn dẫn hướng bay, lông xòe phía sau như cầu thật:
			// đá lên đế đi trước, qua đỉnh cầu lật lại, rơi đế chúc xuống
			// lông dựng lên trên. Lật nhanh nhờ mô-men cản gió của lông.
			float spd = shuttleVel.magnitude;
			// Replay quay chậm: cầu cũng xoay chậm theo, không quay tít như realtime.
			float spinScale = cutStage == 2 ? replaySpeed : 1f;
			shuttleSpin += num * spinScale * (shuttleLive ? 120f + spd * 14f + curveAmt * 20f : 30f);
			// shuttleRot chỉ lo việc lật đế theo hướng bay; xoay quanh trục tính riêng,
			// nên lật mượt, không giật khi cầu đổi hướng.
			Vector3 axis = Vector3.up; // đứng yên: đế xuống, lông lên
			if (shuttleLive && spd > 0.35f) axis = -shuttleVel / spd;
			Vector3 curAxis = shuttleRot * Vector3.up;
			float flipRate = shuttleLive ? 7f + spd * .9f : 5f;
			Vector3 nextAxis = Vector3.Slerp(curAxis, axis, 1f - Mathf.Exp(-flipRate * num));
			shuttleRot = Quaternion.Normalize(Quaternion.FromToRotation(curAxis, nextAxis) * shuttleRot);
			// lắc nhẹ khi cầu chậm lại gần đỉnh
			float slowF = shuttleLive ? Mathf.Clamp01(1f - spd / 5f) : 0f;
			Quaternion wobble = Quaternion.Euler(Mathf.Sin(time * 9f) * 7f * slowF, 0f,
				                                 Mathf.Cos(time * 9f) * 7f * slowF);
			shuttleGo.transform.rotation = wobble * shuttleRot * Quaternion.AngleAxis(shuttleSpin, Vector3.up);
			shuttleSquash = Vector3.Lerp(shuttleSquash, Vector3.one,
				1f - Mathf.Exp(-11f * Time.unscaledDeltaTime));
			shuttleGo.transform.localScale = shuttleSquash * ShuttleSize;
			ApplyFlightTrail(spd);
		}
		HandleInput(num);
		UpdateFootRings();
		UpdateGauge();
		UpdateMusicCrowd(num);
		if (dropRing != null)
		{
			bool flag2 = screen == Scr.Match && phase == "rally" && shuttleLive && cutStage < 0;
			dropRing.SetActive(flag2);
			if (flag2)
			{
				Vector3 vector = PredictLanding();
				dropRing.transform.position = new Vector3(vector.x, 0.06f, vector.z);
				float num3 = Mathf.Clamp(0.55f + shuttlePos.y * 0.28f, 0.55f, 1.25f);
				dropRing.transform.localScale = Vector3.one * num3;
				dropRing.transform.rotation = Quaternion.Euler(0f, time * 45f, 0f);
				Color color = ((shuttlePos.y > 1.55f) ? Color.white : ((shuttlePos.y > 0.55f) ? new Color(1f, 0.85f, 0.15f) : new Color(1f, 0.18f, 0.18f)));
				Renderer[] componentsInChildren = Rends(dropRing, ref dropRends);
				foreach (Renderer obj in componentsInChildren)
				{
					obj.material.color = color;
					obj.material.SetColor("_EmissionColor", color * 0.8f);
				}
			}
		}
		if (!(aimRing != null))
		{
			return;
		}
		bool botWarnRing = !aiming && botWarnT > 0f && screen == Scr.Match;
		bool flag3 = (aiming || botWarnRing) && screen == Scr.Match;
		aimRing.SetActive(flag3);
		aimArrow.SetActive(aiming && screen == Scr.Match);
		if (botWarnRing)
		{
			// Vòng đỏ điểm rơi báo trước đập lửa của bot (bước 5).
			float warnPulse = 1.25f + Mathf.Sin(time * 18f) * 0.22f;
			aimRing.transform.position = new Vector3(botWarnTarget.x, 0.075f, botWarnTarget.z);
			aimRing.transform.localScale = Vector3.one * warnPulse;
			aimRing.transform.rotation = Quaternion.Euler(0f, time * 160f, 0f);
			foreach (Renderer obj in Rends(aimRing, ref aimRends))
			{
				obj.material.color = new Color(1f, .12f, .08f, .96f);
				obj.material.SetColor("_EmissionColor", new Color(1f, .16f, .08f) * 1.8f);
			}
		}
		if (flag3 && aiming && me != null)
		{
			float num4 = 1f + Mathf.Sin(time * 9f) * 0.12f;
			aimRing.transform.position = new Vector3(aimTarget.x, 0.07f, aimTarget.z);
			aimRing.transform.localScale = Vector3.one * num4;
			aimRing.transform.rotation = Quaternion.Euler(0f, time * 70f, 0f);
			Vector3 a = shuttlePos;
			Vector3 b = new Vector3(aimTarget.x, 0.12f, aimTarget.z);
			aimArrow.transform.position = Vector3.zero;
			aimArrow.transform.rotation = Quaternion.identity;
			aimArrow.transform.localScale = Vector3.one;
			// chấm ngắm = quỹ đạo vật lý thật (drag + hãm lông), không còn
			// parabol giả: cầu sẽ bay đúng đường chấm tới vòng đỏ
			float aimFlight = Mathf.Lerp(1.85f, 1.05f, aimPower) *
			    Mathf.Clamp(Vector3.Distance(new Vector3(a.x, 0f, a.z), new Vector3(b.x, 0f, b.z)) / 6.5f, .62f, 1.25f);
			Vector3 simP = a, simV = SolveLaunch(a, b, aimFlight, chargeKind == "spin" ? "spin" : "kick");
			float simMagT = chargeKind == "spin" ? .5f : 0f;
			float simCurve = chargeKind == "spin" ? (b.x >= a.x ? 2.6f : -2.6f) : 0f;
			int simSteps = aimDots.Length * 4;
			for (int l = 0; l < aimDots.Length; l++)
			{
				for (int k = 0; k < 4; k++)
					StepShuttle(ref simP, ref simV, aimFlight / simSteps, simCurve, ref simMagT);
				aimDots[l].transform.position = simP;
				float num6 = (float)l / (float)(aimDots.Length - 1);
				float num7 = 0.055f + 0.05f * Mathf.Sin(num6 * MathF.PI);
				aimDots[l].transform.localScale = Vector3.one * num7;
			}
		}
	}

	private static Vector3 Mirror(Vector3 v)
	{
		return new Vector3(0f - v.x, v.y, 0f - v.z);
	}







	// Góc nhìn người chơi chọn trong Cài đặt (áp dụng trận + màn thắng;
	// cutscene/replay/VS giữ góc điện ảnh riêng). Slider cao/xa tinh chỉnh thêm.
	public void CamPreset(int view, out Vector3 pos, out Vector3 look, out float fov)
	{
		switch (view)
		{
			case 1: pos = new Vector3(0f, 4.4f, 8.4f); look = new Vector3(0f, 0.55f, -0.8f); fov = 47f; break;
			case 2: pos = new Vector3(0f, 11.8f, 6.6f); look = new Vector3(0f, 0f, -0.9f); fov = 40f; break;
			case 3: pos = new Vector3(3.1f, 6.2f, 8.8f); look = new Vector3(-0.2f, 0.3f, -0.9f); fov = 44f; break;
			default: pos = new Vector3(0f, 7.6f, 9.6f); look = new Vector3(0f, 0.1f, -1.1f); fov = 42f; break;
		}
		pos.y += (camHeight - .5f) * 3.2f;
		pos.z += (camDist - .5f) * 3.6f;
		pos.x += (camDist - .5f) * pos.x * .35f;
	}
	public void SetCamView(int view)
	{
		camView = Mathf.Clamp(view, 0, 3);
		camHeight = .5f; camDist = .5f; // preset = điểm giữa slider
		SavePrefs();
	}

	private void UpdateCamera(float dt)
	{
		if (cam == null) return;
		float wantFov = screen == Scr.Select ? 38f : 42f;
		if (screen != Scr.Select) selZoom = 1f;
		Vector3 b;
		Vector3 vector;
		if (screen == Scr.Match || screen == Scr.VS || screen == Scr.Win)
		{
			CamPreset(camView, out b, out vector, out wantFov);
			if (screen == Scr.VS)
			{
				b = new Vector3(3.4f, 2.2f, 6.4f);
				vector = new Vector3(0f, 0.8f, 0.6f);
			}
			if (screen == Scr.Match && phase == "point" && cutStage == 0)
			{
				float num = ((cutTeam == 0) ? 1f : (-1f));
				float num2 = Mathf.Clamp01(cutStageT / 1.15f);
				float num3 = 1f - (1f - num2) * (1f - num2);
				b = cutFocus + new Vector3(2.9f - num3 * 1.1f, 1.7f - num3 * 0.45f, num * (3.4f - num3 * 1.25f));
				// kẹp trong vùng sân trống: ngoài x>4.3 / |z|>5.4 là tán cây,
				// camera lọt vào lá thì màn hình xanh lè (ảnh user gửi)
				b.x = Mathf.Clamp(b.x, -4.2f, 4.2f);
				b.z = Mathf.Clamp(b.z, -5.3f, 5.3f);
				b.y = Mathf.Max(b.y, 1.9f);
				vector = cutFocus + new Vector3(0f, 0.8f, 0f);
			}
			else if (screen == Scr.Match && phase == "point" && cutStage == 2)
			{
				float num4 = Mathf.Clamp01(replayT / Mathf.Max(0.1f, replayDur));
				// Góc chéo thấp nhưng Ở TRONG sân (x<=4.2): góc cũ x=6.4,z=4.6,y=2.6
				// nằm ngay trong tán cây ven sân (cây x>=5.6, tán y~2.6) nên
				// replay/highlight bị lá che kín màn hình.
				b = new Vector3(4.2f - num4 * 0.7f, 3.2f - num4 * 0.35f, 5.2f - num4 * 1.6f);
				vector = new Vector3(-0.2f, 0.55f, -0.5f);
			}
		}
		else if (screen == Scr.Select)
		{
			// nhân vật đứng giữa sân cho cân đối, camera thẳng trục giữa sân
			b = new Vector3(0f, 1.28f, 6.65f);
			vector = new Vector3(0f, 0.68f, 2.7f);
			SelectCamera(ref b, ref vector);
		}
		else
		{
			b = new Vector3(0f, 2.5f, 8.6f);
			vector = new Vector3(0f, 0.75f, 1.6f);
		}
		if (camShake > 0f)
		{
			camShake -= dt;
			b += new Vector3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-1f, 1f), 0f) * camShake * 0.22f;
		}
		cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, wantFov,
			Mathf.Min(1f, dt * 5f));
		float num5 = ((phase == "point" && cutStage >= 0) ? 7f : 4.5f);
		if (cutCamSnap && screen == Scr.Match && phase == "point" && cutStage == 2)
		{
			// Khung replay đầu tiên đặt thẳng camera trong sân, không Lerp
			// xuyên qua tán cây ven sân (bước 3 hướng dẫn sửa game).
			cam.transform.position = b;
			cam.transform.rotation = Quaternion.LookRotation(vector - b);
			cutCamSnap = false;
		}
		else
		{
			cam.transform.position = Vector3.Lerp(cam.transform.position, b, Mathf.Min(1f, Time.unscaledDeltaTime * num5));
			Quaternion b2 = Quaternion.LookRotation(vector - cam.transform.position);
			cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, b2, Mathf.Min(1f, dt * 4.5f));
		}
	}


    // Vòng lực dưới chân: người chơi hiện lực nạp (đầy = vàng nhấp nháy),
    // không nạp hiện thể lực; nhân vật khác vòng màu đội mờ.
    void BuildFootRings()
    {
        footRings = new GameObject[4];
        footRingMats = new Material[4][];
        for (int i = 0; i < 4; i++)
        {
            var ring = new GameObject("FootRing" + i);
            footRingMats[i] = new Material[28];
            for (int k = 0; k < 28; k++)
            {
                float a = k / 28f * Mathf.PI * 2;
                var mat = World.Mat(Color.white, .4f);
                mat.SetFloat("_Mode", 3);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0); mat.EnableKeyword("_ALPHABLEND_ON");
                mat.renderQueue = 3150; mat.EnableKeyword("_EMISSION");
                footRingMats[i][k] = mat;
                var seg = World.Box(ring.transform,
                    new Vector3(Mathf.Cos(a) * .52f, 0, Mathf.Sin(a) * .52f),
                    new Vector3(.135f, .038f, .082f), mat);
                seg.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
                seg.GetComponent<Renderer>().shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                seg.GetComponent<Renderer>().receiveShadows = false;
            }
            ring.SetActive(false);
            footRings[i] = ring;
        }
    }
    void UpdateFootRings()
    {
        // Vòng lực đã chuyển sang vòng cung (Game.Gauge.cs).
        // Tắt hẳn vòng tròn đứt đoạn cũ dưới chân.
        if (footRings == null) return;
        for (int i = 0; i < footRings.Length; i++)
            if (footRings[i] != null) footRings[i].SetActive(false);
    }
	private void UpdateReferee(float dt)
	{
		// Tín hiệu ăn điểm chạy theo giờ thật để slow-mo highlight/cutscene
		// không kéo dài động tác giơ tay; tay nâng/hạ mượt theo blend.
		if (refSignalT > 0f) refSignalT -= Time.unscaledDeltaTime;
		float target = refSignalT > 0f ? 1f : 0f;
		refSignalBlend = Mathf.MoveTowards(refSignalBlend, target,
			Time.unscaledDeltaTime * 4.5f);
		if (refSignalBlend <= 0f) refSignalTeam = -1;
		if (refBones != null)
		{
			SetBone(refBones, "thL", -82f, 0f, 4f);
			SetBone(refBones, "thR", -82f, 0f, -4f);
			SetBone(refBones, "knL", 84f, 0f, 0f);
			SetBone(refBones, "knR", 84f, 0f, 0f);
			// Giơ tay ngang chỉ về bên thắng: đội 0 (+z) tay phải, đội 1
			// (-z) tay trái; tay còn lại giữ nguyên tư thế nghỉ.
			float b = refSignalBlend * refSignalBlend * (3f - 2f * refSignalBlend);
			float raiseL = refSignalTeam == 1 ? b : 0f;
			float raiseR = refSignalTeam == 0 ? b : 0f;
			SetBone(refBones, "shL", -38f - 14f * raiseL, 0f, 10f + 76f * raiseL);
			SetBone(refBones, "elL", -34f + 28f * raiseL, 0f, 0f);
			SetBone(refBones, "shR", -38f - 14f * raiseR, 0f, -10f - 76f * raiseR);
			SetBone(refBones, "elR", -34f + 28f * raiseR, 0f, 0f);
			float num2 = Mathf.Clamp(shuttlePos.z * 7f, -34f, 34f);
			if (refSignalTeam >= 0)
				num2 = Mathf.Lerp(num2, refSignalTeam == 0 ? 30f : -30f, b);
			SetBone(refBones, "head", 4f, num2, 0f);
			SetBone(refBones, "chest", 3f, num2 * 0.4f, 0f);
		}
	}

	private void SetBone(Transform[] bones, string name, float x, float y, float z)
	{
		int i = Glb.BI(name);
		if (bones == null || i < 0 || i >= bones.Length || bones[i] == null) return;
		bones[i].localRotation = Quaternion.Euler(x, y, z);
	}

	private void UpdateMatch(float dt)
	{
		UpdateJuggleBuffer(dt);
		for (int i = 0; i < 4; i++)
		{
			if (skillCd[i] > 0f)
			{
				skillCd[i] -= dt;
			}
		}
		if (heroCd > 0f)
		{
			heroCd -= dt;
		}
		if (heroBuffT > 0f)
		{
			heroBuffT -= dt;
		}
		if (comboWindow > 0f) comboWindow -= dt;
		if (spinPrimeT > 0f) spinPrimeT -= dt;
		if (rescuePrimeT > 0f) rescuePrimeT -= dt;
		if (curveNextT > 0f) curveNextT -= dt;
		if (fireZoneT > 0f) fireZoneT -= dt;
		if (rescueRingT > 0f)
		{
			rescueRingT -= dt;
			// vòng cứu (heroType 3): cầu rơi gần người tự hút về chân
			if (me != null && phase == "rally" && shuttleLive && shuttlePos.z > -.4f && shuttleVel.y < 1f && TouchDistance(me) < 1.55f && shuttlePos.y < 1.7f)
			{
				var foot = FootPoint(me);
				shuttleVel = Vector3.Lerp(shuttleVel, new Vector3((foot.x - shuttlePos.x) * 3f, 2.2f, (foot.z - shuttlePos.z) * 3f), dt * 5f);
			}
		}
		if (comboT > 0f)
		{
			comboT -= dt;
			if (comboT <= 0f)
			{
				combo = 0;
			}
		}
		hype = Mathf.Max(0f, hype - dt * ((phase == "rally") ? 0.55f : 1.4f));
		bool flag = me != null && me.moveAmt > 0.25f;
		stamina = Mathf.Clamp01(stamina + dt * (flag ? 0.045f : 0.11f) * ((HeroTypeOf(selChar) == 0) ? 1.25f : 1f));
		windT -= dt;
		if (windT <= 0f)
		{
			windT = UnityEngine.Random.Range(5f, 8f);
			float num = HotStore.WindBase[selMap] * hotWindScale * UnityEngine.Random.Range(0.35f, 1.25f);
			float f = UnityEngine.Random.Range(0f, MathF.PI * 2f);
			windTargetX = Mathf.Cos(f) * num;
			windTargetZ = Mathf.Sin(f) * num * 0.55f;
			if (num > 0.55f)
			{
				string windDir = windTargetX > 0.15f ? "→" : windTargetX < -0.15f ? "←" : "•"; Toast(LS1("Gió {0} mạnh!", "Strong wind {0}!", windDir));
			}
		}
		wind.x = Mathf.Lerp(wind.x, windTargetX, dt * 0.5f);
		wind.y = Mathf.Lerp(wind.y, windTargetZ, dt * 0.5f);
		if (dashT > 0f && me != null && !PointLocked)
		{
			dashT -= dt;
			Vector3 vector = dashDest - me.pos;
			vector.y = 0f;
			float a = 9.5f * dt;
			if (vector.magnitude > 0.03f)
			{
				me.pos += vector.normalized * Mathf.Min(a, vector.magnitude);
				me.faceTarget = Mathf.Atan2(vector.x, vector.z) * 57.29578f;
				me.moveAmt = 1f;
			}
			if (dashT <= 0f && dashRescue)
			{
				dashRescue = false;
				if (IncomingToMe() && CanTouch())
				{
					PlayerReceive();
				}
				else
				{
					juggleBufferT = 0.30f;
				}
			}
		}
		if (phase == "point" || phase == "over")
		{
			pendPlayer = null; juggleBufferT = 0f; dashT = 0f; ClearBotWarn();
			if (cutStage == 2)
			{
				ApplyReplayFrame();
			}
			else if (shuttlePos.y > 0.12f)
			{
				// cầu rơi xuống đất rồi dừng hẳn, không nảy/đá tiếp sau điểm
				shuttleVel.y += Grav * dt;
				if (shuttleVel.y < -hotTerminal) shuttleVel.y += (-hotTerminal - shuttleVel.y) * Mathf.Min(1f, hotDragDown * dt);
				shuttleVel.x *= 0.92f; shuttleVel.z *= 0.92f;
				shuttlePos += shuttleVel * dt;
				if (shuttlePos.y <= 0.12f) { shuttlePos.y = 0.12f; shuttleVel = Vector3.zero; }
			}
			else shuttleVel = Vector3.zero;
		}
		else if (phase == "serve")
		{
			// người giao không được bước vào trong sân trước khi đá
			var server = Server(serveTeam);
			if (server != null)
				server.pos.z = serveTeam == 0 ? Mathf.Max(server.pos.z, ServeLineZ)
				                              : Mathf.Min(server.pos.z, -ServeLineZ);
			phaseT += dt;
			if (!serveWhistled && phaseT > 0.6f) { serveWhistled = true; Whistle(1, false, true); } // phát cầu: file2
			Player player = Server(serveTeam);
			if (player != null && pendPlayer == null && !shuttleLive && shuttleVel.sqrMagnitude < 0.01f)
			{
				shuttlePos = FootPoint(player) + new Vector3(0f, 0.22f + Mathf.Abs(Mathf.Sin(time * 3f)) * 0.06f, 0f);
			}
			if (shuttleVel.sqrMagnitude > 0.01f && pendPlayer == null)
			{
				UpdateShuttle(dt, scoring: false);
			}
			float serveWait = 0.85f + ((scoreMe * 7 + scoreAi * 13) % 5) * 0.13f;
			if (serveTeam == 1 && (selMode != 2 || netHost && Server(1).isAI) && serveWhistled && phaseT > serveWait + 0.3f && pendPlayer == null)
			{
				Player p2 = Server(1);
				// giao cầu đa dạng: ngắn/dâu/xoáy theo vị trí người chơi
				bool shortServe = me != null && Mathf.Abs(me.pos.z) > 3.3f && selDiff > 0;
				float sp = shortServe ? 0.42f : 0.58f + ((scoreAi + scoreMe) % 3) * 0.07f;
				var st = OpenTarget(p2, sp);
				if (shortServe) st.z = Mathf.Clamp(st.z, 0.85f, 1.7f);
				DoKick(p2, st, sp, "serve");
			}
		}
		else if (phase == "rally")
		{
			if (pendPlayer == null) UpdateShuttle(dt, selMode != 2 || netHost);
		}
		if (PointLocked) pendPlayer = null;
		if (pendPlayer != null)
		{
			pendT += dt;
			Vector3 b = ContactPoint(pendPlayer);
			if (pendKind == "jump" || pendKind == "fire" || pendKind == "slam" ||
			    pendKind == "sweep" || pendKind == "cup" || pendKind == "counter")
			{
				b.y = Mathf.Clamp(b.y, .9f, 1.3f);
			}
			if (pendKind == "chest")
			{
				b = pendPlayer.pos + new Vector3(0f, 1.02f, (float)((pendPlayer.team != 0) ? 1 : (-1)) * 0.3f);
			}
			// rơi vừa kịp tới điểm chạm đúng lúc chân đá
			float contactT = (pendKind == "juggle" || pendKind == "servejuggle" || pendKind == "receive" || pendKind == "chest") ? 0.24f : 0.2f;
			shuttlePos = Vector3.Lerp(shuttlePos, b, Mathf.Clamp01(dt / Mathf.Max(.001f, contactT - pendT + dt)));
			if (pendT > ((pendKind == "juggle" || pendKind == "servejuggle" || pendKind == "receive" || pendKind == "chest") ? 0.24f : 0.2f))
			{
				FireKick();
			}
		}
		if (cutStage != 2)
		{
			if ((selMode != 2 || netHost) && !PointLocked)
			{
				if (TutActive) TutTick(dt); else UpdateAI(dt);
			}
			UpdatePlayers(dt);
		}
		RecordFrame(dt);
	}

	private void RecordFrame(float dt)
	{
		if (phase != "serve" && phase != "rally")
		{
			return;
		}
		recClock += dt;
		recTimer += dt;
		if (!(recTimer < 1f / 30f))
		{
			recTimer = 0f;
			int count = players.Count;
			RecFrame recFrame = new RecFrame
			{
				t = recClock,
				shuttle = shuttlePos,
				shuttleVel = shuttleVel,
				pos = new Vector3[count],
				face = new float[count],
				jumpY = new float[count],
				moveAmt = new float[count],
				runPhase = new float[count],
				clip = new string[count],
				clipT = new float[count],
				clipDur = new float[count],
				footKind = new string[count],
				heroState = new string[count],
				heroNorm = new float[count],
				fxKind = flightFxKind,
				fxHero = flightFxHero,
				fxPower = flightFxPower,
				fxPerfect = flightFxPerfect,
				fxSerial = flightFxSerial
			};
			for (int i = 0; i < count; i++)
			{
				Player player = players[i];
				recFrame.pos[i] = player.pos;
				recFrame.face[i] = player.face;
				recFrame.jumpY[i] = player.jumpY;
				recFrame.moveAmt[i] = player.moveAmt;
				recFrame.runPhase[i] = player.runPhase;
				recFrame.clip[i] = player.clip;
				recFrame.clipT[i] = player.clipT;
				recFrame.clipDur[i] = player.clipDur;
				recFrame.heroState[i] = player.heroState;
				recFrame.heroNorm[i] = player.heroNorm;
				footKind.TryGetValue(player, out string fk);
				recFrame.footKind[i] = fk ?? "";
			}
			rec.Add(recFrame);
			while (rec.Count > 0 && rec[0].t < recClock - 4f)
			{
				rec.RemoveAt(0);
			}
		}
	}

	private void UpdateCutscene()
	{
		if (cutStage < 0)
		{
			if (Time.timeScale != 1f && !paused && hitstopT <= 0f)
			{
				Time.timeScale = 1f;
			}
		}
		else
		{
			if (paused || screen != Scr.Match || ShotMode.StartsWith("cut"))
			{
				return;
			}
			cutElapsed += Time.unscaledDeltaTime;
			if (!cutSkipArmed && cutElapsed > 0.55f && Input.touchCount == 0 && !Input.GetMouseButton(0))
			{
				cutSkipArmed = true;
			}
			cutStageT += Time.unscaledDeltaTime;
			float num = ((cutStage == 0) ? 1.15f : ((cutStage == 1) ? 1.05f : Mathf.Max(0.1f, replayDur)));
			if (!(cutStageT < num))
			{
				cutStageT = 0f;
				if (cutStage == 0)
				{
					cutStage = 1;
					Time.timeScale = 1f;
				}
				else if (cutStage == 1 && replayFrames != null)
				{
					cutStage = 2;
					replayT = 0f;
					cutCamSnap = true;
					replayFxSerial = int.MinValue;
					replayCastDone = false;
					ClearFlightFx();
					if (shuttleTrail != null) shuttleTrail.Clear();
					if (auraPs != null) auraPs.Clear();
				}
				else
				{
					FinishPoint();
				}
			}
		}
	}

	public void SkipCutscene()
	{
		if (cutStage >= 0 && cutSkipArmed)
		{
			FinishPoint();
		}
	}

	private void FinishPoint()
	{
		cutStage = -1;
		cutSkipArmed = false;
		replayFxSerial = int.MinValue;
		replayCastDone = false;
		foreach (var q in players) { q.clip = ""; q.heroState = ""; } // không dính động tác replay sang pha sau
		shuttleLive = false;
		ClearFlightFx();
		if (shuttleTrail != null) shuttleTrail.Clear();
		Time.timeScale = 1f;
		bannerT = 0f;
		highlightT = 0f;
		int top = Mathf.Max(scoreMe, scoreAi);
		if (top >= 15 || (top >= 11 && Mathf.Abs(scoreMe - scoreAi) >= 2))
		{
			FinishSet(scoreMe > scoreAi);
		}
		else
		{
			SetupServe();
		}
	}

	private void ApplyReplayFrame()
	{
		if (replayFrames == null || replayFrames.Count == 0)
		{
			return;
		}
		replayT += Time.unscaledDeltaTime;
		float num = replayFrames[0].t + replayT * replaySpeed;
		int i;
		for (i = 0; i < replayFrames.Count - 2 && replayFrames[i + 1].t < num; i++)
		{
		}
		RecFrame recFrame = replayFrames[i];
		RecFrame recFrame2 = replayFrames[Mathf.Min(i + 1, replayFrames.Count - 1)];
		float num2 = Mathf.Clamp01((num - recFrame.t) / Mathf.Max(0.001f, recFrame2.t - recFrame.t));
		shuttlePos = Vector3.Lerp(recFrame.shuttle, recFrame2.shuttle, num2);
		// Vận tốc gốc của pha bóng: hướng đế cầu + độ dài vệt sáng đúng như
		// lúc đánh thật, dù hình đang quay chậm.
		shuttleVel = Vector3.Lerp(recFrame.shuttleVel, recFrame2.shuttleVel, num2);
		shuttleLive = true; // cho vệt sáng texture + hướng cầu hoạt động trong replay
		// Đúng chiêu vừa đánh: serial đổi = chân vừa chạm cầu trong replay,
		// phát lại impact texture + hạt của chiêu/ultimate đó. Khung đầu chỉ
		// đặt trạng thái (đang bay dở) không nổ impact giữa không trung.
		if (replayFxSerial == int.MinValue)
		{
			replayFxSerial = recFrame.fxSerial;
			SetReplayFlightFx(recFrame.fxKind, recFrame.fxHero, recFrame.fxPower, recFrame.fxPerfect);
		}
		else if (recFrame.fxSerial != replayFxSerial)
		{
			replayFxSerial = recFrame.fxSerial;
			ReplayFlightFx(recFrame.fxKind, recFrame.fxHero, recFrame.fxPower, recFrame.fxPerfect, shuttlePos);
		}
		for (int j = 0; j < players.Count && j < recFrame.pos.Length; j++)
		{
			Player player = players[j];
			player.pos = Vector3.Lerp(recFrame.pos[j], recFrame2.pos[j], num2);
			player.face = Mathf.LerpAngle(recFrame.face[j], recFrame2.face[j], num2);
			player.jumpY = Mathf.Lerp(recFrame.jumpY[j], recFrame2.jumpY[j], num2);
			player.moveAmt = Mathf.Lerp(recFrame.moveAmt[j], recFrame2.moveAmt[j], num2);
			player.runPhase = Mathf.Lerp(recFrame.runPhase[j], recFrame2.runPhase[j], num2);
			Pose pose = BasePose(player, 0f);
			string text = ((num2 < 0.5f) ? recFrame.clip[j] : recFrame2.clip[j]);
			if (!string.IsNullOrEmpty(text) && Clips.ContainsKey(text))
			{
				pose = Pose.Lerp(pose, SampleClip(text, Mathf.Lerp(recFrame.clipT[j], recFrame2.clipT[j], num2)), 1f);
			}
			player.pose = pose;
			if (player.animator != null)
			{
				string hs = recFrame.heroState != null && j < recFrame.heroState.Length &&
				            !string.IsNullOrEmpty(recFrame.heroState[j]) ? recFrame.heroState[j]
				          : HeroClipInfo(text ?? "", out string mapped, out _, out _, out _) ? mapped : "Idle";
				float hn = recFrame.heroNorm != null && j < recFrame.heroNorm.Length
				    ? Mathf.Lerp(recFrame.heroNorm[j],
				        recFrame2.heroNorm != null && j < recFrame2.heroNorm.Length ? recFrame2.heroNorm[j] : recFrame.heroNorm[j], num2)
				    : 0f;
				player.heroState = hs; player.heroNorm = hn;
				PlayHeroClip(player.animator, hs, Mathf.Clamp01(hn), 0f);
			}
			// Clip + chiêu của chân tại khung replay: lộn người (Flip) và vệt
			// chân texture đúng chiêu (móc/đập/xoáy/cứu/chắn) như lúc đánh.
			player.clip = text ?? "";
			player.clipT = Mathf.Lerp(recFrame.clipT[j], recFrame2.clipT[j], num2);
			if (recFrame.clipDur != null && j < recFrame.clipDur.Length)
				player.clipDur = recFrame.clipDur[j];
			if (recFrame.footKind != null && j < recFrame.footKind.Length &&
			    !string.IsNullOrEmpty(recFrame.footKind[j]))
				footKind[player] = recFrame.footKind[j];
			if (player.animator == null) ApplyPose(player, Time.unscaledDeltaTime);
			player.root.transform.position = player.pos + Vector3.up * player.jumpY;
			player.root.transform.rotation = Quaternion.Euler(0f, player.face, 0f);
			SkillMotion(player); // lộn + vệt chân texture trong replay
		}
	}
    void UpdateShuttle(float dt, bool scoring)
    {
        if (!shuttleLive) return;
        Vector3 prev = shuttlePos;
        // chia bước nhỏ 120Hz: drag bậc hai ổn định cả khi fps tụt
        int sub = Mathf.Clamp(Mathf.CeilToInt(dt * 120f), 1, 8);
        float sdt = dt / sub;
        for (int i = 0; i < sub; i++)
            StepShuttle(ref shuttlePos, ref shuttleVel, sdt, curveAmt, ref magnusT);
        // net collision
        if (scoring && prev.z * shuttlePos.z < 0 && shuttlePos.y < 1.52f && Mathf.Abs(shuttlePos.x) < 2.45f)
        {
            banner = LS("CHẠM LƯỚI!", "NET TOUCH!"); bannerT = 1.2f; bannerCol = Color.white;
            // Net-let: cầu bật lại sân đội vừa đá vẫn cứu được, tính 1 chạm
            shuttleVel = new Vector3(shuttleVel.x * .2f, 1.1f, -shuttleVel.z * .18f);
            shuttlePos.z = prev.z; curveAmt = 0;
            shuttleSquash = new Vector3(1.22f, .72f, 1.22f); // bẹp khi chạm lưới
            Toast(LS("Chạm lưới bật lại — cứu tiếp!", "Off the net — save it!"));
            return;
        }
        if (shuttlePos.y <= .12f) // chạm đất: dừng pha + tính điểm ngay
        {
            shuttlePos.y = .12f;
            shuttleVel = Vector3.zero;
            // Bot cứu sát đất (coyote như người chơi): cầu trong sân, bot đã
            // chạy tới sát thì với chân đỡ thay vì để rơi ngay trước mặt.
            if (scoring && !TutActive && phase == "rally" && pendPlayer == null && botCoyoteT < .10f &&
                Mathf.Abs(shuttlePos.x) <= 2.08f && Mathf.Abs(shuttlePos.z) <= 4.28f)
            {
                Player saver = null; float saverD = 999f;
                foreach (var q in players)
                {
                    if (!q.isAI || q.team == lastTouchTeam) continue;
                    if (q.team == 0 && shuttlePos.z < 0) continue;
                    if (q.team == 1 && shuttlePos.z > 0) continue;
                    float qd = TouchDistance(q);
                    if (qd < saverD) { saverD = qd; saver = q; }
                }
                if (saver != null && saverD <= (HeroTypeOf(saver.charIdx) == 3 ? 1.08f : .96f) &&
                    (!saver.aiWillMiss || (saverD <= .62f && (selDiff == 2 || saver.isMate))))
                {
                    botCoyoteT += dt; shuttlePos.y = .17f; shuttleLive = true;
                    saver.faceTarget = Mathf.Atan2(shuttlePos.x - saver.pos.x,
                                                   shuttlePos.z - saver.pos.z) * Mathf.Rad2Deg;
                    saver.moveAmt = 1f;
                    AIStrike(saver);
                    return;
                }
            }
            if (scoring && phase != "point" && phase != "over" && shuttlePos.z > 0 &&
                me != null && TouchDistance(me) <= TouchRadius(me, "receive") && coyoteT < .10f)
            {
                coyoteT += dt; shuttlePos.y = .16f; shuttleLive = true; // Coyote Time cứu sát đất
                if (dashT > 0) PlayerReceive();
                return;
            }
            coyoteT = 0;
            if (scoring && phase != "point" && phase != "over")
            {
                bool inCourt = Mathf.Abs(shuttlePos.x) <= 2.05f && Mathf.Abs(shuttlePos.z) <= 4.25f;
                int sideTeam = shuttlePos.z > 0 ? 0 : 1;
                if (!inCourt)
                    AwardPoint(lastTouchTeam == 0 ? 1 : 0, LS("RA NGOÀI!", "OUT!"));
                else
                    AwardPoint(sideTeam == 0 ? 1 : 0, sideTeam == 0 ? LS("MÁY ĂN ĐIỂM", "BOT SCORES") : LS("ĂN ĐIỂM!", "POINT!"));
            }
            shuttleVel = Vector3.zero; shuttleLive = false;
            shuttleSquash = new Vector3(1.18f, .78f, 1.18f); // bẹp khi chạm đất
        }
    }



    // player actions
    public void PlayerJuggle(float power = .35f)
    {
        power = Mathf.Clamp(power, .18f, 1f);
        if (screen != Scr.Match || paused || pendPlayer != null || cutStage >= 0) return;
        if (IncomingToMe()) { PlayerReceive(power); return; }
        if (phase == "serve" && serveTeam == 0 && Server(0) == me)
        { comboKind = power > .55f ? "high" : "low"; comboWindow = 2.4f; DoKick(me, FootPoint(me), power, "servejuggle"); return; }
        if (phase != "rally") return;
        int maxT = maxTouches == 0 ? 99 : maxTouches;
        if (lastTouchTeam == 0 && touches >= maxT) { Toast(LS("Hết lượt chạm — đá qua!", "No touches left — kick it over!")); return; }
        if (CanTouch("juggle"))
        {
            juggleBufferT = 0;
            if (selMode == 2 && !netHost)
            { comboKind = power > .55f ? "high" : "low"; comboWindow = 2.4f; GuestTouch("juggle"); GuestSendAction("A|" + netId + "|juggle|0|0|" + power.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "|0|" + ((rescuePrimeT > 0f || rescueRingT > 0f) ? "rescue" : "juggle") + "|" + (heroBuffT > 0f ? selChar : -1)); PlayClip(me, power > .55f ? "juggleHigh" : "juggleLow"); return; }
            comboKind = power > .55f ? "high" : "low"; comboWindow = 2.4f;
            Toast(power > .55f ? LS("Tâng cao — ĐÁ Móc · giữ ĐÁ Đập · XOÁY Quét · CỨU Cúp", "High toss — KICK Hook · hold KICK Slam · SPIN Sweep · RESCUE Cup")
                                : LS("Tâng thấp — XOÁY sát lưới", "Low toss — SPIN near net"));
            DoKick(me, FootPoint(me), power, "juggle");
        }
        else if (TouchDistance(me) <= 1.18f) juggleBufferT = .18f;
        else { juggleBufferT = 0; Toast(LS("Chưa tới cầu — chạy lại gần!", "Not at the shuttle — move closer!")); }
    }
    public void PlayerReceive(float power = .38f)
    {
        power = Mathf.Clamp(power, .18f, 1f);
        if (screen != Scr.Match || paused || pendPlayer != null || cutStage >= 0 || phase != "rally") return;
        if (!IncomingToMe()) { PlayerJuggle(power); return; }
        if (maxTouches > 0 && lastTouchTeam == 0 && touches >= maxTouches) { Toast(LS("Hết lượt chạm — đá qua!", "No touches left — kick it over!")); return; }
        if (CanTouch(shuttlePos.y > 1.02f ? "chest" : "receive"))
        {
            juggleBufferT = 0;
            string kind = shuttlePos.y > 1.02f ? "chest" : "receive";
            lastReceiveKind = kind;
            if (selMode == 2 && !netHost)
            { GuestTouch(kind); GuestSendAction("A|" + netId + "|" + kind + "|0|0|.35|0|" + ((rescuePrimeT > 0f || rescueRingT > 0f) ? "rescue" : kind) + "|" + (heroBuffT > 0f ? selChar : -1)); PlayClip(me, kind); return; }
            comboKind = power > .55f ? "high" : "low"; comboWindow = 2.4f;
            DoKick(me, FootPoint(me), power, kind);
            Toast(kind == "chest" ? LS("Đỡ ngực!", "Chest receive!") : LS("Đỡ chân!", "Foot receive!"));
        }
        else if (TouchDistance(me) <= 1.18f) juggleBufferT = .18f; // chỉ đệm khi đã chạy gần cầu
        else { juggleBufferT = 0; Toast(LS("Chưa tới cầu — chạy lại gần!", "Not at the shuttle — move closer!")); }
    }
    public void PlayerDashRescue(float screenDirX = 0f)
    {
        if (screen != Scr.Match || paused || dashT > 0 || PointLocked) return;
        float cost = HeroTypeOf(selChar) == 0 ? .10f : .17f;
        if (stamina < cost) { Toast(LS("Hết thể lực — chờ hồi!", "Out of stamina — wait!")); return; }
        stamina -= cost;
        var landing = PredictLanding();
        dashDest = new Vector3(Mathf.Clamp(landing.x, -2.35f, 2.35f), 0,
            Mathf.Clamp(landing.z + .34f, .28f, 4.65f));
        if (Mathf.Abs(screenDirX) > .1f) // vuốt ngang: lướt đúng hướng trên màn hình (camera nhìn -Z nên X thế giới đảo)
            dashDest = new Vector3(Mathf.Clamp(me.pos.x - Mathf.Sign(screenDirX) * 1.45f, -2.45f, 2.45f), 0,
                Mathf.Clamp(Mathf.Lerp(me.pos.z, dashDest.z, .45f), .28f, 4.65f));
        dashT = .42f; dashRescue = true; rescueFlag = true; grazeSave = true; rescuePrimeT = 2.6f;
        PlayClip(me, "rescue");
        Burst(me.pos + Vector3.up * .45f, new Color(.08f, .92f, .70f), 26, 2.6f);
        Shockwave(new Vector3(me.pos.x, .08f, me.pos.z), new Color(.08f, .92f, .70f), 1.1f);
        AddHype(5, false);
        Toast(LS("CỨU THUA!", "RESCUE LOST!"));
    }
    public void PlayerHero()
    {
        if (screen != Scr.Match || paused || heroCd > 0 || PointLocked) return;
        if (energy < .45f && hype < 50) { Toast(LS("Hero cần năng lượng/HYPE 50%", "Hero needs energy/HYPE 50%")); return; }
        energy = Mathf.Max(0, energy - .45f); hype = Mathf.Max(0, hype - 35);
        heroCd = 14f; heroBuffT = 4f;
        // Ultimate không hiện chữ: hạt + sóng màu hero, cầu mang hiệu ứng riêng.
        Burst(me.pos + Vector3.up * .8f, Chars[selChar].col, 42, 3.4f);
        Shockwave(new Vector3(me.pos.x, .08f, me.pos.z), Chars[selChar].col, 1.7f);
        int ht = HeroTypeOf(selChar);
        SpawnFx(ht == 0 ? "cast_ulti_tia_chop" : ht == 1 ? "cast_ulti_be_mit" : ht == 2 ? "cast_ulti_cau_ut" : "cast_ulti_chi_dai",
            new Vector3(me.pos.x, .09f, me.pos.z), 3.2f, .9f, true);
        float openX = me.pos.x >= 0 ? -1.7f : 1.7f;
        if (selChar == 4 || selChar == 5) // Xích Dương Lôi Quang / Mộc Miên Tinh Linh: tăng tốc + thể lực
        {
            stamina = 1; curveNextT = 5f; PlayClip(me, "ultimate");
            Toast(selChar == 4 ? LS("Lôi Quang Bứt Phá: tăng tốc, thể lực đầy", "Thunder Break: speed up, stamina full") : LS("Tinh Linh Vũ Khúc: tăng nhịp, căn Perfect dễ hơn", "Spirit Dance: faster steps, easier Perfect"));
        }
        else if (selChar == 3) // Nguyệt Mai — Xuân Phong Phi Vũ: dash + vòng hút cầu, trả góc sân
        {
            rescueRingT = 4f; PlayerDashRescue(); PlayClip(me, "ultimate");
            Toast(LS("Xuân Phong Phi Vũ: lao nhanh, hút cầu về chân", "Spring Wind Dance: dash in, shuttle pulled to feet"));
        }
        else if (ht == 0 || selChar == 6 || selChar == 7) // Nhật Minh/Hải Đăng/Tiểu Phượng: đá cong đổi hướng
        {
            stamina = 1; curveNextT = 5f; ghostEmit = 0;
            if (CanTouch("cup"))
                PlayerKickTo(new Vector3(openX, .05f, -2.6f), .62f, "cup", -1f, "ultimate");
            else
            {
                comboKind = "high"; comboWindow = 2.6f; PlayClip(me, "ultimate");
                Toast(LS("Đá cong đổi hướng: tâng cao + CỨU", "Curving kick: high toss + RESCUE"));
            }
        }
        else if (ht == 1) // Kim Hổ — Hổ Khiếu Thiên Không: nhào lộn móc PERFECT
        {
            if (me.animator == null) me.jumpV = 4.8f * me.jumpStat; // clip ultimate tu nhay/lon
            if (CanTouch("fire")) { pendPerfect = true; PlayerKickTo(new Vector3(openX, .05f, -3.3f), 1f, "fire", -1f, "ultimate"); }
            else { comboKind = "high"; comboWindow = 2.6f; PlayClip(me, "ultimate"); Toast(LS("Hổ Khiếu Thiên Không: tâng cao + ĐÁ để móc PERFECT", "Tiger Roar: high toss + KICK for Perfect hook")); }
        }
        else if (ht == 2) // Anh Bảy — Long Trời Lở Đất: đập cắm sàn + vùng chấn động chậm
        {
            if (me.animator == null) me.jumpV = 4.4f * me.jumpStat;
            var zt = new Vector3(openX * .94f, .05f, -3.2f);
            fireZonePos = zt; fireZoneTeam = 0; fireZoneT = 5f;
            if (CanTouch("slam")) { pendPerfect = true; PlayerKickTo(zt, 1f, "slam", -1f, "ultimate"); }
            else { comboKind = "high"; comboWindow = 2.6f; PlayClip(me, "ultimate"); }
            Toast(LS("Long Trời Lở Đất: vùng chấn động làm chậm đối thủ", "Earth Shatter: shock zone slows opponent"));
        }
        else // Tiểu Mai — Mai Rơi Cắm Sàn: đạp cầu cắm sàn như cánh mai rơi
        {
            if (me.animator == null) me.jumpV = 4.4f * me.jumpStat;
            Burst(me.pos + Vector3.up * .9f, new Color(1f, .55f, .65f), 30, 2.8f);
            Burst(me.pos + Vector3.up * .9f, new Color(1f, .80f, .20f), 22, 2.4f);
            if (CanTouch("slam")) { pendPerfect = true; PlayerKickTo(new Vector3(openX, .05f, -3.1f), 1f, "slam", -1f, "ultimate"); }
            else { comboKind = "high"; comboWindow = 2.6f; PlayClip(me, "ultimate"); Toast(LS("Đập cắm sàn: tâng cao + giữ ĐÁ", "Floor slam: high toss + hold KICK")); }
        }
    }
    void UpdateJuggleBuffer(float dt)
    {
        if (juggleBufferT <= 0) return;
        juggleBufferT -= dt;
        string bufferKind = IncomingToMe() ? (shuttlePos.y > 1.02f ? "chest" : "receive") : "juggle";
        if (phase == "rally" && pendPlayer == null && CanTouch(bufferKind))
        {
            juggleBufferT = 0;
            if (IncomingToMe()) PlayerReceive();
            else if (selMode == 2 && !netHost)
            { GuestTouch("juggle"); GuestSendAction("A|" + netId + "|juggle|0|0|.35|0|" + ((rescuePrimeT > 0f || rescueRingT > 0f) ? "rescue" : "juggle") + "|" + (heroBuffT > 0f ? selChar : -1)); PlayClip(me, "juggleLow"); }
            else DoKick(me, FootPoint(me), .35f, "juggle");
        }
        else if (juggleBufferT <= 0 && phase == "rally") Toast(LS("Chưa tới cầu — chạy lại gần!", "Not at the shuttle — move closer!"));
    }
    // holdT = thời gian giữ nút ĐÁ (giây, -1 nếu không rõ): tâng cao +
    // giữ ĐÁ >= 0.38s = ĐẬP SÀN, nhấp ĐÁ = MÓC. Vuốt/không rõ thời gian
    // giữ thì theo lực như cũ (power > .78 = đập).
    public void PlayerKickTo(Vector3 target, float power, string kind = "kick",
                             float holdT = -1f, string clipOverride = "")
    {
        if (screen != Scr.Match || paused || pendPlayer != null || PointLocked) return;
        if (phase == "serve" && serveTeam == 0 && Server(0) == me)
        {
            if (selMode == 2 && !netHost)
            {
                StartFlightFx(me, shuttlePos, power, "serve", pendPerfect);
                GuestSendAction(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "A|{3}|serve|{0:F2}|{1:F2}|{2:F2}", target.x, target.z, power, netId) + (pendPerfect ? "|1" : "|0") +
                    "|serve|" + (heroBuffT > 0f ? selChar : -1));
                PlayClip(me, "serve"); return;
            }
            if (comboWindow > 0 && comboKind == "high") Toast(LS("PHÁT CẦU!", "SERVE!"));
            comboWindow = 0;
            DoKick(me, target, power, "serve");
            if (target.z < -4.25f) Toast(LS("Quá lực! Cầu bay ra ngoài", "Too strong! Shuttle goes out"));
            return;
        }
        string fxKind = "";
        // Combo 12 chiêu (5 nút): trạng thái tâng/cứu/xoáy trước đó quyết
        // định chiêu. Tâng cao+XOÁY=Quét, tâng cao+ĐÁ=Móc, tâng cao+giữ
        // ĐÁ=Đập sàn, XOÁY+ĐÁ=đá cong, CỨU+ĐÁ=Phản công.
        if (kind == "spin" && comboWindow > 0 && comboKind == "high")
        { kind = "sweep"; comboWindow = 0; me.jumpV = Mathf.Max(me.jumpV, 3.4f * me.jumpStat); power = Mathf.Max(power, .80f); Toast(LS("QUÉT CẦU!", "SWEEP!")); }
        else if (kind == "kick" && comboWindow > 0 && comboKind == "high")
        { kind = holdT >= .38f || (holdT < 0f && power > .78f) ? "slam" : "fire"; me.jumpV = Mathf.Max(me.jumpV, (kind == "slam" ? 4.2f : 3.8f) * me.jumpStat); power = Mathf.Max(power, kind == "slam" ? .92f : .82f); comboWindow = 0; Toast(kind == "slam" ? LS("ĐẬP SÀN!", "FLOOR SLAM!") : LS("MÓC TRÊN KHÔNG!", "AIR HOOK!")); }
        else if (kind == "kick" && spinPrimeT > 0) { kind = "spin"; spinPrimeT = 0; Toast(LS("ĐÁ CONG XOÁY!", "CURVED SPIN KICK!")); }
        else if (kind == "kick" && rescuePrimeT > 0) { kind = "counter"; power = Mathf.Min(1f, power * 1.18f + .08f); rescuePrimeT = 0; fxKind = "counter"; Toast(LS("PHẢN CÔNG SAU CỨU!", "COUNTER AFTER RESCUE!")); }
        if (!CanTouch(kind)) return;
        if (selMode == 2 && !netHost)
        {
            if (stamina < .12f) power *= .72f;
            GuestTouch(fxKind != "" ? fxKind : kind);
            string sendFx = (fxKind != "" ? fxKind : kind) + (clipOverride == "ultimate" ? "+ulti" : "");
            GuestSendAction(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "A|{4}|{0}|{1:F2}|{2:F2}|{3:F2}", kind, target.x, target.z, power, netId) + (pendPerfect ? "|1" : "|0") +
                "|" + sendFx + "|" + (heroBuffT > 0f ? selChar : -1));
            pendPerfect = false; PlayClip(me, clipOverride != "" ? clipOverride : kind); return;
        }
        float cost = kind == "fire" || kind == "jump" || kind == "slam" ? .13f
                   : kind == "sweep" ? .10f
                   : kind == "spin" || kind == "cup" || kind == "counter" ? .08f : .04f;
        if (stamina < .12f) power *= .72f; // đuối sức: đá yếu hơn
        stamina = Mathf.Max(0, stamina - cost);
        // PERFECT smash: đúng độ cao + lực nạp đủ (Hổ Vàng/hero cửa sổ rộng hơn)
        float lo = HeroTypeOf(selChar) == 1 || heroBuffT > 0 ? .95f : 1.12f;
        float hi = HeroTypeOf(selChar) == 1 || heroBuffT > 0 ? 1.95f : 1.78f;
        float sweetD = Vector2.Distance(new Vector2(me.pos.x, me.pos.z),
            new Vector2(shuttlePos.x, shuttlePos.z));
        if ((kind == "fire" || kind == "jump" || kind == "slam" || kind == "kick" ||
             kind == "sweep" || kind == "counter") && power > .70f &&
            shuttlePos.y >= lo && shuttlePos.y <= hi && sweetD >= .30f && sweetD <= .92f)
            pendPerfect = true; // GDD Sweet Spot quanh chân
        if (HeroTypeOf(selChar) == 2 && (kind == "fire" || kind == "jump" || kind == "slam"))
            power = Mathf.Min(1f, power * 1.12f); // Anh Bảy: lực đập
        int maxT2 = maxTouches == 0 ? 99 : maxTouches;
        if (lastTouchTeam == 0 && touches >= maxT2 - 1 && kind != "juggle")
        { power = Mathf.Min(1f, power * 1.15f); AddHype(8, false); Toast(LS("Chạm cuối áp lực +15%!", "Final touch pressure +15%!")); }
        DoKick(me, target, power, kind, -1, fxKind, clipOverride);
        if (target.z < -4.25f) Toast(LS("Quá lực! Cầu bay ra ngoài", "Too strong! Shuttle goes out"));
    }
    // Quá lực: càng dư lực càng bay xa khỏi vạch cuối sân (|z| 4.25)
    Vector3 OverHit(Vector3 target, float power)
    {
        if (power <= OverPower) return target;
        float over = Mathf.InverseLerp(OverPower, 1f, power);
        target.z = -Mathf.Lerp(4.7f, 5.4f, over);
        return target;
    }
    float TouchDistance(Player p)
    {
        if (p == null) return 999f;
        return Vector2.Distance(new Vector2(p.pos.x, p.pos.z),
                                new Vector2(shuttlePos.x, shuttlePos.z));
    }
    float TouchRadius(Player p, string kind)
    {
        // Hitbox thật quanh thân/chân: phải chạy tới gần cầu mới chạm được.
        // Bước 2: người chơi tăng tầm chạm đỡ/tâng/đá .85/.88/.92 để
        // không thiệt hơn reach của bot (.98/.88/.76/.64 theo độ cao).
        float radius = kind == "receive" || kind == "chest" ? .85f :
                       kind == "juggle" ? .88f :
                       kind == "jump" || kind == "fire" || kind == "slam" || kind == "sweep" ? .98f :
                       kind == "cup" || kind == "counter" ? .95f : .92f;
        if ((p == me || p.remote) && HeroTypeOf(p.charIdx) == 3) radius *= 1.20f; // Libero +20% đúng mô tả
        if (p == me && HeroTypeOf(selChar) == 3 && heroBuffT > 0) radius += .10f;
        return radius;
    }
    bool CanPlayerTouch(Player p, string kind)
    {
        if (phase != "rally" || !shuttleLive || p == null) return false;
        if (p.team == 0 && shuttlePos.z < -.55f) return false;
        if (p.team == 1 && shuttlePos.z > .55f) return false;
        float maxY = kind == "receive" || kind == "chest" ? 1.58f :
                     kind == "juggle" ? 1.72f :
                     kind == "jump" || kind == "fire" || kind == "slam" ? 2.15f :
                     kind == "sweep" || kind == "cup" ? 2.05f : 1.90f;
        float minY = kind == "jump" || kind == "fire" || kind == "slam" || kind == "sweep" ? .45f :
                     kind == "cup" ? .50f : kind == "counter" ? .15f : .08f;
        return TouchDistance(p) <= TouchRadius(p, kind) &&
               shuttlePos.y >= minY && shuttlePos.y <= maxY;
    }
    bool CanTouch(string kind = "kick") { return CanPlayerTouch(me, kind); }
    public void PlayerSkill(int i)
    {
        if (screen != Scr.Match || paused || skillCd[i] > 0 || PointLocked) return;
        if (i == 0) // XOÁY: tâng cao+XOÁY=Quét, tâng thấp+XOÁY sát lưới, XOÁY+ĐÁ cong
        {
            if (comboWindow > 0 && comboKind == "high" && CanTouch("sweep"))
            { skillCd[i] = 6; comboWindow = 0; me.jumpV = Mathf.Max(me.jumpV, 3.4f * me.jumpStat);
              PlayerKickTo(new Vector3(me.pos.x >= 0 ? -1.8f : 1.8f, .05f, -2.4f), .84f, "sweep"); Toast(LS("QUÉT CẦU!", "SWEEP!")); }
            else if (comboWindow > 0 && comboKind == "low" && CanTouch("spin"))
            { skillCd[i] = 6; comboWindow = 0; PlayerKickTo(new Vector3(me.pos.x >= 0 ? -1.5f : 1.5f, .05f, -1.15f), .58f, "spin"); Toast(LS("XOÁY SÁT LƯỚI!", "NET SPIN!")); }
            else { spinPrimeT = 2.6f; Toast(LS("XOÁY sẵn sàng — ĐÁ để đá cong", "SPIN ready — KICK to curve")); }
        }
        else if (i == 1) // fire smash
        {
            if (!CanTouch("fire")) return;
            skillCd[i] = 9; me.jumpV = 3.8f * me.jumpStat;
            PlayerKickTo(new Vector3(UnityEngine.Random.Range(-1.7f, 1.7f), .05f, -3.2f), 1f, "fire");
        }
        else if (i == 2) // CỨU: tâng cao+CỨU=Cúp; còn lại dash cứu cầu thấp
        {
            if (comboWindow > 0 && comboKind == "high" && CanTouch("cup"))
            { skillCd[i] = 2.5f; comboWindow = 0;
              PlayerKickTo(new Vector3(me.pos.x >= 0 ? -1.6f : 1.6f, .05f, -2.7f), .60f, "cup"); Toast(LS("CÚP CẦU!", "CUP!")); return; }
            skillCd[i] = HeroTypeOf(selChar) == 3 ? 1.4f : 2f; // GDD dash CD 2s, Libero -30%
            PlayerDashRescue();
        }
        else if (i == 3) // jump kick / block
        {
            // block if opponent smash incoming near net
            if (lastTouchTeam == 1 && Mathf.Abs(me.pos.z) < 1.2f && TouchDistance(me) <= .85f &&
                shuttlePos.z > -.55f && shuttlePos.z < .65f && shuttlePos.y > 1.15f && shuttleVel.z > 3f)
            {
                PlayClip(me, "block"); me.jumpV = 3.2f;
                if (selMode == 2 && !netHost)
                {
                    StartFlightFx(me, shuttlePos, .85f, "block", false);
                    GuestSendAction("A|" + netId + "|block|0|0|0|0|block|" + (heroBuffT > 0f ? selChar : -1));
                    return;
                }
                shuttleVel = new Vector3(shuttleVel.x * .25f, 1.5f, -2.8f);
                curveAmt = 0; lastTouchTeam = 0; touches = 1; blockFlag = true;
                StartFlightFx(me, shuttlePos, .85f, "block", false);
                KickSound(false, .85f); energy = Mathf.Clamp01(energy + .12f);
                return;
            }
            if (!CanTouch("jump")) return;
            skillCd[i] = 5; me.jumpV = 3.6f * me.jumpStat;
            PlayerKickTo(new Vector3(UnityEngine.Random.Range(-1.6f, 1.6f), .05f, -2.8f), .88f, "jump");
        }
    }


    // Vuốt chạm một ngón (touchMode 1): hướng vuốt = ý định, độ dài/tốc độ = lực,
    // độ cao cầu + combo quyết định chiêu. HERO giữ nút riêng, không gán cử chỉ.
    void HandleSwipeGesture(Vector2 d, float dur)
    {
        float H = Screen.height;
        float len = d.magnitude;
        float speed = len / Mathf.Max(dur, .05f); // px/giây
        // chạm nhanh tâng thấp/đỡ; giữ yên rồi thả tâng cao theo thời gian giữ
        if (len <= H * .055f)
        {
            float jp = dur < .24f ? .30f : Mathf.Clamp(.38f + (dur - .24f) * .85f, .38f, .95f);
            if (IncomingToMe()) PlayerReceive(jp); else PlayerJuggle(jp);
            return;
        }
        // vuốt cong vòng cung = XOÁY (độ lệch khỏi dây cung + đường đi dài hơn dây)
        float pathLen = 0, maxDev = 0;
        for (int i = 1; i < aimPath.Count; i++) pathLen += Vector2.Distance(aimPath[i - 1], aimPath[i]);
        if (len > 1f)
            foreach (var q in aimPath)
            {
                Vector2 rel = q - aimStart;
                maxDev = Mathf.Max(maxDev, Mathf.Abs(rel.x * d.y - rel.y * d.x) / len);
            }
        bool curved = maxDev > H * .055f && pathLen > len * 1.16f;
        float power = Mathf.Clamp(.34f + len / (H * .62f) + Mathf.Clamp01(speed / (H * 2.6f)) * .22f, .35f, 1f);
        Vector3 shot = OverHit(aimTarget, power);
        bool highBallSwipe = (comboWindow > 0 && comboKind == "high") || shuttlePos.y >= 1.02f;
        if (curved)
        {
            // vuốt vòng qua đầu/curved khi cầu cao = CÚP cong; cầu thấp = XOÁY
            if (highBallSwipe && CanTouch("cup"))
            { comboWindow = 0; Toast(LS("CÚP CẦU!", "CUP!")); PlayerKickTo(shot, Mathf.Max(power, .55f), "cup"); return; }
            if (comboWindow > 0 && comboKind == "low" && CanTouch("spin")) { PlayerSkill(0); return; }
            if (skillCd[0] > 0) { Toast(LS("XOÁY đang hồi!", "SPIN is cooling down!")); return; }
            spinPrimeT = 2.6f;
            if (CanTouch("spin") || phase == "serve") PlayerKickTo(shot, Mathf.Max(power, .58f)); // kick + spinPrime = đá cong
            else Toast(LS("XOÁY sẵn sàng — vuốt lên để đá cong", "SPIN ready — swipe up to curve"));
            return;
        }
        // vuốt ngang: dài + cầu cao = QUÉT ngang; còn lại dash/lướt cứu
        if (Mathf.Abs(d.x) > Mathf.Abs(d.y) * 1.55f && len > H * .10f)
        {
            if (highBallSwipe && len > H * .16f && CanTouch("sweep"))
            { comboWindow = 0; me.jumpV = Mathf.Max(me.jumpV, 3.4f * me.jumpStat);
              Toast(LS("QUÉT CẦU!", "SWEEP!")); PlayerKickTo(shot, Mathf.Max(power, .80f), "sweep"); return; }
            if (skillCd[2] > 0) { Toast(LS("CỨU đang hồi!", "RESCUE is cooling down!")); return; }
            skillCd[2] = HeroTypeOf(selChar) == 3 ? 1.4f : 2f;
            PlayerDashRescue(Mathf.Sign(d.x));
            return;
        }
        if (d.y < -H * .07f) // vuốt xuống
        {
            bool highBall = (comboWindow > 0 && comboKind == "high") || shuttlePos.y >= 1.02f;
            if (highBall && speed > H * .85f && CanTouch("slam"))
            {
                comboWindow = 0; me.jumpV = Mathf.Max(me.jumpV, 4.2f * me.jumpStat);
                Toast(LS("ĐẬP SÀN!", "FLOOR SLAM!"));
                PlayerKickTo(shot, Mathf.Max(power, .92f), "slam");
            }
            else // cầu thấp: cứu; cứu xong vuốt lên ngay là phản công (rescuePrimeT)
            {
                if (skillCd[2] > 0) { Toast(LS("CỨU đang hồi!", "RESCUE is cooling down!")); return; }
                skillCd[2] = HeroTypeOf(selChar) == 3 ? 1.4f : 2f;
                PlayerDashRescue();
            }
            return;
        }
        // vuốt lên (kể cả lệch trái/phải chọn hướng): đá; cầu cao sau tâng cao tự thành MÓC
        // qua combo trong PlayerKickTo, sau cứu tự phản công, sau xoáy tự đá cong.
        PlayerKickTo(shot, power);
    }

    // ---------- input ----------
    void HandleInput(float dt)
    {
        if (screen != Scr.Match || paused || PointLocked) return;
        // gather pointers (touch + mouse)
        var pointers = new List<(int id, Vector2 pos, bool down, bool held, bool up)>();
        foreach (var t in Input.touches)
            pointers.Add((t.fingerId, t.position, t.phase == TouchPhase.Began,
                t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary,
                t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled));
        if (Input.touchCount == 0)
            pointers.Add((-99, Input.mousePosition, Input.GetMouseButtonDown(0),
                Input.GetMouseButton(0), Input.GetMouseButtonUp(0)));
        float W = Screen.width, H = Screen.height;
        foreach (var pt in pointers)
        {
            if (pt.down)
            {
                if (pt.pos.x < W * .44f && joyPointer == -1)
                { joyPointer = pt.id; joyActive = true; joyBase = pt.pos; joyCur = pt.pos; }
                else if (pt.pos.x >= W * .44f && aimPointer == -1)
                {
                    
                    if (touchMode == 1 && OverHeroBtn(pt.pos)) continue; // nút HERO riêng, GUI bấm khi thả
                    if (ButtonsOn && OverHeroBtn(pt.pos)) { PlayerHero(); continue; }
                    if (ButtonsOn && OverRescueBtn(pt.pos)) { PlayerSkill(2); continue; }
                    if (ButtonsOn && !OverButton(pt.pos)) continue; // bật nút: vuốt/tap ngoài nút không điều khiển
                    aimPointer = pt.id; aimStart = pt.pos; aimCur = pt.pos; aiming = true; aimSnap = true;
                    chargeT = 0; aimPath.Clear(); aimPath.Add(pt.pos);
                    // giữ nút skill/kick: vuốt chọn hướng, giữ tăng lực, thả đá
                    chargeKind = "";
                    if (ButtonsOn && OverButton(pt.pos))
                    {
                        float k = Screen.height / UH;
                        var ui = new Vector2(pt.pos.x / k, UH - pt.pos.y / k);
                        float best = 1e9f;
                        foreach (var b in BtnLayout())
                        {
                            if (b.kind == "rescue" || b.kind == "hero") continue;
                            float d = Vector2.Distance(ui, new Vector2(b.cx, b.cy));
                            if (d < best) { best = d; chargeKind = b.kind; }
                        }
                    }
                    UpdateAim();
                }
            }
            if (pt.held)
            {
                if (pt.id == joyPointer) joyCur = pt.pos;
                if (pt.id == aimPointer)
                { aimCur = pt.pos; chargeT += dt; if (aimPath.Count == 0 || Vector2.Distance(aimPath[aimPath.Count - 1], pt.pos) > 6f) aimPath.Add(pt.pos); UpdateAim(); }
            }
            if (pt.up)
            {
                if (pt.id == joyPointer)
                {
                    // nửa trái chỉ joystick chạy; tâng/đá bằng vuốt một ngón ở nửa phải
                    lastLeftTapT = time;
                    joyPointer = -1; joyActive = false;
                }
                if (pt.id == aimPointer)
                {
                    aimPointer = -1;
                    float drag = Vector2.Distance(aimStart, aimCur);
                    if (chargeKind == "juggle")
                    {
                        float jp = Mathf.Clamp(.22f + chargeT * .95f + drag / (H * 1.4f), .18f, 1f);
                        if (IncomingToMe()) PlayerReceive(jp); else PlayerJuggle(jp);
                        aiming = false; chargeKind = ""; continue;
                    }
                    if (chargeKind == "spin" && drag <= H * .09f)
                    { PlayerSkill(0); aiming = false; chargeKind = ""; continue; }
                    int cdi = chargeKind == "spin" ? 0 : -1;
                    Vector3 shot = OverHit(aimTarget, aimPower); // chỉ cú tự ngắm, không áp cho bot/hero
                    if (cdi >= 0 && skillCd[cdi] > 0) Toast(LS("Chiêu đang hồi!", "Skill is cooling down!"));
                    else if (chargeKind != "" && (CanTouch(chargeKind) || phase == "serve"))
                    {
                        if (chargeKind == "spin") skillCd[0] = 6;
                        PlayerKickTo(shot, aimPower, chargeKind, chargeT);
                    }
                    else if (chargeKind == "" && touchMode == 1)
                    {
                        aimPath.Add(aimCur);
                        HandleSwipeGesture(aimCur - aimStart, chargeT);
                    }
                    else if (chargeKind == "" && !ButtonsOn && swipeMode && drag > H * .09f)
                        PlayerKickTo(shot, aimPower);
                    else if (chargeKind == "" && !ButtonsOn && drag <= H * .09f)
                        PlayerJuggle(); // tap nhanh = đỡ/tâng (chỉ khi tắt nút)
                    aiming = false; chargeKind = "";
                }
            }
        }
        // joystick movement
        if (joyActive && me != null)
        {
            Vector2 d = (joyCur - joyBase) / (H * .16f);
            if (d.magnitude > 1) d = d.normalized;
            if (d.magnitude > .12f)
            {
                bool sprint = d.magnitude > .92f && stamina > .08f;
                float sp = 3.35f * hotPlayerSpeedMul * me.speedStat * (stamina > .15f ? 1f : .62f) *
                    (sprint ? 1.32f : 1f) * (heroBuffT > 0 && HeroTypeOf(selChar) == 0 ? 1.35f : 1f);
                if (fireZoneT > 0 && fireZoneTeam == 1 &&
                    Vector2.Distance(new Vector2(me.pos.x, me.pos.z),
                                     new Vector2(fireZonePos.x, fireZonePos.z)) < 1.25f)
                    sp *= .55f; // đứng trong vùng sao Anh Bảy của đối thủ
                if (sprint) stamina = Mathf.Max(0, stamina - dt * .16f);
                // POCO-verified: left/right ok as-is, up/down flipped (up = toward net -z)
                me.pos += new Vector3(-d.x, 0, -d.y) * sp * dt;
                me.pos.x = Mathf.Clamp(me.pos.x, -2.55f, 2.55f);
                me.pos.z = Mathf.Clamp(me.pos.z, .22f, 4.75f);
                me.moveAmt = Mathf.Lerp(me.moveAmt, d.magnitude, dt * 10);
                me.faceTarget = Mathf.Atan2(-d.x, -d.y) * Mathf.Rad2Deg;
                stamina = Mathf.Clamp01(stamina - dt * .030f * d.magnitude);
            }
            else me.moveAmt = Mathf.Lerp(me.moveAmt, 0, dt * 10);
        }
        else if (me != null) me.moveAmt = Mathf.Lerp(me.moveAmt, 0, dt * 10);
    }
    // Vùng chạm theo đúng BtnLayout (kể cả nút đã kéo riêng/chỉnh cỡ riêng),
    // không còn rect cứng của bố cục cũ.
    bool OverBtnKind(Vector2 screenPos, string kind)
    {
        if (!showButtons && !(touchMode == 1 && kind == "hero")) return false;
        float scale = Screen.height / UH;
        uiW = Screen.width / scale;
        var ui = new Vector2(screenPos.x / scale, UH - screenPos.y / scale);
        foreach (var b in BtnLayout())
            if (b.kind == kind)
                return Vector2.Distance(ui, new Vector2(b.cx, b.cy)) <= b.r + 10f;
        return false;
    }
    bool OverJuggleBtn(Vector2 screenPos) { return OverBtnKind(screenPos, "juggle"); }
    bool OverHeroBtn(Vector2 screenPos) { return OverBtnKind(screenPos, "hero"); }
    bool OverRescueBtn(Vector2 screenPos) { return OverBtnKind(screenPos, "rescue"); }
    bool OverButton(Vector2 screenPos)
    {
        // chạm trúng nút đá/skill giữ-để-nạp (kể cả khi đã kéo nút đi chỗ khác)
        return OverBtnKind(screenPos, "kick") || OverBtnKind(screenPos, "juggle") || OverBtnKind(screenPos, "spin");
    }
    void UpdateAim()
    {
        // Làm mượt ngón vuốt + điểm ngắm: assist cũ snap +-0.55m khi ngắm
        // trúng bot làm mũi tên giật qua lại; nay assist liên tục theo
        // khoảng cách và target được low-pass + giới hạn bước mỗi frame.
        float H = Screen.height;
        float dt = Mathf.Clamp(Time.deltaTime, .004f, .05f);
        if (aimSnap) { aimSmoothCur = aimCur; aimSnap = false; }
        else
        {
            float a = 1f - Mathf.Exp(-20f * dt);
            aimSmoothCur = Vector2.Lerp(aimSmoothCur, aimCur, a);
        }
        Vector2 d = aimSmoothCur - aimStart;
        if (d.magnitude < H * .012f) d = Vector2.zero; // deadzone chống rung tay
        float nx = Mathf.Clamp(d.x / (H * .42f), -1, 1);
        float ny = Mathf.Clamp(d.y / (H * .42f), -1, 1);
        aimPower = Mathf.Clamp01(.25f + chargeT * .65f + d.magnitude / (H * .9f));
        float tx = Mathf.Clamp(-nx * 2.15f, -2.3f, 2.3f);
        float tz = -Mathf.Lerp(.75f, 4.15f, Mathf.Clamp01(.5f + ny * .62f));
        if (phase == "serve") tz = Mathf.Min(tz, -1.8f);
        // assist liên tục: hút nhẹ về phía trống xa bot, mạnh dần khi ngắm
        // gần bot, không nhảy bậc tại ngưỡng nào
        aimAssistOn = false;
        var opp = players.Find(q => q.team == 1 && !q.isMate);
        if (opp != null)
        {
            float dx = tx - opp.pos.x;
            float fall = Mathf.Clamp01(1f - Mathf.Abs(dx) / .95f);
            fall = fall * fall * (3f - 2f * fall);
            if (fall > .02f)
            {
                float openSide = opp.pos.x > 0 ? -1f : 1f;
                tx = Mathf.Clamp(tx + openSide * .30f * fall, -1.98f, 1.98f);
                aimAssistOn = true;
            }
        }
        tx = Mathf.Clamp(tx - wind.x * .45f, -2.05f, 2.05f);
        tz = Mathf.Clamp(tz - wind.y * .35f, -4.15f, -.65f);
        aimTargetRaw = new Vector3(tx, .05f, tz);
        float at = 1f - Mathf.Exp(-15f * dt);
        Vector3 next = Vector3.Lerp(aimTarget, aimTargetRaw, at);
        Vector3 step = next - aimTarget; step.y = 0;
        if (step.magnitude > .38f) next = aimTarget + step.normalized * .38f;
        next.y = .05f;
        aimTarget = next;
    }


    // ---------- animation ----------
    static readonly Dictionary<string, (float t, Pose p)[]> Clips = BuildClipsSafe();
    static Dictionary<string, (float, Pose)[]> BuildClipsSafe()
    {
        try { return BuildClips(); }
        catch (Exception e)
        {
            Debug.LogError("BuildClips failed, minimal clips fallback: " + e);
            var one = new[] { (0f, P()), (.5f, P()) };
            return new Dictionary<string, (float, Pose)[]>
            {
                ["kick"] = one, ["juggle"] = one, ["juggleL"] = one,
                ["fire"] = one, ["slam"] = one, ["ultimate"] = one,
                ["serve"] = one, ["pass"] = one, ["receive"] = one,
                ["celebrate"] = one, ["lose"] = one,
            };
        }
    }
    static Pose P(float hipY = 0, float lean = 0, float roll = 0, float twist = 0, float headP = 0,
        float armSL = 0, float armSR = 0, float armPL = 10, float armPR = 10, float elbL = 18, float elbR = 18,
        float legSL = 0, float legSR = 0, float kneeL = 6, float kneeR = 6, float openR = 0,
        float openL = 0)
    {
        return new Pose
        {
            hipY = hipY, lean = lean, roll = roll, twist = twist, headP = headP,
            armSL = armSL, armSR = armSR, armPL = armPL, armPR = armPR, elbL = elbL, elbR = elbR,
            legSL = legSL, legSR = legSR, kneeL = kneeL, kneeR = kneeR, openR = openR, openL = openL
        };
    }
    // lật tư thế trái <-> phải
    static Pose Mirror(Pose a)
    {
        Pose r = a;
        r.roll = -a.roll; r.twist = -a.twist; r.headY = -a.headY;
        r.armSL = a.armSR; r.armSR = a.armSL; r.armPL = a.armPR; r.armPR = a.armPL;
        r.elbL = a.elbR; r.elbR = a.elbL; r.legSL = a.legSR; r.legSR = a.legSL;
        r.kneeL = a.kneeR; r.kneeR = a.kneeL; r.openL = a.openR; r.openR = a.openL;
        return r;
    }
    static Dictionary<string, (float, Pose)[]> BuildClips()
    {
        var d = new Dictionary<string, (float, Pose)[]>();
        // kick: right leg swings forward, peak at t=0 (contact), follow through
        d["kick"] = new[] {
            (0f, P(lean:10, roll:-7, twist:-12, armSL:-38, armSR:30, armPL:34, armPR:26, elbL:26, elbR:40, legSL:14, legSR:-96, kneeL:16, kneeR:12)),
            (.16f, P(hipY:.02f, lean:14, roll:-5, twist:-6, armSL:-24, armSR:18, armPL:30, armPR:22, legSL:8, legSR:-62, kneeL:10, kneeR:38)),
            (.38f, P(lean:5, armSL:-8, armSR:6, legSR:-18, kneeR:26)),
            (.6f, P()) };
        d["juggle"] = new[] {   // tâng má trong: gối mở ra, bàn chân nhấc vào giữa
            (0f, P(lean:5, roll:8, armPL:46, armPR:38, elbL:30, elbR:30, legSR:-34, kneeR:28, openR:46, kneeL:14)),
            (.22f, P(lean:4, roll:4, armPL:30, armPR:28, legSR:-18, kneeR:30, openR:24, kneeL:10)),
            (.48f, P()) };
        d["juggleL"] = System.Array.ConvertAll(d["juggle"], k => (k.Item1, Mirror(k.Item2)));
        d["scissor"] = new[] {
            (0f, P(hipY:.05f, lean:-16, roll:22, twist:24, armSL:-70, armSR:-52, armPL:44, armPR:38, elbL:20, elbR:26, legSL:52, legSR:-118, kneeL:58, kneeR:8)),
            (.18f, P(hipY:.03f, lean:-8, roll:14, twist:12, armSL:-44, armSR:-30, legSL:-38, legSR:34, kneeL:20, kneeR:66)),
            (.42f, P(hipY:-.05f, lean:16, armPL:36, armPR:36, legSL:-22, legSR:-14, kneeL:52, kneeR:48)),
            (.7f, P()) };
        d["block"] = new[] {
            (0f, P(hipY:.04f, lean:-6, armSL:-24, armSR:-24, armPL:26, armPR:26, legSR:-128, kneeR:4, legSL:26, kneeL:34)),
            (.3f, P(hipY:.03f, lean:-4, legSR:-112, kneeR:10, legSL:18, kneeL:28)),
            (.55f, P(hipY:-.05f, lean:14, kneeL:50, kneeR:46, legSL:-16, legSR:-12)),
            (.8f, P()) };
        d["heel"] = new[] {
            (0f, P(lean:26, roll:10, twist:16, armSL:34, armSR:-30, armPL:30, armPR:30, legSR:88, kneeR:22, legSL:-12, kneeL:18)),
            (.3f, P(lean:12, legSR:38, kneeR:52)),
            (.55f, P()) };
        d["receive"] = new[] {
            (0f, P(hipY:-.06f, lean:12, roll:10, armPL:56, armPR:48, elbL:24, elbR:24, legSR:-38, kneeR:36, openR:50, legSL:8, kneeL:30)),
            (.28f, P(hipY:-.03f, lean:8, roll:5, armPL:40, armPR:38, legSR:-24, kneeR:30, openR:30, kneeL:22)),
            (.55f, P()) };
        d["chest"] = new[] {
            (0f, P(hipY:-.03f, lean:-12, armPL:58, armPR:58, elbL:42, elbR:42, legSL:-14, legSR:12, kneeL:30, kneeR:30)),
            (.26f, P(hipY:-.05f, lean:8, armPL:42, armPR:42, elbL:34, elbR:34, kneeL:38, kneeR:38)),
            (.55f, P()) };
        d["spin"] = new[] {
            (0f, P(lean:8, roll:-12, twist:-34, armSL:-58, armSR:44, armPL:40, armPR:30, legSR:-92, kneeR:16, legSL:18, kneeL:14)),
            (.25f, P(twist:18, roll:6, armSL:30, armSR:-36, legSR:-40, kneeR:48)),
            (.55f, P()) };
        d["rescue"] = new[] {
            (0f, P(hipY:-.04f, lean:30, armSL:-64, armSR:-58, armPL:30, armPR:30, legSL:-44, legSR:40, kneeL:40, kneeR:56)),
            (.35f, P(hipY:-.02f, lean:16, armSL:-30, armSR:-26, legSL:-20, legSR:16, kneeL:36, kneeR:40)),
            (.65f, P()) };
        d["celebrate"] = new[] {
            (0f, P(hipY:.06f, lean:-8, armSL:-168, armSR:-168, armPL:16, armPR:16, elbL:8, elbR:8, legSL:-10, legSR:10, kneeL:14, kneeR:14)),
            (.3f, P(hipY:-.04f, lean:4, armSL:-140, armSR:-150, armPL:24, armPR:20, kneeL:42, kneeR:42)),
            (.55f, P(hipY:.06f, lean:-8, armSL:-172, armSR:-160, armPL:14, armPR:18, legSL:8, legSR:-12)),
            (.85f, P(hipY:-.03f, armSL:-120, armSR:-130, kneeL:36, kneeR:36)),
            (1.15f, P()) };
        d["lose"] = new[] {
            (0f, P(hipY:-.05f, lean:24, headP:34, armPL:6, armPR:6, elbL:10, elbR:10, kneeL:22, kneeR:22)),
            (.8f, P(hipY:-.05f, lean:22, headP:32, armPL:6, armPR:6, kneeL:20, kneeR:20)),
            (1.4f, P()) };
        // Lấy đà rồi mới chạm: tư thế chạm cầu rơi đúng lúc cầu rời chân
        // (FireKick: 0.20s khi đá, 0.24s khi đỡ/tâng).
        AddWindup(d, "kick", .20f, P(lean:-4, roll:-5, twist:14, armSL:28, armSR:-34, armPL:30, armPR:30, legSL:-6, legSR:46, kneeL:18, kneeR:78));
        AddWindup(d, "spin", .20f, P(lean:2, roll:8, twist:42, armSL:40, armSR:-48, armPL:36, armPR:36, legSR:34, kneeR:70, kneeL:20));
        AddWindup(d, "heel", .20f, P(lean:8, armPL:24, armPR:24, legSR:-40, kneeR:30, kneeL:16));
        AddWindup(d, "scissor", .20f, P(hipY:-.09f, lean:18, armSL:42, armSR:42, armPL:24, armPR:24, legSL:-30, legSR:-24, kneeL:66, kneeR:62));
        AddWindup(d, "juggle", .24f, P(hipY:-.045f, lean:9, armPL:28, armPR:28, elbL:28, elbR:28, legSR:6, kneeR:40, legSL:-4, kneeL:24));
        AddWindup(d, "receive", .24f, P(hipY:-.08f, lean:18, armPL:42, armPR:42, legSR:8, kneeR:52, legSL:-6, kneeL:40));
        AddWindup(d, "chest", .24f, P(hipY:-.07f, lean:10, armPL:44, armPR:44, elbL:36, elbR:36, kneeL:42, kneeR:42));
        d["serve"] = d["kick"];
        d["pass"] = d["receive"];
        // Clip logic 12 chiêu trên model cũ (Chị Đại): mượn pose gần nhất
        d["juggleLow"] = d["juggle"]; d["juggleHigh"] = d["juggle"];
        d["sweep"] = d["spin"]; d["cup"] = d["chest"];
        d["counter"] = d["kick"];
        // v1.15.4: "fire" phai tao truoc khi slam/ultimate muon clip nay.
        // Ban 1.15.3 gan alias truoc, BuildClips nem KeyNotFound trong
        // static ctor -> Game khong khoi tao duoc -> den man hinh.
        d["fire"] = new[] {
            (0f, P()),
            (.10f, P(hipY:-.12f, lean:30, armSL:60, armSR:60, armPL:30, armPR:30, kneeL:80, kneeR:80)),
            (.17f, P(lean:-20, twist:20, armSL:-140, armSR:-60, armPL:50, armPR:50, legSL:20, kneeL:70, legSR:-40, kneeR:100)),
            (.24f, P(lean:-32, armSL:40, armSR:-90, armPL:70, armPR:70, legSL:30, kneeL:80, legSR:-120, kneeR:6)),
            (.60f, P(lean:-10, armPL:55, armPR:55, legSL:-30, kneeL:90, legSR:-50, kneeR:40)),
            (.85f, P()) };
        d["jump"] = new[] {
            (0f, P()),
            (.10f, P(hipY:-.10f, lean:24, armSL:50, armSR:50, kneeL:70, kneeR:70)),
            (.20f, P(lean:-18, roll:-14, twist:25, armSL:-120, armSR:60, armPL:60, armPR:60, legSL:25, kneeL:110, legSR:-100, kneeR:4)),
            (.45f, P(lean:-18, roll:-14, twist:25, armSL:-110, armSR:50, armPL:60, armPR:60, legSL:25, kneeL:110, legSR:-95, kneeR:6)),
            (.75f, P()) };
        d["slam"] = d["fire"]; d["ultimate"] = d["fire"];
        return d;
    }
    static void AddWindup(Dictionary<string, (float, Pose)[]> d, string name, float contact, Pose wind)
    {
        if (!d.TryGetValue(name, out var old) || old == null || old.Length == 0) return;
        var keys = new (float, Pose)[old.Length + 3];
        keys[0] = (0f, P());
        keys[1] = (contact * .5f, wind);
        keys[2] = (contact - .03f, old[0].Item2);   // chân tới nơi
        keys[3] = (contact + .05f, old[0].Item2);   // giữ một nhịp cho thấy cú chạm
        for (int i = 1; i < old.Length; i++)
            keys[i + 3] = (old[i].Item1 + contact, old[i].Item2);
        d[name] = keys;
    }
    // Map clip logic -> state Animator hero mới + frame chạm ước tính.
    // contactNorm/estDur là ước lượng theo clip 12 chiêu (30fps): phát từ
    // frame chạm-5 trở về trước sao cho chân chạm đúng lúc FireKick
    // (0.20s đá / 0.24s đỡ-tâng), speed 1.4-1.8 cho gọn nhịp game.
    static bool HeroClipInfo(string name, out string state, out float contactNorm,
                             out float estDur, out float speed)
    {
        switch (name)
        {
            case "juggleLow": case "juggle": case "pass":
                state = "01_TangThap"; contactNorm = .35f; estDur = .60f; speed = 1.4f; return true;
            case "juggleHigh":
                state = "02_TangCao"; contactNorm = .38f; estDur = .80f; speed = 1.4f; return true;
            case "kick": case "heel":
                state = "03_DaThuong"; contactNorm = .40f; estDur = .70f; speed = 1.6f; return true;
            case "serve":
                state = "04_PhatCau"; contactNorm = .45f; estDur = .90f; speed = 1.5f; return true;
            case "fire": case "jump":
                state = "05_MocTrenKhong"; contactNorm = .50f; estDur = 1.00f; speed = 1.7f; return true;
            case "slam":
                state = "06_DapSan"; contactNorm = .50f; estDur = 1.00f; speed = 1.7f; return true;
            case "sweep": case "block":
                state = "07_QuetCau"; contactNorm = .45f; estDur = .90f; speed = 1.6f; return true;
            case "cup":
                state = "08_CupCau"; contactNorm = .45f; estDur = .90f; speed = 1.5f; return true;
            case "spin":
                state = "09_XoaySatLuoi"; contactNorm = .40f; estDur = .70f; speed = 1.6f; return true;
            case "rescue": case "receive": case "chest":
                state = "10_CuuCau"; contactNorm = .35f; estDur = .80f; speed = 1.5f; return true;
            case "counter":
                state = "11_PhanCong"; contactNorm = .40f; estDur = .80f; speed = 1.7f; return true;
            case "ultimate":
                state = "12_Ultimate"; contactNorm = .479f; estDur = 2.0f; speed = 1.15f; return true; // frame 23/48
            case "celebrate": case "lose":
                state = "Idle"; contactNorm = 0f; estDur = 1.15f; speed = 1f; return true;
            default:
                state = ""; contactNorm = 0f; estDur = 1f; speed = 1f; return false;
        }
    }
    void PlayClip(Player p, string name)
    {
        if (p == null) return;
        if (p.animator != null && HeroClipInfo(name, out string state,
                out float contactNorm, out float estDur, out float speed))
        {
            float realDur = HeroClipDuration(p.charIdx, state); // độ dài clip thật nếu đã import
            if (realDur > .05f) estDur = realDur;
            float contactDelay = name == "juggleLow" || name == "juggleHigh" ||
                name == "receive" || name == "chest" || name == "rescue" ? .24f : .20f;
            // lùi ít nhất 5 frame (30fps) trước frame chạm, và đủ để chạm
            // cầu đúng nhịp FireKick
            float back = Mathf.Max(5f / 30f, contactDelay * speed) / estDur;
            p.clip = name; p.clipT = 0;
            p.heroState = state; p.heroSpeed = speed; p.heroEstDur = estDur;
            p.heroNorm = Mathf.Clamp(contactNorm - back, 0f, .9f);
            p.clipDur = (1f - p.heroNorm) * estDur / speed;
            PlayHeroClip(p.animator, state, p.heroNorm, speed);
            return;
        }
        if (string.IsNullOrEmpty(name) || !Clips.TryGetValue(name, out var clipKeys) ||
            clipKeys == null || clipKeys.Length == 0) return;
        p.leftFoot = (name == "juggle" || name == "juggleLow") && UnityEngine.Random.value < .5f;
        if (p.leftFoot && Clips.TryGetValue("juggleL", out var leftKeys) &&
            leftKeys != null && leftKeys.Length > 0)
        {
            name = "juggleL"; clipKeys = leftKeys;
        }
        p.clip = name; p.clipT = 0;
        p.clipDur = clipKeys[clipKeys.Length - 1].t;
    }
    Pose SampleClip(string name, float t)
    {
        if (string.IsNullOrEmpty(name) || !Clips.TryGetValue(name, out var keys) ||
            keys == null || keys.Length == 0) return P();
        if (t <= keys[0].t) return keys[0].p;
        for (int i = 1; i < keys.Length; i++)
        {
            if (t <= keys[i].t)
            {
                float f = (t - keys[i - 1].t) / Mathf.Max(.001f, keys[i].t - keys[i - 1].t);
                f = f * f * (3 - 2 * f);
                return Pose.Lerp(keys[i - 1].p, keys[i].p, f);
            }
        }
        return keys[keys.Length - 1].p;
    }
    Pose BasePose(Player p, float dt)
    {
        // idle breathing + run cycle, arms swing opposite legs, never to cheeks
        float run = p.moveAmt;
        p.runPhase += dt * (4.2f + run * 6.5f) * (run > .03f ? 1 : 0);
        float s = Mathf.Sin(p.runPhase), c = Mathf.Cos(p.runPhase);
        var pose = P(
            hipY: Mathf.Sin(time * 2.1f + p.pos.x) * .008f + Mathf.Abs(c) * .035f * run - .02f * run,
            lean: 4 + run * 13,
            roll: s * 5 * run,
            armSL: s * 52 * run - 4, armSR: -s * 52 * run - 4,
            armPL: 13 + run * 9, armPR: 13 + run * 9,
            elbL: 26 + Mathf.Max(0, -s) * 34 * run, elbR: 26 + Mathf.Max(0, s) * 34 * run,
            legSL: -s * 58 * run, legSR: s * 58 * run,
            kneeL: 8 + Mathf.Max(0, c) * 62 * run, kneeR: 8 + Mathf.Max(0, -c) * 62 * run);
        pose.headP = -3 + run * 4;
        return pose;
    }
    void UpdatePlayers(float dt)
    {
        foreach (var p in players)
        {
            // facing: players mostly face net, turn toward move dir while running
            float netFace = p.team == 0 ? 180 : 0;
            float want = p.moveAmt > .25f ? p.faceTarget : netFace;
            float diff = Mathf.DeltaAngle(p.face, want);
            p.face += diff * Mathf.Min(1, dt * 9);
            // jump physics
            if (p.jumpV != 0 || p.jumpY > 0)
            {
                p.jumpY += p.jumpV * dt; p.jumpV -= 9.8f * dt;
                if (p.jumpY <= 0) { p.jumpY = 0; p.jumpV = 0; }
            }
            if (p.animator != null)
            {
                // Hero mới: Animator tự diễn clip/Idle/Run; gốc vẫn đặt theo
                // pos/face như model cũ (team0 face 180, team1 face 0 khi
                // đứng yên — mặt hướng lưới, không quay lưng).
                if (p.clip != "")
                {
                    p.clipT += dt;
                    p.heroNorm = Mathf.Min(1f, p.heroNorm + dt * p.heroSpeed / Mathf.Max(.01f, p.heroEstDur));
                    if (p.clipT >= p.clipDur) p.clip = "";
                }
                if (p.clip == "")
                {
                    string wantState = p.moveAmt > .25f ? "Run" : "Idle";
                    if (p.heroState != wantState)
                    {
                        p.heroState = wantState; p.heroNorm = 0f;
                        p.heroSpeed = wantState == "Run" ? 1.15f : 1f; p.heroEstDur = 1f;
                        PlayHeroClip(p.animator, wantState, 0f, p.heroSpeed);
                    }
                    else p.heroNorm = Mathf.Repeat(p.heroNorm + dt * p.heroSpeed, 1f);
                }
                p.root.transform.position = p.pos + Vector3.up * p.jumpY;
                p.root.transform.rotation = Quaternion.Euler(0, p.face, 0);
                SkillMotion(p); // animator: bỏ qua Flip/vệt chân xương cũ
                continue;
            }
            var pose = BasePose(p, dt);
            if (p.clip != "")
            {
                p.clipT += dt;
                var cp = SampleClip(p.clip, p.clipT);
                float blend = p.clipT < .07f ? p.clipT / .07f : 1f;
                pose = Pose.Lerp(pose, cp, blend);
                if (p.clipT >= p.clipDur) p.clip = "";
            }
            p.pose = Pose.Lerp(p.pose, pose, Mathf.Min(1, dt * 22));
            ApplyPose(p, dt);
            p.root.transform.position = p.pos + Vector3.up * p.jumpY;
            p.root.transform.rotation = Quaternion.Euler(0, p.face, 0);
            SkillMotion(p);
        }
    }
    void ApplyPose(Player p, float dt)
    {
        if (p == null || p.bones == null || p.bones.Length < 21) return;
        for (int i = 0; i < 21; i++) if (p.bones[i] == null) return;
        var pose = p.pose; var b = p.bones;
        // hips (index0) local pos base y = .37
        b[0].localPosition = new Vector3(0, .37f + pose.hipY, 0);
        b[0].localRotation = Quaternion.Euler(pose.lean * .45f, pose.twist * .5f, pose.roll * .6f);
        b[1].localRotation = Quaternion.Euler(pose.lean * .35f, pose.twist * .3f, pose.roll * .25f);
        b[2].localRotation = Quaternion.Euler(pose.lean * .3f, pose.twist * .45f, pose.roll * .3f);
        b[3].localRotation = Quaternion.Euler(-pose.lean * .35f + pose.headP * .4f, pose.headY * .5f, 0);
        b[4].localRotation = Quaternion.Euler(pose.headP * .7f - pose.lean * .25f, pose.headY, -pose.roll * .3f);
        // arms: shL idx5 at +x (mirrored), shR idx8 at -x; forward swing = -X rotation
        b[5].localRotation = Quaternion.Euler(-pose.armSL, 0, pose.armPL);
        b[6].localRotation = Quaternion.Euler(-pose.elbL, 0, 4);
        b[7].localRotation = Quaternion.Euler(-12, 0, 0);
        b[8].localRotation = Quaternion.Euler(-pose.armSR, 0, -pose.armPR);
        b[9].localRotation = Quaternion.Euler(-pose.elbR, 0, -4);
        b[10].localRotation = Quaternion.Euler(-12, 0, 0);
        // legs: thL idx11 at +x, thR idx14 at -x; forward = -X, knee bend = +X
        b[11].localRotation = Quaternion.Euler(pose.legSL, 0, 2 + pose.openL);
        b[12].localRotation = Quaternion.Euler(pose.kneeL, 0, -pose.openL * 2f);
        b[13].localRotation = Quaternion.Euler(-pose.kneeL * .45f - pose.legSL * .3f, 0, 0);
        b[14].localRotation = Quaternion.Euler(pose.legSR, 0, -2 - pose.openR);
        b[15].localRotation = Quaternion.Euler(pose.kneeR, 0, pose.openR * 2f); // cẳng chân đưa vào giữa
        b[16].localRotation = Quaternion.Euler(-pose.kneeR * .45f - pose.legSR * .3f, 0, 0);
        // hair spring sway
        float targetX = -pose.lean * .35f - p.moveAmt * 14f + (p.jumpY > 0 ? -18 : 0);
        float targetZ = -pose.roll * .8f + Mathf.Sin(time * 3.1f + p.pos.x * 2) * 3f;
        p.hairVX += ((targetX - p.hairX) * 42f - p.hairVX * 7f) * dt;
        p.hairVZ += ((targetZ - p.hairZ) * 42f - p.hairVZ * 7f) * dt;
        p.hairX += p.hairVX * dt; p.hairZ += p.hairVZ * dt;
        b[17].localRotation = Quaternion.Euler(p.hairX * .55f, 0, p.hairZ * .55f);
        b[18].localRotation = Quaternion.Euler(p.hairX * .8f, 0, p.hairZ * .8f);
        b[19].localRotation = Quaternion.Euler(p.hairX * .4f, 0, p.hairZ * .5f + 4);
        b[20].localRotation = Quaternion.Euler(p.hairX * .4f, 0, p.hairZ * .5f - 4);
    }
    void AnimateShowcase(float dt)
    {
        if (showcase == null || showcaseBones == null || showcaseBones.Length < 21) return;
        // Tay buông tự nhiên hai bên, chỉ đung đưa nhẹ — không vẫy quá đầu,
        // không đưa tay lên má/tóc (lỗi tay ở màn chọn nhân vật).
        float sway = Mathf.Sin(time * 1.6f) * 4f;
        var pose = P(hipY: Mathf.Sin(time * 2f) * .008f, lean: 2,
            armSL: -6 + sway, armSR: -6 - sway,
            armPL: 10, armPR: 10, elbL: 18, elbR: 18);
        var dummy = new Player { bones = showcaseBones, pose = pose, pos = showcase.transform.position };
        ApplyPose(dummy, dt);
        if (showcase2 != null && showcase2.activeSelf && showcase2Bones != null)
        {
            var pose2 = P(hipY: Mathf.Sin(time * 2f + 1.3f) * .008f, lean: 2,
                armSL: -6 - sway, armSR: -6 + sway,
                armPL: 10, armPR: 10, elbL: 18, elbR: 18);
            var dummy2 = new Player { bones = showcase2Bones, pose = pose2,
                pos = showcase2.transform.position };
            ApplyPose(dummy2, dt);
        }
    }

    // ---------- sound (synthesized, juggle != shoot) ----------
    static AudioClip MakeClip(float dur, Func<float, float> fn)
    {
        int rate = 22050; int n = (int)(dur * rate);
        var data = new float[n];
        for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(fn(i / (float)rate), -1, 1);
        var clip = AudioClip.Create("sfx", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
    // Nhạc + khán giả (mp3 anh gửi): nhạc loop menu/trận, khán giả ăn điểm/highlight.
    // Hot bundle có thể ghi đè Audio/music.mp3, crowd-point.mp3, crowd-highlight.mp3.
    IEnumerator LoadAudioClips()
    {
        // clip trong APK nạp đồng bộ ngay; chỉ file hot mới cần tải async
        if (HotStore.AudioFilePath("music") == null)
            musicClip = Resources.Load<AudioClip>("Audio/music");
        else yield return LoadOneClip("music", c => musicClip = c);
        for (int i = 0; i < 5; i++)
        {
            int idx = i;
            if (HotStore.AudioFilePath("music-map" + idx) != null)
                yield return LoadOneClip("music-map" + idx, c => musicMapClips[idx] = c);
            else musicMapClips[idx] = Resources.Load<AudioClip>("Audio/music-map" + idx);
        }
        if (HotStore.AudioFilePath("crowd-point") == null)
            crowdPointClip = Resources.Load<AudioClip>("Audio/crowd-point");
        else yield return LoadOneClip("crowd-point", c => crowdPointClip = c);
        if (HotStore.AudioFilePath("crowd-highlight") == null)
            crowdHighlightClip = Resources.Load<AudioClip>("Audio/crowd-highlight");
        else yield return LoadOneClip("crowd-highlight", c => crowdHighlightClip = c);
        whistleClip = Resources.Load<AudioClip>("Audio/whistle-point"); // file1: ăn điểm
        whistleLongClip = Resources.Load<AudioClip>("Audio/whistle-long"); // file1 dài: hết trận
        whistleServeClip = Resources.Load<AudioClip>("Audio/whistle-serve"); // file2: phát cầu
        Debug.Log("AUDIO loaded music=" + (musicClip != null) +
                  " point=" + (crowdPointClip != null) +
                  " highlight=" + (crowdHighlightClip != null) + " whistlePoint=" + (whistleClip != null) + " whistleServe=" + (whistleServeClip != null));
    }
    IEnumerator LoadOneClip(string name, System.Action<AudioClip> done)
    {
        string hot = HotStore.AudioFilePath(name);
        if (hot != null)
        {
            var type = hot.EndsWith(".ogg") ? AudioType.OGGVORBIS
                : hot.EndsWith(".wav") ? AudioType.WAV
                : AudioType.MPEG;
            using (var req = UnityEngine.Networking.UnityWebRequestMultimedia
                       .GetAudioClip("file://" + hot, type))
            {
                yield return req.SendWebRequest();
                if (req.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                { done(UnityEngine.Networking.DownloadHandlerAudioClip.GetContent(req)); yield break; }
            }
        }
        done(Resources.Load<AudioClip>("Audio/" + name));
    }
    void PlayCrowd(bool highlight, bool won)
    {
        if (!soundOn || crowdSrc == null) return;
        var clip = highlight || won ? crowdHighlightClip : crowdPointClip;
        if (clip == null) return;
        crowdSrc.clip = clip;
        crowdSrc.time = UnityEngine.Random.Range(0f, Mathf.Max(0f, clip.length - 6f));
        crowdVol = (highlight ? .95f : won ? .8f : .42f) * sfxVol;
        crowdSrc.volume = crowdVol;
        crowdDur = highlight ? 5.2f : won ? 3.4f : 1.8f;
        crowdT = 0f;
        crowdSrc.Play();
    }
    void UpdateMusicCrowd(float dt)
    {
        if (musicSrc != null)
        {
            float target = 0f;
            bool inMap = screen == Scr.Match || screen == Scr.VS || screen == Scr.Setup;
            var wantClip = inMap && musicMapClips[selMap] != null
                ? musicMapClips[selMap] : musicClip;
            if (musicOn && musicVol > .01f && wantClip != null)
            {
                if (musicSrc.clip != wantClip) { musicSrc.clip = wantClip; musicSrc.Play(); }
                if (!musicSrc.isPlaying) musicSrc.Play();
                // nhạc nền riêng từng map: cao độ + lọc âm theo không khí map
                // sông quê trầm ấm, trường tươi, biển sáng, neon nhanh/sáng, tuyết trong
                float[] mapPitch = { .94f, 1.0f, 1.06f, 1.13f, .98f };
                float[] mapCutoff = { 6500f, 12000f, 16000f, 20000f, 9000f };
                // map có nhạc riêng thì phát nguyên bản, chỉ đổi cao độ/lọc khi dùng nhạc chung
                bool tint = inMap && musicMapClips[selMap] == null;
                float wantPitch = tint ? mapPitch[selMap] : 1f;
                musicSrc.pitch = Mathf.Lerp(musicSrc.pitch, wantPitch, dt * 2.5f);
                if (musicFilter != null)
                    musicFilter.cutoffFrequency = Mathf.Lerp(musicFilter.cutoffFrequency,
                        tint ? mapCutoff[selMap] : 22000f, dt * 2.5f);
                target = screen == Scr.Match || screen == Scr.VS
                    ? (phase == "point" ? .07f : .20f)
                    : screen == Scr.Win ? .34f : .46f;
                if (crowdSrc != null && crowdSrc.isPlaying) target *= .45f; // duck khi khán giả reo
                target *= musicVol / .8f; // slider nhạc (mặc định .8 = mức cũ)
            }
            else if (musicSrc.isPlaying) musicSrc.Stop();
            musicSrc.volume = Mathf.Lerp(musicSrc.volume, target, dt * 3.5f);
        }
        if (crowdSrc != null && crowdSrc.isPlaying)
        {
            crowdT += dt;
            float fade = Mathf.Clamp01((crowdDur - crowdT) / .8f);
            crowdSrc.volume = crowdVol * fade;
            if (crowdT >= crowdDur || !soundOn || sfxVol <= .01f) crowdSrc.Stop();
        }
    }
    AudioClip[] kickSoft = new AudioClip[3]; AudioClip kickHard, whistleClip, whistleLongClip, whistleServeClip;
    int kickSoftIdx;
    // Khôi phục tiếng tâng cũ bản web: "bụp" trầm ngắn (noise lowpass 340Hz
    // + sine 118->76Hz + lông xào bandpass 1500Hz rất nhẹ), pitch lệch nhẹ
    // từng lần để không lặp máy móc.
    AudioClip MakeOldJuggleClip(float pitch)
    {
        int rate = 22050, n = (int)(.12f * rate);
        var data = new float[n];
        var rng = new System.Random(1234 + (int)(pitch * 1000));
        float low = 0f, featherLow = 0f, phase = 0f;
        float lowA = 1f - Mathf.Exp(-2f * Mathf.PI * 340f * pitch / rate);
        float featherA = 1f - Mathf.Exp(-2f * Mathf.PI * 1500f * pitch / rate);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            low += lowA * (white - low);
            featherLow += featherA * (white - featherLow);
            float feather = featherLow - low; // dải quanh 1500Hz, mềm không chói
            float freq = 118f * pitch * Mathf.Pow(76f / 118f, Mathf.Clamp01(t / .09f));
            phase += 2f * Mathf.PI * freq / rate;
            float v = low * 1.45f * Mathf.Exp(-t * 88f) +
                      Mathf.Sin(phase) * .34f * Mathf.Exp(-t * 76f) +
                      feather * .16f * Mathf.Exp(-t * 135f);
            data[i] = Mathf.Clamp(v, -.92f, .92f);
        }
        var clip = AudioClip.Create("old-juggle", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
    void KickSound(bool soft, float power)
    {
        if (!soundOn || audioSrc == null) return;
        if (soft)
        {
            int idx = kickSoftIdx++ % kickSoft.Length;
            if (kickSoft[idx] == null)
                kickSoft[idx] = Resources.Load<AudioClip>("Audio/kick-soft-" + (idx + 1));
            if (kickSoft[idx] == null)
                kickSoft[idx] = MakeOldJuggleClip(new[] { .96f, 1f, 1.04f }[idx]);
            audioSrc.PlayOneShot(kickSoft[idx], .92f * sfxVol);
        }
        else
        {
            if (kickHard == null) kickHard = Resources.Load<AudioClip>("Audio/kick-hard");
            if (kickHard == null) kickHard = MakeClip(.28f, t =>
                Mathf.Sin(2 * Mathf.PI * (150 - t * 340) * t) * Mathf.Exp(-t * 16) * 1.0f +
                Mathf.Sin(2 * Mathf.PI * (900 - t * 1800) * t) * Mathf.Exp(-t * 45) * .35f +
                Mathf.Sin(2 * Mathf.PI * 2600 * t) * Mathf.Exp(-t * 110) * .22f +
                (UnityEngine.Random.value - .5f) * Mathf.Exp(-t * 38) * .45f);
            audioSrc.PlayOneShot(kickHard, (.55f + power * .45f) * sfxVol);
        }
    }
    [NonSerialized] public string updateUrl = ""; public bool updateChecking;
    public void CheckGithubUpdate()
    {
        if (updateUrl != "") { Application.OpenURL(updateUrl); return; }
        if (updateChecking) return;
        updateChecking = true; Toast(LS("Đang kiểm tra cập nhật GitHub...", "Checking GitHub for updates..."));
        StartCoroutine(CheckUpdateCo());
    }
    System.Collections.IEnumerator CheckUpdateCo()
    {
        var req = UnityEngine.Networking.UnityWebRequest.Get(
            "https://raw.githubusercontent.com/soncoivotam97/Shuttlebreaker/main/unity.json");
        yield return req.SendWebRequest();
        updateChecking = false;
        if (req.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
        { Toast(LS("Không nối được GitHub — thử lại sau", "Cannot reach GitHub — try again later")); yield break; }
        string txt = req.downloadHandler.text;
        var mcode = System.Text.RegularExpressions.Regex.Match(txt, "\"versionCode\"\\s*:\\s*(\\d+)");
        var murl = System.Text.RegularExpressions.Regex.Match(txt, "\"apkUrl\"\\s*:\\s*\"([^\"]+)\"");
        int code = mcode.Success ? int.Parse(mcode.Groups[1].Value) : 0;
        if (code > HotStore.AppVersionCode && murl.Success)
        { updateUrl = murl.Groups[1].Value; Toast(LS("Có bản mới! Bấm Kiểm tra cập nhật để tải", "New version! Tap Check APK to download")); }
        else Toast(LS1("Đang dùng APK mới nhất v{0}", "Latest APK v{0}", HotStore.AppVersionName));
    }
    // Tiếng còi bi trọng tài: sóng chính ~2.3kHz + hài, viên bi trong còi
    // làm âm rung ngắt quãng ~34Hz (AM) + hơi thở, nghe "trrr" như còi thật
    // thay tiếng sine trơn cũ dễ bị nhạc át.
    static float WhistleSample(float t, float dur)
    {
        float env = Mathf.Min(1f, t * 120f) *
            Mathf.Exp(-Mathf.Max(0f, t - (dur - .09f)) * 26f);
        float pea = .62f + .38f * Mathf.Sin(2f * Mathf.PI * 34f * t);
        float f = 2320f + Mathf.Sin(2f * Mathf.PI * 34f * t) * 130f;
        float tone = Mathf.Sin(2f * Mathf.PI * f * t)
            + .34f * Mathf.Sin(2f * Mathf.PI * f * 2f * t)
            + .12f * Mathf.Sin(2f * Mathf.PI * f * 3f * t);
        float breath = Mathf.Sin(t * 12743.7f) * Mathf.Sin(t * 3111.3f) * .16f;
        return (tone * pea + breath) * env * .42f;
    }
    // Còi thật anh gửi: file1 (pablo) = ăn điểm/ra ngoài/hết trận,
    // file2 (gymnasium) = phát cầu/vào trận/tân thủ. Thiếu file thì còi tổng hợp cũ.
    void Whistle(int count, bool longFinal = false, bool serve = false)
    {
        if (!soundOn || audioSrc == null) return;
        if (whistleClip == null)
            whistleClip = Resources.Load<AudioClip>("Audio/whistle-point")
                ?? MakeClip(.34f, t => WhistleSample(t, .34f));
        if (whistleLongClip == null)
            whistleLongClip = Resources.Load<AudioClip>("Audio/whistle-long")
                ?? MakeClip(.95f, t => WhistleSample(t, .95f));
        if (whistleServeClip == null)
            whistleServeClip = Resources.Load<AudioClip>("Audio/whistle-serve") ?? whistleClip;
        StartCoroutine(WhistleCo(count, longFinal, serve));
    }
    IEnumerator WhistleCo(int count, bool longFinal, bool serve)
    {
        for (int i = 0; i < count; i++)
        {
            bool last = longFinal && i == count - 1;
            var clip = last ? whistleLongClip : serve ? whistleServeClip : whistleClip;
            audioSrc.PlayOneShot(clip, Mathf.Min(1f, 1.05f * sfxVol));
            // realtime: slow-mo highlight không kéo giãn khoảng cách hồi còi;
            // chờ gần hết clip thật rồi mới thổi hồi tiếp, tránh chồng tiếng
            yield return new WaitForSecondsRealtime(
                Mathf.Max(.40f, clip.length - .18f));
        }
    }


    void CaptureShot()
    {
        StartCoroutine(CaptureCo());
    }
    IEnumerator CaptureCo()
    {
        yield return new WaitForEndOfFrame();
        yield return new WaitForEndOfFrame();
        yield return new WaitForEndOfFrame();
        // full frame incl. IMGUI overlay (banner/logo/HUD)
        var tex = ScreenCapture.CaptureScreenshotAsTexture();
        System.IO.File.WriteAllBytes(ShotOut, tex.EncodeToPNG());
        Debug.Log("SHOT_SAVED " + ShotOut);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.Exit(0);
#else
        Application.Quit();
#endif
    }
    public string L(string vi, string en) { return lang >= 2 ? Tr(en) : langEN ? en : vi; }
}
