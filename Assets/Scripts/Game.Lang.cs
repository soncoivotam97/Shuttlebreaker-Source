using System;
using System.Collections.Generic;

// Tiếng Trung / Nhật. Mỗi dòng: gốc (Anh hoặc Việt)|中文|日本語
// Chữ chưa có trong bảng sẽ giữ nguyên.
public partial class Game
{
    [NonSerialized] public int lang; // 0 Việt, 1 English, 2 中文, 3 日本語

    void SetLang(int v) { lang = UnityEngine.Mathf.Clamp(v, 0, 3); langEN = lang != 0; SavePrefs(); }

    // Ảnh nút theo ngôn ngữ: btn_xxx_zh / btn_xxx_ja, thiếu thì dùng ảnh tiếng Anh
    UnityEngine.Texture2D LangTex(string en, string vi)
    {
        if (lang == 0) return MenuTex(vi);
        var t = lang >= 2 ? MenuTex(en + (lang == 2 ? "_zh" : "_ja")) : null;
        return t != null ? t : MenuTex(en);
    }

    // Chuỗi trạng thái lưu lâu (toast/banner/net/hot/friend) giữ cả
    // Việt + Anh trong một chuỗi mã hoá nội bộ; khi vẽ Tr() chọn đúng
    // ngôn ngữ hiện tại nên đổi ngôn ngữ không còn chữ cũ lòi ra.
    public string LS(string vi, string en) => "\u0001" + vi + "\u0002" + en;
    // LS1: mẫu câu có {0} + đối số riêng từng ngôn ngữ (tên hero/map/
    // người chơi/số). Tr() dịch mẫu Anh sang Trung/Nhật rồi mới điền
    // đối số đúng ngôn ngữ, tránh câu nối fragment sai ngữ pháp.
    public string LS1(string vi, string en, string aVi, string aEn, string aZh, string aJa) =>
        "\u0001" + vi + "\u0002" + en + "\u0003" + aVi + "\u0004" + aEn +
        "\u0005" + aZh + "\u0006" + aJa;
    public string LS1(string vi, string en, string arg) => LS1(vi, en, arg, arg, arg, arg);

    public string Tr(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        if (s[0] == '\u0001')
        {
            int cut = s.IndexOf('\u0002');
            if (cut > 0)
            {
                string vi = s.Substring(1, cut - 1), rest = s.Substring(cut + 1);
                int a0 = rest.IndexOf('\u0003');
                if (a0 < 0) return lang == 0 ? vi : lang == 1 ? rest : Tr(rest);
                string en = rest.Substring(0, a0);
                var args = rest.Substring(a0 + 1).Split('\u0004', '\u0005', '\u0006');
                string tpl = lang == 0 ? vi : lang == 1 ? en : Tr(en);
                string arg = args.Length > lang ? args[lang] : args[0];
                return tpl.Replace("{0}", arg);
            }
        }
        if (lang < 2 || lang > 3) return s;
        if (words == null)
        {
            words = new Dictionary<string, string[]>();
            foreach (var raw in WORDS.Split('\n'))
            {
                if (string.IsNullOrEmpty(raw)) continue;
                var f = raw.Split('|');
                if (f.Length == 3)
                    words[f[0].Replace("\\n", "\n")] = new[]
                    {
                        f[0].Replace("\\n", "\n"),
                        f[1].Replace("\\n", "\n"),
                        f[2].Replace("\\n", "\n")
                    };
            }
        }
        return words.TryGetValue(s, out var w) ? w[lang - 1] : s;
    }

    string Loc4(string vi, string en, string zh, string ja) =>
        lang == 0 ? vi : lang == 1 ? en : lang == 2 ? zh : ja;

