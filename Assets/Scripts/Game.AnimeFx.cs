using UnityEngine;

// Hiệu ứng bay của quả cầu theo từng kiểu chạm. Không dùng chữ, cut-in,
// chớp màn hình hay vạch tốc độ manga: chỉ vệt sáng + hạt quanh quả cầu.
public partial class Game
{
    string flightFxKind = "";
    int flightFxHero = -1;
    float flightFxPower, flightFxT, flightFxEmit;
    bool flightFxPerfect;
    bool flightFxGroundDone; // nổ chạm đất chỉ một lần (replay quay chậm càng cần)
    int flightFxSerial; // đồng bộ hiệu ứng bay cho khách online qua snapshot

    // Màu chính/phụ riêng cho từng kiểu đá; ultimate ghi đè theo hero.
    void FlightColors(out Color main, out Color accent)
    {
        if (flightFxHero >= 0)
        {
            switch (flightFxHero)
            {
                case 0: // Sơn Ca — Cúp Gió: cyan gió + trắng
                    main = new Color(.15f, .85f, 1f); accent = Color.white; return;
                case 1: // Hổ Vàng — Mãnh Hổ Lộn Nhào: vàng hổ + cam lửa
                    main = new Color(1f, .72f, .08f); accent = new Color(1f, .38f, .05f); return;
                case 2: // Anh Bảy — Sao Vàng Cắm Sàn: đỏ + vàng sao
                    main = new Color(1f, .16f, .04f); accent = new Color(1f, .80f, .10f); return;
                case 3: // Tiểu Mai — Mai Rơi Cắm Sàn: hồng mai + vàng mai
                    main = new Color(1f, .45f, .60f); accent = new Color(1f, .80f, .20f); return;
                case 4: // Bé Tia Chớp — Gió Lốc: cyan điện + trắng
                    main = new Color(.10f, .80f, 1f); accent = Color.white; return;
                case 5: // Bé Mít — Móc Lửa: hồng + cam vàng
                    main = new Color(1f, .40f, .65f); accent = new Color(1f, .75f, .15f); return;
                case 6: // Cậu Út — Cháy Lưới: đỏ lửa + vàng
                    main = new Color(1f, .22f, .05f); accent = new Color(1f, .85f, .20f); return;
                default: // Chị Đại — Cứu Thần Tốc: ngọc + xanh lá sáng
                    main = new Color(.10f, .95f, .72f); accent = new Color(.55f, 1f, .45f); return;
            }
        }
        switch (flightFxKind)
        {
            case "juggle": case "servejuggle": // tâng: xanh lá mềm
                main = new Color(.35f, 1f, .55f); accent = new Color(.75f, 1f, .85f); break;
            case "receive": case "chest": // đỡ: trắng ngọc nhẹ
                main = new Color(.43f, .78f, 1f); accent = Color.white; break;
            case "block": // chắn lưới: xanh dương
                main = new Color(.27f, .47f, 1f); accent = new Color(.75f, .86f, 1f); break;
            case "rescue": // cứu: ngọc đậm
                main = new Color(.05f, .90f, .70f); accent = new Color(.65f, 1f, .85f); break;
            case "spin": // xoáy: cyan
                main = new Color(.10f, .80f, 1f); accent = new Color(.75f, .95f, 1f); break;
            case "fire": // móc trên không: cam lửa
                main = new Color(1f, .42f, .06f); accent = new Color(1f, .82f, .18f); break;
            case "slam": // đập sàn: đỏ đậm + trắng nóng
                main = new Color(1f, .10f, .05f); accent = new Color(1f, .55f, .12f); break;
            case "jump": // đá nhảy: tím
                main = new Color(.66f, .31f, 1f); accent = new Color(.92f, .78f, 1f); break;
            case "serve": // phát cầu: vàng sáng
                main = new Color(1f, .82f, .22f); accent = Color.white; break;
            case "sweep": // quét ngang: cam vàng quét
                main = new Color(1f, .58f, .08f); accent = new Color(1f, .90f, .35f); break;
            case "cup": // cúp cong: cyan tím gió
                main = new Color(.30f, .75f, 1f); accent = new Color(.72f, .55f, 1f); break;
            case "counter": // phản công sau cứu: ngọc + cam
                main = new Color(.08f, .92f, .62f); accent = new Color(1f, .62f, .12f); break;
            default: // đá thường / gót / chuyền: vàng ấm
                main = new Color(1f, .72f, .18f); accent = new Color(1f, .92f, .55f); break;
        }
        if (flightFxPerfect) accent = Color.white;
    }

