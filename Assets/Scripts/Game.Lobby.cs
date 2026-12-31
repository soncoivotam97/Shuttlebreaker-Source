using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

// Sảnh kiểu TFT: nhân vật đứng trên sân, chủ phòng chọn chế độ/map/cầu, ai cũng tự chọn nhân vật.
public partial class Game
{
    readonly GameObject[] lobbyModels = new GameObject[4];
    readonly int[] lobbyChars = new int[4];
    readonly Dictionary<string, Texture2D> lobbyAvatars = new Dictionary<string, Texture2D>();
    static readonly float[] LobbyX = { .65f, -.65f, 1.95f, -1.95f };
    bool lobbyRunning;

    void OpenSolo()
    {
        OpenOnline(); netHost = true; mySeat = 0; netCode = "";
        seats.Add(new Seat { id = netId, ch = selChar, name = playerName, av = googleAvatarUrl });
        while (seats.Count < (netDoubles ? 4 : 2)) AddBot();
    }

    IEnumerator LobbyModels()
    {
        lobbyRunning = true;
        while (screen == Scr.Online)
        {
            for (int i = 0; i < 4; i++)
            {
                int want = i < seats.Count && i < (netDoubles ? 4 : 2) && !SeatEmpty(seats[i]) ? seats[i].ch : -1;
                if (lobbyModels[i] != null && lobbyChars[i] == want) continue;
                if (lobbyModels[i] != null) Destroy(lobbyModels[i]);
                lobbyModels[i] = null;
                if (want < 0) continue;
                lobbyModels[i] = Glb.BuildCharacter("char" + want, CharTex(want, i == mySeat ? selOutfit : 0), 1.18f, false, out _);
                lobbyModels[i].transform.position = new Vector3(LobbyX[i], 0, 2.7f);
                lobbyChars[i] = want;
            }
            yield return null;
        }
        for (int i = 0; i < 4; i++) { if (lobbyModels[i] != null) Destroy(lobbyModels[i]); lobbyModels[i] = null; }
        lobbyRunning = false;
    }

    IEnumerator LoadLobbyAvatar(string url)
    {
        lobbyAvatars[url] = null;
        using (var req = UnityWebRequest.Get(url))
        {
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
            { var t = new Texture2D(2, 2); if (t.LoadImage(req.downloadHandler.data)) lobbyAvatars[url] = t; }
        }
    }

    // Bệ tròn phát sáng dưới ghế như demo; ghế trống thêm dấu + bay trên
    // bệ, nhấp nhẹ. Trả vùng bấm (bệ + dấu +) để host thêm bot.
    Rect DrawSeatPad(float cx, float footY, bool empty)
    {
        float pulse = .5f + .5f * Mathf.Sin(Time.realtimeSinceStartup * 2.6f);
        var pad = new Rect(cx - 59, footY - 8, 118, 36);
        Circle(new Rect(pad.x - 8, pad.y - 5, pad.width + 16, pad.height + 10),
            new Color(.25f, .75f, 1f, empty ? .30f + .18f * pulse : .22f));
        Circle(pad, new Color(.05f, .22f, .48f, .92f));
        Circle(new Rect(pad.x + 7, pad.y + 4, pad.width - 14, pad.height - 9),
            new Color(.16f, .55f, .95f, .85f));
        Circle(new Rect(pad.x + 16, pad.y + 7, pad.width - 32, pad.height - 15),
            new Color(.65f, .92f, 1f, empty ? .55f + .30f * pulse : .45f));
        if (empty)
        {
            float bob = Mathf.Sin(Time.realtimeSinceStartup * 2.6f) * 3f;
            ShadowText(new Rect(cx - 30, footY - 66 + bob, 60, 52), "+",
                St(stBig, 46), new Color(.75f, .97f, 1f, .92f));
            return new Rect(cx - 59, footY - 68, 118, 96);
        }
        return pad;
    }

    bool RedBtn(Rect r, string label) => GradBtn(r, label,
        new Color(1f, .45f, .40f), new Color(.85f, .18f, .16f),
        new Color(.50f, .08f, .08f), St(stBtn, 16));

    // Bấm ✕ ghế khách lần đầu chỉ mở xác nhận, tránh đá nhầm
    void AskKickGuest(int i)
    {
        kickConfirmId = seats[i].id;
        kickConfirmName = string.IsNullOrEmpty(seats[i].name)
            ? L("Người chơi", "Player") : seats[i].name;
        kickConfirmUntil = Time.realtimeSinceStartup + 6f;
    }

    void DrawKickConfirm()
    {
        if (kickConfirmId == "") return;
        if (!netHost || netStarted || Time.realtimeSinceStartup > kickConfirmUntil ||
            seats.FindIndex(x => x.id == kickConfirmId) < 1)
        { kickConfirmId = ""; return; }
        var r = new Rect(uiW / 2 - 190, UH / 2 - 74, 380, 148);
        Panel(new Rect(r.x, r.y + 6, r.width, r.height), new Color(0, .10f, .22f, .45f));
        Panel(r, new Color(.04f, .16f, .34f, .96f));
        ShadowText(new Rect(r.x + 16, r.y + 14, r.width - 32, 56),
            L("Đá ", "Remove ") + kickConfirmName + L(" khỏi phòng?", " from the room?"),
            St(stMid, 19), Color.white);
        if (RedBtn(new Rect(r.x + 36, r.y + 84, 140, 44), L("ĐÁ", "REMOVE")))
        {
            int i = seats.FindIndex(x => x.id == kickConfirmId);
            if (i >= 1) KickGuest(i); else kickConfirmId = "";
        }
        if (BlueBtn(new Rect(r.x + r.width - 176, r.y + 84, 140, 44),
                L("HỦY", "CANCEL"), St(stBtn, 16)))
            kickConfirmId = "";
    }

