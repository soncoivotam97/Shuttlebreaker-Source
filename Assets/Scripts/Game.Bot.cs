using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// Bot AI tách từ Game.cs (hướng dẫn sửa game bước 6): profile độ khó,
// dự đoán điểm đón, di chuyển, đỡ/tâng/skill/đập. Partial class nên dùng
// chung state với Game.cs, không đổi hành vi.
public partial class Game
{
    // Báo trước đập lửa của bot đối thủ 0.30s: vòng chân phát sáng,
    // banner cảnh báo và vòng đỏ điểm rơi (Game.cs vẽ aimRing).
    Player botWarnPlayer; float botWarnT; Vector3 botWarnTarget;
    float botWarnPower; string botWarnKind = ""; bool botWarnUlti;
    void ClearBotWarn()
    {
        botWarnPlayer = null; botWarnT = 0f; botWarnKind = ""; botWarnUlti = false;
    }
    void UpdateBotWarn(float dt)
    {
        if (botWarnPlayer == null || botWarnT <= 0f) return;
        if (PointLocked || phase != "rally" || !players.Contains(botWarnPlayer))
        { ClearBotWarn(); return; }
        botWarnT -= dt;
        if (botWarnT > 0f) return;
        var p = botWarnPlayer; var target = botWarnTarget;
        float power = botWarnPower; string kind = botWarnKind; bool ulti = botWarnUlti;
        ClearBotWarn();
        if (ulti)
        {
            botHype = 0; bannerT = 0f; camShake = .2f;
            hitstopT = .045f; Time.timeScale = .08f;
        }
        if (kind == "fire" || kind == "slam") p.jumpV = 3.5f * p.jumpStat;
        else if (kind == "sweep" || kind == "cup") p.jumpV = 2.8f * p.jumpStat;
        DoKick(p, target, power, kind, ulti ? p.charIdx : -1, "",
               ulti ? "ultimate" : "");
    }
    public struct BotProfile
    {
        public float aggression, spinUsage, perfectChance;
        public int setupTouches;
    }
    BotProfile BotProf(Player p)
    {
        var pr = new BotProfile
        {
            aggression = selDiff == 0 ? .18f : selDiff == 1 ? .40f : .78f,
            spinUsage = selDiff == 0 ? .05f : selDiff == 1 ? .22f : .56f,
            perfectChance = selDiff == 0 ? .08f : selDiff == 1 ? .28f : .75f,
            setupTouches = selDiff == 0 ? 2 : 1,
        };
        if (HeroTypeOf(p.charIdx) == 0) { pr.spinUsage *= 1.6f; pr.aggression *= .9f; }        // Sơn Ca: cúp/xoáy kiểm soát
        else if (HeroTypeOf(p.charIdx) == 3) { pr.aggression *= .68f; pr.perfectChance += .06f; } // Tiểu Mai: cứu chắc, kiểm soát
        else if (HeroTypeOf(p.charIdx) == 1) { pr.aggression *= 1.28f; pr.spinUsage *= .7f; pr.perfectChance += .10f; } // Hổ Vàng: ép móc
        else { pr.aggression *= 1.18f; pr.spinUsage *= .65f; pr.perfectChance += .06f; } // Anh Bảy: ép đập sàn
        pr.aggression = Mathf.Clamp01(pr.aggression);
        pr.spinUsage = Mathf.Clamp01(pr.spinUsage);
        pr.perfectChance = Mathf.Clamp01(pr.perfectChance);
        return pr;
    }

    float AiMaxSpeed(Player p)
    {
        // tốc độ thật theo độ khó (không còn cap nhân chồng làm bot teleport)
        float baseSp = selDiff == 0 ? 2.8f : selDiff == 1 ? 3.6f : 5.10f;
        float slow = fireZoneT > 0 && p.team != fireZoneTeam && Vector2.Distance(new Vector2(p.pos.x,p.pos.z), new Vector2(fireZonePos.x,fireZonePos.z)) < 1.25f ? .45f : 1f; // vùng sao Anh Bảy làm chậm đội đối thủ
        return baseSp * hotAiSpeedMul * p.speedStat * (p.isMate ? .94f : 1f) * slow;
    }
    float AiAccel(Player p) { return (selDiff == 0 ? 11f : selDiff == 1 ? 16f : 27f) * p.speedStat; }
    float AiReact(Player p) { return (selDiff == 0 ? .36f : selDiff == 1 ? .22f : .07f) * (p.isMate ? .8f : 1f); }
    float AiReadErr(Player p)
    {
        float e = selDiff == 0 ? .50f : selDiff == 1 ? .28f : .07f;
        e += Mathf.Clamp01(shuttleVel.magnitude / 11f) * .10f + Mathf.Abs(curveAmt) * .02f;
        return e * (p.isMate ? .55f : 1f);
    }
    float Gauss(float sd) { return (UnityEngine.Random.value + UnityEngine.Random.value - 1f) * sd * 1.4f; }

