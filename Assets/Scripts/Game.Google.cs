using System;
using System.Collections;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// Đăng nhập Google thật: OAuth 2.0 PKCE qua trình duyệt hệ thống, redirect deep link.
// Điền GOOGLE_CLIENT_ID (loại Android/iOS OAuth client, không cần secret) khi có.
public partial class Game
{
    public const string GOOGLE_CLIENT_ID = "443318910059-fm7v5uu6acrgb9eob9pf5l7jv7g5qnub.apps.googleusercontent.com";
    const string GoogleRedirect = "com.shuttlebreaker.game:/oauth2redirect";
    // Firebase Console -> Project settings -> General -> Web API Key
    public const string FIREBASE_API_KEY = "AIzaSyDasakYksKLp4Hpm46EggKdO-ozUtM-ts0";
    [NonSerialized] public string firebaseUid = "";
    [Serializable] class FirebaseLogin { public string localId; public string idToken; public string refreshToken; }
    [NonSerialized] public string googleName = "", googleEmail = "", googleAvatarUrl = "";
    [NonSerialized] public Texture2D googleAvatarTex;
    string googleVerifier = "", googleState = "";
    public bool GoogleSignedIn => !string.IsNullOrEmpty(googleEmail);

    [Serializable] class GoogleToken { public string access_token; public string id_token; public string error; public string error_description; }
    [Serializable] class GoogleUser { public string name; public string email; public string picture; }

    void InitGoogle()
    {
        googleName = PlayerPrefs.GetString("googleName", "");
        googleEmail = PlayerPrefs.GetString("googleEmail", "");
        googleAvatarUrl = PlayerPrefs.GetString("googleAvatar", "");
        firebaseUid = PlayerPrefs.GetString("firebaseUid", "");
        // phiên cũ thiếu Firebase -> coi như chưa đăng nhập
        if (firebaseUid == "" || !PlayerPrefs.HasKey("fbRefresh")) googleEmail = "";
        // app có thể bị hệ thống tắt khi đang ở trình duyệt -> đọc lại mã PKCE
        googleVerifier = PlayerPrefs.GetString("gVerifier", "");
        googleState = PlayerPrefs.GetString("gState", "");
        Application.deepLinkActivated += OnGoogleDeepLink;
        if (!string.IsNullOrEmpty(Application.absoluteURL) &&
            Application.absoluteURL.StartsWith(GoogleRedirect))
            OnGoogleDeepLink(Application.absoluteURL);
        if (GoogleSignedIn && !string.IsNullOrEmpty(googleAvatarUrl))
            StartCoroutine(LoadGoogleAvatar());
    }

    static string B64Url(byte[] b) =>
        Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public void BeginGoogleLogin()
    {
        if (GOOGLE_CLIENT_ID.Contains("PLACEHOLDER"))
        {
            Toast(LS("Đăng nhập Google chưa cấu hình Client ID — vẫn chơi khách được",
                    "Google sign-in not configured yet"));
            return;
        }
        var rng = new byte[32];
        using (var r = RandomNumberGenerator.Create()) r.GetBytes(rng);
        googleVerifier = B64Url(rng);
        using (var sha = SHA256.Create())
            rng = sha.ComputeHash(Encoding.ASCII.GetBytes(googleVerifier));
        string challenge = B64Url(rng);
        googleState = Guid.NewGuid().ToString("N");
        string url = "https://accounts.google.com/o/oauth2/v2/auth" +
            "?client_id=" + Uri.EscapeDataString(GOOGLE_CLIENT_ID) +
            "&redirect_uri=" + Uri.EscapeDataString(GoogleRedirect) +
            "&response_type=code&scope=" + Uri.EscapeDataString("openid email profile") +
            "&code_challenge=" + challenge + "&code_challenge_method=S256" +
            "&state=" + googleState + "&prompt=select_account";
        Toast(LS("Đang mở Google để đăng nhập...", "Opening Google sign-in..."));
        PlayerPrefs.SetString("gVerifier", googleVerifier);
        PlayerPrefs.SetString("gState", googleState);
        PlayerPrefs.Save();
        Application.OpenURL(url);
    }

    void OnGoogleDeepLink(string url)
    {
        if (string.IsNullOrEmpty(url) || !url.StartsWith(GoogleRedirect)) return;
        string code = "", err = "", state = "";
        int q = url.IndexOf('?');
        if (q >= 0)
            foreach (var pair in url.Substring(q + 1).Split('&'))
            {
                var kv = pair.Split(new[] { '=' }, 2);
                if (kv.Length < 2) continue;
                string v = Uri.UnescapeDataString(kv[1]);
                if (kv[0] == "code") code = v;
                else if (kv[0] == "error") err = v;
                else if (kv[0] == "state") state = v;
            }
        if (!string.IsNullOrEmpty(err) || string.IsNullOrEmpty(code))
        {
            Debug.Log("Google sign-in error: " + (err == "" ? "no code" : err));
            Toast(LS("Đăng nhập Google bị huỷ hoặc lỗi", "Google sign-in cancelled or failed"));
            return;
        }
        if (googleState != "" && state != googleState)
        {
            Toast(LS("Đăng nhập Google lỗi: state không khớp", "Google sign-in state mismatch"));
            return;
        }
        StartCoroutine(ExchangeGoogleCode(code));
    }

