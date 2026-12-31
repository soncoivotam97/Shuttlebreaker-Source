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
                int want = i < seats.Count && i < (netDoubles ? 4 : 2) ? seats[i].ch : -1;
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

    void DrawOnline()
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

        // chủ phòng: mũi tên đổi nhân vật bot, ô trống thì thêm bot
        for (int i = 1; i < max && netHost && view != null; i++)
        {
            var sp = view.WorldToScreenPoint(new Vector3(LobbyX[i], .15f, 2.7f));
            float cx = sp.x / Screen.width * uiW, y = Mathf.Min((1 - sp.y / Screen.height) * UH, 382);
            if (i < seats.Count && seats[i].bot)
            {
                int step = 0;
                if (BlueBtn(new Rect(cx - 42, y, 40, 32), "<", St(stBtn, 20))) step = -1;
                if (BlueBtn(new Rect(cx + 2, y, 40, 32), ">", St(stBtn, 20))) step = 1;
                if (step != 0) { seats[i].ch = (seats[i].ch + step + Chars.Length) % Chars.Length; netHelloT = 0f; }
            }
            else if (i == seats.Count && BlueBtn(new Rect(cx - 40, y, 80, 32), "+ BOT", St(stBtn, 16))) AddBot();
        }

        // ai cũng tự chọn nhân vật
        float w = 660, x = uiW / 2 - w / 2;
        WhitePanel(new Rect(x - 12, 418, w + 24, 154));
        for (int i = 0; i < Chars.Length; i++)
            if (Chip(new Rect(x + i * (w / Chars.Length), 424, w / Chars.Length - 6, 40), Chars[i].name, i == selChar, St(stBtn, 11)))
            {
                selChar = i; PlayerPrefs.SetInt("char", i);
                if (netHost && seats.Count > 0) seats[0].ch = i;
                netHelloT = 0f;
            }

        if (netHost)
        {
            if (Chip(new Rect(x, 472, 80, 40), "1 VS 1", !netDoubles) && !seats.Exists(s => !s.bot && seats.IndexOf(s) > 1)) { netDoubles = false; if (seats.Count > 2) seats.RemoveRange(2, seats.Count - 2); netHelloT = 0f; }
            if (Chip(new Rect(x + 86, 472, 80, 40), "2 VS 2", netDoubles)) netDoubles = true;
            if (BlueBtn(new Rect(x + 176, 472, 116, 40), DiffNames[selDiff] + " ›", St(stBtn, 15))) { selDiff = (selDiff + 1) % DiffNames.Length; SavePrefs(); netHelloT = 0f; }
            if (BlueBtn(new Rect(x + 298, 472, 116, 40), World.Themes[selMap].name + " ›", St(stBtn, 15))) { selMap = (selMap + 1) % World.Themes.Length; RebuildMap(); SavePrefs(); netHelloT = 0f; }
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
                while (seats.Count < max) AddBot();
                if (seats.Count > max) seats.RemoveRange(max, seats.Count - max);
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
    }
}
