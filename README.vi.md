<p align="center">
  <img src="docs/images/icon.png" width="96" alt="IPA Tool GUI icon">
</p>

<h1 align="center">IPA Tool GUI</h1>

<p align="center">
  Giao diện Windows cho <a href="https://github.com/majd/ipatool">ipatool</a>: tìm, xem trước, tải file <b>IPA</b> từ App Store bằng Apple ID của bạn rồi cài thẳng lên iPhone. Không phải nhớ câu lệnh nào.
</p>

<p align="center">
  <a href="README.md">English</a> · <b>Tiếng Việt</b> · <a href="README.zh-Hans.md">简体中文</a> · <a href="README.ru.md">Русский</a>
</p>

<p align="center">
  <a href="https://github.com/DuyTaDinh/ipatool-gui/releases/latest"><img alt="Release" src="https://img.shields.io/github/v/release/DuyTaDinh/ipatool-gui?color=4F6BFF"></a>
  <a href="https://github.com/DuyTaDinh/ipatool-gui/actions/workflows/build.yml"><img alt="Build" src="https://img.shields.io/github/actions/workflow/status/DuyTaDinh/ipatool-gui/build.yml?branch=main"></a>
  <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4">
  <img alt="Languages" src="https://img.shields.io/badge/UI-EN%20%7C%20VI%20%7C%20ZH%20%7C%20KO%20%7C%20TR%20%7C%20RU-8E5CFF">
  <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/github/license/DuyTaDinh/ipatool-gui?color=1A8F5A"></a>
</p>

<p align="center">
  <a href="https://github.com/DuyTaDinh/ipatool-gui/releases/latest/download/IpaToolGui.exe"><b>⬇ Tải IpaToolGui.exe</b></a>
  &nbsp;·&nbsp;
  <a href="docs/INSTALL.vi.md">Hướng dẫn cài đặt &amp; sử dụng</a>
  &nbsp;·&nbsp;
  <a href="CHANGELOG.md">Có gì mới</a>
</p>

<p align="center">
  <img src="docs/images/lang-vi.png" alt="Giao diện tiếng Việt" width="860">
</p>

## Vì sao có dự án này?

