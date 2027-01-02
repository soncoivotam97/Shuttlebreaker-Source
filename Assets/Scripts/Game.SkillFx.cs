using UnityEngine;

// Hiệu ứng kỹ năng: vệt chân, tụ lực, hạt quanh cầu và sóng xung kích.
// Chữ/cut-in manga đã bỏ; hiệu ứng bay quả cầu nằm ở Game.AnimeFx.cs.
public partial class Game
{
    Material footTrailMat;

    // Gọi sau khi đã đặt vị trí/hướng gốc: xoay cả người và bật vệt chân.
    // Gốc được đặt lại mỗi frame nên góc xoay không bị cộng dồn.
    void SkillMotion(Player p)
    {
        // Hero mới: clip Animator đã có sẵn lộn/quét/cúp thật (ultimate Hổ
        // Vàng nhào chéo 26° nằm trong clip) — không Flip chồng, không vệt
        // chân gắn xương cũ (bones=null).
        if (p.animator != null || p.bones == null || p.bones.Length <= 16) return;
        bool fire = p.clip == "fire" || p.clip == "slam" || p.clip == "ultimate",
             spin = p.clip == "spin" || p.clip == "sweep" || p.clip == "cup",
             jump = p.clip == "jump", rescue = p.clip == "rescue" || p.clip == "block" || p.clip == "counter";
        Flip(p);
        var foot = p.bones[16];
        var trail = foot.GetComponent<TrailRenderer>();
        bool on = fire || spin || jump || rescue;
        if (trail == null)
        {
            if (!on) return;
            if (footTrailMat == null) footTrailMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = SoftDot() };
            trail = foot.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = footTrailMat;
            trail.time = .22f; trail.minVertexDistance = .03f;
            trail.startWidth = .38f; trail.endWidth = 0f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (on)
        {
            // Replay quay chậm: vệt chân texture sống lâu/rộng hơn cho rõ chiêu.
            trail.time = cutStage == 2 ? .5f : .22f;
            trail.startWidth = cutStage == 2 ? .5f : .38f;
            Color c = fire ? new Color(1f, .4f, .08f) : spin ? new Color(.25f, .85f, 1f) : rescue ? new Color(.1f, .95f, .72f) : new Color(1f, .85f, .2f);
            var mat = FootMat(p);
            if (mat != null) { trail.sharedMaterial = mat; c = Color.white; } // texture đã có màu
            trail.startColor = c; trail.endColor = new Color(c.r, c.g, c.b, 0);
        }
        trail.emitting = on;
    }
}

// Tụ lực, cầu mang hiệu ứng, sóng xung kích. Tự theo dõi trạng thái trận trong LateUpdate.
public partial class Game
{
    ParticleSystem auraPs;
    LineRenderer[] waves;
    readonly Vector3[] wavePos = new Vector3[4];
    readonly float[] waveStart = { -9, -9, -9, -9 }, waveSize = new float[4];
    readonly Color[] waveCol = new Color[4];
    int waveNext;
    float chargeEmit;

    static Color SkillColor(string kind) =>
        kind == "slam" ? new Color(1f, .16f, .05f) :
        kind == "fire" || kind == "sweep" ? new Color(1f, .50f, .06f) :
        kind == "spin" || kind == "cup" ? new Color(.15f, .82f, 1f) :
        kind == "juggle" ? new Color(.35f, 1f, .55f) :
        kind == "rescue" || kind == "block" || kind == "counter" ? new Color(.08f, .92f, .70f) :
        new Color(1f, .74f, .18f);
    static bool IsSkill(string kind) => kind == "fire" || kind == "slam" || kind == "spin" || kind == "jump" ||
        kind == "kick" || kind == "juggle" || kind == "sweep" || kind == "cup" || kind == "counter";

    void BuildAura()
    {
        auraPs = new GameObject("SkillParticles").AddComponent<ParticleSystem>();
        var main = auraPs.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300; main.startSpeed = 0f;
        var em = auraPs.emission; em.enabled = false;
        var fade = auraPs.sizeOverLifetime; fade.enabled = true;
        fade.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
        auraPs.GetComponent<ParticleSystemRenderer>().sharedMaterial =
            new Material(Shader.Find("Sprites/Default")) { mainTexture = SoftDot() };
        waves = new LineRenderer[4];
        for (int i = 0; i < 4; i++) waves[i] = GaugeLine("shockwave" + i, .1f, 6);
    }

