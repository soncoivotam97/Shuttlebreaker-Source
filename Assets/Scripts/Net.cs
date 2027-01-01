using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using Fusion;
using Fusion.Photon.Realtime;
using Fusion.Sockets;
using UnityEngine;

// Phòng chơi online qua Photon Fusion 2.0.x (Shared Mode), vùng jp hoặc asia.
// Gói điều khiển (H/L/Q/K/A) đi reliable data như cũ. Snapshot S và input I
// đi static RPC unreliable có [RpcTarget] tới đúng một PlayerRef: khách chỉ
// gửi I cho chủ phòng, chủ phòng chỉ gửi S cho từng khách (không broadcast
// all-to-all, không gửi vòng lại chính mình). Static RPC trên
// SimulationBehaviour không cần NetworkObject/prefab đã spawn.
public static class Net
{
    public static readonly ConcurrentQueue<string> Inbox = new ConcurrentQueue<string>();
    public static volatile string Status = "off";
    static NetworkRunner runner;
    static int session; // tăng mỗi lần Connect/Disconnect để bỏ phiên cũ
    static int seq;

    public static bool Connected => runner != null && runner.IsRunning && Status == "connected";

    // PlayerRef của chính máy này (dạng encoded) để báo cho phía kia qua
    // gói reliable H/L, phía kia dùng nó làm đích [RpcTarget]. 0 = chưa nối.
    public static int LocalPlayerRaw => Connected ? runner.LocalPlayer.RawEncoded : 0;

    // Ping (ms) từ máy này tới máy chủ Photon (relay jp/asia), -1 khi chưa nối.
    // Shared Mode không có host thật trên Photon nên đây chưa gồm đoạn relay -> chủ phòng.
    public static int PingMs
    {
        get
        {
            if (!Connected) return -1;
            double rtt = runner.GetPlayerRtt(runner.LocalPlayer);
            return rtt > 0 ? (int)Math.Round(rtt * 1000.0) : -1;
        }
    }

    public static void Connect(string code)
    {
        Disconnect();
        while (Inbox.TryDequeue(out _)) { }
        Status = "connecting";
        Run("dacau-" + code.ToUpperInvariant(), session);
    }

    public static void Disconnect()
    {
        session++;
        var old = runner;
        runner = null; Status = "off";
        if (old != null) ShutdownAndDestroy(old);
    }

    // Shutdown là async: chờ đóng xong mới Destroy GameObject PhotonRunner,
    // tránh cắt ngang quá trình đóng và tránh rò runner sau nhiều lần reconnect.
    static async void ShutdownAndDestroy(NetworkRunner r)
    {
        if (r == null) return;
        var go = r.gameObject;
        try { await r.Shutdown(); } catch { }
        if (go != null) UnityEngine.Object.Destroy(go);
    }

    static async void Run(string room, int mine)
    {
        while (mine == session)
        {
            if (runner == null || !runner.IsRunning)
            {
                // Runner cũ còn sót (đã shutdown nhưng chưa dọn) thì dọn hẳn
                // trước khi tạo runner mới, không để GameObject rò mỗi lần nối lại.
                if (runner != null) { var stale = runner; runner = null; ShutdownAndDestroy(stale); }
                NetworkRunner r = null;
                GameObject go = null;
                try
                {
                    go = new GameObject("PhotonRunner");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    r = go.AddComponent<NetworkRunner>();
                    r.AddCallbacks(new Callbacks(mine));
                    runner = r;
                    var settings = PhotonAppSettings.Global.AppSettings.GetCopy();
                    // mã phòng bắt đầu bằng J = máy chủ Nhật, còn lại = Singapore (gần VN).
                    // Khách đọc từ mã nên luôn vào đúng máy chủ của chủ phòng.
                    settings.FixedRegion = room.StartsWith("dacau-J") ? "jp" : "asia";
                    var result = await r.StartGame(new StartGameArgs
                    {
                        GameMode = GameMode.Shared,
                        SessionName = room,
                        PlayerCount = 4,
                        CustomPhotonAppSettings = settings
                    });
                    if (mine != session) { ShutdownAndDestroy(r); return; }
                    if (result.Ok) Status = "connected";
                    else
                    {
                        Status = "error:" + result.ShutdownReason;
                        if (runner == r) runner = null;
                        ShutdownAndDestroy(r);
                    }
                }
                catch (Exception e)
                {
                    if (r != null && runner == r) runner = null;
                    if (mine != session) { ShutdownAndDestroy(r); return; }
                    Status = "error:" + e.GetType().Name;
                    Debug.LogException(e);
                    ShutdownAndDestroy(r);
                }
            }
            await Task.Delay(2000);
        }
    }

