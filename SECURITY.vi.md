# Bảo mật & quyền riêng tư

[English](SECURITY.md) · **Tiếng Việt** · [简体中文](SECURITY.zh-Hans.md)

## App xử lý thông tin đăng nhập như thế nào

- **Mật khẩu Apple ID** chỉ được truyền cho tiến trình `ipatool.exe` trên máy của bạn (qua tham số dòng lệnh, vì ipatool không nhận mật khẩu qua cách nào khác khi chạy không tương tác). IPA Tool GUI **không lưu** mật khẩu và **không gửi** nó tới bất kỳ máy chủ nào ngoài Apple (việc gửi do ipatool thực hiện).
- **Phiên đăng nhập** do ipatool lưu, đã mã hóa, trong `%USERPROFILE%\.ipatool`.
- **Keychain passphrase** dùng để mã hóa phiên trên được tạo ngẫu nhiên và lưu trong `%LOCALAPPDATA%\IpaToolGui\settings.json` dưới dạng **Windows DPAPI** (chỉ tài khoản Windows hiện tại giải mã được).
- **Nhật ký** trong app ẩn mật khẩu, mã 2FA và passphrase. Hãy tự xem lại trước khi chia sẻ, vì nhật ký vẫn có email Apple ID và tên app.
- Bản thân app chỉ kết nối tới: `api.github.com` / `github.com` (kiểm tra và tải ipatool, kiểm tra bản GUI mới), `itunes.apple.com` (thông tin app, và tìm kiếm App Store công khai khi `ipatool search` lỗi) và CDN ảnh của Apple (icon, ảnh chụp màn hình). Mọi kết nối App Store khác do ipatool thực hiện.

## ipatool kết nối tới đâu

Phần này dựa trên mã nguồn [majd/ipatool](https://github.com/majd/ipatool) 2.8.x. Từ 2.8, ipatool tự tạo "thiết bị ảo" (anisette) **ngay trên máy bạn** bằng cách chạy một số framework của Apple trong bộ giả lập Unicorn. Nó không dùng máy chủ anisette của bên thứ ba.

| Máy chủ | Khi nào | Gửi / nhận gì |
|---|---|---|
| `github.com` → `release-assets.githubusercontent.com` | Lần đầu đăng nhập | Tải bộ giả lập Unicorn 2.1.4 (`unicorn-engine/unicorn` releases). Lưu ở `%LOCALAPPDATA%\ipatool\unicorn`. |
| `updates.cdn-apple.com` (CDN của Apple, có thể đi qua Akamai) | Lần đầu đăng nhập | Tải một phần bộ cài macOS để lấy vài framework của Apple, kiểm tra mã băm trước khi dùng. Lưu ở `%LOCALAPPDATA%\ipatool\sap`. |
| `gsa.apple.com` | Khi tạo thiết bị ảo | Đăng ký thiết bị ảo với Apple. Kết quả lưu ở `%USERPROFILE%\.ipatool\anisette-v4`. |
| `auth.itunes.apple.com`, `*.itunes.apple.com`, `apps.apple.com` | Đăng nhập, tìm, mua, tải | Gửi Apple ID, mật khẩu và mã 2FA; nhận phiên, thông tin app và file IPA. |

Mật khẩu chỉ được gửi tới máy chủ của Apple. Kết nối tới GitHub chỉ để tải thư viện công khai. IP của `github.com` ở một số khu vực thuộc Microsoft Azure (ví dụ `57.155.x.x`); có thể đối chiếu với danh sách GitHub công bố tại <https://api.github.com/meta>.

**Lưu ý:** trong lúc đăng nhập, tham số dòng lệnh của tiến trình ipatool (gồm mật khẩu) có thể bị các chương trình khác đang chạy **dưới cùng tài khoản Windows** nhìn thấy. Chỉ dùng app trên máy bạn tin tưởng.

## Báo lỗ hổng bảo mật

Vui lòng **không** mở issue công khai cho lỗ hổng bảo mật. Hãy dùng
[GitHub private vulnerability reporting](https://github.com/DuyTaDinh/ipatool-gui/security/advisories/new) của repo này.

Lỗ hổng nằm trong chính ipatool xin báo cho dự án gốc: <https://github.com/majd/ipatool/security>.