    void DrawOnlineOld()
    {
        TopBar(false);
        bool solo = netHost && netCode == "";
        int max = netDoubles ? 4 : 2;
        ShadowText(new Rect(uiW / 2 - 250, 12, 500, 40), solo ? "CHƠI ĐƠN" : "MÃ PHÒNG: " + netCode, stBig, Color.white);
        if (!solo && !netHost) ShadowText(new Rect(uiW / 2 - 250, 48, 500, 26), netStatus, St(stSmall, 15), Color.white);

        // tên + avatar trên đầu từng nhân vật
        var view = Camera.main;
        for (int i = 0; i < seats.Count && i < max && view != null; i++)
        {
            if (SeatEmpty(seats[i])) continue;
            var sp = view.WorldToScreenPoint(new Vector3(LobbyX[i], 1.55f, 2.7f));
            var r = new Rect(sp.x / Screen.width * uiW - 70, (1 - sp.y / Screen.height) * UH - 34 - (i / 2) * 36, 140, 32);
            Pill(r, Color.white);
            string av = seats[i].av;
            if (!string.IsNullOrEmpty(av))
            {
                Texture2D tex;
                if (!lobbyAvatars.TryGetValue(av, out tex)) StartCoroutine(LoadLobbyAvatar(av));
                else if (tex != null) GUI.DrawTexture(new Rect(r.x + 4, r.y + 3, 26, 26), tex);
            }
            Text(new Rect(r.x + 30, r.y, 108, 32), seats[i].bot ? "BOT" : (i == 0 ? "★ " : "") + seats[i].name, St(stMid, 14), Navy);
        }

        // bệ ghế: trống có dấu +, host bấm bệ để thêm bot đúng ghế đó;
        // ghế bot ✕ đá bot, ghế khách ✕ đá khách (có xác nhận)
        for (int i = 1; i < max && view != null; i++)
        {
            var sp = view.WorldToScreenPoint(new Vector3(LobbyX[i], .15f, 2.7f));
            float cx = sp.x / Screen.width * uiW, y = Mathf.Min((1 - sp.y / Screen.height) * UH, 382);
            bool empty = i >= seats.Count || SeatEmpty(seats[i]);
            var padHit = DrawSeatPad(cx, y, empty);
            if (!netHost) continue;
            if (empty)
            {
                if (GUI.Button(padHit, "", stInvisible)) AddBotAt(i);
            }
            else if (seats[i].bot)
            {
                int step = 0;
                if (BlueBtn(new Rect(cx - 42, y + 34, 40, 32), "<", St(stBtn, 20))) step = -1;
                if (BlueBtn(new Rect(cx + 2, y + 34, 40, 32), ">", St(stBtn, 20))) step = 1;
                if (BlueBtn(new Rect(cx - 20, y - 36, 40, 32), "✕", St(stBtn, 16))) KickBot(i);
                if (step != 0) { seats[i].ch = (seats[i].ch + step + Chars.Length) % Chars.Length; netHelloT = 0f; }
            }
            else if (RedBtn(new Rect(cx - 20, y - 36, 40, 32), "✕")) AskKickGuest(i);
        }

        // đấu đơn: hàng chip chọn nhân vật cho bot đối thủ (ghế 1), nhân vật
        // của mình chọn ở menu NHÂN VẬT; online: ai cũng tự chọn cho mình
        bool pickBot = solo && seats.Count > 1 && seats[1].bot;
        int curChar = pickBot ? seats[1].ch : selChar;
        float w = 660, x = uiW / 2 - w / 2;
        WhitePanel(new Rect(x - 12, 418, w + 24, 154));
        for (int i = 0; i < Chars.Length; i++)
            if (Chip(new Rect(x + i * (w / Chars.Length), 424, w / Chars.Length - 6, 40), Chars[i].name, i == curChar, St(stBtn, 11)))
            {
                if (pickBot)
                {
                    seats[1].ch = i;
                    Toast(L("Bot đối thủ: ", "Opponent bot: ") + Chars[i].name);
                }
                else
                {
                    selChar = i; PlayerPrefs.SetInt("char", i);
                    if (netHost && seats.Count > 0) seats[0].ch = i;
                }
                netHelloT = 0f;
            }

        if (netHost)
        {
            if (Chip(new Rect(x, 472, 80, 40), "1 VS 1", !netDoubles)) SetDoubles(false);
            if (Chip(new Rect(x + 86, 472, 80, 40), "2 VS 2", netDoubles)) SetDoubles(true);
            if (BlueBtn(new Rect(x + 176, 472, 116, 40), DiffNames[selDiff] + " ›", St(stBtn, 15))) { selDiff = (selDiff + 1) % DiffNames.Length; SavePrefs(); netHelloT = 0f; }
            if (BlueBtn(new Rect(x + 298, 472, 116, 40), World.Themes[selMap].name + " ›", St(stBtn, 15)))
            {
                selMap = (selMap + 1) % World.Themes.Length; RebuildMap(); SavePrefs(); netHelloT = 0f;
                Toast(L("Bản đồ: ", "Map: ") + World.Themes[selMap].name);
            }
            if (BlueBtn(new Rect(x + 420, 472, 116, 40), ShuttleNames[selShuttle] + " ›", St(stBtn, 13))) { selShuttle = (selShuttle + 1) % ShuttleNames.Length; SavePrefs(); netHelloT = 0f; }
            if (BlueBtn(new Rect(x + 542, 472, 118, 40), "Chạm " + (maxTouches == 0 ? "∞" : maxTouches.ToString()) + " ›", St(stBtn, 15)))
            { maxTouches = maxTouches == 3 ? 5 : maxTouches == 5 || maxTouches == 6 ? 0 : 3; SavePrefs(); netHelloT = 0f; }
        }
        else Text(new Rect(x, 472, w, 40), (netDoubles ? "2 VS 2" : "1 VS 1") + " · " + DiffNames[selDiff] + " · " + World.Themes[selMap].name + " · " + ShuttleNames[selShuttle], St(stMid, 16), Navy);

        if (GhostBtn(new Rect(x, 520, 150, 46), "‹ Thoát")) { LeaveOnline(); screen = Scr.Menu; }
        string last = PlayerPrefs.GetString("lastRoom", "");
        if (last != "" && last != netCode && OrangeBtn(new Rect(12, UH - 62, 210, 46), "VÀO LẠI TRẬN " + last, St(stBtn, 17), "play"))
        { netJoinCode = last; NetJoinRoom(); }
        if (netHost)
        {
            if (OrangeBtn(new Rect(x + 450, 520, 210, 46), "BẮT ĐẦU", St(stBtn, 24), "play"))
            {
                FillSeatsWithBots();
                StartLobby();
            }
            if (!solo)
            {
                netJoinCode = GUI.TextField(new Rect(x + 180, 524, 160, 38), netJoinCode.ToUpperInvariant(), 6,
                    new GUIStyle(GUI.skin.textField) { fontSize = 24, alignment = TextAnchor.MiddleCenter });
                if (BlueBtn(new Rect(x + 346, 524, 90, 38), "VÀO", St(stBtn, 18))) NetJoinRoom();
                // rủ bạn bè ngay trong sảnh
                for (int i = 0; i < friends.Count && i < 5; i++)
                    if (BlueBtn(new Rect(12, 90 + i * 52, 180, 44), "+ " + friends[i].name, St(stBtn, 14))) Invite(friends[i]);
            }
        }
        DrawKickConfirm();
    }

