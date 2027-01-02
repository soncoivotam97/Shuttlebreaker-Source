using UnityEngine;

// Hướng dẫn tân thủ kiểu làm theo: làm đúng thao tác mới qua bước.
// Tự chạy ở trận đầu (không áp dụng online). Máy đứng yên, không tính điểm.
// Nút "?" trên HUD để tập lại.
public partial class Game
{
    int tutStep;
    int tutSeen = -1;              // -1: chưa đọc PlayerPrefs, 0: đang tập, 1: đã xong
    float tutMoved, tutOkT, tutFeedT;
    Vector3 tutPrev; bool tutHasPrev;

    bool TutActive
    {
        get
        {
            if (tutSeen < 0) tutSeen = PlayerPrefs.GetInt("tutorialDone", 0);
            return tutSeen == 0 && screen == Scr.Match && selMode != 2;
        }
    }

    void TutTick(float dt)
    {
        if (me == null) return;
        stamina = 1f; energy = 1f;          // tập thì không lo cạn
        foreach (var p in players)
            if (p.isAI) { p.moveAmt = 0f; p.aiVel = Vector3.zero; }

        if (tutOkT > 0f)                    // đang khen "Tốt lắm!"
        {
            tutOkT -= dt;
            if (tutOkT <= 0f) TutNext();
            return;
        }
        if (tutStep == 0)
        {
            if (tutHasPrev) tutMoved += Vector3.Distance(me.pos, tutPrev);
            tutPrev = me.pos; tutHasPrev = true;
            if (tutMoved >= 2.5f) tutOkT = 1f;
        }
        else if (tutStep == 1)
        {
            if (lastMyKind == "serve" && lastMyPower >= ServeMinPower) tutOkT = 1.2f;
            else if (phase == "rally" && !shuttleLive) SetupServe();
        }
        else if (tutStep == 2 || tutStep == 3)
        {
            bool ok = tutStep == 2
                ? lastMyKind == "receive" || lastMyKind == "chest" || lastMyKind == "juggle"
                : lastMyKind == "kick" || lastMyKind == "spin" || lastMyKind == "fire" ||
                  lastMyKind == "jump" || lastMyKind == "heel" || lastMyKind == "slam" ||
                  lastMyKind == "sweep" || lastMyKind == "cup" || lastMyKind == "counter";
            if (ok) tutOkT = 1.2f;
            else if (!shuttleLive && pendPlayer == null)
            {
                tutFeedT += dt;
                if (tutFeedT > 1.4f) TutFeed();
            }
        }
    }

    // Phát một quả cầu bổng, chậm tới ngay trước mặt người chơi.
    void TutFeed()
    {
        tutFeedT = 0f;
        var from = new Vector3(0f, 1.1f, -2.6f);
        var target = new Vector3(Mathf.Clamp(me.pos.x, -1.6f, 1.6f), .1f,
                                 Mathf.Clamp(me.pos.z - .35f, .8f, 3.6f));
        phase = "rally"; shuttlePos = from; curveAmt = 0f; magnusT = 0f;
        shuttleVel = SolveLaunch(from, target, 1.6f, "kick");
        shuttleLive = true; lastTouchTeam = 1; touches = 1; lastMyKind = "";
        Whistle(1, false, true); // tân thủ phát cầu: file2
    }

    void TutNext()
    {
        tutStep++; tutFeedT = 0f; lastMyKind = "";
        if (tutStep == 1) { serveTeam = 0; SetupServe(); }
    }

    void TutFinish()
    {
        tutSeen = 1;
        PlayerPrefs.SetInt("tutorialDone", 1); PlayerPrefs.Save();
        serveTeam = 0; SetupServe();        // vào trận thật, giữ nguyên tỉ số
    }

    void ReplayTutorial()
    {
        tutSeen = 0; tutStep = 0; tutMoved = 0f; tutOkT = 0f; tutHasPrev = false;
        paused = false; serveTeam = 0; SetupServe();
    }

