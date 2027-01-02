using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

// Sảnh kiểu TFT: nhân vật đứng trên sân, chủ phòng chọn chế độ/map/cầu, ai cũng tự chọn nhân vật.
public partial class Game
{
    readonly GameObject[] lobbyModels = new GameObject[4];
    readonly Transform[][] lobbyBones = new Transform[4][];
    readonly int[] lobbyChars = new int[4];
    // Hero mới (Sơn Ca/Hổ Vàng/Anh Bảy) dựng bằng prefab + Animator
    // thật (Game.HeroesNew.cs), không có xương Glb kiểu cũ: ghế nào
    // dựng được model mới thì lobbyNewModel bật, PoseLobbyModel chỉ
    // bob/jump/yaw root và để clip Idle tự diễn; dựng lỗi (null) thì
    // fallback Glb charN + pose xương cũ như Chị Đại.
    readonly Animator[] lobbyAnimators = new Animator[4];
    readonly bool[] lobbyNewModel = new bool[4];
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
    // Icon cầu đá theo màu, khớp thứ tự ShuttleNames (Trắng/Vàng/Hồng/Đỏ):
    // nút chọn cầu trong lobby tự đổi icon theo selShuttle đang chọn
    static readonly string[] ShuttleIconNames =
        { "shuttle_white", "shuttle_yellow", "shuttle_pink", "shuttle_red" };
    void DrawShuttleIcon(Rect chip)
    {
        int i = Mathf.Clamp(selShuttle, 0, ShuttleIconNames.Length - 1);
        var tex = MenuTex(ShuttleIconNames[i]);
        if (tex != null)
            GUI.DrawTexture(new Rect(chip.x + 3, chip.y + 2, chip.height - 4, chip.height - 4),
                tex, ScaleMode.ScaleToFit, true);
    }
    int heroPopup = -1, cardPress = -1; float cardPressT; bool cardLongFired;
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

    // Bục vẽ bằng tấm 3D nằm SAU model, nên model không bao giờ bị bục che
    // (IMGUI luôn vẽ đè lên 3D nên không vẽ bục bằng GUI được)
    readonly GameObject[] lobbyPads = new GameObject[4];