    static readonly string[][] HeroNamesLoc =
    {
        new[] { "Nhật Minh", "Nhat Minh", "日明", "ニャットミン" },
        new[] { "Kim Hổ", "Kim Ho", "金虎", "キムホー" },
        new[] { "Anh Bảy", "Anh Bay", "七哥", "バイ兄さん" },
        new[] { "Nguyệt Mai", "Nguyet Mai", "月梅", "グエットマイ" },
        new[] { "Xích Dương", "Xich Duong", "赤阳", "シックズオン" },
        new[] { "Mộc Miên", "Moc Mien", "木棉", "モックミエン" },
        new[] { "Hải Đăng", "Hai Dang", "海灯", "ハイダン" },
        new[] { "Tiểu Phượng", "Tieu Phuong", "小凤", "ティエウフォン" },
    };
    static readonly string[][] HeroClassLoc =
    {
        new[] { "Long Hồn Cuồng Nhiệt", "Frenzied Dragon Soul", "龙魂狂热", "龍魂狂熱" },
        new[] { "Hổ Khiếu Thiên Không", "Tiger Roaring to the Sky", "虎啸天", "天に吼える虎" },
        new[] { "Chiến Thần Sao Vàng", "Golden Star War God", "金星战神", "黄金星の戦神" },
        new[] { "Mai Hoa Tiên Tử", "Apricot Blossom Fairy", "梅花仙子", "梅花の仙女" },
        new[] { "Hỏa Long Thiếu Niên", "Fire Dragon Youth", "火龙少年", "火龍少年" },
        new[] { "Đào Hoa Tiên Tử", "Peach Blossom Fairy", "桃花仙子", "桃花の仙女" },
        new[] { "Ảnh Cước Vô Song", "Unmatched Shadow Kick", "影脚无双", "影脚無双" },
        new[] { "Nguyệt Ảnh Mỹ Nhân", "Moon Shadow Beauty", "月影美人", "月影美人" },
    };
    static readonly string[][] HeroClassShortLoc =
    {
        new[] { "Kiểm soát", "Control", "控制", "コントロール" },
        new[] { "Bật nhảy", "Jump", "弹跳", "ジャンプ" },
        new[] { "Lực đập", "Power", "力量", "パワー" },
        new[] { "Cứu cầu", "Rescue", "救球", "セーブ" },
        new[] { "Tốc độ", "Speed", "速度", "スピード" },
        new[] { "Bật nhảy", "Jump", "弹跳", "ジャンプ" },
        new[] { "Lực đập", "Power", "力量", "パワー" },
        new[] { "Cứu cầu", "Rescue", "救球", "セーブ" },
    };
    static readonly string[][] HeroPassiveLoc =
    {
        new[] { "Chiến Cước — giảm hồi chiêu sau cú đá chính xác", "Battle Kick — shorter cooldown after accurate kicks", "战脚——精准踢球后冷却缩短", "戦脚 — 正確なキック後クールダウン短縮" },
        new[] { "Hổ Bộ — tăng khả năng bật nhảy", "Tiger Step — higher jumps", "虎步——跳得更高", "虎歩 — ジャンプ強化" },
        new[] { "Lì Đòn — hồi thể lực nhanh hơn sau chuỗi cầu dài", "Tough — faster stamina recovery after long rallies", "坚韧——长回合后体力恢复更快", "タフ — 長いラリー後スタミナ回復高速" },
        new[] { "Xuân Vũ — hồi thể lực nhanh hơn khi cầu ở xa", "Spring Rain — faster stamina recovery when shuttle is far", "春雨——毽子远时体力恢复更快", "春雨 — シャトルが遠い時スタミナ回復高速" },
        new[] { "Lôi Bộ — Dash hồi nhanh hơn", "Thunder Step — faster dash recovery", "雷步——冲刺恢复更快", "雷歩 — ダッシュ回復高速" },
        new[] { "Hồng Nguyệt — tăng độ chính xác khi đón cầu rơi", "Red Moon — more accurate when receiving falling shuttles", "红月——接落球更精准", "紅月 — 落下シャトル受け精度向上" },
        new[] { "Lưu Thủy — giảm hao thể lực khi di chuyển liên tục", "Flowing Water — less stamina drain while moving", "流水——持续移动更省体力", "流水 — 移動中のスタミナ消費軽減" },
        new[] { "Hỏa Tâm — combo càng dài, HYPE tích càng nhanh", "Fire Heart — longer combos build HYPE faster", "火心——连击越长HYPE积攒越快", "火心 — コンボが長いほどHYPE高速蓄積" },
    };
    static readonly string[][] HeroUltimateLoc =
    {
        new[] { "Long Hồn Giáng Thế — bật cao tung cú đá cầu uy lực", "Dragon Soul Descent — leaping powerful kick", "龙魂降世——跃起强力踢球", "龍魂降世 — 跳躍強力キック" },
        new[] { "Hổ Khiếu Thiên Không — nhào lộn tung cú móc cầu", "Tiger Roar — flipping hook kick", "虎啸天——翻身勾踢", "虎嘯天 — 宙返りフック" },
        new[] { "Long Trời Lở Đất — cú đập mạnh tạo hiệu ứng chấn động sân", "Earth Shatter — powerful slam shakes the court", "天崩地裂——强力砸地撼动球场", "天崩地裂 — コートを揺らす強力スマッシュ" },
        new[] { "Xuân Phong Phi Vũ — di chuyển nhanh và đá cầu trả về góc sân", "Spring Wind Dance — fast move, return to corner", "春风飞舞——快速移动回击角落", "春風飛舞 — 高速移動でコーナーへ返球" },
        new[] { "Lôi Quang Bứt Phá — tăng tốc chạy và Dash", "Thunder Break — speed and dash boost", "雷光突破——加速奔跑与冲刺", "雷光突破 — 加速とダッシュ強化" },
        new[] { "Tinh Linh Vũ Khúc — tăng nhịp di chuyển và khả năng căn Perfect", "Spirit Dance — faster steps, easier Perfect", "精灵舞曲——移动更快Perfect更易", "精霊舞曲 — 移動高速・Perfect判定拡大" },
        new[] { "Thủy Ảnh — cú chạm cầu đổi hướng ở khoảnh khắc cuối", "Water Shadow — last-moment direction change", "水影——最后瞬间改变方向", "水影 — 最後の瞬間に方向転換" },
        new[] { "Hồng Liên Hồi Toàn — cú đá xoáy đổi hướng bất ngờ", "Red Lotus Spin — surprising curving kick", "红莲回旋——出其不意弧线踢", "紅蓮回旋 — 意外なカーブキック" },
    };

    public string HeroName(int i)
    {
        if (i >= 0 && i < HeroNamesLoc.Length) return HeroNamesLoc[i][lang];
        if (i < 0 || i >= Chars.Length) return "";
        string n = Chars[i].name ?? "";
        if (n.StartsWith("Nhân vật "))
            return Loc4(n, "Character " + n.Substring(9),
                "角色 " + n.Substring(9), "キャラ " + n.Substring(9));
        return Tr(n);
    }
    public string HeroClass(int i)
    {
        if (i >= 0 && i < HeroClassLoc.Length) return HeroClassLoc[i][lang];
        if (i < 0 || i >= Chars.Length) return "";
        string c = Chars[i].cls ?? "";
        if (c == "Class Toàn diện")
            return Loc4(c, "All-round class", "全能型", "万能型");
        return Tr(c);
    }
    public string HeroClassShort(int i)
    {
        if (i >= 0 && i < HeroClassShortLoc.Length) return HeroClassShortLoc[i][lang];
        string c = HeroClass(i);
        if (c.StartsWith("Class ")) c = c.Substring(6);
        int dash = c.IndexOf(" \u2014");
        if (dash > 0) c = c.Substring(0, dash);
        return c.Trim();
    }
    public string HeroPassive(int i)
    {
        if (i >= 0 && i < HeroPassiveLoc.Length) return HeroPassiveLoc[i][lang];
        return i >= 0 && i < Chars.Length ? Tr(Chars[i].passive ?? "") : "";
    }
    public string HeroUltimate(int i, bool withLabel = true)
    {
        string body;
        if (i >= 0 && i < HeroUltimateLoc.Length) body = HeroUltimateLoc[i][lang];
        else
        {
            body = i >= 0 && i < Chars.Length ? Chars[i].hero ?? "" : "";
            if (body.StartsWith("Skill: ")) body = body.Substring(7);
            else if (body.StartsWith("Ultimate: ")) body = body.Substring(10);
            body = Tr(body);
        }
        if (!withLabel) return body;
        return Loc4("Ultimate: ", "Ultimate: ", "大招：", "必殺技：") + body;
    }

