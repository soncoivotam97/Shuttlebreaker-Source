using System;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

// Kết bạn qua Firebase Realtime Database (REST). Cần đăng nhập Google.
public partial class Game
{
    // Firebase Console -> Realtime Database -> copy URL (không có dấu / cuối)
    const string FIREBASE_DB = "https://scenic-energy-519300-t3-default-rtdb.asia-southeast1.firebasedatabase.app";

    class Friend { public string uid, name, room; }
    readonly List<Friend> friends = new List<Friend>(), requests = new List<Friend>(), invites = new List<Friend>();
    bool friendsOpen, friendsBusy;
    string fbToken = "", friendInput = "", friendMsg = "";
    float fbTokenUntil, friendsNext;
    int friendPage;

    static string FriendCode(string uid)
    {
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(uid))).Replace("-", "").Substring(0, 8);
    }
    static string Js(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    IEnumerator Db(string method, string path, string body, Action<string> done = null)
    {
        if (FIREBASE_DB.StartsWith("DAN_")) { friendMsg = LS("Chưa cấu hình Firebase", "Firebase not configured"); yield break; }
        using (var req = new UnityWebRequest(FIREBASE_DB + "/" + path + ".json?auth=" + fbToken, method))
        {
            if (body != null) req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.timeout = 15;
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            { friendMsg = LS1("Lỗi máy chủ: {0}", "Server error: {0}", req.responseCode.ToString()); Debug.Log(req.downloadHandler.text); }
            else done?.Invoke(req.downloadHandler.text);
        }
    }

    [Serializable] class FbRefresh { public string id_token; }
    IEnumerator SyncFriends()
    {
        friendsBusy = true;
        if (Time.unscaledTime > fbTokenUntil)
        {
            var form = new WWWForm();
            form.AddField("grant_type", "refresh_token");
            form.AddField("refresh_token", PlayerPrefs.GetString("fbRefresh", ""));
            using (var req = UnityWebRequest.Post("https://securetoken.googleapis.com/v1/token?key=" + FIREBASE_API_KEY, form))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                { friendMsg = LS("Hãy đăng nhập Google lại", "Please sign in with Google again"); friendsBusy = false; yield break; }
                fbToken = JsonUtility.FromJson<FbRefresh>(req.downloadHandler.text).id_token;
                fbTokenUntil = Time.unscaledTime + 3000f;
            }
            string code = FriendCode(firebaseUid);
            yield return Db("PUT", "users/" + firebaseUid, "{\"name\":" + Js(playerName) + ",\"code\":" + Js(code) + "}");
            yield return Db("PUT", "codes/" + code, Js(firebaseUid));
        }
        yield return Db("GET", "friends/" + firebaseUid, null, t => ReadNames(t, friends));
        yield return Db("GET", "requests/" + firebaseUid, null, t => ReadNames(t, requests));
        yield return Db("GET", "invites/" + firebaseUid, null, ReadInvites);
        friendsBusy = false;
    }
    static void ReadNames(string json, List<Friend> list)
    {
        list.Clear();
        foreach (Match m in Regex.Matches(json, "\"([^\"]+)\":\"((?:[^\"\\\\]|\\\\.)*)\""))
            list.Add(new Friend { uid = m.Groups[1].Value, name = Regex.Unescape(m.Groups[2].Value) });
    }
    void ReadInvites(string json)
    {
        invites.Clear();
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        foreach (Match m in Regex.Matches(json, "\"([^\"]+)\":\\{([^{}]*)\\}"))
        {
            var v = m.Groups[2].Value;
            var room = Regex.Match(v, "\"room\":\"([A-Z0-9]{6})\"");
            var at = Regex.Match(v, "\"at\":(\\d+)");
            var name = Regex.Match(v, "\"name\":\"((?:[^\"\\\\]|\\\\.)*)\"");
            if (room.Success && at.Success && now - long.Parse(at.Groups[1].Value) < 300000)
                invites.Add(new Friend { uid = m.Groups[1].Value, name = Regex.Unescape(name.Groups[1].Value), room = room.Groups[1].Value });
        }
    }

    IEnumerator AddFriend(string code)
    {
        string uid = "";
        yield return Db("GET", "codes/" + code, null, t => uid = t.Trim().Trim('"'));
        if (uid == "" || uid == "null" || uid == firebaseUid) { friendMsg = LS("Không tìm thấy mã này", "Code not found"); yield break; }
        yield return Db("PUT", "requests/" + uid + "/" + firebaseUid, Js(playerName), t => friendMsg = LS("Đã gửi lời mời kết bạn", "Friend request sent"));
    }
    IEnumerator Accept(Friend f)
    {
        requests.Remove(f);
        yield return Db("PUT", "friends/" + f.uid + "/" + firebaseUid, Js(playerName));
        yield return Db("PUT", "friends/" + firebaseUid + "/" + f.uid, Js(f.name));
        yield return Db("DELETE", "requests/" + firebaseUid + "/" + f.uid, null);
        friendsNext = 0;
    }
    void Invite(Friend f)
    {
        friendsOpen = false;
        if (screen != Scr.Online || netCode == "") { OpenOnline(); NetCreateRoom(); }
        StartCoroutine(Db("PUT", "invites/" + f.uid + "/" + firebaseUid,
            "{\"name\":" + Js(playerName) + ",\"room\":" + Js(netCode) + ",\"at\":{\".sv\":\"timestamp\"}}"));
        Toast(LS1("Đã rủ {0}", "Invited {0}", DisplayPlayerName(f.name)));
    }

    // Gọi ở đầu DrawMenu; trả true khi bảng bạn bè đang mở
    bool DrawFriends()
    {
        bool ready = !string.IsNullOrEmpty(firebaseUid);
        if (ready && !friendsBusy && Time.unscaledTime > friendsNext)
        { friendsNext = Time.unscaledTime + 8f; StartCoroutine(SyncFriends()); }
        if (!friendsOpen)
        {
            int n = requests.Count + invites.Count;
            // nút Bạn Bè nằm trong hồ sơ; ở menu chỉ báo số lời mời cạnh avatar
            if (n > 0) Text(new Rect(18, 82, 250, 30), string.Format(L("{0} lời mời mới", "{0} new invitations"), n), St(stSmall, 15), OrangeDark);
            return false;
        }
        float pw = 620, px = uiW / 2 - pw / 2;
        DrawPanelBackdrop(true); // bạn bè mở từ menu: nền background menu
        MenuV2Panel(new Rect(px, 40, pw, UH - 60), "friends");
        if (MenuV2Btn(new Rect(px + 20, UH - 80, 150, 46), L("‹ Đóng", "‹ Close"), false, 16)) friendsOpen = false;
        if (!ready)
        {
            ShadowText(new Rect(px, 200, pw, 40), L("Đăng nhập Google để kết bạn", "Sign in with Google to add friends"), stBig, CyanLight);
            if (MenuV2Btn(new Rect(px + 170, 270, pw - 340, 56), L("ĐĂNG NHẬP", "SIGN IN"), true, 20)) BeginGoogleLogin();
            return true;
        }
        ShadowText(new Rect(px + 30, 54, pw - 60, 34), L("Mã của bạn: ", "Your code: ") + FriendCode(firebaseUid), stBig, GoldSoft);
        friendInput = DarkTextField(new Rect(px + 40, 100, 340, 44),
            friendInput.ToUpperInvariant(), 8);
        if (MenuV2Btn(new Rect(px + 400, 100, 180, 44), L("KẾT BẠN", "ADD FRIEND"), true, 18) && friendInput.Length == 8)
            StartCoroutine(AddFriend(friendInput));
        ShadowText(new Rect(px + 30, 148, pw - 60, 26), friendMsg, St(stSmall, 15), GoldSoft);

        var rows = new List<(string label, string button, Action act)>();
        foreach (var f in invites) rows.Add((string.Format(L("{0} rủ bạn chơi", "{0} invites you to play"), DisplayPlayerName(f.name)), L("VÀO", "JOIN"), () =>
        {
            friendsOpen = false; OpenOnline(); netJoinCode = f.room; NetJoinRoom();
            invites.Remove(f); StartCoroutine(Db("DELETE", "invites/" + firebaseUid + "/" + f.uid, null));
        }));
        foreach (var f in requests) rows.Add((string.Format(L("{0} muốn kết bạn", "{0} wants to be friends"), DisplayPlayerName(f.name)), L("ĐỒNG Ý", "ACCEPT"), () => StartCoroutine(Accept(f))));
        foreach (var f in friends) rows.Add((DisplayPlayerName(f.name), L("RỦ CHƠI", "INVITE"), () => Invite(f)));
        if (friendPage * 5 >= rows.Count) friendPage = 0;
        for (int i = friendPage * 5; i < Mathf.Min(rows.Count, friendPage * 5 + 5); i++)
        {
            float y = 180 + (i % 5) * 60;
            GlassPill(new Rect(px + 28, y, 356, 48),
                new Color(.05f, .18f, .36f, .75f), new Color(.25f, .85f, 1f, .45f));
            ShadowText(new Rect(px + 48, y, 316, 48), rows[i].label,
                St(stMid, 18, align: TextAnchor.MiddleLeft), Color.white);
            if (MenuV2Btn(new Rect(px + 400, y, 180, 48), rows[i].button, true, 17)) { rows[i].act(); break; }
        }
        if (rows.Count > 5 && MenuV2Btn(new Rect(px + 430, UH - 80, 150, 46), L("Trang ›", "Next ›"), false, 16)) friendPage++;
        return true;
    }
}
