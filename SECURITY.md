# Bảo mật & quyền riêng tư / Security & privacy

## App xử lý thông tin đăng nhập như thế nào

- **Mật khẩu Apple ID** chỉ được truyền cho tiến trình `ipatool.exe` trên máy của bạn (qua tham số dòng lệnh, vì ipatool không nhận mật khẩu qua cách nào khác khi chạy không tương tác). IPA Tool GUI **không lưu** mật khẩu và **không gửi** nó tới bất kỳ máy chủ nào ngoài Apple (việc gửi do ipatool thực hiện).
- **Phiên đăng nhập** do ipatool lưu, đã mã hóa, trong `%USERPROFILE%\.ipatool`.
- **Keychain passphrase** dùng để mã hóa phiên trên được tạo ngẫu nhiên và lưu trong `%LOCALAPPDATA%\IpaToolGui\settings.json` dưới dạng **Windows DPAPI** (chỉ tài khoản Windows hiện tại giải mã được).
- **Nhật ký** trong app ẩn mật khẩu, mã 2FA và passphrase. Hãy tự xem lại trước khi chia sẻ, vì nhật ký vẫn có email Apple ID và tên app.
- App chỉ kết nối tới: `api.github.com` / `github.com` (kiểm tra và tải ipatool, kiểm tra bản GUI mới), `itunes.apple.com` và CDN ảnh của Apple (icon, ảnh chụp màn hình). Mọi kết nối App Store khác do ipatool thực hiện.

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

---

*English:* the Apple ID password is only handed to the local `ipatool.exe` process and is never stored or sent anywhere by this app. ipatool keeps the encrypted session in `%USERPROFILE%\.ipatool`; the keyring passphrase is random and stored with Windows DPAPI. While a login runs, the password is visible in the ipatool process command line to other programs running under the same Windows account. Report vulnerabilities privately through GitHub security advisories.

### Where ipatool connects

Based on the [majd/ipatool](https://github.com/majd/ipatool) 2.8.x source. Since 2.8, ipatool sets up its "virtual device" (anisette) **locally**, by running some Apple frameworks in the Unicorn emulator. It does not use a third-party anisette server.

| Host | When | What |
|---|---|---|
| `github.com` → `release-assets.githubusercontent.com` | First sign-in | Downloads the Unicorn 2.1.4 emulator (`unicorn-engine/unicorn` releases), cached in `%LOCALAPPDATA%\ipatool\unicorn`. |
| `updates.cdn-apple.com` (Apple CDN, may be served by Akamai) | First sign-in | Downloads part of a macOS restore image to extract a few Apple frameworks, checked against pinned hashes. Cached in `%LOCALAPPDATA%\ipatool\sap`. |
| `gsa.apple.com` | Virtual device setup | Provisions the virtual device with Apple, saved in `%USERPROFILE%\.ipatool\anisette-v4`. |
| `auth.itunes.apple.com`, `*.itunes.apple.com`, `apps.apple.com` | Sign-in, search, purchase, download | Sends Apple ID, password and 2FA code; receives the session, app metadata and IPA files. |

The password only goes to Apple's servers. GitHub is only used to download a public library. In some regions `github.com` resolves to Microsoft Azure addresses (e.g. `57.155.x.x`); check them against GitHub's published ranges at <https://api.github.com/meta>.
