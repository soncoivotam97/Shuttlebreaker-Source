using System.Collections.Generic;
using UnityEngine;

// UI theo UX cũ (Three.js v2.2.2): panel trắng, chữ navy, nút cam gradient
// có bóng đáy, logo vàng nghiêng viền, HUD pill navy, nút skill tròn trong
// suốt nhỏ với icon thật (không emoji — font Unity không có emoji).
public partial class Game
{
    GUIStyle stTitle, stBig, stMid, stSmall, stBtn, stBtnSmall, stInvisible, stLogo, stLogo2;
    Texture2D texWhite, texRound, texCircle, texPill;
    Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
    float uiScale = 1, uiW = 1280;
    const float UH = 576f;

    static readonly Color Navy = new Color(.09f, .23f, .56f);       // #173a8f
    static readonly Color Ink = new Color(.09f, .20f, .29f);        // #17324a
    static readonly Color Muted = new Color(.29f, .42f, .52f);
    static readonly Color Orange = new Color(1f, .48f, .10f);       // #ff7a1a
    static readonly Color OrangeHi = new Color(1f, .69f, .23f);     // #ffb03a
    static readonly Color OrangeDark = new Color(.78f, .33f, 0f);   // #c65300
    static readonly Color Blue = new Color(.08f, .53f, .90f);
    static readonly Color BlueHi = new Color(.21f, .77f, 1f);
    static readonly Color BlueDark = new Color(.04f, .36f, .64f);
    static readonly Color ChipBg = new Color(.91f, .95f, .98f);     // #e8f3fb
    static readonly Color ChipSel = new Color(1f, .95f, .87f);      // #fff3df
    static readonly Color HudBg = new Color(.04f, .13f, .23f, .86f);
    static readonly Color Yellow = new Color(1f, .82f, .12f);       // #ffd21f