    IEnumerator ExchangeGoogleCode(string code)
    {
        var form = new WWWForm();
        form.AddField("code", code);
        form.AddField("client_id", GOOGLE_CLIENT_ID);
        form.AddField("redirect_uri", GoogleRedirect);
        form.AddField("grant_type", "authorization_code");
        form.AddField("code_verifier", googleVerifier);
        using (var req = UnityWebRequest.Post("https://oauth2.googleapis.com/token", form))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.Log("Google token error: " + req.error);
                Toast(LS("Đăng nhập Google thất bại", "Google sign-in failed"));
                yield break;
            }
            var tok = JsonUtility.FromJson<GoogleToken>(req.downloadHandler.text);
            if (tok == null || string.IsNullOrEmpty(tok.access_token))
            {
                Toast(LS("Đăng nhập Google thất bại: không nhận được token",
                        "Google sign-in failed: no token"));
                yield break;
            }
            if (!FIREBASE_API_KEY.StartsWith("DAN_")) {
            // đăng nhập vào Firebase Auth bằng id_token của Google
            string body = "{\"postBody\":\"id_token=" + tok.id_token + "&providerId=google.com\"," +
                          "\"requestUri\":\"http://localhost\",\"returnSecureToken\":true}";
            using (var fb = new UnityWebRequest(
                "https://identitytoolkit.googleapis.com/v1/accounts:signInWithIdp?key=" + FIREBASE_API_KEY, "POST"))
            {
                fb.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                fb.downloadHandler = new DownloadHandlerBuffer();
                fb.SetRequestHeader("Content-Type", "application/json");
                yield return fb.SendWebRequest();
                if (fb.result != UnityWebRequest.Result.Success)
                {
                    Debug.Log("Firebase: " + fb.downloadHandler.text);
                    Debug.Log("Firebase sign-in error: " + fb.error); Toast(LS("Đăng nhập Firebase thất bại", "Firebase sign-in failed"));
                    yield break;
                }
                var login = JsonUtility.FromJson<FirebaseLogin>(fb.downloadHandler.text);
                if (login == null || string.IsNullOrEmpty(login.localId))
                {
                    Toast(LS("Đăng nhập Firebase thất bại", "Firebase sign-in failed"));
                    yield break;
                }
                firebaseUid = login.localId;
                PlayerPrefs.SetString("firebaseUid", firebaseUid);
                PlayerPrefs.SetString("fbRefresh", login.refreshToken); fbTokenUntil = 0;
            }
            }
            using (var u = UnityWebRequest.Get("https://openidconnect.googleapis.com/v1/userinfo"))
            {
                u.SetRequestHeader("Authorization", "Bearer " + tok.access_token);
                yield return u.SendWebRequest();
                if (u.result != UnityWebRequest.Result.Success)
                {
                    Debug.Log("Google profile error: " + u.error);
                    Toast(LS("Lấy thông tin Google thất bại", "Google profile fetch failed"));
                    yield break;
                }
                var user = JsonUtility.FromJson<GoogleUser>(u.downloadHandler.text);
                if (user == null || string.IsNullOrEmpty(user.email))
                {
                    Toast(LS("Đăng nhập Google thất bại: thiếu email",
                            "Google sign-in failed: no email"));
                    yield break;
                }
                googleName = string.IsNullOrEmpty(user.name) ? user.email : user.name;
                googleEmail = user.email;
                googleAvatarUrl = user.picture ?? "";
                playerName = PlayerPrefs.GetString("customName", googleName);
                PlayerPrefs.SetString("googleName", googleName);
                PlayerPrefs.SetString("googleEmail", googleEmail);
                PlayerPrefs.SetString("googleAvatar", googleAvatarUrl);
                PlayerPrefs.SetString("name", playerName);
                PlayerPrefs.Save();
                Toast(LS1("Đăng nhập Google thành công: {0}", "Signed in: {0}", googleName));
                if (!string.IsNullOrEmpty(googleAvatarUrl)) StartCoroutine(LoadGoogleAvatar());
            }
        }
    }

    IEnumerator LoadGoogleAvatar()
    {
        using (var req = UnityWebRequest.Get(googleAvatarUrl))
        {
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success)
            {
                var tex = new Texture2D(2, 2);
                if (tex.LoadImage(req.downloadHandler.data)) googleAvatarTex = tex;
            }
        }
    }

    public void GoogleLogout()
    {
        googleName = googleEmail = googleAvatarUrl = "";
        googleAvatarTex = null;
        firebaseUid = ""; PlayerPrefs.DeleteKey("firebaseUid"); PlayerPrefs.DeleteKey("fbRefresh");
        fbTokenUntil = 0; friends.Clear(); requests.Clear(); invites.Clear();
        playerName = PlayerPrefs.GetString("customName", "Khách"); // hiển thị qua DisplayPlayerName
        PlayerPrefs.DeleteKey("googleName");
        PlayerPrefs.DeleteKey("googleEmail");
        PlayerPrefs.DeleteKey("googleAvatar");
        PlayerPrefs.SetString("name", playerName);
        PlayerPrefs.Save();
        Toast(LS("Đã đăng xuất Google — tiến trình vẫn giữ", "Signed out, progress kept"));
    }
}