    static readonly string[][] MapNamesLoc =
    {
        new[] { "Sông quê", "Riverside Village", "乡村河畔", "川辺" },
        new[] { "Sân trường", "Schoolyard", "校园", "校庭" },
        new[] { "Biển hoàng hôn", "Sunset Beach", "黄昏海滩", "夕暮れの海" },
        new[] { "Phố neon", "Neon Street", "霓虹街", "ネオン街" },
        new[] { "Tuyết trắng", "Snowfield", "雪地", "雪原" },
    };
    public string MapName(int i)
    {
        if (i < 0 || i >= World.Themes.Length) return "";
        string n = World.Themes[i].name ?? "";
        // Map hot-update đổi tên riêng thì giữ tên nội dung; tên gốc
        // theo đúng chỉ số mới dịch đủ 4 ngôn ngữ.
        if (i < MapNamesLoc.Length && n == MapNamesLoc[i][0])
            return MapNamesLoc[i][lang];
        for (int k = 0; k < MapNamesLoc.Length; k++)
            if (n == MapNamesLoc[k][0]) return MapNamesLoc[k][lang];
        return Tr(n);
    }

    public string DiffName(int i, bool upper = false)
    {
        i = UnityEngine.Mathf.Clamp(i, 0, 2);
        string s = Loc4(
            new[] { "Dễ", "Thường", "Khó" }[i],
            new[] { "Easy", "Normal", "Hard" }[i],
            new[] { "简单", "普通", "困难" }[i],
            new[] { "かんたん", "ふつう", "むずかしい" }[i]);
        return upper && lang < 2 ? s.ToUpperInvariant() : s;
    }
    public string ModeName(int i)
    {
        i = UnityEngine.Mathf.Clamp(i, 0, 2);
        return Loc4(
            new[] { "1v1 với máy", "2v2 với máy", "Online phòng bạn bè" }[i],
            new[] { "1v1 vs Bot", "2v2 vs Bot", "Online friend room" }[i],
            new[] { "1v1对电脑", "2v2对电脑", "好友在线房间" }[i],
            new[] { "CPUと1v1", "CPUと2v2", "フレンドとオンラインルーム" }[i]);
    }
    public string TouchModeName(int i)
    {
        i = UnityEngine.Mathf.Clamp(i, 0, 1);
        return Loc4(
            new[] { "Cổ điển", "Vuốt thông minh" }[i],
            new[] { "Classic", "Smart swipe" }[i],
            new[] { "经典", "智能滑动" }[i],
            new[] { "クラシック", "スマートスワイプ" }[i]);
    }
    public string CamViewName(int i)
    {
        i = UnityEngine.Mathf.Clamp(i, 0, 3);
        return Loc4(
            new[] { "Cao toàn sân", "Gần thấp", "Trên cao", "Chéo sân" }[i],
            new[] { "High full court", "Low close", "Top down", "Diagonal" }[i],
            new[] { "高位全场", "低位近景", "俯视", "斜角" }[i],
            new[] { "高所・全コート", "低所・近景", "真上", "斜め" }[i]);
    }
    public string OutfitName(int i)
    {
        i = UnityEngine.Mathf.Clamp(i, 0, 2);
        return Loc4(
            new[] { "Gốc", "Lễ hội", "Neon" }[i],
            new[] { "Original", "Festival", "Neon" }[i],
            new[] { "原版", "节日", "霓虹" }[i],
            new[] { "通常", "フェスティバル", "ネオン" }[i]);
    }
    public string ShuttleName(int i)
    {
        i = UnityEngine.Mathf.Clamp(i, 0, 4);
        return Loc4(
            new[] { "Trắng", "Vàng", "Hồng", "Đỏ", "Đỏ-đen" }[i],
            new[] { "White", "Yellow", "Pink", "Red", "Red-black" }[i],
            new[] { "白色", "黄色", "粉色", "红色", "红黑" }[i],
            new[] { "白", "黄", "ピンク", "赤", "赤黒" }[i]);
    }
    public string BtnName(int i)
    {
        i = UnityEngine.Mathf.Clamp(i, 0, 4);
        return Loc4(
            new[] { "ĐÁ", "ĐỠ/TÂNG", "XOÁY", "CỨU", "HERO" }[i],
            new[] { "KICK", "RECEIVE", "SPIN", "RESCUE", "HERO" }[i],
            new[] { "踢", "接/颠", "旋转", "救球", "HERO" }[i],
            new[] { "キック", "レシーブ/トス", "スピン", "セーブ", "HERO" }[i]);
    }
    public string DisplayPlayerName(string n)
    {
        if (string.IsNullOrEmpty(n) || n == "Khách" || n == "Guest" ||
            n == "游客" || n == "ゲスト")
            return L("Khách", "Guest");
        return n;
    }
    public string MyDisplayName() => DisplayPlayerName(playerName);
    public string NetStatusTextAt(int l)
    {
        string st = Net.Status ?? "";
        l = UnityEngine.Mathf.Clamp(l, 0, 3);
        if (st == "connecting") return new[] { "đang kết nối", "connecting", "连接中", "接続中" }[l];
        if (st == "reconnecting") return new[] { "đang kết nối lại", "reconnecting", "重新连接中", "再接続中" }[l];
        if (st == "connected") return new[] { "đã kết nối", "connected", "已连接", "接続済み" }[l];
        if (st.StartsWith("error")) return new[] { "lỗi kết nối", "connection error", "连接错误", "接続エラー" }[l];
        return new[] { "chưa kết nối", "offline", "未连接", "未接続" }[l];
    }
    public string NetStatusText() => NetStatusTextAt(lang);

    Dictionary<string, string[]> words;

