using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// Online: sảnh chờ tối đa 4 người, 1v1 hoặc 2v2, chủ phòng quyết định kết quả.
// Ghế: 0 = chủ phòng, 1 = đối thủ chính, 2 = đồng đội chủ phòng, 3 = đồng đội đối thủ.
public partial class Game
{
    class Seat { public string id; public int ch; public string name = "", av = ""; public float seen, active; public bool bot; public int pref; public bool rpc; public int ping = -1;
        // Ack snapshot RPC: khách báo seq snapshot RPC mới nhất đã nhận
        // qua gói H. Chưa có ack tươi thì chủ phòng gửi snapshot reliable
        // targeted + thăm dò RPC 1Hz, tránh cảnh RPC không tới mà khách
        // kẹt trạng thái giao cầu/tỉ số cũ suốt trận.
        public int rpcAckSeq = -1; public float rpcAckAt = -99f, rpcProbeAt = -99f, relAt = -99f; }
    readonly List<Seat> seats = new List<Seat>();
    // Ghế trống trong lobby host có thể là Seat rỗng (id="") để bot đặt
    // đúng ghế được bấm; gói L chỉ gửi ghế có người/bot nên bản cũ và
    // khách vẫn thấy danh sách nén như trước. Bắt đầu trận thì ghế trống
    // được điền bot hết nên không còn Seat rỗng trong trận.
    static bool SeatEmpty(Seat s) => s == null || string.IsNullOrEmpty(s.id);
    static Seat EmptySeat() => new Seat { id = "" };
    // Khách đã bị đá trong phiên phòng này: chặn vào lại cùng phòng
    readonly HashSet<string> kickedIds = new HashSet<string>();
    string kickConfirmId = "", kickConfirmName = ""; float kickConfirmUntil;
    // Interpolation phía khách: giữ các snapshot gần nhất, render trễ ~100ms
    // và lerp giữa hai snapshot để cầu/người remote không nhảy cóc theo nhịp gói tin.
    class Snap
    {
        public float t; public Vector3 shuttle, vel;
        public Vector3[] pos; public float[] jumpY, moveAmt; public bool[] has;
    }
    readonly List<Snap> snapBuf = new List<Snap>();
    string lastSnapPhase = "";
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
    int mySeat; float hostSeen; bool touched; int lastNetFlightSerial;
    bool rosterWarned; // đã cảnh báo đối thủ khác bản roster hero (index lệch nghĩa)
    // Ping hiển thị: cập nhật 1 lần/giây. Khách cộng thêm ping của chủ phòng
    // (chủ phòng gửi kèm cuối gói L/S) để ra độ trễ khứ hồi khách <-> chủ phòng.
    int netPingMs = -1, hostPingMs = -1; float pingT;
    int DisplayPingMs => netPingMs < 0 ? -1 : netPingMs + (!netHost && hostPingMs > 0 ? hostPingMs : 0);
    // Banner mất kết nối: hiện liên tục tới khi nối lại được, không chờ im lặng.
    string netAlert = ""; bool netWasConnected;
    const float IdleLimit = 10f;
    [NonSerialized] public bool netDoubles = true;
    bool Doubles => selMode == 1 || (selMode == 2 && netDoubles);
    static string F(float v) => v.ToString("F2", CultureInfo.InvariantCulture);
    static float P(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    // Snapshot gọn: số nguyên phần trăm (123 thay cho 1.23) ngắn hơn ~30%,
    // gói reliable nhỏ hơn thì ít nghẽn/trễ hơn trên đường relay.
    static string Q(float v) => Mathf.RoundToInt(v * 100f).ToString(CultureInfo.InvariantCulture);
    static float U(string s) => P(s) * .01f;
    Vector3 lastSentPos, lastSentVel; float lastSentT; int snapSeq, lastSnapSeq=-1; float inputTimer;
    int hostPref; bool hostRpc; // PlayerRef + khả năng RPC unreliable của chủ phòng (từ gói L)
    int lastRpcSnapSeq = -1; // snapshot RPC mới nhất máy khách đã nhận (ack qua gói H)
    int hostInputAckSeq = -1; float hostInputAckAt = -99f, inputProbeAt = -99f; // ack input RPC từ gói L
    readonly List<string> netPending = new List<string>();
    readonly float[] snapPlayerData = new float[20]; readonly string[] snapClips = new string[4]; readonly Dictionary<string,int> lastInputSeq=new Dictionary<string,int>(); readonly Dictionary<string,int> lastRpcInputSeq=new Dictionary<string,int>(); readonly Dictionary<string,Vector3> guestVel=new Dictionary<string,Vector3>();

    Player Server(int team)
    {
        bool mateTurn = selMode == 2 && netDoubles && (team == 0 ? scoreMe : scoreAi) % 2 == 1;
        return players.Find(p => p.team == team && p.isMate == mateTurn) ?? players.Find(p => p.team == team);
    }
    void GuestTouch(string kind)
    {
        // Khách online tự bật hiệu ứng bay ngay, không chờ snapshot chủ phòng.
        footKind[me] = kind;
        StartFlightFx(me, shuttlePos, .68f, kind, pendPerfect);
        bool soft = kind == "juggle" || kind == "receive" || kind == "chest";
        if (!soft) stamina = Mathf.Max(0, stamina - (kind == "fire" || kind == "jump" || kind == "slam" ? .13f
            : kind == "sweep" ? .10f : kind == "spin" || kind == "cup" || kind == "counter" ? .08f : .04f));
        AddHype(kind == "juggle" ? 3 : 7, false);
        energy = Mathf.Clamp01(energy + .08f);
    }
    // Hành động khách (A) vẫn reliable để không mất cú đá, nhưng gửi thẳng
    // tới chủ phòng thay vì broadcast cả phòng (2v2 đỡ nhân gói qua relay).
    void GuestSendAction(string payload)
    {
        if (hostPref > 0) Net.SendReliableTo(hostPref, payload);
        else Net.Send(payload);
    }
    void OpenOnline() { selMode = 2; netStarted = false; netStatus = ""; seats.Clear(); screen = Scr.Online; if (!lobbyRunning) StartCoroutine(LobbyModels()); }
    bool waitHostLobby; // khách đã về phòng chờ, chờ chủ phòng về theo

    // Hết trận: quay lại phòng chờ, giữ phòng và người chơi
    void BackToRoom()
    {
        Time.timeScale = 1f;
        bool online = netStarted, two = selMode == 1;
        foreach (var p in players) Destroy(p.root);
        players.Clear(); BuildShowcase();
        if (online)
        {
            netStarted = false; selMode = 2; snapBuf.Clear(); lastSnapPhase = "";
            foreach (var s in seats) s.seen = s.active = Time.unscaledTime;
            hostSeen = Time.unscaledTime; netHelloT = 0f;
            screen = Scr.Online;
            if (!lobbyRunning) StartCoroutine(LobbyModels());
            return;
        }
        // đấu với bot: mở lại phòng với đúng các bot vừa đấu
        OpenOnline(); NetCreateRoom(); netDoubles = two;
        for (int i = 1; i < MaxSeats; i++)
        {
            AddBot();
            if (i < seats.Count) seats[i].ch = BotChar(i);
        }
    }

    void LeaveOnline(bool notify = true)
    {
        waitHostLobby = false;
        if (notify && !netHost) Net.Send("Q|" + netId);
        kickConfirmId = "";
        Net.Disconnect(); seats.Clear(); snapBuf.Clear(); lastSnapPhase = "";
        netStarted = false; netCode = ""; selMode = 0;
        netPingMs = hostPingMs = -1; netAlert = ""; netWasConnected = false; hostPref = 0; hostRpc = false; netPending.Clear();
    }
    public void NetCreateRoom()
    {
        const string A = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        netHost = true; netStarted = false; mySeat = 0; netCode = "J"; rosterWarned = false;
        for (int i = 0; i < 5; i++) netCode += A[UnityEngine.Random.Range(0, A.Length)];
        // Mặc định máy chủ Nhật (jp/Tokyo): mã phòng luôn bắt đầu bằng J,
        // khách đọc mã là vào đúng Tokyo. Trước đây mã ngẫu nhiên nên chỉ
        // ~1/31 phòng vào Tokyo, còn lại vòng Singapore (asia) làm 2 máy
        // cùng WiFi ở Nhật ping 115/255ms. Mã cũ không J vẫn vào asia.
        seats.Clear(); seats.Add(new Seat { id = netId, ch = selChar, name = playerName, av = MyAvatarUrl });
        kickedIds.Clear(); kickConfirmId = "";
        hostPingMs = -1; netAlert = ""; netWasConnected = false; hostPref = 0; hostRpc = false; netPending.Clear(); lastSnapSeq = -1;
        Net.Connect(netCode);
    }
    public void NetJoinRoom()
    {
        string c = netJoinCode.Trim().ToUpperInvariant();
        if (c.Length != 6) { netStatus = LS("Nhập mã phòng 6 ký tự", "Enter a 6-character room code"); return; }
        netHost = false; netStarted = false; mySeat = -1; netCode = c; seats.Clear(); kickConfirmId = ""; rosterWarned = false;
        hostSeen = Time.unscaledTime; hostPingMs = -1; netAlert = ""; netWasConnected = false; hostPref = 0; hostRpc = false; netPending.Clear(); lastSnapSeq = -1;
        Net.Connect(netCode);
    }

    void UpdateNet(float dt)
    {
        if (selMode != 2) return;
        if (netStarted && screen == Scr.Menu) { PlayerPrefs.DeleteKey("lastRoom"); LeaveOnline(); return; }
        if (netStarted && screen == Scr.Win) PlayerPrefs.DeleteKey("lastRoom");
        // Latest-wins một lượt quét O(n): gói nhanh S/I dồn cục sau nghẽn
        // chỉ xử lý bản mới nhất, bỏ gói cũ thay vì phát lại quá khứ gây
        // giật. Mỗi frame rút tối đa 256 gói vào hàng chờ, xử lý tối đa
        // 32 gói hoặc ~3ms; phần còn lại để frame sau, không treo frame.
        // Hàng chờ quá 512 thì bỏ gói nhanh S/I cũ nhất trước, không bao
        // giờ bỏ gói điều khiển reliable (H/L/Q/K/A).
        string msg; int drained = 0;
        while (drained < 256 && Net.Inbox.TryDequeue(out msg)) { netPending.Add(msg); drained++; }
        if (netPending.Count > 512)
            for (int i = 0; i < netPending.Count && netPending.Count > 512;)
                if (netPending[i].StartsWith("S|") || netPending[i].StartsWith("I|")) netPending.RemoveAt(i);
                else i++;
        int lastSnapAt = -1; var lastInputAt = new Dictionary<string, int>();
        for (int i = 0; i < netPending.Count; i++)
        {
            string m = netPending[i];
            if (m.StartsWith("S|")) lastSnapAt = i;
            else if (m.StartsWith("I|"))
            {
                int cut = m.IndexOf('|', 2);
                if (cut > 2) lastInputAt[m.Substring(2, cut - 2)] = i;
            }
        }
        float budgetEnd = Time.realtimeSinceStartup + .003f;
        int done = 0;
        while (done < netPending.Count && done < 32)
        {
            if (done >= 8 && (done & 7) == 0 && Time.realtimeSinceStartup > budgetEnd) break;
            string m = netPending[done]; int at = done; done++;
            if (m.StartsWith("S|") && lastSnapAt > at) { NoteRpcAck(m); continue; }
            if (m.StartsWith("I|"))
            {
                int cut = m.IndexOf('|', 2);
                if (cut > 2 && lastInputAt.TryGetValue(m.Substring(2, cut - 2), out int li) && li > at) { NoteRpcAck(m); continue; }
            }
            try { OnNet(m.Split('|')); }
            catch (System.Exception e) { Debug.Log("Gói mạng lỗi: " + e.Message); }
        }
        if (done > 0) netPending.RemoveRange(0, done);
        if (netCode == "") return;
        float now = Time.unscaledTime;
        pingT -= Time.unscaledDeltaTime;
        if (pingT <= 0f)
        {
            // Lấy mẫu 2 lần/giây và làm mượt EMA: một mẫu vọt do WiFi
            // không làm ping hiển thị nhảy đỏ oan, ping thật thấp vẫn xanh.
            pingT = .5f;
            int raw = Net.PingMs;
            if (raw >= 0) netPingMs = netPingMs < 0 ? raw : Mathf.RoundToInt(Mathf.Lerp(netPingMs, raw, .35f));
        }
        // theo dõi mất/nối lại mạng của chính mình để báo rõ, không im lặng
        if (Net.Connected && !netWasConnected)
        {
            if (netAlert != "") Toast(LS("Đã kết nối lại", "Reconnected"));
            netAlert = "";
        }
        else if (!Net.Connected && netWasConnected)
        {
            netAlert = LS("Đã mất kết nối — đang thử kết nối lại...", "Disconnected — reconnecting...");
            Toast(LS("Đã mất kết nối", "Disconnected"));
        }
        netWasConnected = Net.Connected;
        if (!Net.Connected && Net.Status != "connecting")
            netAlert = LS("Đã mất kết nối — đang thử kết nối lại...", "Disconnected — reconnecting...");
        netHelloT -= Time.unscaledDeltaTime;
        if (netHelloT <= 0f)
        {
            netHelloT = 1f;
            if (netHost)
            {
                if (!netStarted)
                    for (int i = seats.Count - 1; i >= 1; i--)
                        if (!SeatEmpty(seats[i]) && !seats[i].bot && now - seats[i].seen > 5f)
                        { seats.RemoveAt(i); if (seats.Count < MaxSeats) seats.Add(EmptySeat()); }
                var list = new List<string>();
                foreach (var s in seats) if (!SeatEmpty(s)) list.Add(s.id + "," + s.ch + "," + (s.bot ? 1 : 0) + "," + System.Uri.EscapeDataString(s.name) + "," + System.Uri.EscapeDataString(s.av));
                var acks = new List<string>();
                foreach (var kv in lastRpcInputSeq) acks.Add(kv.Key + ":" + kv.Value);
                Net.Send("L|" + (netStarted ? 1 : 0) + "|" + (netDoubles ? 1 : 0) + "|" + selMap + "|" +
                         maxTouches + "|" + string.Join(";", list) + "|" + selDiff + "|" + selShuttle + "|" + netPingMs + "|" + bestOf + "|" + Net.LocalPlayerRaw + "|1|" + string.Join(";", acks) + "|r115");
            }
            else Net.Send("H|" + netId + "|" + selChar + "|" + System.Uri.EscapeDataString(playerName) + "|" + System.Uri.EscapeDataString(MyAvatarUrl) + "|" + Net.LocalPlayerRaw + "|1|" + netPingMs + "|" + lastRpcSnapSeq + "|r115"); // gửi cả trong trận: cập nhật PlayerRef sau reconnect + ack snapshot RPC
        }
        if (!netStarted)
        {
            netStatus = Net.Connected ? netStatus : LS1("Đang nối máy chủ... ({0})", "Connecting to server... ({0})", NetStatusTextAt(0), NetStatusTextAt(1), NetStatusTextAt(2), NetStatusTextAt(3));
            // khách trong sảnh: nối được máy chủ mà mãi không thấy chủ phòng thì báo rõ
            if (!netHost && Net.Connected && now - hostSeen > 8f)
                netAlert = LS("Không thấy chủ phòng — mã phòng có thể sai hoặc chủ phòng đã thoát", "Host not found — wrong code or host left");
            else if (!netHost && Net.Connected && netAlert.Contains("Không thấy")) netAlert = "";
            return;
        }
        if (screen != Scr.Match && screen != Scr.VS) { hostSeen = now; foreach (var s in seats) s.seen = s.active = now; return; }
        if (!netHost) ApplySnapInterpolation(now);

        bool touching = Input.anyKey || Input.touchCount > 0;
        touched |= touching;
        if (netHost)
        {
            // treo máy quá 10s hoặc rớt mạng quá 6s -> bot thay; bấm lại là lấy lại quyền
            if (touching && seats.Count > 0) seats[0].active = now;
            for (int i = 0; i < seats.Count && i < players.Count; i++)
            {
                if (seats[i].bot || SeatEmpty(seats[i])) continue;
                bool idle = now - seats[i].active > IdleLimit || (i > 0 && now - seats[i].seen > 6f);
                if (idle == players[i].isAI) continue;
                players[i].isAI = idle; players[i].aiHasPlan = false; players[i].aiDecided = false;
                Toast(idle ? LS1("{0} treo máy — máy đánh thay", "{0} idle — bot takes over", HeroNameAt(players[i].charIdx, 0), HeroNameAt(players[i].charIdx, 1), HeroNameAt(players[i].charIdx, 2), HeroNameAt(players[i].charIdx, 3)) : LS1("{0} đã quay lại", "{0} is back", HeroNameAt(players[i].charIdx, 0), HeroNameAt(players[i].charIdx, 1), HeroNameAt(players[i].charIdx, 2), HeroNameAt(players[i].charIdx, 3)));
            }
            // bot thay người giao cầu (đội bạn: đội kia đã có sẵn trong UpdateMatch)
            var server = Server(serveTeam);
            if (serveTeam == 0 && phase == "serve" && server != null && server.isAI && phaseT > 1.6f && pendPlayer == null)
                DoKick(server, OpenTarget(server, .55f), .55f, "serve");
        }
        else if (now - hostSeen > 30f) { Toast(LS("Chủ phòng đã rời trận hoặc mất kết nối quá lâu", "Host left or disconnected too long")); LeaveOnline(); screen = Scr.Menu; return; }
        else if (Net.Connected && now - hostSeen > 4f)
            // mạng của mình vẫn tốt mà không có dữ liệu chủ phòng: nhiều khả năng chủ phòng đã thoát/rớt mạng
            netAlert = LS1("Mất tín hiệu chủ phòng {0} — chủ phòng có thể đã rời trận, đang chờ...", "Lost host signal {0} — host may have left, waiting...", (int)(now - hostSeen) + "s · " + Mathf.Max(0, 30 - (int)(now - hostSeen)) + "s");
        else if (Net.Connected && netAlert.Contains("Mất tín hiệu")) netAlert = "";

        if (me == null) return;
        if (!netHost)
        {
            // Input khách 30Hz khi di chuyển/chạm qua RPC unreliable targeted
            // chỉ tới chủ phòng; đứng yên chỉ heartbeat 4 lần/giây. Chủ phòng
            // bản cũ (chưa báo RPC trong gói L) thì lui về reliable như trước.
            inputTimer -= Time.unscaledDeltaTime;
            if (inputTimer > 0f) return;
            inputTimer = 1f / 30f;
            bool moved = Vector3.Distance(me.pos, lastSentPos) > .01f;
            if (moved || touched || now - lastSentT > .25f)
            {
                Vector3 vel = now > lastSentT ? (me.pos - lastSentPos) / Mathf.Max(.001f, now - lastSentT) : Vector3.zero;
                vel = Vector3.ClampMagnitude(vel, 8f);
                int iseq = ++snapSeq;
                // Chỉ tin RPC input khi chủ phòng ack tươi qua gói L; chưa
                // ack thì reliable + thăm dò RPC 1Hz như snapshot.
                bool rpcFresh = hostRpc && now - hostInputAckAt < 2.5f && iseq - hostInputAckSeq < 120;
                if (!rpcFresh) inputTimer = 1f / 20f;
                if (!rpcFresh || !Net.SendInputRpc(hostPref, netId, me.pos.x, me.pos.z, touched, iseq, vel.x, vel.z))
                {
                    if (hostRpc && now - inputProbeAt > 1f)
                    {
                        inputProbeAt = now;
                        Net.SendInputRpc(hostPref, netId, me.pos.x, me.pos.z, touched, iseq, vel.x, vel.z);
                    }
                    Net.Send("I|" + netId + "|" + Q(me.pos.x) + "|" + Q(me.pos.z) + "|" + (touched ? 1 : 0) + "|" + iseq + "|" + Q(vel.x) + "|" + Q(vel.z));
                }
                lastSentPos = me.pos; lastSentVel = vel; lastSentT = now;
            }
            touched = false; return;
        }
        // Snapshot chủ phòng: rally 30Hz, giao cầu/chờ điểm 15Hz qua RPC
        // unreliable targeted (gói nhỏ, không còn nghẽn reliable như trước),
        // relay mà interpolation phía khách vẫn mượt.
        netTimer -= Time.unscaledDeltaTime;
        if (netTimer > 0f) return;
        netTimer = phase == "rally" ? 1f / 30f : 1f / 15f;
        int sseq = ++snapSeq;
        int pn = Mathf.Min(players.Count, 4);
        for (int i = 0; i < pn; i++)
        {
            var p = players[i]; int b = i * 5;
            snapPlayerData[b] = p.pos.x; snapPlayerData[b + 1] = p.pos.z;
            snapPlayerData[b + 2] = p.jumpY; snapPlayerData[b + 3] = p.clipT;
            snapPlayerData[b + 4] = p.isAI ? 1f : 0f; snapClips[i] = p.clip;
        }
        string fallback = null; bool broadcastFallback = false;
        for (int i = 1; i < seats.Count; i++)
        {
            var s = seats[i];
            if (SeatEmpty(s) || s.bot) continue;
            // Chỉ tin đường RPC khi khách đã ack snapshot RPC tươi (gói H
            // 1Hz báo seq mới nhất). Chưa ack/ack cũ >2,5s: gửi snapshot
            // reliable targeted như trước và thăm dò RPC 1Hz; ack tươi trở
            // lại thì quay về RPC unreliable. Video v1.14.0 cho thấy RPC
            // có thể không tới mà không báo lỗi, khách kẹt giao cầu cả trận.
            bool rpcFresh = s.rpc && now - s.rpcAckAt < 2.5f && sseq - s.rpcAckSeq < 120;
            if (rpcFresh && Net.SendSnapshotRpc(s.pref, sseq, shuttlePos, shuttleVel, scoreMe, scoreAi,
                    NetRpc.PhaseCode(phase), serveTeam, shuttleLive, touches, lastTouchTeam,
                    netPingMs, setsMe, setsAi, flightFxKind, flightFxHero, flightFxPower,
                    flightFxPerfect, flightFxSerial, pn, snapPlayerData, snapClips)) continue;
            if (s.rpc && now - s.rpcProbeAt > 1f)
            {
                s.rpcProbeAt = now;
                Net.SendSnapshotRpc(s.pref, sseq, shuttlePos, shuttleVel, scoreMe, scoreAi,
                    NetRpc.PhaseCode(phase), serveTeam, shuttleLive, touches, lastTouchTeam,
                    netPingMs, setsMe, setsAi, flightFxKind, flightFxHero, flightFxPower,
                    flightFxPerfect, flightFxSerial, pn, snapPlayerData, snapClips);
            }
            // Reliable tới đúng PlayerRef nếu đã biết, chưa biết thì
            // broadcast một lần (khách mới bỏ bản trùng theo seq).
            if (now - s.relAt < .045f) continue; // reliable dồn 30Hz dễ nghẽn relay
            s.relAt = now;
            if (fallback == null)
            {
                var pos = new List<string>();
                foreach (var p in players) pos.Add(string.Join(",", Q(p.pos.x), Q(p.pos.z), Q(p.jumpY), p.clip, Q(p.clipT), p.isAI ? "1" : "0"));
                fallback = string.Join("|", "S", Q(shuttlePos.x), Q(shuttlePos.y), Q(shuttlePos.z),
                    Q(shuttleVel.x), Q(shuttleVel.y), Q(shuttleVel.z), scoreMe.ToString(), scoreAi.ToString(),
                    phase, serveTeam.ToString(), shuttleLive ? "1" : "0", string.Join(";", pos), touches.ToString(), lastTouchTeam.ToString(), netPingMs.ToString(), setsMe.ToString(), setsAi.ToString(),
                    flightFxKind, flightFxHero.ToString(), Q(flightFxPower), flightFxPerfect ? "1" : "0", flightFxSerial.ToString(), sseq.ToString());
            }
            if (s.pref > 0) Net.SendReliableTo(s.pref, fallback);
            else broadcastFallback = true;
        }
        if (broadcastFallback) Net.Send(fallback);
    }

    // Gói RPC bị bỏ khỏi hàng chờ (đã có bản mới hơn) vẫn phải tính ack,
    // nếu không đường RPC có thể không bao giờ được nhận lại.
    void NoteRpcAck(string m)
    {
        if (!m.EndsWith("|rpc")) return;
        var f = m.Split('|');
        if (f[0] == "S" && f.Length > 24 && int.TryParse(f[23], out int sn)) { if (sn > lastRpcSnapSeq) lastRpcSnapSeq = sn; }
        else if (f[0] == "I" && f.Length > 8 && int.TryParse(f[5], out int isq) &&
                 (!lastRpcInputSeq.TryGetValue(f[1], out int oldAck) || isq > oldAck)) lastRpcInputSeq[f[1]] = isq;
    }

    // Bù trễ chạm cầu cho khách: khách bấm dựa trên hình đã cũ ~nửa ping
    // khứ hồi, chủ phòng xét trên trạng thái mới hơn nên hay hụt oan.
    // Nới tầm chạm/độ cao theo ping khách (tối đa +0.45m), vẫn giữ phía sân.
    bool CanPlayerTouchLag(Player p, string kind, int guestPing)
    {
        if (phase != "rally" || !shuttleLive || p == null || guestPing <= 120) return false;
        float extra = Mathf.Clamp((guestPing - 120) * .0015f, 0f, .45f);
        if (p.team == 0 && shuttlePos.z < -.55f - extra) return false;
        if (p.team == 1 && shuttlePos.z > .55f + extra) return false;
        float maxY = (kind == "receive" || kind == "chest" ? 1.58f :
                     kind == "juggle" ? 1.72f :
                     kind == "jump" || kind == "fire" || kind == "slam" ? 2.15f :
                     kind == "sweep" || kind == "cup" ? 2.05f : 1.90f) + extra;
        return TouchDistance(p) <= TouchRadius(p, kind) + extra &&
               shuttlePos.y >= .05f && shuttlePos.y <= maxY;
    }

    void OnNet(string[] a)
    {
        float now = Time.unscaledTime;
        if (netHost)
        {
            if (a.Length < 2 || a[1] == netId) return;
            int k = seats.FindIndex(s => s.id == a[1]);
            if (k >= 0) seats[k].seen = now;
            if (a[0] == "H" && a.Length > 2)
            {
                if (!rosterWarned && (a.Length <= 9 || a[9] != "r1158"))
                { rosterWarned = true; Toast(LS("Khách khác phiên bản hero — nên cập nhật cùng bản v1.15.5", "Guest has a different hero version — update to v1.15.5")); }
                if (kickedIds.Contains(a[1])) { if (!netStarted) Net.Send("K|" + a[1] + "|" + netId); return; }
                int ch = Mathf.Clamp(int.Parse(a[2]), 0, Chars.Length - 1);
                string nm = a.Length > 3 ? System.Uri.UnescapeDataString(a[3]) : "", pic = a.Length > 4 ? System.Uri.UnescapeDataString(a[4]) : "";
                int pref = 0; bool rpc = a.Length > 6 && a[6] == "1" && int.TryParse(a[5], out pref) && pref > 0;
                if (k >= 0) { seats[k].ch = ch; seats[k].name = nm; seats[k].av = pic; if (rpc) { seats[k].pref = pref; seats[k].rpc = true; } if (a.Length > 7 && int.TryParse(a[7], out int gp)) seats[k].ping = gp;
                    if (a.Length > 8 && int.TryParse(a[8], out int ack) && ack > seats[k].rpcAckSeq) { seats[k].rpcAckSeq = ack; seats[k].rpcAckAt = now; } }
                else if (netStarted) return; // trong trận không xếp ghế mới, chỉ cập nhật PlayerRef ở trên
                else
                {
                    var joined = new Seat { id = a[1], ch = ch, seen = now, name = nm, av = pic, pref = rpc ? pref : 0, rpc = rpc };
                    int at = SeatHuman(joined);
                    if (at >= 0)
                    {
                        Toast(LS1("{0} đã vào phòng — trận online!", "{0} joined — online match!",
                            string.IsNullOrEmpty(nm) ? "Người chơi" : DisplayPlayerName(nm),
                            string.IsNullOrEmpty(nm) ? "Player" : DisplayPlayerName(nm),
                            string.IsNullOrEmpty(nm) ? "玩家" : DisplayPlayerName(nm),
                            string.IsNullOrEmpty(nm) ? "プレイヤー" : DisplayPlayerName(nm)));
                        netHelloT = 0f;
                    }
                }
                return;
            }
            if (a[0] == "Q" && k > 0)
            {
                if (netStarted) seats[k].seen = -99f;
                else { bool full = seats.Count >= MaxSeats; seats.RemoveAt(k); if (full) seats.Add(EmptySeat()); }
                return;
            }
            if (k < 1 || k >= players.Count || !netStarted || PointLocked) return;
            var p = players[k];
            float m = (k & 1) == 1 ? -1f : 1f; // đội bên kia thì lật sân
            if (a[0] == "A" || a.Length > 4 && a[0] == "I" && a[4] == "1") { seats[k].active = now; p.isAI = false; }
            if (a[0] == "I" && a.Length > 3 && !p.isAI)
            {
                if (a.Length > 5 && int.TryParse(a[5], out int iseq))
                {
                    if (a.Length > 8 && a[8] == "rpc" &&
                        (!lastRpcInputSeq.TryGetValue(a[1], out int oldAck) || iseq > oldAck)) lastRpcInputSeq[a[1]] = iseq;
                    if (lastInputSeq.TryGetValue(a[1], out int old) && iseq <= old) return;
                    lastInputSeq[a[1]] = iseq;
                }
                Vector3 gp = new Vector3(m * U(a[2]), 0f, m * U(a[3]));
                Vector3 gv = a.Length > 7 ? new Vector3(m * U(a[6]), 0f, m * U(a[7])) : Vector3.zero;
                guestVel[a[1]] = gv;
                // Dự đoán tới hiện tại: tuổi gói input = nửa (ping khách +
                // ping chủ) qua relay. Trước đây chỉ lấy nửa ping chủ nên
                // thiếu ~95ms ở ping khách 320ms, khách luôn bị thấy chậm.
                int guestPing = seats[k].ping > 0 ? seats[k].ping : DisplayPingMs;
                float ahead = Mathf.Clamp((guestPing + Mathf.Max(0, netPingMs)) * .0005f, 0f, .20f);
                p.pos = gp + gv * ahead;
                p.moveAmt = Mathf.Lerp(p.moveAmt, gv.sqrMagnitude > .04f ? .8f : 0f, .5f);
            }
            else if (a[0] == "A" && a.Length > 5)
            {
                string kind = a[2];
                var target = new Vector3(m * P(a[3]), .05f, m * P(a[4]));
                float power = P(a[5]);
                bool perfect = a.Length > 6 && a[6] == "1";
                string fxKind = a.Length > 7 ? a[7] : "";
                int fxHero = -1; if (a.Length > 8) int.TryParse(a[8], out fxHero);
                // Khách tung ultimate: fxKind gắn "+ulti" để host phát đúng
                // clip 12_Ultimate, fxKind gốc vẫn dùng cho hiệu ứng bay.
                string clipOverride = "";
                if (fxKind.EndsWith("+ulti")) { clipOverride = "ultimate"; fxKind = fxKind.Substring(0, fxKind.Length - 5); }
                if (kind == "block")
                {
                    // khách chắn lưới: chủ phòng kiểm tra rồi mới đổi hướng cầu
                    if (phase == "rally" && lastTouchTeam != p.team && Mathf.Abs(p.pos.z) < 1.2f && shuttlePos.y > 1.15f && TouchDistance(p) <= 1f)
                    {
                        PlayClip(p, "block"); p.jumpV = 3.2f;
                        shuttleVel = new Vector3(shuttleVel.x * .25f, 1.5f, p.team == 0 ? -2.8f : 2.8f);
                        lastTouchTeam = p.team; touches = 1; KickSound(false, .85f);
                        StartFlightFx(p, shuttlePos, .85f, "block", false, fxHero);
                    }
                }
                else if (phase == "serve")
                {
                    if (serveTeam == p.team && p == Server(p.team)) DoKick(p, target, Mathf.Max(power, .45f), "serve", fxHero, fxKind, clipOverride);
                }
                else if (CanPlayerTouch(p, kind) || CanPlayerTouchLag(p, kind, seats[k].ping))
                {
                    bool soft = kind == "juggle" || kind == "receive" || kind == "chest";
                    if (kind == "jump" || kind == "fire" || kind == "slam") p.jumpV = 4.2f;
                    else if (kind == "sweep" || kind == "cup") p.jumpV = 3.2f;
                    pendPerfect = perfect;
                    // kind sweep/cup/counter/serve đi thẳng qua DoKick như
                    // host tự đánh: quỹ đạo/FX/clip đồng bộ hai máy.
                    DoKick(p, soft ? FootPoint(p) : target, soft ? .38f : power, kind, fxHero, fxKind, clipOverride);
                }
            }
            return;
        }

        // Chủ phòng đá khách: K|<netId khách>|<netId chủ phòng>. Chỉ xử lý
        // khi đúng mình và đúng chủ phòng đang theo (ghế 0 trong gói L);
        // bản cũ không hiểu gói K nên tự bỏ qua. Khách khác cũng bỏ qua.
        if (a[0] == "K" && a.Length > 2 && a[1] == netId &&
            seats.Count > 0 && seats[0].id == a[2] && !netStarted)
        {
            if (PlayerPrefs.GetString("lastRoom", "") == netCode) PlayerPrefs.DeleteKey("lastRoom");
            Toast(LS("Bạn đã bị chủ phòng mời ra khỏi phòng", "You were removed from the room by the host"));
            LeaveOnline(false); screen = Scr.Menu;
            return;
        }
        if (a[0] == "L" && a.Length > 5)
        {
            hostSeen = now;
            if (!rosterWarned && (a.Length <= 13 || a[13] != "r1158"))
            { rosterWarned = true; Toast(LS("Chủ phòng khác phiên bản hero — nên cập nhật cùng bản v1.15.5", "Host has a different hero version — update to v1.15.5")); }
            if (a.Length > 11 && a[11] == "1" && int.TryParse(a[10], out int hp) && hp > 0) { hostPref = hp; hostRpc = true; }
            if (a.Length > 12)
                foreach (var item in a[12].Split(';'))
                {
                    var f = item.Split(':');
                    if (f.Length == 2 && f[0] == netId && int.TryParse(f[1], out int ack) && ack > hostInputAckSeq)
                    { hostInputAckSeq = ack; hostInputAckAt = now; }
                }
            // đồng bộ map kể cả khi gói L tới sau lúc trận đã bắt đầu
            int map = Mathf.Clamp(int.Parse(a[3]), 0, World.Themes.Length - 1);
            if (map != selMap) { selMap = map; RebuildMap(); }
            if (netStarted)
            {
                // chủ phòng đã về phòng chờ: khách xem xong kết quả thì về theo
                if (a[1] == "0" && screen == Scr.Win) BackToRoom();
                return;
            }
            if (a[1] == "0") waitHostLobby = false;
            netDoubles = a[2] == "1";
            maxTouches = int.Parse(a[4]);
            if (a.Length > 6) selDiff = Mathf.Clamp(int.Parse(a[6]), 0, DiffNames.Length - 1);
            if (a.Length > 7) selShuttle = Mathf.Clamp(int.Parse(a[7]), 0, ShuttleNames.Length - 1);
            if (a.Length > 8) int.TryParse(a[8], out hostPingMs); // bản cũ không gửi trường này
            if (a.Length > 9) bestOf = a[9] == "3" ? 3 : 1;
            seats.Clear();
            foreach (var item in a[5].Split(';'))
            {
                var f = item.Split(',');
                seats.Add(new Seat { id = f[0], ch = Mathf.Clamp(int.Parse(f[1]), 0, Chars.Length - 1), bot = f.Length > 2 && f[2] == "1",
                    name = f.Length > 3 ? System.Uri.UnescapeDataString(f[3]) : "", av = f.Length > 4 ? System.Uri.UnescapeDataString(f[4]) : "" });
            }
            mySeat = seats.FindIndex(s => s.id == netId);
            netStatus = mySeat >= 0 ? LS("Đã vào sảnh — chờ chủ phòng bắt đầu", "In lobby — waiting for host") : LS("Phòng đầy hoặc đang vào...", "Room full or joining...");
            if (a[1] == "1" && mySeat > 0 && !waitHostLobby)
            {
                netStarted = true; StartMatch();
                PlayerPrefs.SetString("lastRoom", netCode); PlayerPrefs.Save();
            }
        }
        else if (a[0] == "S" && netStarted && a.Length > 14)
        {
            if (a.Length > 23 && int.TryParse(a[23], out int sseq))
            {
                if (a.Length > 24 && a[24] == "rpc" && sseq > lastRpcSnapSeq) lastRpcSnapSeq = sseq;
                if (sseq <= lastSnapSeq) return;
                lastSnapSeq = sseq;
            }
            hostSeen = now;
            bool flip = (mySeat & 1) == 1;
            float m = flip ? -1f : 1f;
            // vị trí không gán thẳng nữa: xếp vào buffer để interpolation render trễ ~100ms
            var snap = new Snap
            {
                t = now,
                shuttle = new Vector3(m * U(a[1]), U(a[2]), m * U(a[3])),
                vel = new Vector3(m * U(a[4]), U(a[5]), m * U(a[6])),
                pos = new Vector3[players.Count], jumpY = new float[players.Count],
                moveAmt = new float[players.Count], has = new bool[players.Count]
            };
            var prev = snapBuf.Count > 0 ? snapBuf[snapBuf.Count - 1] : null;
            // reset giao cầu / cầu nhảy quá xa / mất gói lâu: bỏ buffer cũ để snap thẳng,
            // tránh cầu bị kéo lê qua vị trí reset
            if (prev != null && (now - prev.t > .4f || Vector3.Distance(prev.shuttle, snap.shuttle) > 3f ||
                (a[9] == "serve" && lastSnapPhase == "point"))) snapBuf.Clear();
            lastSnapPhase = a[9];
            if (a.Length > 17) // số ván theo góc nhìn của máy này
            { setsMe = int.Parse(a[flip ? 17 : 16]); setsAi = int.Parse(a[flip ? 16 : 17]); }
            int newMe = int.Parse(a[flip ? 8 : 7]), newAi = int.Parse(a[flip ? 7 : 8]);
            if (a[9] == "point" && phase != "point" && phase != "over" && (newMe != scoreMe || newAi != scoreAi))
            {
                int team = newMe > scoreMe ? 0 : 1;
                scoreMe = newMe; scoreAi = newAi;
                if (team == 0) scoreMe--; else scoreAi--;
                AwardPoint(team, team == 0 ? LS("ĂN ĐIỂM!", "POINT!") : LS("MẤT ĐIỂM", "POINT LOST"));
            }
            else { scoreMe = newMe; scoreAi = newAi; }
            if (phase != "point" && phase != "over") phase = a[9];
            serveTeam = flip ? 1 - int.Parse(a[10]) : int.Parse(a[10]);
            shuttleLive = a[11] == "1";
            if (a.Length > 15) int.TryParse(a[15], out hostPingMs);
            touches = int.Parse(a[13]);
            int last = int.Parse(a[14]);
            lastTouchTeam = flip && last >= 0 ? 1 - last : last;
            var all = a[12].Split(';');
            for (int s = 0; s < all.Length; s++)
            {
                int i = s ^ mySeat; // ghế của chủ phòng -> vị trí trên máy này
                if (i >= players.Count) continue;
                var f = all[s].Split(',');
                // nhân vật của mình: giữ điều khiển local, không qua interpolation;
                // chỉ theo chủ phòng khi bot đang đánh thay
                if (i == 0 && (f.Length < 6 || f[5] != "1" || Input.anyKey || Input.touchCount > 0)) continue;
                var next = new Vector3(m * U(f[0]), 0f, m * U(f[1]));
                if (i == 0)
                {
                    players[i].moveAmt = Vector3.Distance(players[i].pos, next) > .015f ? .8f : 0f;
                    players[i].pos = next;
                    players[i].jumpY = U(f[2]);
                }
                else
                {
                    snap.has[i] = true; snap.pos[i] = next; snap.jumpY[i] = U(f[2]);
                    snap.moveAmt[i] = prev != null && i < prev.pos.Length && prev.has[i] &&
                        Vector3.Distance(prev.pos[i], next) > .015f ? .8f : 0f;
                }
                float ct = U(f[4]);
                if (f[3] != "" && (players[i].clip != f[3] || ct < players[i].clipT - .2f)) PlayClip(players[i], f[3]);
            }
            // Hiệu ứng bay quả cầu từ chủ phòng (trường phụ, bản cũ không gửi):
            // serial đổi = có cú chạm mới, bật đúng vệt/hạt của kiểu đá đó.
            if (a.Length > 22 && int.TryParse(a[22], out int fxSerial) && fxSerial != lastNetFlightSerial)
            {
                lastNetFlightSerial = fxSerial;
                string fxKind = a[18];
                if (fxKind != "" && phase != "point" && phase != "over")
                {
                    Player toucher = null; float best = 1e9f;
                    foreach (var pl in players)
                    {
                        if (lastTouchTeam >= 0 && pl.team != lastTouchTeam) continue;
                        float d = Vector3.Distance(pl.pos, snap.shuttle);
                        if (d < best) { best = d; toucher = pl; }
                    }
                    // Cú chạm của chính mình đã bật hiệu ứng local lúc bấm nút.
                    if (!(toucher == me && flightFxKind != "" && flightFxT < .45f))
                    {
                        int fxHero = -1; int.TryParse(a[19], out fxHero);
                        StartFlightFx(toucher, snap.shuttle, U(a[20]), fxKind, a[21] == "1", fxHero);
                    }
                }
            }
            snapBuf.Add(snap);
            while (snapBuf.Count > 16) snapBuf.RemoveAt(0);
        }
    }

    void ApplySnapInterpolation(float now)
    {
        // sau điểm/cutscene thì replay và vật lý cục bộ tự lo, không chen vào
        if (snapBuf.Count == 0 || phase == "point" || phase == "over" || cutStage >= 0) return;
        // Snapshot tới nơi đã cũ ~nửa ping khứ hồi (ping 320ms = trạng thái
        // cách đây ~160ms). Render lùi thêm như trước làm cầu chậm ~230ms so
        // với thật. Nay ngoại suy tới hiện tại: đích render = lúc nhận gói
        // mới nhất + tuổi gói, trừ 30ms đệm jitter; cầu chạy StepShuttle
        // (drag/trọng lực) từ snapshot mới nhất, người remote chạy theo vận
        // tốc suy từ hai snapshot cuối. Ping thấp thì gần như interpolation cũ.
        float oneWay = Mathf.Clamp(DisplayPingMs * .0005f, 0f, .20f);
        var last = snapBuf[snapBuf.Count - 1];
        float targetT = now + oneWay - .03f; // thời điểm trạng thái muốn vẽ, theo đồng hồ lúc nhận gói
        if (targetT <= last.t)
        {
            float renderT = targetT;
            while (snapBuf.Count > 1 && snapBuf[1].t <= renderT) snapBuf.RemoveAt(0);
            var a0 = snapBuf[0];
            if (renderT <= a0.t || snapBuf.Count == 1) { ApplySnap(a0, a0, 0f, true, true); return; }
            var b = snapBuf[1];
            float alpha = Mathf.Clamp01((renderT - a0.t) / Mathf.Max(.001f, b.t - a0.t));
            ApplySnap(a0, b, alpha, true, true);
            return;
        }
        float ex = Mathf.Min(targetT - last.t, .25f);
        if (pendPlayer == null && phase == "rally")
        {
            Vector3 p = last.shuttle, v = last.vel; float magT = 0f;
            int sub = Mathf.Clamp(Mathf.CeilToInt(ex * 120f), 1, 30);
            float sdt = ex / sub;
            for (int i = 0; i < sub; i++) StepShuttle(ref p, ref v, sdt, 0f, ref magT);
            // cầu ngoại suy chạm đất thì giữ trên mặt sân, chờ snapshot điểm
            if (p.y < .12f) p.y = .12f;
            shuttlePos = p; shuttleVel = v;
        }
        var prev = snapBuf.Count > 1 ? snapBuf[snapBuf.Count - 2] : null;
        float snapDt = prev != null ? Mathf.Max(.001f, last.t - prev.t) : 1f;
        for (int i = 1; i < players.Count && i < last.pos.Length; i++)
        {
            if (!last.has[i]) continue;
            Vector3 pos = last.pos[i];
            if (prev != null && i < prev.pos.Length && prev.has[i])
            {
                Vector3 vel = (last.pos[i] - prev.pos[i]) / snapDt;
                vel = Vector3.ClampMagnitude(vel, 6f);
                pos += vel * ex;
            }
            players[i].pos = pos;
            players[i].jumpY = last.jumpY[i];
            players[i].moveAmt = last.moveAmt[i];
        }
    }

    void ApplySnap(Snap a0, Snap b, float alpha, bool applyShuttle, bool moving)
    {
        if (applyShuttle && pendPlayer == null)
        {
            shuttlePos = Vector3.Lerp(a0.shuttle, b.shuttle, alpha);
            shuttleVel = Vector3.Lerp(a0.vel, b.vel, alpha);
        }
        for (int i = 1; i < players.Count; i++)
        {
            if (i >= a0.has.Length || i >= b.has.Length || !a0.has[i] || !b.has[i]) continue;
            players[i].pos = Vector3.Lerp(a0.pos[i], b.pos[i], alpha);
            players[i].jumpY = Mathf.Lerp(a0.jumpY[i], b.jumpY[i], alpha);
            players[i].moveAmt = moving ? b.moveAmt[i] : 0f;
        }
    }

    void SetupOnlinePlayers()
    {
        snapBuf.Clear(); lastSnapPhase = ""; lastSnapSeq = -1; lastRpcSnapSeq = -1;
        hostInputAckSeq = -1; hostInputAckAt = -99f; inputProbeAt = -99f;
        foreach (var s in seats) { s.rpcAckSeq = -1; s.rpcAckAt = -99f; s.rpcProbeAt = -99f; s.relAt = -99f; }
        players.Clear();
        var homes = new[] { new Vector3(.7f, 0, 3.1f), new Vector3(0, 0, -2.9f),
                            new Vector3(-1.1f, 0, 1.5f), new Vector3(1.1f, 0, -1.5f) };
        if (!netDoubles) homes[0] = new Vector3(0, 0, 2.9f);
        int hostChar = seats[0].ch;
        for (int i = 0; i < (netDoubles ? 4 : 2); i++)
        {
            int s = i ^ mySeat;
            bool human = s < seats.Count && !seats[s].bot && !SeatEmpty(seats[s]);
            var p = MakePlayer(s < seats.Count && !SeatEmpty(seats[s]) ? seats[s].ch : (hostChar + s) % Chars.Length, i & 1,
                               !human, s >= 2, homes[mySeat >= 2 ? i ^ 2 : i]);
            p.remote = human && i != 0;
            players.Add(p);
            if (i == 0) me = p;
        }
        foreach (var s in seats) s.seen = s.active = Time.unscaledTime;
        hostSeen = Time.unscaledTime;
    }

    int MaxSeats => netDoubles ? 4 : 2;
    bool HasHumanOpponent => seats.FindIndex(1, s => !s.bot && !SeatEmpty(s)) >= 0;
    bool HasEmptySeat
    {
        get
        {
            if (seats.Count < MaxSeats) return true;
            int e = seats.FindIndex(SeatEmpty);
            return e >= 0 && e < MaxSeats;
        }
    }
    // Còn mời thêm người thật được khi số người thật chưa đủ ghế của
    // chế độ (bot nhường ghế): 1v1 đủ 2 người / 2v2 đủ 4 người thì chặn.
    bool CanInviteMore => seats.FindAll(s => !s.bot && !SeatEmpty(s)).Count < MaxSeats;

    Seat NewBotSeat(int at) => new Seat
    {
        id = "bot" + System.Guid.NewGuid().ToString("N").Substring(0, 6),
        ch = (selChar + at) % Chars.Length, bot = true, name = "BOT"
    };

    void AddBot()
    {
        int e = seats.FindIndex(SeatEmpty);
        if (e >= 0 && e < MaxSeats) seats[e] = NewBotSeat(e);
        else if (seats.Count < MaxSeats) seats.Add(NewBotSeat(seats.Count));
        else return;
        netHelloT = 0f;
    }

    // Thêm bot vào đúng ghế trống được bấm (bệ dấu + trong lobby)
    void AddBotAt(int i)
    {
        if (!netHost || netStarted || i < 1 || i >= MaxSeats) return;
        while (seats.Count <= i) seats.Add(EmptySeat());
        if (!SeatEmpty(seats[i])) return;
        seats[i] = NewBotSeat(i);
        netHelloT = 0f;
    }

    // Bắt đầu trận: ghế trống (kể cả Seat rỗng) tự điền bot như cũ
    void FillSeatsWithBots()
    {
        for (int i = 0; i < MaxSeats; i++)
        {
            if (i >= seats.Count) seats.Add(NewBotSeat(i));
            else if (SeatEmpty(seats[i])) seats[i] = NewBotSeat(i);
        }
        if (seats.Count > MaxSeats) seats.RemoveRange(MaxSeats, seats.Count - MaxSeats);
        netHelloT = 0f;
    }

    // Xóa ghế rồi dồn ghế phía sau lên; danh sách đang đầy thì thêm
    // Seat rỗng ở cuối để các bệ ghế trống vẫn đúng vị trí
    void RemoveSeatCompress(int i)
    {
        bool full = seats.Count >= MaxSeats;
        seats.RemoveAt(i);
        if (full) seats.Add(EmptySeat());
        netHelloT = 0f;
    }

    // Host đá bot khỏi ghế; ghế phía sau dồn lên (đồng bộ qua gói L như thường)
    void KickBot(int i)
    {
        if (!netHost || netStarted || i < 1 || i >= seats.Count || !seats[i].bot) return;
        RemoveSeatCompress(i);
        Toast(LS("Đã đá máy khỏi phòng", "Bot removed"));
    }

    // Host đá khách người thật khỏi lobby: gửi gói K cho khách tự rời
    // về menu, xóa ghế ngay và chặn netId này vào lại cùng phòng.
    void KickGuest(int i)
    {
        if (!netHost || netStarted || i < 1 || i >= seats.Count ||
            seats[i].bot || SeatEmpty(seats[i])) return;
        string id = seats[i].id;
        string nm = string.IsNullOrEmpty(seats[i].name) ? L("Người chơi", "Player") : DisplayPlayerName(seats[i].name);
        kickedIds.Add(id);
        Net.Send("K|" + id + "|" + netId);
        RemoveSeatCompress(i);
        kickConfirmId = "";
        Toast(LS1("Đã mời {0} ra khỏi phòng", "Removed {0} from the room", nm));
    }

    // Xếp người thật mới vào: còn ghế trống thì ngồi ghế trống, đầy ghế mà
    // còn bot thì đá một bot nhường chỗ (ưu tiên ghế đối thủ 1/3), hết bot
    // thì phòng đầy thật. Trả chỉ số ghế hoặc -1.
    int SeatHuman(Seat joined)
    {
        int e = seats.FindIndex(SeatEmpty);
        if (e >= 0 && e < MaxSeats) { seats[e] = joined; return e; }
        if (seats.Count < MaxSeats) { seats.Add(joined); return seats.Count - 1; }
        int b = -1;
        for (int i = 1; i < seats.Count && i < MaxSeats; i += 2) if (seats[i].bot) { b = i; break; }
        if (b < 0) { int fb = seats.FindIndex(s => s.bot); if (fb >= 0 && fb < MaxSeats) b = fb; }
        if (b < 0) return -1;
        seats[b] = joined;
        return b;
    }

    // Đổi 1v1/2v2 trong lobby: về 1v1 chỉ được khi không có người thật ở
    // ghế 2/3 (bot ở đó bị cắt), lên 2v2 giữ nguyên ghế, trống thì chờ/+bot
    bool SetDoubles(bool two)
    {
        if (!netHost || netStarted || two == netDoubles) return two == netDoubles;
        if (!two)
        {
            for (int i = 2; i < seats.Count; i++) if (!seats[i].bot && !SeatEmpty(seats[i])) return false;
            if (seats.Count > 2) seats.RemoveRange(2, seats.Count - 2);
        }
        netDoubles = two;
        netHelloT = 0f;
        return true;
    }

    void StartLobby()
    {
        // chỉ có bot: chơi offline như cũ (tạm dừng, hướng dẫn, đấu lại, không cần mạng)
        if (seats.FindIndex(1, s => !s.bot && !SeatEmpty(s)) < 0)
        {
            bool two = netDoubles;
            lobbyBots = seats.ConvertAll(s => s.ch).ToArray(); // giữ đúng nhân vật như trong lobby
            LeaveOnline(); selMode = two ? 1 : 0; SavePrefs(); StartMatch();
        }
        else { netStarted = true; netHelloT = 0f; StartMatch(); }
    }

}
