using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// Online: sảnh chờ tối đa 4 người, 1v1 hoặc 2v2, chủ phòng quyết định kết quả.
// Ghế: 0 = chủ phòng, 1 = đối thủ chính, 2 = đồng đội chủ phòng, 3 = đồng đội đối thủ.
public partial class Game
{
    class Seat { public string id; public int ch; public string name = "", av = ""; public float seen, active; public bool bot; }
    readonly List<Seat> seats = new List<Seat>();
    string savedId;
    string netId // giữ nguyên qua các lần mở game để được trả đúng ghế
    {
        get
        {
            if (savedId == null)
            {
                savedId = PlayerPrefs.GetString("netId", System.Guid.NewGuid().ToString("N").Substring(0, 8));
                PlayerPrefs.SetString("netId", savedId); PlayerPrefs.Save();
            }
            return savedId;
        }
    }
    int mySeat; float hostSeen; bool touched;
    const float IdleLimit = 10f;
    public bool netDoubles = true;
    bool Doubles => selMode == 1 || (selMode == 2 && netDoubles);
    static string F(float v) => v.ToString("F2", CultureInfo.InvariantCulture);
    static float P(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    Player Server(int team)
    {
        bool mateTurn = selMode == 2 && netDoubles && (team == 0 ? scoreMe : scoreAi) % 2 == 1;
        return players.Find(p => p.team == team && p.isMate == mateTurn) ?? players.Find(p => p.team == team);
    }
    void GuestTouch(string kind)
    {
        bool soft = kind == "juggle" || kind == "receive" || kind == "chest";
        if (!soft) stamina = Mathf.Max(0, stamina - (kind == "fire" || kind == "jump" ? .13f : kind == "spin" ? .08f : .04f));
        AddHype(kind == "juggle" ? 3 : 7, false);
        energy = Mathf.Clamp01(energy + .08f);
    }
    void OpenOnline() { selMode = 2; netStarted = false; netStatus = ""; seats.Clear(); screen = Scr.Online; if (!lobbyRunning) StartCoroutine(LobbyModels()); }
    void LeaveOnline()
    {
        if (!netHost) Net.Send("Q|" + netId);
        Net.Disconnect(); seats.Clear(); netStarted = false; netCode = ""; selMode = 0;
    }
    public void NetCreateRoom()
    {
        const string A = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        netHost = true; netStarted = false; mySeat = 0; netCode = "";
        for (int i = 0; i < 6; i++) netCode += A[Random.Range(0, A.Length)];
        seats.Clear(); seats.Add(new Seat { id = netId, ch = selChar, name = playerName, av = googleAvatarUrl });
        Net.Connect(netCode);
    }
    public void NetJoinRoom()
    {
        string c = netJoinCode.Trim().ToUpperInvariant();
        if (c.Length != 6) { netStatus = "Nhập mã phòng 6 ký tự"; return; }
        netHost = false; netStarted = false; mySeat = -1; netCode = c; seats.Clear();
        Net.Connect(netCode);
    }

    void UpdateNet(float dt)
    {
        if (selMode != 2) return;
        if (netStarted && screen == Scr.Menu) { PlayerPrefs.DeleteKey("lastRoom"); LeaveOnline(); return; }
        if (netStarted && screen == Scr.Win) PlayerPrefs.DeleteKey("lastRoom");
        string msg;
        while (Net.Inbox.TryDequeue(out msg))
        {
            try { OnNet(msg.Split('|')); }
            catch (System.Exception e) { Debug.Log("Gói mạng lỗi: " + e.Message); }
        }
        if (netCode == "") return;
        float now = Time.unscaledTime;
        netHelloT -= Time.unscaledDeltaTime;
        if (netHelloT <= 0f)
        {
            netHelloT = 1f;
            if (netHost)
            {
                if (!netStarted) seats.RemoveAll(s => !s.bot && s.id != netId && now - s.seen > 5f);
                var list = new List<string>();
                foreach (var s in seats) list.Add(s.id + "," + s.ch + "," + (s.bot ? 1 : 0) + "," + System.Uri.EscapeDataString(s.name) + "," + System.Uri.EscapeDataString(s.av));
                Net.Send("L|" + (netStarted ? 1 : 0) + "|" + (netDoubles ? 1 : 0) + "|" + selMap + "|" +
                         maxTouches + "|" + string.Join(";", list) + "|" + selDiff + "|" + selShuttle);
            }
            else if (!netStarted) Net.Send("H|" + netId + "|" + selChar + "|" + System.Uri.EscapeDataString(playerName) + "|" + System.Uri.EscapeDataString(googleAvatarUrl));
        }
        if (!netStarted) { netStatus = Net.Connected ? netStatus : "Đang nối máy chủ... (" + Net.Status + ")"; return; }
        if (screen != Scr.Match && screen != Scr.VS) { hostSeen = now; foreach (var s in seats) s.seen = s.active = now; return; }

        bool touching = Input.anyKey || Input.touchCount > 0;
        touched |= touching;
        if (netHost)
        {
            // treo máy quá 10s hoặc rớt mạng quá 6s -> bot thay; bấm lại là lấy lại quyền
            if (touching && seats.Count > 0) seats[0].active = now;
            for (int i = 0; i < seats.Count && i < players.Count; i++)
            {
                if (seats[i].bot) continue;
                bool idle = now - seats[i].active > IdleLimit || (i > 0 && now - seats[i].seen > 6f);
                if (idle == players[i].isAI) continue;
                players[i].isAI = idle; players[i].aiHasPlan = false; players[i].aiDecided = false;
                Toast(Chars[players[i].charIdx].name + (idle ? " treo máy — bot đánh thay" : " đã quay lại"));
            }
            // bot thay người giao cầu (đội bạn: đội kia đã có sẵn trong UpdateMatch)
            var server = Server(serveTeam);
            if (serveTeam == 0 && phase == "serve" && server != null && server.isAI && phaseT > 1.6f && pendPlayer == null)
                DoKick(server, OpenTarget(server, .55f), .55f, "serve");
        }
        else if (now - hostSeen > 30f) { Toast("Mất kết nối — bấm Chơi ngay để vào lại"); LeaveOnline(); screen = Scr.Menu; return; }
        else if (now - hostSeen > 4f) Toast("Đang kết nối lại...");

        netTimer -= Time.unscaledDeltaTime;
        if (netTimer > 0f || me == null) return;
        netTimer = 1f / 15f;
        if (!netHost) { Net.Send("I|" + netId + "|" + F(me.pos.x) + "|" + F(me.pos.z) + "|" + (touched ? 1 : 0)); touched = false; return; }
        var pos = new List<string>();
        foreach (var p in players) pos.Add(string.Join(",", F(p.pos.x), F(p.pos.z), F(p.jumpY), p.clip, F(p.clipT), p.isAI ? "1" : "0"));
        Net.Send(string.Join("|", "S", F(shuttlePos.x), F(shuttlePos.y), F(shuttlePos.z),
            F(shuttleVel.x), F(shuttleVel.y), F(shuttleVel.z), scoreMe.ToString(), scoreAi.ToString(),
            phase, serveTeam.ToString(), shuttleLive ? "1" : "0", string.Join(";", pos), touches.ToString(), lastTouchTeam.ToString()));
    }

    void OnNet(string[] a)
    {
        float now = Time.unscaledTime;
        if (netHost)
        {
            if (a.Length < 2 || a[1] == netId) return;
            int k = seats.FindIndex(s => s.id == a[1]);
            if (k >= 0) seats[k].seen = now;
            if (a[0] == "H" && !netStarted && a.Length > 2)
            {
                int ch = Mathf.Clamp(int.Parse(a[2]), 0, Chars.Length - 1);
                string nm = a.Length > 3 ? System.Uri.UnescapeDataString(a[3]) : "", pic = a.Length > 4 ? System.Uri.UnescapeDataString(a[4]) : "";
                if (k >= 0) { seats[k].ch = ch; seats[k].name = nm; seats[k].av = pic; }
                else
                {
                    var joined = new Seat { id = a[1], ch = ch, seen = now, name = nm, av = pic };
                    int b = seats.FindIndex(s => s.bot);
                    if (seats.Count < (netDoubles ? 4 : 2)) seats.Add(joined);
                    else if (b >= 0) seats[b] = joined;
                }
                return;
            }
            if (a[0] == "Q" && k > 0) { if (netStarted) seats[k].seen = -99f; else seats.RemoveAt(k); return; }
            if (k < 1 || k >= players.Count || !netStarted || PointLocked) return;
            var p = players[k];
            float m = (k & 1) == 1 ? -1f : 1f; // đội bên kia thì lật sân
            if (a[0] == "A" || a.Length > 4 && a[0] == "I" && a[4] == "1") { seats[k].active = now; p.isAI = false; }
            if (a[0] == "I" && a.Length > 3 && !p.isAI)
            {
                p.pos = new Vector3(m * P(a[2]), 0f, m * P(a[3]));
                p.moveAmt = Mathf.Lerp(p.moveAmt, .8f, .5f);
            }
            else if (a[0] == "A" && a.Length > 5)
            {
                string kind = a[2];
                var target = new Vector3(m * P(a[3]), .05f, m * P(a[4]));
                float power = P(a[5]);
                bool perfect = a.Length > 6 && a[6] == "1";
                if (kind == "block")
                {
                    // khách chắn lưới: chủ phòng kiểm tra rồi mới đổi hướng cầu
                    if (phase == "rally" && lastTouchTeam != p.team && Mathf.Abs(p.pos.z) < 1.2f && shuttlePos.y > 1.15f && TouchDistance(p) <= 1f)
                    {
                        PlayClip(p, "block"); p.jumpV = 3.2f;
                        shuttleVel = new Vector3(shuttleVel.x * .25f, 1.5f, p.team == 0 ? -2.8f : 2.8f);
                        lastTouchTeam = p.team; touches = 1; KickSound(false, .85f);
                    }
                }
                else if (phase == "serve")
                {
                    if (serveTeam == p.team && p == Server(p.team)) DoKick(p, target, Mathf.Max(power, .45f), "serve");
                }
                else if (CanPlayerTouch(p, kind))
                {
                    bool soft = kind == "juggle" || kind == "receive" || kind == "chest";
                    if (kind == "jump" || kind == "fire") p.jumpV = 4.2f;
                    pendPerfect = perfect;
                    DoKick(p, soft ? FootPoint(p) : target, soft ? .38f : power, kind);
                }
            }
            return;
        }

        if (a[0] == "L" && a.Length > 5)
        {
            hostSeen = now;
            if (netStarted) return;
            netDoubles = a[2] == "1";
            int map = Mathf.Clamp(int.Parse(a[3]), 0, World.Themes.Length - 1);
            if (map != selMap) { selMap = map; RebuildMap(); }
            maxTouches = int.Parse(a[4]);
            if (a.Length > 6) selDiff = Mathf.Clamp(int.Parse(a[6]), 0, DiffNames.Length - 1);
            if (a.Length > 7) selShuttle = Mathf.Clamp(int.Parse(a[7]), 0, ShuttleNames.Length - 1);
            seats.Clear();
            foreach (var item in a[5].Split(';'))
            {
                var f = item.Split(',');
                seats.Add(new Seat { id = f[0], ch = Mathf.Clamp(int.Parse(f[1]), 0, Chars.Length - 1), bot = f.Length > 2 && f[2] == "1",
                    name = f.Length > 3 ? System.Uri.UnescapeDataString(f[3]) : "", av = f.Length > 4 ? System.Uri.UnescapeDataString(f[4]) : "" });
            }
            mySeat = seats.FindIndex(s => s.id == netId);
            netStatus = mySeat >= 0 ? "Đã vào sảnh — chờ chủ phòng bắt đầu" : "Phòng đầy hoặc đang vào...";
            if (a[1] == "1" && mySeat > 0)
            {
                netStarted = true; StartMatch();
                PlayerPrefs.SetString("lastRoom", netCode); PlayerPrefs.Save();
            }
        }
        else if (a[0] == "S" && netStarted && a.Length > 14)
        {
            hostSeen = now;
            bool flip = (mySeat & 1) == 1;
            float m = flip ? -1f : 1f;
            shuttlePos = new Vector3(m * P(a[1]), P(a[2]), m * P(a[3]));
            shuttleVel = new Vector3(m * P(a[4]), P(a[5]), m * P(a[6]));
            int newMe = int.Parse(a[flip ? 8 : 7]), newAi = int.Parse(a[flip ? 7 : 8]);
            if (a[9] == "point" && phase != "point" && phase != "over" && (newMe != scoreMe || newAi != scoreAi))
            {
                int team = newMe > scoreMe ? 0 : 1;
                scoreMe = newMe; scoreAi = newAi;
                if (team == 0) scoreMe--; else scoreAi--;
                AwardPoint(team, team == 0 ? "ĂN ĐIỂM!" : "MẤT ĐIỂM");
            }
            else { scoreMe = newMe; scoreAi = newAi; }
            if (phase != "point" && phase != "over") phase = a[9];
            serveTeam = flip ? 1 - int.Parse(a[10]) : int.Parse(a[10]);
            shuttleLive = a[11] == "1";
            touches = int.Parse(a[13]);
            int last = int.Parse(a[14]);
            lastTouchTeam = flip && last >= 0 ? 1 - last : last;
            var all = a[12].Split(';');
            for (int s = 0; s < all.Length; s++)
            {
                int i = s ^ mySeat; // ghế của chủ phòng -> vị trí trên máy này
                if (i >= players.Count) continue;
                var f = all[s].Split(',');
                // nhân vật của mình: chỉ theo chủ phòng khi bot đang đánh thay
                if (i == 0 && (f.Length < 6 || f[5] != "1" || Input.anyKey || Input.touchCount > 0)) continue;
                var next = new Vector3(m * P(f[0]), 0f, m * P(f[1]));
                players[i].moveAmt = Vector3.Distance(players[i].pos, next) > .03f ? .8f : 0f;
                players[i].pos = next;
                players[i].jumpY = P(f[2]);
                float ct = P(f[4]);
                if (f[3] != "" && (players[i].clip != f[3] || ct < players[i].clipT - .2f)) PlayClip(players[i], f[3]);
            }
        }
    }

    void SetupOnlinePlayers()
    {
        players.Clear();
        var homes = new[] { new Vector3(.7f, 0, 3.1f), new Vector3(0, 0, -2.9f),
                            new Vector3(-1.1f, 0, 1.5f), new Vector3(1.1f, 0, -1.5f) };
        if (!netDoubles) homes[0] = new Vector3(0, 0, 2.9f);
        int hostChar = seats[0].ch;
        for (int i = 0; i < (netDoubles ? 4 : 2); i++)
        {
            int s = i ^ mySeat;
            bool human = s < seats.Count && !seats[s].bot;
            var p = MakePlayer(s < seats.Count ? seats[s].ch : (hostChar + s) % Chars.Length, i & 1,
                               !human, s >= 2, homes[mySeat >= 2 ? i ^ 2 : i]);
            p.remote = human && i != 0;
            players.Add(p);
            if (i == 0) me = p;
        }
        foreach (var s in seats) s.seen = s.active = Time.unscaledTime;
        hostSeen = Time.unscaledTime;
    }

    void AddBot()
    {
        seats.Add(new Seat { id = "bot" + seats.Count, ch = (selChar + seats.Count) % Chars.Length, bot = true });
        netHelloT = 0f;
    }

    void StartLobby()
    {
        // chỉ có bot: chơi offline như cũ (tạm dừng, hướng dẫn, đấu lại, không cần mạng)
        if (seats.FindIndex(1, s => !s.bot) < 0)
        {
            bool two = netDoubles;
            lobbyBots = seats.ConvertAll(s => s.ch).ToArray(); // giữ đúng nhân vật như trong lobby
            LeaveOnline(); selMode = two ? 1 : 0; SavePrefs(); StartMatch();
        }
        else { netStarted = true; netHelloT = 0f; StartMatch(); }
    }

}