    // Chọn điểm đón dọc quỹ đạo mà bot thật sự chạy kịp: ưu tiên cầu cao
    // 0.72–1.05m (tầm chân/ngực đẹp), nếu không kịp thì lấy điểm thấp/muộn
    // nhất để cứu sát đất thay vì đứng chờ ở điểm rơi.
    Vector3 PredictInterceptFor(Player p, out float tHit, out float hitY)
    {
        Vector3 q = shuttlePos, v = shuttleVel; float dt = 1f / 60f, t = 0, magT = magnusT;
        float forward = p.team == 0 ? -1f : 1f;
        float maxSp = Mathf.Max(1f, AiMaxSpeed(p));
        Vector3 best = PredictLanding(out float tLand); float bestT = tLand, bestY = .35f, bestScore = 999f;
        for (int i = 0; i < 360; i++)
        {
            StepShuttle(ref q, ref v, dt, curveAmt, ref magT); t += dt;
            bool mySide = p.team == 0 ? q.z > .12f : q.z < -.12f;
            if (mySide && v.y < .35f && q.y >= .30f && q.y <= 1.48f)
            {
                var body = new Vector3(q.x, 0, q.z - forward * .30f);
                float dist = Vector2.Distance(new Vector2(p.pos.x, p.pos.z),
                                              new Vector2(body.x, body.z));
                // thời gian chạy thật: reaction + tăng tốc + hãm tới điểm đón
                float travel = AiReact(p) + dist / maxSp + maxSp / (2f * AiAccel(p));
                float slack = t - travel;
                float score = slack >= -.04f
                    ? Mathf.Abs(q.y - .88f) * 1.45f + t * .07f - Mathf.Min(slack, .55f) * .18f
                    : 10f + Mathf.Abs(slack) * 2.2f - t * .25f + Mathf.Abs(q.y - .45f) * .35f;
                if (score < bestScore)
                { bestScore = score; best = new Vector3(q.x, 0, q.z); bestT = t; bestY = q.y; }
            }
            if (q.y <= .12f) break;
        }
        tHit = bestT; hitY = bestY;
        return best;
    }