    // ===== Lobby hợp nhất V2 (concept Noel) =====
    // Bấm CHƠI ở menu là vào phòng luôn (host). Thêm/đá bot trong phòng,
    // người thật vào thì thành online; chỉ mình + bot thì BẮT ĐẦU chơi
    // offline với bot (StartLobby lo phần đó, mất mạng cũng không kẹt).
    // Nền Noel vẽ hai dải trái/phải + dải trên để nhân vật 3D giữa sân
    // vẫn thấy được (IMGUI vẽ đè lên cảnh 3D). Thiếu asset -> lobby cũ.
    bool lobbyPickBotChar; // thẻ nhân vật đang chọn cho bot đối thủ hay cho mình
    static readonly string[] DiffNamesEn = { "Easy", "Normal", "Hard" };

    void DrawOnline()
    {
        UpdateMenuBg(); // nền ngẫu nhiên dùng chung với menu, đổi đồng bộ
        var startTex = MenuTex(langEN ? "btn_start" : "btn_batdau");
        var panelMode = MenuTex("panel_mode_notext");
        if (menuBgCur == null || startTex == null || panelMode == null) { DrawOnlineOld(); return; }
        int max = MaxSeats;
        if (!string.IsNullOrEmpty(firebaseUid) && !friendsBusy && Time.unscaledTime > friendsNext)
        { friendsNext = Time.unscaledTime + 8f; StartCoroutine(SyncFriends()); }
        if (!netHost || seats.Count <= 1 || !seats[1].bot) lobbyPickBotChar = false;

        // nền: dải trái/phải/trên, giữa để trống cho sân + nhân vật 3D
        float sideW = 264;
        DrawMenuBgStrips(sideW);

        // quay lại + logo
        var backTex = MenuTex("icon_back");
        if (backTex != null)
        {
            if (ImgBtn(new Rect(10, 8, 54, 54), backTex)) { LeaveOnline(); screen = Scr.Menu; return; }
        }
        else if (GhostBtn(new Rect(10, 10, 90, 44), "‹ " + L("Thoát", "Exit"))) { LeaveOnline(); screen = Scr.Menu; return; }
        var logo = MenuTex("logo_shuttlebreaker");
        if (logo != null)
        {
            float lw = 330, lh = lw * logo.height / logo.width;
            GUI.DrawTexture(new Rect(uiW / 2 - lw / 2, 0, lw, lh), logo);
        }
        else Logo(uiW / 2, 0, .6f);
        if (!netHost && netStatus != "")
            ShadowText(new Rect(uiW / 2 - 300, 92, 600, 26), netStatus, St(stMid, 16), Color.white);

        DrawLobbySeats(max);
        DrawLobbyLeft(panelMode, max);
        DrawLobbyRight(startTex, max);
        DrawLobbyCharCards();
        DrawKickConfirm();
    }

