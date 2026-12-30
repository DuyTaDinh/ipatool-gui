# Hướng dẫn cài đặt & sử dụng

[← Về README](../README.vi.md) · [English](INSTALL.md) · **Tiếng Việt** · [简体中文](INSTALL.zh-Hans.md) · [Русский](INSTALL.ru.md)

- [1. Yêu cầu](#1-yêu-cầu)
- [2. Tải về](#2-tải-về)
- [3. Chạy lần đầu](#3-chạy-lần-đầu)
- [4. Đăng nhập Apple ID](#4-đăng-nhập-apple-id)
- [5. Tìm và tải IPA](#5-tìm-và-tải-ipa)
- [6. Tải phiên bản cũ](#6-tải-phiên-bản-cũ)
- [7. App đã sở hữu](#7-app-đã-sở-hữu)
- [8. Cài lên iPhone hoặc iPad](#8-cài-lên-iphone-hoặc-ipad)
- [9. Ngôn ngữ & giao diện](#9-ngôn-ngữ--giao-diện)
- [10. Cập nhật](#10-cập-nhật)
- [11. Dùng chung với ipatool dòng lệnh](#11-dùng-chung-với-ipatool-dòng-lệnh)
- [12. Gỡ cài đặt](#12-gỡ-cài-đặt)
- [Xử lý sự cố](#xử-lý-sự-cố)

---

## 1. Yêu cầu

| | |
|---|---|
| Hệ điều hành | Windows 10 bản 1903 trở lên, hoặc Windows 11 (x64 / ARM64) |
| Phần mềm cần cài | Không có. .NET Framework 4.8 đã có sẵn trong Windows |
| Tài khoản | Apple ID đã từng dùng App Store (đã đồng ý điều khoản mới nhất của Apple) |
| Để cài lên iPhone/iPad | [Apple Devices](https://apps.microsoft.com/detail/9np83lwlpz9k) từ Microsoft Store, hoặc iTunes (driver USB của Apple), và một sợi cáp USB. Máy ARM64 cần Windows 11 |
| Mạng | Truy cập được `github.com`, `api.github.com`, `itunes.apple.com` và máy chủ App Store |

## 2. Tải về

1. Vào trang [Releases](https://github.com/DuyTaDinh/ipatool-gui/releases/latest) và tải **`IpaToolGui.exe`**.
2. Đặt file ở đâu cũng được, ví dụ `D:\Tools\IpaToolGui.exe`. App không cần cài đặt, không ghi vào Program Files. Thứ duy nhất app đặt ra ngoài thư mục của nó là tuỳ chọn: shortcut trong Start Menu và ipatool trong PATH của user (mục 3).
3. *(Không bắt buộc)* Kiểm tra file là bản gốc:
   - So sánh checksum với file `IpaToolGui.exe.sha256` trên trang Release:

     ```powershell
     (Get-FileHash .\IpaToolGui.exe -Algorithm SHA256).Hash
     ```

   - Hoặc kiểm tra build provenance (chứng minh file do GitHub Actions của repo này build), dùng [GitHub CLI](https://cli.github.com/):

     ```powershell
     gh attestation verify .\IpaToolGui.exe --repo DuyTaDinh/ipatool-gui
     ```

## 3. Chạy lần đầu

1. Mở `IpaToolGui.exe`.
2. Nếu Windows hiện **"Windows protected your PC"** (SmartScreen): bấm **More info → Run anyway**.
   Cảnh báo này xuất hiện vì file exe chưa được ký số (chứng chỉ ký số tốn phí), không phải vì app có mã độc. Toàn bộ mã nguồn có trong repo và mỗi bản phát hành đều được build bằng GitHub Actions.
   > Nếu tải file qua trình duyệt mà nút *Run anyway* không hiện: chuột phải file → **Properties** → tích **Unblock** → **OK**.
3. Màn hình **Chuẩn bị ipatool** hiện ra: app tự tải bản ipatool mới nhất (~27 MB) từ GitHub và kiểm tra SHA-256.
   - Nếu mạng chặn GitHub: bấm **Chọn file ipatool.exe có sẵn...** rồi chọn file `ipatool-x.y.z-windows-amd64.exe` đã tải sẵn từ [majd/ipatool/releases](https://github.com/majd/ipatool/releases) (giải nén file `.tar.gz` trước).
   - Ô **Thêm vào Start Menu và PATH** được tích sẵn. App tạo shortcut trong Start Menu để Windows Search tìm thấy **IPA Tool GUI**, và thêm `%LOCALAPPDATA%\IpaToolGui\bin` vào PATH của user để terminal hoặc AI agent (Claude Code, Codex, Cursor…) gõ `ipatool` là chạy được. Không cần quyền admin. Nếu bạn chuyển exe sang chỗ khác, lần mở app sau shortcut tự trỏ theo. Bỏ tích nếu không muốn; đổi lại sau trong **Cài đặt → ipatool**.

## 4. Đăng nhập Apple ID

1. Bấm **Đăng nhập** ở góc dưới bên trái.
2. Nhập Apple ID (email hoặc số điện thoại) và mật khẩu, rồi bấm **Đăng nhập**.
   - Lần đăng nhập **đầu tiên** có thể mất vài phút: ipatool tải một lần các thành phần cần thiết, rồi tạo thiết bị ảo trên máy bạn. Cửa sổ đăng nhập hiện thanh tiến trình, thời gian đã chạy và bước hiện tại. Xem [SECURITY.vi.md](../SECURITY.vi.md#ipatool-kết-nối-tới-đâu) để biết ipatool tải những gì.
3. Nếu tài khoản bật **xác thực 2 bước**, Apple sẽ gửi thông báo tới iPhone/iPad/Mac của bạn:
   bấm **Cho phép** trên thiết bị, nhập **mã 6 số** vào app rồi bấm **Xác nhận mã**.
4. Đăng nhập thành công thì tên và email hiện ở góc dưới bên trái. Lần sau mở app không cần đăng nhập lại.

> **Mẹo:** không cần đăng nhập vẫn tìm và xem được app iPhone/iPad và Mac. Tải IPA, xem phiên bản cũ và **App đã sở hữu** thì cần.

### Dùng nhiều Apple ID

Bấm vào tên bạn ở góc dưới bên trái để mở danh sách Apple ID.

- **Thêm Apple ID khác...** để đăng nhập thêm một tài khoản. Các tài khoản kia vẫn đăng nhập. Chọn luôn quốc gia App Store của tài khoản đó: app nhớ riêng cho từng Apple ID.
- Bấm vào một Apple ID để dùng. App đã sở hữu, yêu thích và quốc gia store đổi theo. App đang tải hoặc đang chờ vẫn dùng Apple ID lúc bạn bấm tải.
- **Đăng xuất** gỡ Apple ID đang dùng khỏi máy; các tài khoản khác vẫn còn.
- Khi một phiên hết hạn, app nhắc bạn đăng nhập lại đúng Apple ID đó. Sau đó các app đang chờ tự tải tiếp. Bấm **Đăng nhập lại** trên một app đang chờ trong **Tải xuống** cũng được.
- Khi tải lỗi vì khác quốc gia hoặc thiếu license, bấm **Dùng Apple ID khác** ở mục **Tải xuống** để thử bằng tài khoản khác.

## 5. Tìm và tải IPA

1. Mục **Tìm & tải app** mở ra với các app iPhone miễn phí hàng đầu của store đang chọn. Gõ một trong các kiểu sau:
   - Tên app: `Wikipedia`
   - Bundle ID: `org.wikimedia.wikipedia`
   - App ID (số trong link App Store dạng `apps.apple.com/.../id324715238`): `324715238`
   - hoặc dán nguyên link App Store: `https://apps.apple.com/vn/app/wikipedia/id324715238` (app dùng quốc gia trong link cho lần tra đó)
2. Chọn **nền tảng** (mặc định iPhone/iPad), **số kết quả** và quốc gia **Store** nếu cần, rồi nhấn **Enter**.
   App chỉ phát hành ở một số nước chỉ hiện trong store của nước đó: ví dụ game chỉ phát hành ở Trung Quốc thì chọn `CN China` trong danh sách **Store** (gõ `CN` để nhảy tới). Giá trị này dùng chung với **Cài đặt → Quốc gia App Store**.
3. Bấm vào một app để xem **chi tiết**: ảnh chụp màn hình, mô tả, "Có gì mới", nút **Mở trên App Store**.
4. Bấm **Tải IPA**. App được thêm vào hàng đợi ở mục **Tải xuống**, có thanh tiến độ. Khi đang cắm iPhone, nút chính đổi thành **Cài** hoặc **Cập nhật** (mục 8), còn **Tải IPA** nằm trong menu **…**.
5. Tải xong, bấm nút hình thư mục (**Mở thư mục**) để thấy file `bundleID_appID_version.ipa`. Nếu bạn đang ở cửa sổ khác, Windows sẽ hiện thông báo.
6. Muốn bỏ một file IPA đã tải, bấm nút thùng rác (**Xóa file**) trên dòng của nó. File được chuyển vào Thùng rác; nếu ổ đĩa không có Thùng rác (USB, thư mục mạng) app sẽ báo là file bị xóa hẳn.
7. Khi có nhiều file, dùng ô lọc ở đầu mục **Tải xuống**, hoặc bấm **Nặng nhất** để thấy file nào tốn chỗ nhất. Muốn thư mục luôn gọn, bật **Cài đặt → Xóa file IPA sau khi cài xong**: file chỉ tải về để cài sẽ bị xóa hẳn khi app đã nằm trên thiết bị.

Khi mất mạng hoặc gửi quá nhiều yêu cầu tới Apple, lượt tải sẽ chờ 2 phút rồi tự thử lại, tối đa 3 lần. Các lượt phía sau cũng chờ theo. Nút **Thử lại app lỗi** chạy lại tất cả những lượt bị lỗi.

Thư mục lưu mặc định là `%USERPROFILE%\Downloads\IPA`. Đổi trong **Cài đặt → Thư mục lưu file IPA**. App chỉ bắt đầu tải khi ổ đĩa còn đủ chỗ.

### App chưa sở hữu
- **App miễn phí:** khi bật **Cài đặt → Tự nhận license cho app miễn phí** (mặc định bật), app tự "Nhận" giống bấm GET trên App Store. Nếu Apple vừa đổi điều khoản App Store, ipatool sẽ đồng ý thay bạn ngay lúc đó; hãy tắt tuỳ chọn này nếu muốn tự đồng ý trên thiết bị.
- **App trả phí:** phải mua trên iPhone/Mac bằng Apple ID đó trước. IPA Tool GUI **không bao giờ** thanh toán thay bạn.

### App đặt trước
App chưa phát hành có nhãn **Sắp ra mắt <ngày>**. Chưa có IPA để tải cho tới ngày phát hành.

### Hủy / tải tiếp
Bấm **Hủy** để dừng. Bấm **Thử lại** để tải tiếp từ phần đã tải, không phải tải lại từ đầu.

Nếu bạn đóng app khi vẫn còn app đang tải hoặc đang chờ, lần mở sau app hỏi bạn muốn **Tiếp tục** (vẫn dùng Apple ID cũ, và cài lên đúng máy cũ nếu máy đang kết nối) hay **Bỏ**.

## 6. Tải phiên bản cũ

1. Bấm **Phiên bản cũ** trên thẻ app (hoặc trong trang chi tiết).
2. App liệt kê toàn bộ phiên bản Apple còn lưu, **mới nhất ở trên cùng**. Vài bản đầu tự hiện số phiên bản và ngày phát hành;
   bấm **Xem số phiên bản** hoặc **Lấy số phiên bản cho 10 bản tiếp theo** để xem thêm (mỗi bản mất khoảng 1–3 giây).
3. Bấm **Tải bản này** ở bản cần tải. Khi đang kết nối iPhone, nút này đổi thành **Cài** và làm cả hai việc.

## 7. App đã sở hữu

Mục **App đã sở hữu** liệt kê mọi app mà Apple ID đã từng tải hoặc mua, kể cả app đã bị gỡ khỏi App Store nếu Apple còn lưu. Danh sách được lưu trên máy nên mở ra là có ngay, rồi tự làm mới ở nền. Lần đầu, nếu tài khoản có nhiều app thì có thể mất vài phút.

- **Lọc** theo tên, nhà phát triển, bundle ID, App ID, hoặc chọn nền tảng.
- Khi đang cắm iPhone, các tab **Chưa có trên iPhone**, **Đã có trên iPhone** và **Cần cập nhật** so danh sách với máy; nút **Cập nhật tất cả** cập nhật mọi app đã cũ.
- **Tích nhiều app** để tải hoặc cài cùng lúc. Cài xong, mục **Tải xuống** cho biết bao nhiêu app thành công, gom các app lỗi theo từng nguyên nhân, và có nút **Thử lại app lỗi**.
- Menu **…** của mỗi app có phiên bản cũ, bundle ID và trang App Store.

Khi đăng xuất, app xoá danh sách đã lưu khỏi máy.

## 8. Cài lên iPhone hoặc iPad

1. Cài [Apple Devices](https://apps.microsoft.com/detail/9np83lwlpz9k) từ Microsoft Store, hoặc iTunes, rồi mở nó một lần. Windows cần driver của Apple để kết nối với iPhone.
2. Cắm máy bằng cáp USB và mở khoá. Mở trang **iPhone** trong app.
3. Lần đầu, bấm **Tải bộ công cụ**. App tải các công cụ giao tiếp với iPhone từ GitHub releases của dự án này và kiểm tra SHA-256.
4. Bấm **Tin cậy** trên iPhone rồi nhập mật mã. Trang sẽ hiện tên máy, đời máy, phiên bản iOS và dung lượng còn trống.

Từ lúc này mỗi app có một nút chính:

| Nút | Ý nghĩa |
|---|---|
| **Cài** | Tải IPA nếu máy tính chưa có, rồi cài |
| **Cập nhật** | App Store có bản mới hơn bản trên iPhone. Dữ liệu của app được giữ nguyên |
| **Cần iOS N** | Bản hiện tại không chạy được trên máy của bạn. Bấm để chọn bản cũ hơn. Ô **Cài lên iPhone sau khi tải xong** được tích sẵn; bỏ tích nếu chỉ muốn tải |
| **Tải IPA** | Máy đã có bản hiện tại |

Trong lúc app đang được tải hoặc cài, nút của nó hiện tiến độ. Nút **Cập nhật tất cả** ở trang iPhone cập nhật mọi app đã cũ.

Muốn cài file IPA có sẵn, thả file vào bất kỳ đâu trong cửa sổ hoặc bấm **Cài từ file IPA...**.

Muốn gỡ một app khỏi máy, mở phần chi tiết của app rồi bấm **Gỡ khỏi iPhone** (hoặc iPad). Dữ liệu của app trên máy cũng bị xóa theo, trừ phần app lưu trên iCloud. Nếu chính app đó đang chờ cài lên máy này thì lượt cài bị huỷ; việc tải vẫn chạy tiếp.

IPA từ App Store chỉ dùng được trên máy **đăng nhập đúng Apple ID đã tải nó**. App không ký lại file.

**Nên biết**

- Khi cắm nhiều máy, app dùng máy đầu tiên đã sẵn sàng. App đang chờ cài sẽ chỉ cài vào đúng máy bạn đã chọn: nếu bạn cắm máy khác vào, app không bị cài nhầm sang đó.
- Nếu huỷ trong lúc đang chép file thì iPhone không thay đổi gì. Chép xong rồi thì iPhone sẽ tự cài nốt.

### Không cần cáp (Wi-Fi)

1. Cắm cáp một lần và tích **Dùng cả qua Wi-Fi** ở trang **iPhone**.
2. Rút cáp. Trang sẽ tìm thiết bị rồi hiện lại, có chữ **Wi-Fi** cạnh tên máy. Từ đó app tự tìm thấy thiết bị khi máy tính và thiết bị ở cùng một mạng.

- Hãy để máy mở khoá trong lúc đang chép app. Nếu mất kết nối, app đang cài sẽ dừng và có thể thử lại. Các app phía sau sẽ đợi và tự cài tiếp khi thiết bị quay lại.
- Cắm cáp lúc nào cũng được: app tiếp theo sẽ đi qua cáp.
- Nếu có nhiều thiết bị dùng Wi-Fi, app chọn máy đang có app đợi cài, rồi đến máy bạn cắm cáp gần đây nhất. Máy đang cắm cáp được ưu tiên hơn máy qua Wi-Fi.
- App nặng sẽ lâu hơn so với dùng cáp.
- Mạng khách, mạng công ty và VPN thường không cho các máy thấy nhau. Khi đó hãy dùng cáp.
- Vẫn phải giữ Apple Devices (hoặc iTunes) trên máy: phần mềm này lưu thoả thuận giữa máy tính và thiết bị khi bạn bấm **Tin cậy**.

## 9. Ngôn ngữ & giao diện

Vào **Cài đặt → Giao diện**:

- **Ngôn ngữ:** *Tự động (theo Windows)* (mặc định) dùng theo ngôn ngữ hiển thị của Windows, không có thì dùng English. Hoặc chọn Tiếng Việt, English, 简体中文, 한국어, Türkçe hoặc Русский. Đổi xong áp dụng ngay.
- **Chế độ màu:** *Theo hệ thống* (mặc định) đi theo cài đặt Sáng/Tối của Windows, kể cả thanh tiêu đề cửa sổ. Hoặc cố định **Tối** hay **Sáng**.

### Phím tắt

`Ctrl+1` … `Ctrl+7` mở các trang theo thứ tự từ trên xuống, `Ctrl+F` nhảy tới ô tìm hoặc ô lọc, `F5` làm mới trang và `Esc` đóng cửa sổ con trong app. Phím `Tab` đi qua mọi thứ trên trang, có viền bao quanh chỗ đang chọn. Trình đọc màn hình như Narrator đọc được tên của mọi nút và ô nhập.

## 10. Cập nhật

- **ipatool:** mỗi lần mở app sẽ tự kiểm tra và cập nhật bản mới nhất. Kiểm tra thủ công bằng nút ⟳ ở góc dưới bên trái, hoặc **Cài đặt → Kiểm tra & cập nhật**.
- **IPA Tool GUI:** khi có bản mới trên GitHub Releases, app hiện thông báo và có nút **Cập nhật & mở lại** trong **Cài đặt → Giới thiệu**. App tự tải exe mới, kiểm tra SHA-256, thay vào chỗ file cũ rồi mở lại. Cài đặt và phiên đăng nhập được giữ nguyên. Nếu đang tải hoặc cài app, bạn cần đợi xong đã.
  - Bạn cũng có thể tự tải `IpaToolGui.exe` mới rồi mở nó. Nếu tìm thấy bản cũ bạn vẫn dùng, nó sẽ hỏi để thay bản đó; bản cũ đang mở thì được đóng trước.
  - Bản 1.3.0 trở về trước chưa có nút này: hãy cập nhật theo cách thứ hai. Nếu exe mới không tìm thấy bản cũ, hãy đóng app rồi tự thay file.

Tắt tự kiểm tra: tắt **Cài đặt → Tự cập nhật khi mở app**.

## 11. Dùng chung với ipatool dòng lệnh

**Cài đặt → Thêm vào Start Menu và PATH** đưa hai lệnh vào PATH của user: `ipatool-gui` và `ipatool`. Sau khi bật, mở terminal mới hoặc khởi động lại agent.

- **`ipatool-gui`** (dễ nhất, dùng được cho cả AI agent): chạy ipatool bằng phiên của bất kỳ Apple ID nào đã đăng nhập trong app mà không cần passphrase, và cài file IPA lên iPhone hoặc iPad đang cắm cáp.

  ```powershell
  ipatool-gui accounts
  ipatool-gui run -- search "wikipedia" --limit 5 --format json
  ipatool-gui run --account me@example.com -- download -i 284882215 -o . --format json
  ipatool-gui devices
  ipatool-gui install "$env:USERPROFILE\Downloads\IPA\app.ipa"
  ```

  `run` dùng Apple ID đang chọn trong app, trừ khi bạn ghi `--account`; mọi thứ sau `--` được chuyển nguyên cho ipatool. Đăng nhập và đăng xuất thì làm trong app: `run` từ chối `auth login` và `auth revoke`. `accounts`, `devices` và `install` nhận `--json` để chương trình khác đọc được, còn `ipatool-gui help` liệt kê đủ các lệnh. Cài qua Wi-Fi hiện chỉ có trong app. Nếu bạn chuyển `IpaToolGui.exe` sang chỗ khác, mở nó một lần để `ipatool-gui` tìm lại được.

- **Cho AI agent dùng:** bật tùy chọn trên, đăng nhập một lần trong app (agent sẽ không phải xử lý 2FA), khởi động lại agent rồi bảo nó dùng `ipatool-gui` (`ipatool-gui help` giải thích các lệnh). Agent không cần passphrase, nhưng vẫn tải được bằng các Apple ID của bạn và cài được lên máy của bạn, nên chỉ cho agent bạn tin tưởng dùng.

- **`ipatool` thuần:** trên Windows, ipatool mã hóa phiên đăng nhập bằng một *keychain passphrase*. App tự tạo passphrase ngẫu nhiên và cất bằng Windows DPAPI. `ipatool` thuần luôn dùng Apple ID đầu tiên, dù app đang chọn tài khoản nào: chỉ phiên đó nằm trong `%USERPROFILE%\.ipatool`. **Cài đặt → Phiên đăng nhập & bảo mật → ⋯ → Sao chép passphrase**, rồi chạy:

  ```powershell
  ipatool search "wikipedia" --keychain-passphrase "<passphrase>"
  ```

  Khi không bật tùy chọn PATH: `& "$env:LOCALAPPDATA\IpaToolGui\bin\ipatool.exe" ...`. Passphrase mở được phiên đăng nhập Apple ID của bạn, nên chỉ đưa cho agent bạn tin tưởng. Khi update ipatool, app thay file exe ngay trong thư mục đó nên PATH vẫn dùng được.

- **Đã đăng nhập CLI từ trước bằng passphrase của riêng bạn:** **Cài đặt → Phiên đăng nhập & bảo mật → ⋯ → Dùng passphrase khác...**, nhập passphrase đó rồi bấm **Lưu & kiểm tra**.

## 12. Gỡ cài đặt

1. Nếu đã bật **Thêm vào Start Menu và PATH**, tắt trong **Cài đặt → ipatool** trước. (Hoặc làm sau: xoá `IPA Tool GUI` khỏi Start Menu, và tìm *Edit environment variables for your account* trong Windows → **Path** → xoá dòng `...\IpaToolGui\bin`.)
2. Xóa file `IpaToolGui.exe`.
3. Xóa thư mục `%LOCALAPPDATA%\IpaToolGui` (chứa ipatool, bộ công cụ iPhone, cài đặt, các danh sách đã lưu và phiên của các Apple ID thêm sau) và `%PROGRAMDATA%\IpaToolGui` nếu có.
4. *(Tùy chọn)* Đăng xuất trong app trước, hoặc xóa `%USERPROFILE%\.ipatool` để xóa phiên đăng nhập.
5. File IPA đã tải nằm trong `Downloads\IPA`, giữ hay xóa tùy bạn.

---

## Xử lý sự cố

| Hiện tượng | Nguyên nhân thường gặp | Cách xử lý |
|---|---|---|
| `HTTP 403` / `unexpected response from Apple` khi đăng nhập | ipatool cũ, hoặc Apple tạm chặn | **Cài đặt → Kiểm tra & cập nhật**; đợi 15–30 phút rồi thử lại; thử mạng khác |
| Không thấy ô nhập mã 2FA | Apple không yêu cầu 2FA lần này | Bình thường, đăng nhập vẫn thành công |
| `apple did not complete verification` | Mã 2FA hết hạn | Bấm **‹ Đổi tài khoản**, đăng nhập lại để lấy mã mới |
| `account is disabled` | Apple ID bị khóa | Mở khóa tại [iforgot.apple.com](https://iforgot.apple.com) |
| `invalid credentials` | Sai Apple ID hoặc mật khẩu | Kiểm tra lại cả hai, hoặc thử đăng nhập ở [account.apple.com](https://account.apple.com) cho chắc |
| Báo "Chưa đăng nhập" dù đã đăng nhập CLI | Khác keychain passphrase | Đăng nhập lại, hoặc nhập passphrase cũ (mục 11) |
| "Đã dừng để không dùng nhầm Apple ID" | Một terminal đã đăng nhập Apple ID khác vào `%USERPROFILE%\.ipatool`, phiên mà Apple ID đầu tiên của app dùng chung với `ipatool` thường | Đăng nhập lại Apple ID đó trong app. Muốn dùng nhiều Apple ID từ terminal, hãy dùng `ipatool-gui run --account` (mục 11) |
| `license is required` | Apple ID chưa sở hữu app | Bật **Tự nhận license** (app miễn phí) / mua trên thiết bị (app trả phí) / **Dùng Apple ID khác** đã sở hữu app |
| `purchasing paid apps is not supported` | App trả phí chưa mua | Mua app trên iPhone/Mac bằng Apple ID này |
| `app not found` | Sai bundle ID, hoặc app không bán ở quốc gia của Apple ID | Kiểm tra lại ID; bấm **Dùng Apple ID khác** rồi chọn tài khoản cùng quốc gia với app |
| `country code is invalid` khi tìm theo tên | Lỗi của ipatool 2.8.1 | **Cài đặt → Kiểm tra & cập nhật**: đã sửa ở 2.8.2 |
| Không có icon / ảnh | App không có ở quốc gia đang chọn | Đổi **Cài đặt → Quốc gia App Store** (vd `us`, `vn`) |
| Không tải được ipatool lần đầu | Mạng chặn GitHub / proxy | Dùng **Chọn file ipatool.exe có sẵn...** (mục 3) |
| Terminal hoặc AI agent báo không nhận lệnh `ipatool` | Terminal/agent mở trước khi PATH đổi, hoặc chưa bật tuỳ chọn | Mở terminal mới hoặc khởi động lại agent; kiểm tra **Cài đặt → Thêm vào Start Menu và PATH** |
| Terminal chạy ipatool phiên bản khác | Một bản ipatool khác (scoop, winget, tải tay) đứng trước trong PATH | App cảnh báo khi bạn bật tuỳ chọn; gỡ bản kia hoặc gọi đường dẫn đầy đủ (mục 11) |
| `429 Too Many Requests` | Gửi quá nhiều yêu cầu | Đợi vài phút |
| "Ổ … không đủ chỗ" | Trong lúc lưu, lượt tải cần khoảng 1,5 lần dung lượng app | Dọn bớt ổ đĩa, hoặc đổi **Cài đặt → Thư mục lưu file IPA** |
| "Driver USB của Apple chưa chạy" | Chưa cài Apple Devices / iTunes, hoặc chưa mở lần nào | Cài [Apple Devices](https://apps.microsoft.com/detail/9np83lwlpz9k), mở một lần rồi bấm **Kiểm tra lại** |
| Đã cắm iPhone mà trang vẫn báo "Cắm iPhone hoặc iPad vào máy" | Cáp chỉ sạc, cắm qua hub, hoặc iPhone đang khoá | Đổi cáp, cắm thẳng vào máy tính và mở khoá iPhone |
| "… hiện không có trong mạng này" | Máy đang ngủ hoặc ở mạng khác, hoặc mạng không cho các máy thấy nhau (mạng khách, công ty, VPN). App vẫn tự tìm lại mỗi 30 giây | Mở khoá máy, kiểm tra Wi-Fi rồi bấm **Kiểm tra lại**. Hoặc cắm cáp: việc này cũng bật lại cài đặt nếu có gì đó đã tắt nó. **Ngừng dùng Wi-Fi…** dưới thẻ sẽ tắt hẳn |
| "… có trong mạng nhưng không cho kết nối" | Máy đang khoá, hoặc không còn tin cậy máy tính này | Mở khoá máy. Nếu vẫn bị từ chối, cắm cáp một lần và bấm **Tin cậy** |
| "iPhone từ chối chữ ký của app" | iPhone đăng nhập Apple ID khác với Apple ID đã tải IPA, hoặc file đã bị sửa | Bấm **Dùng Apple ID khác** rồi chọn Apple ID của iPhone, hoặc đăng nhập App Store trên iPhone bằng Apple ID đã tải |
| "Phiên bản app này cần hệ điều hành mới hơn" | IPA yêu cầu iOS mới hơn | **Phiên bản cũ** → chọn bản trước đó |
| "App Store trên iPhone đang cài hoặc cập nhật app này" | iPhone đang tự cập nhật chính app đó | Chờ xong, hoặc huỷ trên iPhone, rồi cài lại |

Vẫn chưa được? Bấm **Báo lỗi** trong tab **Nhật ký** (hoặc trong **Cài đặt → Góp ý & báo lỗi**): biểu mẫu trên GitHub mở ra với các phiên bản đã điền sẵn, còn nhật ký đã được sao chép, bạn chỉ cần bấm Ctrl+V vào ô **Nhật ký / Log**. Bạn cần tài khoản GitHub miễn phí; cũng có thể tự tạo [issue](https://github.com/DuyTaDinh/ipatool-gui/issues/new/choose). Mật khẩu, mã 2FA, Apple ID, tên của bạn và mã định danh iPhone đã được ẩn, nhưng tên app vẫn còn, nên hãy đọc lại trước khi gửi vì issue là công khai.