    Vector3 AiReadyPos(Player p)
    {
        float dir = p.team == 0 ? 1f : -1f;
        float depth = Doubles ? (Mathf.Abs(p.home.z) < 2.1f ? 1.62f : 3.12f) : 2.62f;
        var dest = new Vector3(p.home.x, 0, dir * depth);
        // đứng lệch theo vị trí người chơi + cầu để che góc sớm (split-step)
        if (p.team == 1 && me != null)
            dest.x += Mathf.Clamp(me.pos.x * .28f + shuttlePos.x * .16f, -.85f, .85f);
        else
            dest.x += Mathf.Clamp(shuttlePos.x * .18f, -.6f, .6f);
        if (Doubles) dest.x += (p.home.x >= 0 ? .38f : -.38f);
        if (p.team == 1 && myShotsSeen >= 3 && selDiff > 0)
        {
            int bestZ = 0; float bestV = 0;
            for (int zi = 0; zi < 6; zi++)
                if (zonePref[zi] > bestV) { bestV = zonePref[zi]; bestZ = zi; }
            float zx = (bestZ % 3 - 1) * 1.22f;
            float zz = bestZ / 3 == 0 ? -1.62f : -3.28f;
            float wgt = selDiff == 2 ? .42f : .26f;
            dest.x = Mathf.Lerp(dest.x, zx, wgt);
            dest.z = Mathf.Lerp(dest.z, zz, wgt * .75f);
        }
        return dest;
    }
    // Chọn góc trống nhất sân đối thủ: chấm điểm lưới ứng viên theo khoảng
    // cách tới đối thủ gần nhất, trừ rủi ro ra ngoài theo độ khó/lực.
    Vector3 OpenTarget(Player p, float power)
    {
        // Chấm điểm theo margin thời gian: đối thủ chạy tới điểm đó mất bao
        // lâu so với thời gian cầu bay — góc "trống" thật, không chỉ xa hình học.
        float dir = p.team == 0 ? -1 : 1;
        var foes = players.FindAll(q => q.team != p.team);
        float bestScore = -999f; Vector3 best = new Vector3(0, .05f, dir * 3f);
        float[] xs = { -1.85f, -1.3f, -.7f, 0f, .7f, 1.3f, 1.85f };
        float[] zs = { .8f, 1.5f, 2.3f, 3.1f, 3.8f, 4.05f };
        float noise = selDiff == 0 ? .50f : selDiff == 1 ? .25f : .10f;
        int lead = p.team == 1 ? scoreAi - scoreMe : scoreMe - scoreAi;
        foreach (float x in xs) foreach (float z in zs)
        {
            var cand = new Vector3(x, .05f, dir * z);
            float dist = Vector2.Distance(new Vector2(p.pos.x, p.pos.z), new Vector2(x, dir * z));
            float flight = Mathf.Clamp(dist / (4.6f + power * 3.2f), .5f, 1.3f);
            float margin = 9f;
            foreach (var f in foes)
            {
                var fp = f.pos + f.vel * flight * .7f;
                fp.x = Mathf.Clamp(fp.x, -2.5f, 2.5f); fp.z = Mathf.Clamp(fp.z, -4.7f, 4.7f);
                float travel = .18f + Vector2.Distance(new Vector2(fp.x, fp.z),
                                                        new Vector2(cand.x, cand.z)) / 3.6f;
                margin = Mathf.Min(margin, travel - flight);
            }
            float score = margin * 1.6f - Mathf.Abs(x) * .08f - Mathf.Abs(z - 2.9f) * .05f
                        + UnityEngine.Random.Range(0f, noise);
            var foe0 = foes.Count > 0 ? foes[0] : null;
            if (foe0 != null)
            {
                float foeDepth = Mathf.Abs(foe0.pos.z);
                if (foeDepth > 3.1f && z < 1.7f) score += .45f;   // thả ngắn khi đối thủ sâu
                if (foeDepth < 1.5f && z > 3.4f) score += .45f;   // lốp sâu khi đối thủ áp lưới
                if (Mathf.Abs(foe0.vel.x) > .8f && Mathf.Sign(x - foe0.pos.x) != Mathf.Sign(foe0.vel.x))
                    score += .35f;                                  // đánh ngược đà chạy
            }
            if (hasLastBotTarget && p.team == 1 &&
                Vector2.Distance(new Vector2(lastBotTarget.x, lastBotTarget.z),
                                 new Vector2(cand.x, cand.z)) < .8f)
                score -= selDiff == 2 ? .45f : .25f;                // không lặp góc
            if (lead >= 3 && (Mathf.Abs(x) > 1.6f || z > 3.85f)) score -= .4f;
            if (lead <= -3 && Mathf.Abs(x) > 1.4f) score += .25f;
            if (power > .85f && (Mathf.Abs(x) > 1.65f || z > 3.9f)) score -= .3f;
            if (score > bestScore) { bestScore = score; best = cand; }
        }
        return best;
    }

