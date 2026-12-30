# Đóng góp

[English](CONTRIBUTING.md) · **Tiếng Việt** · [简体中文](CONTRIBUTING.zh-Hans.md) · [Русский](CONTRIBUTING.ru.md)

Cảm ơn bạn đã muốn giúp! Rất hoan nghênh báo lỗi, sửa lỗi, chỉnh giao diện và nhất là **bản dịch**. Bạn có thể viết issue và pull request bằng bất kỳ ngôn ngữ nào trong bốn ngôn ngữ ở trên. Mọi người tham gia đều tuân theo [Quy tắc ứng xử](CODE_OF_CONDUCT.vi.md).

## Báo lỗi hoặc đề xuất tính năng

- **Lỗi và ý tưởng:** dùng **Cài đặt → Góp ý & báo lỗi** trong app, hoặc mở một [issue](https://github.com/DuyTaDinh/ipatool-gui/issues/new/choose). Nếu là lỗi, hãy đính kèm **Nhật ký** bằng nút **Báo lỗi** hoặc **Sao chép**. Apple ID và tên của bạn đã được bỏ đi nhưng tên app vẫn còn, nên hãy xem lại trước khi gửi, và không bao giờ đăng mật khẩu hay mã 2FA.
- **Lỗi của chính ipatool** (chạy bằng dòng lệnh cũng lỗi y như vậy): báo tại [majd/ipatool](https://github.com/majd/ipatool/issues).
- **Lỗ hổng bảo mật:** báo riêng tư theo hướng dẫn trong [SECURITY.vi.md](SECURITY.vi.md#báo-lỗ-hổng-bảo-mật).

## Build và chạy test

Bạn cần Windows 10 hoặc 11 và [.NET SDK 6+](https://dotnet.microsoft.com/download).

```powershell
./build.ps1                          # → dist\IpaToolGui.exe
dotnet test tests/IpaToolGui.Tests   # không cần Apple ID hay iPhone
```

Để chạy thử bản build mà không đụng tới cài đặt và danh sách thật, hãy trỏ app tới một thư mục trống:

```powershell
$env:IPATOOLGUI_DATA = "$env:TEMP\ipatoolgui-dev"; ./dist/IpaToolGui.exe
```

Phiên của Apple ID đầu tiên vẫn dùng chung: đăng nhập, đăng xuất hay đặt lại phiên ở đó sẽ ảnh hưởng tới phiên thật, trừ khi bạn cũng đặt `HOMEDRIVE` và `HOMEPATH` trỏ tới thư mục khác. Cách tổ chức mã nguồn có trong [README](README.vi.md#build-từ-mã-nguồn).

## Thêm hoặc sửa ngôn ngữ

Để sửa bản dịch, hãy sửa file tương ứng trong `src/IpaToolGui/Languages`. Để thêm một ngôn ngữ:

1. Chép `en.json` thành `<mã>.json` rồi dịch phần giá trị. Giữ đủ các key và các chỗ `{0}`, `{1}`; test sẽ kiểm tra cả hai.
2. Trong `Services/Loc.cs`, thêm ngôn ngữ vào `Loc.Languages`, và vào `Resolve` để app tự chọn ngôn ngữ đó khi Windows đang dùng nó. Danh sách ở trang Cài đặt tự có thêm ngôn ngữ đó.

Mỗi chuỗi mới trong app cần có key ở mọi file ngôn ngữ. Nếu không biết một ngôn ngữ, bạn cứ để tiếng Anh và ghi rõ trong pull request.

## Sửa tài liệu

README, hướng dẫn cài đặt, `SECURITY.md`, `CODE_OF_CONDUCT.md` và file này có bản tiếng Anh (`TÊN.md`), tiếng Việt (`TÊN.vi.md`), tiếng Trung giản thể (`TÊN.zh-Hans.md`) và tiếng Nga (`TÊN.ru.md`). Sửa một bản thì cập nhật cả bốn, hoặc ghi trong pull request những bản bạn chưa cập nhật được. Các tài liệu khác chỉ có tiếng Anh.

## Mở pull request

1. Với thay đổi lớn, hãy mở issue trước để thống nhất cách làm rồi mới bỏ công.
2. Fork repo, tạo nhánh từ `main`, và mỗi pull request chỉ nên có một chủ đề.
3. Đảm bảo `./build.ps1` và test đều chạy thành công. Thêm test khi bạn sửa lỗi hoặc đổi cách hoạt động.
4. Nếu người dùng sẽ nhận ra thay đổi, thêm một dòng tiếng Anh vào [CHANGELOG.md](CHANGELOG.md) dưới mục `## [Unreleased]` (chưa có thì tạo ở đầu file).
5. Mô tả bạn đã đổi gì và vì sao, kèm ảnh chụp nếu đổi giao diện.

GitHub Actions build và chạy test cho mỗi pull request. Phần đóng góp của bạn được phát hành theo [giấy phép MIT](LICENSE) của dự án.