    void UpdateLobbyPads()
    {
        var tex = MenuTex("pad_crystal");
        if (lobbyBackdrop == null || tex == null || uiW <= 0) return;
        for (int i = 0; i < 4; i++)
        {
            if (lobbyPads[i] == null)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.GetComponent<Renderer>().material = new Material(Shader.Find("Unlit/Transparent"));
                q.layer = LobbyLayer;
                q.transform.SetParent(cam.transform, false);
                lobbyPads[i] = q;
            }
            lobbyPads[i].GetComponent<Renderer>().material.mainTexture = tex;
            var foot = cam.WorldToViewportPoint(SeatWorld(i) + Vector3.up * .02f);
            // cùng khung với SeatPadRect để nút bấm và bảng tên vẫn khớp
            var r = SeatPadRect(foot.x * uiW, (1 - foot.y) * UH, i == 3 ? .76f : .60f);
            float depth = foot.z + 1.2f; // lùi sau model (cả khi vung tay, xoay người)
            var center = new Vector3(r.center.x / uiW, 1 - r.center.y / UH, depth);
            float h = 2f * depth * Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
            var tr = lobbyPads[i].transform;
            tr.localPosition = cam.transform.InverseTransformPoint(cam.ViewportToWorldPoint(center));
            tr.localScale = new Vector3(r.width / uiW * h * cam.aspect, r.height / UH * h, 1);
        }
    }

    void CloseLobbyBackdrop()
    {
        for (int i = 0; i < 4; i++)
        {
            if (lobbyPads[i] != null) Destroy(lobbyPads[i]);
            lobbyPads[i] = null;
        }
        lobbyBgTex = null;
        if (lobbyBackdrop == null) return;
        if (cam != null) cam.cullingMask = lobbyOldMask;
        Destroy(lobbyBackdrop);
        lobbyBackdrop = null;
    }

    void OpenSolo()
    {
        OpenOnline(); netHost = true; mySeat = 0; netCode = "";
        seats.Add(new Seat { id = netId, ch = selChar, name = playerName, av = MyAvatarUrl });
        while (seats.Count < (netDoubles ? 4 : 2)) AddBot();
    }

    // Điểm giữa hai bàn chân so với gốc model (mỗi nhân vật lệch một kiểu)
    readonly Vector3[] lobbyFoot = new Vector3[4];

    static Vector3 FootCenter(GameObject root)
    {
        var smr = root.GetComponentInChildren<SkinnedMeshRenderer>();
        if (smr == null || smr.sharedMesh == null || !smr.sharedMesh.isReadable) return Vector3.zero;
        var v = smr.sharedMesh.vertices;
        var toRoot = root.transform.worldToLocalMatrix * smr.transform.localToWorldMatrix;
        float low = float.MaxValue, high = float.MinValue;
        for (int n = 0; n < v.Length; n++)
        {
            v[n] = toRoot.MultiplyPoint3x4(v[n]);
            low = Mathf.Min(low, v[n].y); high = Mathf.Max(high, v[n].y);
        }
        // chỉ lấy 7% chiều cao dưới cùng (giày), tóc đuôi ngựa/tay không ảnh hưởng
        var feet = new Bounds(); bool any = false;
        foreach (var q in v)
        {
            if (q.y > low + (high - low) * .07f) continue;
            if (!any) { feet = new Bounds(q, Vector3.zero); any = true; }
            else feet.Encapsulate(q);
        }
        return Vector3.Scale(new Vector3(feet.center.x, 0, feet.center.z), root.transform.localScale);
    }

    // Độ lệch chân so với gốc model để chân chạm đúng tâm/mặt bục:
    // XZ lấy FootCenter (giữa hai giày), mesh không đọc được (prefab
    // hero mới) thì lấy tâm bounds renderer. useBoundsY (model mới):
    // thêm Y = đáy bounds - gốc, gốc không nằm ở chân vẫn chạm bục;
    // model Glb cũ gốc đã ở chân nên giữ Y = 0 như trước.
    static Vector3 LobbyFootOffset(GameObject root, bool useBoundsY)
    {
        var foot = FootCenter(root);
        bool any = false; var b = new Bounds();
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        if (!any) return foot;
        var p = root.transform.position;
        if (foot.x == 0f && foot.z == 0f)
            foot = new Vector3(b.center.x - p.x, 0, b.center.z - p.z);
        // kẹp an toàn: bounds skinned bất thường không đẩy model
        // lệch/bay khỏi bục (model cao 1.55, chân lệch gốc tối đa ~nửa thân)
        foot.x = Mathf.Clamp(foot.x, -.6f, .6f);
        foot.z = Mathf.Clamp(foot.z, -.6f, .6f);
        if (useBoundsY) foot.y = Mathf.Clamp(b.min.y - p.y, -1.55f, .3f);
        return foot;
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
            UpdateLobbyPads();
            UpdateLobbyDrag();
            for (int i = 0; i < 4; i++)
            {
                int want = i < seats.Count && i < (netDoubles ? 4 : 2) && !SeatEmpty(seats[i]) ? seats[i].ch : -1;
                if (lobbyModels[i] == null || lobbyChars[i] != want)
                {
                    if (lobbyModels[i] != null) Destroy(lobbyModels[i]);
                    lobbyModels[i] = null; lobbyBones[i] = null;
                    lobbyAnimators[i] = null; lobbyNewModel[i] = false;
                    if (want < 0) { lobbyChars[i] = want; continue; }
                    GameObject model = null;
                    if (IsNewHero(want))
                    {
                        model = BuildHeroModel(want, 1.55f, out var anim);
                        if (model != null)
                        {
                            lobbyAnimators[i] = anim; lobbyNewModel[i] = true;
                            // Idle lệch pha từng ghế cho khỏi nhún đồng loạt
                            PlayHeroClip(anim, "Idle", (i * .23f) % 1f, 1f);
                        }
                    }
                    if (model == null) // Chị Đại / hero dữ liệu / hero mới dựng lỗi
                        model = Glb.BuildCharacter("char" + want, CharTex(want, i == mySeat ? selOutfit : 0), 1.55f, false, out lobbyBones[i]);
                    lobbyModels[i] = model;
                    SetLobbyLayer(lobbyModels[i]);
                    lobbyFoot[i] = LobbyFootOffset(lobbyModels[i], lobbyNewModel[i]);
                    lobbyChars[i] = want;
                }
                PoseLobbyModel(i);
            }
            yield return null;
        }
        for (int i = 0; i < 4; i++)
        {
            if (lobbyModels[i] != null) Destroy(lobbyModels[i]);
            lobbyModels[i] = null; lobbyBones[i] = null;
            lobbyAnimators[i] = null; lobbyNewModel[i] = false;
        }
        CloseLobbyBackdrop();
        lobbyRunning = false;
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
            else jumpY = Mathf.Sin(lobbyJumpT[i] * Mathf.PI) * .10f;
        }
        float bob = Mathf.Abs(Mathf.Sin(t * 2.3f + ph)) * .02f;
        root.transform.position = SeatWorld(i) + Vector3.up * (bob * .5f + jumpY); // chân đặt đúng tâm đĩa bục
        float sway = Mathf.Sin(t * 1.6f + ph) * 7f; // xoay người nhẹ qua lại
        // Model dựng facing +Z, camera sảnh ở +Z nhìn -Z nên yaw 0
        // là quay mặt ra camera (đúng hướng); lobbyYaw chỉ là góc kéo.
        float yaw = sway + lobbyYaw[i];
        // Hero mới: chỉ bob/jump/yaw root, không nghiêng roll và
        // không áp pose xương Glb cũ (shL/head/chest...) lên rig
        // Animator thật — clip Idle tự lo tay/đầu/ngực.
        root.transform.rotation = lobbyNewModel[i]
            ? Quaternion.Euler(0, yaw, 0)
            : Quaternion.Euler(0, yaw, Mathf.Sin(t * 2.3f + ph) * 1.6f);
        root.transform.position -= root.transform.rotation * lobbyFoot[i]; // đưa giữa hai chân về tâm bục
        if (lobbyNewModel[i]) return;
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
            // Camera nhìn -Z nên +X hiện bên trái màn hình: yaw dương
            // quay mặt model sang trái. Trừ dx để kéo phải model quay
            // phải theo ngón tay (trước đây ngược hướng), ~650px/vòng.
            lobbyYaw[lobbyDragSeat] -= (pos.x - lobbyDragLast.x) * .55f;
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
        if (url.StartsWith("char:")) // người chơi chọn avatar nhân vật
        { lobbyAvatars[url] = MenuTex("avatar_char" + url.Substring(5)); yield break; }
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
        // Thu bục còn ~55% bản cũ (330 -> 182) cho vừa model; tâm
        // đĩa kính trong pad_crystal.png ở ~40% chiều cao ảnh nên
        // neo điểm đó đúng chân model (footY), model đứng trên bục
        // thay vì đứng sau bục khổng lồ như ảnh chụp thật.
        float w = 182 * k, h = w * 637f / 1024f; // tỉ lệ pad_crystal.png
        return new Rect(cx - w / 2, footY - h * .40f, w, h);
    }

    // Bục mẫu B: đá pha lê trong suốt nhiều mặt quanh mặt bục kính,
    // lõi cyan phát sáng từ trong, đổ bóng. Ghế trống dấu + giữ nguyên.
    Rect DrawSeatPad(float cx, float footY, bool empty, float k = 1f)
    {
        // Bục PNG pha lê pad_crystal vẽ dưới model (ghế trống cũng
        // có bục + dấu +), bảng tên nằm dưới bục ở DrawLobbySeats.
        float t = Time.realtimeSinceStartup;
        var pad = SeatPadRect(cx, footY, k);
        Circle(new Rect(pad.x + pad.width * .14f, pad.yMax - 11 * k, pad.width * .72f, 15 * k),
            new Color(0, .08f, .20f, .30f)); // bóng đổ dưới bục
        var tex = MenuTex("pad_crystal");
        if (tex != null)
        {
            // sảnh mới đã có bục 3D phía sau model, chỉ lobby cũ vẽ bằng GUI
            if (lobbyPads[0] == null) GUI.DrawTexture(pad, tex, ScaleMode.StretchToFill, true);
        }
        else Circle(pad, new Color(.05f, .55f, .95f, .45f));
        if (empty)
        {
            // Popup mô tả hero đang mở: ẩn dấu + ghế trống để không
            // lộ/đè sau panel popup (bục pha lê vẫn hiện mờ sau lớp phủ).
            if (heroPopup < 0)
            {
                float bob = Mathf.Sin(t * 2.6f) * 3f;
                ShadowText(new Rect(cx - 30, footY - 74 + bob, 60, 52), "+",
                    St(stBig, 48), new Color(.80f, .98f, 1f, 1f));
            }
            return new Rect(cx - 72 * k, footY - 78, 144 * k, 118 * k + 44);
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

        // bục PNG hiện sẵn mọi ghế kể cả ghế trống/ghế ngoài chế độ;
        // trống có dấu +, ai bấm bệ cũng mở mời bạn bè (ghế ngoài
        // 1v1 thì host bấm tự chuyển 2v2); ghế bot ✕ đá bot, ghế
        // khách ✕ đá khách (có xác nhận), nút nằm dưới bục.
        for (int i = 0; i < 4 && view != null; i++)
        {
            var sp = view.WorldToScreenPoint(SeatWorld(i) + Vector3.up * .02f); // điểm chân model, tâm đĩa bục neo tại đây
            float cx = sp.x / Screen.width * uiW, y = Mathf.Min((1 - sp.y / Screen.height) * UH, 336); // bục + nút ✕ trên panel thẻ cũ (418)
            bool empty = i >= max || i >= seats.Count || SeatEmpty(seats[i]);
            float k = i == 3 ? .76f : .60f;
            var padHit = DrawSeatPad(cx, y, empty, k);
            if (empty)
            {
                if (heroPopup < 0 && GUI.Button(padHit, "", stInvisible))
                {
                    if (i >= max && netHost) SetDoubles(true);
                    else OpenSeatInvite();
                }
                continue;
            }
            if (!netHost || i == 0) continue;
            var pad = SeatPadRect(cx, y, k);
            if (seats[i].bot)
            {
                if (RedBtn(new Rect(cx - 22, pad.yMax + 10, 44, 36), "✕")) KickBot(i);
            }
            else if (RedBtn(new Rect(cx - 22, pad.yMax + 10, 44, 36), "✕")) AskKickGuest(i);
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
            var shuttleChipOld = new Rect(x + 420, 472, 116, 40);
            bool shuttleClickedOld = Chip(shuttleChipOld, "      ✓ " + ShuttleDisplayName() + " ›", true, St(stBtn, 10));
            if (shuttleClickedOld)
            {
                selShuttle = (selShuttle + 1) % ShuttleNames.Length; SavePrefs(); netHelloT = 0f;
                Toast(L("Cầu: ", "Shuttle: ") + ShuttleDisplayName());
            }
            DrawShuttleIcon(shuttleChipOld);
            if (BlueBtn(new Rect(x + 542, 472, 118, 40), "Chạm " + (maxTouches == 0 ? "∞" : maxTouches.ToString()) + " ›", St(stBtn, 15)))
            { maxTouches = maxTouches == 3 ? 5 : maxTouches == 5 || maxTouches == 6 ? 0 : 3; SavePrefs(); netHelloT = 0f; }
        }
        else Text(new Rect(x, 472, w, 40), (netDoubles ? "2 VS 2" : "1 VS 1") + " · " + DiffNames[selDiff] + " · " + World.Themes[selMap].name + " · " + L("Cầu ", "Shuttle ") + ShuttleDisplayName(), St(stMid, 16), Navy);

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
        var startTex = LangTex("btn_start", "btn_batdau");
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
        // Popup mô tả hero vẽ sau cùng, trên cả bệ ghế/bảng tên:
        // trước đây vẽ trong DrawLobbyCharCards nên dấu + ghế trống
        // và bảng tên (DrawLobbySeats vẽ sau) đè lên panel popup.
        if (heroPopup >= 0 && heroPopup < Chars.Length) DrawHeroPopup(heroPopup);
    }

    // Tag tên dưới bục nhân vật 3D + bệ ghế phát sáng như demo:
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
            var sp2 = view.WorldToScreenPoint(SeatWorld(i) + Vector3.up * .02f); // điểm chân model, tâm đĩa bục neo tại đây
            pos[i] = new Vector2(sp2.x / Screen.width * uiW,
                (1 - sp2.y / Screen.height) * UH);
        }
        order.Sort((a, b) => pos[a].y.CompareTo(pos[b].y));
        foreach (int i in order)
        {
            float bx = pos[i].x, by = pos[i].y;
            bool empty = i >= MaxSeats || i >= seats.Count || SeatEmpty(seats[i]);
            var padHit = DrawSeatPad(bx, by, empty, i == 3 ? .76f : .60f);
            // popup hero đang mở: ghế trống không nhận bấm xuyên panel
            if (empty && heroPopup < 0 && GUI.Button(padHit, "", stInvisible))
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
            // ở mặt trước bục nhưng hạ thấp dưới mép bục, không che pha lê.
            var pad = SeatPadRect(bx, by, i == 3 ? .76f : .60f);
            float pw = Mathf.Max(104, pad.width * .96f);
            float ry = pad.yMax + 6; // dưới mép bục, không che pha lê
            // Bảng tên ghế trái/giữa không đè panel chọn nhân vật
            // (panel x 262..~702, tab tiêu đề mép trên UH-163):
            // nếu chồng ngang panel thì kẹp đáy bảng tên trên tab.
            if (bx - pw / 2 < 702 && bx + pw / 2 > 262)
                ry = Mathf.Min(ry, UH - 163 - 36);
            var r = new Rect(bx - pw / 2, ry, pw, 30);
            // khung biển: quầng sáng + kính đậm + viền cyan + đinh tán
            Circle(new Rect(r.x - 5, r.y - 4, r.width + 10, r.height + 10),
                new Color(.20f, .85f, 1f, .22f));
            GlassPill(r, new Color(.02f, .12f, .30f, .96f), CyanBorder);
            Panel(new Rect(r.x + 10, r.y + 2, r.width - 20, 2),
                new Color(.85f, .98f, 1f, .55f));
            Circle(new Rect(r.x + 5, r.y + 4, 5, 5), new Color(.80f, .97f, 1f, .95f));
            Circle(new Rect(r.x + 5, r.yMax - 9, 5, 5), new Color(.80f, .97f, 1f, .95f));
            bool canKick = netHost && i > 0;
            // Tag tên dưới bục không có avatar/sao, chỉ tên căn giữa
            // (chừa đối xứng hai bên khi có nút ✕ đá ở đầu phải).
            string label = seats[i].bot ? "BOT" : seats[i].name;
            float textInset = canKick ? 36 : 12;
            ShadowText(new Rect(r.x + textInset, r.y, r.width - textInset * 2, 30),
                label, St(stMid, 14, align: TextAnchor.MiddleCenter), Color.white);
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
        y += 84;
        // cầu + số chạm cuối panel: nhãn rõ trên từng nút (trước chỉ ghi
        // "Trắng ›" nên không biết đó là chọn cầu), khách vẫn thấy
        // tên cầu chủ phòng đã chọn trên nút; đổi cầu có toast xác nhận
        var half = (pw - 40) / 2f;
        ShadowText(new Rect(px + 16, y, half, 18), L("CẦU ĐANG CHỌN", "SHUTTLE"),
            St(stSmall, 11), Yellow);
        ShadowText(new Rect(px + 20 + half, y, 66, 18), L("SỐ CHẠM", "TOUCHES"),
            St(stSmall, 10), Yellow);
        ShadowText(new Rect(px + pw - 54, y, 42, 18), L("VÁN", "SETS"), St(stSmall, 10), Yellow);
        // chip sel=true (nền cam nhạt, viền trắng, dấu ✓): trạng thái
        // đang chọn nổi rõ giữa panel tối; bấm để đổi mẫu cầu kế tiếp,
        // icon cầu đá bên trái tự đổi màu theo mẫu đang chọn (khách cũng
        // thấy icon màu cầu chủ phòng đã chọn, chỉ chủ phòng bấm đổi được)
        var shuttleChip = new Rect(px + 16, y + 18, half, 34);
        bool shuttleClicked = Chip(shuttleChip, "      ✓ " + ShuttleDisplayName() + " ›", true, St(stBtn, 11));
        if (shuttleClicked && netHost)
        {
            selShuttle = (selShuttle + 1) % ShuttleNames.Length; SavePrefs(); netHelloT = 0f;
            Toast(L("Cầu: ", "Shuttle: ") + ShuttleDisplayName());
        }
        DrawShuttleIcon(shuttleChip);
        if (BlueBtn(new Rect(px + pw - 54, y + 18, 44, 34), "BO" + bestOf, St(stBtn, 12)) && netHost)
        { bestOf = bestOf == 1 ? 3 : 1; SavePrefs(); netHelloT = 0f; }
        if (BlueBtn(new Rect(px + 20 + half, y + 18, 66, 34),
                L("Chạm ", "Hits ") + (maxTouches == 0 ? "∞" : maxTouches.ToString()), St(stBtn, 11)) && netHost)
        { maxTouches = maxTouches == 3 ? 5 : maxTouches == 5 || maxTouches == 6 ? 0 : 3; SavePrefs(); netHelloT = 0f; }
        if (!netHost)
            ShadowText(new Rect(px + 10, y + 53, pw - 20, 18),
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

    // Thẻ mẫu 2: màu nền từng nhân vật (gradient), chỉ nhân vật
    // đang chọn có viền vàng phát sáng + mũi tên vàng trên thẻ.
    // Roster v1.15.0: 0 Sơn Ca · 1 Hổ Vàng · 2 Anh Bảy (không số
    // áo) · 3 Chị Đại (số 21).
    static readonly Color[] CharCardCols =
    {
        new Color(.06f, .50f, .82f), // Sơn Ca — xanh jean/cyan
        new Color(.62f, .47f, .09f), // Hổ Vàng — đen vàng (vàng sẫm đọc được trên panel tối)
        new Color(.82f, .12f, .14f), // Anh Bảy — đỏ sao vàng
        new Color(.92f, .42f, .12f), // Chị Đại — đỏ cam
    };
    // Icon class theo roster mới: Kiểm soát · Bật nhảy · Lực đập · Cứu cầu
    static readonly string[] CharClassIcons = { "\u25ce", "\u2191", "\u2726", "+" };

    // Chỗ nào trước đây hiện số áo: hero mới 0..2 không có số áo
    // nên thay icon class, Chị Đại giữ 21, nhân vật dữ liệu (4+)
    // giữ num trong config (thiếu num thì chữ cái đầu tên).
    string CharNumOrIcon(int i)
    {
        if (i >= 0 && i < 3) return CharClassIcons[i];
        if (i >= 0 && i < Chars.Length && !string.IsNullOrEmpty(Chars[i].num))
            return Chars[i].num;
        if (i == 3) return "21";
        string nm = i >= 0 && i < Chars.Length ? Chars[i].name ?? "" : "";
        return nm.Length > 0 ? nm.Substring(0, 1) : "?";
    }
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
    // Chars[i].cls ("Class Kiểm soát — ..."), bản Anh map roster
    // mới 0..3, nhân vật hot-update giữ nguyên chuỗi cls rút gọn.
    string CharClassShort(int i)
    {
        if (langEN)
        {
            string[] en = { "Control", "Jump", "Power", "Rescue" };
            if (i >= 0 && i < en.Length) return en[i];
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
        else // thiếu avatar (hero dữ liệu 4+): chữ cái đầu trên nền màu thẻ
            ShadowText(face, Chars[i].name != null && Chars[i].name.Length > 0
                ? Chars[i].name.Substring(0, 1) : "?", St(stBig, 34), new Color(1, 1, 1, .85f));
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
        string badge = (i >= 0 && i < CharClassIcons.Length ? CharClassIcons[i] + " " : "") + cls;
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

    // Thẻ chọn nhân vật dưới giữa: chỉ mặt cận cảnh như demo, nhân vật đang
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
            // popup hero đang mở: thẻ không nhận chạm xuyên panel,
            // chạm ngoài popup chỉ đóng popup (DrawHeroPopup lo)
            if (heroPopup >= 0) continue;
            // ấn giữ card: popup chỉ số + ultimate; chạm ngắn: chọn nhân vật
            var ev = Event.current;
            if (ev.type == EventType.MouseDown && r.Contains(ev.mousePosition))
            { cardPress = i; cardPressT = Time.realtimeSinceStartup; cardLongFired = false; }
            if (cardPress == i && Input.GetMouseButton(0) && !cardLongFired &&
                Time.realtimeSinceStartup - cardPressT > .45f)
            { heroPopup = i; cardLongFired = true; }
            if (GUI.Button(r, "", stInvisible) && !cardLongFired)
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
            if (ev.type == EventType.MouseUp && cardPress == i) cardPress = -1;
        }
        // popup hero vẽ ở cuối DrawOnline (trên cùng), không vẽ ở đây
    }
    // Popup mô tả hero (ấn giữ thẻ): cùng họ khung kính MenuV2Panel
    // với bạn bè/hồ sơ/cài đặt/tạm dừng — trước đây dùng GlassPill
    // (bo góc = nửa chiều cao) nên panel thành hình oval lệch tông,
    // chữ passive/ultimate tràn mép dưới oval. Vẽ sau cùng trong
    // DrawOnline; dấu + ghế trống đã ẩn trong DrawSeatPad.
    void DrawHeroPopup(int i)
    {
        var c = Chars[i];
        GUI.color = new Color(.01f, .04f, .10f, .62f);
        GUI.DrawTexture(new Rect(0, 0, uiW, UH), texWhite);
        GUI.color = Color.white;
        float pw = 540, ph = 384, px = uiW / 2 - pw / 2, py = UH / 2 - ph / 2;
        var pr = new Rect(px, py, pw, ph);
        MenuV2Panel(pr, "hero");
        // vệt màu nhân vật dưới tiêu đề, nhận diện hero theo màu thẻ
        var heroCol = i < CharCardCols.Length ? CharCardCols[i] : c.col;
        RoundRect(new Rect(px + 36, py + 132, pw - 72, 3),
            new Color(heroCol.r, heroCol.g, heroCol.b, .85f), 1.5f);
        // avatar tròn trong khung frame_avatar, đồng bộ hồ sơ/menu
        var avR = new Rect(px + 36, py + 26, 96, 96);
        Circle(new Rect(avR.x - 4, avR.y - 4, avR.width + 8, avR.height + 8),
            new Color(heroCol.r, heroCol.g, heroCol.b, .35f));
        var av = MenuTex("avatar_char" + i);
        if (av != null) DrawCircleAvatar(avR, av);
        else
        {
            Circle(avR, heroCol);
            ShadowText(avR, CharNumOrIcon(i), St(stBig, 30), Color.white);
        }
        var avFrame = MenuTex("frame_avatar");
        if (avFrame != null)
            GUI.DrawTexture(new Rect(avR.x - 13, avR.y - 13, avR.width + 26, avR.height + 26),
                avFrame, ScaleMode.StretchToFill, true);
        // tên + pill vàng (số áo Chị Đại / icon class hero mới) + class, chừa góc phải cho nút đóng
        ShadowText(new Rect(px + 152, py + 30, pw - 220, 40), c.name,
            St(stBig, 30, align: TextAnchor.MiddleLeft), Color.white);
        var numR = new Rect(px + pw - 118, py + 58, 52, 26);
        GlassPill(numR, new Color(.35f, .20f, .02f, .92f), GoldSoft);
        ShadowText(numR, CharNumOrIcon(i), St(stMid, 16), GoldSoft);
        ShadowText(new Rect(px + 152, py + 74, pw - 188, 28), c.cls,
            St(stMid, 15, align: TextAnchor.MiddleLeft), CyanLight);
        ShadowText(new Rect(px + 152, py + 100, pw - 188, 24),
            L("Ấn giữ thẻ để xem · chạm ngoài để đóng", "Long-press card · tap outside to close"),
            St(stMid, 12, align: TextAnchor.MiddleLeft), new Color(.62f, .88f, 1f, .65f));
        // 4 thanh chỉ số: nhãn cyan, rãnh tối viền cyan, ruột màu hero
        // có vệt bóng, số trong pill kính vàng
        string[] labels = { L("Tốc độ", "Speed"), L("Nhảy", "Jump"), L("Lực", "Power"), L("Kiểm soát", "Control") };
        float[] vals = { c.speed, c.jump, c.power, c.control };
        for (int k = 0; k < 4; k++)
        {
            float y = py + 148 + k * 31;
            ShadowText(new Rect(px + 36, y, 112, 26), labels[k],
                St(stMid, 15, align: TextAnchor.MiddleLeft), CyanLight);
            var track = new Rect(px + 156, y + 6, 252, 14);
            RoundRect(new Rect(track.x - 1.5f, track.y - 1.5f, track.width + 3, track.height + 3),
                new Color(.25f, .85f, 1f, .45f), 8.5f);
            RoundRect(track, new Color(.01f, .05f, .12f, .92f), 7);
            float fw = Mathf.Max(14f, track.width * Mathf.Clamp01(vals[k] / 1.3f));
            RoundRect(new Rect(track.x, track.y, fw, track.height), heroCol, 7);
            RoundRect(new Rect(track.x + 3, track.y + 2, Mathf.Max(8f, fw - 6), 5),
                new Color(1, 1, 1, .35f), 2.5f);
            var valR = new Rect(px + 424, y + 1, 56, 24);
            GlassPill(valR, new Color(.03f, .12f, .26f, .92f), CyanBorder);
            ShadowText(valR, Mathf.RoundToInt(vals[k] * 100).ToString(), St(stMid, 15), GoldSoft);
        }
        // nội tại + ultimate: hai hàng kính riêng, chữ inset trong hàng
        // (bỏ tiền tố "Skill:"/"Ultimate:" thừa trong c.hero để không
        // thành "ULTIMATE: Ultimate: ..." như ảnh anh chụp)
        string ult = c.hero ?? "";
        if (ult.StartsWith("Skill: ")) ult = ult.Substring(7);
        else if (ult.StartsWith("Ultimate: ")) ult = ult.Substring(10);
        var pasR = new Rect(px + 36, py + 278, pw - 72, 40);
        GlassPill(pasR, new Color(.03f, .12f, .26f, .92f), CyanBorder);
        ShadowText(new Rect(pasR.x + 18, pasR.y, pasR.width - 36, pasR.height),
            L("Nội tại: ", "Passive: ") + c.passive,
            St(stMid, 14, align: TextAnchor.MiddleLeft), Color.white);
        var ultR = new Rect(px + 36, py + 326, pw - 72, 40);
        GlassPill(ultR, new Color(.30f, .16f, .02f, .94f), GoldSoft);
        ShadowText(new Rect(ultR.x + 18, ultR.y, ultR.width - 36, ultR.height),
            "ULTIMATE: " + ult,
            St(stMid, 15, align: TextAnchor.MiddleLeft), GoldSoft);
        // nút đóng vòng tròn đỏ chữ X (glyph ✕ thiếu font thành ô vuông)
        var xr = new Rect(px + pw - 54, py + 16, 36, 36);
        Circle(xr, new Color(.88f, .20f, .18f, .96f));
        ShadowText(xr, "X", St(stMid, 17), Color.white);
        if (GUI.Button(xr, "", stInvisible)) heroPopup = -1;
        var ev = Event.current;
        if (ev.type == EventType.MouseDown && !pr.Contains(ev.mousePosition)) heroPopup = -1;
    }
}