    void UpdateAI(float dt)
    {
        foreach (var q in players) q.aiSkillCd -= dt;
        UpdateBotWarn(dt);
        foreach (var q in players)
        {
            if (!q.isAI && dt > 0) q.vel = Vector3.Lerp(q.vel, (q.pos - q.prevPos) / dt, .35f);
            q.prevPos = q.pos;
        }
        if (PointLocked) { MoveAIHome(dt); return; }
        // Đang chờ chân chạm cầu: bot KHÔNG đọc điểm ngắm, chỉ đứng thế chờ.
        // Cầu rời chân rồi mới đoán quỹ đạo (sau thời gian phản xạ).
        if (pendPlayer != null)
        {
            foreach (var p in players)
            {
                if (!p.isAI) continue;
                Vector3 dest = pendPlayer == p && p.aiPlanPos != Vector3.zero ? p.aiPlanPos : AiReadyPos(p);
                float mul = pendPlayer == p ? .8f : .55f;
                bool attack = pendPlayer.team != p.team && pendKind != "receive" && pendKind != "chest" &&
                    pendKind != "juggle" && pendKind != "servejuggle" && pendKind != "pass";
                if (attack)
                {
                    if (!p.aiGuessed) // đoán 1 lần cho mỗi cú vung chân
                    {
                        p.aiGuessed = true; p.aiFooled = false; p.aiGuessX = 0;
                        if (Mathf.Abs(pendTarget.x) > .5f)
                        {
                            float hitRate = selDiff == 0 ? .50f : selDiff == 1 ? .65f : .80f;
                            if (pendKind == "spin" || pendKind == "heel" || pendKind == "cup" ||
                                pendKind == "sweep") hitRate -= .15f; // đòn khó đọc: cong/quét ngang
                            p.aiFooled = UnityEngine.Random.value > hitRate;
                            p.aiGuessX = Mathf.Sign(pendTarget.x) * (p.aiFooled ? -.7f : .7f);
                        }
                    }
                    dest.x += p.aiGuessX;
                    mul = .9f;
                }
                MovePlayerToward(p, dest, dt, mul);
            }
            return;
        }
        foreach (var p in players) p.aiGuessed = false;
        if (phase != "rally" || !shuttleLive)
        {
            foreach (var p in players)
                if (p.isAI) MovePlayerToward(p, AiReadyPos(p), dt, .55f);
            return;
        }
        var landing = PredictLanding(out float tLand);
        int targetTeam = landing.z > 0 ? 0 : 1;
        bool landingOut = Mathf.Abs(landing.x) > 2.23f || Mathf.Abs(landing.z) > 4.43f;
        foreach (var p in players)
        {
            if (!p.isAI) continue;
            bool mine = p.team == targetTeam &&
                (lastTouchTeam != p.team || shuttleVel.y < 1.2f ||
                 (p.team == 0 ? shuttlePos.z > 0 : shuttlePos.z < 0));
            // Cầu rõ ràng ra ngoài: để rơi (không lao theo biếu chạm)
            if (mine && landingOut && lastTouchTeam != p.team &&
                (selDiff > 0 || Mathf.Abs(landing.z) > 4.6f))
            {
                bool clearlyOut = Mathf.Abs(landing.x) > 2.38f || Mathf.Abs(landing.z) > 4.60f;
                float dLand = Vector2.Distance(new Vector2(p.pos.x, p.pos.z),
                                               new Vector2(landing.x, landing.z));
                if (clearlyOut || dLand > .9f) { mine = false; p.aiLetOut = true; }
            }
            if (mine && Doubles)
            {
                var partner = players.Find(q => q.team == p.team && q != p);
                if (partner != null && partner.isAI)
                {
                    var pInt = PredictInterceptFor(partner, out float ptHit, out _);
                    var mInt = PredictInterceptFor(p, out float mtHit, out _);
                    float myCost = Vector2.Distance(new Vector2(p.pos.x, p.pos.z),
                        new Vector2(mInt.x, mInt.z)) / AiMaxSpeed(p) + AiReact(p);
                    float paCost = Vector2.Distance(new Vector2(partner.pos.x, partner.pos.z),
                        new Vector2(pInt.x, pInt.z)) / AiMaxSpeed(partner) + AiReact(partner);
                    if (paCost < myCost - .12f) mine = false; // ai tới kịp hơn thì đỡ
                }
                if (p.isMate && me != null)
                {
                    var mInt2 = PredictInterceptFor(p, out _, out _);
                    float meDist = Vector2.Distance(new Vector2(me.pos.x, me.pos.z),
                                                    new Vector2(mInt2.x, mInt2.z));
                    float myDist = Vector2.Distance(new Vector2(p.pos.x, p.pos.z),
                                                    new Vector2(mInt2.x, mInt2.z));
                    if (meDist < 1.05f || meDist < myDist - .35f) mine = false; // nhường người chơi
                }
            }
            Vector3 dest; float speedMul = .55f;
            if (mine)
            {
                // Lên kế hoạch đón 1 lần rồi cam kết; chỉ replan khi điểm rơi
                // lệch hẳn (>0.22m) — dest không nhảy mỗi frame gây giật.
                p.aiReplanT -= dt;
                bool needPlan = !p.aiHasPlan;
                if (!needPlan && p.aiReplanT <= 0)
                {
                    var chk = PredictInterceptFor(p, out _, out _);
                    if (Vector2.Distance(new Vector2(chk.x, chk.z),
                                         new Vector2(p.aiRawPos.x, p.aiRawPos.z)) > .22f)
                        needPlan = true;
                    p.aiReplanT = .14f;
                }
                if (needPlan)
                {
                    var intercept = PredictInterceptFor(p, out float tHit, out float hitY);
                    // Sai số, willMiss và reaction chỉ tính 1 lần cho mỗi cú đánh
                    if (!p.aiHasPlan)
                    {
                        float err = AiReadErr(p);
                        p.aiErrX = Gauss(err * .55f); p.aiErrZ = Gauss(err * .38f);
                        float missChance = (selDiff == 0 ? .22f : selDiff == 1 ? .10f : .008f)
                            + Mathf.Clamp01(shuttleVel.magnitude / 11f) * .02f;
                        if (p.isMate) missChance *= .45f;
                        p.aiWillMiss = UnityEngine.Random.value < missChance;
                        if (p.aiWillMiss) { p.aiErrX *= 1.6f; p.aiErrZ *= 1.6f; }
                        p.aiReactT = AiReact(p) + (p.aiFooled ? .08f : 0f); // bị lừa: mất nhịp
                        p.aiFooled = false;
                    }
                    p.aiRawPos = intercept;
                    float forward = p.team == 0 ? -1f : 1f;
                    p.aiPlanPos = new Vector3(intercept.x + p.aiErrX, 0,
                                              intercept.z + p.aiErrZ - forward * .30f);
                    p.aiPlanT = tHit; p.aiPlanY = hitY; p.aiHasPlan = true;
                    p.aiDecided = true;
                }
                p.aiPlanT -= dt; p.aiReactT -= dt;
                dest = p.aiPlanPos;
                float dist = Vector2.Distance(new Vector2(p.pos.x, p.pos.z),
                                              new Vector2(dest.x, dest.z));
                float slack = p.aiPlanT - dist / AiMaxSpeed(p);
                speedMul = p.aiReactT > 0 ? .30f
                    : slack < .05f ? 1f : slack < .35f ? .85f : .62f;
                if (p.aiWillMiss) speedMul *= .9f;
                // Cầu thấp sát người: lao thẳng cứu, bỏ plan cũ
                float dShuttle = Vector2.Distance(new Vector2(p.pos.x, p.pos.z),
                                                  new Vector2(shuttlePos.x, shuttlePos.z));
                if (shuttlePos.y < .60f && shuttleVel.y < 0 && dShuttle < 1.45f &&
                    (p.team == 0 ? shuttlePos.z > -.1f : shuttlePos.z < .1f))
                {
                    float forward = p.team == 0 ? -1f : 1f;
                    dest = new Vector3(shuttlePos.x, 0, shuttlePos.z - forward * .24f);
                    speedMul = 1f;
                }
            }
            else
            {
                p.aiHasPlan = false;
                // Chắn lưới chủ động: đối thủ dựng bóng cao gần lưới thì bot
                // áp sát lưới đón điểm cầu qua, không đứng sâu chờ.
                bool blockSetup = p.team == 1 && lastTouchTeam == 0 &&
                    shuttlePos.z > -.2f && shuttlePos.z < 1.9f && shuttlePos.y > 1.05f &&
                    selDiff > 0;
                dest = blockSetup
                    ? new Vector3(Mathf.Clamp(shuttlePos.x, -1.8f, 1.8f), 0, -.85f)
                    : AiReadyPos(p);
                speedMul = blockSetup ? .9f : .55f;
            }
            MovePlayerToward(p, dest, dt, speedMul);
            if (mine)
            {
                float d = Vector2.Distance(new Vector2(p.pos.x, p.pos.z),
                                           new Vector2(shuttlePos.x, shuttlePos.z));
                bool mySide = p.team == 0 ? shuttlePos.z > -.55f : shuttlePos.z < .55f;
                float reach = shuttlePos.y < .52f ? .98f :
                              shuttlePos.y < 1.12f ? .88f :
                              shuttlePos.y < 1.48f ? .76f : .64f;
                if (HeroTypeOf(p.charIdx) == 3) reach *= 1.12f;
                bool emergency = shuttlePos.y <= .62f && shuttleVel.y < .2f && d <= 1.05f;
                // Chỉ chạm trong cửa sổ kế hoạch / cầu đang rơi tầm đẹp,
                // không vung chân ở rìa reach khi đang lao (trông rất ngu).
                bool inWindow = p.aiPlanT < .30f && shuttleVel.y < 1.35f &&
                                shuttlePos.y >= .30f && shuttlePos.y <= 1.58f;
                bool balanced = p.aiVel.magnitude < AiMaxSpeed(p) * .92f;
                bool canStrike = (!p.aiWillMiss || emergency || d <= .52f) &&
                                 (inWindow || emergency) && (balanced || emergency || d <= .55f);
                // cầu mình vừa đỡ đang rơi sát người thì phải đá tiếp, không đứng nhìn
                bool mustFollow = lastTouchTeam == p.team && shuttleVel.y < 0f &&
                                  shuttlePos.y <= 1.0f && d <= 1.2f;
                if (p != botWarnPlayer && mySide && shuttlePos.y >= .14f &&
                    !(p.aiWillMiss && selDiff < 2 && !p.isMate) &&
                    (mustFollow || (canStrike && d < reach)))
                {
                    if (emergency && d > .70f)
                    {
                        p.faceTarget = Mathf.Atan2(shuttlePos.x - p.pos.x,
                                                   shuttlePos.z - p.pos.z) * Mathf.Rad2Deg;
                        p.moveAmt = 1f;
                    }
                    AIStrike(p);
                    continue;
                }
            }
            // Chắn lưới: nhảy đúng lúc cầu qua lưới gần người, 1 lần/cú
            if (p.team == 1 && lastTouchTeam == 0 && lastBlockRally != rallyHits &&
                Mathf.Abs(p.pos.z) < 1.25f && shuttlePos.z < .45f && shuttlePos.z > -1.05f &&
                shuttlePos.y > 1.12f && shuttleVel.z < -2.6f &&
                Vector2.Distance(new Vector2(p.pos.x, p.pos.z),
                                 new Vector2(shuttlePos.x, shuttlePos.z)) < .88f)
            {
                lastBlockRally = rallyHits;
                if (UnityEngine.Random.value < (selDiff == 0 ? .10f : selDiff == 1 ? .38f : .88f))
                {
                    PlayClip(p, "block"); p.jumpV = 3.1f * p.jumpStat;
                    var bt = OpenTarget(p, .6f);
                    shuttleVel = new Vector3((bt.x - shuttlePos.x) * .9f, 1.35f, 2.7f);
                    curveAmt = 0; magnusT = 0; lastTouchTeam = 1; touches = 1;
                    foreach (var q in players) { q.aiDecided = false; q.aiHasPlan = false; }
                    banner = LS("MÁY CHẮN LƯỚI!", "BOT NET BLOCK!"); bannerT = 1.1f; bannerCol = Color.white;
                    KickSound(false, .8f);
                }
            }
        }
    }