    void Spark(Vector3 pos, Vector3 vel, Color col, float size, float life)
    {
        if (auraPs == null) BuildAura();
        var e = new ParticleSystem.EmitParams
        { position = pos, velocity = vel, startColor = col, startSize = size, startLifetime = life };
        auraPs.Emit(e, 1);
    }

    void Burst(Vector3 pos, Color col, int count, float speed)
    {
        for (int i = 0; i < count; i++)
            Spark(pos, Random.onUnitSphere * Random.Range(speed * .4f, speed),
                i % 4 == 0 ? Color.white : col, Random.Range(.08f, .24f), Random.Range(.2f, .5f));
    }

    void Shockwave(Vector3 pos, Color col, float size)
    {
        if (waves == null) BuildAura();
        int i = waveNext; waveNext = (waveNext + 1) % waves.Length;
        wavePos[i] = pos; waveCol[i] = col; waveSize[i] = size; waveStart[i] = Time.unscaledTime;
    }

    void LateUpdate()
    {
        if (prefsDirty && !btnEdit && !Input.GetMouseButton(0)) { prefsDirty = false; SavePrefs(); } // trang tùy chỉnh nút: chỉ nút Lưu mới ghi
        if (screen != Scr.Match || me == null || (cutStage >= 0 && cutStage != 2))
        {
            ClearFlightFx();
            if (auraPs != null) { auraPs.Clear(); foreach (var w in waves) w.enabled = false; }
            return;
        }
        if (auraPs == null) BuildAura();
        if (cutStage == 2)
        {
            // Highlight/replay: hạt bay theo đúng chiêu đã ghi, nhịp phát hạt
            // theo thời gian quay chậm; sóng xung kích vẫn chạy realtime.
            UpdateFlightFx(Time.unscaledDeltaTime * replaySpeed);
            for (int i = 0; i < waves.Length; i++)
            {
                float t = (Time.unscaledTime - waveStart[i]) / .35f;
                if (t >= 1f) { waves[i].enabled = false; continue; }
                var c = waveCol[i]; c.a = 1f - t;
                waves[i].widthMultiplier = .16f * (1f - t) + .02f;
                Arc(waves[i], wavePos[i], .15f + waveSize[i] * Mathf.Sqrt(t), 0f, 360f, c);
            }
            return;
        }
        float dt = Time.deltaTime;

        // 1. tụ lực: hạt bị hút xoáy vào người khi đang giữ nút chiêu
        if (aiming && IsSkill(chargeKind))
        {
            Color col = SkillColor(chargeKind);
            float power = Mathf.Clamp01(chargeT / .75f);
            chargeEmit += dt * (30f + 70f * power);
            for (; chargeEmit >= 1f; chargeEmit--)
            {
                float a = Random.value * Mathf.PI * 2f;
                var off = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Random.Range(.5f, 1f);
                var vel = -off * 2.2f + Vector3.Cross(Vector3.up, off) * 2f + Vector3.up * Random.Range(.8f, 2f);
                Spark(me.pos + off + Vector3.up * .08f, vel, col, .07f + .1f * power, .4f);
            }
        }

        // 2. hạt bay theo quả cầu, riêng từng kiểu đá/ultimate
        UpdateFlightFx(dt);

        // ultimate animation: bóng mờ Cúp Gió, vùng sao Anh Bảy, vòng cứu heroType 3
        if (heroBuffT > 0 && HeroTypeOf(selChar) == 0)
        {
            ghostEmit += dt * 18f;
            for (; ghostEmit >= 1f; ghostEmit--)
            { ghostPos[ghostNext] = me.pos; ghostT[ghostNext] = Time.unscaledTime; ghostNext = (ghostNext + 1) % ghostPos.Length;
              Spark(me.pos + Vector3.up * .7f, -me.moveVec, new Color(.3f,.9f,1f), .32f, .45f); }
        }
        if (fireZoneT > 0)
        {
            // vùng sao vàng cắm sàn: sóng + tia sao vàng/đỏ tại điểm rơi
            Shockwave(new Vector3(fireZonePos.x,.08f,fireZonePos.z), new Color(1f,.72f,.10f), 1.15f);
            for (int i=0;i<3;i++) Spark(fireZonePos + new Vector3(Random.Range(-1f,1f),.1f,Random.Range(-1f,1f)), Vector3.up*Random.Range(.8f,1.8f), i == 0 ? new Color(1f,.16f,.04f) : new Color(1f,.80f,.10f), .18f, .5f);
        }
        if (rescueRingT > 0)
        {
            Shockwave(new Vector3(me.pos.x,.08f,me.pos.z), new Color(.3f,1f,.75f), 1.35f);
            Spark(me.pos + Vector3.up*.5f, Vector3.up*.6f, new Color(.3f,1f,.75f), .16f, .4f);
        }
        if (heroBuffT > 0 && HeroTypeOf(selChar) == 1)
            Spark(me.pos + Vector3.up * .8f, Vector3.up, new Color(1f,.72f,.08f), .22f, .4f); // Hổ Vàng: tia vàng

        for (int i = 0; i < waves.Length; i++)
        {
            float t = (Time.unscaledTime - waveStart[i]) / .35f;
            if (t >= 1f) { waves[i].enabled = false; continue; }
            var c = waveCol[i]; c.a = 1f - t;
            waves[i].widthMultiplier = .16f * (1f - t) + .02f;
            Arc(waves[i], wavePos[i], .15f + waveSize[i] * Mathf.Sqrt(t), 0f, 360f, c);
        }
    }
}