    void DrawTutorial()
    {
        if (!TutActive) return;
        bool classic = touchMode == 0 && showButtons;
        string[] titles = {
            L("Di chuyển", "Move"), L("Giao cầu", "Serve"), L("Đỡ cầu", "Receive"),
            L("Đá qua lưới", "Kick over"), L("Hoàn thành!", "Done!") };
        string[] tasks = {
            L("Kéo ở nửa trái màn hình để chạy quanh sân", "Drag on the left to run around"),
            classic ? L("Chờ còi, giữ TÂNG cho cầu cao rồi bấm ĐÁ = PHÁT CẦU", "Wait for the whistle, hold JUGGLE high, press KICK = SERVE") : L("Chờ còi rồi vuốt lên ở nửa phải", "Wait for the whistle, then swipe up on the right"),
            classic ? L("Chạy tới cầu rồi bấm TÂNG để đỡ", "Run to the shuttle and press JUGGLE to receive")
                    : L("Chạy tới cầu rồi chạm nhanh để đỡ", "Run to the shuttle and tap to receive"),
            classic ? L("Khi cầu tới gần, bấm ĐÁ QUA", "When it is close, press KICK")
                    : L("Khi cầu tới gần, vuốt lên để đá", "When it is close, swipe up to kick"),
            L("Bạn đã sẵn sàng thi đấu", "You are ready to play") };

        string tutTitle = (tutStep < 4 ? (tutStep + 1) + "/4  " : "") + titles[tutStep];
        string tutTask = tutOkT > 0f ? L("Tốt lắm!", "Well done!") : tasks[tutStep];
        // Panel hướng dẫn trong suốt tự co theo dòng chữ dài nhất,
        // chừa chỗ nút Bỏ qua bên phải; dài quá trần thì xuống dòng.
        float w = Mathf.Max(AutoTextWidth(tutTitle, stMid, 640f),
            AutoTextWidth(tutTask, stSmall, 640f));
        w = Mathf.Min(w, Mathf.Max(260f, uiW - 240f));
        float x = uiW / 2 - w / 2;
        float taskH = WrappedTextHeight(tutTask, stSmall, w - 48f);
        float tutH = Mathf.Max(78f, 44f + taskH + 12f);
        GlassPill(new Rect(x, 90, w, tutH),
            new Color(.04f, .13f, .23f, .68f), CyanBorder);
        WrappedShadowText(new Rect(x + 24, 96, w - 48, 26), tutTitle, stMid, Yellow);
        WrappedShadowText(new Rect(x + 24, 128, w - 48, taskH), tutTask,
            stSmall, Color.white);

        if (tutStep == 4)
        {
            // Phần combo: 5 nút ĐÁ / TÂNG / XOÁY / CỨU / HERO
            string comboTitle = classic ? L("COMBO 12 CHIÊU — 5 NÚT ĐÁ/TÂNG/XOÁY/CỨU/HERO", "12-SKILL COMBOS — KICK/JUGGLE/SPIN/RESCUE/HERO") : L("VUỐT CHẠM MỘT NGÓN + NÚT HERO", "ONE-FINGER SWIPES + HERO BUTTON");
            string[] combos = classic ? new[] {
                L("Nhấp TÂNG: tâng thấp  •  giữ TÂNG: tâng cao  •  ĐÁ: đá thường",
                  "Tap JUGGLE: low  •  hold JUGGLE: high  •  KICK: normal kick"),
                L("Giao cầu TÂNG cao + ĐÁ = PHÁT  •  rally TÂNG cao + ĐÁ = MÓC",
                  "Serve: high JUGGLE + KICK = SERVE  •  rally: HOOK"),
                L("TÂNG cao + giữ ĐÁ = ĐẬP SÀN  •  TÂNG cao + XOÁY = QUÉT",
                  "High JUGGLE + hold KICK = FLOOR SMASH  •  + SPIN = SWEEP"),
                L("TÂNG cao + CỨU = CÚP  •  TÂNG thấp + XOÁY = xoáy sát lưới",
                  "High JUGGLE + RESCUE = CUP  •  low JUGGLE + SPIN = net spin"),
                L("CỨU cầu thấp, CỨU + ĐÁ = PHẢN CÔNG  •  XOÁY + ĐÁ = đá cong",
                  "RESCUE low balls, RESCUE + KICK = COUNTER  •  SPIN + KICK = curve"),
                L("HERO: ultimate riêng từng hero (Cúp Gió/Mãnh Hổ/Sao Vàng/Cứu Thần Tốc)",
                  "HERO: each hero's own ultimate") }
            : new[] {
                L("Chạm nhanh: tâng thấp/đỡ  •  giữ rồi thả: tâng cao",
                  "Tap: low juggle/receive  •  hold & release: high juggle"),
                L("Vuốt lên: đá/phát, lệch hướng chọn điểm rơi; cầu cao = MÓC",
                  "Swipe up: kick/serve toward swipe; high ball = HOOK"),
                L("Tâng cao + vuốt xuống nhanh: ĐẬP SÀN  •  vuốt ngang dài cầu cao: QUÉT",
                  "High juggle + fast swipe down: SMASH  •  long side swipe, high ball: SWEEP"),
                L("Vuốt vòng qua đầu cầu cao: CÚP  •  vuốt cong cầu thấp: XOÁY/đá cong",
                  "Curved swipe over head, high ball: CUP  •  low ball: SPIN/curve"),
                L("Vuốt xuống cầu thấp: CỨU, vuốt lên ngay: PHẢN CÔNG",
                  "Swipe down low ball: RESCUE, swipe up: COUNTER"),
                L("HERO bấm nút riêng: ultimate riêng từng hero",
                  "HERO has its own button: each hero's ultimate") };
            float cw = AutoTextWidth(comboTitle, stMid, 760f);
            foreach (var ln in combos)
                cw = Mathf.Max(cw, AutoTextWidth(ln, stSmall, 760f));
            float cx = uiW / 2 - cw / 2;
            float comboY = 90f + tutH + 10f;
            float titleH = WrappedTextHeight(comboTitle, stMid, cw - 48f);
            float linesH = 0f;
            foreach (var ln in combos)
                linesH += WrappedTextHeight(ln, stSmall, cw - 48f) + 5f;
            float comboH = 18f + titleH + 10f + linesH + 10f;
            GlassPill(new Rect(cx, comboY, cw, comboH),
                new Color(.04f, .13f, .23f, .72f), CyanBorder);
            WrappedShadowText(new Rect(cx + 24, comboY + 12, cw - 48, titleH),
                comboTitle, stMid, Yellow);
            float lineY = comboY + 18f + titleH + 10f;
            foreach (var ln in combos)
            {
                float lh = WrappedTextHeight(ln, stSmall, cw - 48f);
                WrappedShadowText(new Rect(cx + 24, lineY, cw - 48, lh),
                    ln, stSmall, Color.white);
                lineY += lh + 5f;
            }
            if (OrangeBtn(new Rect(uiW / 2 - 100,
                    Mathf.Min(UH - 62f, comboY + comboH + 12f), 200, 50),
                    L("VÀO TRẬN", "PLAY"), stBtn))
                TutFinish();
            return;
        }
        if (GhostBtn(new Rect(x + w + 12, 110, 100, 38), L("Bỏ qua", "Skip"))) TutFinish();
        if (tutOkT > 0f) return;

        // chấm sáng chỉ chỗ và hướng thao tác
        float t = Mathf.Repeat(Time.unscaledTime, 1.2f) / 1.2f;
        Vector2 c; float size = 46f;
        if (tutStep == 0) c = new Vector2(120 + 120 * t, UH - 150);
        else if (classic && tutStep == 2) { c = new Vector2(uiW - 172, UH - 56); size = 60 + 40 * t; }
        else if (classic && tutStep == 3) { c = new Vector2(uiW - 66, UH - 66); size = 60 + 40 * t; }
        else if (tutStep == 2) { c = new Vector2(uiW * .72f, UH * .62f); size = 40 + 40 * t; }
        else c = new Vector2(uiW * .72f, UH * .75f - 170 * t);
        Circle(new Rect(c.x - size / 2, c.y - size / 2, size, size), new Color(1f, .85f, .15f, .8f - .5f * t));
    }
}