    Texture2D MakeTex(Color c)
    {
        var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t;
    }
    Texture2D RoundedTex(int size, int radius)
    {
        var t = new Texture2D(size, size);
        var px = new Color[size * size];
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
        {
            float dx = Mathf.Max(radius - x, x - (size - 1 - radius), 0);
            float dy = Mathf.Max(radius - y, y - (size - 1 - radius), 0);
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            px[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(radius - d + .5f));
        }
        t.SetPixels(px); t.Apply(); return t;
    }
    Texture2D Icon(string n)
    {
        if (!icons.TryGetValue(n, out var t))
        { t = HotStore.LoadTexture("Textures/icons/" + n); icons[n] = t; }
        return t;
    }
    void InitUi()
    {
        if (stTitle != null) return;
        texWhite = MakeTex(Color.white);
        texRound = RoundedTex(96, 26);
        texCircle = RoundedTex(96, 47);
        texPill = RoundedTex(96, 47);
        stTitle = new GUIStyle { fontSize = 50, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        stBig = new GUIStyle { fontSize = 27, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        stMid = new GUIStyle { fontSize = 19, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        stSmall = new GUIStyle { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        stBtn = new GUIStyle(stBig) { fontSize = 24 };
        stBtnSmall = new GUIStyle(stMid) { fontSize = 17 };
        stLogo = new GUIStyle { fontSize = 58, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleCenter };
        stLogo2 = new GUIStyle { fontSize = 42, fontStyle = FontStyle.BoldAndItalic, alignment = TextAnchor.MiddleCenter };
        stInvisible = new GUIStyle();
    }
    void Panel(Rect r, Color c)
    {
        GUI.DrawTexture(r, texWhite, ScaleMode.StretchToFill, true, 0, c, Vector4.zero, new Vector4(26, 26, 26, 26));
    }
    void Pill(Rect r, Color c)
    {
        float rad = r.height / 2f;
        GUI.DrawTexture(r, texWhite, ScaleMode.StretchToFill, true, 0, c, Vector4.zero, new Vector4(rad, rad, rad, rad));
    }
    void Circle(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, texCircle, ScaleMode.StretchToFill, true);
        GUI.color = Color.white;
    }
    // panel trắng kiểu cũ: bóng mềm + viền trắng
    void WhitePanel(Rect r)
    {
        Panel(new Rect(r.x, r.y + 7, r.width, r.height), new Color(.04f, .20f, .35f, .30f));
        Panel(r, new Color(1, 1, 1, .94f));
    }
    // Style biến thể được tạo một lần rồi dùng lại: OnGUI không còn sinh rác mỗi frame.
    readonly System.Collections.Generic.Dictionary<(GUIStyle, int, int, int), GUIStyle> stCache =
        new System.Collections.Generic.Dictionary<(GUIStyle, int, int, int), GUIStyle>();
    GUIStyle St(GUIStyle src, int size, TextAnchor? align = null, FontStyle? style = null)
    {
        var key = (src, size, align.HasValue ? (int)align.Value : -1, style.HasValue ? (int)style.Value : -1);
        if (!stCache.TryGetValue(key, out var s))
        {
            s = new GUIStyle(src);
            if (size > 0) s.fontSize = size;
            if (align.HasValue) s.alignment = align.Value;
            if (style.HasValue) s.fontStyle = style.Value;
            stCache[key] = s;
        }
        return s;
    }
    void Text(Rect r, string s, GUIStyle st, Color col)
    {
        var old = st.normal.textColor;
        st.normal.textColor = col;
        GUI.Label(r, s, st);
        st.normal.textColor = old;
    }
    void ShadowText(Rect r, string s, GUIStyle st, Color col)
    {
        var old = st.normal.textColor;
        st.normal.textColor = new Color(0, .12f, .25f, .55f);
        GUI.Label(new Rect(r.x + 1.5f, r.y + 2, r.width, r.height), s, st);
        st.normal.textColor = col;
        GUI.Label(r, s, st);
        st.normal.textColor = old;
    }
    // nút gradient có bóng đáy như .btn cũ
    bool GradBtn(Rect r, string label, Color hi, Color lo, Color shadow, GUIStyle st = null, string icon = null)
    {
        Pill(new Rect(r.x, r.y + 5, r.width, r.height), shadow);
        Pill(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(1, 1, 1, .9f));
        Pill(r, lo);
        Pill(new Rect(r.x + 3, r.y + 3, r.width - 6, r.height * .50f), hi);
        Pill(new Rect(r.x + 10, r.y + 5, r.width - 20, r.height * .22f),
            new Color(1, 1, 1, .28f));
        float tx = r.x;
        if (icon != null)
        {
            float isz = r.height * .58f;
            var ir = new Rect(r.x + 18,  // icon sát mép trái, không đè chữ
                r.y + (r.height - isz) / 2, isz, isz);
            // dịch chữ sang phải một chút khi có icon
            tx = r.x + isz * .55f;
            var it = Icon(icon);
            if (it != null) GUI.DrawTexture(ir, it);
        }
        ShadowText(new Rect(tx, r.y, r.width - (tx - r.x), r.height), label, st ?? stBtn, Color.white);
        return GUI.Button(r, "", stInvisible);
    }
    bool OrangeBtn(Rect r, string label, GUIStyle st = null, string icon = null)
    { return GradBtn(r, label, OrangeHi, Orange, OrangeDark, st, icon); }
    // nút CHƠI NGAY: pill cam gradient bóng 3D, viền trắng, icon play tròn
    bool PlayBtn(Rect r, string label)
    {
        Pill(new Rect(r.x - 3, r.y + 6, r.width + 6, r.height), new Color(.45f, .16f, 0f, .55f));
        Pill(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), Color.white);
        Pill(r, OrangeDark);
        Pill(new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 9), Orange);
        Pill(new Rect(r.x + 8, r.y + 5, r.width - 16, r.height * .44f),
            new Color(1f, .78f, .34f, .95f));
        float cs = r.height - 22;
        var cr = new Rect(r.x + 14, r.y + 11, cs, cs);
        Circle(cr, Color.white);
        var it = Icon("play");
        if (it != null)
        {
            GUI.color = OrangeDark;
            float pad = cs * .26f;
            GUI.DrawTexture(new Rect(cr.x + pad + 2, cr.y + pad, cs - pad * 2, cs - pad * 2), it);
            GUI.color = Color.white;
        }
        var ls = new GUIStyle(stBtn) { fontSize = 33, fontStyle = FontStyle.BoldAndItalic };
        ShadowText(new Rect(r.x + cs + 8, r.y - 2, r.width - cs - 18, r.height), label, ls, Color.white);
        return GUI.Button(r, "", stInvisible);
    }
    bool mapPickerOpen; float mapPickerT; int mapPickerFrame = -1; float mapPickerTime;
    bool btnEdit; Vector2 btnDragStart; float btnDragX, btnDragY;
    int btnSel = -1, btnDragIdx = -1; // nút đang chọn / đang kéo riêng (-1 = kéo cả cụm)
    static readonly string[] BtnNames = { "ĐÁ", "ĐỠ/TÂNG", "XOÁY", "QUÉT", "MÓC", "CỨU", "HERO" };
    static readonly string[] BtnNamesEn = { "KICK", "RECEIVE", "SPIN", "JUMP", "FIRE", "RESCUE", "HERO" };
    bool BlueBtn(Rect r, string label, GUIStyle st = null, string icon = null)
    { return GradBtn(r, label, BlueHi, Blue, BlueDark, st, icon); }
    bool GhostBtn(Rect r, string label, GUIStyle st = null)
    {
        Pill(new Rect(r.x, r.y + 4, r.width, r.height), new Color(.09f, .31f, .49f, .35f));
        Pill(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(.65f, .85f, 1f, .8f));
        Pill(r, new Color(1, 1, 1, .95f));
        Pill(new Rect(r.x + 8, r.y + 4, r.width - 16, r.height * .34f), new Color(1, 1, 1, .55f));
        Text(r, label, st ?? stBtnSmall, new Color(.09f, .31f, .49f));
        return GUI.Button(r, "", stInvisible);
    }
    // pill trắng chữ navy như nút NHÂN VẬT trong ảnh menu anh gửi
    bool WhitePillBtn(Rect r, string label, string icon)
    {
        Pill(new Rect(r.x, r.y + 5, r.width, r.height), new Color(.04f, .20f, .35f, .32f));
        Pill(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(.65f, .85f, 1f, .85f));
        Pill(r, new Color(1, 1, 1, .97f));
        Pill(new Rect(r.x + 10, r.y + 4, r.width - 20, r.height * .34f), new Color(1, 1, 1, .6f));
        float isz = r.height * .52f;
        var it = Icon(icon);
        if (it != null)
        {
            GUI.color = Blue;
            GUI.DrawTexture(new Rect(r.x + 22, r.y + (r.height - isz) / 2, isz, isz), it);
            GUI.color = Color.white;
        }
        Text(new Rect(r.x + 34, r.y, r.width - 40, r.height), label,
            St(stBtn, 20), Navy);
        return GUI.Button(r, "", stInvisible);
    }
    bool Chip(Rect r, string label, bool sel, GUIStyle st = null)
    {
        if (sel)
        {
            Pill(new Rect(r.x, r.y + 4, r.width, r.height), OrangeDark);
            Pill(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), Color.white);
            Pill(r, ChipSel);
            Text(r, label, st ?? stBtnSmall, OrangeDark);
        }
        else
        {
            Pill(new Rect(r.x, r.y + 3, r.width, r.height), new Color(.09f, .31f, .49f, .25f));
            Pill(r, ChipBg);
            Text(r, label, st ?? stBtnSmall, new Color(.09f, .31f, .49f));
        }
        return GUI.Button(r, "", stInvisible);
    }
    // nút tròn trắng (gear / pause) với icon thật
    bool WhiteRoundBtn(Rect r, string icon)
    {
        Circle(new Rect(r.x, r.y + 4, r.width, r.height), new Color(0, .15f, .3f, .28f));
        Circle(r, new Color(1, 1, 1, .94f));
        var it = Icon(icon);
        if (it != null)
        {
            float pad = r.width * .24f;
            GUI.color = Navy;
            GUI.DrawTexture(new Rect(r.x + pad, r.y + pad, r.width - pad * 2, r.height - pad * 2), it);
            GUI.color = Color.white;
        }
        return GUI.Button(r, "", stInvisible);
    }
    // nút skill tròn trong suốt nhỏ, icon thật + nhãn bé (PES style)
    bool SkillBtn(Rect r, string icon, string label, float cdLeft, float cdMax, Color tint = default)
    {
        bool dim = cdLeft > 0;
        if (tint == default) tint = Color.white;
        float ba = btnAlpha; // độ trong suốt nút (Cài đặt > Kéo từng nút)
        Circle(r, new Color(tint.r, tint.g, tint.b, (dim ? .18f : .38f) * ba));
        var ring = new Rect(r.x - 1.5f, r.y - 1.5f, r.width + 3, r.height + 3);
        GUI.color = new Color(tint.r, tint.g, tint.b, (dim ? .35f : .95f) * ba);
        GUI.DrawTexture(ring, texCircle, ScaleMode.StretchToFill, true);
        GUI.color = Color.white;
        Circle(new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 6), new Color(tint.r * .55f, tint.g * .55f, tint.b * .55f, (dim ? .35f : .55f) * ba));
        Circle(new Rect(r.x + r.width * .18f, r.y + r.height * .06f, r.width * .64f, r.height * .34f), new Color(1, 1, 1, (dim ? .05f : .18f) * ba));
        var it = Icon(icon);
        if (it != null)
        {
            float isz = r.width * .52f;
            GUI.color = new Color(1, 1, 1, (dim ? .45f : .97f) * ba);
            GUI.DrawTexture(new Rect(r.x + (r.width - isz) / 2, r.y + r.height * .10f, isz, isz), it);
            GUI.color = Color.white;
        }
        var ls = St(stSmall, Mathf.RoundToInt(r.width * .155f));
        if (dim)
        {
            // chỉ vẽ phần dưới của hình tròn tối: rút dần theo thời gian hồi
            float h = r.height * Mathf.Clamp01(cdLeft / cdMax);
            GUI.BeginGroup(new Rect(r.x, r.yMax - h, r.width, h));
            Circle(new Rect(0, h - r.height, r.width, r.height), new Color(0, 0, 0, .55f * ba));
            GUI.EndGroup();
            ShadowText(r, Mathf.CeilToInt(cdLeft).ToString(), St(stBig, Mathf.RoundToInt(r.width * .36f)), Color.white);
        }
        ShadowText(new Rect(r.x - 8, r.y + r.height * .66f, r.width + 16, r.height * .30f),
            label, ls,
            dim ? new Color(1, 1, 1, .55f * ba) : new Color(1, 1, 1, ba));
        return GUI.Button(r, "", stInvisible);
    }

    bool guiLogged;
    void OnGUI()
    {
        if (!guiLogged) { guiLogged = true; Debug.Log("ONGUI first"); }
        InitUi();
        uiScale = Screen.height / UH;
        uiW = Screen.width / uiScale;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(uiScale, uiScale, 1));
        if (screen != Scr.Loading) DrawGrade();
        switch (screen)
        {
            case Scr.Loading: DrawLoading(); break;
            case Scr.Menu: DrawMenu(); break;
            case Scr.Select: DrawSelect(); break;
            case Scr.Setup: DrawSetup(); break;
            case Scr.Settings: if (btnEdit) DrawBtnEdit(); else DrawSettings(); break;
            case Scr.Profile: DrawProfile(); break;
            case Scr.Online: DrawOnline(); break;
            case Scr.VS: DrawVS(); break;
            case Scr.Match: DrawAnimeFx(); DrawHud(); break;
            case Scr.Win: DrawWin(); break;
        }
        if (toastT > 0 && toast != "")
        {
            var r = new Rect(uiW / 2 - 270, UH - 108, 540, 46);
            Pill(r, new Color(.04f, .13f, .23f, .92f));
            ShadowText(r, toast, stMid, Color.white);
        }
    }

    Texture2D texGrade;
    void DrawGrade()
    {
        if (texGrade == null)
        {
            int w = 256, h = 128; texGrade = new Texture2D(w, h);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float dx = (x / (float)w - .5f) * 2f, dy = (y / (float)h - .5f) * 2f;
                float d = Mathf.Sqrt(dx * dx * .72f + dy * dy);
                float a = Mathf.Clamp01((d - .78f) / .62f) * .30f;
                float warm = Mathf.Clamp01((y / (float)h - .72f) / .28f) * .07f;
                px[y * w + x] = new Color(.03f, .10f, .16f, a + warm);
            }
            texGrade.SetPixels(px); texGrade.Apply();
        }
        GUI.DrawTexture(new Rect(0, 0, uiW, UH), texGrade);
    }
    void DrawLoading()
    {
        var tex = HotStore.LoadTexture("Textures/loading");
        if (tex != null)
        {
            float scale = Mathf.Max(uiW / tex.width, UH / tex.height);
            float w = tex.width * scale, h = tex.height * scale;
            GUI.DrawTexture(new Rect((uiW - w) / 2, (UH - h) / 2, w, h), tex);
        }
        // không thanh chạy: vòng xoay nhỏ góc dưới bên phải
        float cx = uiW - 52, cy = UH - 52, rr = 21;
        Circle(new Rect(cx - 34, cy - 34, 68, 68), new Color(.03f, .10f, .20f, .45f));
        float ang = Time.realtimeSinceStartup * 5.2f;
        for (int i = 0; i < 10; i++)
        {
            float a = ang + i * Mathf.PI * 2f / 10f;
            float fade = i / 10f;
            float ds = 5 + fade * 7;
            Circle(new Rect(cx + Mathf.Cos(a) * rr - ds / 2, cy + Mathf.Sin(a) * rr - ds / 2, ds, ds),
                new Color(1f, .55f + fade * .25f, .12f, .25f + fade * .75f));
        }
        ShadowText(new Rect(uiW - 436, UH - 70, 320, 36),
            L("Đang tải...", "Loading..."),
            St(stMid, 19, align: TextAnchor.MiddleRight), Color.white);
    }

    Texture2D texLogo;
    void Logo(float cx, float y, float scale = 1f)
    {
        if (texLogo == null) texLogo = HotStore.LoadTexture("Textures/logo-graffiti");
        if (texLogo != null)
        {
            float w = 540 * scale, h = w * texLogo.height / texLogo.width;
            GUI.DrawTexture(new Rect(cx - w / 2, y - 8, w, h), texLogo);
            return;
        }
        var r1 = new Rect(cx - 460 * scale, y, 920 * scale, 66 * scale);
        var s1 = new GUIStyle(stLogo) { fontSize = Mathf.RoundToInt(58 * scale) };
        Text(new Rect(r1.x + 7 * scale, r1.y + 7 * scale, r1.width, r1.height), "SHUTTLE", s1, Navy);
        Text(new Rect(r1.x + 4 * scale, r1.y + 4 * scale, r1.width, r1.height), "SHUTTLE", s1, new Color(1f, .37f, .10f));
        Text(r1, "SHUTTLE", s1, Yellow);
        var r2 = new Rect(cx - 460 * scale, y + 58 * scale, 920 * scale, 52 * scale);
        var s2 = new GUIStyle(stLogo2) { fontSize = Mathf.RoundToInt(42 * scale) };
        Text(new Rect(r2.x + 6 * scale, r2.y + 6 * scale, r2.width, r2.height), "BREAKER", s2, Navy);
        Text(new Rect(r2.x + 3 * scale, r2.y + 3 * scale, r2.width, r2.height), "BREAKER", s2, new Color(.90f, .23f, .66f));
        Text(r2, "BREAKER", s2, new Color(.18f, .90f, 1f));
    }

    void TopBar(bool inMatch)
    {
        // profile chip trắng pill trái
        var chip = new Rect(16, 14, 248, 54);
        Pill(new Rect(chip.x, chip.y + 4, chip.width, chip.height), new Color(0, .15f, .3f, .25f));
        Pill(chip, new Color(1, 1, 1, .94f));
        Circle(new Rect(24, 20, 42, 42), new Color(.98f, .88f, .68f));
        if (googleAvatarTex != null) GUI.DrawTexture(new Rect(24, 20, 42, 42), googleAvatarTex);
        else ShadowText(new Rect(24, 18, 42, 42), "●",
            St(stSmall, 22), new Color(.15f, .45f, .95f));
        var ls = new GUIStyle(stMid) { alignment = TextAnchor.MiddleLeft, fontSize = 17 };
        Text(new Rect(78, 17, 112, 30), playerName, new GUIStyle(ls) { fontSize = 20 }, Navy);
        var ls2 = new GUIStyle(stSmall) { alignment = TextAnchor.MiddleLeft, fontSize = 13 };
        Pill(new Rect(184, 27, 66, 28), Orange);
        Text(new Rect(184, 27, 66, 28), "Lv." + level,
            St(stSmall, 14), Color.white);
        if (!inMatch && GUI.Button(chip, "", stInvisible)) screen = Scr.Profile;
        if (WhiteRoundBtn(new Rect(uiW - 70, 14, 54, 54), "gear"))
        { settingsFromMatch = inMatch; screen = Scr.Settings; if (inMatch) paused = true; }
    }

    Texture2D[] mapThumbs = new Texture2D[5];
    Texture2D MapThumb(int i)
    {
        if (mapThumbs[i] == null)
            mapThumbs[i] = HotStore.LoadTexture("Textures/maps/thumb" + i);
        return mapThumbs[i];
    }
    void SelectMap(int i)
    {
        if (i == selMap) return;
        selMap = i; SavePrefs(); RebuildMap();
        Toast(L("Bản đồ: ", "Map: ") + World.Themes[i].name);
    }
    // thumbnail map có viền + tên; bấm là đổi cảnh ngay (menu + thiết lập)
    bool MapThumbBtn(Rect r, int i, bool showName, float alpha = 1f)
    {
        bool sel = i == selMap;
        var frameCol = sel ? Orange : new Color(1, 1, 1, .92f); frameCol.a *= alpha;
        Panel(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), frameCol);
        var tex = MapThumb(i);
        if (tex != null) { GUI.color = new Color(1, 1, 1, alpha); GUI.DrawTexture(r, tex, ScaleMode.ScaleAndCrop); GUI.color = Color.white; }
        else { var g = World.Themes[i].grass; g.a *= alpha; Panel(r, g); }
        if (showName)
        {
            var nr = new Rect(r.x, r.y + r.height - 21, r.width, 21);
            GUI.color = new Color(.03f, .10f, .20f, (sel ? .78f : .58f) * alpha);
            GUI.DrawTexture(nr, texWhite);
            GUI.color = Color.white;
            ShadowText(nr, (sel ? "✓ " : "") + World.Themes[i].name,
                St(stSmall, 13), new Color(1, 1, 1, alpha));
        }
        else if (sel)
            ShadowText(new Rect(r.x + r.width - 30, r.y + 1, 28, 24), "✓",
                St(stMid, 18), Yellow);
        return GUI.Button(r, "", stInvisible);
    }

    void DrawMenu()
    {
        if (DrawFriends()) return;
        // Menu như ảnh anh gửi: profile pill trái, logo graffiti sạch ở giữa
        // (không khung cam, không chữ chồng), gear phải, không nút Cập nhật;
        // hai nhân vật đứng trên sân, CHƠI NGAY cam lớn + NHÂN VẬT pill trắng.
        TopBar(false);
        // logo ShuttleBreaker anh gửi (đã tách nền trong suốt)
        Logo(uiW / 2, 0, .84f);
        float bw = 330, by = UH - 104;
        if (PlayBtn(new Rect(uiW / 2 - bw - 10, by, bw, 78), L("CHƠI ĐƠN", "SOLO"))) OpenSolo();
        if (PlayBtn(new Rect(uiW / 2 + 10, by, bw, 78), L("CHƠI ONLINE", "ONLINE")))
        { OpenOnline(); NetCreateRoom(); }
        if (WhitePillBtn(new Rect(uiW / 2 - 178, by - 66, 356, 52),
                L("NHÂN VẬT · ", "CHARACTER · ") + Chars[selChar].name, "people"))
            screen = Scr.Select;
        // chọn map: chỉ hiện 1 thumbnail map đang chọn ở phải, bấm vào mới
        // bung cột 5 map; chọn xong tự thu lại
        float tw = 154, th = 64, tx = uiW - tw - 18, ty = 82;
        // animation bung/thu: ease-out, từng thumbnail trượt + phóng + mờ dần
        // so le nhau; đóng chạy ngược lại, không nhảy/pop.
        if (Time.frameCount != mapPickerFrame)
        {
            mapPickerFrame = Time.frameCount;
            float now = Time.realtimeSinceStartup;
            float dt = mapPickerTime > 0 ? Mathf.Min(now - mapPickerTime, .05f) : 0f;
            mapPickerTime = now;
            mapPickerT = Mathf.MoveTowards(mapPickerT, mapPickerOpen ? 1f : 0f, dt / .34f);
        }
        if (mapPickerT <= .001f && !mapPickerOpen)
        {
            if (MapThumbBtn(new Rect(tx, ty, tw, th), selMap, true))
                mapPickerOpen = true;
            ShadowText(new Rect(tx + tw - 34, ty + 2, 30, 24), "▾",
                St(stMid, 20), Yellow);
        }
        else
        {
            for (int i = 0; i < 5; i++)
            {
                float p = Mathf.Clamp01((mapPickerT - i * .07f) / .72f);
                float e = 1f - Mathf.Pow(1f - p, 3f); // ease-out cubic
                float sc = .82f + .18f * e;
                float cx = tx + tw / 2f + 26f * (1f - e);
                float cy = Mathf.Lerp(ty + th / 2f, ty + i * (th + 9) + th / 2f, e);
                var r = new Rect(cx - tw * sc / 2f, cy - th * sc / 2f, tw * sc, th * sc);
                bool clicked = MapThumbBtn(r, i, true, .15f + .85f * e);
                if (clicked && mapPickerOpen && mapPickerT > .8f)
                {
                    if (i != selMap) SelectMap(i);
                    mapPickerOpen = false; // chọn xong tự thu lại (animation ngược)
                }
            }
            if (mapPickerT < .999f)
                ShadowText(new Rect(tx + tw - 34, ty + 2, 30, 24), "▾",
                    St(stMid, 20), new Color(1f, .82f, .12f, 1f - mapPickerT));
        }
    }

    void DrawSelect()
    {
        TopBar(false);
        ShadowText(new Rect(28, 74, 520, 46), L("CHỌN NHÂN VẬT", "SELECT CHARACTER"),
            St(stBig, 0, align: TextAnchor.MiddleLeft), Color.white);
        ShadowText(new Rect(28, 118, 520, 28), L("Kéo để xoay 360° · chụm 2 ngón để zoom", "Drag to rotate · pinch to zoom"),
            St(stSmall, 0, align: TextAnchor.MiddleLeft), new Color(1, 1, 1, .9f));
        float pw = Mathf.Min(440f, uiW * .365f), px = uiW - pw - 18;
        WhitePanel(new Rect(px, 76, pw, UH - 104));
        var nameSt = new GUIStyle(stBig) { alignment = TextAnchor.MiddleLeft, fontSize = 28 };
        Text(new Rect(px + 20, 88, pw - 120, 40), Chars[selChar].name, nameSt, new Color(1f, .42f, 0f));
        Circle(new Rect(px + pw - 76, 86, 52, 52), Chars[selChar].col);
        ShadowText(new Rect(px + pw - 76, 86, 52, 52), Chars[selChar].num, stMid, Color.white);
        Text(new Rect(px + 20, 128, pw - 40, 28), Chars[selChar].cls,
            St(stSmall, 15, align: TextAnchor.MiddleLeft), Muted);
        Text(new Rect(px + 20, 150, pw - 40, 24), Chars[selChar].passive,
            St(stSmall, 13, align: TextAnchor.MiddleLeft), OrangeDark);
        Text(new Rect(px + 20, 172, pw - 40, 24), Chars[selChar].hero,
            St(stSmall, 13, align: TextAnchor.MiddleLeft), Blue);
        string[] statNames = { L("Tốc độ", "Speed"), L("Bật nhảy", "Jump"), L("Lực đập", "Power"), L("Kiểm soát", "Control") };
        float[] statVals = { Chars[selChar].speed, Chars[selChar].jump, Chars[selChar].power, Chars[selChar].control };
        for (int i = 0; i < 4; i++)
        {
            float y = 198 + i * 24;
            Text(new Rect(px + 20, y, 104, 24), statNames[i],
                St(stSmall, 14, align: TextAnchor.MiddleLeft), Ink);
            var track = new Rect(px + 128, y + 5, pw - 152, 13);
            Pill(track, new Color(.86f, .92f, .96f));
            float f = Mathf.Clamp01((statVals[i] - .8f) / .5f);
            if (f > .03f)
            {
                var fill = new Rect(track.x, track.y, track.width * f, track.height);
                Pill(fill, i % 2 == 0 ? Blue : Orange);
                Pill(new Rect(fill.x, fill.y, fill.width, fill.height * .5f),
                    i % 2 == 0 ? BlueHi : OrangeHi);
            }
        }
        Text(new Rect(px + 20, 292, 200, 28), L("Nhân vật", "Character"),
            St(stMid, 17, align: TextAnchor.MiddleLeft), Navy);
        int nChips = Chars.Length; // 4 gốc + nhân vật dữ liệu hot (tối đa 8)
        float chipW = (pw - 40 - (nChips - 1) * 6) / nChips;
        for (int i = 0; i < nChips; i++)
        {
            var r = new Rect(px + 20 + i * (chipW + 6), 322, chipW, 46);
            if (Chip(r, Chars[i].num, i == selChar, stBtn))
            { selChar = i; SavePrefs(); BuildShowcase(); }
            Text(new Rect(r.x - 6, r.y + 47, r.width + 12, 20), Chars[i].name,
                St(stSmall, 12), Muted);
        }
        Text(new Rect(px + 20, 398, 190, 28), L("Tủ đồ", "Wardrobe"),
            St(stMid, 17, align: TextAnchor.MiddleLeft), Navy);
        for (int i = 0; i < 3; i++)
        {
            float ow = (pw - 64) / 4f * .78f;
            var r = new Rect(px + 20 + i * (ow + 7), 428, ow, 40);
            if (Chip(r, OutfitNames[i], i == selOutfit, St(stSmall, 14)))
            { selOutfit = i; SavePrefs(); BuildShowcase(); }
        }
        Text(new Rect(px + pw - 112, 398, 92, 28), L("Mẫu cầu", "Shuttle"),
            St(stMid, 17, align: TextAnchor.MiddleLeft), Navy);
        if (Chip(new Rect(px + pw - 112, 428, 92, 40), ShuttleNames[selShuttle].Split(' ')[0] + " ›",
                false, St(stSmall, 14)))
        {
            selShuttle = (selShuttle + 1) % ShuttleNames.Length; SavePrefs();
            Destroy(shuttleGo); shuttleGo = World.BuildShuttle(selShuttle);
            Toast(ShuttleNames[selShuttle]);
        }
        if (GhostBtn(new Rect(24, UH - 72, 150, 52), "‹ " + L("Quay lại", "Back")))
            screen = Scr.Menu;
        if (OrangeBtn(new Rect(px + 20, UH - 72, pw - 40, 52), L("CHỌN XONG", "DONE"), stBtn))
            screen = Scr.Menu;
    }

    void DrawSetup()
    {
        TopBar(false);
        float pw = 660, px = uiW / 2 - pw / 2;
        WhitePanel(new Rect(px, 96, pw, 384));
        Text(new Rect(px, 108, pw, 42), L("THIẾT LẬP TRẬN ĐẤU", "MATCH SETUP"), stBig, Navy);
        string[] modeSub = { L("một đấu một", "one on one"), L("đồng đội máy", "with CPU mate"),
                             L("tạo hoặc vào phòng", "create or join") };
        for (int i = 0; i < 2; i++)
        {
            var r = new Rect(px + 24 + i * 312, 160, 300, 64);
            if (Chip(r, "", i == selMode)) { selMode = i; SavePrefs(); }
            Text(new Rect(r.x, r.y + 6, r.width, 32), ModeNames[i],
                St(stMid, 17), i == selMode ? OrangeDark : new Color(.09f, .31f, .49f));
            Text(new Rect(r.x, r.y + 36, r.width, 24), modeSub[i],
                St(stSmall, 13), Muted);
        }
        // map đã chọn ở menu ngoài, trong thiết lập không chọn lại nữa
        Text(new Rect(px + 24, 232, pw - 48, 24),
            L("Bản đồ: ", "Map: ") + World.Themes[selMap].name +
            L(" · Gió theo map · Chạm: ", " · Map wind · Touch: ") + TouchModeNames[touchMode] +
            L(" · tap = đỡ/tâng", " · tap = receive/juggle"),
            St(stSmall, 13), OrangeDark);
        if (selMode == 2)
            Text(new Rect(px + 24, 256, pw - 48, 24),
                L("Tạo phòng lấy mã, hoặc nhập mã của bạn bè", "Create a room code or join a friend"),
                St(stSmall, 14), OrangeDark);
        Text(new Rect(px + 24, 288, 200, 28), L("Độ khó", "Difficulty"),
            St(stMid, 17, align: TextAnchor.MiddleLeft), Navy);
        for (int i = 0; i < 3; i++)
        {
            var r = new Rect(px + 24 + i * 124, 318, 114, 42);
            if (Chip(r, DiffNames[i], i == selDiff)) { selDiff = i; SavePrefs(); }
        }
        Text(new Rect(px + 420, 288, 216, 28), L("Chạm tối đa", "Max touches"),
            St(stMid, 17, align: TextAnchor.MiddleLeft), Navy);
        int[] touchOpts = { 3, 5, 0 };
        string[] touchLbl = { "3", "5", "∞" };
        for (int i = 0; i < 3; i++)
        {
            var r = new Rect(px + 420 + i * 74, 318, 66, 42);
            if (Chip(r, touchLbl[i], maxTouches == touchOpts[i])) { maxTouches = touchOpts[i]; SavePrefs(); }
        }
        if (GhostBtn(new Rect(px + 24, 404, 170, 52), "‹ " + L("Quay lại", "Back")))
            screen = Scr.Menu;
        if (OrangeBtn(new Rect(px + 214, 404, pw - 238, 52), L("BẮT ĐẦU", "START"),
                St(stBtn, 26), "play"))
        {
            StartMatch();
        }
    }



    bool ToggleRow(float x, float y, float w, string label, bool val)
    {
        Text(new Rect(x, y, w - 130, 38), label,
            St(stMid, 17, align: TextAnchor.MiddleLeft), Ink);
        var r = new Rect(x + w - 112, y + 1, 112, 36);
        if (Chip(r, val ? "BẬT" : "TẮT", val)) return !val;
        return val;
    }
    float SliderRow(float x, float y, float w, string label, float val,
        float labelW = 190, string valueText = null)
    {
        Text(new Rect(x, y, labelW, 38), label,
            St(stMid, 17, align: TextAnchor.MiddleLeft), Ink);
        var track = new Rect(x + labelW + 6, y + 13, w - labelW - 68, 12);
        Pill(track, new Color(.86f, .92f, .96f));
        if (val > .01f)
            Pill(new Rect(track.x, track.y, track.width * val, track.height), OrangeHi);
        float kx = track.x + track.width * val;
        Circle(new Rect(kx - 13, y + 6, 26, 26), OrangeDark);
        Circle(new Rect(kx - 10, y + 9, 20, 20), Color.white);
        Text(new Rect(x + w - 58, y, 58, 38),
            valueText ?? (Mathf.RoundToInt(val * 100) + "%"),
            St(stMid, 16, align: TextAnchor.MiddleRight), OrangeDark);
        var hit = new Rect(track.x - 14, y, track.width + 28, 38);
        var e = Event.current;
        if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) &&
            hit.Contains(e.mousePosition))
        {
            val = Mathf.Clamp01((e.mousePosition.x - track.x) / track.width);
            e.Use();
        }
        return val;
    }
    void DrawBtnEdit()
    {
        GUI.color = new Color(.03f, .11f, .20f, .55f);
        GUI.DrawTexture(new Rect(0, 0, uiW, UH), texWhite);
        GUI.color = Color.white;
        ShadowText(new Rect(uiW / 2 - 460, 18, 920, 42),
            L("Chạm chọn 1 nút rồi kéo riêng từng nút", "Tap a button, then drag it on its own"), stBig, Color.white);
        ShadowText(new Rect(uiW / 2 - 460, 60, 920, 34),
            btnSel >= 0
                ? L("Đang chỉnh: ", "Editing: ") + (langEN ? BtnNamesEn[btnSel] : BtnNames[btnSel]) +
                  L(" · kéo trống = dời cả cụm", " · drag empty space = move whole cluster")
                : L("Kéo trống = dời cả cụm · chạm nút để chỉnh riêng", "Drag empty space = move cluster · tap a button to edit it"),
            St(stMid, 17), Yellow);
        // ---- nhận kéo TRƯỚC khi vẽ nút (khỏi nút tự nhận click) ----
        var e = Event.current;
        if (e.type == EventType.MouseDown && e.mousePosition.y > 96 && e.mousePosition.y < UH - 70 &&
            !(e.mousePosition.x < 386 && e.mousePosition.y > 100 && e.mousePosition.y < 330))
        {
            var lay = BtnLayout();
            int best = -1; float bestD = 1e9f;
            for (int i = 0; i < lay.Length; i++)
            {
                float d = Vector2.Distance(e.mousePosition, new Vector2(lay[i].cx, lay[i].cy));
                if (d <= lay[i].r + 16f && d / lay[i].r < bestD) { bestD = d / lay[i].r; best = i; }
            }
            btnDragStart = e.mousePosition;
            if (best >= 0)
            { btnSel = best; btnDragIdx = best; btnDragX = btnPerX[best]; btnDragY = btnPerY[best]; }
            else { btnDragIdx = -1; btnDragX = btnOffX; btnDragY = btnOffY; }
            e.Use();
        }
        else if (e.type == EventType.MouseDrag && btnDragStart != Vector2.zero)
        {
            if (btnDragIdx >= 0)
            {
                btnPerX[btnDragIdx] = Mathf.Clamp(btnDragX + e.mousePosition.x - btnDragStart.x, -340f, 340f);
                btnPerY[btnDragIdx] = Mathf.Clamp(btnDragY + e.mousePosition.y - btnDragStart.y, -300f, 300f);
            }
            else
            {
                btnOffX = Mathf.Clamp01(btnDragX + (e.mousePosition.x - btnDragStart.x) / 160f);
                btnOffY = Mathf.Clamp01(btnDragY + (e.mousePosition.y - btnDragStart.y) / 120f);
            }
            e.Use();
        }
        else if (e.type == EventType.MouseUp && btnDragStart != Vector2.zero)
        { btnDragStart = Vector2.zero; btnDragIdx = -1; SavePrefs(); e.Use(); }
        DrawJoystick();
        DrawSkillButtons();
        // vòng trắng quanh nút đang chọn
        if (btnSel >= 0)
        {
            var b = BtnLayout()[btnSel];
            var ring = new Rect(b.cx - b.r - 7, b.cy - b.r - 7, (b.r + 7) * 2, (b.r + 7) * 2);
            GUI.color = Color.white;
            GUI.DrawTexture(ring, texCircle, ScaleMode.StretchToFill, true);
            GUI.color = new Color(1f, .82f, .12f, .95f);
            GUI.DrawTexture(new Rect(ring.x + 3, ring.y + 3, ring.width - 6, ring.height - 6),
                texCircle, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
            ShadowText(new Rect(b.cx - 90, b.cy - b.r - 44, 180, 34),
                langEN ? BtnNamesEn[btnSel] : BtnNames[btnSel], St(stMid, 18), Yellow);
        }
        // ---- panel trái gọn: cỡ chung + cỡ riêng + độ trong suốt ----
        WhitePanel(new Rect(18, 108, 352, 212));
        float nv = SliderRow(34, 122, 320, L("Cỡ tất cả", "All size"), btnScale, 104,
            Mathf.RoundToInt((.75f + btnScale * .55f) * 100) + "%");
        if (Mathf.Abs(nv - btnScale) > .001f) { btnScale = nv; prefsDirty = true; }
        if (btnSel >= 0)
        {
            nv = SliderRow(34, 172, 320,
                L("Cỡ ", "Size ") + (langEN ? BtnNamesEn[btnSel] : BtnNames[btnSel]),
                btnPerSz[btnSel], 104,
                Mathf.RoundToInt((.6f + btnPerSz[btnSel] * .8f) * 100) + "%");
            if (Mathf.Abs(nv - btnPerSz[btnSel]) > .001f) { btnPerSz[btnSel] = nv; prefsDirty = true; }
        }
        else
            Text(new Rect(34, 172, 320, 38),
                L("Chạm 1 nút để chỉnh cỡ riêng", "Tap a button for its own size"),
                St(stMid, 15, align: TextAnchor.MiddleLeft), Muted);
        float transp = Mathf.Clamp01((1f - btnAlpha) / .75f);
        nv = SliderRow(34, 222, 320, L("Độ trong suốt nút", "Button transparency"), transp, 150,
            Mathf.RoundToInt(transp * 75f) + "%");
        if (Mathf.Abs(nv - transp) > .001f) { btnAlpha = 1f - nv * .75f; prefsDirty = true; }
        Text(new Rect(34, 272, 320, 34),
            L("Kéo nút ở vùng trống bên phải", "Drag buttons in the open area"),
            St(stMid, 14, align: TextAnchor.MiddleLeft), Muted);
        if (GhostBtn(new Rect(uiW / 2 - 420, UH - 58, 250, 46),
                btnSel >= 0 ? L("Mặc định nút này", "Reset this button") : L("Mặc định", "Reset")))
        {
            if (btnSel >= 0) { btnPerX[btnSel] = 0; btnPerY[btnSel] = 0; btnPerSz[btnSel] = .5f; }
            else { btnScale = btnOffX = btnOffY = .5f; }
            SavePrefs();
        }
        if (GhostBtn(new Rect(uiW / 2 - 150, UH - 58, 250, 46), L("Mặc định hết", "Reset all")))
        {
            btnScale = btnOffX = btnOffY = .5f; btnAlpha = 1f; btnSel = -1;
            for (int i = 0; i < 7; i++) { btnPerX[i] = 0; btnPerY[i] = 0; btnPerSz[i] = .5f; }
            SavePrefs();
        }
        if (OrangeBtn(new Rect(uiW / 2 + 120, UH - 58, 220, 46), L("XONG", "DONE"), stBtn))
            btnEdit = false;
    }
    int setTab; // 0 Điều khiển · 1 Âm thanh & chung · 2 Hình ảnh

    void DrawSettings()
    {
        float pw = Mathf.Min(720f, uiW - 24), px = uiW / 2 - pw / 2;
        WhitePanel(new Rect(px, 24, pw, UH - 36));
        Text(new Rect(px, 34, pw, 42), L("CÀI ĐẶT", "SETTINGS"), stBig, Navy);
        string[] tabs = { L("Điều khiển", "Controls"), L("Âm thanh & chung", "Sound & general"),
            L("Hình ảnh", "Display") };
        float cw = Mathf.Min(560f, pw - 68), x = uiW / 2 - cw / 2;
        float tw = (cw - 16) / 3f;
        for (int i = 0; i < 3; i++)
            if (Chip(new Rect(x + i * (tw + 8), 86, tw, 40), tabs[i], setTab == i, St(stSmall, 15)))
                setTab = i;
        bool v; float nv;
        float y = 146;
        const float row = 48;
        if (setTab == 0)
        {
            Text(new Rect(x, y, 200, 38), L("Chế độ chạm", "Touch mode"),
                St(stMid, 17, align: TextAnchor.MiddleLeft), Ink);
            if (Chip(new Rect(x + cw - 230, y + 1, 230, 36), TouchModeNames[touchMode], true))
            {
                touchMode = (touchMode + 1) % 2; swipeMode = true;
                showButtons = touchMode == 0; SavePrefs();
                Toast(touchMode == 0 ? "Cổ điển: nút + vuốt" : "Vuốt thông minh: tap đỡ/tâng · vuốt đá · 2 chạm dash");
            }
            y += row;
            v = ToggleRow(x, y, cw, L("Hiện nút đá / skill", "Show kick buttons"), showButtons);
            if (v != showButtons) { showButtons = v; if (!showButtons) swipeMode = true; SavePrefs(); }
            y += row;
            nv = SliderRow(x, y, cw, L("Cỡ nút", "Button size"), btnScale, 170,
                Mathf.RoundToInt((.75f + btnScale * .55f) * 100) + "%");
            if (Mathf.Abs(nv - btnScale) > .001f) { btnScale = nv; prefsDirty = true; }
            y += row;
            nv = SliderRow(x, y, cw, L("Nút trái ↔ phải", "Buttons X"), btnOffX, 170,
                btnOffX < .34f ? L("Trái", "Left") : btnOffX > .66f ? L("Phải", "Right") : L("Giữa", "Mid"));
            if (Mathf.Abs(nv - btnOffX) > .001f) { btnOffX = nv; prefsDirty = true; }
            y += row;
            nv = SliderRow(x, y, cw, L("Nút cao ↕ thấp", "Buttons Y"), btnOffY, 170,
                btnOffY < .34f ? L("Cao", "Up") : btnOffY > .66f ? L("Thấp", "Down") : L("Giữa", "Mid"));
            if (Mathf.Abs(nv - btnOffY) > .001f) { btnOffY = nv; prefsDirty = true; }
            y += row;
            if (Chip(new Rect(x + cw / 2 - 110, y, 220, 38),
                    L("Kéo từng nút", "Drag each button"), false, St(stSmall, 15))) btnEdit = true;
        }
        else if (setTab == 1)
        {
            v = ToggleRow(x, y, cw, L("Âm thanh", "Sound"), soundOn);
            if (v != soundOn) { soundOn = v; SavePrefs(); }
            y += row;
            nv = SliderRow(x, y, cw, L("Âm lượng hiệu ứng", "SFX volume"), sfxVol, 170);
            if (Mathf.Abs(nv - sfxVol) > .001f) { sfxVol = nv; soundOn = sfxVol > .01f; prefsDirty = true; }
            y += row;
            v = ToggleRow(x, y, cw, L("Nhạc nền", "Music"), musicOn);
            if (v != musicOn) { musicOn = v; SavePrefs(); }
            y += row;
            nv = SliderRow(x, y, cw, L("Âm lượng nhạc", "Music volume"), musicVol, 170);
            if (Mathf.Abs(nv - musicVol) > .001f) { musicVol = nv; musicOn = musicVol > .01f; prefsDirty = true; }
            y += row;
            v = ToggleRow(x, y, cw, L("Xem lại điểm (replay)", "Point replay"), replayOn);
            if (v != replayOn) { replayOn = v; SavePrefs(); }
            y += row;
            Text(new Rect(x, y, 170, 38), L("Ngôn ngữ", "Language"),
                St(stMid, 17, align: TextAnchor.MiddleLeft), Ink);
            if (Chip(new Rect(x + cw - 248, y + 1, 120, 36), "Tiếng Việt", !langEN, St(stSmall, 14)))
            { langEN = false; SavePrefs(); }
            if (Chip(new Rect(x + cw - 120, y + 1, 120, 36), "English", langEN, St(stSmall, 14)))
            { langEN = true; SavePrefs(); }
        }
        else
        {
            Text(new Rect(x, y, cw, 32), L("Góc nhìn camera", "Camera view"),
                St(stMid, 17, align: TextAnchor.MiddleLeft), Navy);
            y += 36;
            float chipW = (cw - 8) / 2f;
            for (int i = 0; i < 4; i++)
            {
                var r = new Rect(x + (i % 2) * (chipW + 8), y + (i / 2) * 44, chipW, 38);
                string nm = langEN ? CamViewNamesEn[i] : CamViewNames[i];
                if (Chip(r, nm, camView == i, St(stSmall, 15)))
                { SetCamView(i); Toast(L("Góc nhìn: ", "Camera: ") + nm); }
            }
            y += 96;
            nv = SliderRow(x, y, cw, L("Độ cao", "Height"), camHeight, 170,
                camHeight < .34f ? L("Thấp", "Low") : camHeight > .66f ? L("Cao", "High") : L("Vừa", "Mid"));
            if (Mathf.Abs(nv - camHeight) > .001f) { camHeight = nv; prefsDirty = true; }
            y += row;
            nv = SliderRow(x, y, cw, L("Khoảng cách", "Distance"), camDist, 170,
                camDist < .34f ? L("Gần", "Near") : camDist > .66f ? L("Xa", "Far") : L("Vừa", "Mid"));
            if (Mathf.Abs(nv - camDist) > .001f) { camDist = nv; prefsDirty = true; }
            y += row;
            Text(new Rect(x, y, 170, 38), L("Đồ họa", "Graphics"),
                St(stMid, 17, align: TextAnchor.MiddleLeft), Ink);
            string[] qn = { L("Thấp", "Low"), L("Vừa", "Med"), L("Cao", "High") };
            float qw = (cw - 176 - 16) / 3f;
            for (int i = 0; i < 3; i++)
                if (Chip(new Rect(x + 176 + i * (qw + 8), y + 1, qw, 36), qn[i], quality == i))
                { quality = i; SavePrefs(); ApplyQuality(); }
        }
        // ---- hàng nút dưới ----
        y = UH - 112;
        if (GhostBtn(new Rect(px + 24, y, 190, 46), L("Cập nhật dữ liệu", "Update data"), stBtnSmall))
            CheckHotUpdate(true);
        if (OrangeBtn(new Rect(px + pw / 2 - 90, y, 180, 46), L("XONG", "DONE"), stBtn))
        {
            screen = settingsFromMatch ? Scr.Match : Scr.Menu;
            if (settingsFromMatch) paused = true;
            settingsFromMatch = false;
        }
        if (GhostBtn(new Rect(px + pw - 214, y, 190, 46),
                L("Kiểm tra APK mới", "Check APK"), stBtnSmall))
            CheckGithubUpdate();
        // dòng "gói dữ liệu lỗi đã bị chặn" chỉ là thông tin kỹ thuật: không hiện cho người chơi
        if (!hotStatus.Contains("bị chặn")) Text(new Rect(px + 20, y + 50, pw - 40, 24),
            hotStatus == "" ? L("Dữ liệu: gốc trong APK", "Data: bundled") : hotStatus,
            St(stSmall, 13), OrangeDark);
        Text(new Rect(px, y + 72, pw, 24),
            "Shuttlebreaker v" + HotStore.AppVersionName,
            St(stSmall, 13), Muted);
    }

    void DrawProfile()
    {
        float pw = 540, px = uiW / 2 - pw / 2;
        WhitePanel(new Rect(px, 84, pw, UH - 150));
        Circle(new Rect(uiW / 2 - 50, 104, 100, 100), Yellow);
        Circle(new Rect(uiW / 2 - 44, 110, 88, 88), Chars[selChar].col);
        if (googleAvatarTex != null) GUI.DrawTexture(new Rect(uiW / 2 - 44, 110, 88, 88), googleAvatarTex);
        else ShadowText(new Rect(uiW / 2 - 44, 110, 88, 88), Chars[selChar].num, stBig, Color.white);
        Text(new Rect(px, 212, pw, 42), playerName, stBig, Navy);
        Text(new Rect(px, 256, pw, 30),
            "Lv." + level + "  ·  XP " + xp + "/" + (level * 100) + "  ·  " +
            wins + "/" + matches + L(" trận thắng", " wins"), stMid, OrangeDark);
        var track = new Rect(px + 70, 296, pw - 140, 15);
        Pill(track, new Color(.86f, .92f, .96f));
        float f = Mathf.Clamp01(xp / (float)(level * 100));
        if (f > .03f) Pill(new Rect(track.x, track.y, track.width * f, track.height), OrangeHi);
        if (GoogleSignedIn)
        {
            Text(new Rect(px, 318, pw, 26), googleEmail, St(stSmall, 15), Muted);
            if (GhostBtn(new Rect(px + 70, 348, pw - 140, 48),
                    L("Đăng xuất Google", "Sign out of Google"), stBtnSmall))
                GoogleLogout();
        }
        else if (GhostBtn(new Rect(px + 70, 332, pw - 140, 52),
                "G  " + L("Đăng nhập Google", "Sign in with Google"), stBtnSmall))
            BeginGoogleLogin();
        int nf = requests.Count + invites.Count;
        if (BlueBtn(new Rect(px + 70, 404, pw - 140, 48), L("BẠN BÈ", "FRIENDS") + (nf > 0 ? " (" + nf + ")" : ""), St(stBtn, 20)))
        { friendsOpen = true; screen = Scr.Menu; }
        if (GhostBtn(new Rect(px + 70, 460, pw - 140, 48), "‹ " + L("Quay lại", "Back")))
            screen = Scr.Menu;
    }

    void DrawVS()
    {
        GUI.color = new Color(.04f, .24f, .47f, .45f);
        GUI.DrawTexture(new Rect(0, 0, uiW * .38f, UH), texWhite);
        GUI.color = new Color(.63f, .08f, .16f, .45f);
        GUI.DrawTexture(new Rect(uiW * .62f, 0, uiW * .38f, UH), texWhite);
        GUI.color = Color.white;
        ShadowText(new Rect(40, UH * .38f, uiW * .36f, 56), Chars[selChar].name, stBig, Color.white);
        int opp = players.Count > 1 ? players[1].charIdx : (selChar + 1) % Chars.Length;
        ShadowText(new Rect(uiW * .64f - 40, UH * .38f, uiW * .36f, 56), Chars[opp].name, stBig, Color.white);
        var vsSt = new GUIStyle(stLogo) { fontSize = 72 };
        Text(new Rect(uiW / 2 - 150 + 5, UH * .34f + 5, 300, 90), "VS", vsSt, new Color(.91f, .15f, .18f));
        Text(new Rect(uiW / 2 - 150, UH * .34f, 300, 90), "VS", vsSt, Color.white);
        ShadowText(new Rect(uiW / 2 - 330, UH * .34f + 96, 660, 34),
            ModeNames[selMode] + " · " + World.Themes[selMap].name + " · " + DiffNames[selDiff],
            stMid, Color.white);
        if (GhostBtn(new Rect(uiW - 166, UH - 66, 140, 46), L("Bỏ qua ›", "Skip ›")))
            vsT = 0;
    }

    void DrawHud()
    {
        // score pill navy gọn trên giữa
        float pw = 440, px = uiW / 2 - pw / 2;
        Panel(new Rect(px, 10, pw, 72), HudBg);
        Panel(new Rect(px + 2, 12, pw - 4, 30), new Color(1, 1, 1, .10f));
        int opp = players.Count > 1 ? players[1].charIdx : (selChar + 1) % Chars.Length;
        var nmL = St(stSmall, 13);
        Text(new Rect(px + 8, 14, 150, 22), L("BẠN", "YOU") + " · " + Chars[selChar].name, nmL,
            new Color(1, 1, 1, .88f));
        Text(new Rect(px + pw - 158, 14, 150, 22), L("MÁY", "CPU") + " · " + Chars[opp].name, nmL,
            new Color(1, 1, 1, .88f));
        var ptSt = St(stTitle, 40);
        ShadowText(new Rect(px + 28, 34, 110, 46), scoreMe.ToString(), ptSt, Color.white);
        ShadowText(new Rect(px + pw - 138, 34, 110, 46), scoreAi.ToString(), ptSt, Color.white);
        Text(new Rect(px + 160, 16, 120, 24), L("11 ĐIỂM · CÁCH 2", "TO 11 · WIN BY 2"),
            St(stSmall, 14), Yellow);
        string dots = maxTouches == 0 ? "CHẠM ∞" : "CHẠM " +
            new string('●', Mathf.Min(touches, maxTouches)) + new string('○', Mathf.Max(0, maxTouches - touches));
        bool overheat = maxTouches > 0 && touches >= (Doubles ? 5 : 4);
        Text(new Rect(px + 140, 42, 160, 24), dots + (overheat ? " ÁP LỰC!" : ""),
            St(stSmall, 14), overheat ? new Color(1f, .55f, .15f) : Color.white);
        Text(new Rect(px + 160, 62, 120, 18), DiffNames[selDiff].ToUpper(),
            St(stSmall, 11), new Color(1, 1, 1, .75f));
        if (WhiteRoundBtn(new Rect(uiW - 116, 10, 46, 46), "gear"))
        { settingsFromMatch = true; paused = true; screen = Scr.Settings; }
        if (WhiteRoundBtn(new Rect(uiW - 60, 10, 46, 46), "pause"))
            paused = true;
        if (selMode != 2 && !paused && GhostBtn(new Rect(uiW - 172, 10, 46, 46), "?", stBtn))
            ReplayTutorial();
        // meters góc trái, dưới gió/combo, không che nhân vật
        float bw = 160, bx = 24;
        Panel(new Rect(12, 10, 184, 90), new Color(.04f, .13f, .23f, .6f));
        Meter(bx, 30, bw, L("THỂ LỰC", "STAMINA"), stamina,
            stamina < .2f ? new Color(1f, .25f, .2f) : new Color(.22f, .88f, .55f), new Color(.71f, 1f, .37f));
        Meter(bx, 56, bw, L("NĂNG LƯỢNG", "ENERGY"), energy,
            new Color(.79f, .60f, 1f), new Color(1f, .37f, .88f));
        Meter(bx, 82, bw, "HYPE", hype / 100f,
            new Color(1f, .45f, .08f), new Color(1f, .85f, .2f));
        // gió + combo
        string windArrow = wind.magnitude < .12f ? "•" :
            Mathf.Abs(wind.x) > Mathf.Abs(wind.y) ? (wind.x > 0 ? "→" : "←") : (wind.y > 0 ? "↓" : "↑");
        var windR = new Rect(18, 108, 150, 36);
        if (wind.magnitude >= .12f) Pill(windR, new Color(.04f, .13f, .23f, .72f));
        if (wind.magnitude >= .12f) ShadowText(windR, "GIÓ " + windArrow + " " + wind.magnitude.ToString("0.0"),
            St(stMid, 16), Color.white);
        if (combo >= 2)
        {
            var comboR = new Rect(18, 150, 150, 40);
            Pill(comboR, new Color(1f, .45f, .08f, .94f));
            ShadowText(comboR, "COMBO x" + combo, St(stMid, 19), Color.white);
        }
        // hint pill
        string hint = null;
        if (phase == "serve" && serveTeam == 0 && !serveWhistled && !(selMode == 2 && !netHost))
            hint = L("Chờ còi...", "Wait for the whistle...");
        else if (phase == "serve" && serveTeam == 0 && Server(0) == me)
            hint = swipeMode ? L("Bạn giao cầu — vuốt màn hình để đá!", "Your serve — swipe to kick!")
                             : L("Bạn giao cầu — bấm ĐÁ QUA!", "Your serve — tap KICK!");
        else if (aiming)
            hint = aimAssistOn ? L("Aim assist: hút vào khoảng trống!", "Aim assist: open space!")
                               : L("Kéo hướng đá — thả đúng lúc cầu cao để ra SIÊU PHẨM!", "Release at peak height for PERFECT!");
        else if (phase == "rally" && ReceiveLabel() == "ĐỠ")
            hint = L("Cầu tới — tap để ĐỠ chân/ngực!", "Incoming — tap to RECEIVE foot/chest!");
        if (hint != null && !TutActive)
        {
            var hr = new Rect(uiW / 2 - 300, 92, 600, 38);
            Pill(hr, new Color(.04f, .13f, .23f, .78f));
            ShadowText(hr, hint, St(stMid, 16), Color.white);
        }
        DrawSkillFx();
        if (bannerT > 0 && Time.unscaledTime - fxStart >= FxDur)
        {
            float sc = 1f + Mathf.Max(0, bannerT - 1.35f) * 1.2f;
            var bs = new GUIStyle(stLogo) { fontSize = Mathf.RoundToInt(56 * sc) };
            var br = new Rect(uiW / 2 - 460, UH * .26f, 920, 84);
            Text(new Rect(br.x + 5, br.y + 5, br.width, br.height), banner, bs, new Color(1f, .37f, .10f));
            Text(br, banner, bs, bannerCol == Color.white ? Yellow : bannerCol);
        }
        if (highlightT > 0)
        {
            var hr2 = new Rect(uiW / 2 - 130, 138, 260, 40);
            Pill(hr2, new Color(1f, .55f, .10f, .94f));
            ShadowText(hr2, "HIGHLIGHT", St(stMid, 19), Color.white);
        }
        if (!InCutscene)
        {
            DrawJoystick();
            if (showButtons && touchMode == 0) DrawSkillButtons();
            else if (touchMode == 1)
            {
                var hr3 = new Rect(uiW - 190, UH - 64, 172, 46);
                Pill(hr3, new Color(.04f, .13f, .23f, .68f));
                ShadowText(hr3, "HERO " + (heroCd > 0 ? Mathf.CeilToInt(heroCd) + "s" : "• tap giữ"),
                    St(stMid, 15), Color.white);
            }
            if (aiming) DrawAim();
        }
        else DrawCutsceneOverlay();
        if (!paused) DrawTutorial();
        if (paused) DrawPause();
    }
    // point cutscene overlay: stage1 full-screen diagonal point banner,
    // stage2 replay tag + score bug; skip button on every stage
    void DrawCutsceneOverlay()
    {
        if (cutStage == 1)
        {
            bool won = cutTeam == 0;
            Color bg = won ? new Color(.02f, .55f, .50f) : new Color(.72f, .07f, .20f);
            Color band = won ? new Color(.01f, .42f, .40f) : new Color(.55f, .04f, .15f);
            GUI.color = bg;
            GUI.DrawTexture(new Rect(0, 0, uiW, UH), texWhite);
            GUI.color = Color.white;
            float slide = Mathf.Clamp01(cutStageT / .28f);
            float ease = 1f - (1f - slide) * (1f - slide);
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(-7f, new Vector2(uiW / 2, UH / 2));
            GUI.color = band;
            GUI.DrawTexture(new Rect(-uiW * .2f, UH * .30f, uiW * 1.4f, UH * .42f), texWhite);
            GUI.color = new Color(1, 1, 1, .85f);
            GUI.DrawTexture(new Rect(-uiW * .2f, UH * .30f, uiW * 1.4f, 5), texWhite);
            GUI.DrawTexture(new Rect(-uiW * .2f, UH * .72f - 5, uiW * 1.4f, 5), texWhite);
            GUI.color = Color.white;
            float off = (1f - ease) * uiW * .55f;
            var big = new GUIStyle(stLogo) { fontSize = 84 };
            string title = cutHighlight ? L("PHA BÓNG ĐẸP!", "GREAT RALLY!")
                : won ? L("ĂN ĐIỂM!", "POINT!") : L("MẤT ĐIỂM", "POINT LOST");
            Text(new Rect(off, UH * .335f, uiW, 100), title, big, Color.white);
            var scoreR = new Rect(uiW / 2 - 230 - off * .5f, UH * .335f + 104, 460, 46);
            Pill(scoreR, Color.white);
            Text(scoreR, L("BẠN", "YOU") + "  " + scoreMe + "  —  " + scoreAi + "  " + L("MÁY", "CPU"),
                St(stMid, 24), Ink);
            if (!string.IsNullOrEmpty(cutWhy))
                ShadowText(new Rect(0, UH * .335f + 158, uiW, 30), cutWhy,
                    St(stMid, 17), new Color(1, 1, 1, .9f));
            GUI.matrix = m;
        }
        else if (cutStage == 2)
        {
            var tag = new Rect(18, 16, 168, 42);
            Pill(tag, Orange);
            ShadowText(tag, "● " + L("XEM LẠI", "REPLAY"),
                St(stMid, 19), Color.white);
            var bug = new Rect(uiW / 2 - 130, 16, 260, 42);
            Pill(bug, HudBg);
            ShadowText(bug, L("BẠN", "YOU") + " " + scoreMe + " — " + scoreAi + " " + L("MÁY", "CPU"),
                St(stMid, 18), Color.white);
        }
        if (GhostBtn(new Rect(uiW - 176, UH - 66, 158, 48), L("Bỏ qua ››", "Skip ››")))
            SkipCutscene();
    }
    void Meter(float x, float y, float w, string label, float f, Color lo, Color hi)
    {
        ShadowText(new Rect(x - 4, y - 15, 160, 16), label,
            St(stSmall, 11, align: TextAnchor.MiddleLeft), Color.white);
        var track = new Rect(x, y, w, 10);
        Pill(track, new Color(.04f, .13f, .23f, .65f));
        if (f > .02f)
        {
            var fill = new Rect(track.x + 1, track.y + 1, (track.width - 2) * Mathf.Clamp01(f), track.height - 2);
            Pill(fill, lo);
            Pill(new Rect(fill.x, fill.y, fill.width, fill.height * .55f), hi);
        }
    }
    void DrawJoystick()
    {
        Vector2 basePos, knob;
        if (joyActive)
        {
            basePos = new Vector2(joyBase.x / uiScale, UH - joyBase.y / uiScale);
            knob = new Vector2(joyCur.x / uiScale, UH - joyCur.y / uiScale);
            Vector2 d = knob - basePos;
            if (d.magnitude > 46) knob = basePos + d.normalized * 46;
        }
        else { basePos = new Vector2(104, UH - 104); knob = basePos; }
        float a = (joyActive ? 1f : .45f) * btnAlpha;
        // đế vòng Liên Quân: vòng ngoài + vòng trong + 4 vạch hướng
        Circle(new Rect(basePos.x - 68, basePos.y - 68, 136, 136), new Color(1, 1, 1, .10f * a));
        var ring = new Rect(basePos.x - 68, basePos.y - 68, 136, 136);
        GUI.color = new Color(1, 1, 1, .55f * a);
        GUI.DrawTexture(ring, texCircle, ScaleMode.StretchToFill, true);
        GUI.color = Color.white;
        Circle(new Rect(basePos.x - 64, basePos.y - 64, 128, 128), new Color(1, 1, 1, .08f * a));
        for (int i = 0; i < 4; i++)
        {
            float ang = i * Mathf.PI / 2f;
            var tick = new Vector2(basePos.x + Mathf.Sin(ang) * 56, basePos.y - Mathf.Cos(ang) * 56);
            Circle(new Rect(tick.x - 4, tick.y - 4, 8, 8), new Color(1, 1, 1, .65f * a));
        }
        // cần gạt: bóng + thân trắng + vòng viền + chấm giữa (màu như bản trước)
        Circle(new Rect(knob.x - 30, knob.y - 30 + 3, 60, 60), new Color(0, .15f, .3f, .30f * a));
        Circle(new Rect(knob.x - 30, knob.y - 30, 60, 60), new Color(1, 1, 1, .92f * a));
        var kring = new Rect(knob.x - 30, knob.y - 30, 60, 60);
        GUI.color = new Color(1, 1, 1, .55f * a);
        GUI.DrawTexture(kring, texCircle, ScaleMode.StretchToFill, true);
        GUI.color = Color.white;
        Circle(new Rect(knob.x - 7, knob.y - 7, 14, 14), new Color(.09f, .31f, .49f, .35f * a));
    }
    // Bố cục Liên Quân: nút ĐÁ lớn góc phải dưới, skill xếp vòng cung quanh.
    // Gộp trùng: HERO dùng icon cầu (trước trùng icon lửa với ĐẬP LỬA).
    (string kind, float cx, float cy, float r)[] BtnLayout()
    {
        float sc = .75f + btnScale * .55f;           // 0.75x .. 1.30x
        float ox = (btnOffX - .5f) * 160f, oy = (btnOffY - .5f) * 120f;
        var raw = new[]
        {
        ("kick",   uiW - 80,  UH - 80,  58f),
        ("juggle", uiW - 198, UH - 64,  42f),
        ("spin",   uiW - 272, UH - 128, 36f),
        ("jump",   uiW - 210, UH - 182, 38f),
        ("fire",   uiW - 108, UH - 204, 40f),
        ("rescue", uiW - 300, UH - 212, 34f),
        ("hero",   uiW - 352, UH - 282, 34f),
        };
        for (int i = 0; i < raw.Length; i++)
        {
            float r = raw[i].Item4 * sc * (.6f + btnPerSz[i] * .8f); // cỡ riêng: 60%..140%
            raw[i] = (raw[i].Item1,
                Mathf.Clamp(raw[i].Item2 + ox + btnPerX[i], r, uiW - r),
                Mathf.Clamp(raw[i].Item3 + oy + btnPerY[i], r, UH - r),
                r);
        }
        return raw;
    }
    void DrawSkillButtons()
    {
        foreach (var b in BtnLayout())
        {
            var r = new Rect(b.cx - b.r, b.cy - b.r, b.r * 2, b.r * 2);
            switch (b.kind)
            {
                case "kick": SkillBtn(r, "kick", L("ĐÁ", "KICK"), 0, 1, new Color(1f, .48f, .10f)); break;
                case "juggle":
                    if (SkillBtn(r, "juggle", ReceiveLabel(), 0, 1, new Color(.15f, .85f, .95f)) && !btnEdit) PlayerJuggle(); break;
                case "spin": SkillBtn(r, "spin", L("XOÁY", "SPIN"), skillCd[0], 6, new Color(.65f, .35f, 1f)); break;
                case "jump": SkillBtn(r, "jump", L("QUÉT", "SWEEP"), skillCd[3], 5, new Color(.25f, .9f, .45f)); break;
                case "fire": SkillBtn(r, "fire", L("MÓC", "HOOK"), skillCd[1], 9, new Color(1f, .25f, .15f)); break;
                case "rescue":
                    if (SkillBtn(r, "rescue", L("CỨU", "RESCUE"), skillCd[2], 2, new Color(.15f, .55f, 1f)) && !btnEdit) PlayerSkill(2); break;
                case "hero":
                    if (SkillBtn(r, "shuttle", "HERO", heroCd, 14, new Color(1f, .82f, .12f)) && !btnEdit) PlayerHero(); break;
            }
        }
    }
    void DrawAim()
    {
        // Không thanh lực trên màn hình: lực chỉ hiện bằng vòng dưới chân.
        Vector2 a = new Vector2(aimStart.x / uiScale, UH - aimStart.y / uiScale);
        Vector2 b = new Vector2(aimCur.x / uiScale, UH - aimCur.y / uiScale);
        DrawLine(a, b, new Color(1f, .48f, .10f, .92f), 6);
        Circle(new Rect(b.x - 14, b.y - 14, 28, 28), new Color(1f, .19f, .25f, .95f));
        Circle(new Rect(b.x - 7, b.y - 7, 14, 14), Color.white);
    }
    void DrawLine(Vector2 a, Vector2 b, Color c, float w)
    {
        var m = GUI.matrix;
        Vector2 d = b - a;
        float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        GUIUtility.RotateAroundPivot(ang, a);
        GUI.color = c;
        GUI.DrawTexture(new Rect(a.x, a.y - w / 2, d.magnitude, w), texWhite);
        GUI.color = Color.white;
        GUI.matrix = m;
    }
    void DrawPause()
    {
        GUI.color = new Color(.03f, .11f, .20f, .48f);
        GUI.DrawTexture(new Rect(0, 0, uiW, UH), texWhite);
        GUI.color = Color.white;
        float pw = 400, px = uiW / 2 - pw / 2;
        WhitePanel(new Rect(px, 116, pw, 322));
        Text(new Rect(px, 134, pw, 48), L("TẠM DỪNG", "PAUSED"), stBig, Navy);
        if (OrangeBtn(new Rect(px + 56, 196, pw - 112, 58), L("Đá tiếp", "Resume"), stBtn, "play"))
            paused = false;
        if (BlueBtn(new Rect(px + 56, 268, pw - 112, 54), L("Cài đặt", "Settings"), stBtnSmall, "gear"))
        { settingsFromMatch = true; screen = Scr.Settings; }
        if (GhostBtn(new Rect(px + 56, 336, pw - 112, 54), L("Về menu", "Main menu")))
        {
            paused = false; screen = Scr.Menu;
            foreach (var p in players) Destroy(p.root);
            players.Clear(); BuildShowcase();
        }
    }
    void DrawWin()
    {
        bool won = scoreMe > scoreAi;
        GUI.color = new Color(.03f, .11f, .20f, .38f);
        GUI.DrawTexture(new Rect(0, 0, uiW, UH), texWhite);
        GUI.color = Color.white;
        var ts = new GUIStyle(stLogo) { fontSize = 64 };
        string title = won ? L("CHIẾN THẮNG!", "VICTORY!") : L("THUA RỒI...", "DEFEAT...");
        var tr = new Rect(uiW / 2 - 460, 76, 920, 88);
        Text(new Rect(tr.x + 5, tr.y + 5, tr.width, tr.height), title, ts,
            won ? new Color(1f, .37f, .10f) : Navy);
        Text(tr, title, ts, won ? Yellow : new Color(1f, .55f, .55f));
        ShadowText(new Rect(uiW / 2 - 300, 172, 600, 72), scoreMe + "  —  " + scoreAi,
            St(stTitle, 62), Color.white);
        var xpPill = new Rect(uiW / 2 - 150, 252, 300, 40);
        Pill(xpPill, new Color(.04f, .13f, .23f, .82f));
        ShadowText(xpPill, "+" + (won ? 60 : 25) + " XP · Lv." + level, stMid, Yellow);
        if (OrangeBtn(new Rect(uiW / 2 - 316, 330, 300, 64), L("ĐÁ LẠI", "REMATCH"), stBtn, "play"))
            StartMatch();
        if (BlueBtn(new Rect(uiW / 2 + 16, 330, 300, 64), L("VỀ MENU", "MENU"), stBtn, "home"))
        {
            screen = Scr.Menu;
            foreach (var p in players) Destroy(p.root);
            players.Clear(); BuildShowcase();
        }
    }
}
