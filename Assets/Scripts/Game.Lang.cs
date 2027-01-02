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

    public string Tr(string s)
    {
        if (lang < 2 || lang > 3 || string.IsNullOrEmpty(s)) return s;
        if (words == null)
        {
            words = new Dictionary<string, string[]>();
            foreach (var line in WORDS.Split('\n'))
            {
                var f = line.Trim().Split('|');
                if (f.Length == 3) words[f[0]] = f;
            }
        }
        return words.TryGetValue(s, out var w) ? w[lang - 1] : s;
    }
    Dictionary<string, string[]> words;

    const string WORDS = @"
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
ĐỘ KHÓ BOT|电脑难度|CPUの強さ
ADD BOT|添加电脑|CPU追加
THÊM BOT|添加电脑|CPU追加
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
Chơi với bot · phòng đang mở|人机对战 · 房间开放中|CPU戦・ルーム公開中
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
CPU|电脑|CPU
BẠN|你|あなた
MÁY|电脑|CPU
STAMINA|体力|スタミナ
ENERGY|能量|エネルギー
Wait for the whistle...|等待哨声…|笛を待って…
Your serve — swipe to kick!|你发球 — 滑动踢出！|サーブ：スワイプで蹴る！
Your serve — tap KICK!|你发球 — 点击踢球！|サーブ：キックを押す！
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
";
}