    void MoveAIHome(float dt)
    {
        foreach (var p in players)
            if (p.isAI) MovePlayerToward(p, AiReadyPos(p), dt, .55f);
    }
    void MovePlayerToward(Player p, Vector3 dest, float dt, float speedMul)
    {
        // Chuyển động có gia tốc + hãm khi tới nơi: không lao full tốc rồi
        // dừng đột ngột/đảo hướng giật cục như bản cũ.
        dest.x = Mathf.Clamp(dest.x, -2.5f, 2.5f);
        dest.z = p.team == 0 ? Mathf.Clamp(dest.z, .25f, 4.7f) : Mathf.Clamp(dest.z, -4.7f, -.25f);
        p.aiDest = dest;
        Vector3 delta = dest - p.pos; delta.y = 0;
        float dist = delta.magnitude;
        float accel = AiAccel(p);
        float brakeSp = Mathf.Sqrt(2f * accel * dist) + .12f;
        float wantSp = Mathf.Min(AiMaxSpeed(p) * Mathf.Clamp01(speedMul), brakeSp);
        Vector3 wantVel = dist > .035f ? delta.normalized * wantSp : Vector3.zero;
        Vector3 dv = wantVel - p.aiVel; dv.y = 0;
        if (dv.magnitude > accel * dt) dv = dv.normalized * accel * dt;
        p.aiVel += dv;
        p.pos += p.aiVel * dt;
        p.pos.x = Mathf.Clamp(p.pos.x, -2.55f, 2.55f);
        p.pos.z = p.team == 0 ? Mathf.Clamp(p.pos.z, .22f, 4.75f)
                              : Mathf.Clamp(p.pos.z, -4.75f, -.22f);
        p.vel = p.aiVel;
        float spd = p.aiVel.magnitude;
        p.moveAmt = Mathf.Lerp(p.moveAmt, Mathf.Clamp01(spd / 3.6f), dt * 9);
        if (spd > .9f)
            p.faceTarget = Mathf.Atan2(p.aiVel.x, p.aiVel.z) * Mathf.Rad2Deg;
    }