public partial class Game
{
    float dragX = -1f;
    bool prefsDirty;   // thanh trượt: chỉ ghi đĩa khi đã thả tay

    void DragShowcase()
    {
        bool down = screen == Scr.Select && Input.touchCount < 2 && Input.GetMouseButton(0) &&
            Input.mousePosition.x < Screen.width * .6f;
        if (!down) { dragX = -1f; return; }   // thả tay: trượt theo đà rồi dừng
        float x = Input.mousePosition.x;
        if (dragX >= 0f)
        {
            // Update cộng showcaseVel * dt ngay sau đó, nên góc xoay bám đúng ngón tay
            showcaseVel = -(x - dragX) / Screen.width * 540f / Mathf.Clamp(Time.deltaTime, .001f, .05f);
        }
        dragX = x;
    }
}

public partial class Game
{
    // Mỗi kỹ năng một kiểu lộn. Mốc 0.2s là lúc chân chạm cầu.
    void Flip(Player p)
    {
        if (p.clip == "" || p.clipDur <= 0f) return;
        float t = p.clipT;
        var tr = p.root.transform;
        Vector3 axis; float angle, lift, end;
        switch (p.clip)
        {
            case "fire":    // móc lộn ngược: chạm cầu khi người đang chổng ngược
                end = .6f; axis = -tr.right; lift = .45f;
                angle = t < .2f ? Mathf.SmoothStep(0, 160, (t - .04f) / .16f)
                                : Mathf.SmoothStep(160, 360, (t - .2f) / (end - .2f));
                break;
            case "jump":    // lộn nghiêng quét chân
                end = .55f; axis = tr.forward; lift = .35f;
                angle = Mathf.SmoothStep(0, 360, (t - .05f) / (end - .05f));
                break;
            case "spin":    // bật lên xoay hai vòng, người hơi nghiêng
                end = .65f; axis = (Vector3.up + tr.forward * .25f).normalized; lift = .22f;
                angle = Mathf.SmoothStep(0, 720, (t - .06f) / (end - .06f));
                break;
            case "sweep":   // quét ngang: xoay người một vòng quét chân
                end = .60f; axis = (Vector3.up + tr.forward * .35f).normalized; lift = .28f;
                angle = Mathf.SmoothStep(0, 360, (t - .05f) / (end - .05f));
                break;
            case "cup":     // cúp cầu: ngả người vòng qua đầu nhẹ
                end = .65f; axis = -tr.right; lift = .18f;
                angle = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / end)) * 38f; // ngả ra sau rồi hồi
                break;
            case "counter": // phản công: bật dậy đá trả nhanh
                end = .55f; axis = tr.right; lift = .20f;
                angle = Mathf.SmoothStep(0, 360, t / end);
                break;
            case "slam": case "ultimate": // đập sàn/ultimate model cũ: như móc lộn ngược
                end = .6f; axis = -tr.right; lift = .45f;
                angle = t < .2f ? Mathf.SmoothStep(0, 160, (t - .04f) / .16f)
                                : Mathf.SmoothStep(160, 360, (t - .2f) / (end - .2f));
                break;
            case "rescue":  // lộn nhào về trước để cứu cầu
                end = p.clipDur; axis = tr.right; lift = .1f;
                angle = Mathf.SmoothStep(0, 360, t / end);
                break;
            case "block":   // xoay người chắn lưới
                end = p.clipDur; axis = Vector3.up; lift = .1f;
                angle = Mathf.SmoothStep(0, 360, t / end);
                break;
            default: return;
        }
        if (t >= end) return;
        tr.position += Vector3.up * (lift * Mathf.Sin(Mathf.PI * t / end));
        Vector3 pivot = tr.TransformPoint(new Vector3(0, .5f, 0));
        tr.RotateAround(pivot, axis, angle);
    }
}