[ipatool](https://github.com/majd/ipatool) là công cụ dòng lệnh rất tốt để tải IPA, nhưng muốn dùng thì phải nhớ cú pháp, tự cập nhật mỗi khi Apple đổi cách đăng nhập, và phải hiểu "keychain passphrase" là gì. IPA Tool GUI gói tất cả vào một cửa sổ:

- **Không cần cài đặt.** Chỉ 1 file `IpaToolGui.exe` (chưa tới 1 MB), chạy trên mọi máy Windows 10/11, không cần .NET, Python hay Node.
- **Luôn dùng ipatool mới nhất.** App tự tải bản chính thức từ GitHub, kiểm tra SHA-256 và tự cập nhật.
- **Từ App Store tới iPhone.** Cắm máy vào là mỗi app hiện đúng việc cần làm: cài, cập nhật, hoặc chọn phiên bản cũ còn chạy được trên máy.
- **Dễ dùng, đúng ngôn ngữ của bạn.** Có Tiếng Việt, English, 简体中文, 한국어, Türkçe và Русский, giao diện Tối/Sáng. Dùng được chỉ bằng bàn phím và với trình đọc màn hình. Thông báo lỗi kèm hướng dẫn cách sửa.

## Tính năng

| | |
|---|---|
| 🔎 **Tìm app** | Theo tên, **bundle ID** (`com.facebook.Facebook`) hoặc **App ID** (`284882215`). Lọc iPhone/iPad và Mac. Có thể dán thẳng link App Store, và chọn quốc gia store ngay cạnh bộ lọc (app chỉ phát hành ở một số nước chỉ hiện trong store của nước đó). Tìm app không cần đăng nhập, và trang mở ra với các app miễn phí hàng đầu của nước đó. |
| 🖼️ **Xem trước như App Store** | Icon, **ảnh chụp màn hình**, mô tả, "Có gì mới", rating, dung lượng, iOS tối thiểu, nút **Mở trên App Store**. |
| 📱 **Cài lên iPhone / iPad** | Qua cáp USB hoặc Wi-Fi. Mỗi app có một nút chính tự đổi theo máy của bạn: **Cài**, **Cập nhật**, hoặc **Cần iOS N** (mở danh sách phiên bản cũ). Cũng có thể thả file `.ipa` vào bất kỳ đâu trong cửa sổ, và gỡ app khỏi máy ngay trong trang chi tiết. Cần driver USB của Apple, có trong [Apple Devices](https://apps.microsoft.com/detail/9np83lwlpz9k) hoặc iTunes. Xem [hướng dẫn](docs/INSTALL.vi.md#8-cài-lên-iphone-hoặc-ipad). |
| ⬇️ **Hàng đợi tải** | Thanh tiến độ, hủy, tải tiếp phần dở (kể cả sau khi tắt mở lại app), lọc và xếp file nặng nhất lên đầu, mở thư mục chứa file hoặc xoá file, tự thử lại khi mất mạng, kiểm tra ổ đĩa còn chỗ trước khi tải và thông báo Windows khi mọi thứ xong. |
| 🕘 **Phiên bản cũ** | Liệt kê mọi phiên bản Apple còn lưu, xem số phiên bản và ngày phát hành, tải đúng bản cần. |
| 🛍️ **App đã sở hữu** | Mọi app Apple ID đã tải/mua, kể cả app đã bị gỡ khỏi Store. Danh sách được lưu trên máy nên mở ra là có ngay, có ô lọc, và cho biết app nào còn thiếu hoặc đã cũ trên iPhone. Chọn nhiều app để tải hoặc cài cùng lúc, hoặc bấm **Cập nhật tất cả**; cài xong có tổng kết app nào lỗi, vì sao, và nút thử lại. |
| ⭐ **Yêu thích** | Gắn sao cho app từ Tìm kiếm, App đã sở hữu hoặc khung chi tiết. Mỗi Apple ID có danh sách riêng (lưu trên máy ở `%LOCALAPPDATA%\IpaToolGui\favorites.json`), có lọc, sắp xếp và nút làm mới báo khi có version mới. |
| 🔐 **Nhiều Apple ID** | Đổi qua lại ở thanh bên mà không cần đăng xuất. App đang tải vẫn dùng Apple ID lúc bạn bấm tải; app mà tài khoản này không tải được thì thử bằng tài khoản khác. Khi phiên hết hạn, các lượt tải của tài khoản đó chờ và tự chạy tiếp sau khi bạn đăng nhập lại. Hỗ trợ xác thực 2 bước. Mỗi phiên đều được mã hóa, khóa cất bằng Windows DPAPI. |
| 🤖 **Terminal & AI agent** | Tuỳ chọn tạo shortcut Start Menu (tìm app bằng Windows Search) và thêm hai lệnh vào PATH của user: `ipatool-gui`, để terminal hoặc AI agent (Claude Code, Codex, Cursor…) dùng bất kỳ Apple ID nào của bạn mà không cần passphrase và cài IPA lên máy đang cắm cáp, cùng `ipatool` thuần. Xem [hướng dẫn cài đặt](docs/INSTALL.vi.md#11-dùng-chung-với-ipatool-dòng-lệnh). |
| 🎟️ **Tự nhận license** | App miễn phí chưa sở hữu được tự "Nhận" như trên App Store. Không bao giờ mua app trả phí. |
| 🌐 **6 ngôn ngữ** | Tự theo ngôn ngữ Windows; đổi bất kỳ lúc nào, không cần khởi động lại. |
| 🌗 **Tối / Sáng / Theo hệ thống** | Mặc định theo Windows, đổi theo cả thanh tiêu đề cửa sổ. |
| 🔄 **Tự cập nhật** | ipatool tự cập nhật. Khi có bản IPA Tool GUI mới, app báo và cài bằng một lần bấm (**Cài đặt → Giới thiệu → Cập nhật & mở lại**). |
| 🧾 **Nhật ký** | Các lệnh ipatool đã chạy và kết quả, các lượt cài và lỗi của bộ công cụ iPhone, với mật khẩu, mã 2FA, passphrase và mã định danh iPhone được ẩn. Nút **Báo lỗi** mở biểu mẫu GitHub đã điền sẵn các phiên bản và sao chép nhật ký, đã ẩn Apple ID và tên của bạn. |

## Ảnh chụp màn hình

| Tối | Sáng |
|---|---|
| ![Chi tiết app, tối](docs/images/detail-dark.png) | ![Trang tìm app với app miễn phí hàng đầu, sáng](docs/images/search-light.png) |
| ![Trang iPhone, tối](docs/images/iphone-dark.png) | ![Chi tiết app, sáng](docs/images/detail-light.png) |
| ![Tìm app, tối](docs/images/search-dark.png) | ![Cài đặt, sáng](docs/images/settings-light.png) |

<details>
<summary><b>Đăng nhập và các ngôn ngữ khác</b></summary>

| Đăng nhập (có 2FA) | English |
|---|---|
| ![Đăng nhập](docs/images/login-dark.png) | ![Tiếng Anh](docs/images/search-dark.png) |
| **简体中文** | **한국어** |
| ![Tiếng Trung](docs/images/lang-zh.png) | ![Tiếng Hàn](docs/images/lang-ko.png) |
| **Türkçe** | **Русский** |
| ![Tiếng Thổ Nhĩ Kỳ](docs/images/lang-tr.png) | ![Русский](docs/images/lang-ru.png) |

</details>

## Bắt đầu nhanh

1. Tải [`IpaToolGui.exe`](https://github.com/DuyTaDinh/ipatool-gui/releases/latest/download/IpaToolGui.exe) rồi chạy.
   Nếu Windows SmartScreen cảnh báo (exe chưa ký số): **More info → Run anyway**.
2. Lần đầu, app tự tải ipatool (~27 MB, vài giây).
3. Bấm **Đăng nhập**, nhập Apple ID và mật khẩu, rồi mã 2FA nếu Apple hỏi.
4. Tìm app, bấm **Tải IPA**. File được lưu ở `Downloads\IPA`.
5. Muốn cài lên iPhone: cài [Apple Devices](https://apps.microsoft.com/detail/9np83lwlpz9k), cắm iPhone bằng cáp rồi mở trang **iPhone**.
6. Đổi ngôn ngữ và giao diện ở **Cài đặt → Giao diện**.

Hướng dẫn chi tiết, gỡ cài đặt và xử lý lỗi: **[docs/INSTALL.vi.md](docs/INSTALL.vi.md)**.

### Yêu cầu

- Windows 10 (1903 trở lên) hoặc Windows 11, x64 hoặc ARM64. .NET Framework 4.8 đã có sẵn trong Windows.
- Apple ID đã từng dùng App Store.
- Để cài lên iPhone hoặc iPad: [Apple Devices](https://apps.microsoft.com/detail/9np83lwlpz9k) hoặc iTunes, để có driver USB của Apple. Máy ARM64 cần Windows 11.
- Truy cập được `github.com`, `itunes.apple.com` và máy chủ App Store của Apple.

## Câu hỏi thường gặp

<details>
<summary><b>Có tải được app đã bị gỡ khỏi App Store không?</b></summary>

Được, nếu Apple ID này từng tải hoặc mua app đó và Apple vẫn còn giữ file. Mở **App đã sở hữu**, hoặc tìm bằng App ID. App bạn chưa từng có thì không tải được, vì Apple không cấp giấy phép mới cho app đó nữa.
</details>

<details>
<summary><b>Đăng nhập bị lỗi <code>HTTP 403</code> / <code>unexpected response from Apple</code></b></summary>

Thường do dùng ipatool cũ: Apple đổi cách đăng nhập, ipatool 2.8.0 trở lên đã sửa. Vào **Cài đặt → Kiểm tra &amp; cập nhật**. Nếu vẫn lỗi, đợi vài phút rồi thử lại.
</details>

<details>
<summary><b><code>license is required</code> khi tải</b></summary>

Apple ID chưa sở hữu app. Với app miễn phí, bật **Cài đặt → Tự nhận license**. Với app trả phí, phải mua trên iPhone/Mac bằng Apple ID đó trước.
</details>

<details>
<summary><b>Báo "Chưa đăng nhập" dù trước đây đã đăng nhập ipatool CLI</b></summary>

Phiên cũ được mã hóa bằng passphrase khác. Bạn có thể đăng nhập lại, hoặc nhập passphrase cũ ở **Cài đặt → Phiên đăng nhập & bảo mật → ⋯ → Dùng passphrase khác**.
</details>

<details>
<summary><b>Có cài được file IPA đã tải không?</b></summary>

Được: cắm iPhone hoặc iPad vào máy rồi bấm **Cài**. IPA tải từ App Store được mã hóa (FairPlay) và gắn với Apple ID đã tải nó, nên chỉ dùng được trên thiết bị **đăng nhập cùng Apple ID đó**. Đây là bản build gốc của Apple, không phải bản crack.
</details>

<details>
<summary><b>App không nhận iPhone</b></summary>

Cài [Apple Devices](https://apps.microsoft.com/detail/9np83lwlpz9k) từ Microsoft Store (hoặc iTunes) và mở nó một lần, vì Windows cần driver của Apple để kết nối với iPhone. Sau đó cắm iPhone bằng cáp truyền được dữ liệu, mở khoá máy và bấm **Tin cậy**. Xem thêm: [docs/INSTALL.vi.md](docs/INSTALL.vi.md#8-cài-lên-iphone-hoặc-ipad).
</details>

<details>
<summary><b>Tìm theo tên báo lỗi <code>country code is invalid</code></b></summary>

Đây là lỗi của ipatool 2.8.1, đã sửa ở 2.8.2. Vào **Cài đặt → Kiểm tra &amp; cập nhật**.
</details>

<details>
<summary><b>Vì sao SmartScreen cảnh báo? File exe có an toàn không?</b></summary>

File exe chưa được ký số, nên SmartScreen luôn cảnh báo với file mới. Mỗi bản phát hành đều được GitHub Actions build từ mã nguồn trong repo này, kèm SHA-256 và *build provenance attestation*. Nhờ đó bạn kiểm chứng được file tải về đúng là do CI của repo này build ra: xem [docs/INSTALL.vi.md](docs/INSTALL.vi.md#2-tải-về).
</details>

Xem thêm: [docs/INSTALL.vi.md#xử-lý-sự-cố](docs/INSTALL.vi.md#xử-lý-sự-cố).

## Bảo mật & quyền riêng tư

- Mật khẩu chỉ được chuyển cho `ipatool.exe` chạy trên máy bạn. App **không lưu** và **không gửi** mật khẩu đi đâu khác.
- Phiên do ipatool mã hóa; khóa ngẫu nhiên được cất bằng Windows DPAPI.
- Những gì app đọc từ iPhone (tên, đời máy, iOS, dung lượng, app đã cài) chỉ nằm trên máy tính của bạn.
- App chỉ kết nối tới GitHub (tải ipatool và bộ công cụ iPhone, kiểm tra cập nhật), Apple (App Store, iTunes Lookup/Search) và, nếu bạn dùng Wi-Fi, chính iPhone hoặc iPad của bạn trong mạng nội bộ. Không có analytics hay telemetry.

Chi tiết và cách báo lỗ hổng: [SECURITY.vi.md](SECURITY.vi.md).

## Build từ mã nguồn

Chỉ máy build mới cần [.NET SDK 6+](https://dotnet.microsoft.com/download):

```powershell
git clone https://github.com/DuyTaDinh/ipatool-gui.git
cd ipatool-gui
./build.ps1                 # → dist\IpaToolGui.exe
dotnet test tests/IpaToolGui.Tests
```

Test dùng bản giả của ipatool và bộ công cụ iPhone (`tests/FakeTools`), nên không cần Apple ID hay iPhone. Đặt biến môi trường `IPATOOLGUI_DATA` trỏ tới một thư mục trống để bản build có cài đặt và danh sách riêng. Phiên của Apple ID đầu tiên (`%USERPROFILE%\.ipatool`) vẫn dùng chung: đăng nhập, đăng xuất hay đặt lại phiên ở đó sẽ ảnh hưởng tới phiên thật. Muốn tách cả phần này, đặt `HOMEDRIVE` và `HOMEPATH` trỏ tới thư mục khác.

GitHub Actions build và chạy test cho mỗi pull request và mỗi lần push lên `main`. Push tag `vX.Y.Z` sẽ phát hành bản mới kèm `IpaToolGui.exe`, file `.sha256` và provenance attestation. Trước khi tạo tag, hãy viết điểm mới cho người dùng vào `docs/releases/X.Y.Z.md`; `release-notes.ps1` ghép file này với `docs/release-notes.md`. Bộ công cụ iPhone có workflow riêng là [device-tools.yml](.github/workflows/device-tools.yml); phần ghi chú đầu file giải thích cách phát hành bản mới.

```
src/IpaToolGui/
├─ MainWindow.xaml(.cs)   giao diện và luồng xử lý
│  ├─ .Accounts.cs        các Apple ID: đổi, đăng nhập, đăng xuất, phiên hết hạn
│  ├─ .Purchases.cs       app đã sở hữu: cache, lọc, tab, chọn nhiều
│  ├─ .Device.cs          trang iPhone và hàng đợi cài đặt
│  ├─ .Wifi.cs            thiết bị qua Wi-Fi: tìm máy và trang hiển thị gì trong lúc đó
│  └─ .Queue.cs           lượt tải chưa xong, hỏi lại sau khi mở lại app
├─ Cli/CliMain.cs         lệnh ipatool-gui: accounts, run, devices, install
├─ Languages/*.json       chuỗi giao diện, mỗi ngôn ngữ một file
├─ Themes/                Colors.Dark/Light.xaml (bảng màu) + Theme.xaml (style)
├─ Controls/              vòng xoay chờ, hộp hỏi theo giao diện của app, các dòng của trang Cài đặt
├─ Models/Models.cs       AppItem, DownloadJob, VersionItem
└─ Services/
   ├─ IpaTool.cs          chạy ipatool (--format json) và đọc kết quả
   ├─ Accounts.cs         các Apple ID đã lưu và thư mục phiên của từng tài khoản
   ├─ Updater.cs          tìm/tải/kiểm tra/cài ipatool; kiểm tra bản GUI mới
   ├─ SelfUpdate.cs       thay IpaToolGui.exe bằng bản mới hơn
   ├─ Itunes.cs           iTunes Lookup/Search API: thông tin store, ảnh, tìm kiếm dự phòng
   ├─ DeviceTools.cs      chạy ideviceinfo / ideviceinstaller; tải và kiểm tra bộ công cụ
   ├─ Usbmux.cs           hỏi driver của Apple xem thiết bị nào đang cắm
   ├─ WifiLink.cs         tìm thiết bị qua Wi-Fi và giữ kết nối
   ├─ DeviceMux.cs        dẫn bộ công cụ iPhone tới thiết bị qua Wi-Fi
   ├─ Lockdown.cs         hồ sơ ghép đôi và phiên mã hoá với thiết bị
   ├─ AppStatus.cs        so phiên bản và chọn nút chính cho từng app
   ├─ PurchaseCache.cs    danh sách app đã sở hữu, lưu theo từng Apple ID
   ├─ Feedback.cs         link tới biểu mẫu GitHub; bỏ thông tin cá nhân khỏi nhật ký
   ├─ Loc.cs              đa ngôn ngữ + markup extension {l:Tr key} cho XAML
   ├─ ThemeManager.cs     giao diện tối/sáng/theo hệ thống, thanh tiêu đề tối
   ├─ FolderPicker.cs     hộp thoại chọn thư mục kiểu Windows mới
   └─ Common.cs           cài đặt (DPAPI), JSON, thông báo lỗi dễ hiểu
```

`src/IpaToolGui.Cli` build ra `ipatool-gui.exe`, một chương trình console nhỏ được nhúng trong app. Nó chỉ tìm `IpaToolGui.exe` rồi chạy lệnh nằm trong đó, nên app và lệnh luôn khớp nhau.

## Đóng góp

Rất hoan nghênh issue và pull request: sửa lỗi, chỉnh giao diện, và nhất là **bản dịch**. [CONTRIBUTING.vi.md](CONTRIBUTING.vi.md) hướng dẫn cách báo lỗi, build và chạy test, thêm ngôn ngữ và mở pull request. Mọi người tham gia đều tuân theo [Quy tắc ứng xử](CODE_OF_CONDUCT.vi.md).

## Giấy phép & ghi nhận

- Mã nguồn phát hành theo giấy phép **[MIT](LICENSE)**.
- [ipatool](https://github.com/majd/ipatool) © Majd Alfhaily, giấy phép MIT. App không đóng gói kèm ipatool mà tải bản chính thức khi chạy.
- Phần cài lên iPhone dùng công cụ dòng lệnh của [libimobiledevice](https://libimobiledevice.org) (LGPL-2.1 / GPL-2.0), cũng được tải khi cần và chạy như chương trình riêng. Xem [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
- Dự án **không liên kết, không được bảo trợ** bởi Apple Inc. Apple, App Store, Apple ID, iPhone, iPad và Mac là thương hiệu của Apple Inc.
- Chỉ tải app mà Apple ID của bạn có quyền tải (miễn phí hoặc đã mua), theo đúng điều khoản của Apple. Tác giả không chịu trách nhiệm nếu app bị dùng sai mục đích.
