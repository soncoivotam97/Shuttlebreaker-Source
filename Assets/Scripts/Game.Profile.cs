using UnityEngine;

// Đổi tên + avatar trong màn hồ sơ
public partial class Game
{
    bool profileEdit;
    string editName = "";
    int editAvatar = -1;
    // -1 = ảnh Google (hoặc nhân vật đang chọn), 0..7 = chân dung nhân vật
    int AvatarPick => Mathf.Clamp(PlayerPrefs.GetInt("avatarPick", -1), -1, 7);
    // chuỗi gửi cho người khác trong phòng
    string MyAvatarUrl => AvatarPick >= 0 ? "char:" + AvatarPick : googleAvatarUrl;
    Texture2D MyAvatarTex => AvatarPick >= 0 ? MenuTex("avatar_char" + AvatarPick) : googleAvatarTex;

    void OpenProfileEdit()
    {
        editName = playerName;
        editAvatar = AvatarPick;
        profileEdit = true;
    }

    void DrawProfileEdit(float px, float pw)
    {
        ShadowText(new Rect(px, 100, pw, 36), L("ĐỔI TÊN & AVATAR", "NAME & AVATAR"), stMid, Color.white);
        // ô đầu là mặc định, 8 ô sau là nhân vật
        const float s = 64, gap = 10;
        float x = uiW / 2 - (9 * s + 8 * gap) / 2;
        for (int i = -1; i < 8; i++, x += s + gap)
        {
            var r = new Rect(x, 154, s, s);
            if (editAvatar == i) Circle(new Rect(r.x - 5, r.y - 5, s + 10, s + 10), GoldSoft);
            Circle(r, new Color(.10f, .30f, .58f, 1f));
            var tex = i < 0 ? googleAvatarTex : MenuTex("avatar_char" + i);
            if (tex != null) DrawCircleAvatar(r, tex);
            else ShadowText(r, i < 0 ? L("Mặc định", "Default") : CharNumOrIcon(i),
                St(stMid, i < 0 ? 12 : 22), Color.white);
            if (GUI.Button(r, "", stInvisible)) editAvatar = i;
        }
        ShadowText(new Rect(px, 256, pw, 26), L("Tên hiển thị (tối đa 16 ký tự)", "Display name (max 16)"),
            St(stSmall, 15), CyanLight);
        editName = DarkTextField(new Rect(px + 70, 288, pw - 140, 52), editName, 16);
        if (MenuV2Btn(new Rect(px + 70, 380, pw - 140, 50), L("LƯU", "SAVE"), true, 19))
            SaveProfileEdit();
        if (MenuV2Btn(new Rect(px + 70, 444, pw - 140, 48), L("Hủy", "Cancel"), false, 16))
            profileEdit = false;
    }

    void SaveProfileEdit()
    {
        string n = editName.Trim();
        if (n == "") { Toast(LS("Tên không được để trống", "Name can't be empty")); return; }
        if (n != playerName)
        {
            playerName = n;
            PlayerPrefs.SetString("name", n);
            PlayerPrefs.SetString("customName", n); // đăng nhập lại Google không ghi đè
            // đẩy tên mới lên danh bạ bạn bè
            if (GoogleSignedIn && !friendsBusy) { fbTokenUntil = 0; StartCoroutine(SyncFriends()); }
        }
        PlayerPrefs.SetInt("avatarPick", editAvatar);
        PlayerPrefs.Save();
        profileEdit = false;
    }
}