// Nhân vật tâng cầu ở màn chính và màn chọn nhân vật.
public partial class Game
{
    const float JuggleLoop = 1.05f, JuggleContact = .24f;
    Vector3 showcaseFoot = new Vector3(-.1f, .25f, .25f); // toạ độ theo nhân vật, để xoay cùng người
    float juggleLast;

    bool juggleLeft, juggleNextLeft; // chân nhịp này / chân đón cầu nhịp sau

    void ShowcaseJuggle(float dt)
    {
        if (showcase == null || showcaseBones == null || shuttleGo == null) return;
        float u = Mathf.Repeat(time, JuggleLoop);
        if (u < juggleLast) juggleLeft = juggleNextLeft; // sang nhịp mới

        var pose = SampleClip(juggleLeft ? "juggleL" : "juggle", u);
        pose = Pose.Lerp(P(), pose, Mathf.Clamp01(u / .12f)); // đổi chân không bị giật
        ApplyPose(new Player { bones = showcaseBones, pose = pose,
            pos = showcase.transform.position }, dt);

        // đúng lúc chạm: ghi chỗ bàn chân và bốc thăm chân kế tiếp
        if (juggleLast < JuggleContact && u >= JuggleContact)
        {
            showcaseFoot = showcase.transform.InverseTransformPoint(
                showcaseBones[juggleLeft ? 13 : 16].position + Vector3.up * .06f);
            juggleNextLeft = UnityEngine.Random.value < .5f;
        }
        juggleLast = u;

        float s = Mathf.Repeat(u - JuggleContact, JuggleLoop) / JuggleLoop; // 0 = rời chân
        // cầu bay từ chân vừa đá sang chân sắp đón
        Vector3 landing = showcaseFoot;
        if (u >= JuggleContact) juggleFromLeft = juggleLeft;
        bool toLeft = u >= JuggleContact ? juggleNextLeft : juggleLeft;
        bool fromLeft = juggleFromLeft;
        if (fromLeft != toLeft) landing.x = -landing.x;
        Vector3 foot = Vector3.Lerp(showcase.transform.TransformPoint(showcaseFoot),
            showcase.transform.TransformPoint(landing), s);
        // đẩy quỹ đạo ra trước mặt để cầu không xuyên qua thân/đầu (đầu chibi to)
        const float Clearance = .55f; // còn chạm model thì tăng số này
        Vector3 fwd = showcase.transform.forward;
        float ahead = Vector3.Dot(foot - showcase.transform.position, fwd);
        float away = Mathf.SmoothStep(0f, 1f, Mathf.Min(s, 1f - s) / .12f); // 0 ngay lúc chạm chân
        foot += fwd * (Mathf.Max(0f, Clearance - ahead) * away);
        shuttleGo.SetActive(true);
        shuttleGo.transform.localScale = Vector3.one * ShuttleSize;
        shuttleGo.transform.position = foot + Vector3.up * (4f * .85f * s * (1f - s));
        shuttleGo.transform.rotation = Quaternion.Euler(
            Mathf.Sin(s * Mathf.PI * 2f) * 18f, time * 90f, 0f);
    }
    bool juggleFromLeft;
}

// Màn chọn nhân vật: đưa nhân vật vào giữa vùng trống, zoom bằng 2 ngón / con lăn.
public partial class Game
{
    float selZoom = 1f, pinchLast = -1f;

    void SelectCamera(ref Vector3 eye, ref Vector3 look)
    {
        if (Input.touchCount >= 2)
        {
            float d = Vector2.Distance(Input.GetTouch(0).position, Input.GetTouch(1).position);
            if (pinchLast > 0f) selZoom *= 1f + (d - pinchLast) / Screen.height * 1.6f;
            pinchLast = d;
        }
        else pinchLast = -1f;
        selZoom = Mathf.Clamp(selZoom * (1f + Input.mouseScrollDelta.y * .08f), .85f, 2.2f);

        eye = look + (eye - look) / selZoom;
        // bảng thông tin che bên phải: dịch camera để nhân vật nằm giữa phần còn lại
        float panel = Mathf.Min(440f, uiW * .365f) + 18f;
        float viewH = 2f * Vector3.Distance(eye, look) * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
        var shift = new Vector3(-(panel * .5f / UH) * viewH, 0f, 0f);
        eye += shift; look += shift;
    }
}