    // Tên/avatar trên đầu nhân vật 3D + bệ ghế phát sáng như demo:
    // ghế trống bệ + dấu + (host bấm để thêm bot đúng ghế đó, khách
    // chỉ nhìn), ghế bot ✕ đá bot + mũi tên đổi nhân vật, ghế khách
    // ✕ đỏ đá khách có xác nhận (chỉ host thấy nút).
    void DrawLobbySeats(int max)
    {
        var view = Camera.main;
        if (view == null) return;
        for (int i = 0; i < max; i++)
        {
            var sp = view.WorldToScreenPoint(new Vector3(LobbyX[i], 1.55f, 2.7f));
            float cx = sp.x / Screen.width * uiW;
            float topY = (1 - sp.y / Screen.height) * UH - 34 - (i / 2) * 36;
            var sp2 = view.WorldToScreenPoint(new Vector3(LobbyX[i], .15f, 2.7f));
            float bx = sp2.x / Screen.width * uiW;
            float by = Mathf.Min((1 - sp2.y / Screen.height) * UH, 404);
            bool empty = i >= seats.Count || SeatEmpty(seats[i]);
            var padHit = DrawSeatPad(bx, by, empty);
            if (empty)
            {
                ShadowText(new Rect(cx - 70, topY, 140, 32), L("Ghế trống", "Empty seat"),
                    St(stMid, 15), new Color(1, 1, 1, .85f));
                if (netHost && GUI.Button(padHit, "", stInvisible)) AddBotAt(i);
                continue;
            }
            var r = new Rect(cx - 70, topY, 140, 32);
            Pill(r, new Color(.04f, .16f, .34f, .88f));
            string av = seats[i].av;
            var avR = new Rect(r.x + 4, r.y + 3, 26, 26);
            if (seats[i].bot)
            {
                var botAv = MenuTex("avatar_char" + Mathf.Clamp(seats[i].ch, 0, 3));
                if (botAv != null) GUI.DrawTexture(avR, botAv);
            }
            else if (!string.IsNullOrEmpty(av))
            {
                Texture2D tex;
                if (!lobbyAvatars.TryGetValue(av, out tex)) StartCoroutine(LoadLobbyAvatar(av));
                else if (tex != null) GUI.DrawTexture(avR, tex);
            }
            string label = seats[i].bot ? "BOT" : (i == 0 ? "★ " : "") + seats[i].name;
            ShadowText(new Rect(r.x + 30, r.y, 108, 32), label, St(stMid, 14), Color.white);
            if (!netHost || i == 0) continue;
            if (seats[i].bot)
            {
                int step = 0;
                if (BlueBtn(new Rect(bx - 64, by + 34, 38, 32), "<", St(stBtn, 20))) step = -1;
                if (BlueBtn(new Rect(bx - 22, by + 34, 38, 32), ">", St(stBtn, 20))) step = 1;
                if (step != 0) { seats[i].ch = (seats[i].ch + step + Chars.Length) % Chars.Length; netHelloT = 0f; }
                if (BlueBtn(new Rect(bx + 20, by + 34, 38, 32), "✕", St(stBtn, 16))) KickBot(i);
            }
            else if (RedBtn(new Rect(bx - 19, by + 34, 38, 32), "✕")) AskKickGuest(i);
        }
    }