    void AIStrike(Player p)
    {
        if (PointLocked) return;
        int maxT = maxTouches == 0 ? 99 : maxTouches;
        bool firstTouch = lastTouchTeam != p.team;
        int touchNo = firstTouch ? 1 : touches + 1;
        bool lastChance = touchNo >= maxT;
        float distNet = Mathf.Abs(p.pos.z);
        float dir = p.team == 0 ? -1f : 1f; // hướng về lưới từ sân mình: team1 z âm -> +z
        bool balanced = p.aiVel.magnitude < AiMaxSpeed(p) * .75f;
        bool highBall = shuttlePos.y > 1.18f;
        bool smashChance = highBall && distNet < 2.35f && balanced;
        var prof = BotProf(p);
        bool botUlti = p.team == 1 && botHype >= 100f && highBall && distNet < 2.65f && !lastChance;
        var foe = players.Find(q => q.team != p.team && !q.isMate);
        // Điểm dựng bóng: gần lưới hơn + lệch phía trống, bot chạy tới đó đập
        float openSide = foe != null && foe.pos.x > 0 ? -1f : 1f;
        var setup = new Vector3(
            Mathf.Clamp(p.pos.x * .55f + openSide * .38f, -1.7f, 1.7f), .34f,
            (p.team == 1 ? -1f : 1f) * Mathf.Clamp(distNet - .85f, 1.35f, 2.35f));
        if (firstTouch) // pha mới: chọn số lần tâng trước khi ra skill
        {
            p.aiJuggled = 0;
            p.aiJuggleGoal = selDiff == 0 ? 1 : selDiff == 1 ? UnityEngine.Random.Range(0, 2)
                                                             : UnityEngine.Random.value < .3f ? 1 : 0;
        }
        // đối thủ đang lệch vị trí (dạt biên / đứng quá sâu / áp lưới): đánh ngay
        bool foeStranded = selDiff == 2 && foe != null && shuttlePos.y > .7f &&
            (Mathf.Abs(foe.pos.x) > 1.1f || Mathf.Abs(foe.pos.z) > 3.4f || Mathf.Abs(foe.pos.z) < 1.1f);
        // 1) Chạm đầu: đỡ tới điểm dựng (trừ cơ hội phản công rõ ràng)
        if (firstTouch && !lastChance)
        {
            bool counter = selDiff > 0 && (((smashChance || botUlti) &&
                UnityEngine.Random.value < prof.aggression + (botUlti ? .35f : 0f)) ||
                (selDiff == 2 && foeStranded));
            if (!counter)
            {
                string recv = shuttlePos.y > 1.02f ? "chest" : "receive";
                p.aiPlanPos = new Vector3(setup.x, 0, setup.z - dir * .30f);
                DoKick(p, setup, .36f, recv);
                return;
            }
        }
        // 2) Tâng đủ số lần đã chọn (luôn chừa 1 chạm để đá qua)
        if (!firstTouch && !lastChance && !botUlti && !foeStranded && p.aiJuggled < p.aiJuggleGoal)
        {
            if (p.isMate && UnityEngine.Random.value < .6f)
            {
                var lead = me.pos + me.vel * .45f;
                DoKick(p, new Vector3(lead.x, .34f, lead.z), .42f, "pass");
                return;
            }
            p.aiPlanPos = new Vector3(setup.x, 0, setup.z - dir * .30f);
            p.aiJuggled++;
            // tâng cao để dựng móc/quét/cúp, tâng thấp giữ nhịp kiểm soát
            float jp = UnityEngine.Random.value < (HeroTypeOf(p.charIdx) == 0 ? .45f : .65f) ? .82f : .34f;
            DoKick(p, setup, jp, "juggle");
            return;
        }
        // 3) Tấn công (chạm >=2 bóng đẹp, hoặc chạm cuối): chọn góc theo
        // margin thời gian, lực theo độ cao/khoảng trống, sai số thực thi
        // theo độ khó + độ mất thăng bằng (không random đá ra ngoài nữa).
        float power = Mathf.Clamp01(.46f + (shuttlePos.y - .65f) * .30f +
            (2.6f - Mathf.Min(distNet, 2.6f)) * .07f + rallyHits * .010f);
        power *= .88f + prof.aggression * .28f;
        if (botUlti) power = 1f;
        var target = OpenTarget(p, power);
        bool dropShot = foe != null && Mathf.Abs(foe.pos.z) > 3.15f &&
                        Mathf.Abs(target.z) < 1.7f && distNet < 2.2f;
        if (dropShot) power = .36f;
        float execErr = (selDiff == 0 ? .42f : selDiff == 1 ? .26f : .09f) *
                        (.6f + power * .7f) * (balanced ? 1f : 1.7f) *
                        (1f - prof.perfectChance * .55f);
        if (UnityEngine.Random.value < prof.perfectChance) execErr *= .35f; // cú đá hoàn hảo
        target.x += Gauss(execErr * .5f);
        target.z += Gauss(execErr * .42f) * (p.team == 1 ? 1f : -1f);
        target.x = Mathf.Clamp(target.x, -2.28f, 2.28f);
        target.z = (p.team == 1 ? 1f : -1f) *
                   Mathf.Clamp(Mathf.Abs(target.z), .65f, 4.48f);
        int ht = HeroTypeOf(p.charIdx);
        // Ultimate từng hero: Sơn Ca cúp, Hổ Vàng/Bé Mít móc, Anh Bảy/
        // Tiểu Mai/Cậu Út đập cắm sàn, Bé Tia Chớp xoáy, Chị Đại phản công.
        string kind = botUlti ? (p.charIdx == 0 ? "cup" : p.charIdx == 4 ? "spin"
            : p.charIdx == 7 ? "counter" : ht == 2 || ht == 3 ? "slam" : "fire")
            : dropShot ? "kick"
            : firstTouch && selDiff > 0 && shuttlePos.y < 1.05f ? "counter" // phản công ngay chạm đầu
            : smashChance && power > .66f
                ? (ht == 2 && UnityEngine.Random.value < .55f ? "slam"
                 : ht == 0 && UnityEngine.Random.value < .45f ? "cup"
                 : distNet < 2.1f && UnityEngine.Random.value < .30f ? "sweep" : "fire")
            : selDiff > 0 && (Mathf.Abs(target.x) > 1.2f || ht == 0) &&
              UnityEngine.Random.value < prof.spinUsage
                ? (ht == 0 && highBall && UnityEngine.Random.value < .5f ? "cup" : "spin") : "kick";
        if (kind == "cup") { power = Mathf.Clamp(power, .52f, .68f); target.z = (p.team == 1 ? 1f : -1f) * UnityEngine.Random.Range(1.4f, 3.6f); } // cúp: độ sâu khó đoán
        if (kind == "sweep") power = Mathf.Max(power, .80f);
        if (kind == "counter") power = Mathf.Max(power, .82f);
        if (kind == "slam") power = Mathf.Max(power, .92f);
        // Skill kết thúc pha tâng, có hồi chiêu
        if (!botUlti && !firstTouch && p.aiSkillCd <= 0)
        {
            p.aiSkillCd = selDiff == 0 ? 16f : selDiff == 1 ? 10f : 4f;
            if (shuttlePos.y > .9f && distNet < 2.6f)
            {
                kind = ht == 0 ? "cup" : ht == 2 ? "slam"
                     : UnityEngine.Random.value < .35f ? "sweep" : "fire";
                power = kind == "cup" ? .62f : 1f;
            }
            else if (foe != null && Mathf.Abs(foe.pos.z) > 3f)
            { kind = "heel"; power = .36f; target.z = (p.team == 1 ? 1f : -1f) * 1.1f; }
            else
            { kind = "spin"; power = Mathf.Max(power, .7f); }
            // Không banner tên chiêu: vệt/hạt của quả cầu tự thể hiện kiểu đá.
        }
        // Cầu sẽ quá thấp sau 0.30s báo trước: đá thường ngay, khỏi hụt
        if (p.team == 1 && (kind == "fire" || kind == "slam") &&
            shuttlePos.y + shuttleVel.y * .3f + .5f * Grav * .09f < .3f)
        {
            kind = "kick"; botUlti = false; bannerT = 0f;
        }
        if (p.team == 1) { lastBotTarget = target; hasLastBotTarget = true; }
        // Bước 5: đập lửa của bot đối thủ phải báo trước 0.30s. Trong lúc
        // chờ, cầu vẫn rơi tự nhiên và người chơi chạy tới vòng đỏ.
        if (p.team == 1 && (kind == "fire" || kind == "slam" || botUlti) && botWarnPlayer == null)
        {
            botWarnPlayer = p; botWarnT = .30f; botWarnTarget = target;
            botWarnPower = power; botWarnKind = kind; botWarnUlti = botUlti;
            banner = botUlti ? LS("⚠ MÁY SẮP TUNG ULTIMATE!", "⚠ BOT ULTIMATE INCOMING!") : kind == "slam" ? LS("⚠ MÁY SẮP ĐẬP SÀN!", "⚠ BOT FLOOR SLAM INCOMING!") : LS("⚠ MÁY SẮP SIÊU MÓC!", "⚠ BOT SUPER HOOK INCOMING!");
            bannerT = .34f; bannerCol = new Color(1f, .42f, .12f);
            return;
        }
        if (botUlti)
        {
            botHype = 0; bannerT = 0f; camShake = .2f;
            hitstopT = .045f; Time.timeScale = .08f; // hitstop khoảnh khắc ulti
        }
        if (kind == "fire" || kind == "slam") p.jumpV = 3.5f * p.jumpStat;
        else if (kind == "sweep" || kind == "cup") p.jumpV = 2.8f * p.jumpStat;
        DoKick(p, target, power, kind, botUlti ? ht : -1, "", botUlti ? "ultimate" : "");
    }
}