    // Texture vệt sáng riêng từng kiểu đá/ultimate (fx_* trong MenuV2)
    string FlightFxTexName()
    {
        if (flightFxHero >= 0)
        {
            int h = flightFxHero % 4; // texture ultimate theo nhóm heroType
            return h == 0 ? "fx_ulti_tia_chop" : h == 1 ? "fx_ulti_be_mit"
                 : h == 2 ? "fx_ulti_cau_ut" : "fx_ulti_chi_dai";
        }
        switch (flightFxKind)
        {
            case "juggle": case "servejuggle": return "fx_juggle";
            case "receive": case "chest": return "fx_receive";
            case "rescue": return "fx_rescue";
            case "block": return "fx_block";
            case "jump": return "fx_jump";
            case "serve": return "fx_serve";
            case "spin": return "fx_spin";
            case "fire": return "fx_hook";
            case "slam": return "fx_slam";
            case "sweep": return "fx_hook";   // chưa có texture riêng: mượn vệt móc
            case "cup": return "fx_spin";     // vệt cong xoáy hợp quỹ đạo cúp
            case "counter": return "fx_rescue";
            default: return "fx_kick";
        }
    }
    string flightFxTexApplied = "";
    void ApplyFlightFxTexture()
    {
        if (shuttleTrail == null || shuttleTrail.material == null) return;
        string n = FlightFxTexName();
        if (n == flightFxTexApplied) return;
        var tex = MenuTex(n);
        if (tex != null) { tex.wrapMode = TextureWrapMode.Clamp; shuttleTrail.material.mainTexture = tex; flightFxTexApplied = n; }
    }

    bool FlightSoft => flightFxKind == "juggle" || flightFxKind == "servejuggle" ||
                       flightFxKind == "receive" || flightFxKind == "chest";

    // Gọi đúng lúc chân chạm cầu (FireKick / chắn lưới). hero >= 0 là ultimate.
    void StartFlightFx(Player p, Vector3 pos, float power, string kind, bool perfect, int hero = -1)
    {
        // Cứu cầu: đỡ/phản công ngay sau dash cứu hoặc trong vòng cứu.
        if (p == me && (kind == "receive" || kind == "chest" || kind == "kick") &&
            (rescuePrimeT > 0f || rescueRingT > 0f) && hero < 0 && heroBuffT <= 0f)
            kind = "rescue";
        // Ultimate của người chơi: mọi cú chạm trong thời gian buff mang màu hero.
        if (hero < 0 && p == me && heroBuffT > 0f) hero = selChar;
        // Chiêu PERFECT của đúng hero (kể cả khách online) là ultimate của họ.
        if (hero < 0 && p != null && perfect &&
            ((kind == "cup" && p.charIdx == 0) ||
             (kind == "fire" && (p.charIdx == 1 || p.charIdx == 5)) ||
             (kind == "slam" && (p.charIdx == 2 || p.charIdx == 3 || p.charIdx == 6)) ||
             (kind == "spin" && p.charIdx == 4) ||
             (kind == "counter" && p.charIdx == 7)))
            hero = p.charIdx;
        flightFxSerial++;
        // Nhớ chiêu kết thúc của đội mình để xét highlight đúng chiêu.
        if (p != null && p.team == 0)
        {
            lastShotKind = kind; lastShotPower = power;
            lastShotHero = hero; lastShotPerfect = perfect;
        }

        flightFxKind = kind;
        flightFxHero = hero;
        flightFxPower = Mathf.Clamp01(power);
        flightFxPerfect = perfect;
        flightFxT = 0f;
        flightFxEmit = 0f;
        flightFxGroundDone = false;
        flightFxTexApplied = "";
        if (shuttleTrail != null) shuttleTrail.Clear();
        EmitFlightImpact(pos, false);
    }