    // Panel trái: chế độ, độ khó bot, thêm bot, map, cầu/chạm
    void DrawLobbyLeft(Texture2D panelMode, int max)
    {
        float px = 8, py = 68, pw = 248, ph = UH - py - 8;
        GUI.DrawTexture(new Rect(px, py, pw, ph), panelMode, ScaleMode.StretchToFill, true);
        ShadowText(new Rect(px, py + 12, pw, 32), L("CHỌN CHẾ ĐỘ", "SELECT MODE"),
            St(stBig, 21), Color.white);
        var modeSel = MenuTex("btn_mode_selected");
        var modeNor = MenuTex("btn_mode_normal");
        float y = py + 52;
        bool m1 = modeSel != null && modeNor != null
            ? ImgBtn(new Rect(px + 18, y, pw - 36, 62), netDoubles ? modeNor : modeSel, "1 VS 1", 30)
            : Chip(new Rect(px + 18, y, pw - 36, 52), "1 VS 1", !netDoubles);
        if (m1 && netHost && !SetDoubles(false))
            Toast(L("Có người thật ở ghế 2v2, chưa về 1v1 được", "Real players in 2v2 seats"));
        y += 68;
        bool m2 = modeSel != null && modeNor != null
            ? ImgBtn(new Rect(px + 18, y, pw - 36, 62), netDoubles ? modeSel : modeNor, "2 VS 2", 30)
            : Chip(new Rect(px + 18, y, pw - 36, 52), "2 VS 2", netDoubles);
        if (m2 && netHost) SetDoubles(true);
        y += 72;
        ShadowText(new Rect(px, y, pw, 26), L("ĐỘ KHÓ BOT", "BOT DIFFICULTY"),
            St(stMid, 16), Yellow);
        y += 28;
        var diffSel = MenuTex("btn_difficulty_selected");
        var diffNor = MenuTex("btn_difficulty_normal");
        for (int d = 0; d < 3; d++)
        {
            var dr = new Rect(px + 14 + d * ((pw - 28) / 3f), y, (pw - 28) / 3f - 5, 44);
            string dn = langEN ? DiffNamesEn[d] : DiffNames[d].ToUpperInvariant();
            bool hit = diffSel != null && diffNor != null
                ? ImgBtn(dr, d == selDiff ? diffSel : diffNor, dn, 15)
                : Chip(dr, dn, d == selDiff, St(stBtn, 14));
            if (hit && netHost) { selDiff = d; SavePrefs(); netHelloT = 0f; }
        }
        y += 52;
        var addTex = MenuTex("btn_addbot");
        var addR = new Rect(px + 18, y, pw - 36, 52);
        bool canAdd = netHost && HasEmptySeat;
        if (!canAdd) GUI.color = new Color(1, 1, 1, .45f);
        bool addHit = addTex != null
            ? ImgBtn(addR, addTex, L("THÊM BOT", "ADD BOT"), 20)
            : BlueBtn(addR, "+ " + L("THÊM BOT", "ADD BOT"), St(stBtn, 18));
        GUI.color = Color.white;
        if (addHit && canAdd) AddBot();
        y += 60;
        ShadowText(new Rect(px, y, pw, 26), L("CHỌN MAP", "SELECT MAP"),
            St(stMid, 16), Yellow);
        y += 28;
        var mapR = new Rect(px + 22, y, pw - 44, 76);
        var thumb = MapThumb(selMap);
        if (thumb != null) GUI.DrawTexture(mapR, thumb, ScaleMode.ScaleAndCrop);
        else Panel(mapR, World.Themes[selMap].grass);
        var frameMap = MenuTex("frame_map");
        if (frameMap != null)
            GUI.DrawTexture(new Rect(mapR.x - 8, mapR.y - 8, mapR.width + 16, mapR.height + 16),
                frameMap, ScaleMode.StretchToFill, true);
        ShadowText(new Rect(mapR.x, mapR.yMax - 26, mapR.width, 24),
            World.Themes[selMap].name, St(stMid, 16), Color.white);
        if (netHost)
        {
            if (BlueBtn(new Rect(px + 2, y + 20, 34, 38), "<", St(stBtn, 20)))
            { selMap = (selMap + World.Themes.Length - 1) % World.Themes.Length; RebuildMap(); SavePrefs(); netHelloT = 0f; }
            if (BlueBtn(new Rect(px + pw - 36, y + 20, 34, 38), ">", St(stBtn, 20)))
            { selMap = (selMap + 1) % World.Themes.Length; RebuildMap(); SavePrefs(); netHelloT = 0f; }
        }
        y += 88;
        // cầu + số chạm: giữ chức năng lobby cũ, nút nhỏ cuối panel
        var half = (pw - 40) / 2f;
        if (BlueBtn(new Rect(px + 16, y, half, 38), ShuttleNames[selShuttle] + " ›", St(stBtn, 13)) && netHost)
        { selShuttle = (selShuttle + 1) % ShuttleNames.Length; SavePrefs(); netHelloT = 0f; }
        if (BlueBtn(new Rect(px + 24 + half, y, half, 38),
                L("Chạm ", "Touches ") + (maxTouches == 0 ? "∞" : maxTouches.ToString()) + " ›", St(stBtn, 14)) && netHost)
        { maxTouches = maxTouches == 3 ? 5 : maxTouches == 5 || maxTouches == 6 ? 0 : 3; SavePrefs(); netHelloT = 0f; }
        if (!netHost)
            ShadowText(new Rect(px + 10, y + 42, pw - 20, 24),
                L("Chủ phòng chọn chế độ/map", "Host picks mode/map"), St(stSmall, 13),
                new Color(1, 1, 1, .85f));
    }