    // Nhận gói vào Inbox có giới hạn: burst lớn thì bỏ gói nhanh S/I cũ
    // (đã có bản mới hơn thay thế), không bao giờ bỏ gói điều khiển reliable.
    internal static void Enqueue(string payload)
    {
        if (Inbox.Count > 512 && (payload.StartsWith("S|") || payload.StartsWith("I|"))) return;
        Inbox.Enqueue(payload);
    }

    // Gói điều khiển reliable gửi mọi người còn lại (H/L/Q/K/A như cũ).
    public static void Send(string payload)
    {
        if (!Connected) return;
        var data = Encoding.UTF8.GetBytes(payload);
        var key = ReliableKey.FromInts(++seq, 0, 0, 0);
        foreach (var player in runner.ActivePlayers)
            if (player != runner.LocalPlayer) runner.SendReliableDataToPlayer(player, key, data);
    }

    // Reliable tới đúng một người: đường lui cho khách bản cũ chưa có RPC
    // nhưng đã biết PlayerRef, tránh broadcast snapshot cho cả phòng.
    public static void SendReliableTo(int targetRaw, string payload)
    {
        if (!Connected || targetRaw <= 0) return;
        var data = Encoding.UTF8.GetBytes(payload);
        var key = ReliableKey.FromInts(++seq, 0, 0, 0);
        runner.SendReliableDataToPlayer(PlayerRef.FromEncoded(targetRaw), key, data);
    }

    // Input khách -> chủ phòng qua RPC unreliable targeted. Trả false nếu
    // chưa nối/không biết đích để phía gọi tự lui về reliable.
    public static bool SendInputRpc(int targetRaw, string id, float x, float z, bool touched,
                                    int inputSeq, float vx, float vz)
    {
        if (!Connected || targetRaw <= 0) return false;
        NetRpc.RpcInput(runner, PlayerRef.FromEncoded(targetRaw), id, x, z, touched, inputSeq, vx, vz);
        return true;
    }

    // Snapshot chủ phòng -> một khách qua RPC unreliable targeted, tham số
    // có kiểu (Vector3/int/bool/mảng) thay vì chuỗi nối bằng '|'.
    // playerData: mỗi người 5 số [x, z, jumpY, clipT, isAI?1:0], clips song song.
    public static bool SendSnapshotRpc(int targetRaw, int snapSeq, Vector3 shuttle, Vector3 vel,
        int scoreMe, int scoreAi, int phaseCode, int serveTeam, bool live, int touches,
        int lastTouchTeam, int pingMs, int setsMe, int setsAi, string fxKind, int fxHero,
        float fxPower, bool fxPerfect, int fxSerial, int playerCount, float[] playerData, string[] clips)
    {
        if (!Connected || targetRaw <= 0) return false;
        NetRpc.RpcSnapshot(runner, PlayerRef.FromEncoded(targetRaw), snapSeq, shuttle, vel,
            scoreMe, scoreAi, phaseCode, serveTeam, live, touches, lastTouchTeam, pingMs,
            setsMe, setsAi, fxKind ?? "", fxHero, fxPower, fxPerfect, fxSerial,
            playerCount, playerData, clips);
        return true;
    }

    // RPC nhận được chỉ nhận khi đúng runner của phiên hiện tại, gói của
    // runner cũ sau reconnect bị bỏ thay vì chen vào trận mới.
    internal static bool IsCurrent(NetworkRunner r) => r != null && r == runner;

    class Callbacks : INetworkRunnerCallbacks
    {
        readonly int mine;
        public Callbacks(int id) { mine = id; }

        public void OnReliableDataReceived(NetworkRunner r, PlayerRef p, ReliableKey key, ArraySegment<byte> data)
        {
            if (mine == session) Enqueue(Encoding.UTF8.GetString(data.Array, data.Offset, data.Count));
        }
        public void OnShutdown(NetworkRunner r, ShutdownReason reason)
        {
            bool current = mine == session && r == runner;
            if (current) { runner = null; Status = "reconnecting"; }
            // Runner đã shutdown xong: dọn GameObject ngay cả khi phiên đã
            // đổi (Disconnect cũng dọn, Destroy hai lần vẫn an toàn).
            if (r != null && r.gameObject != null) UnityEngine.Object.Destroy(r.gameObject);
        }
        public void OnDisconnectedFromServer(NetworkRunner r, NetDisconnectReason reason)
        {
            if (mine != session || r != runner) return;
            Status = "reconnecting"; r.Shutdown();
        }

