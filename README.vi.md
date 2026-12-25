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

- **Không cần cài đặt.** Chỉ 1 file `IpaToolGui.exe` (~500 KB), chạy trên mọi máy Windows 10/11, không cần .NET, Python hay Node.
- **Luôn dùng ipatool mới nhất.** App tự tải bản chính thức từ GitHub, kiểm tra SHA-256 và tự cập nhật.
- **Từ App Store tới iPhone.** Cắm máy vào là mỗi app hiện đúng việc cần làm: cài, cập nhật, hoặc chọn phiên bản cũ còn chạy được trên máy.
- **Dễ dùng, đúng ngôn ngữ của bạn.** Có Tiếng Việt, English, 简体中文, 한국어, Türkçe và Русский, giao diện Tối/Sáng. Thông báo lỗi kèm hướng dẫn cách sửa.

## Tính năng

| | |
|---|---|
| 🔎 **Tìm app** | Theo tên, **bundle ID** (`com.facebook.Facebook`) hoặc **App ID** (`284882215`). Lọc iPhone/iPad và Mac. Có thể dán thẳng link App Store, và chọn quốc gia store ngay cạnh bộ lọc (app chỉ phát hành ở một số nước chỉ hiện trong store của nước đó). Tìm app không cần đăng nhập, và trang mở ra với các app miễn phí hàng đầu của nước đó. |
| 🖼️ **Xem trước như App Store** | Icon, **ảnh chụp màn hình**, mô tả, "Có gì mới", rating, dung lượng, iOS tối thiểu, nút **Mở trên App Store**. |
| 📱 **Cài lên iPhone / iPad** | Qua cáp USB. Mỗi app có một nút chính tự đổi theo máy của bạn: **Cài**, **Cập nhật**, hoặc **Cần iOS N** (mở danh sách phiên bản cũ). Cũng có thể thả file `.ipa` vào bất kỳ đâu trong cửa sổ. Cần driver USB của Apple, có trong [Apple Devices](https://apps.microsoft.com/detail/9np83lwlpz9k) hoặc iTunes. Xem [hướng dẫn](docs/INSTALL.vi.md#8-cài-lên-iphone-hoặc-ipad). |
| ⬇️ **Hàng đợi tải** | Thanh tiến độ, hủy, tải tiếp phần dở, mở thư mục chứa file, kiểm tra ổ đĩa còn chỗ trước khi tải và thông báo Windows khi mọi thứ xong. |
| 🕘 **Phiên bản cũ** | Liệt kê mọi phiên bản Apple còn lưu, xem số phiên bản và ngày phát hành, tải đúng bản cần. |
| 🛍️ **App đã sở hữu** | Mọi app Apple ID đã tải/mua, kể cả app đã bị gỡ khỏi Store. Danh sách được lưu trên máy nên mở ra là có ngay, có ô lọc, và cho biết app nào còn thiếu hoặc đã cũ trên iPhone. Chọn nhiều app để tải hoặc cài cùng lúc, hoặc bấm **Cập nhật tất cả**; cài xong có tổng kết app nào lỗi, vì sao, và nút thử lại. |
| ⭐ **Yêu thích** | Gắn sao cho app từ Tìm kiếm, App đã sở hữu hoặc khung chi tiết. Mỗi Apple ID có danh sách riêng (lưu trên máy ở `%LOCALAPPDATA%\IpaToolGui\favorites.json`), có lọc, sắp xếp và nút làm mới báo khi có version mới. |
| 🔐 **Đăng nhập Apple ID** | Hỗ trợ xác thực 2 bước. Phiên được mã hóa, khóa cất bằng Windows DPAPI. |
| 🤖 **Terminal & AI agent** | Tuỳ chọn tạo shortcut Start Menu (tìm app bằng Windows Search) và thêm ipatool vào PATH của user, để terminal hoặc AI agent (Claude Code, Codex, Cursor…) chạy `ipatool` bằng phiên đã đăng nhập trong app. Xem [hướng dẫn cài đặt](docs/INSTALL.vi.md#11-dùng-chung-với-ipatool-dòng-lệnh). |
| 🎟️ **Tự nhận license** | App miễn phí chưa sở hữu được tự "Nhận" như trên App Store. Không bao giờ mua app trả phí. |
| 🌐 **6 ngôn ngữ** | Tự theo ngôn ngữ Windows; đổi bất kỳ lúc nào, không cần khởi động lại. |
| 🌗 **Tối / Sáng / Theo hệ thống** | Mặc định theo Windows, đổi theo cả thanh tiêu đề cửa sổ. |
| 🔄 **Tự cập nhật** | ipatool tự cập nhật; app báo khi có bản IPA Tool GUI mới. |
| 🧾 **Nhật ký** | Các lệnh ipatool đã chạy và kết quả, các lượt cài và lỗi của bộ công cụ iPhone, với mật khẩu, mã 2FA, passphrase và mã định danh iPhone được ẩn. |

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

**Yêu cầu:** Windows 10 (1903 trở lên) hoặc Windows 11, x64/ARM64; Apple ID đã từng dùng App Store; truy cập được GitHub và máy chủ Apple. Để cài lên iPhone/iPad: thêm [Apple Devices](https://apps.microsoft.com/detail/9np83lwlpz9k) hoặc iTunes (driver USB của Apple); máy ARM64 cần Windows 11.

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

Phiên cũ được mã hóa bằng passphrase khác. Bạn có thể đăng nhập lại, hoặc nhập passphrase cũ ở **Cài đặt → Dùng passphrase khác**.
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
- App chỉ kết nối tới GitHub (tải ipatool và bộ công cụ iPhone, kiểm tra cập nhật) và Apple (App Store, iTunes Lookup/Search). Không có analytics hay telemetry.

Chi tiết và cách báo lỗ hổng: [SECURITY.vi.md](SECURITY.vi.md).

## Build từ mã nguồn

Chỉ máy build mới cần [.NET SDK 6+](https://dotnet.microsoft.com/download):

```powershell
git clone https://github.com/DuyTaDinh/ipatool-gui.git
cd ipatool-gui
./build.ps1                 # → dist\IpaToolGui.exe
dotnet test tests/IpaToolGui.Tests
```

Test dùng bản giả của ipatool và bộ công cụ iPhone (`tests/FakeTools`), nên không cần Apple ID hay iPhone. Đặt biến môi trường `IPATOOLGUI_DATA` trỏ tới một thư mục trống để bản build có cài đặt và danh sách riêng. Phiên đăng nhập Apple ID (`%USERPROFILE%\.ipatool`) vẫn dùng chung: đăng nhập, đăng xuất hay đặt lại phiên ở đó sẽ ảnh hưởng tới phiên thật.

GitHub Actions build và chạy test cho mỗi pull request và mỗi lần push lên `main`. Push tag `vX.Y.Z` sẽ phát hành bản mới kèm `IpaToolGui.exe`, file `.sha256` và provenance attestation. Trước khi tạo tag, hãy viết điểm mới cho người dùng vào `docs/releases/X.Y.Z.md`; `release-notes.ps1` ghép file này với `docs/release-notes.md`. Bộ công cụ iPhone có workflow riêng là [device-tools.yml](.github/workflows/device-tools.yml); phần ghi chú đầu file giải thích cách phát hành bản mới.

```
src/IpaToolGui/
├─ MainWindow.xaml(.cs)   giao diện và luồng xử lý
│  ├─ .Purchases.cs       app đã sở hữu: cache, lọc, tab, chọn nhiều
│  └─ .Device.cs          trang iPhone và hàng đợi cài đặt
├─ Languages/*.json       chuỗi giao diện, mỗi ngôn ngữ một file
├─ Themes/                Colors.Dark/Light.xaml (bảng màu) + Theme.xaml (style)
├─ Controls/Spinner       vòng xoay chờ
├─ Models/Models.cs       AppItem, DownloadJob, VersionItem
└─ Services/
   ├─ IpaTool.cs          chạy ipatool (--format json) và đọc kết quả
   ├─ Updater.cs          tìm/tải/kiểm tra/cài ipatool; kiểm tra bản GUI mới
   ├─ Itunes.cs           iTunes Lookup/Search API: thông tin store, ảnh, tìm kiếm dự phòng
   ├─ DeviceTools.cs      chạy ideviceinfo / ideviceinstaller; tải và kiểm tra bộ công cụ
   ├─ Usbmux.cs           hỏi driver của Apple xem thiết bị nào đang cắm
   ├─ AppStatus.cs        so phiên bản và chọn nút chính cho từng app
   ├─ PurchaseCache.cs    danh sách app đã sở hữu, lưu theo từng Apple ID
   ├─ Loc.cs              đa ngôn ngữ + markup extension {l:Tr key} cho XAML
   ├─ ThemeManager.cs     giao diện tối/sáng/theo hệ thống, thanh tiêu đề tối
   ├─ FolderPicker.cs     hộp thoại chọn thư mục kiểu Windows mới
   └─ Common.cs           cài đặt (DPAPI), JSON, thông báo lỗi dễ hiểu
```

## Đóng góp

Rất hoan nghênh issue và pull request: sửa lỗi, chỉnh giao diện, và nhất là **bản dịch**.

- **Thêm hoặc sửa ngôn ngữ:** chép `src/IpaToolGui/Languages/en.json` thành `<mã>.json`, dịch phần giá trị (giữ nguyên `{0}`, `{1}`), rồi thêm ngôn ngữ vào `Loc.Languages` trong `Services/Loc.cs` và một nút ở trang Cài đặt trong `MainWindow.xaml`. Mọi file ngôn ngữ phải có đủ các key như `en.json`.
- **Tài liệu:** mỗi tài liệu có bản tiếng Anh (`TÊN.md`), bản tiếng Việt (`TÊN.vi.md`), bản tiếng Trung giản thể (`TÊN.zh-Hans.md`) và bản tiếng Nga (`TÊN.ru.md`), liên kết qua lại ở đầu file. Sửa một bản thì cập nhật cả các bản còn lại. `CHANGELOG.md`, `LICENSE` và `THIRD_PARTY_NOTICES.md` chỉ có tiếng Anh.
- **Báo lỗi:** dùng mẫu [Bug report](https://github.com/DuyTaDinh/ipatool-gui/issues/new/choose) và đính kèm **Nhật ký** (không bao giờ kèm mật khẩu).
- **Lỗi của chính ipatool** (CLI cũng lỗi y như vậy): báo tại [majd/ipatool](https://github.com/majd/ipatool/issues).
- **Pull request:** đảm bảo `./build.ps1` và test đều chạy thành công, mô tả thay đổi, và kèm ảnh chụp nếu đổi giao diện.

## Giấy phép & ghi nhận

- Mã nguồn phát hành theo giấy phép **[MIT](LICENSE)**.
- [ipatool](https://github.com/majd/ipatool) © Majd Alfhaily, giấy phép MIT. App không đóng gói kèm ipatool mà tải bản chính thức khi chạy.
- Phần cài lên iPhone dùng công cụ dòng lệnh của [libimobiledevice](https://libimobiledevice.org) (LGPL-2.1 / GPL-2.0), cũng được tải khi cần và chạy như chương trình riêng. Xem [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
- Dự án **không liên kết, không được bảo trợ** bởi Apple Inc. Apple, App Store, Apple ID là thương hiệu của Apple Inc.
- Chỉ dùng để tải app mà Apple ID của bạn có quyền tải (miễn phí hoặc đã mua).