    // Cột phải: mã phòng, nhập mã, bạn bè, nút BẮT ĐẦU
    void DrawLobbyRight(Texture2D startTex, int max)
    {
        float pw = 250, px = uiW - pw - 8, y = 64;
        var barTex = MenuTex("bar_roomcode");
        var barR = new Rect(px, y, pw, 58);
        if (barTex != null) GUI.DrawTexture(barR, barTex, ScaleMode.StretchToFill, true);
        else Pill(barR, new Color(.04f, .16f, .34f, .9f));
        ShadowText(new Rect(px + 14, y + 4, 92, 50), L("MÃ PHÒNG", "ROOM"),
            St(stMid, 15, align: TextAnchor.MiddleLeft), Yellow);
        ShadowText(new Rect(px + 96, y + 2, 104, 54),
            netCode == "" ? "------" : netCode, St(stBig, 26), Color.white);
        var copyTex = MenuTex("icon_copy");
        if (copyTex != null && netCode != "" &&
            ImgBtn(new Rect(px + pw - 50, y + 7, 44, 44), copyTex))
        { GUIUtility.systemCopyBuffer = netCode; Toast(L("Đã sao chép mã phòng", "Room code copied")); }
        y += 64;
        netJoinCode = GUI.TextField(new Rect(px, y, pw - 92, 42),
            netJoinCode.ToUpperInvariant(), 6,
            new GUIStyle(GUI.skin.textField) { fontSize = 22, alignment = TextAnchor.MiddleCenter });
        if (BlueBtn(new Rect(px + pw - 84, y, 84, 42), L("VÀO", "JOIN"), St(stBtn, 17)))
            NetJoinRoom();
        y += 48;
        ShadowText(new Rect(px, y, pw, 22), L("NHẬP MÃ PHÒNG", "ENTER ROOM CODE"),
            St(stSmall, 12), new Color(1, 1, 1, .8f));
        y += 24;
        // bạn bè: panel không chữ + hàng mời như menu
        float fh = 216;
        var panelF = MenuTex("panel_friends_notext");
        if (panelF != null) GUI.DrawTexture(new Rect(px, y, pw, fh), panelF, ScaleMode.StretchToFill, true);
        else Panel(new Rect(px, y, pw, fh), new Color(.04f, .16f, .34f, .88f));
        ShadowText(new Rect(px, y + 8, pw, 28), L("BẠN BÈ", "FRIENDS"), St(stBig, 19), Color.white);
        float fy = y + 42;
        if (string.IsNullOrEmpty(firebaseUid))
        {
            ShadowText(new Rect(px + 14, fy + 26, pw - 28, 52),
                L("Đăng nhập Google\nđể mời bạn vào phòng", "Sign in with Google\nto invite friends"),
                St(stMid, 15), new Color(1, 1, 1, .92f));
            if (OrangeBtn(new Rect(px + 40, fy + 86, pw - 80, 46),
                    L("ĐĂNG NHẬP", "SIGN IN"), St(stBtn, 18), "play"))
                BeginGoogleLogin();
        }
        else
        {
            var inviteTex = MenuTex("btn_invite");
            int shown = 0;
            foreach (var f in invites)
            {
                if (shown >= 3) break;
                if (DrawMenuFriendRow(px - 18, fy, pw + 36, f.name + L(" rủ chơi", " invites you"),
                        L("VÀO", "JOIN"), inviteTex))
                {
                    netJoinCode = f.room; NetJoinRoom();
                    invites.Remove(f);
                    StartCoroutine(Db("DELETE", "invites/" + firebaseUid + "/" + f.uid, null));
                    return;
                }
                fy += 56; shown++;
            }
            foreach (var f in friends)
            {
                if (shown >= 3) break;
                if (DrawMenuFriendRow(px - 18, fy, pw + 36, f.name, L("Mời", "Invite"), inviteTex))
                { Invite(f); return; }
                fy += 56; shown++;
            }
            if (shown == 0)
                ShadowText(new Rect(px + 14, fy + 40, pw - 28, 44),
                    friendsBusy ? L("Đang tải...", "Loading...")
                                : L("Chưa có bạn bè nào\nChia sẻ mã phòng để rủ bạn",
                                    "No friends yet\nShare the room code"),
                    St(stMid, 15), new Color(1, 1, 1, .92f));
        }
        y += fh + 6;
        string last = PlayerPrefs.GetString("lastRoom", "");
        if (last != "" && last != netCode &&
            BlueBtn(new Rect(px, y, pw, 36), L("VÀO LẠI TRẬN ", "REJOIN ") + last, St(stBtn, 15)))
        { netJoinCode = last; NetJoinRoom(); return; }
        y = UH - 122;
        if (netHost)
        {
            float pulse = 1f + Mathf.Sin(Time.realtimeSinceStartup * 2.6f) * .015f;
            float sw = pw * pulse, sh = sw * startTex.height / startTex.width;
            if (ImgBtn(new Rect(px + pw / 2 - sw / 2, y + (112 - sh) / 2, sw, sh), startTex))
            {
                FillSeatsWithBots(); // ghế trống tự điền bot như cũ
                StartLobby();
                return;
            }
            ShadowText(new Rect(px - 30, y - 26, pw + 60, 24),
                HasHumanOpponent
                    ? L("Đã có người thật — trận online!", "Real player in — online match!")
                    : L("Chưa có người thật: chơi với bot, phòng mở tới khi bắt đầu",
                        "No real player yet: play bots, room stays open until start"),
                St(stSmall, 13), Color.white);
        }
        else
            ShadowText(new Rect(px - 20, y + 30, pw + 40, 52),
                L("Chờ chủ phòng\nbắt đầu...", "Waiting for host\nto start..."),
                St(stBig, 22), Color.white);
    }

    // Thẻ mẫu 2: màu nền từng nhân vật (gradient), chỉ bé đang
    // chọn có viền vàng phát sáng + mũi tên vàng trên thẻ.
    static readonly Color[] CharCardCols =
    {
        new Color(.85f, .16f, .18f), // Bé Tia Chớp — đỏ
        new Color(.93f, .38f, .64f), // Bé Mít — hồng
        new Color(.05f, .68f, .60f), // Cậu Út — xanh ngọc
        new Color(.92f, .42f, .12f), // Chị Đại — đỏ cam
    };
    readonly Dictionary<int, Texture2D> charGradTex = new Dictionary<int, Texture2D>();

    void RoundRect(Rect r, Color c, float rad)
    {
        GUI.DrawTexture(r, texWhite, ScaleMode.StretchToFill, true, 0, c,
            Vector4.zero, new Vector4(rad, rad, rad, rad));
    }

