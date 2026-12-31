# Build Shuttlebreaker bằng GitHub Actions

Workflow `.github/workflows/build-android.yml` build APK Android bằng
Unity `6000.3.31f1` trên máy của GitHub, không cần PC cá nhân.

## 1. Thêm Unity secrets

Vào repo trên GitHub:

`Settings` → `Secrets and variables` → `Actions` → `New repository secret`

Tạo 3 secret sau cho giấy phép Unity Personal:

| Secret | Nội dung |
| --- | --- |
| `UNITY_LICENSE` | Toàn bộ nội dung file giấy phép `Unity_lic.ulf` |
| `UNITY_EMAIL` | Email tài khoản Unity |
| `UNITY_PASSWORD` | Mật khẩu tài khoản Unity |

Không gửi mật khẩu Unity qua chat và không commit file `.ulf` vào repo.
Chỉ nhập các giá trị này trực tiếp trong trang GitHub Secrets.

File `Unity_lic.ulf` được tạo khi kích hoạt giấy phép Personal trong
Unity Hub. Vị trí thường gặp:

- Windows: `C:\ProgramData\Unity\Unity_lic.ulf`
- macOS: `/Library/Application Support/Unity/Unity_lic.ulf`
- Linux: `~/.local/share/unity3d/Unity/Unity_lic.ulf`

## 2. Chạy build

1. Mở tab `Actions` trong repo.
2. Chọn `Build Android APK`.
3. Bấm `Run workflow`.
4. Chờ job hoàn thành, mở lần chạy đó và tải artifact
   `Shuttlebreaker-APK-<số lần chạy>`.
5. Giải nén artifact để lấy `Shuttlebreaker.apk` và cài lên điện thoại.

## Lưu ý

- Workflow hiện chỉ chạy thủ công để tránh build lỗi liên tục khi chưa
  thêm secrets.
- APK hiện dùng khóa ký debug của Unity vì project chưa cấu hình
  keystore phát hành. Bản này phù hợp để test, chưa dùng để cập nhật
  bản phát hành trên Google Play.
- Khi phát hành chính thức cần bổ sung keystore riêng qua GitHub Secrets
  và build AAB. Không commit keystore hoặc mật khẩu keystore vào repo.
- Nếu đổi phiên bản Unity, cần cập nhật `unityVersion` trong workflow
  và có thể phải tạo lại giấy phép CI.
