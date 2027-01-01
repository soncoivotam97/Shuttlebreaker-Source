using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

// Sảnh kiểu TFT: nhân vật đứng trên sân, chủ phòng chọn chế độ/map/cầu, ai cũng tự chọn nhân vật.
public partial class Game
{
    readonly GameObject[] lobbyModels = new GameObject[4];
    readonly GameObject[] lobbyPads = new GameObject[4]; // bục 3D pha lê dưới từng ghế
    readonly Material[] lobbyPadCore = new Material[4];
    readonly Transform[][] lobbyBones = new Transform[4][];
    readonly int[] lobbyChars = new int[4];
    // Động tác idle + kéo xoay từng model trong sảnh
    readonly float[] lobbyJumpAt = new float[4]; // thời điểm nhảy nhỏ kế tiếp
    readonly float[] lobbyJumpT = new float[4];  // tiến trình nhảy đang diễn ra (0 = không)
    readonly float[] lobbyYaw = new float[4];    // góc xoay riêng từng ghế khi kéo (độ, đủ 360)
    int lobbyDragSeat = -1;  // ghế đang kéo xoay (-1 = không kéo)
    Vector2 lobbyDragLast;   // vị trí chuột/chạm khung hình trước (px màn hình)
    readonly Dictionary<string, Texture2D> lobbyAvatars = new Dictionary<string, Texture2D>();
    static readonly float[] LobbyX = { 1.15f, -1.15f, 2.6f, -2.6f }; // camera nhìn -Z: +X hiện bên trái
    const float LobbyZ = 1.25f; // ghế gần lưới: chân cao hơn, không bị thẻ nhân vật che
    // Điểm đứng trên màn hình theo ảnh concept (u từ trái, v từ trên), theo ghế 0..3
    static readonly Vector2[] LobbyScreen =
        { new Vector2(.37f, .56f), new Vector2(.64f, .575f), new Vector2(.515f, .575f), new Vector2(.765f, .70f) };
    bool lobbyRunning;
    bool lobbyInviteOpen; // bấm dấu + ghế trống: mở mời bạn bè
    int lobbyInvitePage;
    string lobbyInviteRoom = ""; // mã phòng lúc mở panel, rời/đổi phòng thì tự đóng

