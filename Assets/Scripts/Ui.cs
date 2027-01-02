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
    static readonly Color CyanLight = new Color(.62f, .88f, 1f);    // nhãn phụ dịu mắt trên panel xanh đậm
    static readonly Color GoldSoft = new Color(1f, .72f, .15f);     // vàng điểm nhấn đậm rõ, không chói gắt như #ffd21f
    static readonly Color CyanBorder = new Color(.25f, .85f, 1f, .85f); // viền cyan kính HUD V2
    static readonly Color GlassFill = new Color(.03f, .12f, .26f, .72f); // ruột pill kính HUD V2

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
        // padding 0 + không wrap: chữ căn đúng tâm rect được giao,
        // không bị padding mặc định của GUIStyle đẩy lệch khỏi panel/nút
        stTitle = new GUIStyle { fontSize = 50, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(), wordWrap = false, clipping = TextClipping.Overflow };
        stBig = new GUIStyle(stTitle) { fontSize = 27 };
        stMid = new GUIStyle(stTitle) { fontSize = 19 };
        stSmall = new GUIStyle(stTitle) { fontSize = 15 };
        stBtn = new GUIStyle(stBig) { fontSize = 24 };
        stBtnSmall = new GUIStyle(stMid) { fontSize = 17 };
        stLogo = new GUIStyle(stTitle) { fontSize = 58, fontStyle = FontStyle.BoldAndItalic };
        stLogo2 = new GUIStyle(stTitle) { fontSize = 42, fontStyle = FontStyle.BoldAndItalic };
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
    // pill kính viền sáng (toast/ping/hint HUD V2): viền + ruột mờ + vệt bóng trên
    void GlassPill(Rect r, Color fill, Color border)
    {
        Pill(new Rect(r.x - 1.5f, r.y - 1.5f, r.width + 3, r.height + 3), border);
        Pill(r, fill);
        Pill(new Rect(r.x + 6, r.y + 3, r.width - 12, r.height * .38f),
            new Color(1, 1, 1, .14f));
    }
    // Panel thông báo trong suốt tự co giãn theo chữ thật (CalcSize),
    // không kéo dài cố định hết màn hình. Chữ ngắn -> pill ngắn căn giữa;
    // chữ dài chạm trần bề rộng thì tự xuống dòng và pill cao thêm.
    // anchorBottom=true: y là mép dưới (toast neo đáy, dài thì mọc lên).
    readonly Dictionary<(GUIStyle, int), GUIStyle> wrapStyleCache =
        new Dictionary<(GUIStyle, int), GUIStyle>();
    GUIStyle WrapStyle(GUIStyle src)
    {
        var key = (src, src.fontSize);
        if (!wrapStyleCache.TryGetValue(key, out var s))
        {
            s = new GUIStyle(src)
            {
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(),
                wordWrap = true,
                clipping = TextClipping.Clip
            };
            wrapStyleCache[key] = s;
        }
        return s;
    }
    Rect AutoGlassPill(float centerX, float y, string text, GUIStyle style,
        Color fill, Color border, Color textColor,
        float maxWidth = 760f, float minHeight = 42f, bool anchorBottom = false)
    {
        string s = Tr(text ?? "");
        var st = WrapStyle(style);
        const float padX = 24f, padY = 9f;
        float capW = Mathf.Max(120f, Mathf.Min(maxWidth, uiW - 32f));
        float naturalW = 0f;
        foreach (var ln in s.Split('\n'))
            naturalW = Mathf.Max(naturalW, st.CalcSize(new GUIContent(ln)).x);
        float w = Mathf.Clamp(naturalW + padX * 2f, 96f, capW);
        float textW = Mathf.Max(48f, w - padX * 2f);
        float h = Mathf.Max(minHeight,
            st.CalcHeight(new GUIContent(s), textW) + padY * 2f);
        var r = new Rect(centerX - w / 2f, anchorBottom ? y - h : y, w, h);
        GlassPill(r, fill, border);
        var tr = new Rect(r.x + padX, r.y + padY, textW, h - padY * 2f);
        var old = st.normal.textColor;
        st.normal.textColor = new Color(0, .12f, .25f, .60f);
        GUI.Label(new Rect(tr.x + 1.5f, tr.y + 2f, tr.width, tr.height), s, st);
        st.normal.textColor = textColor;
        GUI.Label(tr, s, st);
        st.normal.textColor = old;
        return r;
    }
    // Đo bề rộng chữ thật cho panel nhiều dòng (tutorial): panel chỉ dài
    // tới dòng dài nhất + lề, chạm trần thì các dòng tự xuống dòng.
    float AutoTextWidth(string text, GUIStyle style, float maxWidth, float padX = 28f)
    {
        var st = WrapStyle(style);
        float naturalW = 0f;
        foreach (var ln in Tr(text ?? "").Split('\n'))
            naturalW = Mathf.Max(naturalW, st.CalcSize(new GUIContent(ln)).x);
        return Mathf.Clamp(naturalW + padX * 2f, 180f,
            Mathf.Max(180f, Mathf.Min(maxWidth, uiW - 32f)));
    }
    float WrappedTextHeight(string text, GUIStyle style, float width)
    {
        return WrapStyle(style).CalcHeight(new GUIContent(Tr(text ?? "")),
            Mathf.Max(48f, width));
    }
    void WrappedShadowText(Rect r, string text, GUIStyle style, Color col)
    {
        string s = Tr(text ?? "");
        var st = WrapStyle(style);
        var old = st.normal.textColor;
        st.normal.textColor = new Color(0, .12f, .25f, .60f);
        GUI.Label(new Rect(r.x + 1.5f, r.y + 2f, r.width, r.height), s, st);
        st.normal.textColor = col;
        GUI.Label(r, s, st);
        st.normal.textColor = old;
    }
    // Tên mẫu cầu đang chọn theo ngôn ngữ, chỉ hiển thị ở lobby (kẹp
    // chỉ số, prefs cũ/hot-data lệch không crash). selShuttle đồng bộ
    // từ chủ phòng qua gói L online nên khách thấy đúng cầu đang chọn.
    string ShuttleDisplayName()
    {
        int i = Mathf.Clamp(selShuttle, 0, ShuttleNames.Length - 1);
        return ShuttleName(i);
    }
    void Circle(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, texCircle, ScaleMode.StretchToFill, true);
        GUI.color = Color.white;
    }
    // Avatar cắt tròn thật: tạo bản copy mask alpha hình tròn (cache theo
    // texture nguồn) để ảnh Google vuông nền trắng không tràn khung tròn.
    readonly Dictionary<Texture2D, Texture2D> circleMaskCache =
        new Dictionary<Texture2D, Texture2D>();
    Texture2D CircleMasked(Texture2D src)
    {
        if (src == null) return null;
        if (circleMaskCache.TryGetValue(src, out var cached) && cached != null)
            return cached;
        try
        {
            int side = Mathf.Min(Mathf.Min(src.width, src.height), 256);
            int ox = (src.width - Mathf.Min(src.width, src.height)) / 2;
            int oy = (src.height - Mathf.Min(src.width, src.height)) / 2;
            int crop = Mathf.Min(src.width, src.height);
            var px = src.GetPixels(ox, oy, crop, crop);
            var small = new Texture2D(side, side, TextureFormat.RGBA32, false);
            var outPx = new Color[side * side];
            float c = (side - 1) / 2f, rad = side / 2f;
            for (int y = 0; y < side; y++) for (int x = 0; x < side; x++)
            {
                int sx = Mathf.Min(crop - 1, x * crop / side);
                int sy = Mathf.Min(crop - 1, y * crop / side);
                var col = px[sy * crop + sx];
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                col.a *= Mathf.Clamp01(rad - d + .5f);
                outPx[y * side + x] = col;
            }
            small.SetPixels(outPx); small.Apply();
            circleMaskCache[src] = small;
            return small;
        }
        catch { return src; } // texture không đọc được: vẽ như cũ, khung che mép
    }
    void DrawCircleAvatar(Rect r, Texture2D tex)
    {
        var m = CircleMasked(tex);
        if (m != null) GUI.DrawTexture(r, m, ScaleMode.ScaleAndCrop, true);
    }
    // Panel kính MenuV2: ruột xanh đậm trong nhẹ, viền cyan nét, vệt bóng
    // trên — đồng bộ panel menu/lobby/cài đặt, thay panel trắng cũ.
    void GlassPanel(Rect r)
    {
        Panel(new Rect(r.x, r.y + 7, r.width, r.height), new Color(0, .05f, .12f, .45f));
        Panel(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), CyanBorder);
        Panel(r, new Color(.03f, .12f, .26f, .90f));
        Panel(new Rect(r.x + 10, r.y + 6, r.width - 20, 54),
            new Color(.35f, .75f, 1f, .13f));
    }
    // Panel MenuV2 đồng bộ một họ khung/ruột kính, nhưng tùy biến
    // từng màn: chỉ cài đặt dùng panel_settings (bánh răng ở góc),
    // các màn khác dùng khung sạch panel_friends_notext (không bánh
    // răng) + huy hiệu riêng ở góc trái trên + vệt sáng nhấn riêng.
    //   friends: icon cộng đồng · profile: để trống góc (đã có avatar lớn)
    //   pause: icon pause · buttons: icon ĐÁ · win: quả cầu đá
    //   hero: popup mô tả hero, để trống góc (đã có avatar hero lớn),
    //         ruột gần đục hẳn để ghế/dấu + sau panel không xuyên qua
    // Thiếu asset khung -> GlassPanel vẽ tay cùng tông, huy hiệu vẫn vẽ.
    void MenuV2Panel(Rect r, string kind = "settings")
    {
        bool settings = kind == "settings";
        var tex = MenuTex(settings ? "panel_settings" : "panel_friends_notext");
        if (tex == null && !settings) tex = MenuTex("panel_mode_notext");
        if (tex == null) GlassPanel(r);
        else
        {
            Panel(new Rect(r.x, r.y + 7, r.width, r.height), new Color(0, .05f, .12f, .45f));
            // Ruột cài đặt gần như đục hẳn để sân/lưới không xuyên qua
            // làm rối slider; popup hero cũng đục để dấu + ghế trống
            // và bảng tên sau panel không lộ qua ruột kính. Các panel
            // khác vẫn giữ kính trong nhẹ.
            Panel(new Rect(r.x + 14, r.y + 14, r.width - 28, r.height - 28),
                settings || kind == "hero" ? new Color(.015f, .07f, .18f, .97f)
                         : new Color(.03f, .12f, .26f, .84f));
            float bl = Mathf.Min(76f, r.width * .18f), bt = Mathf.Min(62f, r.height * .22f);
            float bb = Mathf.Min(46f, r.height * .16f);
            DrawTex9(r, tex, bl, bl, bt, bb);
        }
        // vệt sáng nhấn riêng từng màn, vẫn cùng tông kính cyan/vàng
        Color accent = kind == "profile" || kind == "win" || kind == "hero"
            ? new Color(1f, .72f, .15f, .12f)          // vàng: hồ sơ / kết quả
            : kind == "pause"
            ? new Color(1f, .55f, .25f, .11f)          // cam ấm: tạm dừng
            : new Color(.35f, .75f, 1f, .10f);         // cyan: còn lại
        Panel(new Rect(r.x + 24, r.y + 18, r.width - 48, 40), accent);
        // Cài đặt: bánh răng có sẵn trong panel_settings.
        // Hồ sơ/hero: để trống góc, không avatar góc (đã có avatar lớn).
        if (settings || kind == "profile" || kind == "hero") return;
        // huy hiệu góc trái trên, đúng vị trí bánh răng của cài đặt
        string emblem = kind == "friends" ? "icon_community"
            : kind == "pause" ? "icon_pause"
            : kind == "buttons" ? "skill_icon_kick"
            : "shuttle_white"; // win
        float es = kind == "buttons" ? 54f : 68f; // panel chỉnh nút sát mép trái
        var er = new Rect(r.x - es * .22f, r.y - es * .22f, es, es);
        var et = MenuTex(emblem);
        if (et != null) GUI.DrawTexture(er, et, ScaleMode.StretchToFill, true);
    }
    // Nền sau panel: mở từ menu thì phủ background menu (ngẫu nhiên
    // như main menu) thay sân map 3D; mở trong trận giữ sân + phủ mờ.
    void DrawPanelBackdrop(bool fromMenu)
    {
        if (fromMenu)
        {
            UpdateMenuBg();
            if (menuBgCur != null) DrawMenuBgFull();
        }
        GUI.color = new Color(.01f, .04f, .10f, fromMenu ? .38f : .48f);
        GUI.DrawTexture(new Rect(0, 0, uiW, UH), texWhite);
        GUI.color = Color.white;
    }
    // Nút MenuV2 (btn_primary/btn_secondary + pressed), thiếu asset
    // fallback nút gradient cũ.
    bool MenuV2Btn(Rect r, string label, bool primary = true, int font = 18)
    {
        if (MenuTex(primary ? "btn_primary" : "btn_secondary") != null)
            return CtrlBtn(r, label,
                primary ? "btn_primary" : "btn_secondary",
                primary ? "btn_primary_pressed" : "btn_secondary_pressed", font);
        return primary ? OrangeBtn(r, label, St(stBtn, font))
                       : BlueBtn(r, label, St(stBtn, font));
    }
    // Ô nhập chữ trên panel kính: nền xanh đậm, chữ cyan nhạt, viền cyan.
    GUIStyle darkFieldStyle;
    string DarkTextField(Rect r, string val, int maxLen)
    {
        if (darkFieldStyle == null)
            darkFieldStyle = new GUIStyle(GUI.skin.textField)
            {
                fontSize = 24, alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold, padding = new RectOffset(8, 8, 0, 0),
                wordWrap = false, clipping = TextClipping.Overflow,
            };
        darkFieldStyle.normal.textColor = CyanLight;
        darkFieldStyle.focused.textColor = Color.white;
        GlassPill(r, new Color(.02f, .08f, .18f, .92f), CyanBorder);
        GUI.color = new Color(.10f, .28f, .48f, .55f);
        val = GUI.TextField(r, val, maxLen, darkFieldStyle);
        GUI.color = Color.white;
        return val;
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
    // Co font tự động khi chữ dài hơn rect (Việt/Anh, tên người chơi):
    // đo từng dòng bằng CalcSize, giảm cỡ tới khi vừa bề ngang + chiều cao.
    GUIStyle FitStyle(Rect r, string s, GUIStyle st)
    {
        if (string.IsNullOrEmpty(s) || r.width <= 4 || r.height <= 4) return st;
        int size = st.fontSize > 0 ? st.fontSize : 16;
        var lines = s.Split('\n');
        while (size > 9)
        {
            var cand = St(st, size, align: st.alignment, style: st.fontStyle);
            float needW = 0;
            foreach (var ln in lines)
                needW = Mathf.Max(needW, cand.CalcSize(new GUIContent(ln)).x);
            float needH = cand.CalcSize(new GUIContent("Ag")).y * lines.Length;
            if (needW <= r.width && needH <= r.height + 4) return cand;
            size--;
        }
        return St(st, size, align: st.alignment, style: st.fontStyle);
    }
    void Text(Rect r, string s, GUIStyle st, Color col)
    {
        s = Tr(s);
        st = FitStyle(r, s, st);
        var old = st.normal.textColor;
        st.normal.textColor = col;
        GUI.Label(r, s, st);
        st.normal.textColor = old;
    }
    void ShadowText(Rect r, string s, GUIStyle st, Color col)
    {
        s = Tr(s);
        st = FitStyle(r, s, st);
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
            tx = r.x + 18 + isz + 8;
            var it = Icon(icon);
            if (it != null) GUI.DrawTexture(ir, it);
        }
        ShadowText(new Rect(tx, r.y, r.width - (tx - r.x) - 14, r.height), label, st ?? stBtn, Color.white);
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
    // Ảnh chụp cấu hình nút lúc mở trang: kéo/slider/Mặc định chỉ là bản nháp,
    // bấm Lưu mới ghi thật; bấm XONG mà chưa lưu thì khôi phục ảnh chụp này.
    bool btnEditSnap;
    float snapBtnScale, snapBtnOffX, snapBtnOffY, snapBtnAlpha;
    float[] snapBtnPerX = new float[5], snapBtnPerY = new float[5], snapBtnPerSz = new float[5];
    void CaptureBtnSnap()
    {
        snapBtnScale = btnScale; snapBtnOffX = btnOffX; snapBtnOffY = btnOffY; snapBtnAlpha = btnAlpha;
        for (int i = 0; i < 5; i++)
        { snapBtnPerX[i] = btnPerX[i]; snapBtnPerY[i] = btnPerY[i]; snapBtnPerSz[i] = btnPerSz[i]; }
        btnEditSnap = true;
    }
    void RestoreBtnSnap()
    {
        if (!btnEditSnap) return;
        btnScale = snapBtnScale; btnOffX = snapBtnOffX; btnOffY = snapBtnOffY; btnAlpha = snapBtnAlpha;
        for (int i = 0; i < 5; i++)
        { btnPerX[i] = snapBtnPerX[i]; btnPerY[i] = snapBtnPerY[i]; btnPerSz[i] = snapBtnPerSz[i]; }
    }
    bool BtnEditDirty()
    {
        if (!btnEditSnap) return false;
        if (btnScale != snapBtnScale || btnOffX != snapBtnOffX ||
            btnOffY != snapBtnOffY || btnAlpha != snapBtnAlpha) return true;
        for (int i = 0; i < 5; i++)
            if (btnPerX[i] != snapBtnPerX[i] || btnPerY[i] != snapBtnPerY[i] ||
                btnPerSz[i] != snapBtnPerSz[i]) return true;
        return false;
    }
    static readonly string[] BtnNames = { "ĐÁ", "ĐỠ/TÂNG", "XOÁY", "CỨU", "HERO" };
    static readonly string[] BtnNamesEn = { "KICK", "RECEIVE", "SPIN", "RESCUE", "HERO" };
    bool BlueBtn(Rect r, string label, GUIStyle st = null, string icon = null)
    { return GradBtn(r, label, BlueHi, Blue, BlueDark, st, icon); }
    bool GhostBtn(Rect r, string label, GUIStyle st = null)
    {
        Pill(new Rect(r.x, r.y + 4, r.width, r.height), new Color(.09f, .31f, .49f, .35f));
        Pill(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(.65f, .85f, 1f, .8f));
        Pill(r, new Color(1, 1, 1, .95f));
        Pill(new Rect(r.x + 8, r.y + 4, r.width - 16, r.height * .34f), new Color(1, 1, 1, .55f));
        Text(new Rect(r.x + 12, r.y, r.width - 24, r.height), label, st ?? stBtnSmall, new Color(.09f, .31f, .49f));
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
        Text(new Rect(r.x + 22 + isz + 8, r.y, r.width - 22 - isz - 22, r.height), label,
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
            Text(new Rect(r.x + 8, r.y, r.width - 16, r.height), label, st ?? stBtnSmall, OrangeDark);
        }
        else
        {
            Pill(new Rect(r.x, r.y + 3, r.width, r.height), new Color(.09f, .31f, .49f, .25f));
            Pill(r, ChipBg);
            Text(new Rect(r.x + 8, r.y, r.width - 16, r.height), label, st ?? stBtnSmall, new Color(.09f, .31f, .49f));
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
    bool SkillBtn(Rect r, string icon, string label, float cdLeft, float cdMax, Color tint = default,
        string frame = null)
    {
        bool dim = cdLeft > 0;
        if (tint == default) tint = Color.white;
        float ba = btnAlpha; // độ trong suốt nút (Cài đặt > Tùy chỉnh nút)
        // Bộ 5 nút mới là nút tròn nguyên khối (đã có vòng pha lê riêng),
        // nên khi có skill_icon_* thì không vẽ thêm skill_frame_cyan nữa
        // để tránh hai vòng chồng nhau; thiếu asset mới dùng khung cũ.
        // Nút HERO đổi texture ultimate riêng theo hero đang chọn
        var skillTex = icon == "shuttle"
            ? (MenuTex("skill_ulti_" + HeroTypeOf(selChar)) ?? MenuTex("skill_icon_shuttle"))
            : MenuTex("skill_icon_" + icon);
        var frameTex = skillTex == null && frame != null ? MenuTex(frame) : null;
        if (frameTex != null)
        {
            // khung skill đồng bộ joystick_base (skill_frame_cyan, vòng sound cyan): nới 6% cho viền/glow không bị cụt,
            // vùng bấm + cỡ/vị trí/độ trong suốt vẫn theo r và btnAlpha như cũ
            float ex = r.width * .06f;
            GUI.color = new Color(1, 1, 1, (dim ? .55f : 1f) * ba);
            GUI.DrawTexture(new Rect(r.x - ex, r.y - ex, r.width + ex * 2, r.height + ex * 2),
                frameTex, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
        }
        else if (skillTex == null)
        {
            Circle(r, new Color(tint.r, tint.g, tint.b, (dim ? .18f : .38f) * ba));
            var ring = new Rect(r.x - 1.5f, r.y - 1.5f, r.width + 3, r.height + 3);
            GUI.color = new Color(tint.r, tint.g, tint.b, (dim ? .35f : .95f) * ba);
            GUI.DrawTexture(ring, texCircle, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
            Circle(new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 6), new Color(tint.r * .55f, tint.g * .55f, tint.b * .55f, (dim ? .35f : .55f) * ba));
            Circle(new Rect(r.x + r.width * .18f, r.y + r.height * .06f, r.width * .64f, r.height * .34f), new Color(1, 1, 1, (dim ? .05f : .18f) * ba));
        }
        // icon skill (skill_icon_*): bộ 5 nút nguyên khối trong suốt
        // ngoài vòng, đĩa nút chiếm ~92% canvas 512 nên vẽ 110% vùng
        // bấm để vòng khớp cỡ nút cũ. Thiếu asset -> icon cũ như trước
        var it = skillTex ?? Icon(icon);
        if (it != null)
        {
            float isz = r.width * (skillTex != null ? 1.10f : .88f);
            GUI.color = new Color(1, 1, 1, (dim ? .45f : .97f) * ba);
            GUI.DrawTexture(new Rect(r.x + (r.width - isz) / 2, r.y + (r.height - isz) / 2, isz, isz), it);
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
        // nhãn pill kính dưới vòng: rõ, không chật trong vòng
        float lw = Mathf.Max(r.width * .92f, label.Length * r.width * .115f + 14);
        var lr = new Rect(r.x + r.width / 2 - lw / 2, r.y + r.height * .86f, lw, r.height * .30f);
        GlassPill(lr, new Color(.03f, .12f, .26f, .68f * ba),
            new Color(tint.r, tint.g, tint.b, .75f * ba));
        ShadowText(lr, label, ls,
            dim ? new Color(1, 1, 1, .55f * ba) : new Color(1, 1, 1, ba));
        return GUI.Button(r, "", stInvisible);
    }

    bool guiLogged, guiErrorLogged;
    void OnGUI()
    {
        if (!guiLogged) { guiLogged = true; Debug.Log("ONGUI first"); }
        uiScale = Screen.height / UH;
        uiW = Screen.width / uiScale;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(uiScale, uiScale, 1));
        try
        {
            InitUi();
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
                case Scr.Match: DrawHud(); break;
                case Scr.Win: DrawWin(); break;
            }
        }
        catch (System.Exception e)
        {
            // Lỗi vẽ một màn (asset/prefs cũ) không được làm đen toàn
            // màn hình mỗi frame: hiện fallback và ghi log một lần.
            if (!guiErrorLogged)
            {
                guiErrorLogged = true;
                Debug.LogError("ONGUI draw failed screen=" + screen + ": " + e);
            }
            // Fallback không phụ thuộc InitUi/texWhite/stBig: nếu chính
            // InitUi lỗi thì GUI.skin mặc định vẫn vẽ được.
            GUI.color = Color.white;
            GUI.Box(new Rect(0, 0, uiW, UH), "");
            GUI.Label(new Rect(uiW / 2 - 320, UH / 2 - 40, 640, 80),
                L("Shuttlebreaker đang tải...", "Shuttlebreaker loading..."), GUI.skin.label);
            if (screen != Scr.Loading && screen != Scr.Match) screen = Scr.Loading;
        }
        // Highlight/cutscene/replay: ẩn hết HUD phụ (ping, banner mất kết
        // nối, toast) chỉ còn cảnh highlight; hết cutscene hiện lại.
        bool hideHud = screen == Scr.Match && InCutscene && !paused;
        try { if (!hideHud) DrawNetStatus(); }
        catch (System.Exception e)
        {
            if (!guiErrorLogged) { guiErrorLogged = true; Debug.LogError("ONGUI DrawNetStatus failed: " + e); }
        }
        // HUD gọn: trong trận chỉ toast việc quan trọng (mất/kết nối lại,
        // đối thủ/chủ phòng rời, bị mời ra, lỗi); toast thường (HYPE %,
        // chạm lưới, hết thể lực...) ẩn hẳn cho đỡ rối màn hình.
        if (!hideHud && toastT > 0 && toast != "" && (screen != Scr.Match || IsImportantToast(toast)))
        {
            // Toast menu/trận: pill trong tự dài theo chữ, neo mép dưới
            // như cũ (UH-62), chữ dài xuống dòng mọc lên trên.
            AutoGlassPill(uiW / 2, UH - 62, toast, stMid,
                new Color(.03f, .12f, .26f, .62f), CyanBorder, Color.white,
                maxWidth: 760f, minHeight: 46f, anchorBottom: true);
        }
    }

    static bool IsImportantToast(string t)
    {
        if (string.IsNullOrEmpty(t)) return false;
        string[] keys = { "mất kết nối", "kết nối lại", "rời trận", "rời phòng",
            "mời ra khỏi phòng", "treo máy", "lỗi", "thất bại", "không nối được",
            "disconnect", "reconnect", "left the", "removed from", "error", "failed",
            "断线", "重新连接", "离开", "移出", "错误", "失败",
            "接続が切れ", "再接続", "退出", "エラー", "失敗" };
        string low = t.ToLowerInvariant();
        foreach (var k in keys) if (low.Contains(k)) return true;
        return false;
    }
    // Gợi ý trong trận: mặc định chỉ hiện 3 trận đầu hoặc khi chưa từng đá
    // thành công; công tắc "Hiện gợi ý" trong Cài đặt ghi đè (pref showHints
    // -1 chưa chọn = theo mặc định, 0 tắt, 1 bật).
    bool ShowHints()
    {
        if (myShotsSeen > 0 && PlayerPrefs.GetInt("everKicked", 0) == 0)
        { PlayerPrefs.SetInt("everKicked", 1); PlayerPrefs.Save(); }
        int pref = PlayerPrefs.GetInt("showHints", -1);
        if (pref >= 0) return pref == 1;
        return matches < 3 || PlayerPrefs.GetInt("everKicked", 0) == 0;
    }
    // Điểm quyết định: điểm tới có thể kết thúc trận (11 cách 2, trần 15).
    bool MatchPoint()
    {
        int top = Mathf.Max(scoreMe, scoreAi), diff = Mathf.Abs(scoreMe - scoreAi);
        return top >= 14 || (top >= 10 && diff >= 1);
    }

    // Ping + banner mất kết nối, chỉ khi đang online
    void DrawNetStatus()
    {
        if (selMode != 2 || netCode == "") return;
        int ping = DisplayPingMs;
        if (ping >= 0 && (screen == Scr.Match || screen == Scr.Online || screen == Scr.VS))
        {
            var pr = screen == Scr.Online
                ? new Rect(uiW - 432, 16, 158, 32) // trái thanh mã phòng, không che mã
                : new Rect(uiW - 172, 64, 158, 32);
            GlassPill(pr, GlassFill, CyanBorder);
            Color pc = ping < 100 ? new Color(.35f, .95f, .45f)
                : ping < 200 ? new Color(1f, .85f, .25f) : new Color(1f, .4f, .3f);
            ShadowText(new Rect(pr.x + 10, pr.y, pr.width - 20, pr.height), "● PING " + ping + " ms", St(stMid, 16), pc);
        }
        if (netAlert != "")
        {
            AutoGlassPill(uiW / 2, 98, netAlert, St(stMid, 16),
                new Color(.45f, .06f, .10f, .78f), new Color(1f, .45f, .4f, .9f),
                Color.white, maxWidth: 680f, minHeight: 40f);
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
        if (MyAvatarTex != null) DrawCircleAvatar(new Rect(24, 20, 42, 42), MyAvatarTex);
        else ShadowText(new Rect(24, 18, 42, 42), "●",
            St(stSmall, 22), new Color(.15f, .45f, .95f));
        var ls = new GUIStyle(stMid) { alignment = TextAnchor.MiddleLeft, fontSize = 17 };
        Text(new Rect(78, 17, 100, 30), MyDisplayName(), new GUIStyle(ls) { fontSize = 20 }, Navy);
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
        Toast(LS1("Bản đồ: {0}", "Map: {0}", MapNameAt(i, 0), MapNameAt(i, 1), MapNameAt(i, 2), MapNameAt(i, 3)));
    }
    // thumbnail map có viền + tên; bấm là đổi cảnh ngay (menu + thiết lập)
    bool MapThumbBtn(Rect r, int i, bool showName, float alpha = 1f)
    {
        bool sel = i == selMap;
        var tex = MapThumb(i);
        if (tex != null) { GUI.color = new Color(1, 1, 1, alpha); GUI.DrawTexture(r, tex, ScaleMode.ScaleAndCrop); GUI.color = Color.white; }
        else { var g = World.Themes[i].grass; g.a *= alpha; Panel(r, g); }
        // khung MenuV2 (frame_map) đè lên thumbnail; thiếu asset viền cyan/vàng
        var frameMap = MenuTex("frame_map");
        if (frameMap != null)
        {
            GUI.color = sel ? new Color(1f, .85f, .35f, alpha)
                            : new Color(1, 1, 1, alpha);
            GUI.DrawTexture(new Rect(r.x - 7, r.y - 7, r.width + 14, r.height + 14),
                frameMap, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
        }
        else
        {
            var frameCol = sel ? GoldSoft : CyanBorder; frameCol.a *= alpha;
            Panel(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), frameCol);
            if (tex != null)
            { GUI.color = new Color(1, 1, 1, alpha); GUI.DrawTexture(r, tex, ScaleMode.ScaleAndCrop); GUI.color = Color.white; }
        }
        if (showName)
        {
            var nr = new Rect(r.x, r.y + r.height - 21, r.width, 21);
            GUI.color = new Color(.03f, .10f, .20f, (sel ? .78f : .58f) * alpha);
            GUI.DrawTexture(nr, texWhite);
            GUI.color = Color.white;
            ShadowText(nr, (sel ? "✓ " : "") + MapName(i),
                St(stSmall, 13), new Color(1, 1, 1, alpha));
        }
        else if (sel)
            ShadowText(new Rect(r.x + r.width - 30, r.y + 1, 28, 24), "✓",
                St(stMid, 18), Yellow);
        return GUI.Button(r, "", stInvisible);
    }

    // ===== Main menu V2 (concept Noel, asset PNG tách lớp) =====
    // Asset ở Resources/Textures/MenuV2, nạp qua HotStore nên background
    // thay được theo theme/sự kiện qua hot-update mà không cần APK mới.
    // Thiếu asset cốt lõi -> fallback DrawMenuOld, không crash.
    readonly Dictionary<string, Texture2D> menuTex = new Dictionary<string, Texture2D>();
    readonly Dictionary<string, float> menuTexRetry = new Dictionary<string, float>();
    Texture2D MenuTex(string n)
    {
        if (string.IsNullOrEmpty(n)) return null;
        if (menuTex.TryGetValue(n, out var t))
        {
            if (t != null) return t;
            // thiếu asset: chỉ thử nạp lại mỗi 5 giây (hot-update tới muộn vẫn
            // tự lên, không quét file/Resources mỗi frame); trong lúc chờ
            // caller fallback vẽ tay như cũ, không crash
            if (menuTexRetry.TryGetValue(n, out var at) && Time.unscaledTime < at)
                return null;
        }
        t = HotStore.LoadTexture("Textures/MenuV2/" + n);
        menuTex[n] = t;
        if (t == null) menuTexRetry[n] = Time.unscaledTime + 5f;
        else menuTexRetry.Remove(n);
        return t;
    }

    // ===== Background menu/lobby ngẫu nhiên =====
    // Vào menu lần đầu chọn ngẫu nhiên 1 trong 6 nền (gần Noel/Tết thì
    // nền mùa đó nặng gấp 3, vẫn ngẫu nhiên). Ở menu/lobby đủ 45-60 giây
    // thì crossfade ~1 giây sang nền ngẫu nhiên khác, không lặp nền hiện
    // tại. Chỉ tính thời gian đang ở menu/lobby: vào trận không đổi nền,
    // quay ra menu không bị đổi ngay vì "nợ" thời gian trong trận.
    // Nạp lười từng nền, chỉ giữ nền hiện tại + nền sắp chuyển lúc fade;
    // nền cũ giải phóng qua HotStore.UnloadTexture. Thiếu file nào bỏ
    // qua nền đó; thiếu hết -> menuBgCur null -> fallback menu/lobby cũ.
    static readonly string[] MenuBgs =
        { "bg_noel", "bg_school", "bg_beach", "bg_city_night", "bg_bamboo", "bg_tet" };
    readonly bool[] menuBgMissing = new bool[MenuBgs.Length];
    int menuBgIdx = -1, menuBgNextIdx = -1; // -1 chưa chọn, -2 không có nền nào
    Texture2D menuBgCur, menuBgNext;
    float menuBgStay, menuBgInterval = 50f, menuBgLastT = -1f, menuBgFadeStart = -1f;
    const float MenuBgFade = 1f;

    int PickMenuBg(int exclude, bool seasonal)
    {
        // trọng số theo mùa cho lần chọn đầu; các lần sau đều nhau
        var now = System.DateTime.Now;
        bool noelSeason = (now.Month == 12 && now.Day >= 15) || (now.Month == 1 && now.Day <= 2);
        bool tetSeason = (now.Month == 1 && now.Day >= 20) || (now.Month == 2 && now.Day <= 20);
        int total = 0;
        var w = new int[MenuBgs.Length];
        for (int i = 0; i < MenuBgs.Length; i++)
        {
            if (i == exclude || menuBgMissing[i]) continue;
            w[i] = 1;
            if (seasonal && ((noelSeason && i == 0) || (tetSeason && i == 5))) w[i] = 3;
            total += w[i];
        }
        if (total == 0) return -1;
        int r = UnityEngine.Random.Range(0, total);
        for (int i = 0; i < MenuBgs.Length; i++)
        { if (r < w[i]) return i; r -= w[i]; }
        return -1;
    }
    Texture2D LoadMenuBg(int i)
    {
        var t = HotStore.LoadTexture("Textures/MenuV2/" + MenuBgs[i]);
        if (t == null) menuBgMissing[i] = true;
        return t;
    }
    // Gọi mỗi lần vẽ menu/lobby. menuBgCur null = không có nền nào dùng được.
    void UpdateMenuBg()
    {
        float now = Time.unscaledTime;
        if (menuBgLastT >= 0)
        {
            float dt = now - menuBgLastT;
            if (dt > 0 && dt < .5f) menuBgStay += dt; // dt lớn = vừa ở màn khác/trận
        }
        menuBgLastT = now;
        if (menuBgIdx == -2) return;
        if (menuBgIdx < 0)
        {
            // chọn lần đầu, thử tới khi có nền nạp được
            for (int tries = 0; tries < MenuBgs.Length; tries++)
            {
                int i = PickMenuBg(-1, true);
                if (i < 0) break;
                var t = LoadMenuBg(i);
                if (t != null)
                {
                    menuBgIdx = i; menuBgCur = t; menuBgStay = 0;
                    menuBgInterval = UnityEngine.Random.Range(45f, 60f);
                    return;
                }
            }
            menuBgIdx = -2; return;
        }
        if (menuBgNext != null)
        {
            if (now - menuBgFadeStart >= MenuBgFade)
            {
                HotStore.UnloadTexture("Textures/MenuV2/" + MenuBgs[menuBgIdx]);
                menuBgIdx = menuBgNextIdx; menuBgCur = menuBgNext;
                menuBgNext = null; menuBgNextIdx = -1; menuBgFadeStart = -1f;
                menuBgStay = 0; menuBgInterval = UnityEngine.Random.Range(45f, 60f);
            }
            return;
        }
        if (menuBgStay >= menuBgInterval)
        {
            for (int tries = 0; tries < MenuBgs.Length; tries++)
            {
                int i = PickMenuBg(menuBgIdx, false);
                if (i < 0) break;
                var t = LoadMenuBg(i);
                if (t != null)
                {
                    menuBgNextIdx = i; menuBgNext = t; menuBgFadeStart = now;
                    return;
                }
            }
            // không còn nền khác dùng được: ở yên nền hiện tại, thử lại sau
            menuBgStay = 0; menuBgInterval = UnityEngine.Random.Range(45f, 60f);
        }
    }
    float MenuBgFadeA => menuBgNext == null ? 0f
        : Mathf.Clamp01((Time.unscaledTime - menuBgFadeStart) / MenuBgFade);
    // nền full màn hình (main menu), crossfade nếu đang chuyển
    void DrawMenuBgFull()
    {
        GUI.DrawTexture(new Rect(0, 0, uiW, UH), menuBgCur, ScaleMode.ScaleAndCrop);
        float a = MenuBgFadeA;
        if (menuBgNext != null && a > 0)
        {
            GUI.color = new Color(1, 1, 1, a);
            GUI.DrawTexture(new Rect(0, 0, uiW, UH), menuBgNext, ScaleMode.ScaleAndCrop);
            GUI.color = Color.white;
        }
    }
    // nền lobby: dải trái/phải/trên, giữa trống cho sân + nhân vật 3D
    void DrawMenuBgStrips(float sideW)
    {
        DrawBgStrips(menuBgCur, sideW, 1f);
        float a = MenuBgFadeA;
        if (menuBgNext != null && a > 0) DrawBgStrips(menuBgNext, sideW, a);
    }
    void DrawBgStrips(Texture2D bg, float sideW, float alpha)
    {
        if (alpha < 1f) GUI.color = new Color(1, 1, 1, alpha);
        GUI.DrawTextureWithTexCoords(new Rect(0, 0, sideW, UH), bg,
            new Rect(0, 0, sideW / uiW, 1));
        GUI.DrawTextureWithTexCoords(new Rect(uiW - sideW, 0, sideW, UH), bg,
            new Rect(1 - sideW / uiW, 0, sideW / uiW, 1));
        GUI.DrawTextureWithTexCoords(new Rect(sideW, 0, uiW - sideW * 2, 96), bg,
            new Rect(sideW / uiW, 1 - 96f / UH, 1 - sideW * 2 / uiW, 96f / UH));
        if (alpha < 1f) GUI.color = Color.white;
    }
    // Nền lobby phủ toàn màn hình như demo: một cảnh thống nhất,
    // hai bên/trên/dưới đậm, giữa mờ dần để sân + nhân vật 3D hòa
    // vào nền (IMGUI vẽ đè cảnh 3D nên không phủ đặc ở giữa),
    // kèm vignette tối nhẹ hai bên — hết cảm giác khung inset.
    void DrawLobbyBgBlend(Texture2D bg)
    {
        if (bg == null) return;
        float scale = Mathf.Max(uiW / bg.width, UH / bg.height);
        float dw = bg.width * scale, dh = bg.height * scale;
        float ox = (uiW - dw) / 2, oy = (UH - dh) / 2;
        const int strips = 64;
        float sw = uiW / strips;
        for (int i = 0; i < strips; i++)
        {
            float x = i * sw, cx = x + sw / 2;
            float d = Mathf.Abs(cx - uiW / 2) / (uiW / 2); // 0 giữa, 1 mép
            float a = Mathf.SmoothStep(.30f, .97f, Mathf.Clamp01((d - .58f) / .28f));
            GUI.color = new Color(1, 1, 1, a);
            GUI.DrawTextureWithTexCoords(new Rect(x, 0, sw + 1, UH), bg,
                new Rect((x - ox) / dw, 1 - (UH - oy) / dh, sw / dw, UH / dh));
            // vignette tối hai bên, mạnh ở mép, tắt dần vào giữa
            GUI.color = new Color(.01f, .04f, .10f, .34f * Mathf.Clamp01((d - .45f) / .55f));
            GUI.DrawTexture(new Rect(x, 0, sw + 1, UH), texWhite);
        }
        // phủ tối mờ hai mép khung sân 3D cho hòa vào nền ảnh
        for (int i = 0; i < 24; i++)
        {
            float t = i / 24f;
            float wdt = uiW * .16f / 24f + 1;
            GUI.color = new Color(.01f, .05f, .12f, .30f * (1 - t));
            GUI.DrawTexture(new Rect(uiW * .20f + i * wdt, 90, wdt, UH - 180), texWhite);
            GUI.DrawTexture(new Rect(uiW * .80f - (i + 1) * wdt, 90, wdt, UH - 180), texWhite);
        }
        GUI.color = Color.white;
        // dải trên (logo) + dưới (thẻ nhân vật): nền đậm dần ra mép
        const int rows = 18;
        for (int i = 0; i < rows; i++)
        {
            float t = i / (float)rows;
            float yTop = t * 150, rh = 150f / rows + 1;
            GUI.color = new Color(1, 1, 1, .82f * (1 - t) * (1 - t));
            GUI.DrawTextureWithTexCoords(new Rect(0, yTop, uiW, rh), bg,
                new Rect(-ox / dw, 1 - (yTop + rh - oy) / dh, uiW / dw, rh / dh));
            float yBot = UH - (i + 1) * (120f / rows);
            GUI.color = new Color(1, 1, 1, .55f * (1 - t) * (1 - t));
            GUI.DrawTextureWithTexCoords(new Rect(0, yBot, uiW, 120f / rows + 1), bg,
                new Rect(-ox / dw, 1 - (yBot + 120f / rows - oy) / dh, uiW / dw, (120f / rows) / dh));
        }
        GUI.color = Color.white;
    }
    // nút ảnh: vẽ texture + vùng bấm; nhãn text thật đè lên nếu có
    bool ImgBtn(Rect r, Texture2D tex, string label = null, int fontSize = 20,
        float labelInset = 0)
    {
        if (tex != null) GUI.DrawTexture(r, tex, ScaleMode.StretchToFill, true);
        if (label != null)
        {
            float ins = labelInset > 0 ? labelInset : Mathf.Clamp(r.width * .08f, 10, 26);
            ShadowText(new Rect(r.x + ins, r.y,
                r.width - ins * 2, r.height), label, St(stBtn, fontSize), Color.white);
        }
        return GUI.Button(r, "", stInvisible);
    }
    void DrawMenu()
    {
        UpdateMenuBg();
        var btnPlay = LangTex("btn_play", "btn_choi");
        if (menuBgCur == null || btnPlay == null) { DrawMenuOld(); return; }
        if (friendsOpen) { DrawFriends(); return; }
        // đồng bộ bạn bè Firebase như menu cũ (8 giây/lần khi đã đăng nhập)
        if (!string.IsNullOrEmpty(firebaseUid) && !friendsBusy &&
            Time.unscaledTime > friendsNext)
        { friendsNext = Time.unscaledTime + 8f; StartCoroutine(SyncFriends()); }

        DrawMenuBgFull();

        // --- nhóm 4 nhân vật giữa menu, trên nền, dưới logo/nút CHƠI ---
        var groupTex = MenuTex("group_characters");
        if (groupTex != null)
        {
            float gw = 460, gh = gw * groupTex.height / groupTex.width;
            float gx = uiW / 2 - gw / 2 - 32, gy = UH - 100 - gh;
            // bóng đổ nhẹ dưới chân
            Pill(new Rect(gx + gw * .08f, gy + gh - 16, gw * .84f, 22),
                new Color(0, 0, 0, .28f));
            GUI.DrawTexture(new Rect(gx, gy, gw, gh), groupTex);
        }

        // --- thanh hồ sơ trái trên: avatar + tên + Lv + XP thật ---
        var bar = new Rect(14, 10, 348, 137);
        var barTex = MenuTex("bar_profile");
        if (barTex != null) GUI.DrawTexture(bar, barTex, ScaleMode.StretchToFill, true);
        else Pill(bar, new Color(.04f, .16f, .34f, .88f));
        // bar_profile nay chỉ còn thanh panel (đã xóa vòng ổ avatar
        // khỏi asset), chỉ giữ khung frame_avatar riêng. Tâm khung ở
        // (68,68) của thanh 348x137; avatar và khung dùng chung tâm
        // này (trước đây avatar ở (57,68) nên lệch trái 11px).
        var avCenter = new Vector2(bar.x + 68, bar.y + 68);
        var av = new Rect(avCenter.x - 52, avCenter.y - 52, 104, 104);
        if (MyAvatarTex != null) DrawCircleAvatar(av, MyAvatarTex);
        else
        {
            // khách chưa đăng nhập: avatar nhân vật đang chọn, cắt tròn
            // vừa khung như avatar Google
            var charAv = selChar >= 0 && selChar <= 7 ? MenuTex("avatar_char" + selChar) : null;
            if (charAv != null) DrawCircleAvatar(av, charAv);
            else
            {
                Circle(av, new Color(.10f, .30f, .58f, .95f));
                ShadowText(av, HeroName(Mathf.Clamp(selChar, 0, Chars.Length - 1)).Substring(0, 1),
                    St(stBig, 34), Color.white);
            }
        }
        // Khung avatar vẽ đè đúng tâm ổ tròn, lớn hơn avatar để vòng
        // khung che mép cắt tròn (lỗ trong của frame_avatar ~68% bề ngang)
        var frameAv = MenuTex("frame_avatar");
        if (frameAv != null)
            GUI.DrawTexture(new Rect(avCenter.x - 70, avCenter.y - 70, 140, 140),
                frameAv, ScaleMode.StretchToFill, true);
        // tên/Lv dịch phải hẳn khỏi mép phải khung (bar.x + 138)
        ShadowText(new Rect(bar.x + 160, bar.y + 24, 176, 36), MyDisplayName(),
            St(stBig, 25, align: TextAnchor.MiddleLeft), Color.white);
        ShadowText(new Rect(bar.x + 160, bar.y + 62, 56, 26), "Lv. " + level,
            St(stMid, 18, align: TextAnchor.MiddleLeft), GoldSoft);
        var xpTrack = new Rect(bar.x + 220, bar.y + 67, 104, 15);
        Pill(new Rect(xpTrack.x - 1.5f, xpTrack.y - 1.5f,
            xpTrack.width + 3, xpTrack.height + 3), CyanBorder);
        Pill(xpTrack, new Color(1, 1, 1, .22f));
        float xf = Mathf.Clamp01(xp / (float)Mathf.Max(1, level * 100));
        if (xf > .03f)
        {
            Pill(new Rect(xpTrack.x, xpTrack.y, xpTrack.width * xf, xpTrack.height), BlueHi);
            Pill(new Rect(xpTrack.x + 3, xpTrack.y + 2,
                Mathf.Max(0, xpTrack.width * xf - 6), 5), new Color(1, 1, 1, .55f));
        }
        ShadowText(new Rect(xpTrack.x, xpTrack.y - 3, xpTrack.width, xpTrack.height + 6),
            xp + "/" + (level * 100) + " XP",
            St(stSmall, 12, align: TextAnchor.MiddleCenter), Color.white);
        if (GUI.Button(bar, "", stInvisible)) screen = Scr.Profile;

        // --- logo giữa trên ---
        var logo = MenuTex("logo_shuttlebreaker");
        if (logo != null)
        {
            float lw = 470, lh = lw * logo.height / logo.width;
            GUI.DrawTexture(new Rect(uiW / 2 - lw / 2, 2, lw, lh), logo);
        }
        else Logo(uiW / 2, 0, .84f);

        // --- cài đặt + âm thanh góc phải trên ---
        var setTex = MenuTex("icon_settings");
        if (setTex != null)
        {
            if (ImgBtn(new Rect(uiW - 132, 12, 58, 58), setTex))
            { settingsFromMatch = false; screen = Scr.Settings; }
        }
        else if (WhiteRoundBtn(new Rect(uiW - 132, 12, 58, 58), "gear"))
        { settingsFromMatch = false; screen = Scr.Settings; }
        var sndTex = MenuTex(soundOn ? "icon_sound" : "icon_sound_off") ?? MenuTex("icon_sound");
        if (sndTex != null)
        {
            var sr = new Rect(uiW - 66, 12, 58, 58);
            bool sndHit = ImgBtn(sr, sndTex);
            if (sndHit)
            {
                soundOn = !soundOn; SavePrefs();
                Toast(soundOn ? LS("Âm thanh: Bật", "Sound: On")
                              : LS("Âm thanh: Tắt", "Sound: Off"));
            }
        }

        DrawMenuFriends();

        // --- nút CHƠI/PLAY lớn giữa dưới, nhấp nhẹ ---
        float pulse = 1f + Mathf.Sin(Time.realtimeSinceStartup * 2.6f) * .015f;
        float pw = 380 * pulse, ph = pw * btnPlay.height / btnPlay.width;
        var playR = new Rect(uiW / 2 - pw / 2, UH - ph - 18, pw, ph);
        if (ImgBtn(playR, btnPlay)) { OpenOnline(); NetCreateRoom(); return; } // lobby hợp nhất: vào phòng luôn

        // --- cộng đồng góc trái dưới (nhân vật/map chọn trong lobby) ---
        var comTex = MenuTex("btn_community");
        var comR = new Rect(18, UH - 80, 216, 76);
        bool comHit;
        if (comTex != null)
        {
            // icon người đã vẽ sẵn bên trái nút: chữ dịch phải, không đè icon
            GUI.DrawTexture(comR, comTex, ScaleMode.StretchToFill, true);
            ShadowText(new Rect(comR.x + 56, comR.y, comR.width - 68, comR.height),
                L("CỘNG ĐỒNG", "COMMUNITY"), St(stBtn, 18), Color.white);
            comHit = GUI.Button(comR, "", stInvisible);
        }
        else comHit = MenuV2Btn(comR, L("CỘNG ĐỒNG", "COMMUNITY"), false, 18);
        if (comHit) friendsOpen = true;
        int badge = requests.Count + invites.Count;
        if (badge > 0)
        {
            Circle(new Rect(comR.xMax - 16, comR.y - 6, 30, 30), new Color(.92f, .22f, .18f));
            ShadowText(new Rect(comR.xMax - 16, comR.y - 6, 30, 30),
                badge.ToString(), St(stSmall, 15), Color.white);
        }

        ShadowText(new Rect(uiW - 130, UH - 26, 118, 20),
            "v" + (string.IsNullOrEmpty(Application.version)
                ? HotStore.AppVersionName : Application.version),
            St(stSmall, 13, align: TextAnchor.MiddleRight), new Color(1, 1, 1, .75f));

    }

    // Cột bạn bè bên phải: panel không chữ + tiêu đề text thật.
    // Firebase hiện chỉ lưu tên bạn (chưa có presence) nên không bịa
    // trạng thái "đang online"; nút Mời gọi Invite() như bảng bạn bè cũ.
    void DrawMenuFriends()
    {
        float pw = 286, px = uiW - pw - 14, py = 80, ph = 392;
        var panel = MenuTex("panel_friends_notext");
        if (panel != null) GUI.DrawTexture(new Rect(px, py, pw, ph), panel, ScaleMode.StretchToFill, true);
        else Panel(new Rect(px, py, pw, ph), new Color(.04f, .16f, .34f, .88f));
        ShadowText(new Rect(px, py + 14, pw, 34), L("BẠN BÈ", "FRIENDS"),
            St(stBig, 23), Color.white);
        float y = py + 58;
        if (string.IsNullOrEmpty(firebaseUid))
        {
            ShadowText(new Rect(px + 18, y + 60, pw - 36, 64),
                L("Đăng nhập Google\nđể kết bạn và mời chơi", "Sign in with Google\nto add friends and invite"),
                St(stMid, 16), new Color(1, 1, 1, .92f));
            if (MenuV2Btn(new Rect(px + 43, y + 140, pw - 86, 52),
                    L("ĐĂNG NHẬP", "SIGN IN"), true, 20))
                BeginGoogleLogin();
            return;
        }
        var inviteTex = MenuTex("btn_invite");
        int shown = 0;
        // lời mời vào phòng + lời mời kết bạn ưu tiên trước danh sách bạn
        foreach (var f in invites)
        {
            if (shown >= 5) break;
            if (DrawMenuFriendRow(px, y, pw, string.Format(L("{0} rủ chơi", "{0} invites you"), DisplayPlayerName(f.name)),
                    L("VÀO", "JOIN"), inviteTex))
            {
                OpenOnline(); netJoinCode = f.room; NetJoinRoom();
                invites.Remove(f);
                StartCoroutine(Db("DELETE", "invites/" + firebaseUid + "/" + f.uid, null));
                return;
            }
            y += 64; shown++;
        }
        foreach (var f in requests)
        {
            if (shown >= 5) break;
            if (DrawMenuFriendRow(px, y, pw, string.Format(L("{0} muốn kết bạn", "{0} wants to be friends"), DisplayPlayerName(f.name)),
                    L("ĐỒNG Ý", "ACCEPT"), inviteTex))
            { StartCoroutine(Accept(f)); return; }
            y += 64; shown++;
        }
        foreach (var f in friends)
        {
            if (shown >= 5) break;
            if (DrawMenuFriendRow(px, y, pw, DisplayPlayerName(f.name), L("Mời", "Invite"), inviteTex))
            { Invite(f); return; }
            y += 64; shown++;
        }
        if (shown == 0)
        {
            ShadowText(new Rect(px + 18, y + 50, pw - 36, 60),
                friendsBusy ? L("Đang tải...", "Loading...")
                            : L("Chưa có bạn bè nào", "No friends yet"),
                St(stMid, 16), new Color(1, 1, 1, .92f));
            if (!friendsBusy && MenuV2Btn(new Rect(px + 43, y + 120, pw - 86, 50),
                    L("KẾT BẠN", "ADD FRIEND"), true, 19))
                friendsOpen = true;
        }
        else if (friends.Count + requests.Count + invites.Count > 5)
        {
            if (GhostBtn(new Rect(px + 63, py + ph - 52, pw - 126, 40),
                    L("Xem tất cả", "See all"), St(stBtnSmall, 16)))
                friendsOpen = true;
        }
    }
    bool DrawMenuFriendRow(float px, float y, float pw, string name, string btn, Texture2D inviteTex,
        bool glassRow = false)
    {
        if (glassRow) // hàng bạn bè pill kính như demo lobby
            GlassPill(new Rect(px + 10, y + 2, pw - 20, 52),
                new Color(.03f, .12f, .26f, .85f), CyanBorder);
        var av = new Rect(px + 16, y + 6, 46, 46);
        Circle(av, new Color(.16f, .42f, .78f, .95f));
        string ini = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
        ShadowText(av, ini, St(stMid, 20), Color.white);
        var frameAv = MenuTex("frame_avatar");
        if (frameAv != null) GUI.DrawTexture(new Rect(av.x - 3, av.y - 3, av.width + 6, av.height + 6), frameAv);
        ShadowText(new Rect(px + 70, y, pw - 178, 58), name,
            St(stMid, 16, align: TextAnchor.MiddleLeft), Color.white);
        var br = new Rect(px + pw - 100, y + 9, 88, 40);
        if (inviteTex != null) return ImgBtn(br, inviteTex, btn, 15);
        return BlueBtn(br, btn, St(stBtnSmall, 15));
    }

    void DrawMenuMapPicker()
    {
        float tw = 150, th = 62, tx = uiW - tw - 18, ty = UH - th - 34;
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
            ShadowText(new Rect(tx + tw - 34, ty + 2, 30, 24), "▾", St(stMid, 20), Yellow);
        }
        else
        {
            for (int i = 0; i < 5; i++)
            {
                float p = Mathf.Clamp01((mapPickerT - i * .07f) / .72f);
                float e = 1f - Mathf.Pow(1f - p, 3f);
                float sc = .82f + .18f * e;
                float cx = tx + tw / 2f + 26f * (1f - e);
                float cy = Mathf.Lerp(ty + th / 2f, ty - i * (th + 9) + th / 2f, e);
                var r = new Rect(cx - tw * sc / 2f, cy - th * sc / 2f, tw * sc, th * sc);
                bool clicked = MapThumbBtn(r, i, true, .15f + .85f * e);
                if (clicked && mapPickerOpen && mapPickerT > .3f)
                {
                    if (i != selMap) SelectMap(i);
                    mapPickerOpen = false;
                }
            }
        }
    }

    void DrawMenuOld()
    {
        if (DrawFriends()) return;
        // Menu như ảnh anh gửi: profile pill trái, logo graffiti sạch ở giữa
        // (không khung cam, không chữ chồng), gear phải, không nút Cập nhật;
        // hai nhân vật đứng trên sân, CHƠI cam lớn (nhân vật/map chọn trong lobby).
        TopBar(false);
        // logo ShuttleBreaker anh gửi (đã tách nền trong suốt)
        Logo(uiW / 2, 0, .84f);
        float bw = 420, by = UH - 104;
        if (PlayBtn(new Rect(uiW / 2 - bw / 2, by, bw, 78), L("CHƠI", "PLAY")))
        { OpenOnline(); NetCreateRoom(); }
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
        Text(new Rect(px + 20, 88, pw - 120, 40), HeroName(selChar), nameSt, new Color(1f, .42f, 0f));
        Circle(new Rect(px + pw - 76, 86, 52, 52), Chars[selChar].col);
        ShadowText(new Rect(px + pw - 76, 86, 52, 52), CharNumOrIcon(selChar), stMid, Color.white);
        Text(new Rect(px + 20, 128, pw - 40, 28), HeroClass(selChar),
            St(stSmall, 15, align: TextAnchor.MiddleLeft), Muted);
        Text(new Rect(px + 20, 150, pw - 40, 24), HeroPassive(selChar),
            St(stSmall, 13, align: TextAnchor.MiddleLeft), OrangeDark);
        Text(new Rect(px + 20, 172, pw - 40, 24), HeroUltimate(selChar),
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
        int nChips = Chars.Length; // 8 gốc + nhân vật dữ liệu hot
        float chipW = (pw - 40 - (nChips - 1) * 6) / nChips;
        for (int i = 0; i < nChips; i++)
        {
            var r = new Rect(px + 20 + i * (chipW + 6), 322, chipW, 46);
            if (Chip(r, CharNumOrIcon(i), i == selChar, stBtn))
            { selChar = i; SavePrefs(); BuildShowcase(); }
            Text(new Rect(r.x - 6, r.y + 47, r.width + 12, 20), HeroName(i),
                St(stSmall, nChips > 4 ? 10 : 12), Muted);
        }
        Text(new Rect(px + 20, 398, 190, 28), L("Tủ đồ", "Wardrobe"),
            St(stMid, 17, align: TextAnchor.MiddleLeft), Navy);
        for (int i = 0; i < 3; i++)
        {
            float ow = (pw - 64) / 4f * .78f;
            var r = new Rect(px + 20 + i * (ow + 7), 428, ow, 40);
            if (Chip(r, OutfitName(i), i == selOutfit, St(stSmall, 14)))
            { selOutfit = i; SavePrefs(); BuildShowcase(); }
        }
        Text(new Rect(px + pw - 112, 398, 92, 28), L("Mẫu cầu", "Shuttle"),
            St(stMid, 17, align: TextAnchor.MiddleLeft), Navy);
        if (Chip(new Rect(px + pw - 112, 428, 92, 40), ShuttleName(selShuttle) + " ›",
                false, St(stSmall, 14)))
        {
            selShuttle = (selShuttle + 1) % ShuttleNames.Length; SavePrefs();
            Destroy(shuttleGo); shuttleGo = World.BuildShuttle(selShuttle);
            Toast(LS1("{0}", "{0}", ShuttleNameAt(selShuttle, 0), ShuttleNameAt(selShuttle, 1), ShuttleNameAt(selShuttle, 2), ShuttleNameAt(selShuttle, 3)));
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
        string[] modeSub = { L("một đấu một", "one on one"), L("đồng đội máy", "with bot mate"),
                             L("tạo hoặc vào phòng", "create or join") };
        for (int i = 0; i < 2; i++)
        {
            var r = new Rect(px + 24 + i * 312, 160, 300, 64);
            if (Chip(r, "", i == selMode)) { selMode = i; SavePrefs(); }
            Text(new Rect(r.x, r.y + 6, r.width, 32), ModeName(i),
                St(stMid, 17), i == selMode ? OrangeDark : new Color(.09f, .31f, .49f));
            Text(new Rect(r.x, r.y + 36, r.width, 24), modeSub[i],
                St(stSmall, 13), Muted);
        }
        // map đã chọn ở menu ngoài, trong thiết lập không chọn lại nữa
        Text(new Rect(px + 24, 232, pw - 48, 24),
            L("Bản đồ: ", "Map: ") + MapName(selMap) +
            L(" · Gió theo map · Chạm: ", " · Map wind · Touch: ") + TouchModeName(touchMode) +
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
            if (Chip(r, DiffName(i), i == selDiff)) { selDiff = i; SavePrefs(); }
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
        if (Chip(new Rect(px + 204, 409, 110, 42), "BO" + bestOf + " ›", bestOf == 3))
        { bestOf = bestOf == 1 ? 3 : 1; SavePrefs(); }
        if (GhostBtn(new Rect(px + 24, 404, 170, 52), "‹ " + L("Quay lại", "Back")))
            screen = Scr.Menu;
        if (OrangeBtn(new Rect(px + 324, 404, pw - 348, 52), L("BẮT ĐẦU", "START"),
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
        if (Chip(r, val ? L("BẬT", "ON") : L("TẮT", "OFF"), val)) return !val;
        return val;
    }
    float SliderRow(float x, float y, float w, string label, float val,
        float labelW = 190, string valueText = null, bool dark = false)
    {
        var sliderTex = dark ? MenuTex("slider_track") : null;
        if (dark)
            ShadowText(new Rect(x, y, labelW, 38), label,
                St(stMid, 16, align: TextAnchor.MiddleLeft), CyanLight);
        else
            Text(new Rect(x, y, labelW, 38), label,
                St(stMid, 17, align: TextAnchor.MiddleLeft), Ink);
        var track = new Rect(x + labelW + 6, y + 13, w - labelW - 68, 12);
        if (sliderTex != null)
        {
            GUI.DrawTexture(new Rect(track.x, y + 6, track.width, 26),
                sliderTex, ScaleMode.StretchToFill, true);
            var fillTex = MenuTex("slider_fill");
            if (fillTex != null && val > .01f)
                GUI.DrawTextureWithTexCoords(
                    new Rect(track.x, y + 6, track.width * val, 26), fillTex,
                    new Rect(0, 0, val, 1));
        }
        else
        {
            Pill(track, dark ? new Color(1, 1, 1, .22f) : new Color(.86f, .92f, .96f));
            if (val > .01f)
                Pill(new Rect(track.x, track.y, track.width * val, track.height),
                    dark ? BlueHi : OrangeHi);
        }
        float kx = track.x + track.width * val;
        var knobTex = dark ? MenuTex("slider_knob") : null;
        if (knobTex != null)
            GUI.DrawTexture(new Rect(kx - 15, y + 4, 30, 30), knobTex);
        else
        {
            Circle(new Rect(kx - 13, y + 6, 26, 26), dark ? CyanBorder : OrangeDark);
            Circle(new Rect(kx - 10, y + 9, 20, 20), Color.white);
        }
        if (dark)
            ShadowText(new Rect(x + w - 58, y, 58, 38),
                valueText ?? (Mathf.RoundToInt(val * 100) + "%"),
                St(stMid, 16, align: TextAnchor.MiddleRight), GoldSoft);
        else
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
        if (!btnEditSnap) CaptureBtnSnap(); // mở trang: chụp cấu hình đang lưu
        DrawPanelBackdrop(!settingsFromMatch);
        // tiêu đề nép trái, chừa góc phải trên cho 3 nút Mặc định / Lưu / XONG
        ShadowText(new Rect(18, 14, uiW - 510, 42),
            L("Chạm chọn nút rồi kéo riêng từng nút", "Tap a button, drag it on its own"),
            St(stBig, 27, align: TextAnchor.MiddleLeft), Color.white);
        if (btnSel >= 0)
            ShadowText(new Rect(18, 56, uiW - 510, 34),
                L("Đang chỉnh: ", "Editing: ") + BtnName(btnSel),
                St(stMid, 17, align: TextAnchor.MiddleLeft), GoldSoft);
        // ---- nhận kéo TRƯỚC khi vẽ nút (khỏi nút tự nhận click) ----
        var e = Event.current;
        if (e.type == EventType.MouseDown && e.mousePosition.y > 96 &&
            !(e.mousePosition.x < 426 && e.mousePosition.y > 100 && e.mousePosition.y < 412))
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
        { btnDragStart = Vector2.zero; btnDragIdx = -1; e.Use(); } // thả tay chưa lưu: chỉ bấm Lưu mới ghi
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
                BtnName(btnSel), St(stMid, 18), Yellow);
        }
        // ---- panel trái: cỡ/vị trí cả cụm + cỡ riêng + trong suốt ----
        // Ba slider Cỡ nút / trái-phải / cao-thấp dồn hết vào trang
        // sửa nút này, tab Điều khiển không còn giữ chúng nữa.
        MenuV2Panel(new Rect(18, 100, 392, 300), "buttons");
        float nv = SliderCtrl(34, 138, 360, L("Cỡ nút", "Button size"), btnScale, 142,
            Mathf.RoundToInt((.75f + btnScale * .55f) * 100) + "%");
        if (Mathf.Abs(nv - btnScale) > .001f) { btnScale = nv; prefsDirty = true; }
        nv = SliderCtrl(34, 182, 360, L("Nút trái ↔ phải", "Buttons X"), btnOffX, 142,
            btnOffX < .34f ? L("Trái", "Left") : btnOffX > .66f ? L("Phải", "Right") : L("Giữa", "Mid"));
        if (Mathf.Abs(nv - btnOffX) > .001f) { btnOffX = nv; prefsDirty = true; }
        nv = SliderCtrl(34, 226, 360, L("Nút cao ↕ thấp", "Buttons Y"), btnOffY, 142,
            btnOffY < .34f ? L("Cao", "Up") : btnOffY > .66f ? L("Thấp", "Down") : L("Giữa", "Mid"));
        if (Mathf.Abs(nv - btnOffY) > .001f) { btnOffY = nv; prefsDirty = true; }
        if (btnSel >= 0)
        {
            nv = SliderCtrl(34, 270, 360,
                L("Cỡ ", "Size ") + BtnName(btnSel),
                btnPerSz[btnSel], 142,
                Mathf.RoundToInt((.6f + btnPerSz[btnSel] * .8f) * 100) + "%");
            if (Mathf.Abs(nv - btnPerSz[btnSel]) > .001f) { btnPerSz[btnSel] = nv; prefsDirty = true; }
        }
        else
            ShadowText(new Rect(34, 270, 360, 40),
                L("Chạm 1 nút để chỉnh cỡ riêng", "Tap a button for its own size"),
                St(stMid, 15, align: TextAnchor.MiddleLeft), CyanLight);
        float transp = Mathf.Clamp01((1f - btnAlpha) / .75f);
        nv = SliderCtrl(34, 314, 360, L("Độ trong suốt nút", "Button transparency"), transp, 142,
            Mathf.RoundToInt(transp * 75f) + "%");
        if (Mathf.Abs(nv - transp) > .001f) { btnAlpha = 1f - nv * .75f; prefsDirty = true; }
        ShadowText(new Rect(34, 358, 360, 34),
            L("Kéo nút ở vùng trống bên phải", "Drag buttons in the open area"),
            St(stMid, 14, align: TextAnchor.MiddleLeft), CyanLight);
        // ---- 3 nút góc phải trên: Mặc định / Lưu / XONG ----
        float bw = 148, bh = 44, bx = uiW - 18 - bw * 3 - 20;
        if (MenuV2Btn(new Rect(bx, 14, bw, bh), L("Mặc định", "Reset"), false, 17))
        {
            // đặt lại TẤT CẢ về mặc định (vẫn là bản nháp, bấm Lưu mới áp dụng)
            btnScale = btnOffX = btnOffY = .5f; btnAlpha = 1f; btnSel = -1;
            for (int i = 0; i < 5; i++) { btnPerX[i] = 0; btnPerY[i] = 0; btnPerSz[i] = .5f; }
            Toast(LS("Đã đặt lại mặc định — bấm Lưu để áp dụng", "Reset — tap Save to apply"));
        }
        // Lưu: chưa lưu = vàng/cam (btn_mode_selected như 2 VS 2),
        // đã lưu = xanh (btn_mode_normal như 1 VS 1), không dấu chấm.
        bool saveDirty = BtnEditDirty();
        var saveRect = new Rect(bx + bw + 10, 14, bw, bh);
        var saveTex = MenuTex(saveDirty ? "btn_mode_selected" : "btn_mode_normal");
        bool saveHit = saveTex != null
            ? ImgBtn(saveRect, saveTex, L("Lưu", "Save"), 19)
            : MenuV2Btn(saveRect, L("Lưu", "Save"), saveDirty, 19);
        if (saveHit)
        {
            CaptureBtnSnap(); // cấu hình mới thành mốc đã lưu
            prefsDirty = false;
            SavePrefs();
            Toast(LS("Đã lưu tùy chỉnh nút", "Button layout saved"));
        }
        if (MenuV2Btn(new Rect(bx + (bw + 10) * 2, 14, bw, bh), L("XONG", "DONE"), false, 19))
        {
            RestoreBtnSnap(); // chưa bấm Lưu thì mọi kéo/chỉnh đều bỏ
            prefsDirty = false;
            btnEditSnap = false; btnSel = -1; btnDragStart = Vector2.zero; btnDragIdx = -1;
            btnEdit = false;
        }
    }

    // ===== Panel cài đặt V2: controls PNG đã duyệt =====
    // Vẽ texture 9-slice thủ công để panel dọc kéo rộng không méo viền/góc.
    void DrawTex9(Rect r, Texture2D tex, float bl, float br, float bt, float bb)
    {
        float[] xs = { r.x, r.x + bl, r.xMax - br, r.xMax };
        float[] ys = { r.y, r.y + bt, r.yMax - bb, r.yMax };
        float[] us = { 0f, bl / r.width, 1f - br / r.width, 1f };
        // biên UV theo tỉ lệ texture gốc: dùng cùng tỉ lệ biên của rect đích
        us[1] = .11f; us[2] = .89f;
        float[] vs = { 1f, .89f, .08f, 0f }; // v gốc ở dưới
        for (int j = 0; j < 3; j++)
            for (int i = 0; i < 3; i++)
                GUI.DrawTextureWithTexCoords(
                    new Rect(xs[i], ys[j], xs[i + 1] - xs[i], ys[j + 1] - ys[j]), tex,
                    new Rect(us[i], vs[j + 1], us[i + 1] - us[i], vs[j] - vs[j + 1]));
    }
    bool CtrlBtn(Rect r, string label, string tex, string pressedTex, int font = 17)
    {
        var e = Event.current;
        bool down = Input.GetMouseButton(0) && r.Contains(e.mousePosition);
        var t = MenuTex(down && pressedTex != null ? pressedTex : tex) ?? MenuTex(tex);
        if (t != null) GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true);
        else Pill(r, BlueDark);
        if (label != null) ShadowText(new Rect(r.x + 14, r.y, r.width - 28, r.height), label, St(stBtnSmall, font), Color.white);
        return GUI.Button(r, "", stInvisible);
    }
    bool SmallCtrlBtn(Rect r, string label, bool sel, int font = 15)
    {
        var t = MenuTex(sel ? "btn_small_selected" : "btn_small");
        if (t != null) GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true);
        else Pill(r, sel ? Orange : BlueDark);
        ShadowText(new Rect(r.x + 10, r.y, r.width - 20, r.height), label, St(stSmall, font), sel ? GoldSoft : Color.white);
        return GUI.Button(r, "", stInvisible);
    }
    // Hàng công tắc: icon (nếu có) + nhãn + toggle PNG bên phải. Trả giá trị mới.
    bool ToggleCtrl(float x, float y, float w, string label, string icon, bool val)
    {
        float lx = x;
        if (icon != null)
        {
            var it = MenuTex(icon);
            if (it != null) GUI.DrawTexture(new Rect(x, y + 1, 38, 38), it);
            lx = x + 48;
        }
        ShadowText(new Rect(lx, y, w - (lx - x) - 96, 40), label,
            St(stMid, 17, align: TextAnchor.MiddleLeft), Color.white);
        var r = new Rect(x + w - 84, y + 2, 84, 36);
        var t = MenuTex(val ? "toggle_on" : "toggle_off");
        if (t != null) GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true);
        else Pill(r, val ? Blue : Muted);
        if (GUI.Button(r, "", stInvisible)) return !val;
        return val;
    }
    bool CheckCtrl(float x, float y, float w, string label, bool val)
    {
        ShadowText(new Rect(x, y, w - 56, 40), label,
            St(stMid, 17, align: TextAnchor.MiddleLeft), Color.white);
        var r = new Rect(x + w - 44, y - 1, 42, 42);
        var t = MenuTex(val ? "checkbox_on" : "checkbox_off");
        if (t != null) GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true);
        else Pill(r, val ? Orange : Muted);
        if (GUI.Button(r, "", stInvisible)) return !val;
        return val;
    }
    // Thanh kéo PNG: nhãn trái, rãnh + phần chạy + núm vàng, % bên phải.
    float SliderCtrl(float x, float y, float w, string label, float val,
        float labelW = 190, string valueText = null)
    {
        ShadowText(new Rect(x, y, labelW, 40), label,
            St(stMid, 17, align: TextAnchor.MiddleLeft), Color.white);
        // chừa 18px sau nhãn để núm ở đầu rãnh không đè chữ
        var track = new Rect(x + labelW + 18, y + 9, w - labelW - 90, 22);
        // Nền tối + viền cyan dưới rãnh bán trong suốt: sân phía sau
        // không còn xuyên qua, rãnh/phần chạy/num tách rõ khỏi panel.
        Pill(new Rect(track.x - 2, track.y - 2, track.width + 4, track.height + 4),
            new Color(.25f, .80f, 1f, .55f));
        Pill(track, new Color(.01f, .05f, .13f, .98f));
        var tt = MenuTex("slider_track");
        if (tt != null) GUI.DrawTexture(track, tt, ScaleMode.StretchToFill, true);
        if (val > .01f)
        {
            var ft = MenuTex("slider_fill");
            var fr = new Rect(track.x, track.y, track.width * val, track.height);
            if (ft != null) GUI.DrawTextureWithTexCoords(fr, ft, new Rect(0, 0, val, 1));
            // lớp sáng cyan phủ phần đã chạy để đọc vị trí ngay cả khi
            // texture fill bị nền tối làm chìm
            Pill(new Rect(fr.x + 3, fr.y + 6, Mathf.Max(0f, fr.width - 6), 10),
                new Color(.20f, .85f, 1f, .48f));
        }
        float kx = track.x + track.width * val;
        Circle(new Rect(kx - 19, y + 1, 38, 38), new Color(.01f, .05f, .13f, .92f));
        var kt = MenuTex("slider_knob");
        if (kt != null) GUI.DrawTexture(new Rect(kx - 18, y + 2, 36, 36), kt);
        else Circle(new Rect(kx - 14, y + 6, 28, 28), Yellow);
        // giá trị nằm trong pill tối riêng, không lẫn với viền panel
        GlassPill(new Rect(x + w - 66, y + 5, 66, 30),
            new Color(.01f, .06f, .15f, .92f), new Color(.25f, .80f, 1f, .45f));
        ShadowText(new Rect(x + w - 62, y, 58, 40),
            valueText ?? (Mathf.RoundToInt(val * 100) + "%"),
            St(stMid, 16, align: TextAnchor.MiddleRight), GoldSoft);
        var hit = new Rect(track.x - 14, y, track.width + 28, 40);
        var e = Event.current;
        if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) &&
            hit.Contains(e.mousePosition))
        {
            val = Mathf.Clamp01((e.mousePosition.x - track.x) / track.width);
            e.Use();
        }
        return val;
    }

    void DrawSettings()
    {
        var panelTex = MenuTex("panel_settings");
        var togTex = MenuTex("toggle_on");
        if (panelTex == null || togTex == null) { DrawSettingsOld(); return; }
        // mở từ menu: nền background menu; trong trận: sân map phủ mờ
        DrawPanelBackdrop(!settingsFromMatch);
        float pw = Mathf.Min(700f, uiW - 24), px = uiW / 2 - pw / 2;
        var pr = new Rect(px, 10, pw, UH - 20);
        MenuV2Panel(pr);
        ShadowText(new Rect(px + 70, 22, pw - 140, 44), L("CÀI ĐẶT", "SETTINGS"),
            St(stBig, 28), CyanLight);
        // nút quay lại góc phải trên
        var backTex = MenuTex("icon_back");
        bool closeHit = backTex != null
            ? ImgBtn(new Rect(px + pw - 62, 16, 48, 48), backTex)
            : GUI.Button(new Rect(px + pw - 62, 16, 48, 48), "‹", stBtn);
        string[] tabs = { L("Điều khiển", "Controls"), L("Âm thanh & chung", "Sound & general"),
            L("Hình ảnh", "Display") };
        float cw = Mathf.Min(560f, pw - 96), x = uiW / 2 - cw / 2;
        float tw = (cw - 16) / 3f;
        for (int i = 0; i < 3; i++)
            if (SmallCtrlBtn(new Rect(x + i * (tw + 8), 74, tw, 40), tabs[i], setTab == i, 15))
                setTab = i;
        bool v; float nv;
        float y = 130;
        const float row = 46;
        if (setTab == 0)
        {
            ShadowText(new Rect(x, y, 200, 40), L("Chế độ chạm", "Touch mode"),
                St(stMid, 17, align: TextAnchor.MiddleLeft), Color.white);
            if (SmallCtrlBtn(new Rect(x + cw - 230, y + 1, 230, 38), TouchModeName(touchMode), true, 15))
            {
                touchMode = (touchMode + 1) % 2; showButtons = touchMode == 0; swipeMode = !showButtons; SavePrefs();
                Toast(touchMode == 0 ? LS("Cổ điển: chỉ nút, tắt vuốt chạm", "Classic: buttons only, swipe off") : LS("Vuốt chạm: chạm tâng · giữ tâng cao · vuốt lên đá · xuống cứu/đập · cong xoáy · ngang dash · nút HERO riêng", "Swipe: tap juggle · hold high toss · swipe up kick · down rescue/slam · curve spin · side dash · separate HERO button"));
            }
            y += row;
            v = ToggleCtrl(x, y, cw, L("Hiện nút đá / skill", "Show kick buttons"), null, showButtons);
            if (v != showButtons) { showButtons = v; touchMode = v ? 0 : 1; swipeMode = !showButtons; SavePrefs(); Toast(showButtons ? LS("Bật nút: tắt vuốt chạm", "Buttons on: swipe off") : LS("Tắt nút: vuốt chạm một ngón + nút HERO", "Buttons off: one-finger swipe + HERO button")); }
            y += row;
            // Cỡ nút / trái-phải / cao-thấp nằm trong trang sửa nút,
            // tab này chỉ còn lối vào để gọn.
            if (CtrlBtn(new Rect(x + cw / 2 - 150, y, 300, 44),
                    L("Tùy chỉnh nút", "Drag each button"), "btn_primary", "btn_primary_pressed", 17))
                btnEdit = true;
            y += row;
            v = ToggleCtrl(x, y, cw, L("Hiện gợi ý trong trận", "Show match hints"), null, ShowHints());
            if (v != ShowHints())
            { PlayerPrefs.SetInt("showHints", v ? 1 : 0); PlayerPrefs.Save(); }
        }
        else if (setTab == 1)
        {
            v = ToggleCtrl(x, y, cw, L("Hiệu ứng âm thanh", "Sound effects"),
                soundOn ? "icon_sound" : "icon_sound_off", soundOn);
            if (v != soundOn) { soundOn = v; SavePrefs(); }
            y += row;
            nv = SliderCtrl(x, y, cw, L("Âm lượng hiệu ứng", "SFX volume"), sfxVol, 190);
            if (Mathf.Abs(nv - sfxVol) > .001f) { sfxVol = nv; soundOn = sfxVol > .01f; prefsDirty = true; }
            y += row;
            v = ToggleCtrl(x, y, cw, L("Nhạc nền", "Music"),
                musicOn ? "icon_music" : "icon_music_off", musicOn);
            if (v != musicOn) { musicOn = v; SavePrefs(); }
            y += row;
            nv = SliderCtrl(x, y, cw, L("Âm lượng nhạc", "Music volume"), musicVol, 190);
            if (Mathf.Abs(nv - musicVol) > .001f) { musicVol = nv; musicOn = musicVol > .01f; prefsDirty = true; }
            y += row;
            v = ToggleCtrl(x, y, cw, L("Rung khi ghi điểm", "Vibrate on point"), null, vibrateOn);
            if (v != vibrateOn) { vibrateOn = v; SavePrefs();
#if UNITY_ANDROID || UNITY_IOS
                if (v) Handheld.Vibrate();
#endif
            }
            y += row;
            v = CheckCtrl(x, y, cw, L("Xem lại điểm (replay)", "Point replay"), replayOn);
            if (v != replayOn) { replayOn = v; SavePrefs(); }
            y += row;
            ShadowText(new Rect(x, y, 170, 40), L("Ngôn ngữ", "Language"),
                St(stMid, 17, align: TextAnchor.MiddleLeft), Color.white);
            string[] lgs = { "Việt", "EN", "中文", "日本語" };
            for (int g = 0; g < 4; g++)
                if (SmallCtrlBtn(new Rect(x + cw - 248 + g * 62, y + 1, 58, 38), lgs[g], lang == g, 12))
                    SetLang(g);
        }
        else
        {
            ShadowText(new Rect(x, y, cw, 32), L("Góc nhìn camera", "Camera view"),
                St(stMid, 17, align: TextAnchor.MiddleLeft), CyanLight);
            y += 36;
            float chipW = (cw - 8) / 2f;
            for (int i = 0; i < 4; i++)
            {
                var r = new Rect(x + (i % 2) * (chipW + 8), y + (i / 2) * 44, chipW, 38);
                string nm = CamViewName(i);
                if (SmallCtrlBtn(r, nm, camView == i, 15))
                { SetCamView(i); Toast(LS1("Góc nhìn: {0}", "Camera: {0}", CamViewNameAt(i, 0), CamViewNameAt(i, 1), CamViewNameAt(i, 2), CamViewNameAt(i, 3))); }
            }
            y += 96;
            nv = SliderCtrl(x, y, cw, L("Độ cao", "Height"), camHeight, 170,
                camHeight < .34f ? L("Thấp", "Low") : camHeight > .66f ? L("Cao", "High") : L("Vừa", "Mid"));
            if (Mathf.Abs(nv - camHeight) > .001f) { camHeight = nv; prefsDirty = true; }
            y += row;
            nv = SliderCtrl(x, y, cw, L("Khoảng cách", "Distance"), camDist, 170,
                camDist < .34f ? L("Gần", "Near") : camDist > .66f ? L("Xa", "Far") : L("Vừa", "Mid"));
            if (Mathf.Abs(nv - camDist) > .001f) { camDist = nv; prefsDirty = true; }
            y += row;
            ShadowText(new Rect(x, y, 170, 40), L("Đồ họa", "Graphics"),
                St(stMid, 17, align: TextAnchor.MiddleLeft), Color.white);
            string[] qn = { L("Thấp", "Low"), L("Vừa", "Med"), L("Cao", "High") };
            float qw = (cw - 176 - 16) / 3f;
            for (int i = 0; i < 3; i++)
                if (SmallCtrlBtn(new Rect(x + 176 + i * (qw + 8), y + 1, qw, 38), qn[i], quality == i, 15))
                { quality = i; SavePrefs(); ApplyQuality(); }
        }
        // ---- hàng nút dưới ----
        y = UH - 104;
        if (CtrlBtn(new Rect(px + 36, y, 200, 48), L("Cập nhật dữ liệu", "Update data"),
                "btn_secondary", "btn_secondary_pressed", 16))
            CheckHotUpdate(true);
        bool doneHit = CtrlBtn(new Rect(px + pw / 2 - 95, y, 190, 48), L("XONG", "DONE"),
            "btn_primary", "btn_primary_pressed", 20);
        if (CtrlBtn(new Rect(px + pw - 236, y, 200, 48), L("Kiểm tra APK mới", "Check APK"),
                "btn_secondary", "btn_secondary_pressed", 16))
            CheckGithubUpdate();
        if (doneHit || closeHit)
        {
            screen = settingsFromMatch ? Scr.Match : Scr.Menu;
            if (settingsFromMatch) paused = true;
            settingsFromMatch = false;
        }
        if (!hotStatus.Contains("bị chặn"))
            ShadowText(new Rect(px + 30, y + 52, pw - 60, 22),
                hotStatus == "" ? L("Dữ liệu: gốc trong APK", "Data: bundled") : hotStatus,
                St(stSmall, 13), new Color(1, 1, 1, .8f));
        ShadowText(new Rect(px, y + 72, pw, 22),
            "Shuttlebreaker v" + (string.IsNullOrEmpty(Application.version) ? HotStore.AppVersionName : Application.version),
            St(stSmall, 13), new Color(1, 1, 1, .6f));
    }

    int setTab; // 0 Điều khiển · 1 Âm thanh & chung · 2 Hình ảnh

    void DrawSettingsOld()
    {
        DrawPanelBackdrop(!settingsFromMatch);
        float pw = Mathf.Min(720f, uiW - 24), px = uiW / 2 - pw / 2;
        MenuV2Panel(new Rect(px, 24, pw, UH - 36));
        ShadowText(new Rect(px, 34, pw, 42), L("CÀI ĐẶT", "SETTINGS"), stBig, CyanLight);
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
            if (Chip(new Rect(x + cw - 230, y + 1, 230, 36), TouchModeName(touchMode), true))
            {
                touchMode = (touchMode + 1) % 2; showButtons = touchMode == 0; swipeMode = !showButtons; SavePrefs();
                Toast(touchMode == 0 ? LS("Cổ điển: chỉ nút, tắt vuốt chạm", "Classic: buttons only, swipe off") : LS("Vuốt chạm: chạm tâng · giữ tâng cao · vuốt lên đá · xuống cứu/đập · cong xoáy · ngang dash · nút HERO riêng", "Swipe: tap juggle · hold high toss · swipe up kick · down rescue/slam · curve spin · side dash · separate HERO button"));
            }
            y += row;
            v = ToggleRow(x, y, cw, L("Hiện nút đá / skill", "Show kick buttons"), showButtons);
            if (v != showButtons) { showButtons = v; touchMode = v ? 0 : 1; swipeMode = !showButtons; SavePrefs(); Toast(showButtons ? LS("Bật nút: tắt vuốt chạm", "Buttons on: swipe off") : LS("Tắt nút: vuốt chạm một ngón + nút HERO", "Buttons off: one-finger swipe + HERO button")); }
            y += row;
            // như bản V2: cỡ/vị trí nút chỉnh trong trang sửa nút
            if (Chip(new Rect(x + cw / 2 - 130, y, 260, 40),
                    L("Tùy chỉnh nút", "Drag each button"), false, St(stSmall, 15))) btnEdit = true;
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
            string[] lgs = { "Việt", "EN", "中文", "日本語" };
            for (int g = 0; g < 4; g++)
                if (Chip(new Rect(x + cw - 248 + g * 62, y + 1, 58, 36), lgs[g], lang == g, St(stSmall, 12)))
                    SetLang(g);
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
                string nm = CamViewName(i);
                if (Chip(r, nm, camView == i, St(stSmall, 15)))
                { SetCamView(i); Toast(LS1("Góc nhìn: {0}", "Camera: {0}", CamViewNameAt(i, 0), CamViewNameAt(i, 1), CamViewNameAt(i, 2), CamViewNameAt(i, 3))); }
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
            "Shuttlebreaker v" + (string.IsNullOrEmpty(Application.version) ? HotStore.AppVersionName : Application.version),
            St(stSmall, 13), Muted);
    }

    void DrawProfile()
    {
        float pw = 540, px = uiW / 2 - pw / 2;
        DrawPanelBackdrop(true); // hồ sơ mở từ menu: nền background menu
        MenuV2Panel(new Rect(px, 84, pw, UH - 150), "profile");
        if (profileEdit) { DrawProfileEdit(px, pw); return; }
        var profCard = selChar >= 0 && selChar < 8 ? MenuTex("cardart_char" + selChar) : null;
        if (profCard != null)
            GUI.DrawTexture(new Rect(px + 30, 100, 88, 110), profCard,
                ScaleMode.ScaleAndCrop, true);
        Circle(new Rect(uiW / 2 - 50, 104, 100, 100), GoldSoft);
        Circle(new Rect(uiW / 2 - 44, 110, 88, 88), Chars[selChar].col);
        var profAv = MyAvatarTex ?? (selChar >= 0 && selChar <= 7 ? MenuTex("avatar_char" + selChar) : null);
        if (profAv != null) DrawCircleAvatar(new Rect(uiW / 2 - 44, 110, 88, 88), profAv);
        else ShadowText(new Rect(uiW / 2 - 44, 110, 88, 88), CharNumOrIcon(selChar), stBig, Color.white);
        var frameAv = MenuTex("frame_avatar");
        if (frameAv != null)
            GUI.DrawTexture(new Rect(uiW / 2 - 52, 102, 104, 104), frameAv);
        ShadowText(new Rect(px, 212, pw, 42), MyDisplayName(), stBig, Color.white);
        // bấm avatar hoặc nút Sửa để đổi tên / ảnh
        var editRect = new Rect(px + pw - 132, 104, 112, 44);
        var editTex = MenuTex("icon_edit");
        bool editClicked = GUI.Button(new Rect(uiW / 2 - 52, 102, 104, 104), "", stInvisible) ||
            MenuV2Btn(editRect,
                (editTex != null ? "   " : "✎ ") + L("Sửa", "Edit"), false, 16);
        if (editTex != null)
            GUI.DrawTexture(new Rect(editRect.x + 13, editRect.y + 9, 26, 26),
                editTex, ScaleMode.StretchToFill, true);
        if (editClicked) OpenProfileEdit();
        ShadowText(new Rect(px, 256, pw, 30),
            "Lv." + level + "  ·  XP " + xp + "/" + (level * 100) + "  ·  " +
            string.Format(L("{0} trận thắng", "{0} wins"), wins + "/" + matches), stMid, GoldSoft);
        var track = new Rect(px + 70, 296, pw - 140, 15);
        Pill(new Rect(track.x - 1.5f, track.y - 1.5f,
            track.width + 3, track.height + 3), CyanBorder);
        Pill(track, new Color(1, 1, 1, .22f));
        float f = Mathf.Clamp01(xp / (float)(level * 100));
        if (f > .03f) Pill(new Rect(track.x, track.y, track.width * f, track.height), BlueHi);
        if (GoogleSignedIn)
        {
            ShadowText(new Rect(px, 318, pw, 26), googleEmail, St(stSmall, 15), CyanLight);
            if (MenuV2Btn(new Rect(px + 70, 348, pw - 140, 48),
                    L("Đăng xuất Google", "Sign out of Google"), false, 16))
                GoogleLogout();
        }
        else if (MenuV2Btn(new Rect(px + 70, 332, pw - 140, 52),
                "G  " + L("Đăng nhập Google", "Sign in with Google"), false, 16))
            BeginGoogleLogin();
        int nf = requests.Count + invites.Count;
        if (MenuV2Btn(new Rect(px + 70, 404, pw - 140, 48), L("BẠN BÈ", "FRIENDS") + (nf > 0 ? " (" + nf + ")" : ""), true, 19))
        { friendsOpen = true; screen = Scr.Menu; }
        if (MenuV2Btn(new Rect(px + 70, 460, pw - 140, 48), "‹ " + L("Quay lại", "Back"), false, 16))
            screen = Scr.Menu;
    }

    // Dòng class màn VS: icon + tên class ngắn, màu hero sáng lên cho đọc trên nền tối
    string VsClassText(int ci)
    {
        int c = Mathf.Clamp(ci, 0, Chars.Length - 1);
        return (ci >= 0 && ci < CharClassIcons.Length ? CharClassIcons[ci] + " " : "")
            + (lang < 2 ? CharClassShort(c).ToUpperInvariant() : CharClassShort(c));
    }
    Color VsClassCol(int ci)
    {
        var col = ci >= 0 && ci < CharCardCols.Length ? CharCardCols[ci]
            : Chars[Mathf.Clamp(ci, 0, Chars.Length - 1)].col;
        return Color.Lerp(col, Color.white, .45f);
    }

    void DrawVS()
    {
        GUI.color = new Color(.04f, .24f, .47f, .45f);
        GUI.DrawTexture(new Rect(0, 0, uiW * .38f, UH), texWhite);
        GUI.color = new Color(.63f, .08f, .16f, .45f);
        GUI.DrawTexture(new Rect(uiW * .62f, 0, uiW * .38f, UH), texWhite);
        GUI.color = Color.white;
        int opp = players.Count > 1 ? players[1].charIdx : (selChar + 1) % Chars.Length;
        // card ve hai ben (roster 8); ten/class de len phan duoi card
        float cardW = Mathf.Min(240f, uiW * .30f), cardH = UH * .62f;
        var cardL = selChar >= 0 && selChar < 8 ? MenuTex("cardart_char" + selChar) : null;
        if (cardL != null)
            GUI.DrawTexture(new Rect(30, UH * .05f, cardW, cardH), cardL,
                ScaleMode.ScaleAndCrop, true);
        var cardR = opp >= 0 && opp < 8 ? MenuTex("cardart_char" + opp) : null;
        if (cardR != null)
            GUI.DrawTexture(new Rect(uiW - 30 - cardW, UH * .05f, cardW, cardH), cardR,
                ScaleMode.ScaleAndCrop, true);
        ShadowText(new Rect(40, UH * .38f, uiW * .36f, 56), HeroName(selChar), stBig, Color.white);
        ShadowText(new Rect(uiW * .64f - 40, UH * .38f, uiW * .36f, 56), HeroName(opp), stBig, Color.white);
        // class + icon theo màu hero (roster mới), nằm dưới tên, trên dòng mode/map
        ShadowText(new Rect(40, UH * .38f + 48, uiW * .36f, 24), VsClassText(selChar),
            St(stMid, 15), VsClassCol(selChar));
        ShadowText(new Rect(uiW * .64f - 40, UH * .38f + 48, uiW * .36f, 24), VsClassText(opp),
            St(stMid, 15), VsClassCol(opp));
        var vsSt = new GUIStyle(stLogo) { fontSize = 72 };
        Text(new Rect(uiW / 2 - 150 + 5, UH * .34f + 5, 300, 90), "VS", vsSt, new Color(.91f, .15f, .18f));
        Text(new Rect(uiW / 2 - 150, UH * .34f, 300, 90), "VS", vsSt, Color.white);
        ShadowText(new Rect(uiW / 2 - 330, UH * .34f + 96, 660, 34),
            ModeName(selMode) + " · " + MapName(selMap) + " · " + DiffName(selDiff),
            stMid, Color.white);
        if (GhostBtn(new Rect(uiW - 166, UH - 66, 140, 46), L("Bỏ qua ›", "Skip ›")))
            vsT = 0;
    }

    // ===== HUD trong trận V2 (asset MenuV2, thiếu asset nào fallback phần đó) =====
    // Tên hiển thị của players[i]: online lấy tên thật từ ghế (players[i] ứng
    // với seats[i ^ mySeat] như SetupOnlinePlayers), máy hiện "MÁY/BOT"; offline
    // (hoặc ghế trống/thiếu tên) hiện tên nhân vật.
    string HudPlayerName(int i)
    {
        if (i < 0 || i >= players.Count) return "";
        if (selMode == 2)
        {
            int seat = mySeat >= 0 ? i ^ mySeat : i;
            if (seat >= 0 && seat < seats.Count && !SeatEmpty(seats[seat]))
            {
                if (seats[seat].bot) return L("MÁY", "BOT");
                if (!string.IsNullOrEmpty(seats[seat].name)) return DisplayPlayerName(seats[seat].name);
            }
        }
        return HeroName(Mathf.Clamp(players[i].charIdx, 0, Chars.Length - 1));
    }
    // nhãn 1v1 offline giữ "BẠN/MÁY · tên nhân vật" như HUD cũ
    string HudSideLabel(int i, bool isLeft)
    {
        if (selMode == 2) return HudPlayerName(i);
        return L(isLeft ? "BẠN" : "MÁY", isLeft ? "YOU" : "BOT") + " · " + HudPlayerName(i);
    }
    static string Shorten(string t, int max)
    { return t != null && t.Length > max ? t.Substring(0, max - 1) + "…" : t ?? ""; }
    void TeamIdx(out List<int> left, out List<int> right)
    {
        left = new List<int>(); right = new List<int>();
        for (int i = 0; i < players.Count; i++)
            (players[i].team == 0 ? left : right).Add(i);
        if (left.Count == 0) left.Add(0);
        if (right.Count == 0) right.Add(players.Count > 1 ? 1 : 0);
    }
    // avatar nhân vật + khung frame_avatar; nhân vật hot (char8+) chưa có
    // avatar_char thì vòng tròn + chữ cái đầu, không crash
    void DrawAvatarHud(Rect r, int charIdx)
    {
        var av = charIdx >= 0 && charIdx <= 7 ? MenuTex("avatar_char" + charIdx) : null;
        if (av != null) GUI.DrawTexture(r, av, ScaleMode.StretchToFill, true);
        else
        {
            Circle(r, new Color(.10f, .30f, .58f, .95f));
            string nm = HeroName(Mathf.Clamp(charIdx, 0, Chars.Length - 1));
            ShadowText(r, nm.Length > 0 ? nm.Substring(0, 1) : "?",
                St(stMid, Mathf.Max(12, Mathf.RoundToInt(r.width * .4f))), Color.white);
        }
        var fr = MenuTex("frame_avatar");
        if (fr != null)
        {
            float e = r.width * .07f;
            GUI.DrawTexture(new Rect(r.x - e, r.y - e, r.width + e * 2, r.height + e * 2),
                fr, ScaleMode.StretchToFill, true);
        }
    }
    // số điểm chỉ màu cyan, nét đậm thể thao, chất liệu viền icon sound
    // (hud_digits/digit_cyan_* cho cả hai đội; phân biệt đội bằng
    // avatar/vị trí). Điểm quyết định (sắp thắng) nhấp phóng + quầng
    // cyan mạnh hơn. Thiếu bất kỳ số nào -> false, caller vẽ chữ cũ.
    bool DrawScoreDigits(Rect r, int score, bool isLeft, int other)
    {
        string s = score.ToString("00"); // điểm 2 chữ số: 01 thay vì 1
        var texs = new Texture2D[s.Length];
        for (int i = 0; i < s.Length; i++)
        {
            texs[i] = MenuTex("hud_digits/digit_cyan_" + s[i]);
            if (texs[i] == null) return false;
        }
        bool decisive = (score >= 10 && score > other) || score >= 14;
        float wave = .5f + .5f * Mathf.Sin(Time.unscaledTime * 6f);
        float pulse = decisive ? 1f + .10f * wave : 1f;
        float dh = r.height * pulse;
        // số hai chữ số thu nhỏ vừa bề ngang vùng số để vẫn cân giữa,
        // không tràn sang avatar/hộp giữa (tổng rộng = dh*(.8n-.096(n-1)))
        float unit = .8f * s.Length - .096f * (s.Length - 1);
        if (dh * unit > r.width) dh = r.width / unit;
        float dw = dh * .8f, gap = -dw * .12f;
        float total = dw * s.Length + gap * (s.Length - 1);
        // căn giữa vùng số cả hai đội (trước đây đội trái căn trái, đội
        // phải căn phải nên số lệch tâm so avatar/hộp giữa)
        float x = r.x + (r.width - total) / 2;
        float y = r.y + (r.height - dh) / 2;
        if (decisive)
        {
            // quầng cyan: vẽ số phóng to mờ phía sau vài lớp
            var old = GUI.color;
            for (int pass = 2; pass >= 1; pass--)
            {
                float e = dh * .10f * pass * (.6f + .4f * wave);
                GUI.color = new Color(.1f, .85f, 1f, .16f + .14f * wave);
                for (int i = 0; i < s.Length; i++)
                    GUI.DrawTexture(new Rect(x + i * (dw + gap) - e, y - e,
                        dw + e * 2, dh + e * 2), texs[i],
                        ScaleMode.StretchToFill, true);
            }
            GUI.color = old;
        }
        for (int i = 0; i < s.Length; i++)
        {
            GUI.DrawTexture(new Rect(x + i * (dw + gap), y, dw, dh),
                texs[i], ScaleMode.StretchToFill, true);
        }
        return true;
    }
    // một phía bảng điểm V2: avatar (2v2 hai avatar nhỏ chồng nhẹ) + tên +
    // điểm lớn; đội giao cầu có chấm vàng nhấp ở góc avatar
    void DrawScoreSide(float edgeX, float py, List<int> idx, bool isLeft, bool dbl, int score)
    {
        float avSize = dbl ? 46 : 62;
        float avW = dbl ? avSize + 30 : avSize;
        float avX = isLeft ? edgeX + 14 : edgeX - 14 - avW;
        float avY = py + (108 - avSize) / 2;
        for (int k = 0; k < idx.Count && k < 2; k++)
            DrawAvatarHud(new Rect(avX + k * 30, avY, avSize, avSize),
                idx[k] < players.Count ? players[idx[k]].charIdx : selChar);
        // tên xuống dưới avatar trong panel pill kính MenuV2 viền cyan,
        // chữ căn giữa tự co (FitStyle trong ShadowText) khi tên dài
        if (dbl)
            for (int k = 0; k < idx.Count && k < 2; k++)
            {
                // hai pill tên xếp dọc cùng cột dưới cặp avatar, rộng bằng
                // nhau và cách nhau 2px — không so le ngang nên không đè
                // nhau, tên dài vẫn đọc rõ (chữ tự co nhờ FitStyle)
                var pr = new Rect(avX + avW / 2 - 46,
                    py + 74 + k * 20, 92, 18);
                GlassPill(pr, new Color(.03f, .12f, .26f, .88f), CyanBorder);
                ShadowText(new Rect(pr.x + 5, pr.y, pr.width - 10, pr.height),
                    Shorten(HudPlayerName(idx[k]), 16),
                    St(stSmall, 11), Color.white);
            }
        else
        {
            var pr = new Rect(avX + avSize / 2 - 50, py + 80, 100, 24);
            GlassPill(pr, new Color(.03f, .12f, .26f, .88f), CyanBorder);
            ShadowText(new Rect(pr.x + 5, pr.y, pr.width - 10, pr.height),
                Shorten(HudSideLabel(idx[0], isLeft), 20),
                St(stSmall, 13), Color.white);
        }
        // Số điểm căn giữa đúng khoảng giữa avatar và hộp giữa (hộp giữa
        // rộng 164 căn giữa bảng điểm 540: mép hộp ở uiW/2 ± 82), tâm dọc
        // py+54 thẳng hàng tâm avatar và tâm hộp giữa, cả 1v1 lẫn 2v2.
        float zoneX = isLeft ? avX + avW + 6 : uiW / 2 + 88;
        float zoneW = isLeft ? (uiW / 2 - 88) - zoneX : (avX - 6) - zoneX;
        if (!DrawScoreDigits(new Rect(zoneX, py + 23, zoneW, 62), score, isLeft,
                isLeft ? scoreAi : scoreMe))
            ShadowText(new Rect(zoneX, py + 25, zoneW, 56), score.ToString("00"),
                St(stTitle, 52, align: TextAnchor.MiddleCenter), Color.white);
        if (serveTeam == (isLeft ? 0 : 1))
        {
            float a = .55f + .45f * Mathf.Sin(Time.unscaledTime * 6f);
            float dx = isLeft ? avX + avW - 6 : avX - 8;
            Circle(new Rect(dx, avY - 4, 14, 14), new Color(1f, .82f, .12f, a));
            Circle(new Rect(dx + 3.5f, avY - .5f, 7, 7), new Color(1, 1, 1, a));
        }
    }
    void DrawScoreboard()
    {
        var tex = MenuTex("hud_scoreboard");
        if (tex == null) { DrawScoreboardOld(); return; }
        float pw = 540, px = uiW / 2 - pw / 2, py = 6;
        // asset 1080x216 (2x rect này): lỗ avatar r31 đúng tâm avatar
        // (45,54)/(495,54), vòng ngoài r43, ô vàng giữa x188..352 y18..90
        GUI.DrawTexture(new Rect(px, py, pw, 108), tex, ScaleMode.StretchToFill, true);
        TeamIdx(out var left, out var right);
        bool dbl = left.Count > 1 || right.Count > 1;
        DrawScoreSide(px, py, left, true, dbl, scoreMe);
        DrawScoreSide(px + pw, py, right, false, dbl, scoreAi);
        // giữa: hộp kính MenuV2 phủ ô vàng baked của asset, 3 dòng căn giữa
        var cb = new Rect(px + 188, py + 15, 164, 78);
        GlassPill(cb, new Color(.03f, .12f, .26f, .88f), CyanBorder);
        ShadowText(new Rect(cb.x + 8, cb.y + 5, cb.width - 16, 20),
            bestOf == 3 ? "BO3 · " + L("VÁN ", "SETS ") + setsMe + "–" + setsAi : L("11 ĐIỂM · CÁCH 2", "TO 11 · WIN BY 2"), St(stSmall, 13), GoldSoft);
        bool overheat = maxTouches > 0 && touches >= (Doubles ? 5 : 4);
        if (maxTouches == 0)
            ShadowText(new Rect(cb.x + 8, cb.y + 29, cb.width - 16, 22),
                L("CHẠM ∞", "TOUCH ∞"), St(stSmall, 14), Color.white);
        else
        {
            // nhãn CHẠM + chấm tròn vẽ thật, gọn và thẳng hàng
            float dw = 13, gap = 5, totalW = 52 + maxTouches * dw + (maxTouches - 1) * gap;
            float dx = cb.x + (cb.width - totalW) / 2;
            ShadowText(new Rect(dx, cb.y + 29, 52, 22), L("CHẠM", "TOUCH"),
                St(stSmall, 13, align: TextAnchor.MiddleLeft),
                overheat ? new Color(1f, .55f, .15f) : Color.white);
            for (int i = 0; i < maxTouches; i++)
            {
                var dr = new Rect(dx + 52 + i * (dw + gap), cb.y + 33, dw, dw);
                if (i < touches) Circle(dr, overheat ? new Color(1f, .55f, .15f) : GoldSoft);
                else { Circle(dr, new Color(1, 1, 1, .28f)); Circle(new Rect(dr.x + 3, dr.y + 3, dw - 6, dw - 6), new Color(.03f, .12f, .26f, .9f)); }
            }
        }
        ShadowText(new Rect(cb.x + 8, cb.y + 54, cb.width - 16, 18),
            (overheat ? L("ÁP LỰC! · ", "PRESSURE! · ") : "") + DiffName(selDiff, true),
            St(stSmall, 11), overheat ? new Color(1f, .55f, .15f) : CyanLight);
    }
    void DrawScoreboardOld()
    {
        // score pill navy gọn trên giữa (fallback khi thiếu hud_scoreboard)
        float pw = 440, px = uiW / 2 - pw / 2;
        Panel(new Rect(px, 10, pw, 72), HudBg);
        Panel(new Rect(px + 2, 12, pw - 4, 30), new Color(1, 1, 1, .10f));
        int opp = players.Count > 1 ? players[1].charIdx : (selChar + 1) % Chars.Length;
        var nmL = St(stSmall, 13);
        Text(new Rect(px + 8, 14, 150, 22), L("BẠN", "YOU") + " · " + HeroName(selChar), nmL,
            new Color(1, 1, 1, .88f));
        Text(new Rect(px + pw - 158, 14, 150, 22), L("MÁY", "BOT") + " · " + HeroName(opp), nmL,
            new Color(1, 1, 1, .88f));
        var ptSt = St(stTitle, 40, align: TextAnchor.MiddleCenter);
        ShadowText(new Rect(px + 28, 34, 110, 46), scoreMe.ToString("00"), ptSt, Color.white);
        ShadowText(new Rect(px + pw - 138, 34, 110, 46), scoreAi.ToString("00"), ptSt, Color.white);
        Text(new Rect(px + 160, 16, 120, 24), bestOf == 3 ? "BO3 · " + L("VÁN ", "SETS ") + setsMe + "–" + setsAi : L("11 ĐIỂM · CÁCH 2", "TO 11 · WIN BY 2"),
            St(stSmall, 14), Yellow);
        string dots = maxTouches == 0 ? L("CHẠM ∞", "TOUCH ∞") : L("CHẠM ", "TOUCH ") +
            new string('●', Mathf.Min(touches, maxTouches)) + new string('○', Mathf.Max(0, maxTouches - touches));
        bool overheat = maxTouches > 0 && touches >= (Doubles ? 5 : 4);
        Text(new Rect(px + 140, 42, 160, 24), dots + (overheat ? L(" ÁP LỰC!", " PRESSURE!") : ""),
            St(stSmall, 14), overheat ? new Color(1f, .55f, .15f) : Color.white);
        Text(new Rect(px + 160, 62, 120, 18), DiffName(selDiff, true),
            St(stSmall, 11), new Color(1, 1, 1, .75f));
    }
    // một thanh meter V2: nhãn + giá trị, rãnh slider_track, phần chạy
    // slider_fill tái tông bằng tint + phủ màu mờ (fill gốc xanh dương nên
    // tint thuần không ra cam được, lớp phủ kéo hue về đúng màu thanh)
    void MeterV2(float x, float y, float w, string label, float f,
        Color tint, Color overlay, string value)
    {
        ShadowText(new Rect(x + 2, y, w - 56, 15), label,
            St(stSmall, 11, align: TextAnchor.MiddleLeft), CyanLight);
        ShadowText(new Rect(x + w - 54, y, 52, 15), value,
            St(stSmall, 12, align: TextAnchor.MiddleRight), GoldSoft);
        var track = new Rect(x, y + 16, w, 11);
        var tt = MenuTex("slider_track");
        if (tt != null) GUI.DrawTexture(track, tt, ScaleMode.StretchToFill, true);
        else Pill(track, new Color(.04f, .13f, .23f, .65f));
        float fw = w * Mathf.Clamp01(f);
        if (fw > 3f)
        {
            var ft = MenuTex("slider_fill");
            if (ft != null)
            {
                GUI.color = tint;
                GUI.DrawTextureWithTexCoords(new Rect(track.x, track.y, fw, track.height),
                    ft, new Rect(0, 0, Mathf.Clamp01(f), 1));
                GUI.color = Color.white;
            }
            Pill(new Rect(track.x + 1, track.y + 1, fw - 2, track.height - 2), overlay);
        }
    }
    void DrawMeters()
    {
        var tex = MenuTex("hud_meters");
        if (tex == null)
        {
            // meters cũ (fallback khi thiếu hud_meters)
            float bw = 160, bx = 24;
            Panel(new Rect(12, 10, 184, 90), new Color(.04f, .13f, .23f, .6f));
            Meter(bx, 30, bw, L("THỂ LỰC", "STAMINA"), stamina,
                stamina < .2f ? new Color(1f, .25f, .2f) : new Color(.22f, .88f, .55f), new Color(.71f, 1f, .37f));
            Meter(bx, 56, bw, L("NĂNG LƯỢNG", "ENERGY"), energy,
                new Color(.79f, .60f, 1f), new Color(1f, .37f, .88f));
            Meter(bx, 82, bw, "HYPE", hype / 100f,
                new Color(1f, .45f, .08f), new Color(1f, .85f, .2f));
            return;
        }
        var pr = new Rect(12, 10, 212, 116);
        GUI.DrawTexture(pr, tex, ScaleMode.StretchToFill, true);
        float x = pr.x + 18, w = pr.width - 36;
        bool low = stamina < .2f;
        MeterV2(x, pr.y + 12, w, L("THỂ LỰC", "STAMINA"), stamina,
            low ? new Color(1f, .3f, .25f) : new Color(.25f, 1f, .45f),
            low ? new Color(1f, .25f, .2f, .55f) : new Color(.15f, .9f, .45f, .5f),
            Mathf.RoundToInt(Mathf.Clamp01(stamina) * 100) + "%");
        MeterV2(x, pr.y + 48, w, L("NĂNG LƯỢNG", "ENERGY"), energy,
            new Color(1f, .45f, 1f), new Color(.65f, .35f, 1f, .5f),
            Mathf.RoundToInt(Mathf.Clamp01(energy) * 100) + "%");
        MeterV2(x, pr.y + 84, w, "HYPE", hype / 100f,
            new Color(1f, .55f, .15f), new Color(1f, .5f, .08f, .6f),
            Mathf.RoundToInt(hype).ToString());
    }

    void DrawHud()
    {
        // Highlight/cutscene điểm đẹp/replay: ẩn hết mọi nút và HUD (bảng
        // điểm, meter, gió/combo, hint, banner, skill, joystick, nút góc
        // phải, tutorial) chỉ còn cảnh highlight + overlay điểm đẹp.
        // Đang tạm dừng thì vẫn hiện panel tạm dừng. Hết cutscene
        // (InCutscene false) HUD hiện lại bình thường.
        if (InCutscene)
        {
            if (paused) DrawPause();
            else DrawCutsceneOverlay();
            return;
        }
        DrawScoreboard();
        // nút cài đặt / tạm dừng góc phải trên: icon V2, thiếu -> nút tròn cũ
        var setTex = MenuTex("icon_settings");
        bool setHit = setTex != null
            ? ImgBtn(new Rect(uiW - 116, 10, 46, 46), setTex)
            : WhiteRoundBtn(new Rect(uiW - 116, 10, 46, 46), "gear");
        if (setHit) { settingsFromMatch = true; paused = true; screen = Scr.Settings; }
        var pauseTex = MenuTex("icon_pause");
        bool pauseHit = pauseTex != null
            ? ImgBtn(new Rect(uiW - 60, 10, 46, 46), pauseTex)
            : WhiteRoundBtn(new Rect(uiW - 60, 10, 46, 46), "pause");
        if (pauseHit) paused = true;
        if (selMode != 2 && !paused)
        {
            var qr = new Rect(uiW - 172, 10, 46, 46);
            var ringTex = MenuTex("skill_frame_cyan");
            if (ringTex != null) GUI.DrawTexture(new Rect(qr.x - 3, qr.y - 3, 52, 52), ringTex, ScaleMode.StretchToFill, true);
            else Circle(qr, GlassFill);
            ShadowText(qr, "?", St(stBtn, 24), CyanLight);
            if (GUI.Button(qr, "", stInvisible)) ReplayTutorial();
        }
        // meters góc trái, dưới gió/combo, không che nhân vật
        DrawMeters();
        // gió/combo: pill nhỏ mờ cạnh bảng điểm, chỉ khi gió mạnh (>= .55,
        // cùng ngưỡng toast "gió mạnh" cũ) hoặc combo >= 3
        float sbX = uiW / 2 - 270; // mép trái bảng điểm (rộng 540)
        if (wind.magnitude >= .55f)
        {
            string windArrow = Mathf.Abs(wind.x) > Mathf.Abs(wind.y)
                ? (wind.x > 0 ? "→" : "←") : (wind.y > 0 ? "↓" : "↑");
            var windR = new Rect(Mathf.Max(232, sbX - 112), 16, 104, 28);
            GlassPill(windR, new Color(.03f, .12f, .26f, .45f),
                new Color(.25f, .85f, 1f, .45f));
            ShadowText(windR, L("GIÓ ", "WIND ") + windArrow + " " + wind.magnitude.ToString("0.0"),
                St(stMid, 13), new Color(1, 1, 1, .85f));
        }
        if (combo >= 3)
        {
            var comboR = new Rect(sbX + 548, 16, 104, 28);
            GlassPill(comboR, new Color(.45f, .18f, .02f, .45f),
                new Color(1f, .62f, .15f, .5f));
            ShadowText(comboR, "COMBO x" + combo, St(stMid, 13),
                new Color(1, 1, 1, .9f));
        }
        // hint pill
        string hint = null;
        if (phase == "serve" && serveTeam == 0 && !serveWhistled && !(selMode == 2 && !netHost))
            hint = L("Chờ còi...", "Wait for the whistle...");
        else if (phase == "rally" && IncomingToMe())
            hint = ButtonsOn ? L("Cầu tới — bấm TÂNG để đỡ!", "Incoming — press JUGGLE to receive!") : L("Cầu tới — chạm nhanh đỡ, vuốt xuống cứu!", "Incoming — tap to receive, swipe down to rescue!");
        float hintBottom = 120f;
        if (hint != null && !TutActive && ShowHints())
        {
            // Hướng dẫn trong trận: pill trong tự co theo chữ, dài thì
            // xuống dòng; banner nhỏ phía dưới né theo chiều cao thật.
            var hr = AutoGlassPill(uiW / 2, 120, hint, St(stMid, 16),
                new Color(.03f, .12f, .26f, .62f), CyanBorder, Color.white,
                maxWidth: 640f, minHeight: 38f);
            hintBottom = hr.yMax;
        }
        // Banner gọn: lớn chỉ ở điểm quyết định; cảnh báo/thông tin thường
        // chỉ chữ nhỏ thoáng qua dưới bảng điểm. Không chữ/cut-in manga.
        if (bannerT > 0 && banner != "")
        {
            if (MatchPoint() || phase == "over")
            {
                float sc = 1f + Mathf.Max(0, bannerT - 1.35f) * 1.2f;
                var bs = new GUIStyle(stLogo) { fontSize = Mathf.RoundToInt(56 * sc) };
                var br = new Rect(uiW / 2 - 460, UH * .26f, 920, 84);
                var ribbon = MenuTex("hud_ribbon");
                if (ribbon != null)
                    GUI.DrawTexture(new Rect(uiW / 2 - 420, UH * .26f - 42, 840, 168),
                        ribbon, ScaleMode.StretchToFill, true);
                Text(new Rect(br.x + 5, br.y + 5, br.width, br.height), banner, bs, new Color(1f, .37f, .10f));
                Text(br, banner, bs, bannerCol == Color.white ? Yellow : bannerCol);
            }
            else
            {
                float a = Mathf.Clamp01(bannerT / .35f) * .92f;
                AutoGlassPill(uiW / 2,
                    hint != null && !TutActive && ShowHints() ? hintBottom + 8f : 120f,
                    banner, St(stMid, 15),
                    new Color(.03f, .12f, .26f, .55f * a),
                    new Color(.25f, .85f, 1f, .5f * a),
                    new Color(1, 1, 1, a),
                    maxWidth: 560f, minHeight: 32f);
            }
        }
        DrawJoystick();
        if (showButtons && touchMode == 0) DrawSkillButtons();
        else if (touchMode == 1)
        {
            // vuốt chạm một ngón + giữ đúng 1 nút HERO (vị trí/cỡ theo tùy chỉnh nút)
            foreach (var b in BtnLayout())
                if (b.kind == "hero")
                {
                    var r = new Rect(b.cx - b.r, b.cy - b.r, b.r * 2, b.r * 2);
                    if (SkillBtn(r, "shuttle", "HERO", heroCd, 14, new Color(.15f, .85f, .95f), "skill_frame_cyan") && !btnEdit)
                        PlayerHero();
                }
        }
        if (aiming) DrawAim();
        if (!paused) DrawTutorial();
        if (paused) DrawPause();
    }
    // Point cutscene overlay: stage0 zoom cảnh highlight sạch HUD,
    // stage1 banner điểm đẹp toàn màn hình, stage2 replay sạch HUD
    // (không tag XEM LẠI, không score bug, không nút Bỏ qua hiện hình —
    // chạm bất cứ đâu để bỏ qua, SkipCutscene tự chặn chạm sớm).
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
            Text(scoreR, L("BẠN", "YOU") + "  " + scoreMe + "  —  " + scoreAi + "  " + L("MÁY", "BOT"),
                St(stMid, 24), Ink);
            if (!string.IsNullOrEmpty(cutWhy))
                ShadowText(new Rect(0, UH * .335f + 158, uiW, 30), cutWhy,
                    St(stMid, 17), new Color(1, 1, 1, .9f));
            GUI.matrix = m;
        }
        // Chạm bất cứ đâu để bỏ qua thay nút Bỏ qua (ẩn hết nút theo yêu
        // cầu); cutSkipArmed trong SkipCutscene chặn chạm còn sót từ pha
        // bóng trước nên không bỏ qua oan ngay khi cutscene mới bắt đầu.
        if (GUI.Button(new Rect(0, 0, uiW, UH), "", stInvisible))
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
        float a = (joyActive ? 1f : .82f) * btnAlpha;
        Circle(new Rect(basePos.x - 70, basePos.y - 70, 140, 140), new Color(.02f, .08f, .18f, .38f * a));
        var baseTex = MenuTex("joystick_base");
        if (baseTex != null)
        {
            GUI.color = new Color(1, 1, 1, a);
            GUI.DrawTexture(new Rect(basePos.x - 68, basePos.y - 68, 136, 136),
                baseTex, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
        }
        else
        {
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
        }
        var knobTex = MenuTex("joystick_knob");
        if (knobTex != null)
        {
            GUI.color = new Color(1, 1, 1, a);
            GUI.DrawTexture(new Rect(knob.x - 32, knob.y - 32, 64, 64),
                knobTex, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
        }
        else
        {
            // cần gạt: bóng + thân trắng + vòng viền + chấm giữa (màu như bản trước)
            Circle(new Rect(knob.x - 30, knob.y - 30 + 3, 60, 60), new Color(0, .15f, .3f, .30f * a));
            Circle(new Rect(knob.x - 30, knob.y - 30, 60, 60), new Color(1, 1, 1, .92f * a));
            var kring = new Rect(knob.x - 30, knob.y - 30, 60, 60);
            GUI.color = new Color(1, 1, 1, .55f * a);
            GUI.DrawTexture(kring, texCircle, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
            Circle(new Rect(knob.x - 7, knob.y - 7, 14, 14), new Color(.09f, .31f, .49f, .35f * a));
        }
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
        ("spin",   uiW - 272, UH - 128, 38f),
        ("rescue", uiW - 210, UH - 190, 38f),
        ("hero",   uiW - 108, UH - 210, 40f),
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
                case "kick": SkillBtn(r, "kick", L("ĐÁ", "KICK"), 0, 1, new Color(.15f, .85f, .95f), "skill_frame_cyan"); break;
                case "juggle": SkillBtn(r, "juggle", ReceiveLabel(), 0, 1, new Color(.15f, .85f, .95f), "skill_frame_cyan"); break; // giữ nút chỉnh lực tâng
                case "spin": SkillBtn(r, "spin", L("XOÁY", "SPIN"), skillCd[0], 6, new Color(.15f, .85f, .95f), "skill_frame_cyan"); break;
                case "rescue":
                    if (SkillBtn(r, "rescue", L("CỨU", "RESCUE"), skillCd[2], 2, new Color(.15f, .85f, .95f), "skill_frame_cyan") && !btnEdit) PlayerSkill(2); break;
                case "hero":
                    if (SkillBtn(r, "shuttle", "HERO", heroCd, 14, new Color(.15f, .85f, .95f), "skill_frame_cyan") && !btnEdit) PlayerHero(); break;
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
        DrawPanelBackdrop(false); // trong trận: giữ sân map, phủ mờ
        float pw = 400, px = uiW / 2 - pw / 2;
        bool v2 = MenuTex("panel_friends_notext") != null;
        MenuV2Panel(new Rect(px, 116, pw, 322), "pause");
        ShadowText(new Rect(px, 134, pw, 48), L("TẠM DỪNG", "PAUSED"), stBig, CyanLight);
        bool resumeHit = v2
            ? CtrlBtn(new Rect(px + 56, 196, pw - 112, 58), L("Đá tiếp", "Resume"),
                "btn_primary", "btn_primary_pressed", 20)
            : OrangeBtn(new Rect(px + 56, 196, pw - 112, 58), L("Đá tiếp", "Resume"), stBtn, "play");
        if (resumeHit) paused = false;
        bool lobbyHit = v2
            ? CtrlBtn(new Rect(px + 56, 268, pw - 112, 54), L("Về phòng chờ", "Back to lobby"),
                "btn_secondary", "btn_secondary_pressed", 18)
            : BlueBtn(new Rect(px + 56, 268, pw - 112, 54), L("Về phòng chờ", "Back to lobby"), stBtnSmall, "home");
        if (lobbyHit)
        {
            // về phòng chờ giữ phòng/người chơi như hết trận; khách
            // online chờ chủ phòng về theo, bot thì mở lại phòng bot
            paused = false;
            if (netStarted && !netHost) waitHostLobby = true;
            BackToRoom();
        }
        bool menuHit = v2
            ? CtrlBtn(new Rect(px + 56, 336, pw - 112, 54), L("Màn hình chính", "Main screen"),
                "btn_secondary", "btn_secondary_pressed", 18)
            : GhostBtn(new Rect(px + 56, 336, pw - 112, 54), L("Màn hình chính", "Main screen"));
        if (menuHit)
        {
            paused = false;
            if (netStarted) LeaveOnline(); // về màn hình chính là rời phòng
            screen = Scr.Menu;
            foreach (var p in players) Destroy(p.root);
            players.Clear(); BuildShowcase();
        }
    }
    // avatar + tên một đội ở màn kết quả, căn giữa quanh centerX
    void DrawWinSide(float centerX, List<int> idx, bool isLeft)
    {
        bool dbl = idx.Count > 1;
        float size = dbl ? 64 : 88;
        float totalW = dbl ? size + 44 : size;
        for (int k = 0; k < idx.Count && k < 2; k++)
            DrawAvatarHud(new Rect(centerX - totalW / 2 + k * 44, 168, size, size),
                idx[k] < players.Count ? players[idx[k]].charIdx : selChar);
        string nm = dbl
            ? Shorten(HudPlayerName(idx[0]), 14) + " + " + Shorten(HudPlayerName(idx[1]), 14)
            : Shorten(HudSideLabel(idx[0], isLeft), 20);
        ShadowText(new Rect(centerX - 110, 262, 220, 22), nm,
            St(stSmall, 13), new Color(1, 1, 1, .92f));
    }
    void DrawWin()
    {
        bool won = scoreMe > scoreAi;
        GUI.color = new Color(.03f, .11f, .20f, .38f);
        GUI.DrawTexture(new Rect(0, 0, uiW, UH), texWhite);
        GUI.color = Color.white;
        bool v2 = MenuTex("panel_friends_notext") != null;
        MenuV2Panel(new Rect(uiW / 2 - 360, 54, 720, 408), "win");
        var ts = new GUIStyle(stLogo) { fontSize = 64 };
        string title = won ? L("CHIẾN THẮNG!", "VICTORY!") : L("THUA RỒI...", "DEFEAT...");
        var tr = new Rect(uiW / 2 - 460, 76, 920, 88);
        Text(new Rect(tr.x + 5, tr.y + 5, tr.width, tr.height), title, ts,
            won ? new Color(1f, .37f, .10f) : Navy);
        Text(tr, title, ts, won ? Yellow : new Color(1f, .55f, .55f));
        if (v2)
        {
            // avatar hai đội hai bên điểm số (2v2 hai avatar nhỏ chồng nhẹ)
            TeamIdx(out var left, out var right);
            DrawWinSide(uiW / 2 - 255, left, true);
            DrawWinSide(uiW / 2 + 255, right, false);
        }
        // BO3 hiện tỉ số ván, BO1 hiện điểm
        ShadowText(new Rect(uiW / 2 - 300, 172, 600, 72),
            bestOf == 3 ? setsMe + "  —  " + setsAi : scoreMe + "  —  " + scoreAi,
            St(stTitle, 62), Color.white);
        var xpPill = new Rect(uiW / 2 - 150, 252, 300, 40);
        GlassPill(xpPill, GlassFill, CyanBorder);
        ShadowText(xpPill, "+" + (won ? 60 : 25) + " XP · Lv." + level, stMid, Yellow);
        bool rematchHit = v2
            ? CtrlBtn(new Rect(uiW / 2 - 316, 330, 300, 64), L("VỀ PHÒNG CHỜ", "TO LOBBY"),
                "btn_primary", "btn_primary_pressed", 22)
            : OrangeBtn(new Rect(uiW / 2 - 316, 330, 300, 64), L("VỀ PHÒNG CHỜ", "TO LOBBY"), stBtn, "play");
        if (rematchHit)
        {
            if (netStarted && !netHost) waitHostLobby = true;
            BackToRoom();
        }
        bool menuHit = v2
            ? CtrlBtn(new Rect(uiW / 2 + 16, 330, 300, 64), L("VỀ MENU", "MENU"),
                "btn_secondary", "btn_secondary_pressed", 22)
            : BlueBtn(new Rect(uiW / 2 + 16, 330, 300, 64), L("VỀ MENU", "MENU"), stBtn, "home");
        if (menuHit)
        {
            if (netStarted) LeaveOnline(); // về menu là rời phòng
            screen = Scr.Menu;
            foreach (var p in players) Destroy(p.root);
            players.Clear(); BuildShowcase();
        }
    }
}