    // Nổ texture + hạt tại điểm chân chạm cầu. Dùng chung cho lúc đánh thật
    // và replay/highlight để hai nơi giống hệt nhau; replay giữ impact lâu
    // hơn một chút vì hình đang quay chậm.
    void EmitFlightImpact(Vector3 pos, bool replay)
    {
        string kind = flightFxKind; int hero = flightFxHero; bool perfect = flightFxPerfect;
        SpawnFx("imp_" + FlightFxTexName().Substring(3), pos,
            FlightSoft ? .7f : hero >= 0 ? 2.2f : 1.3f,
            replay ? (hero >= 0 ? .8f : .55f) : (hero >= 0 ? .45f : .28f), false);
        FlightColors(out Color main, out Color accent);
        int burst = hero >= 0 ? 52 :
            kind == "slam" ? 46 : kind == "fire" || kind == "sweep" ? 40 :
            kind == "spin" || kind == "cup" || kind == "counter" ? 32 :
            kind == "rescue" || kind == "block" ? 30 : FlightSoft ? 12 : 20;
        if (perfect) burst += 22;
        Burst(pos, main, burst, kind == "slam" || kind == "fire" || kind == "sweep" || hero >= 0 ? 4.6f : 2.8f);
        if (kind == "slam" || kind == "fire" || kind == "sweep" || kind == "counter" ||
            kind == "rescue" || kind == "block" || hero >= 0)
            Shockwave(pos, accent, hero >= 0 ? 1.7f : kind == "slam" ? 1.55f : 1.15f);
        if (!replay)
        {
            if (kind == "slam" || hero >= 0) camShake = Mathf.Max(camShake, .16f + .12f * flightFxPower);
            else if (kind == "fire" || kind == "sweep" || kind == "counter") camShake = Mathf.Max(camShake, .12f);
        }
    }

    // Replay/highlight: đặt lại đúng hiệu ứng chiêu đã ghi (kind/hero/lực/
    // PERFECT) mà không qua biến đổi theo trạng thái hiện tại như lúc đánh.
    void SetReplayFlightFx(string kind, int hero, float power, bool perfect)
    {
        flightFxKind = kind ?? "";
        flightFxHero = hero;
        flightFxPower = Mathf.Clamp01(power);
        flightFxPerfect = perfect;
        flightFxT = .3f; // khung đầu có thể đang bay dở sau cú chạm
        flightFxEmit = 0f;
        flightFxGroundDone = false;
        flightFxTexApplied = "";
    }

    // Chân chạm cầu trong replay: phát lại impact + vòng cast ultimate.
    void ReplayFlightFx(string kind, int hero, float power, bool perfect, Vector3 pos)
    {
        SetReplayFlightFx(kind, hero, power, perfect);
        flightFxT = 0f;
        if (shuttleTrail != null) shuttleTrail.Clear();
        if (flightFxKind == "") return;
        EmitFlightImpact(pos, true);
        if (hero >= 0 && !replayCastDone)
        {
            replayCastDone = true;
            SpawnFx(hero % 4 == 0 ? "cast_ulti_tia_chop" : hero % 4 == 1 ? "cast_ulti_be_mit" :
                    hero % 4 == 2 ? "cast_ulti_cau_ut" : "cast_ulti_chi_dai",
                new Vector3(pos.x, .09f, pos.z), 3.2f, 1.1f, true);
        }
    }

    void ClearFlightFx()
    {
        flightFxKind = "";
        flightFxHero = -1;
        flightFxPerfect = false;
        flightFxEmit = 0f;
        if (shuttleTrail != null) shuttleTrail.emitting = false;
    }

