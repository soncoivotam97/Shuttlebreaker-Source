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
                  lastMyKind == "jump" || lastMyKind == "heel";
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
            classic ? L("Chờ còi rồi giữ TÂNG, bấm ĐÁ", "Wait for the whistle, hold JUGGLE, press KICK") : L("Chờ còi rồi vuốt lên ở nửa phải", "Wait for the whistle, then swipe up on the right"),
            classic ? L("Chạy tới cầu rồi bấm ĐỠ", "Run to the shuttle and press RECEIVE")
                    : L("Chạy tới cầu rồi chạm nhanh để đỡ", "Run to the shuttle and tap to receive"),
            classic ? L("Khi cầu tới gần, bấm ĐÁ QUA", "When it is close, press KICK")
                    : L("Khi cầu tới gần, vuốt lên để đá", "When it is close, swipe up to kick"),
            L("Bạn đã sẵn sàng thi đấu", "You are ready to play") };

        float w = 520, x = uiW / 2 - w / 2;
        Panel(new Rect(x, 90, w, 78), new Color(.04f, .13f, .23f, .86f));
        Text(new Rect(x, 96, w, 26), (tutStep < 4 ? (tutStep + 1) + "/4  " : "") + titles[tutStep],
            stMid, Yellow);
        Text(new Rect(x, 128, w, 30), tutOkT > 0f ? L("Tốt lắm!", "Well done!") : tasks[tutStep],
            stSmall, Color.white);

        if (tutStep == 4)
        {
            // Phần combo: 5 nút ĐÁ / TÂNG / XOÁY / CỨU / HERO
            float cw = 640, cx = uiW / 2 - cw / 2;
            Panel(new Rect(cx, 184, cw, 196), new Color(.04f, .13f, .23f, .92f));
            Text(new Rect(cx, 192, cw, 28), classic ? L("COMBO 5 NÚT", "5-BUTTON COMBOS") : L("VUỐT CHẠM MỘT NGÓN + NÚT HERO", "ONE-FINGER SWIPES + HERO BUTTON"), stMid, Yellow);
            string[] combos = classic ? new[] {
                L("Giữ TÂNG: tâng cao hơn  •  nhấp TÂNG: tâng thấp",
                  "Hold JUGGLE: higher  •  tap JUGGLE: lower"),
                L("TÂNG cao + ĐÁ = MÓC trên không",
                  "High JUGGLE + KICK = aerial HOOK"),
                L("TÂNG cao + giữ ĐÁ = ĐẬP SÀN",
                  "High JUGGLE + hold KICK = FLOOR SMASH"),
                L("TÂNG thấp + XOÁY = xoáy sát lưới",
                  "Low JUGGLE + SPIN = net spin"),
                L("CỨU + ĐÁ = phản công  •  XOÁY + ĐÁ = đá cong",
                  "RESCUE + KICK = counter  •  SPIN + KICK = curve kick") }
            : new[] {
                L("Chạm nhanh: tâng thấp/đỡ  •  giữ rồi thả: tâng cao",
                  "Tap: low juggle/receive  •  hold & release: high juggle"),
                L("Vuốt lên: đá, lệch hướng chọn điểm rơi; cầu cao = MÓC",
                  "Swipe up: kick toward swipe; high ball = HOOK"),
                L("Tâng cao + vuốt xuống nhanh: ĐẬP SÀN",
                  "High juggle + fast swipe down: FLOOR SMASH"),
                L("Vuốt cong: XOÁY  •  vuốt ngang nhanh: dash cứu",
                  "Curved swipe: SPIN  •  fast side swipe: rescue dash"),
                L("Vuốt xuống cầu thấp: CỨU, vuốt lên ngay: phản công  •  HERO bấm nút riêng",
                  "Swipe down low ball: RESCUE, swipe up: counter  •  HERO has its own button") };
            for (int i = 0; i < combos.Length; i++)
                Text(new Rect(cx + 24, 228 + i * 28, cw - 48, 26), combos[i], stSmall, Color.white);
            if (OrangeBtn(new Rect(uiW / 2 - 100, 394, 200, 50), L("VÀO TRẬN", "PLAY"), stBtn))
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