    Texture2D CharGradientTex(int i, Color col)
    {
        if (charGradTex.TryGetValue(i, out var t) && t != null) return t;
        const int h = 64;
        t = new Texture2D(1, h);
        var top = Color.Lerp(col, Color.white, .28f);
        var bot = Color.Lerp(col, Color.black, .30f);
        for (int y = 0; y < h; y++)
            t.SetPixel(0, y, Color.Lerp(bot, top, y / (float)(h - 1)));
        t.Apply();
        charGradTex[i] = t;
        return t;
    }

    // Tên class ngắn cho huy hiệu/thanh tên thẻ mẫu 2: tách từ
    // Chars[i].cls ("Class Tốc độ — ..."), bản Anh map 4 bé gốc,
    // nhân vật hot-update giữ nguyên chuỗi cls rút gọn.
    string CharClassShort(int i)
    {
        if (langEN)
        {
            string[] en = { "Speed", "Jump", "Power", "Rescue" };
            if (i < en.Length) return en[i];
        }
        string c = Chars[i].cls ?? "";
        if (c.StartsWith("Class ")) c = c.Substring(6);
        int dash = c.IndexOf(" \u2014");
        if (dash > 0) c = c.Substring(0, dash);
        return c.Trim();
    }

    // Thẻ nhân vật mẫu 2 (bo góc mềm hiện đại): nền gradient màu
    // nhân vật, mặt cận cảnh tràn khung, huy hiệu class góc trên
    // trái, thanh tên kính trong suốt hiện màu thẻ phía sau, tên +
    // class chữ thật. Khung PNG card_character(_selected) vẽ đè
    // trên cùng; thiếu khung thì viền vẽ tay cyan/vàng như cũ.
    void DrawCharCard2(Rect r, int i, bool selected)
    {
        var col = i < CharCardCols.Length ? CharCardCols[i] : Chars[i].col;
        float rad = 16f;
        if (selected)
        {
            float pulse = .5f + .5f * Mathf.Sin(Time.realtimeSinceStartup * 3.2f);
            RoundRect(new Rect(r.x - 7, r.y - 7, r.width + 14, r.height + 14),
                new Color(1f, .72f, .10f, .16f + .12f * pulse), rad + 7);
            RoundRect(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8),
                new Color(1f, .78f, .14f, .38f + .18f * pulse), rad + 4);
        }
        // nền gradient màu nhân vật toàn thẻ
        GUI.DrawTexture(r, CharGradientTex(i, col), ScaleMode.StretchToFill, true, 0,
            Color.white, Vector4.zero, new Vector4(rad, rad, rad, rad));
        // mặt cận cảnh tràn phần trên, chạm mép thanh tên
        float barY = r.y + r.height * .726f;
        var face = new Rect(r.x + 2, r.y + 2, r.width - 4, barY - r.y - 2);
        var av = MenuTex("avatar_char" + i);
        if (av != null)
            GUI.DrawTextureWithTexCoords(face, av, new Rect(.08f, .16f, .84f, .68f));
        // thanh tên kính trong suốt: chỉ phủ trắng mờ, màu thẻ hiện xuyên qua
        var bar = new Rect(r.x + 5, barY, r.width - 10, r.height * .241f);
        RoundRect(bar, new Color(1, 1, 1, .16f), 9);
        GUI.color = new Color(1, 1, 1, .55f);
        GUI.DrawTexture(new Rect(bar.x + 7, bar.y + 3, 16, 2.4f), texWhite);
        GUI.color = Color.white;
        // khung PNG mẫu 2 (viền + viền thanh tên + mũi tên khi chọn);
        // asset có lề trong suốt nên nới rect cho viền khớp thẻ
        var frame = MenuTex(selected ? "card_character_selected" : "card_character");
        if (frame != null)
        {
            var fr = new Rect(r.x - r.width * 24f / 472f, r.y - r.height * 44f / 672f,
                r.width * 520f / 472f, r.height * 740f / 672f);
            GUI.DrawTexture(fr, frame, ScaleMode.StretchToFill, true);
        }
        else
        {
            float bw = selected ? 4f : 2f;
            // viền vẽ tay: 4 cạnh bo góc bằng RoundRect lồng nhau
            RoundRect(new Rect(r.x - bw, r.y - bw, r.width + bw * 2, r.height + bw * 2),
                selected ? new Color(1f, .78f, .14f) : new Color(.35f, .85f, 1f), rad + bw);
            GUI.DrawTexture(r, CharGradientTex(i, col), ScaleMode.StretchToFill, true, 0,
                Color.white, Vector4.zero, new Vector4(rad, rad, rad, rad));
            if (av != null)
                GUI.DrawTextureWithTexCoords(face, av, new Rect(.08f, .16f, .84f, .68f));
            RoundRect(bar, new Color(1, 1, 1, .16f), 9);
            if (selected)
            {
                float cx = r.center.x;
                for (int s2 = 0; s2 < 6; s2++)
                {
                    float w = 22f - s2 * 3.6f;
                    GUI.color = new Color(1f, .80f, .16f);
                    GUI.DrawTexture(new Rect(cx - w / 2, r.y - 15 + s2 * 2f, w, 2.2f), texWhite);
                }
                GUI.color = Color.white;
            }
        }
        // huy hiệu class góc trên trái: pill trắng, chữ màu nhân vật
        string cls = CharClassShort(i);
        string[] icons = { "\u00bb", "\u2191", "\u2726", "+" };
        string badge = (i < icons.Length ? icons[i] + " " : "") + cls;
        int bfs = r.width >= 84 ? 9 : 8;
        float bwBadge = Mathf.Min(r.width - 14, 16 + badge.Length * bfs * .62f);
        var badgeR = new Rect(r.x + 6, r.y + 6, bwBadge, 15);
        RoundRect(badgeR, new Color(1, 1, 1, .92f), 7.5f);
        GUI.color = Color.Lerp(col, Color.black, .25f);
        GUI.Label(badgeR, badge, St(stMid, bfs));
        GUI.color = Color.white;
        // tên + class chữ thật, căn trái trong thanh tên
        int fs = r.width >= 84 ? 12 : r.width >= 64 ? 11 : 10;
        ShadowText(new Rect(bar.x + 7, bar.y + 1, bar.width - 12, 16),
            Chars[i].name, St(stMid, fs, align: TextAnchor.MiddleLeft), Color.white);
        GUI.color = new Color(1, 1, 1, .85f);
        GUI.Label(new Rect(bar.x + 7, bar.y + bar.height - 12, bar.width - 30, 11),
            cls.ToUpperInvariant(), St(stMid, 8, align: TextAnchor.MiddleLeft));
        GUI.color = Color.white;
        // 3 chấm trang trí góc phải thanh tên
        for (int d = 0; d < 3; d++)
            RoundRect(new Rect(bar.xMax - 24 + d * 7, bar.yMax - 9, 4, 4),
                new Color(1, 1, 1, d == 0 ? .9f : .45f), 2);
    }

    // Thẻ chọn nhân vật dưới giữa: chỉ mặt cận cảnh như demo, bé đang
    // chọn viền vàng. Host có bot đối thủ thì chuyển đích chọn sang bot.
    void DrawLobbyCharCards()
    {
        bool canPickBot = netHost && seats.Count > 1 && seats[1].bot;
        int curChar = lobbyPickBotChar && canPickBot ? seats[1].ch : selChar;
        float gap = 10;
        float cw = Mathf.Min(92f, (uiW - 548 - (Chars.Length - 1) * gap) / Chars.Length);
        float chh = 122; // tỉ lệ thẻ mẫu 2 dọc hơn mẫu A
        float total = Chars.Length * cw + (Chars.Length - 1) * gap;
        float x0 = uiW / 2 - total / 2;
        // Panel bao ngoài: PNG panel_character_notext tái tổ hợp họa
        // tiết từ panel_mode_notext (góc cắt chéo, tab lông cầu) cùng
        // phong cách panel chế độ/bạn bè. Thiếu asset thì fallback
        // panel vẽ tay cũ, không crash.
        var panel = new Rect(x0 - 30, UH - chh - 96, total + 60, chh + 96);
        var panelChar = MenuTex("panel_character_notext");
        if (panelChar != null)
            GUI.DrawTexture(panel, panelChar, ScaleMode.StretchToFill, true);
        else
        {
            RoundRect(panel, new Color(.35f, .85f, 1f, .95f), 18);
            RoundRect(new Rect(panel.x + 2, panel.y + 2, panel.width - 4, panel.height - 4),
                new Color(.03f, .12f, .30f, .58f), 16);
            var tab = new Rect(panel.x + 14, panel.y + 10, 196, 32);
            RoundRect(tab, new Color(.35f, .85f, 1f, .90f), 9);
            RoundRect(new Rect(tab.x + 1.5f, tab.y + 1.5f, tab.width - 3, tab.height - 3),
                new Color(.05f, .20f, .48f, .92f), 8);
        }
        // Tiêu đề text thật trên tab, né lông cầu góc trái
        ShadowText(new Rect(panel.x + 64, panel.y + 14, 190, 28),
            L("CHỌN NHÂN VẬT", "CHOOSE CHARACTER"),
            St(stMid, 15, align: TextAnchor.MiddleLeft), Color.white);
        if (canPickBot)
        {
            float tw = 104;
            if (Chip(new Rect(panel.xMax - tw * 2 - 26, panel.y + 8, tw, 30),
                    L("Của tôi", "Mine"), !lobbyPickBotChar, St(stBtn, 13)))
                lobbyPickBotChar = false;
            if (Chip(new Rect(panel.xMax - tw - 16, panel.y + 8, tw, 30),
                    L("Bot đối thủ", "Opponent bot"), lobbyPickBotChar, St(stBtn, 13)))
                lobbyPickBotChar = true;
        }
        float y0 = panel.y + 64;
        for (int i = 0; i < Chars.Length; i++)
        {
            var r = new Rect(x0 + i * (cw + gap), y0, cw, chh);
            DrawCharCard2(r, i, i == curChar);
            if (GUI.Button(r, "", stInvisible))
            {
                if (lobbyPickBotChar && canPickBot)
                {
                    seats[1].ch = i;
                    Toast(L("Bot đối thủ: ", "Opponent bot: ") + Chars[i].name);
                }
                else
                {
                    selChar = i; PlayerPrefs.SetInt("char", i);
                    int meSeat = seats.FindIndex(s => s.id == netId);
                    if (meSeat >= 0) seats[meSeat].ch = i;
                }
                netHelloT = 0f;
            }
        }
    }
}
