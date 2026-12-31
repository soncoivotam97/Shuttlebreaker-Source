using UnityEngine;

// Hiệu ứng kiểu anime cho cú đá mạnh: chớp va chạm, vạch tốc độ, chữ manga, vệt cầu.
public partial class Game
{
    const float AnimeDur = .5f;
    float animeStart = -9f; Vector3 animePos; string animeWord = ""; Color animeCol; bool animeBig;
    Texture2D animeSpike;

    void AnimeHit(Vector3 pos, float power, string kind, bool perfect)
    {
        bool skill = kind == "fire" || kind == "jump" || kind == "spin";
        bool strong = (kind == "kick" || kind == "serve" || kind == "heel") && power > .75f;
        if (!perfect && !skill && !strong) return;
        animeStart = Time.unscaledTime; animePos = pos; animeBig = perfect || skill;
        animeWord = perfect ? "ĐỈNH!!" : kind == "fire" ? "BÙNG!!" : kind == "spin" ? "XOÁY!!" :
            kind == "jump" ? "VÚT!!" : "BỐP!";
        animeCol = kind == "fire" ? new Color(1f, .35f, .08f) : kind == "spin" ? new Color(.2f, .85f, 1f) :
            perfect ? new Color(1f, .85f, .15f) : new Color(1f, .3f, .55f);
        if (shuttleTrail != null)
        {
            shuttleTrail.startWidth = animeBig ? .42f : .28f;
            shuttleTrail.startColor = animeCol;
            shuttleTrail.endColor = new Color(animeCol.r, animeCol.g, animeCol.b, 0f);
        }
    }

    // tam giác nhọn: gốc bên phải dày, đầu bên trái nhọn
    Texture2D Spike()
    {
        if (animeSpike != null) return animeSpike;
        animeSpike = new Texture2D(64, 16, TextureFormat.RGBA32, false);
        for (int x = 0; x < 64; x++)
            for (int y = 0; y < 16; y++)
                animeSpike.SetPixel(x, y, new Color(1, 1, 1,
                    Mathf.Clamp01(x / 63f * 8f - Mathf.Abs(y - 7.5f) + .5f)));
        animeSpike.wrapMode = TextureWrapMode.Clamp;
        animeSpike.Apply();
        return animeSpike;
    }

    void DrawAnimeFx()
    {
        float t = (Time.unscaledTime - animeStart) / AnimeDur;
        if (t >= 1f)
        {
            if (animeStart > 0f && shuttleTrail != null)
            {
                shuttleTrail.startWidth = .14f;
                shuttleTrail.startColor = new Color(1f, .85f, .35f, .85f);
                shuttleTrail.endColor = new Color(1f, .45f, .15f, 0f);
                animeStart = -9f;
            }
            return;
        }
        if (t < 0f || paused || cam == null || Event.current.type != EventType.Repaint) return;
        Vector3 sp = cam.WorldToScreenPoint(animePos);
        if (sp.z <= 0f) return;
        float scale = Screen.height / UH;
        var c = new Vector2(sp.x / scale, UH - sp.y / scale);
        var m = GUI.matrix; var old = GUI.color;
        float fade = 1f - t;

        if (animeBig && t < .12f)   // chớp trắng
        {
            GUI.color = new Color(1f, 1f, 1f, .55f * (1f - t / .12f));
            GUI.DrawTexture(new Rect(0, 0, uiW, UH), texWhite);
        }

        // vạch tốc độ hội tụ từ rìa màn hình, nhấp nháy theo từng khung như hoạt hình
        var center = new Vector2(uiW / 2f, UH / 2f);
        float outer = center.magnitude + 20f;
        int n = animeBig ? 44 : 24, frame = (int)(Time.unscaledTime * 24f);
        for (int i = 0; i < n; i++)
        {
            float h = Mathf.Repeat(Mathf.Sin((i * 13 + frame * 7) * 12.9898f) * 43758.55f, 1f);
            float len = 70f + h * 190f, th = 4f + h * 10f;
            GUI.matrix = m * Matrix4x4.TRS(center, Quaternion.Euler(0, 0, (i + h * .8f) * 360f / n), Vector3.one);
            GUI.color = new Color(1f, 1f, 1f, .85f * fade);
            GUI.DrawTexture(new Rect(outer - len, -th / 2f, len, th), Spike());
        }

        // tia va chạm toả ra từ điểm chạm
        float r = Mathf.Lerp(18f, 110f, Mathf.Sqrt(t));
        for (int i = 0; i < 12; i++)
        {
            GUI.matrix = m * Matrix4x4.TRS(c, Quaternion.Euler(0, 0, i * 30f + 8f), Vector3.one);
            GUI.color = new Color(animeCol.r, animeCol.g, animeCol.b, fade);
            float len = (i % 2 == 0 ? 56f : 32f) * fade;
            GUI.DrawTexture(new Rect(r, -5f, len, 10f), Spike());
        }

        // chữ manga: phóng to bật ra, viền đen, hơi nghiêng
        float pop = t < .2f ? Mathf.Lerp(1.8f, 1f, t / .2f) : 1f;
        var wp = new Vector2(Mathf.Clamp(c.x + 110f, 130f, uiW - 130f), Mathf.Clamp(c.y - 80f, 90f, UH - 90f));
        GUI.matrix = m * Matrix4x4.TRS(wp, Quaternion.Euler(0, 0, -12f), Vector3.one * pop);
        GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(fade * 2.5f));
        var st = new GUIStyle(stLogo) { fontSize = animeBig ? 54 : 40 };
        var box = new Rect(-150f, -40f, 300f, 80f);
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if (dx != 0 || dy != 0)
                    Text(new Rect(box.x + dx * 3, box.y + dy * 3, box.width, box.height), animeWord, st, Color.black);
        Text(box, animeWord, st, animeCol);
        GUI.matrix = m; GUI.color = old;
    }
}