    // Vệt sáng: độ dài/rộng/màu theo kiểu đá + tốc độ thật của cầu.
    void ApplyFlightTrail(float spd)
    {
        if (shuttleTrail == null) return;
        if (flightFxKind == "")
        {
            shuttleTrail.emitting = shuttleLive && spd > 3f;
            shuttleTrail.time = Mathf.Clamp(.24f + spd * .02f, .24f, .5f);
            shuttleTrail.startWidth = Mathf.Clamp(.03f + spd * .007f, .03f, .11f);
            shuttleTrail.startColor = new Color(1f, .85f, .35f, .8f);
            shuttleTrail.endColor = new Color(1f, .45f, .15f, 0f);
            return;
        }
        ApplyFlightFxTexture();
        FlightColors(out Color main, out Color accent);
        float width, time, minSpd;
        if (flightFxHero >= 0) { width = .30f; time = .62f; minSpd = 1.2f; }
        else switch (flightFxKind)
        {
            case "juggle": case "servejuggle": width = .10f; time = .34f; minSpd = .7f; break;
            case "receive": case "chest": width = .12f; time = .36f; minSpd = .8f; break;
            case "rescue": case "block": width = .20f; time = .48f; minSpd = 1.0f; break;
            case "spin": width = .18f; time = .55f; minSpd = 1.4f; break;
            case "fire": width = .30f; time = .58f; minSpd = 1.6f; break;
            case "slam": width = .38f; time = .50f; minSpd = 1.6f; break;
            case "jump": width = .26f; time = .50f; minSpd = 1.6f; break;
            case "serve": width = .16f; time = .46f; minSpd = 1.4f; break;
            case "sweep": width = .30f; time = .52f; minSpd = 1.6f; break;
            case "cup": width = .22f; time = .68f; minSpd = 1.0f; break;
            case "counter": width = .26f; time = .50f; minSpd = 1.6f; break;
            default: width = .14f + .10f * flightFxPower; time = .42f; minSpd = 1.6f; break;
        }
        if (flightFxPerfect) { width *= 1.25f; time *= 1.15f; }
        // Replay/highlight quay chậm: cầu đi chậm nên vệt texture phải rộng
        // và sống lâu hơn mới rõ, không bị cụt như vệt realtime.
        if (cutStage == 2) { width *= 1.35f; time *= 1.6f; }
        shuttleTrail.emitting = spd > minSpd && (shuttleLive || flightFxKind == "servejuggle");
        shuttleTrail.time = time * Mathf.Clamp(.75f + spd * .035f, .75f, 1.25f);
        shuttleTrail.startWidth = width * Mathf.Clamp(.7f + spd * .045f, .7f, 1.3f);
        shuttleTrail.endWidth = 0f;
        main = Color.Lerp(main, Color.white, .65f); // texture fx đã có màu riêng
        main.a = cutStage == 2 ? 1f : FlightSoft ? .72f : .94f;
        accent.a = 0f;
        shuttleTrail.startColor = main;
        shuttleTrail.endColor = accent;
    }