    const string WORDS = @"
Floor slam: high toss + hold KICK|砸地：高抛+长按踢球|フロアスマッシュ：高く上げてキック長押し
Earth Shatter: shock zone slows opponent|天崩地裂：震荡区减速对手|天崩地裂：衝撃エリアで相手減速
Tiger Roar: high toss + KICK for Perfect hook|虎啸天：高抛+踢球Perfect勾踢|虎嘯天：高く上げてキックでPerfectフック
Curving kick: high toss + RESCUE|弧线踢：高抛+救球|カーブキック：高く上げてセーブ
Spring Wind Dance: dash in, shuttle pulled to feet|春风飞舞：快速移动，毽子吸到脚边|春風飛舞：高速移動、シャトルを足元へ
Spirit Dance: faster steps, easier Perfect|精灵舞曲：移动更快，Perfect更易|精霊舞曲：移動高速、Perfect判定拡大
Thunder Break: speed up, stamina full|雷光突破：加速，体力全满|雷光突破：加速、スタミナ全回復
PLAY|开始游戏|プレイ
START|开始|スタート
BẮT ĐẦU|开始|スタート
SETTINGS|设置|設定
Settings|设置|設定
FRIENDS|好友|フレンド
BẠN BÈ|好友|フレンド
COMMUNITY|社区|コミュニティ
CHOOSE CHARACTER|选择角色|キャラ選択
CHỌN NHÂN VẬT|选择角色|キャラ選択
Character|角色|キャラ
Wardrobe|衣柜|衣装
Shuttle|毽子|シャトル
SHUTTLE|毽子|シャトル
Back|返回|戻る
DONE|完成|完了
SELECT MODE|选择模式|モード選択
CHỌN CHẾ ĐỘ|选择模式|モード選択
BOT DIFFICULTY|电脑难度|CPUの強さ
ĐỘ KHÓ MÁY|电脑难度|CPUの強さ
ADD BOT|添加电脑|CPU追加
THÊM MÁY|添加电脑|CPU追加
SELECT MAP|选择场地|マップ選択
CHỌN MAP|选择场地|マップ選択
TOUCHES|触球数|タッチ数
SETS|局数|セット
Difficulty|难度|難易度
Max touches|最多触球|最大タッチ
Dễ|简单|かんたん
Thường|普通|ふつう
Khó|困难|むずかしい
Easy|简单|かんたん
Normal|普通|ふつう
Hard|困难|むずかしい
DỄ|简单|かんたん
THƯỜNG|普通|ふつう
KHÓ|困难|むずかしい
Trắng|白色|白
Vàng|黄色|黄
Hồng|粉色|ピンク
Đỏ|红色|赤
Sông quê|乡村河畔|川辺
Sân trường|校园|校庭
Biển hoàng hôn|黄昏海滩|夕暮れの海
Phố neon|霓虹街|ネオン街
Tuyết trắng|雪地|雪原
Speed|速度|スピード
Jump|弹跳|ジャンプ
Power|力量|パワー
Control|控制|コントロール
Tốc độ|速度|スピード
Bật nhảy|弹跳|ジャンプ
Lực đập|力量|パワー
Cứu cầu|救球|レシーブ
ROOM|房间|ルーム
ENTER ROOM CODE|输入房间号|コード入力
NHẬP MÃ PHÒNG|输入房间号|コード入力
JOIN|加入|参加
VÀO|加入|参加
Invite|邀请|招待
Mời|邀请|招待
INVITE FRIENDS|邀请好友|フレンド招待
No friends yet|还没有好友|フレンドがいません
Room code copied|房间号已复制|コードをコピーしました
Host picks mode/map|房主选择模式和场地|ホストが設定します
Controls|操作|操作
Sound & general|声音与通用|サウンド・全般
Display|画面|表示
Sound effects|音效|効果音
Music|音乐|BGM
Language|语言|言語
Camera view|视角|カメラ視点
Graphics|画质|画質
Low|低|低
Med|中|中
High|高|高
Vibrate on point|得分震动|得点時の振動
Point replay|得分回放|リプレイ
Edit|编辑|編集
NAME & AVATAR|名字与头像|名前とアイコン
SAVE|保存|保存
Cancel|取消|キャンセル
CANCEL|取消|キャンセル
Sign in with Google|登录 Google|Googleでログイン
Sign out of Google|退出 Google|ログアウト
TO 11 · WIN BY 2|11分 · 领先2分|11点・2点差
YOU|你|あなた
BOT|电脑|CPU
BẠN|你|あなた
MÁY|电脑|CPU
STAMINA|体力|スタミナ
ENERGY|能量|エネルギー
Wait for the whistle...|等待哨声…|笛を待って…
GREAT RALLY!|精彩回合！|ナイスラリー！
PHA BÓNG ĐẸP!|精彩回合！|ナイスラリー！
POINT!|得分！|ポイント！
ĂN ĐIỂM!|得分！|ポイント！
POINT LOST|失分|失点
MẤT ĐIỂM|失分|失点
MÁY ĂN ĐIỂM|电脑得分|CPUの得点
RA NGOÀI!|出界！|アウト！
CHẠM LƯỚI!|触网！|ネット！
SIÊU PHẨM!|绝杀！|スーパーショット！
CỨU THUA!|救球成功！|ナイスレシーブ！
ĐÁ|踢|キック
ĐỠ|接球|レシーブ
XOÁY|旋转|スピン
QUÉT|扫踢|スイープ
MÓC|勾踢|フック
CỨU|救球|セーブ
PAUSED|暂停|一時停止
Resume|继续|再開
Main menu|主菜单|メインメニュー
Back to lobby|返回房间|ロビーへ戻る
Main screen|主屏幕|ホーム画面
Skip ›|跳过 ›|スキップ ›
VICTORY!|胜利！|勝利！
DEFEAT...|失败…|敗北…
TO LOBBY|返回房间|ロビーへ
MENU|菜单|メニュー
Loading...|加载中…|読み込み中…
Player|玩家|プレイヤー
Guest|游客|ゲスト
Opponent bot|电脑对手|対戦CPU
Opponent bot: |电脑对手：|対戦CPU：
Bot removed|已将电脑移出房间|CPUをルームから退出させました
idle — bot takes over|挂机 — 电脑代打|離席中 — CPUが代わりにプレイ
is back|已回来|復帰しました
 PRESSURE!| 压力！| プレッシャー！
 · Map wind · Touch: | · 场地风 · 操作：| · マップの風 · 操作：
 · tap = receive/juggle| · 点击=接/颠| · タップ=レシーブ/トス
12-SKILL COMBOS — KICK/JUGGLE/SPIN/RESCUE/HERO|12招连招 — 踢/颠球/旋转/救球/HERO|12スキルコンボ — キック/トス/スピン/セーブ/HERO
1v1 room is full — switch to 2v2 to invite more|1v1房间已满2人 — 切换2v2可邀请更多|1v1ルームは2人で満員 — 2v2にすると招待できます
2v2 room is full (4 players)|2v2房间已满4人|2v2ルームは4人で満員
ACCEPT|同意|同意
ADD FRIEND|添加好友|フレンド追加
AIR HOOK!|空中勾踢！|空中フック！
Applying data v{0}...|正在应用数据 v{0}…|データ v{0} を適用中…
BOT NET BLOCK!|电脑拦网！|CPUネットブロック！
BOT SCORES|电脑得分|CPUの得点
Bundled data|APK内置数据|APK内蔵データ
Button layout saved|按钮布局已保存|ボタン配置を保存しました
Button size|按钮大小|ボタンサイズ
Button transparency|按钮透明度|ボタンの透明度
Buttons X|按钮左右|ボタン左右
Buttons Y|按钮上下|ボタン上下
Buttons off: one-finger swipe + HERO button|关闭按钮：单指滑动 + HERO按钮|ボタンOFF：1本指スワイプ + HEROボタン
Buttons on: swipe off|开启按钮：关闭滑动|ボタンON：スワイプOFF
COUNTER AFTER RESCUE!|救球反击！|セーブ後カウンター！
CUP!|倒扣！|カップ！
CURVED SPIN KICK!|旋转弧线踢！|カーブスピンキック！
Camera: {0}|视角：{0}|カメラ：{0}
Cannot reach GitHub — try again later|无法连接GitHub — 请稍后重试|GitHubに接続できません — 後で再試行
Check APK|检查APK|APK確認
Checking GitHub for updates...|正在检查GitHub更新…|GitHub更新を確認中…
Checking for new data...|正在检查新数据…|新データを確認中…
Chest receive!|胸部接球！|胸レシーブ！
Classic: buttons only, swipe off|经典：仅按钮，关闭滑动|クラシック：ボタンのみ、スワイプOFF
Code not found|未找到此代码|コードが見つかりません
Connecting to server... ({0})|正在连接服务器…（{0}）|サーバー接続中…（{0}）
Create a room code or join a friend|创建房间号或加入好友|ルームコード作成またはフレンドに参加
Crowd HYPE! Hero skill ready|观众HYPE！英雄技能就绪|観客HYPE！ヒーロースキル準備完了
Curved swipe over head, high ball: CUP  •  low ball: SPIN/curve|高球弧线划过头顶：倒扣  •  低球：旋转/弧线|高球を頭上でカーブスワイプ：カップ  •  低球：スピン/カーブ
Cyclone: speed up, stamina full|旋风：加速，体力全满|サイクロン：加速、スタミナ全回復
Data download failed — try again later|数据下载失败 — 请稍后重试|データダウンロード失敗 — 後で再試行
Data is up to date (v{0})|数据已是最新（v{0}）|データは最新です（v{0}）
Data package SHA-256 mismatch — cancelled|数据包SHA-256不匹配 — 已取消|データSHA-256不一致 — キャンセルしました
Data package error|数据包错误|データパッケージエラー
Data updated to v{0} — no APK needed!|数据已更新至 v{0} — 无需安装APK！|データ v{0} に更新 — APK不要！
Data v{0}|数据 v{0}|データ v{0}
Data v{0} available — downloading, no APK needed...|有数据 v{0} — 正在下载，无需APK…|データ v{0} — ダウンロード中、APK不要…
Data v{0} blocked for texture errors — using bundled data|数据 v{0} 因纹理错误被拦截 — 使用内置数据|データ v{0} はテクスチャエラーでブロック — 内蔵データ使用
Data: bundled|数据：APK内置|データ：APK内蔵
Default|默认|デフォルト
Disconnected|已断线|接続が切れました
Disconnected — reconnecting...|已断线 — 正在重新连接…|接続が切れました — 再接続中…
Display name (max 16)|显示名（最多16字）|表示名（最大16文字）
Distance|距离|距離
Done!|完成！|完了！
Down|低|低
Downloading data v{0}|正在下载数据 v{0}|データ v{0} ダウンロード中
Drag buttons in the open area|在空白区域拖动按钮|空きエリアでボタンをドラッグ
Drag each button|自定义按钮|ボタン調整
Drag on the left to run around|在左侧拖动跑动|左側をドラッグして走る
Drag to rotate · pinch to zoom|拖动旋转360° · 双指缩放|ドラッグで360°回転 · ピンチでズーム
Edge save — 0 touches!|边缘救球 — 0触球！|エッジセーブ — 0タッチ！
Editing: |正在编辑：|編集中：
Enter a 6-character room code|请输入6位房间号|6文字のルームコードを入力
Exit|退出|退出
FLOOR SLAM!|砸地！|フロアスマッシュ！
Failed to apply data|应用数据失败|データ適用失敗
Falling Apricot Slam: high toss + hold KICK to slam|梅落砸地：高颠 + 按住踢砸地|梅落としスマッシュ：高トス + キック長押しでスマッシュ
Far|远|遠
Fierce Tiger Flip: high toss + KICK for Perfect hook|猛虎翻身：高颠 + 踢出Perfect勾踢|猛虎宙返り：高トス + キックでPerfectフック
Final touch pressure +15%!|最后一触压力 +15%！|最終タッチ圧力 +15%！
Firebase not configured|Firebase未配置|Firebase未設定
Firebase sign-in failed|Firebase登录失败|Firebaseログイン失敗
Foot receive!|脚部接球！|足レシーブ！
Friend request sent|好友请求已发送|フレンド申請を送信しました
Golden Star Slam: star zone slows opponent|金星砸地：星区减速对手|黄金スタースマッシュ：星エリアで相手減速
Google profile fetch failed|获取Google资料失败|Googleプロフィール取得失敗
Google sign-in cancelled or failed|Google登录已取消或失败|Googleログインがキャンセルまたは失敗
Google sign-in failed|Google登录失败|Googleログイン失敗
Google sign-in failed: no email|Google登录失败：缺少邮箱|Googleログイン失敗：メールなし
Google sign-in failed: no token|Google登录失败：未收到令牌|Googleログイン失敗：トークンなし
Google sign-in not configured yet|Google登录尚未配置|Googleログイン未設定
Google sign-in state mismatch|Google登录状态不匹配|Googleログイン状態不一致
Guest has a different hero version — update to v1.15.5|客人英雄版本不同 — 请更新至 v1.15.5|ゲストのヒーローバージョンが違います — v1.15.5に更新
HERO has its own button: each hero's ultimate|HERO有独立按钮：各英雄大招|HEROは専用ボタン：各ヒーローの必殺技
HERO: each hero's own ultimate|HERO：各英雄专属大招|HERO：各ヒーローの必殺技
HYPE MAX!|HYPE MAX！|HYPE MAX！
Height|高度|高さ
Hero needs energy/HYPE 50%|英雄需要能量/HYPE 50%|ヒーローはエネルギー/HYPE 50%必要
High JUGGLE + RESCUE = CUP  •  low JUGGLE + SPIN = net spin|高颠 + 救球 = 倒扣  •  低颠 + 旋转 = 网前旋转|高トス + セーブ = カップ  •  低トス + スピン = ネットスピン
High JUGGLE + hold KICK = FLOOR SMASH  •  + SPIN = SWEEP|高颠 + 按住踢 = 砸地  •  + 旋转 = 扫踢|高トス + キック長押し = フロアスマッシュ  •  + スピン = スイープ
High juggle + fast swipe down: SMASH  •  long side swipe, high ball: SWEEP|高颠 + 快速下滑：砸地  •  高球长横滑：扫踢|高トス + 素早く下スワイプ：スマッシュ  •  高球を長く横スワイプ：スイープ
High toss — KICK Hook · hold KICK Slam · SPIN Sweep · RESCUE Cup|高颠 — 踢勾踢 · 按住踢砸地 · 旋转扫踢 · 救球倒扣|高トス — キックでフック · 長押しでスマッシュ · スピンでスイープ · セーブでカップ
Hits |触球 |タッチ 
Host has a different hero version — update to v1.15.5|房主英雄版本不同 — 请更新至 v1.15.5|ホストのヒーローバージョンが違います — v1.15.5に更新
Host left or disconnected too long|房主已离开或断线太久|ホストが退出または長時間切断
Host not found — wrong code or host left|未找到房主 — 房间号错误或房主已离开|ホストが見つかりません — コード違いか退出済み
Host picks the shuttle|房主选择毽子|ホストがシャトルを選択
INVITE|邀请|招待
In lobby — waiting for host|已进入大厅 — 等待房主开始|ロビー入室 — ホスト開始待ち
Incoming — press JUGGLE to receive!|毽子来了 — 按颠球接球！|来た — トスでレシーブ！
Incoming — tap to receive, swipe down to rescue!|毽子来了 — 点击接球，下滑救球！|来た — タップでレシーブ、下スワイプでセーブ！
Invited {0}|已邀请 {0}|{0} を招待しました
JUGGLE|颠球|トス
KICK|踢|キック
Kick over|踢过网|ネット越しキック
Latest APK v{0}|最新APK v{0}|最新APK v{0}
Left|左|左
Lightning Rescue: ring pulls shuttle to feet|疾电救球：救球圈将毽子吸到脚边|ライトニングセーブ：リングがシャトルを足元へ引き寄せる
Loading friends...|正在加载好友…|フレンド読み込み中…
Lost host signal {0} — host may have left, waiting...|失去房主信号 {0} — 房主可能已离开，等待中…|ホスト信号喪失 {0} — 退出した可能性、待機中…
Low toss — SPIN near net|低颠 — 网前旋转|低トス — ネット際スピン
MATCH SETUP|比赛设置|試合設定
Map: |场地：|マップ：
Map: {0}|场地：{0}|マップ：{0}
Mid|中|中
Mine|我的|自分
Move|移动|移動
Music volume|音乐音量|BGM音量
NET SPIN!|网前旋转！|ネットスピン！
NET TOUCH!|触网！|ネットタッチ！
Name can't be empty|名字不能为空|名前は空にできません
Near|近|近
New data applies from next match|新数据从下一场比赛生效|新データは次の試合から適用
New data needs a newer APK — check APK in Settings|新数据需要更新APK — 在设置中检查APK|新データには新しいAPKが必要 — 設定でAPK確認
New version! Tap Check APK to download|有新版本！点检查APK下载|新バージョン！APK確認をタップしてダウンロード
Next ›|下一页 ›|次へ ›
No friends yet\nShare the room code|还没有好友\n分享房间号邀请|フレンドがいません\nルームコードを共有
No friends yet\nShare the room code to fill the empty seat|还没有好友\n分享房间号填补空位|フレンドがいません\nルームコードを共有して空席を埋める
No new data package|没有新数据包|新データパッケージなし
No touches left — kick it over!|触球用完 — 踢过去！|タッチ終了 — 蹴り返せ！
Not at the shuttle — move closer!|还没到毽子处 — 靠近一点！|シャトルに届かない — 近づいて！
OFF|关|OFF
ON|开|ON
ONE-FINGER SWIPES + HERO BUTTON|单指滑动 + HERO按钮|1本指スワイプ + HEROボタン
OUT!|出界！|アウト！
Off the net — save it!|触网弹回 — 继续救球！|ネットから跳ね返り — セーブ！
Opening Google sign-in...|正在打开Google登录…|Googleログインを開いています…
Opponent bot: {0}|电脑对手：{0}|対戦CPU：{0}
Out of stamina — wait!|体力不足 — 等待恢复！|スタミナ不足 — 待って！
PRESSURE! · |压力！· |プレッシャー！· 
Passive: |被动：|パッシブ：
Please sign in with Google again|请重新登录Google|Googleに再ログインしてください
RECEIVE|接球|レシーブ
REJOIN |重新加入 |再参加 
REMOVE|移除|退出
RESCUE|救球|セーブ
RESCUE LOST!|救球失败！|セーブ失敗！
RESCUE is cooling down!|救球冷却中！|セーブクールダウン中！
RESCUE low balls, RESCUE + KICK = COUNTER  •  SPIN + KICK = curve|救低球，救球 + 踢 = 反击  •  旋转 + 踢 = 弧线|低球をセーブ、セーブ + キック = カウンター  •  スピン + キック = カーブ
ROOM CODE: |房间号：|ルームコード：
Real player in — online!|真人已加入 — 在线比赛！|実プレイヤー参加 — オンライン！
Real players in 2v2 seats|2v2座位有真人|2v2席に実プレイヤーがいます
Receive|接球|レシーブ
Reconnected|已重新连接|再接続しました
Remove {0} from the room?|将 {0} 移出房间？|{0} をルームから退出させますか？
Removed faulty data v4 — using bundled data|已移除故障数据 v4 — 使用内置数据|故障データ v4 を削除 — 内蔵データ使用
Removed {0} from the room|已将 {0} 移出房间|{0} をルームから退出させました
Reset|默认|リセット
Reset — tap Save to apply|已重置 — 点保存应用|リセットしました — 保存をタップ
Right|右|右
Room code: |房间号：|ルームコード：
Room full or joining...|房间已满或正在加入…|ルーム満員または参加中…
Run to the shuttle and press JUGGLE to receive|跑到毽子处按颠球接球|シャトルへ走りトスでレシーブ
Run to the shuttle and tap to receive|跑到毽子处点击接球|シャトルへ走りタップでレシーブ
SELECT CHARACTER|选择角色|キャラ選択
SERVE!|发球！|サーブ！
SETS |局数 |セット 
SFX volume|音效音量|効果音量
SIGN IN|登录|ログイン
SOLO|单人|ソロ
SPIN|旋转|スピン
SPIN is cooling down!|旋转冷却中！|スピンクールダウン中！
SPIN ready — KICK to curve|旋转就绪 — 踢出弧线|スピン準備完了 — キックでカーブ
SPIN ready — swipe up to curve|旋转就绪 — 上滑踢弧线|スピン準備完了 — 上スワイプでカーブ
SWEEP!|扫踢！|スイープ！
Save|保存|保存
See all|查看全部|すべて見る
Serve|发球|サーブ
Serve too weak!|发球力量不足！|サーブが弱い！
Serve: high JUGGLE + KICK = SERVE  •  rally: HOOK|发球：高颠 + 踢 = 发球  •  回合：勾踢|サーブ：高トス + キック = サーブ  •  ラリー：フック
Server error: {0}|服务器错误：{0}|サーバーエラー：{0}
Sets {0}|局数 {0}|セット {0}
Show kick buttons|显示踢球按钮|キックボタン表示
Show match hints|显示比赛提示|試合ヒント表示
Shuttle |毽子 |シャトル 
Shuttle: {0}|毽子：{0}|シャトル：{0}
Shuttlebreaker loading...|Shuttlebreaker 加载中…|Shuttlebreaker 読み込み中…
Sign in with Google\nto add friends and invite|登录Google\n添加好友并邀请|Googleでログイン\nフレンド追加と招待
Sign in with Google\nto invite friends|登录Google\n邀请好友|Googleでログイン\nフレンド招待
Sign in with Google to add friends|登录Google添加好友|Googleでログインしてフレンド追加
Sign in with Google to invite friends\nor share the room code above|登录Google邀请好友\n或分享上方房间号|Googleでログインして招待\nまたは上のコードを共有
Signed in: {0}|已登录：{0}|ログインしました：{0}
Signed out, progress kept|已退出登录，进度保留|ログアウトしました、進行状況は保持
Size |大小 |サイズ 
Skill is cooling down!|技能冷却中！|スキルクールダウン中！
Skip|跳过|スキップ
Sound|声音|サウンド
Sound: Off|声音：关|サウンド：OFF
Sound: On|声音：开|サウンド：ON
Strong wind {0}!|强风 {0}！|強い風 {0}！
Swipe down low ball: RESCUE, swipe up: COUNTER|低球下滑：救球，上滑：反击|低球を下スワイプ：セーブ、上スワイプ：カウンター
Swipe up: kick/serve toward swipe; high ball = HOOK|上滑：按方向踢/发球；高球=勾踢|上スワイプ：方向へキック/サーブ；高球=フック
Swipe: tap juggle · hold high toss · swipe up kick · down rescue/slam · curve spin · side dash · separate HERO button|滑动：点击颠球 · 按住高颠 · 上滑踢 · 下滑救球/砸地 · 弧线旋转 · 横滑冲刺 · 独立HERO按钮|スワイプ：タップでトス · 長押し高トス · 上でキック · 下でセーブ/スマッシュ · カーブでスピン · 横でダッシュ · HERO専用ボタン
TOUCH|触球|タッチ
TOUCH |触球 |タッチ 
TOUCH ∞|触球 ∞|タッチ ∞
Tap JUGGLE: low  •  hold JUGGLE: high  •  KICK: normal kick|点击颠球：低  •  按住颠球：高  •  踢：普通踢|トスタップ：低  •  トス長押し：高  •  キック：通常キック
Tap a button for its own size|点击按钮调整其大小|ボタンをタップしてサイズ調整
Tap a button, drag it on its own|点击按钮并单独拖动|ボタンをタップして個別にドラッグ
Tap: low juggle/receive  •  hold & release: high juggle|点击：低颠/接球  •  按住松开：高颠|タップ：低トス/レシーブ  •  長押しして離す：高トス
Too strong! Shuttle goes out|力量过大！毽子出界|強すぎ！シャトルがアウト
Touch mode|操作模式|操作モード
Up|高|高
Update data|更新数据|データ更新
WIND |风 |風 
Wait for the whistle, hold JUGGLE high, press KICK = SERVE|等待哨声，按住颠球高抛，按踢=发球|笛を待ち、トス長押しで高く上げ、キック=サーブ
Wait for the whistle, then swipe up on the right|等待哨声，然后在右侧上滑|笛を待ち、右側を上スワイプ
Waiting for host\nto start...|等待房主\n开始…|ホスト開始\n待ち…
Well done!|太棒了！|よくできました！
When it is close, press KICK|接近时按踢|近づいたらキック
When it is close, swipe up to kick|接近时上滑踢球|近づいたら上スワイプでキック
Wind Cup: high toss + RESCUE for strong curve|疾风倒扣：高颠 + 救球强弧线|ウィンドカップ：高トス + セーブで強いカーブ
You are ready to play|你已准备好比赛|試合の準備完了
You were removed from the room by the host|你已被房主移出房间|ホストにルームから退出させられました
Your code: |你的代码：|あなたのコード：
create or join|创建或加入|作成または参加
one on one|一对一|1対1
with bot mate|与电脑组队|CPUとチーム
{0}|{0}|{0}
{0} idle — bot takes over|{0} 挂机 — 电脑代打|{0} 離席中 — CPUが代わりにプレイ
{0} invites you|{0} 邀请你|{0} が招待しています
{0} invites you to play|{0} 邀请你一起玩|{0} が一緒に遊ぼうと招待
{0} is back|{0} 已回来|{0} が復帰しました
{0} joined — online match!|{0} 已加入 — 在线比赛！|{0} が参加 — オンライン試合！
{0} new invitations|{0} 条新邀请|新しい招待 {0} 件
{0} wants to be friends|{0} 想加好友|{0} がフレンド希望
{0} wins|{0} 场胜利|{0} 勝
‹ Close|‹ 关闭|‹ 閉じる
‹ Exit|‹ 退出|‹ 退出
⚠ BOT FLOOR SLAM INCOMING!|⚠ 电脑即将砸地！|⚠ CPUフロアスマッシュ接近！
⚠ BOT SUPER HOOK INCOMING!|⚠ 电脑即将超级勾踢！|⚠ CPUスーパーフック接近！
⚠ BOT ULTIMATE INCOMING!|⚠ 电脑即将放大招！|⚠ CPU必殺技接近！
";