    Vector3 SeatWorld(int i)
    {
        if (cam != null)
        {
            var ray = cam.ViewportPointToRay(new Vector3(LobbyScreen[i].x, 1f - LobbyScreen[i].y, 0));
            if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float d)) return ray.GetPoint(d);
        }
        return new Vector3(LobbyX[i], 0, LobbyZ);
    }

    // Sảnh không hiện map 3D: camera chỉ vẽ layer sảnh (nhân vật + tấm nền)
    const int LobbyLayer = 30;
    GameObject lobbyBackdrop;
    Texture2D lobbyBgTex; // DrawOnline gán; null (lobby cũ) thì vẫn hiện map
    int lobbyOldMask;

    static void SetLobbyLayer(GameObject go)
    {
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = LobbyLayer;
    }

    void UpdateLobbyBackdrop()
    {
        if (cam == null || lobbyBgTex == null) return;
        if (lobbyBackdrop == null)
        {
            lobbyBackdrop = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(lobbyBackdrop.GetComponent<Collider>());
            lobbyBackdrop.GetComponent<Renderer>().material = new Material(Shader.Find("Unlit/Texture"));
            lobbyBackdrop.layer = LobbyLayer;
            lobbyBackdrop.transform.SetParent(cam.transform, false);
            lobbyOldMask = cam.cullingMask;
        }
        cam.cullingMask = 1 << LobbyLayer;
        lobbyBackdrop.GetComponent<Renderer>().material.mainTexture = lobbyBgTex;
        // phủ kín khung hình, giữ tỉ lệ ảnh (cắt phần thừa)
        float dist = cam.farClipPlane * .8f;
        float h = 2f * dist * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad), w = h * cam.aspect;
        float k = Mathf.Max(w / lobbyBgTex.width, h / lobbyBgTex.height);
        lobbyBackdrop.transform.localPosition = new Vector3(0, 0, dist);
        lobbyBackdrop.transform.localScale = new Vector3(lobbyBgTex.width * k, lobbyBgTex.height * k, 1);
    }

    void CloseLobbyBackdrop()
    {
        lobbyBgTex = null;
        if (lobbyBackdrop == null) return;
        if (cam != null) cam.cullingMask = lobbyOldMask;
        Destroy(lobbyBackdrop);
        lobbyBackdrop = null;
    }

    void OpenSolo()
    {
        OpenOnline(); netHost = true; mySeat = 0; netCode = "";
        seats.Add(new Seat { id = netId, ch = selChar, name = playerName, av = googleAvatarUrl });
        while (seats.Count < (netDoubles ? 4 : 2)) AddBot();
    }

    IEnumerator LobbyModels()
    {
        lobbyRunning = true;
        lobbyDragSeat = -1;
        for (int i = 0; i < 4; i++)
        { lobbyYaw[i] = 0; lobbyJumpT[i] = 0; lobbyJumpAt[i] = Time.realtimeSinceStartup + 3f + i * 1.9f; }
        while (screen == Scr.Online)
        {
            UpdateLobbyBackdrop();
            UpdateLobbyDrag();
            for (int i = 0; i < 4; i++)
            {
                int want = i < seats.Count && i < (netDoubles ? 4 : 2) && !SeatEmpty(seats[i]) ? seats[i].ch : -1;
                if (lobbyModels[i] == null || lobbyChars[i] != want)
                {
                    if (lobbyModels[i] != null) Destroy(lobbyModels[i]);
                    lobbyModels[i] = null; lobbyBones[i] = null;
                    if (want < 0) continue;
                    lobbyModels[i] = Glb.BuildCharacter("char" + want, CharTex(want, i == mySeat ? selOutfit : 0), 1.55f, false, out lobbyBones[i]);
                    SetLobbyLayer(lobbyModels[i]);
                    lobbyChars[i] = want;
                }
                PoseLobbyModel(i);
                UpdateLobbyPad(i);
            }
            yield return null;
        }
        for (int i = 0; i < 4; i++)
        {
            if (lobbyModels[i] != null) Destroy(lobbyModels[i]); lobbyModels[i] = null; lobbyBones[i] = null;
            if (lobbyPads[i] != null) Destroy(lobbyPads[i]); lobbyPads[i] = null; lobbyPadCore[i] = null;
        }
        CloseLobbyBackdrop();
        lobbyRunning = false;
    }

    // Bục 3D pha lê mẫu B: đĩa kính tròn mỏng trong suốt, cụm tinh
    // thể lớn nhiều mặt bao quanh vành (sau cao, trước thấp), lõi
    // cyan phát sáng dưới mặt đĩa. Không trụ đặc. Vertex color +
    // Sprites/Default (unlit, alpha) nên kính thấy nền xuyên qua.
    void UpdateLobbyPad(int i)
    {
        if (lobbyPads[i] == null) lobbyPads[i] = BuildLobbyPad(i);
        var pad = lobbyPads[i];
        pad.transform.position = SeatWorld(i) + Vector3.down * .14f;
        pad.transform.rotation = Quaternion.identity; // cụm cao ở sau, không xoay
        if (lobbyPadCore[i] != null)
        {
            float p = .5f + .5f * Mathf.Sin(Time.realtimeSinceStartup * 2.4f + i * 1.7f);
            lobbyPadCore[i].color = new Color(.40f, .95f, 1f, .50f + .38f * p);
        }
    }

    GameObject BuildLobbyPad(int seat)
    {
        var verts = new List<Vector3>(); var cols = new List<Color>(); var tris = new List<int>();
        void Tri(Vector3 a, Vector3 b, Vector3 c, Color col)
        {
            int s = verts.Count; verts.Add(a); verts.Add(b); verts.Add(c);
            cols.Add(col); cols.Add(col); cols.Add(col);
            tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
        }
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
        { Tri(a, b, c, col); Tri(a, c, d, col); }
        // giả ngẫu nhiên ổn định theo ghế/vị trí để cụm đá không đều máy móc
        float Rnd(int n) { float x = Mathf.Sin(n * 127.1f + seat * 311.7f) * 43758.5453f; return x - Mathf.Floor(x); }

        const float R = .60f, topY = .14f;
        var white = new Color(.92f, .99f, 1f, .62f);
        var ice = new Color(.55f, .88f, 1f, .42f);
        var deep = new Color(.10f, .45f, .90f, .38f);
        var pale = new Color(.78f, .96f, 1f, .30f);

        // --- đĩa kính mặt trên: tâm sáng cyan, ra mép trong dần ---
        const int seg = 48;
        for (int s = 0; s < seg; s++)
        {
            float a0 = s * Mathf.PI * 2 / seg, a1 = (s + 1) * Mathf.PI * 2 / seg;
            Vector3 P(float a, float r, float y) => new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
            Tri(new Vector3(0, topY, 0), P(a1, R * .55f, topY), P(a0, R * .55f, topY),
                new Color(.45f, .95f, 1f, .34f));
            Quad(P(a0, R * .55f, topY), P(a1, R * .55f, topY), P(a1, R, topY), P(a0, R, topY),
                new Color(.70f, .97f, 1f, .20f));
            // vành đĩa dày sáng như mép kính cắt
            Quad(P(a0, R, topY), P(a1, R, topY), P(a1, R * 1.02f, topY - .055f), P(a0, R * 1.02f, topY - .055f),
                new Color(.80f, .97f, 1f, .55f));
            // vòng sáng đồng tâm trên mặt đĩa
            Quad(P(a0, R * .80f, topY + .006f), P(a1, R * .80f, topY + .006f),
                 P(a1, R * .76f, topY + .006f), P(a0, R * .76f, topY + .006f),
                new Color(.85f, 1f, 1f, .55f));
            // bụng đĩa thu vào trong, rất trong
            Quad(P(a0, R * 1.02f, topY - .055f), P(a1, R * 1.02f, topY - .055f),
                 P(a1, R * .62f, .015f), P(a0, R * .62f, .015f), pale);
        }

        // --- một tinh thể: lăng trụ lục giác thuôn + chóp nhọn ---
        void Crystal(Vector3 baseC, Vector3 dir, float h, float w, float tilt, int seed)
        {
            var side = new Vector3(-dir.z, 0, dir.x);
            var axis = (Vector3.up + dir * tilt).normalized;
            var tip = baseC + axis * h;
            var ring0 = new Vector3[6]; var ring1 = new Vector3[6];
            float rot = Rnd(seed) * Mathf.PI;
            for (int k = 0; k < 6; k++)
            {
                float a = rot + k * Mathf.PI / 3f;
                var off = (dir * Mathf.Cos(a) + side * Mathf.Sin(a)) * w;
                ring0[k] = baseC + off;
                ring1[k] = baseC + axis * (h * .62f) + off * .72f;
            }
            var faceCols = new[] { white, ice, pale, deep, ice, white };
            for (int k = 0; k < 6; k++)
            {
                int k2 = (k + 1) % 6;
                // mặt cắt 3 băng sáng/tối xen kẽ dọc thân tinh thể
                var prev0 = ring0[k]; var prev1 = ring0[k2];
                for (int band = 1; band <= 3; band++)
                {
                    float f = band / 3f;
                    var cur0 = Vector3.Lerp(ring0[k], ring1[k], f);
                    var cur1 = Vector3.Lerp(ring0[k2], ring1[k2], f);
                    var bc = faceCols[(k + seed + band * 2) % 6];
                    if (band == 2) bc.a *= .72f; // băng giữa tối hơn, tạo chiều sâu
                    Quad(prev0, prev1, cur1, cur0, bc);
                    prev0 = cur0; prev1 = cur1;
                }
                // sống sáng dọc cạnh tinh thể
                Tri(ring0[k], ring1[k], ring0[k] + (ring1[k] - ring0[k]) * .5f + dir * w * .18f,
                    new Color(.95f, 1f, 1f, .75f));
                Tri(ring1[k], ring1[k2], tip, faceCols[(k + seed + 2) % 6]);
                // mặt cắt phụ trên chóp: tam giác sáng nhỏ lệch tâm
                Tri(Vector3.Lerp(ring1[k], tip, .45f), Vector3.Lerp(ring1[k2], tip, .45f), tip,
                    new Color(.90f, .99f, 1f, .70f));
            }
            // chóp nhỏ phụ mọc lệch bên thân (tinh thể con)
            if (h > .20f)
            {
                var subBase = baseC + axis * (h * .30f) + side * w * .85f;
                var subTip = subBase + (axis + side * .55f).normalized * (h * .42f);
                for (int k = 0; k < 4; k++)
                {
                    float a = rot + k * Mathf.PI / 2f;
                    var off = (dir * Mathf.Cos(a) + side * Mathf.Sin(a)) * w * .42f;
                    float a2 = rot + (k + 1) * Mathf.PI / 2f;
                    var off2 = (dir * Mathf.Cos(a2) + side * Mathf.Sin(a2)) * w * .42f;
                    Tri(subBase + off, subBase + off2, subTip,
                        faceCols[(k + seed + 1) % 6]);
                }
            }
        }

        // --- cụm tinh thể quanh vành: 3 lớp, sau cao trước thấp ---
        // camera lobby nhìn từ -Z tới nên phía sau là +Z
        for (int layer = 0; layer < 5; layer++)
        {
            int count = layer == 0 ? 18 : layer == 1 ? 14 : layer == 2 ? 11 : layer == 3 ? 9 : 7;
            float rad = R * (.96f + layer * .13f);
            for (int s = 0; s < count; s++)
            {
                float a = (s + layer * .37f + Rnd(s * 3 + layer * 40) * .5f) * Mathf.PI * 2 / count;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float back = .5f + .5f * dir.z;              // 1 = sau, 0 = trước
                float h = Mathf.Lerp(.13f, .52f, back) * (1f - layer * .11f)
                        * (.55f + Rnd(s * 7 + layer * 90) * .95f);
                float w = .045f + Rnd(s * 11 + layer * 60) * .075f;
                var baseC = dir * rad + Vector3.down * .03f;
                Crystal(baseC, dir, h, w, .24f + Rnd(s * 13 + layer) * .22f, s * 5 + layer * 31);
            }
        }
        // vài tinh thể nhỏ mọc trên mặt đĩa sát vành sau
        for (int s = 0; s < 7; s++)
        {
            float a = Mathf.PI * (.15f + .7f * s / 6f) + Rnd(s * 17) * .2f; // nửa sau (+Z)
            var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            Crystal(dir * R * .94f + Vector3.up * (topY - .05f), dir,
                .14f + Rnd(s * 19) * .16f, .045f, .30f, 200 + s * 3);
        }

        // ngọc sáng quanh vành đĩa + hạt sáng lơ lửng quanh cụm pha lê
        for (int s = 0; s < 24; s++)
        {
            float a = s * Mathf.PI * 2 / 24f;
            var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var c = dir * R * 1.01f + Vector3.up * (topY - .02f);
            float g = .020f + Rnd(s * 23) * .014f;
            var side = new Vector3(-dir.z, 0, dir.x);
            Tri(c + Vector3.up * g, c + side * g, c - Vector3.up * g, new Color(.85f, 1f, 1f, .90f));
            Tri(c + Vector3.up * g, c - Vector3.up * g, c - side * g, new Color(.45f, .90f, 1f, .80f));
        }
        for (int s = 0; s < 36; s++)
        {
            float a = Rnd(s * 29 + 7) * Mathf.PI * 2;
            var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var c = dir * R * (1.05f + Rnd(s * 31) * .55f)
                  + Vector3.up * (.10f + Rnd(s * 37) * .55f);
            float g = .012f + Rnd(s * 41) * .020f;
            var side = new Vector3(-dir.z, 0, dir.x);
            var sc = new Color(.90f, 1f, 1f, .55f + Rnd(s * 43) * .40f);
            Tri(c + Vector3.up * g * 1.8f, c + side * g, c - Vector3.up * g * 1.8f, sc);
            Tri(c + Vector3.up * g * 1.8f, c - Vector3.up * g * 1.8f, c - side * g, sc);
            Tri(c + side * g * 1.8f, c - Vector3.up * g, c - side * g * 1.8f, sc);
            Tri(c + side * g * 1.8f, c - side * g * 1.8f, c + Vector3.up * g, sc);
        }
        // mảnh pha lê vỡ nhỏ rải chân cụm
        for (int s = 0; s < 26; s++)
        {
            float a = Rnd(s * 47 + 3) * Mathf.PI * 2;
            var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            Crystal(dir * R * (1.25f + Rnd(s * 53) * .45f) + Vector3.down * .04f, dir,
                .05f + Rnd(s * 59) * .10f, .025f + Rnd(s * 61) * .025f, .55f, 400 + s * 7);
        }

        var mesh = new Mesh();
        mesh.vertices = verts.ToArray(); mesh.colors = cols.ToArray();
        mesh.triangles = tris.ToArray(); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var go = new GameObject("LobbyPad" + seat);
        var mf = go.AddComponent<MeshFilter>(); mf.sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        // lõi cyan phát sáng dưới mặt đĩa (đĩa riêng để nhấp sáng)
        var core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(core.GetComponent<Collider>());
        core.transform.SetParent(go.transform, false);
        core.transform.localPosition = new Vector3(0, topY - .035f, 0);
        core.transform.localScale = new Vector3(.78f, .030f, .78f);
        var cm = new Material(Shader.Find("Sprites/Default"));
        core.GetComponent<Renderer>().sharedMaterial = cm;
        core.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lobbyPadCore[seat] = cm;
        // quầng lõi phát sáng lớp ngoài mờ hơn, tạo hào quang quanh đĩa
        var halo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(halo.GetComponent<Collider>());
        halo.transform.SetParent(go.transform, false);
        halo.transform.localPosition = new Vector3(0, topY - .055f, 0);
        halo.transform.localScale = new Vector3(1.05f, .020f, 1.05f);
        var hm = new Material(Shader.Find("Sprites/Default")) { color = new Color(.35f, .90f, 1f, .20f) };
        halo.GetComponent<Renderer>().sharedMaterial = hm;
        halo.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        SetLobbyLayer(go);
        return go;
    }

    // Động tác idle sống động cho model ghế: nhún nhẹ, lắc người,
    // vẫy tay theo chu kỳ, nhảy nhỏ ngẫu nhiên; mỗi ghế lệch pha.
    // Dùng xương sẵn có của model (shR/elR/head/chest), không clip mới.
    void PoseLobbyModel(int i)
    {
        var root = lobbyModels[i];
        if (root == null) return;
        float t = Time.realtimeSinceStartup, ph = i * 1.73f;
        // nhảy nhỏ thỉnh thoảng
        if (lobbyJumpT[i] <= 0 && t >= lobbyJumpAt[i]) lobbyJumpT[i] = .0001f;
        float jumpY = 0;
        if (lobbyJumpT[i] > 0)
        {
            lobbyJumpT[i] += Time.deltaTime / .55f;
            if (lobbyJumpT[i] >= 1f)
            { lobbyJumpT[i] = 0; lobbyJumpAt[i] = t + Random.Range(4f, 9f); }
            else jumpY = Mathf.Sin(lobbyJumpT[i] * Mathf.PI) * .20f;
        }
        float bob = Mathf.Abs(Mathf.Sin(t * 2.3f + ph)) * .035f;
        root.transform.position = SeatWorld(i) + Vector3.up * (bob * .5f + jumpY - .04f); // chân chạm bệ
        float sway = Mathf.Sin(t * 1.6f + ph) * 7f; // xoay người nhẹ qua lại
        float yaw = sway + lobbyYaw[i];
        root.transform.rotation = Quaternion.Euler(0, yaw, Mathf.Sin(t * 2.3f + ph) * 1.6f);
        var bones = lobbyBones[i];
        if (bones == null) return;
        // vẫy tay phải theo chu kỳ ~7s, mỗi ghế lệch nhau
        float cyc = Mathf.Repeat(t + i * 2.4f, 7f);
        float wave = cyc < 1.7f ? Mathf.Sin(cyc / 1.7f * Mathf.PI) : 0f; // 0..1..0
        float swing = Mathf.Sin(t * 2.3f + ph) * 9f; // tay đung đưa theo nhịp nhún
        SetBone(bones, "shL", swing, 0, 13f);
        SetBone(bones, "elL", -22f - swing * .5f, 0, 0);
        SetBone(bones, "shR", Mathf.Lerp(-swing, -152f, wave), 0, Mathf.Lerp(-13f, -18f, wave));
        SetBone(bones, "elR", Mathf.Lerp(-22f + swing * .5f,
            -18f + Mathf.Sin(t * 11f + ph) * 26f, wave), 0, 0);
        // đầu nghiêng/lắc nhẹ, ngực thở
        SetBone(bones, "head", Mathf.Sin(t * 1.9f + ph) * 3f,
            Mathf.Sin(t * .9f + ph) * 11f, Mathf.Sin(t * 1.4f + ph) * 4f);
        SetBone(bones, "chest", 2f + Mathf.Sin(t * 2.3f + ph) * 2.2f,
            sway * .35f, 0);
        if (jumpY > 0) // nhảy thì hai tay giơ lên
        {
            float k = jumpY / .20f;
            SetBone(bones, "shL", Mathf.Lerp(swing, -140f, k), 0, 20f);
            SetBone(bones, "shR", Mathf.Lerp(-swing, -140f, k), 0, -20f);
        }
    }

    // Kéo ngang trên bất kỳ model nào trong sảnh (của mình, người
    // khác, bot) để xoay riêng con đó đủ 360°; thả ra tự quay về
    // hướng trước mượt. Chỉ bắt đầu kéo khi chạm trúng vùng model
    // nên không cản dấu +/nút đá/đổi bot/panel/thẻ nhân vật.
    void UpdateLobbyDrag()
    {
        float dt = Time.deltaTime;
        if (lobbyInviteOpen || kickConfirmId != "") lobbyDragSeat = -1;
        Vector2 pos = Vector2.zero; bool down = false, held = false;
        if (Input.touchCount > 0)
        {
            var tc = Input.GetTouch(0);
            pos = tc.position;
            down = tc.phase == TouchPhase.Began;
            held = tc.phase != TouchPhase.Ended && tc.phase != TouchPhase.Canceled; // gồm cả Began, nếu không ghế kéo bị xóa ngay frame chạm
        }
        else
        {
            pos = Input.mousePosition;
            down = Input.GetMouseButtonDown(0);
            held = Input.GetMouseButton(0);
        }
        if (down && !lobbyInviteOpen && kickConfirmId == "" && cam != null)
        {
            var uiPos = new Vector2(pos.x / Screen.width * uiW,
                (1 - pos.y / Screen.height) * UH);
            // chạm con nào chỉ con đó xoay: chọn model có tâm gần điểm chạm nhất
            int best = -1; float bestD = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                if (lobbyModels[i] == null) continue;
                // vùng model trên màn hình (tọa độ UI), chừa pill tên/
                // nút đá/đổi bot dưới chân và panel thẻ phía dưới
                var sp = cam.WorldToScreenPoint(SeatWorld(i) + Vector3.up * .8f);
                float cx = sp.x / Screen.width * uiW;
                float cy = (1 - sp.y / Screen.height) * UH;
                var hit = new Rect(cx - 95, cy - 175, 190, 260);
                if (!hit.Contains(uiPos)) continue;
                float d = (uiPos - new Vector2(cx, cy - 40)).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best >= 0) { lobbyDragSeat = best; lobbyDragLast = pos; }
        }
        if (lobbyDragSeat >= 0 && held)
        {
            lobbyYaw[lobbyDragSeat] += (pos.x - lobbyDragLast.x) * .55f; // kéo ~650px là đủ vòng
            lobbyDragLast = pos;
        }
        else lobbyDragSeat = -1;
        // thả ra: từng con quay về hướng trước (bội số 360 gần nhất) mượt
        for (int i = 0; i < 4; i++)
        {
            if (i == lobbyDragSeat) continue;
            float target = Mathf.Round(lobbyYaw[i] / 360f) * 360f;
            lobbyYaw[i] = Mathf.Lerp(lobbyYaw[i], target, 1f - Mathf.Exp(-6f * dt));
            if (Mathf.Abs(lobbyYaw[i] - target) < .05f) lobbyYaw[i] = target;
        }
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

    // Rect bệ ghế trên màn hình; pill tên dựa vào đây để nằm hẳn
    // dưới bệ + bóng, không đè lên bệ.
    static Rect SeatPadRect(float cx, float footY, float k)
    {
        return new Rect(cx - 88 * k, footY - 28, 176 * k, 60 * k);
    }

    // Bục mẫu B: đá pha lê trong suốt nhiều mặt quanh mặt bục kính,
    // lõi cyan phát sáng từ trong, đổ bóng. Ghế trống dấu + giữ nguyên.
    Rect DrawSeatPad(float cx, float footY, bool empty, float k = 1f)
    {
        // Bục nay là model 3D (BuildLobbyPad) dưới nhân vật; IMGUI
        // chỉ còn dấu + ghế trống và vùng bấm. Bảng tên mặt trước
        // bục vẫn vẽ ở DrawLobbySeats.
        float t = Time.realtimeSinceStartup;
        var pad = SeatPadRect(cx, footY, k);
        if (empty)
        {
            float bob = Mathf.Sin(t * 2.6f) * 3f;
            ShadowText(new Rect(cx - 45, footY - 112 + bob, 90, 76), "+",
                St(stBig, 72), new Color(.80f, .98f, 1f, 1f));
            return new Rect(cx - 88 * k, footY - 116, 176 * k, 166);
        }
        return pad;
    }

    // Ruột panel lobby đậm đặc như demo (alpha ~.85): phủ navy lên
    // ruột PNG trong suốt, chừa viền cyan/họa tiết mép panel.
    void DarkenLobbyPanel(Rect r)
    {
        Panel(new Rect(r.x + 9, r.y + 9, r.width - 18, r.height - 18),
            new Color(.02f, .09f, .22f, .68f));
    }
    // Tiêu đề tab nằm trên mép trên panel như demo
    void LobbyTab(Rect panel, string title)
    {
        var tab = new Rect(panel.x + 14, panel.y - 15, Mathf.Min(196, panel.width - 28), 32);
        GlassPill(tab, new Color(.03f, .14f, .32f, .96f), CyanBorder);
        ShadowText(new Rect(tab.x + 10, tab.y, tab.width - 20, tab.height), title,
            St(stMid, 16, align: TextAnchor.MiddleLeft), Color.white);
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


    // Bấm dấu +/bệ ghế trống: cả chủ phòng lẫn khách đều mở panel
    // mời bạn của mình vào mã phòng hiện tại (thêm bot vẫn qua nút
    // THÊM BOT panel trái).
    void OpenSeatInvite()
    {
        if (!CanInviteMore)
        {
            Toast(netDoubles
                ? L("Phòng 2v2 đã đủ 4 người", "2v2 room is full (4 players)")
                : L("Phòng 1v1 đã đủ 2 người — chọn 2v2 để mời thêm",
                    "1v1 room is full — switch to 2v2 to invite more"));
            return;
        }
        lobbyInviteOpen = true;
        lobbyInviteRoom = netCode;
        lobbyInvitePage = 0;
        if (!string.IsNullOrEmpty(firebaseUid) && !friendsBusy)
        { friendsNext = Time.unscaledTime + 8f; StartCoroutine(SyncFriends()); }
    }

    void DrawLobbyInvitePopup()
    {
        if (!lobbyInviteOpen) return;
        // Tự đóng khi trận bắt đầu hoặc đã rời/đổi phòng; mã phòng
        // host mới tạo có thể đến sau lúc mở panel nên cập nhật theo.
        if (netStarted || screen != Scr.Online || !CanInviteMore ||
            (lobbyInviteRoom != "" && netCode != "" && netCode != lobbyInviteRoom))
        { lobbyInviteOpen = false; return; }
        if (lobbyInviteRoom == "") lobbyInviteRoom = netCode;
        float pw = 520, ph = 430, px = uiW / 2 - pw / 2, py = UH / 2 - ph / 2;
        GUI.color = new Color(.01f, .04f, .10f, .55f);
        GUI.DrawTexture(new Rect(0, 0, uiW, UH), texWhite);
        GUI.color = Color.white;
        // kính MenuV2 đậm viền cyan, không phẳng xanh nhạt
        Panel(new Rect(px, py + 8, pw, ph), new Color(0, .02f, .06f, .55f));
        Panel(new Rect(px - 2, py - 2, pw + 4, ph + 4), CyanBorder);
        Panel(new Rect(px, py, pw, ph), new Color(.02f, .08f, .20f, .97f));
        Panel(new Rect(px + 10, py + 6, pw - 20, 64), new Color(.30f, .70f, 1f, .14f));
        ShadowText(new Rect(px + 24, py + 16, pw - 48, 36),
            L("MỜI BẠN VÀO PHÒNG", "INVITE FRIENDS"), St(stBig, 24), Color.white);
        ShadowText(new Rect(px + 24, py + 54, pw - 48, 26),
            L("Mã phòng: ", "Room code: ") + (netCode == "" ? "------" : netCode),
            St(stMid, 16), CyanLight);
        var closeR = new Rect(px + pw - 54, py + 12, 42, 42);
        Circle(closeR, new Color(.85f, .20f, .22f, .95f));
        Circle(new Rect(closeR.x + 3, closeR.y + 3, 36, 36), new Color(.55f, .08f, .12f, .95f));
        ShadowText(closeR, "✕", St(stBtn, 20), Color.white);
        if (GUI.Button(closeR, "", stInvisible))
        { lobbyInviteOpen = false; return; }
        float y = py + 92;
        if (string.IsNullOrEmpty(firebaseUid))
        {
            ShadowText(new Rect(px + 24, y + 40, pw - 48, 56),
                L("Đăng nhập Google để mời bạn bè\nhoặc chia sẻ mã phòng ở trên",
                  "Sign in with Google to invite friends\nor share the room code above"),
                St(stMid, 16), new Color(1, 1, 1, .92f));
            if (MenuV2Btn(new Rect(px + 130, y + 116, pw - 260, 52),
                    L("ĐĂNG NHẬP", "SIGN IN"), true, 18))
                BeginGoogleLogin();
        }
        else if (friends.Count == 0)
        {
            ShadowText(new Rect(px + 24, y + 60, pw - 48, 56),
                friendsBusy ? L("Đang tải bạn bè...", "Loading friends...")
                    : L("Chưa có bạn bè nào\nChia sẻ mã phòng để rủ bạn vào ghế trống",
                        "No friends yet\nShare the room code to fill the empty seat"),
                St(stMid, 16), new Color(1, 1, 1, .92f));
        }
        else
        {
            if (lobbyInvitePage * 5 >= friends.Count) lobbyInvitePage = 0;
            var inviteTex = MenuTex("btn_invite");
            for (int i = lobbyInvitePage * 5;
                 i < Mathf.Min(friends.Count, lobbyInvitePage * 5 + 5); i++)
            {
                if (DrawMenuFriendRow(px + 24, y, pw - 48, friends[i].name,
                        L("Mời", "Invite"), inviteTex, glassRow: true))
                {
                    lobbyInviteOpen = false;
                    Invite(friends[i]);
                    return;
                }
                y += 56;
            }
            if (friends.Count > 5 &&
                MenuV2Btn(new Rect(px + pw - 174, py + ph - 62, 150, 46),
                    L("Trang ›", "Next ›"), false, 16))
                lobbyInvitePage++;
        }
        if (MenuV2Btn(new Rect(px + 24, py + ph - 62, 150, 46),
                L("‹ Đóng", "‹ Close"), false, 16))
            lobbyInviteOpen = false;
    }

    void DrawOnlineOld()
    {
        TopBar(false);
        bool solo = netHost && netCode == "";
        int max = netDoubles ? 4 : 2;
        ShadowText(new Rect(uiW / 2 - 250, 12, 500, 40), solo ? "CHƠI ĐƠN" : "MÃ PHÒNG: " + netCode, stBig, Color.white);
        if (!solo && !netHost) ShadowText(new Rect(uiW / 2 - 250, 48, 500, 26), netStatus, St(stSmall, 15), Color.white);

        // tên + avatar trên đầu từng nhân vật
        var view = cam; // camGo không có tag MainCamera, Camera.main sẽ null
        for (int i = 0; i < seats.Count && i < max && view != null; i++)
        {
            if (SeatEmpty(seats[i])) continue;
            var sp = view.WorldToScreenPoint(SeatWorld(i) + Vector3.up * 1.85f);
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

        // bệ ghế: trống có dấu +, ai bấm bệ cũng mở mời bạn bè;
        // ghế bot ✕ đá bot, ghế khách ✕ đá khách (có xác nhận)
        for (int i = 1; i < max && view != null; i++)
        {
            var sp = view.WorldToScreenPoint(SeatWorld(i) + Vector3.up * .15f);
            float cx = sp.x / Screen.width * uiW, y = Mathf.Min((1 - sp.y / Screen.height) * UH, 382);
            bool empty = i >= seats.Count || SeatEmpty(seats[i]);
            var padHit = DrawSeatPad(cx, y, empty);
            if (empty)
            {
                if (GUI.Button(padHit, "", stInvisible)) OpenSeatInvite();
                continue;
            }
            if (!netHost) continue;
            else if (seats[i].bot)
            {
                if (RedBtn(new Rect(cx - 22, y + 34, 44, 36), "✕")) KickBot(i);
            }
            else if (RedBtn(new Rect(cx - 22, y + 34, 44, 36), "✕")) AskKickGuest(i);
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

        if (GhostBtn(new Rect(x, 520, 150, 46), "‹ Thoát")) { lobbyInviteOpen = false; LeaveOnline(); screen = Scr.Menu; }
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
        DrawLobbyInvitePopup();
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

        // nền theo map phủ toàn màn hình một cảnh thống nhất như
        // demo, mờ dần ở giữa để sân + nhân vật 3D hòa vào nền,
        // vignette nhẹ hai bên — hết khung sân inset lệch tông.
        string[] mapBgs = { "bg_lobby_bamboo", "bg_lobby_school", "bg_lobby_beach",
            "bg_lobby_city_night", "bg_lobby_noel" }; // nền lobby không lưới, khớp World.Themes
        var lobbyBg = MenuTex(mapBgs[Mathf.Clamp(selMap, 0, mapBgs.Length - 1)]);
        lobbyBgTex = lobbyBg != null ? lobbyBg : menuBgCur; // vẽ phía sau nhân vật

        // quay lại + logo
        var backTex = MenuTex("icon_back");
        if (backTex != null)
        {
            if (ImgBtn(new Rect(10, 8, 54, 54), backTex)) { lobbyInviteOpen = false; LeaveOnline(); screen = Scr.Menu; return; }
        }
        else if (GhostBtn(new Rect(10, 10, 90, 44), "‹ " + L("Thoát", "Exit"))) { lobbyInviteOpen = false; LeaveOnline(); screen = Scr.Menu; return; }
        var logo = MenuTex("logo_shuttlebreaker");
        if (logo != null)
        {
            float lw = 330, lh = lw * logo.height / logo.width;
            GUI.DrawTexture(new Rect(uiW / 2 - lw / 2, 0, lw, lh), logo);
        }
        else Logo(uiW / 2, 0, .6f);
        if (!netHost && netStatus != "")
            ShadowText(new Rect(uiW / 2 - 300, 92, 600, 26), netStatus, St(stMid, 16), Color.white);

        DrawLobbyLeft(panelMode, max);
        DrawLobbyRight(startTex, max);
        DrawLobbyCharCards();
        DrawLobbySeats(); // bệ/pill tên/nút ghế đè mép trên panel thẻ như demo
        DrawKickConfirm();
        DrawLobbyInvitePopup();
    }

    // Tên/avatar trên đầu nhân vật 3D + bệ ghế phát sáng như demo:
    // ghế trống bệ + dấu + (cả chủ phòng lẫn khách bấm đều mở mời
    // bạn bè), ghế bot ✕ đá bot + mũi tên đổi nhân vật, ghế khách
    // ✕ đỏ đá khách có xác nhận (chỉ host thấy nút).
    void DrawLobbySeats()
    {
        var view = cam; // camGo không có tag MainCamera, Camera.main sẽ null
        if (view == null) return;
        GUI.color = Color.white;
        // Thứ tự lớp: DrawOnline đã vẽ panel thẻ nhân vật trước nên
        // bệ ghế không bị panel che. Trong các ghế, vẽ ghế xa (cao
        // trên màn hình) trước, ghế gần (thấp hơn) sau; hai lượt:
        // lượt 1 chỉ bệ/dấu +, lượt 2 bảng tên lồng mặt trước bục.
        var order = new List<int> { 0, 1, 2, 3 };
        var pos = new Vector2[4];
        for (int i = 0; i < 4; i++)
        {
            var sp2 = view.WorldToScreenPoint(SeatWorld(i) + Vector3.up * .15f);
            pos[i] = new Vector2(sp2.x / Screen.width * uiW,
                (1 - sp2.y / Screen.height) * UH);
        }
        order.Sort((a, b) => pos[a].y.CompareTo(pos[b].y));
        foreach (int i in order)
        {
            float bx = pos[i].x, by = pos[i].y;
            bool empty = i >= MaxSeats || i >= seats.Count || SeatEmpty(seats[i]);
            var padHit = DrawSeatPad(bx, by, empty, i == 3 ? .76f : .60f);
            if (empty && GUI.Button(padHit, "", stInvisible))
            {
                if (i >= MaxSeats && netHost) SetDoubles(true);
                else OpenSeatInvite();
            }
        }
        foreach (int i in order)
        {
            float bx = pos[i].x, by = pos[i].y;
            bool empty = i >= MaxSeats || i >= seats.Count || SeatEmpty(seats[i]);
            if (empty) continue;
            // Bảng tên lồng vào mặt trước bục pha lê như biển tên gắn
            // trên bục: đè lên thành trước của bục, không rời xuống dưới.
            var pad = SeatPadRect(bx, by, i == 3 ? .76f : .60f);
            float pw = Mathf.Max(112, pad.width * .94f);
            var r = new Rect(bx - pw / 2, pad.yMax - 20, pw, 30);
            // khung biển: quầng sáng + kính đậm + viền cyan + đinh tán
            Circle(new Rect(r.x - 5, r.y - 4, r.width + 10, r.height + 10),
                new Color(.20f, .85f, 1f, .22f));
            GlassPill(r, new Color(.02f, .12f, .30f, .96f), CyanBorder);
            Panel(new Rect(r.x + 10, r.y + 2, r.width - 20, 2),
                new Color(.85f, .98f, 1f, .55f));
            Circle(new Rect(r.x + 5, r.y + 4, 5, 5), new Color(.80f, .97f, 1f, .95f));
            Circle(new Rect(r.x + 5, r.yMax - 9, 5, 5), new Color(.80f, .97f, 1f, .95f));
            bool canKick = netHost && i > 0;
            string av = seats[i].av;
            var avR = new Rect(r.x + 12, r.y + 3, 24, 24);
            Circle(new Rect(avR.x - 2, avR.y - 2, 28, 28), CyanBorder);
            if (seats[i].bot)
            {
                var botAv = MenuTex("avatar_char" + Mathf.Clamp(seats[i].ch, 0, 3));
                if (botAv != null) GUI.DrawTexture(avR, botAv);
            }
            else if (!string.IsNullOrEmpty(av))
            {
                Texture2D tex;
                if (!lobbyAvatars.TryGetValue(av, out tex)) StartCoroutine(LoadLobbyAvatar(av));
                else if (tex != null) DrawCircleAvatar(avR, tex);
            }
            string label = seats[i].bot ? "BOT" : (i == 0 ? "★ " : "") + seats[i].name;
            ShadowText(new Rect(r.x + 42, r.y, r.width - 48 - (canKick ? 30 : 0), 30),
                label, St(stMid, 14, align: TextAnchor.MiddleLeft), Color.white);
            if (!canKick) continue;
            // dấu ✕ đá gắn ở đầu phải biển tên
            var xr = new Rect(r.xMax - 30, r.y + 3, 24, 24);
            Circle(xr, new Color(.88f, .20f, .18f, .96f));
            if (GUI.Button(xr, "", stInvisible))
            {
                if (seats[i].bot) KickBot(i); else AskKickGuest(i);
            }
            ShadowText(xr, "✕", St(stMid, 14), Color.white);
        }
    }

    // Panel trái: chế độ, độ khó bot, thêm bot, map, cầu/chạm
    void DrawLobbyLeft(Texture2D panelMode, int max)
    {
        float px = 8, py = 78, pw = 248, ph = UH - py - 8;
        GUI.DrawTexture(new Rect(px, py, pw, ph), panelMode, ScaleMode.StretchToFill, true);
        DarkenLobbyPanel(new Rect(px, py, pw, ph));
        LobbyTab(new Rect(px, py, pw, ph), L("CHỌN CHẾ ĐỘ", "SELECT MODE"));
        var modeSel = MenuTex("btn_mode_selected");
        var modeNor = MenuTex("btn_mode_normal");
        float y = py + 26;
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
        ShadowText(new Rect(px + 18, y, pw - 36, 26), L("ĐỘ KHÓ BOT", "BOT DIFFICULTY"),
            St(stMid, 16), Yellow);
        y += 28;
        var diffSel = MenuTex("btn_difficulty_selected");
        var diffNor = MenuTex("btn_difficulty_normal");
        for (int d = 0; d < 3; d++)
        {
            var dr = new Rect(px + 14 + d * ((pw - 28) / 3f), y, (pw - 28) / 3f - 5, 44);
            string dn = langEN ? DiffNamesEn[d] : DiffNames[d].ToUpperInvariant();
            bool hit = diffSel != null && diffNor != null
                ? ImgBtn(dr, d == selDiff ? diffSel : diffNor, dn,
                    dn.Length > 5 ? 11 : 14, labelInset: 10)
                : Chip(dr, dn, d == selDiff, St(stBtn, dn.Length > 5 ? 12 : 14));
            if (hit && netHost) { selDiff = d; SavePrefs(); netHelloT = 0f; }
        }
        y += 52;
        var addTex = MenuTex("btn_addbot");
        var addR = new Rect(px + 18, y, pw - 36, 52);
        bool canAdd = netHost && HasEmptySeat;
        if (!canAdd) GUI.color = new Color(1, 1, 1, .45f);
        bool addHit;
        if (addTex != null)
        {
            addHit = ImgBtn(addR, addTex);
            // icon robot vẽ sẵn bên phải nút: chữ căn trong vùng trái icon
            ShadowText(new Rect(addR.x + 82, addR.y, addR.width - 146, addR.height),
                L("THÊM BOT", "ADD BOT"), St(stBtn, 20), Color.white);
        }
        else addHit = BlueBtn(addR, "+ " + L("THÊM BOT", "ADD BOT"), St(stBtn, 18));
        GUI.color = Color.white;
        if (addHit && canAdd) AddBot();
        y += 60;
        ShadowText(new Rect(px + 18, y, pw - 36, 26), L("CHỌN MAP", "SELECT MAP"),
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
        ShadowText(new Rect(mapR.x + 34, mapR.yMax - 26, mapR.width - 68, 24),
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
        float pw = 196, px = uiW - pw - 8, y = 12;
        var barTex = MenuTex("bar_roomcode");
        var barR = new Rect(px, y, pw, 58);
        if (barTex != null) GUI.DrawTexture(barR, barTex, ScaleMode.StretchToFill, true);
        else Pill(barR, new Color(.04f, .16f, .34f, .9f));
        // bar_roomcode có sẵn icon người ở mép trái (khoảng px+14..px+44):
        // nhãn xếp hai dòng ngay phải icon, mã phòng ở giữa, icon sao chép
        // tách riêng ở đầu phải — ba vùng không đè nhau
        ShadowText(new Rect(px + 38, y + 4, 46, 50), L("MÃ\nPHÒNG", "ROOM"),
            St(stMid, 11, align: TextAnchor.MiddleLeft), Yellow);
        ShadowText(new Rect(px + 84, y + 2, 72, 54),
            netCode == "" ? "------" : netCode, St(stBig, 20), Color.white);
        var copyTex = MenuTex("icon_copy");
        if (copyTex != null && netCode != "" &&
            ImgBtn(new Rect(px + pw - 39, y + 12, 34, 34), copyTex))
        { GUIUtility.systemCopyBuffer = netCode; Toast(L("Đã sao chép mã phòng", "Room code copied")); }
        y += 64;
        // thanh nhập mã như demo: một thanh dài, nhãn nằm trong thanh
        // khi chưa gõ, nút VÀO ở đầu phải thanh
        netJoinCode = DarkTextField(new Rect(px, y, pw - 58, 46),
            netJoinCode.ToUpperInvariant(), 6);
        if (netJoinCode == "")
            ShadowText(new Rect(px + 6, y, pw - 70, 46),
                L("NHẬP MÃ PHÒNG", "ENTER ROOM CODE"),
                St(stMid, 13),
                new Color(.62f, .88f, 1f, .75f));
        if (BlueBtn(new Rect(px + pw - 54, y, 54, 46), L("VÀO", "JOIN"), St(stBtn, 17)))
            NetJoinRoom();
        y += 62;
        // bạn bè: panel không chữ + hàng mời như menu
        float fh = 240;
        var panelF = MenuTex("panel_friends_notext");
        if (panelF != null) GUI.DrawTexture(new Rect(px, y, pw, fh), panelF, ScaleMode.StretchToFill, true);
        else Panel(new Rect(px, y, pw, fh), new Color(.04f, .16f, .34f, .88f));
        DarkenLobbyPanel(new Rect(px, y, pw, fh));
        LobbyTab(new Rect(px, y, pw, fh), L("BẠN BÈ", "FRIENDS"));
        float fy = y + 26;
        if (string.IsNullOrEmpty(firebaseUid))
        {
            ShadowText(new Rect(px + 14, fy + 26, pw - 28, 52),
                L("Đăng nhập Google\nđể mời bạn vào phòng", "Sign in with Google\nto invite friends"),
                St(stMid, 15), new Color(1, 1, 1, .92f));
            if (MenuV2Btn(new Rect(px + 24, fy + 86, pw - 48, 46),
                    L("ĐĂNG NHẬP", "SIGN IN"), true, 18))
                BeginGoogleLogin();
        }
        else
        {
            int shown = 0;
            foreach (var f in invites)
            {
                if (shown >= 3) break;
                if (LobbyFriendRow(px, fy, pw, f.name + L(" rủ chơi", " invites you"), L("VÀO", "JOIN")))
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
                if (LobbyFriendRow(px, fy, pw, f.name, "+"))
                {
                    if (CanInviteMore) Invite(f);
                    else Toast(netDoubles
                        ? L("Phòng 2v2 đã đủ 4 người", "2v2 room is full (4 players)")
                        : L("Phòng 1v1 đã đủ 2 người — chọn 2v2 để mời thêm",
                            "1v1 room is full — switch to 2v2 to invite more"));
                    return;
                }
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
            float sw = 270 * pulse, sh = sw * startTex.height / startTex.width;
            if (ImgBtn(new Rect(uiW - 139 - sw / 2, UH - 66 - sh / 2, sw, sh), startTex))
            {
                FillSeatsWithBots(); // ghế trống tự điền bot như cũ
                StartLobby();
                return;
            }
            y = UH - 112;
            ShadowText(new Rect(px, y - 26, pw, 24),
                HasHumanOpponent
                    ? L("Đã có người thật — online!", "Real player in — online!")
                    : L("Chơi với bot · phòng đang mở",
                        "Play bots · room is open"),
                St(stSmall, 13), CyanLight);
        }
        else
            ShadowText(new Rect(px, y + 30, pw, 52),
                L("Chờ chủ phòng\nbắt đầu...", "Waiting for host\nto start..."),
                St(stBig, 22), Color.white);
    }

    // Hàng bạn bè gọn: avatar chữ cái, tên, nút +
    bool LobbyFriendRow(float px, float y, float pw, string name, string btn)
    {
        GlassPill(new Rect(px + 8, y + 2, pw - 16, 50), new Color(.03f, .12f, .26f, .85f), CyanBorder);
        var av = new Rect(px + 14, y + 7, 40, 40);
        Circle(av, new Color(.16f, .42f, .78f, .95f));
        ShadowText(av, string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant(),
            St(stMid, 18), Color.white);
        ShadowText(new Rect(px + 60, y, pw - 114, 54), name,
            St(stMid, 15, align: TextAnchor.MiddleLeft), Color.white);
        return BlueBtn(new Rect(px + pw - 52, y + 8, 40, 38), btn, St(stBtn, btn == "+" ? 24 : 12));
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
        Text(new Rect(badgeR.x + 4, badgeR.y, badgeR.width - 8, badgeR.height),
            badge, St(stMid, bfs), Color.Lerp(col, Color.black, .25f));
        // tên + class chữ thật, căn trái trong thanh tên
        int fs = r.width >= 84 ? 12 : r.width >= 64 ? 11 : 10;
        ShadowText(new Rect(bar.x + 7, bar.y + 1, bar.width - 12, 16),
            Chars[i].name, St(stMid, fs, align: TextAnchor.MiddleLeft), Color.white);
        Text(new Rect(bar.x + 7, bar.y + bar.height - 12, bar.width - 34, 11),
            cls.ToUpperInvariant(), St(stMid, 8, align: TextAnchor.MiddleLeft),
            new Color(1, 1, 1, .85f));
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
        float cw = Mathf.Min(80f, (uiW - 548 - (Chars.Length - 1) * gap) / Chars.Length);
        float chh = 104; // tỉ lệ thẻ mẫu 2 dọc hơn mẫu A
        float total = Chars.Length * cw + (Chars.Length - 1) * gap;
        // đáy giữa-trái như demo: sát panel trái, chừa cột phải cho BẮT ĐẦU
        float x0 = 292;
        // Panel bao ngoài: PNG panel_character_notext tái tổ hợp họa
        // tiết từ panel_mode_notext (góc cắt chéo, tab lông cầu) cùng
        // phong cách panel chế độ/bạn bè. Thiếu asset thì fallback
        // panel vẽ tay cũ, không crash.
        var panel = new Rect(x0 - 30, UH - chh - 44, total + 60, chh + 40);
        var panelChar = MenuTex("panel_character_notext");
        if (panelChar != null)
        {
            GUI.DrawTexture(panel, panelChar, ScaleMode.StretchToFill, true);
            Panel(new Rect(panel.x + 9, panel.y + 9, panel.width - 18, panel.height - 18),
                new Color(.02f, .10f, .26f, .34f));
        }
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
        var charTab = new Rect(panel.x + 10, panel.y - 15, 190, 30);
        GlassPill(charTab, new Color(.03f, .14f, .32f, .96f), CyanBorder);
        ShadowText(new Rect(charTab.x + 16, charTab.y, charTab.width - 24, charTab.height),
            L("CHỌN NHÂN VẬT", "CHOOSE CHARACTER"),
            St(stMid, 15, align: TextAnchor.MiddleLeft), Color.white);
        if (canPickBot)
        {
            float tw = 92;
            if (Chip(new Rect(panel.xMax - tw * 2 - 8, panel.y - 15, tw, 30),
                    L("Của tôi", "Mine"), !lobbyPickBotChar, St(stBtn, 13)))
                lobbyPickBotChar = false;
            if (Chip(new Rect(panel.xMax - tw - 4, panel.y - 15, tw, 30),
                    L("Bot đối thủ", "Opponent bot"), lobbyPickBotChar, St(stBtn, 13)))
                lobbyPickBotChar = true;
        }
        float y0 = panel.y + 28;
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