    // Hạt bay theo quả cầu, mỗi kiểu một chuyển động riêng.
    void UpdateFlightFx(float dt)
    {
        if (flightFxKind == "" || dt <= 0f) return;
        flightFxT += dt;
        float spd = shuttleVel.magnitude;
        bool flying = spd > .55f && shuttlePos.y > .14f;
        if (!flying)
        {
            // Chạm đất: đập sàn/móc/ultimate nổ hạt + sóng tại điểm rơi.
            if (!flightFxGroundDone && shuttlePos.y <= .22f && flightFxT > .18f &&
                (flightFxKind == "slam" || flightFxKind == "fire" || flightFxKind == "sweep" ||
                 flightFxKind == "counter" || flightFxHero >= 0))
            {
                flightFxGroundDone = true;
                FlightColors(out Color main, out Color accent);
                var ground = new Vector3(shuttlePos.x, .10f, shuttlePos.z);
                Burst(ground, main, flightFxHero >= 0 ? 64 : 48, 3.6f);
                Shockwave(ground, accent, flightFxHero >= 0 ? 2.5f : 2.1f);
                camShake = Mathf.Max(camShake, .18f);
            }
            // Đỉnh quỹ đạo tâng cầu gần như đứng yên nhưng vẫn đang bay: chỉ tắt
            // khi cầu chạm đất hoặc hiệu ứng đã quá lâu.
            // Trong replay giữ hiệu ứng tới hết cảnh (FinishPoint mới xóa),
            // tránh vệt sáng tắt giữa highlight.
            if (cutStage != 2 && ((shuttlePos.y <= .22f && flightFxT > .25f) || flightFxT > 2.4f))
                ClearFlightFx();
            return;
        }
        if (auraPs == null) BuildAura();
        FlightColors(out Color col, out Color acc);
        Vector3 fwd = shuttleVel / spd;
        Vector3 side = Vector3.Cross(Vector3.up, fwd);
        if (side.sqrMagnitude < .01f) side = Vector3.right; else side.Normalize();
        Vector3 up2 = Vector3.Cross(fwd, side).normalized;

        float rate;
        if (flightFxHero >= 0) rate = 120f;
        else switch (flightFxKind)
        {
            case "juggle": case "servejuggle": rate = 24f + 42f * flightFxPower; break;
            case "receive": case "chest": rate = 34f; break;
            case "rescue": case "block": rate = 72f; break;
            case "spin": rate = 100f; break;
            case "fire": rate = 118f; break;
            case "slam": rate = 138f; break;
            case "serve": rate = 52f; break;
            case "sweep": rate = 118f; break;
            case "cup": rate = 84f; break;
            case "counter": rate = 108f; break;
            default: rate = 34f + 66f * flightFxPower; break;
        }
        if (flightFxPerfect) rate *= 1.45f;
        flightFxEmit += dt * rate;

        for (; flightFxEmit >= 1f; flightFxEmit--)
        {
            float ph = flightFxT * 26f + flightFxEmit * 2.4f;
            Vector3 off, vel;
            float size, life;
            Color c = (flightFxEmit % 3f < 1f) ? acc : col;

            if (flightFxHero % 4 == 0 || flightFxKind == "cup")
            {   // Cúp Gió/cúp cầu: tia cyan giật ngang như gió cắt cong
                float zig = Mathf.Sin(ph * 3.1f) > 0 ? 1f : -1f;
                off = side * zig * Random.Range(.10f, .24f) + up2 * Random.Range(-.08f, .08f);
                vel = -fwd * 2.4f + side * zig * 1.5f;
                size = Random.Range(.07f, .15f); life = .26f;
            }
            else if (flightFxHero % 4 == 1 || flightFxKind == "fire" || flightFxKind == "sweep")
            {   // Móc/quét: lửa vàng cam bốc lên sau cầu
                off = -fwd * Random.Range(.04f, .16f) + Random.insideUnitSphere * .07f;
                vel = -fwd * 1.1f + Vector3.up * Random.Range(.7f, 1.6f) + Random.insideUnitSphere * .35f;
                size = Random.Range(.11f, .23f); life = .34f;
            }
            else if (flightFxHero % 4 == 2 || flightFxKind == "slam")
            {   // Đập sàn/Sao Vàng: than đỏ vàng rơi xuống
                off = -fwd * Random.Range(.02f, .14f) + Random.insideUnitSphere * .09f;
                vel = -fwd * 1.5f + Vector3.down * Random.Range(.8f, 2.0f) + Random.insideUnitSphere * .45f;
                size = Random.Range(.10f, .24f); life = .38f;
            }
            else if (flightFxHero % 4 == 3 || flightFxKind == "rescue" || flightFxKind == "block" ||
                     flightFxKind == "counter")
            {   // Cứu cầu: vòng ngọc xoay quanh cầu
                off = (side * Mathf.Cos(ph) + up2 * Mathf.Sin(ph)) * .24f;
                vel = (side * -Mathf.Sin(ph) + up2 * Mathf.Cos(ph)) * 1.15f - fwd * .35f;
                size = Random.Range(.08f, .16f); life = .40f;
            }
            else switch (flightFxKind)
            {
                case "juggle": case "servejuggle":
                    // Tâng: hạt xanh mềm nổi lên quanh đế cầu, cao theo lực giữ
                    off = new Vector3(Random.Range(-.13f, .13f), -.08f, Random.Range(-.13f, .13f));
                    vel = Vector3.up * Random.Range(.35f, .75f + flightFxPower) + Random.insideUnitSphere * .12f;
                    size = Random.Range(.05f, .11f); life = .48f;
                    break;
                case "receive": case "chest":
                    // Đỡ: quầng trắng ngọc tản nhẹ
                    off = Random.insideUnitSphere * .14f;
                    vel = Random.insideUnitSphere * .35f + Vector3.up * .35f;
                    size = Random.Range(.06f, .12f); life = .42f;
                    break;
                case "spin":
                    // Xoáy: hạt chạy vòng xoắn quanh trục bay
                    off = (side * Mathf.Cos(ph * 1.35f) + up2 * Mathf.Sin(ph * 1.35f)) * .23f;
                    vel = (side * -Mathf.Sin(ph * 1.35f) + up2 * Mathf.Cos(ph * 1.35f)) * 1.7f - fwd * .8f;
                    size = Random.Range(.07f, .14f); life = .32f;
                    break;
                default:
                    // Đá thường/giao cầu: vệt vàng + tia nhỏ ngược hướng bay
                    off = -fwd * Random.Range(.03f, .12f) + Random.insideUnitSphere * .055f;
                    vel = -fwd * Random.Range(.8f, 1.8f) + Random.insideUnitSphere * .28f;
                    size = Random.Range(.055f, .12f); life = .28f;
                    break;
            }
            if (flightFxPerfect && Random.value < .35f) c = Color.white;
            Spark(shuttlePos + off, vel, c, size, life);
        }
    }
}