    public string HeroNameAt(int i, int l) =>
        i >= 0 && i < HeroNamesLoc.Length ? HeroNamesLoc[i][UnityEngine.Mathf.Clamp(l, 0, 3)] : HeroName(i);
    public string MapNameAt(int i, int l)
    {
        if (i < 0 || i >= World.Themes.Length) return "";
        string n = World.Themes[i].name ?? "";
        l = UnityEngine.Mathf.Clamp(l, 0, 3);
        for (int k = 0; k < MapNamesLoc.Length; k++)
            if (n == MapNamesLoc[k][0]) return MapNamesLoc[k][l];
        return n;
    }
    public string ShuttleNameAt(int i, int l)
    {
        i = UnityEngine.Mathf.Clamp(i, 0, 4); l = UnityEngine.Mathf.Clamp(l, 0, 3);
        return new[]
        {
            new[] { "Trắng", "White", "白色", "白" },
            new[] { "Vàng", "Yellow", "黄色", "黄" },
            new[] { "Hồng", "Pink", "粉色", "ピンク" },
            new[] { "Đỏ", "Red", "红色", "赤" },
            new[] { "Đỏ-đen", "Red-black", "红黑", "赤黒" },
        }[i][l];
    }
    public string DiffNameAt(int i, int l)
    {
        i = UnityEngine.Mathf.Clamp(i, 0, 2); l = UnityEngine.Mathf.Clamp(l, 0, 3);
        return new[]
        {
            new[] { "Dễ", "Easy", "简单", "かんたん" },
            new[] { "Thường", "Normal", "普通", "ふつう" },
            new[] { "Khó", "Hard", "困难", "むずかしい" },
        }[i][l];
    }
    public string CamViewNameAt(int i, int l)
    {
        i = UnityEngine.Mathf.Clamp(i, 0, 3); l = UnityEngine.Mathf.Clamp(l, 0, 3);
        return new[]
        {
            new[] { "Cao toàn sân", "High full court", "高位全场", "高所・全コート" },
            new[] { "Gần thấp", "Low close", "低位近景", "低所・近景" },
            new[] { "Trên cao", "Top down", "俯视", "真上" },
            new[] { "Chéo sân", "Diagonal", "斜角", "斜め" },
        }[i][l];
    }
    public string OutfitNameAt(int i, int l)
    {
        i = UnityEngine.Mathf.Clamp(i, 0, 2); l = UnityEngine.Mathf.Clamp(l, 0, 3);
        return new[]
        {
            new[] { "Gốc", "Original", "原版", "通常" },
            new[] { "Lễ hội", "Festival", "节日", "フェスティバル" },
            new[] { "Neon", "Neon", "霓虹", "ネオン" },
        }[i][l];
    }
    public string BtnNameAt(int i, int l)
    {
        i = UnityEngine.Mathf.Clamp(i, 0, 4); l = UnityEngine.Mathf.Clamp(l, 0, 3);
        return new[]
        {
            new[] { "ĐÁ", "KICK", "踢", "キック" },
            new[] { "ĐỠ/TÂNG", "RECEIVE", "接/颠", "レシーブ/トス" },
            new[] { "XOÁY", "SPIN", "旋转", "スピン" },
            new[] { "CỨU", "RESCUE", "救球", "セーブ" },
            new[] { "HERO", "HERO", "HERO", "HERO" },
        }[i][l];
    }
}