        public void OnReliableDataProgress(NetworkRunner r, PlayerRef p, ReliableKey key, float progress) { }
        public void OnPlayerJoined(NetworkRunner r, PlayerRef p) { }
        public void OnPlayerLeft(NetworkRunner r, PlayerRef p) { }
        public void OnObjectEnterAOI(NetworkRunner r, NetworkObject o, PlayerRef p) { }
        public void OnObjectExitAOI(NetworkRunner r, NetworkObject o, PlayerRef p) { }
        public void OnInput(NetworkRunner r, NetworkInput input) { }
        public void OnInputMissing(NetworkRunner r, PlayerRef p, NetworkInput input) { }
        public void OnConnectedToServer(NetworkRunner r) { }
        public void OnConnectRequest(NetworkRunner r, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
        public void OnConnectFailed(NetworkRunner r, NetAddress address, NetConnectFailedReason reason) { }
        public void OnUserSimulationMessage(NetworkRunner r, SimulationMessagePtr message) { }
        public void OnSessionListUpdated(NetworkRunner r, List<SessionInfo> list) { }
        public void OnCustomAuthenticationResponse(NetworkRunner r, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner r, HostMigrationToken token) { }
        public void OnSceneLoadDone(NetworkRunner r) { }
        public void OnSceneLoadStart(NetworkRunner r) { }
    }
}

// Static RPC unreliable cho snapshot/input. Nằm trên SimulationBehaviour nên
// không cần NetworkObject đã spawn; [RpcTarget] PlayerRef khiến chỉ đúng
// máy đích thực thi, InvokeLocal=false để máy gửi không tự nhận lại,
// TickAligned=false để không bị defer theo tick (seq tự bỏ gói cũ đến trễ).
// Phía nhận dựng lại đúng định dạng gói S/I cũ rồi đưa vào Net.Inbox để
// Game.Online xử lý như trước (latest-wins + seq vẫn áp dụng).
public class NetRpc : SimulationBehaviour
{
    static string Q(float v) => Mathf.RoundToInt(v * 100f).ToString(CultureInfo.InvariantCulture);
    static readonly string[] PhaseNames = { "idle", "serve", "rally", "point", "over" };
    public static int PhaseCode(string phase)
    {
        for (int i = 0; i < PhaseNames.Length; i++) if (PhaseNames[i] == phase) return i;
        return 0;
    }

    [Rpc(Channel = RpcChannel.Unreliable, InvokeLocal = false, TickAligned = false)]
    public static void RpcInput(NetworkRunner runner, [RpcTarget] PlayerRef target, string id,
        float x, float z, bool touched, int inputSeq, float vx, float vz)
    {
        if (!Net.IsCurrent(runner)) return;
        Net.Enqueue("I|" + id + "|" + Q(x) + "|" + Q(z) + "|" + (touched ? 1 : 0) +
                    "|" + inputSeq + "|" + Q(vx) + "|" + Q(vz) + "|rpc");
    }

    [Rpc(Channel = RpcChannel.Unreliable, InvokeLocal = false, TickAligned = false)]
    public static void RpcSnapshot(NetworkRunner runner, [RpcTarget] PlayerRef target, int snapSeq,
        Vector3 shuttle, Vector3 vel, int scoreMe, int scoreAi, int phaseCode, int serveTeam,
        bool live, int touches, int lastTouchTeam, int pingMs, int setsMe, int setsAi,
        string fxKind, int fxHero, float fxPower, bool fxPerfect, int fxSerial,
        int playerCount, float[] playerData, string[] clips)
    {
        if (!Net.IsCurrent(runner)) return;
        var pos = new List<string>();
        int n = Mathf.Min(playerCount, 4);
        for (int i = 0; i < n; i++)
        {
            int b = i * 5;
            if (playerData == null || b + 4 >= playerData.Length) break;
            string clip = clips != null && i < clips.Length ? clips[i] ?? "" : "";
            pos.Add(string.Join(",", Q(playerData[b]), Q(playerData[b + 1]), Q(playerData[b + 2]),
                                clip, Q(playerData[b + 3]), playerData[b + 4] > .5f ? "1" : "0"));
        }
        string phase = phaseCode >= 0 && phaseCode < PhaseNames.Length ? PhaseNames[phaseCode] : "idle";
        Net.Enqueue(string.Join("|", "S", Q(shuttle.x), Q(shuttle.y), Q(shuttle.z),
            Q(vel.x), Q(vel.y), Q(vel.z), scoreMe.ToString(), scoreAi.ToString(),
            phase, serveTeam.ToString(), live ? "1" : "0", string.Join(";", pos),
            touches.ToString(), lastTouchTeam.ToString(), pingMs.ToString(),
            setsMe.ToString(), setsAi.ToString(), fxKind ?? "", fxHero.ToString(),
            Q(fxPower), fxPerfect ? "1" : "0", fxSerial.ToString(), snapSeq.ToString(), "rpc"));
    }
}
