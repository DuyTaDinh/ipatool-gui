# Bảo mật & quyền riêng tư

[English](SECURITY.md) · **Tiếng Việt** · [简体中文](SECURITY.zh-Hans.md) · [Русский](SECURITY.ru.md)

## App xử lý thông tin đăng nhập như thế nào

- **Mật khẩu Apple ID** chỉ được truyền cho tiến trình `ipatool.exe` trên máy của bạn (qua tham số dòng lệnh, vì ipatool không nhận mật khẩu qua cách nào khác khi chạy không tương tác). IPA Tool GUI **không lưu** mật khẩu và **không gửi** nó tới bất kỳ máy chủ nào ngoài Apple (việc gửi do ipatool thực hiện).
- **Phiên đăng nhập** của Apple ID đầu tiên do ipatool lưu, đã mã hóa, trong `%USERPROFILE%\.ipatool`. Mỗi Apple ID khác có thư mục riêng trong `%LOCALAPPDATA%\IpaToolGui\accounts`. ipatool cũng giữ mật khẩu bên trong phiên đã mã hóa để tự gia hạn khi phiên hết hạn. Đăng xuất sẽ xoá phiên.
- **Keychain passphrase** dùng để mã hóa phiên được tạo ngẫu nhiên, mỗi Apple ID một passphrase riêng. Chúng được lưu trong `%LOCALAPPDATA%\IpaToolGui` (`settings.json` cho Apple ID đầu tiên, file `key` trong thư mục của từng Apple ID còn lại) dưới dạng **Windows DPAPI** (chỉ tài khoản Windows hiện tại giải mã được). **Sao chép passphrase** chỉ đưa ra passphrase đầu tiên.
- Email, tên và quốc gia store của các Apple ID đã lưu nằm trong `%LOCALAPPDATA%\IpaToolGui\accounts.json`, không mã hóa.
- **Nhật ký** trong app ẩn mật khẩu, mã 2FA, passphrase và mã định danh iPhone (UDID). Hãy tự xem lại trước khi chia sẻ, vì nhật ký vẫn có email Apple ID và tên app.
- Danh sách **app đã sở hữu** được lưu ở `%LOCALAPPDATA%\IpaToolGui\purchases` để mở cho nhanh. Đăng xuất hoặc đặt lại phiên sẽ xoá danh sách này.
- Khi bật **Tự nhận license**, ipatool từ bản 2.8.2 cũng **tự đồng ý điều khoản App Store mới thay bạn** nếu Apple yêu cầu trong lúc nhận app miễn phí. Tắt tuỳ chọn này trong Cài đặt nếu muốn tự đồng ý trên thiết bị.
- Bản thân app chỉ kết nối tới: `api.github.com` / `github.com` (kiểm tra và tải ipatool cùng bộ công cụ iPhone, kiểm tra bản GUI mới), `itunes.apple.com` (thông tin app, kể cả các app bạn sở hữu, bảng xếp hạng, và tìm kiếm App Store công khai khi chưa đăng nhập hoặc khi `ipatool search` lỗi) và CDN ảnh của Apple (icon, ảnh chụp màn hình). Mọi kết nối App Store khác do ipatool thực hiện.

## ipatool kết nối tới đâu

Phần này dựa trên mã nguồn [majd/ipatool](https://github.com/majd/ipatool) 2.8.x. Từ 2.8, ipatool tự tạo "thiết bị ảo" (anisette) **ngay trên máy bạn** bằng cách chạy một số framework của Apple trong bộ giả lập Unicorn. Nó không dùng máy chủ anisette của bên thứ ba.

| Máy chủ | Khi nào | Gửi / nhận gì |
|---|---|---|
| `github.com` → `release-assets.githubusercontent.com` | Lần đầu đăng nhập | Tải bộ giả lập Unicorn 2.1.4 (`unicorn-engine/unicorn` releases). Lưu ở `%LOCALAPPDATA%\ipatool\unicorn`. |
| `updates.cdn-apple.com` (CDN của Apple, có thể đi qua Akamai) | Lần đầu đăng nhập | Tải một phần bộ cài macOS để lấy vài framework của Apple, kiểm tra mã băm trước khi dùng. Lưu ở `%LOCALAPPDATA%\ipatool\sap`. |
| `gsa.apple.com` | Khi tạo thiết bị ảo | Đăng ký thiết bị ảo với Apple. Kết quả lưu thành `anisette-v4` cạnh phiên của Apple ID đó. |
| `auth.itunes.apple.com`, `*.itunes.apple.com`, `apps.apple.com` | Đăng nhập, tìm, mua, tải | Gửi Apple ID, mật khẩu và mã 2FA; nhận phiên, thông tin app và file IPA. |

Mật khẩu chỉ được gửi tới máy chủ của Apple. Kết nối tới GitHub chỉ để tải thư viện công khai. IP của `github.com` ở một số khu vực thuộc Microsoft Azure (ví dụ `57.155.x.x`); có thể đối chiếu với danh sách GitHub công bố tại <https://api.github.com/meta>.

**Lưu ý:** trong lúc đăng nhập, tham số dòng lệnh của tiến trình ipatool (gồm mật khẩu) có thể bị các chương trình khác đang chạy **dưới cùng tài khoản Windows** nhìn thấy. Chỉ dùng app trên máy bạn tin tưởng.

## iPhone của bạn

- App giao tiếp với iPhone hoặc iPad qua cáp USB, thông qua driver của Apple trên máy tính (`127.0.0.1:27015`). Không có thông tin nào về thiết bị được gửi đi đâu.
- App đọc tên máy, đời máy, phiên bản iOS, dung lượng, cùng tên, phiên bản và bundle ID của các app đã cài. Những thông tin này chỉ giữ trong bộ nhớ.
- App chỉ làm đúng một việc trên máy: cài hoặc cập nhật app bạn chọn. App không xoá app và không đọc dữ liệu của app.
- Hai công cụ được dùng là `ideviceinfo` và `ideviceinstaller` của [libimobiledevice](https://libimobiledevice.org), do [CI của repo này](.github/workflows/device-tools.yml) build từ mã nguồn ghim sẵn, tải từ GitHub releases khi cần lần đầu, và chỉ được cài nếu SHA-256 của gói tải về khớp với giá trị ghi trong mã nguồn của app. Chúng nằm ở `%LOCALAPPDATA%\IpaToolGui\device-tools`. Việc kiểm tra diễn ra lúc tải về, không phải mỗi lần chạy; công cụ bạn tự chép vào thư mục đó được dùng nguyên như vậy.
- Nếu đường dẫn file IPA có chữ mà hai công cụ này không đọc được (ví dụ `Nguyễn`), app tạo một liên kết tạm tới file đó (hoặc một bản sao, nếu file nằm ở ổ khác) trong `%PROGRAMDATA%\IpaToolGui`, chỉ tài khoản Windows của bạn đọc được, và xoá ngay sau khi cài.
- **Tin cậy máy tính này** là thiết lập của iOS: nó cho phép chương trình trên máy tính giao tiếp với thiết bị. Muốn huỷ, vào **Cài đặt → Cài đặt chung → Chuyển hoặc đặt lại iPhone → Đặt lại → Đặt lại vị trí & quyền riêng tư** trên thiết bị.

## Báo lỗ hổng bảo mật

Vui lòng **không** mở issue công khai cho lỗ hổng bảo mật. Hãy dùng
[GitHub private vulnerability reporting](https://github.com/DuyTaDinh/ipatool-gui/security/advisories/new) của repo này.

Lỗ hổng nằm trong chính ipatool xin báo cho dự án gốc: <https://github.com/majd/ipatool/security>.
