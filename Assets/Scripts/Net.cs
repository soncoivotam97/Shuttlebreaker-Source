using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Fusion;
using Fusion.Photon.Realtime;
using Fusion.Sockets;
using UnityEngine;

// Phòng chơi online qua Photon Fusion 2.0.x (Shared Mode), vùng jp hoặc asia.
// Giữ nguyên giao diện cũ: Connect / Disconnect / Send / Inbox / Status / Connected.
public static class Net
{
    public static readonly ConcurrentQueue<string> Inbox = new ConcurrentQueue<string>();
    public static volatile string Status = "off";
    static NetworkRunner runner;
    static int session; // tăng mỗi lần Connect/Disconnect để bỏ phiên cũ
    static int seq;

    public static bool Connected => runner != null && runner.IsRunning && Status == "connected";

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
        if (old != null) old.Shutdown();
    }

    static async void Run(string room, int mine)
    {
        while (mine == session)
        {
            if (runner == null || !runner.IsRunning)
            {
                NetworkRunner r = null;
                try
                {
                    var go = new GameObject("PhotonRunner");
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
                    if (mine != session) { if (r != null) await r.Shutdown(); return; }
                    if (result.Ok) Status = "connected";
                    else { Status = "error:" + result.ShutdownReason; runner = null; }
                }
                catch (Exception e)
                {
                    if (mine != session) return;
                    Status = "error:" + e.GetType().Name; runner = null;
                    Debug.LogException(e);
                    if (r != null) await r.Shutdown();
                }
            }
            await Task.Delay(2000);
        }
    }

    public static void Send(string payload)
    {
        if (!Connected) return;
        var data = Encoding.UTF8.GetBytes(payload);
        var key = ReliableKey.FromInts(++seq, 0, 0, 0);
        foreach (var player in runner.ActivePlayers)
            if (player != runner.LocalPlayer) runner.SendReliableDataToPlayer(player, key, data);
    }

    class Callbacks : INetworkRunnerCallbacks
    {
        readonly int mine;
        public Callbacks(int id) { mine = id; }

        public void OnReliableDataReceived(NetworkRunner r, PlayerRef p, ReliableKey key, ArraySegment<byte> data)
        {
            if (mine == session) Inbox.Enqueue(Encoding.UTF8.GetString(data.Array, data.Offset, data.Count));
        }
        public void OnShutdown(NetworkRunner r, ShutdownReason reason)
        {
            if (mine != session || r != runner) return;
            runner = null; Status = "reconnecting";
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
