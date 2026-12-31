using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// Real online friend rooms via public MQTT broker over secure WebSocket.
// Topic: dacau3d/room/<CODE>  payloads are plain text game messages.
public static class Net
{
    public static readonly ConcurrentQueue<string> Inbox = new ConcurrentQueue<string>();
    public static volatile string Status = "off";
    static ClientWebSocket ws;
    static CancellationTokenSource cts;
    static string topic;
    static readonly SemaphoreSlim sendLock = new SemaphoreSlim(1, 1);

    public static bool Connected => ws != null && ws.State == WebSocketState.Open;

    public static void Connect(string code)
    {
        Disconnect();
        while (Inbox.TryDequeue(out _)) { }
        topic = "dacau3d/room/" + code.ToUpperInvariant();
        Status = "connecting";
        cts = new CancellationTokenSource();
        Task.Run(() => Run(cts.Token));
    }

    public static void Disconnect()
    {
        try { cts?.Cancel(); } catch { }
        try { ws?.Dispose(); } catch { }
        ws = null; Status = "off";
    }

    static long lastRecv;
    static async Task Run(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await RunOnce(ct);
            if (ct.IsCancellationRequested) break;
            Status = "reconnecting";
            try { await Task.Delay(2000, ct); } catch { }
        }
    }

    static async Task RunOnce(CancellationToken ct)
    {
        try
        {
            ws?.Dispose();
            ws = new ClientWebSocket();
            ws.Options.AddSubProtocol("mqtt");
            await ws.ConnectAsync(new Uri("wss://broker.emqx.io:8084/mqtt"), ct);
            await SendRaw(ConnectPacket(), ct);
            var buf = new byte[65536];
            bool subscribed = false;
            while (!ct.IsCancellationRequested && ws.State == WebSocketState.Open)
            {
                var ms = new System.IO.MemoryStream();
                WebSocketReceiveResult r;
                do
                {
                    r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), ct);
                    if (r.MessageType == WebSocketMessageType.Close) return;
                    ms.Write(buf, 0, r.Count);
                } while (!r.EndOfMessage);
                lastRecv = DateTime.UtcNow.Ticks;
                var data = ms.ToArray();
                int i = 0;
                while (i < data.Length)
                {
                    int type = data[i] >> 4;
                    int len = 0, mult = 1, j = i + 1;
                    while (j < data.Length)
                    {
                        len += (data[j] & 127) * mult; mult *= 128;
                        if ((data[j++] & 128) == 0) break;
                    }
                    if (j + len > data.Length) break;
                    if (type == 2 && !subscribed) // CONNACK -> subscribe
                    {
                        subscribed = true; Status = "connected";
                        await SendRaw(SubscribePacket(topic), ct);
                        _ = KeepAlive(ws, ct);
                    }
                    else if (type == 3) // PUBLISH
                    {
                        int tlen = (data[j] << 8) | data[j + 1];
                        string payload = Encoding.UTF8.GetString(data, j + 2 + tlen, len - 2 - tlen);
                        Inbox.Enqueue(payload);
                    }
                    i = j + len;
                }
            }
        }
        catch (Exception e) { if (!ct.IsCancellationRequested) Status = "error:" + e.GetType().Name; }
    }

    // PINGREQ mỗi 30s để broker không cắt khi đang chờ trong sảnh
    static async Task KeepAlive(ClientWebSocket sock, CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested && sock.State == WebSocketState.Open)
            {
                await Task.Delay(10000, ct);
                if (DateTime.UtcNow.Ticks - lastRecv > TimeSpan.TicksPerSecond * 25) { sock.Abort(); return; }
                await SendRaw(new byte[] { 0xC0, 0x00 }, ct);
            }
        }
        catch { }
    }

    public static void Send(string payload)
    {
        if (!Connected) return;
        Task.Run(async () =>
        {
            try { await SendRaw(PublishPacket(topic, payload), CancellationToken.None); }
            catch { }
        });
    }

    static async Task SendRaw(byte[] packet, CancellationToken ct)
    {
        await sendLock.WaitAsync(ct);
        try
        {
            await ws.SendAsync(new ArraySegment<byte>(packet),
                WebSocketMessageType.Binary, true, ct);
        }
        finally { sendLock.Release(); }
    }

    static byte[] Frame(int header, List<byte> body)
    {
        var outb = new List<byte> { (byte)header };
        int len = body.Count;
        do { int d = len % 128; len /= 128; outb.Add((byte)(d | (len > 0 ? 128 : 0))); }
        while (len > 0);
        outb.AddRange(body);
        return outb.ToArray();
    }
    static void PutStr(List<byte> b, string s)
    {
        var bytes = Encoding.UTF8.GetBytes(s);
        b.Add((byte)(bytes.Length >> 8)); b.Add((byte)bytes.Length);
        b.AddRange(bytes);
    }
    static byte[] ConnectPacket()
    {
        var b = new List<byte>();
        PutStr(b, "MQTT"); b.Add(4); b.Add(2); b.Add(0); b.Add(60); // clean, keepalive 60
        PutStr(b, "dacau-" + Guid.NewGuid().ToString("N").Substring(0, 12));
        return Frame(0x10, b);
    }
    static byte[] SubscribePacket(string t)
    {
        var b = new List<byte> { 0, 1 };
        PutStr(b, t); b.Add(0);
        return Frame(0x82, b);
    }
    static byte[] PublishPacket(string t, string payload)
    {
        var b = new List<byte>();
        PutStr(b, t);
        b.AddRange(Encoding.UTF8.GetBytes(payload));
        return Frame(0x30, b);
    }
}
