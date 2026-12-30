<p align="center">
  <img src="docs/images/icon.png" width="96" alt="IPA Tool GUI icon">
</p>

<h1 align="center">IPA Tool GUI</h1>

<p align="center">
  <a href="https://github.com/majd/ipatool">ipatool</a> 的 Windows 图形界面：用你自己的 Apple ID 搜索、预览并下载 App Store 的 <b>IPA</b> 文件，并直接安装到 iPhone，无需记任何命令。
</p>

<p align="center">
  <a href="README.md">English</a> · <a href="README.vi.md">Tiếng Việt</a> · <b>简体中文</b> · <a href="README.ru.md">Русский</a>
</p>

<p align="center">
  <a href="https://github.com/DuyTaDinh/ipatool-gui/releases/latest"><img alt="Release" src="https://img.shields.io/github/v/release/DuyTaDinh/ipatool-gui?color=4F6BFF"></a>
  <a href="https://github.com/DuyTaDinh/ipatool-gui/actions/workflows/build.yml"><img alt="Build" src="https://img.shields.io/github/actions/workflow/status/DuyTaDinh/ipatool-gui/build.yml?branch=main"></a>
  <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4">
  <img alt="Languages" src="https://img.shields.io/badge/UI-EN%20%7C%20VI%20%7C%20ZH%20%7C%20KO%20%7C%20TR%20%7C%20RU-8E5CFF">
  <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/github/license/DuyTaDinh/ipatool-gui?color=1A8F5A"></a>
</p>

<p align="center">
  <a href="https://github.com/DuyTaDinh/ipatool-gui/releases/latest/download/IpaToolGui.exe"><b>⬇ 下载 IpaToolGui.exe</b></a>
  &nbsp;·&nbsp;
  <a href="docs/INSTALL.zh-Hans.md">安装与使用指南</a>
  &nbsp;·&nbsp;
  <a href="CHANGELOG.md">更新日志</a>
</p>

<p align="center">
  <img src="docs/images/lang-zh.png" alt="简体中文界面" width="860">
</p>

## 为什么做这个项目？

[ipatool](https://github.com/majd/ipatool) 是一个很好用的 IPA 下载命令行工具，但使用它需要记住命令语法，每当 Apple 更改登录方式时还要手动更新，并且得弄明白什么是 “keychain passphrase”。IPA Tool GUI 把这一切都放进了一个窗口：

- **无需安装。** 只有一个 `IpaToolGui.exe`（不到 1 MB），可在任何 Windows 10/11 电脑上运行，不需要 .NET、Python 或 Node。
- **始终使用最新的 ipatool。** 应用会从 GitHub 下载官方版本，校验 SHA-256 并自动更新。
- **从 App Store 直达 iPhone。** 连接设备后，每个 App 都会显示当前该做的那一件事：安装、更新，或选择仍能在设备上运行的旧版本。
- **简单易用，支持你的语言。** English、Tiếng Việt、简体中文、한국어、Türkçe 和 Русский，深色与浅色主题。只用键盘或配合屏幕阅读器也能使用。错误信息会告诉你如何解决问题，而不是直接显示原始错误。

## 功能

| | |
|---|---|
| 🔎 **搜索** | 按名称、**Bundle ID**（`com.facebook.Facebook`）或 **App ID**（`284882215`）搜索，支持 iPhone/iPad 和 Mac。也可以直接粘贴 App Store 链接，并在筛选项旁选择商店国家/地区（仅在部分国家/地区发布的 App 只会出现在对应的商店中）。搜索无需登录，页面打开时会显示该国家/地区的免费 App 排行。 |
| 🖼️ **App Store 风格预览** | 图标、**截图**、描述、新功能、评分、大小、最低系统版本、年龄分级，以及 **在 App Store 中打开** 按钮。 |
| 📱 **安装到 iPhone / iPad** | 通过 USB 数据线或 Wi-Fi。每个 App 只有一个主按钮，并随你的设备变化：**安装**、**更新**，或 **需要 iOS N**（打开历史版本）。也可以将 `.ipa` 文件拖到窗口任意位置，并在 App 详情中将其从设备移除。需要 Apple 的 USB 驱动，可通过 [Apple 设备](https://apps.microsoft.com/detail/9np83lwlpz9k) 或 iTunes 获得。参见[安装指南](docs/INSTALL.zh-Hans.md#8-安装到-iphone-或-ipad)。 |
| ⬇️ **下载队列** | 进度条、取消、中断或重启应用后继续下载、筛选并将最大的文件排在前面、在资源管理器中显示或删除文件、断网后自动重试、开始前检查磁盘空间，全部完成后发送 Windows 通知。 |
| 🕘 **历史版本** | 列出 Apple 仍保留的所有版本，解析版本号和发布日期，并下载你选择的那个版本。 |
| 🛍️ **已购项目** | 你的 Apple ID 下载或购买过的所有 App，包括已从商店下架的 App。列表保存在本机，打开即可查看；支持筛选，并显示哪些 App 在 iPhone 上缺失或需要更新。可选择多个 App 一起下载或安装，或点击 **全部更新**；安装完成后会汇总哪些失败、原因是什么，并可重试。 |
| ⭐ **收藏** | 在搜索、已购项目或详情页为 App 加星。每个 Apple ID 有独立的列表（保存在本机 `%LOCALAPPDATA%\IpaToolGui\favorites.json`），支持筛选、排序，刷新时会标出新版本。 |
| 🔐 **多个 Apple ID** | 在侧边栏中切换，无需退出登录。下载会继续使用开始时的 Apple ID；某个 Apple ID 无法获取的 App 可以换另一个再试。会话过期时，它的下载会等待，重新登录后自动继续。支持双重认证。每个会话都已加密，密钥由 Windows DPAPI 保护。 |
| 🤖 **终端与 AI 代理** | 可选择创建开始菜单快捷方式（在 Windows 搜索中找到应用），并把两个命令加入用户 PATH：`ipatool-gui` 让终端或 AI 代理（Claude Code、Codex、Cursor…）无需密码短语即可使用你的任意 Apple ID，并把 IPA 安装到已连接的设备；另有直接使用的 `ipatool`。详见[安装指南](docs/INSTALL.zh-Hans.md#11-在-ipatool-命令行中使用同一会话)。 |
| 🎟️ **自动获取许可** | 像在 App Store 中一样，自动“获取”你尚未拥有的免费 App。绝不会购买付费 App。 |
| 🌐 **6 种语言** | 自动跟随 Windows 语言；可随时切换，无需重启。 |
| 🌗 **深色 / 浅色 / 跟随系统** | 默认跟随 Windows，包括窗口标题栏。 |
| 🔄 **自动更新** | ipatool 会自动更新。IPA Tool GUI 有新版本时会通知你，点击一次即可安装（**设置 → 关于 → 更新并重启**）。 |
| 🧾 **日志** | 记录运行过的 ipatool 命令及其输出、安装过程和 iPhone 工具的错误，并隐藏密码、验证码、密码短语和 iPhone 标识符。**报告问题** 会打开已填好版本信息的 GitHub 表单并复制日志，其中已隐藏你的 Apple ID 和姓名。 |

## 截图

| 深色 | 浅色 |
|---|---|
| ![App 详情，深色](docs/images/detail-dark.png) | ![搜索页面与免费 App 排行，浅色](docs/images/search-light.png) |
| ![iPhone 页面，深色](docs/images/iphone-dark.png) | ![App 详情，浅色](docs/images/detail-light.png) |
| ![搜索，深色](docs/images/search-dark.png) | ![设置，浅色](docs/images/settings-light.png) |

<details>
<summary><b>登录与其他语言</b></summary>

| 登录（含双重认证） | English |
|---|---|
| ![登录](docs/images/login-dark.png) | ![英语](docs/images/search-dark.png) |
| **Tiếng Việt** | **한국어** |
| ![越南语](docs/images/lang-vi.png) | ![韩语](docs/images/lang-ko.png) |
| **Türkçe** | **Русский** |
| ![土耳其语](docs/images/lang-tr.png) | ![Русский](docs/images/lang-ru.png) |

</details>

## 快速开始

1. 下载 [`IpaToolGui.exe`](https://github.com/DuyTaDinh/ipatool-gui/releases/latest/download/IpaToolGui.exe) 并运行。
   如果 Windows SmartScreen 发出警告（exe 尚未进行代码签名），请点击 **更多信息 → 仍要运行**。
2. 首次启动时，应用会下载 ipatool（约 27 MB，几秒钟）。
3. 点击 **登录**，输入 Apple ID 和密码；如果 Apple 要求，再输入双重认证验证码。
4. 搜索 App 并点击 **下载 IPA**。文件保存在 `Downloads\IPA`。
5. 要安装到 iPhone，请获取 [Apple 设备](https://apps.microsoft.com/detail/9np83lwlpz9k)，用数据线连接 iPhone，然后打开 **iPhone** 页面。
6. 在 **设置 → 外观** 中更改语言和主题。

分步指南、卸载与故障排除：**[docs/INSTALL.zh-Hans.md](docs/INSTALL.zh-Hans.md)**。

### 系统要求

- Windows 10（1903 及以上）或 Windows 11，x64 或 ARM64。.NET Framework 4.8 已内置于 Windows。
- 使用过 App Store 的 Apple ID。
- 要安装到 iPhone 或 iPad：需要 [Apple 设备](https://apps.microsoft.com/detail/9np83lwlpz9k) 或 iTunes 提供的 Apple USB 驱动。ARM64 电脑需要 Windows 11。
- 能访问 `github.com`、`itunes.apple.com` 以及 Apple 的 App Store 服务器。

## 常见问题

<details>
<summary><b>可以下载已从 App Store 下架的 App 吗？</b></summary>

可以，前提是此 Apple ID 以前下载或购买过它，并且 Apple 仍保留该文件。打开 **已购项目**，或用 App ID 搜索。从未拥有过的 App 无法下载：Apple 不再为它发放新的许可。
</details>

<details>
<summary><b>登录失败，提示 <code>HTTP 403</code> / <code>unexpected response from Apple</code></b></summary>

通常是 ipatool 版本过旧：Apple 更改了登录流程，ipatool 2.8.0 及以上版本已支持新流程。请打开 **设置 → 检查并更新**。如果仍然失败，请等待几分钟（多次失败后 Apple 可能会暂时限制）再试。
</details>

<details>
<summary><b>下载时提示 <code>license is required</code></b></summary>

该 Apple ID 尚未拥有此 App。对于免费 App，请开启 **设置 → 自动为免费 App 获取许可**。付费 App 需要先用该 Apple ID 在 iPhone/Mac 上购买。本应用绝不会进行任何付款。
</details>

<details>
<summary><b>以前用 ipatool 命令行登录过，但显示“未登录”</b></summary>

旧会话是用另一个密码短语加密的。可以重新登录（旧会话会被替换），或在 **设置 → 会话与安全 → ⋯ → 使用其他密码短语...** 中输入旧的密码短语。
</details>

<details>
<summary><b>下载的 IPA 能安装吗？</b></summary>

可以：连接 iPhone 或 iPad，然后点击 **安装**。App Store 的 IPA 经过加密（FairPlay），并与下载它的 Apple ID 绑定，因此只能在 **登录了同一 Apple ID** 的设备上使用。这些是 Apple 的原始构建，不是破解版。
</details>

<details>
<summary><b>无法识别我的 iPhone</b></summary>

请从 Microsoft Store 安装 [Apple 设备](https://apps.microsoft.com/detail/9np83lwlpz9k)（或 iTunes）并打开一次：Windows 需要 Apple 的驱动才能与 iPhone 通信。然后用支持数据传输的线缆连接 iPhone，解锁并点按 **信任**。更多内容：[docs/INSTALL.zh-Hans.md](docs/INSTALL.zh-Hans.md#8-安装到-iphone-或-ipad)。
</details>

<details>
<summary><b>按名称搜索时提示 <code>country code is invalid</code></b></summary>

这是 ipatool 2.8.1 的问题，已在 2.8.2 中修复。请打开 **设置 → 检查并更新**。
</details>

<details>
<summary><b>为什么 SmartScreen 会警告？exe 安全吗？</b></summary>

exe 尚未进行代码签名，而新的未签名文件总会触发 SmartScreen。每个版本都由 GitHub Actions 从本仓库源代码构建，并附带 SHA-256 校验和与[构建来源证明](https://docs.github.com/actions/security-for-github-actions/using-artifact-attestations)，你可以借此确认下载的文件来自本仓库的 CI：参见 [docs/INSTALL.zh-Hans.md](docs/INSTALL.zh-Hans.md#2-下载)。
</details>

更多内容：[docs/INSTALL.zh-Hans.md#故障排除](docs/INSTALL.zh-Hans.md#故障排除)。

## 安全与隐私

- 你的密码只会传给你电脑上运行的 `ipatool.exe`。应用 **不保存** 密码，也 **不会** 将其发送到其他地方。
- ipatool 会加密保存会话；加密密钥随机生成，并由 Windows DPAPI 保护。
- 应用从 iPhone 读取的内容（名称、型号、iOS 版本、存储空间、已安装的 App）只保留在你的电脑上。
- 应用只与 GitHub（ipatool、iPhone 工具和更新检查）、Apple（App Store、iTunes Lookup/Search）以及（使用 Wi-Fi 时）本地网络中你自己的 iPhone 或 iPad 通信。没有统计分析，也没有遥测。

详细信息及漏洞报告方式：[SECURITY.zh-Hans.md](SECURITY.zh-Hans.md)。

## 从源代码构建

只有构建机器需要 [.NET SDK 6+](https://dotnet.microsoft.com/download)：

```powershell
git clone https://github.com/DuyTaDinh/ipatool-gui.git
cd ipatool-gui
./build.ps1                 # → dist\IpaToolGui.exe
dotnet test tests/IpaToolGui.Tests
```

测试使用 ipatool 和 iPhone 工具的替身（`tests/FakeTools`），因此不需要 Apple ID 或 iPhone。将环境变量 `IPATOOLGUI_DATA` 设为一个空文件夹，可让该构建使用独立的设置和列表。第一个 Apple ID 的会话（`%USERPROFILE%\.ipatool`）仍是共用的：在其中登录、退出登录或重置会话会影响真实会话。如需将其也分开，请将 `HOMEDRIVE` 和 `HOMEPATH` 指向其他文件夹。

每个 pull request 以及每次推送到 `main` 都会由 GitHub Actions 构建并运行测试。推送 `vX.Y.Z` 标签会发布包含 `IpaToolGui.exe`、其 `.sha256` 文件和来源证明的新版本。打标签之前，请在 `docs/releases/X.Y.Z.md` 中写下面向用户的更新内容；`release-notes.ps1` 会将其与 `docs/release-notes.md` 合并。iPhone 工具有单独的工作流 [device-tools.yml](.github/workflows/device-tools.yml)，文件开头的注释说明了如何发布新版本。

```
src/IpaToolGui/
├─ MainWindow.xaml(.cs)   界面与应用流程
│  ├─ .Accounts.cs        Apple ID：切换、登录、退出、会话过期
│  ├─ .Purchases.cs       已购项目：缓存、筛选、标签、多选
│  ├─ .Device.cs          iPhone 页面与安装队列
│  ├─ .Wifi.cs            Wi-Fi 设备：搜索设备以及此时页面显示的内容
│  └─ .Queue.cs           未完成的下载，重启后再次询问
├─ Cli/CliMain.cs         ipatool-gui 命令：accounts、run、devices、install
├─ Languages/*.json       界面字符串，每种语言一个文件
├─ Themes/                Colors.Dark/Light.xaml（配色）+ Theme.xaml（样式）
├─ Controls/              加载动画、应用风格的确认对话框、设置页面的各行
├─ Models/Models.cs       AppItem、DownloadJob、VersionItem
└─ Services/
   ├─ IpaTool.cs          运行 ipatool（--format json）并解析输出
   ├─ Accounts.cs         已保存的 Apple ID 及各自的会话文件夹
   ├─ Updater.cs          查找/下载/校验/安装 ipatool；检查 GUI 更新
   ├─ SelfUpdate.cs       用新版本替换 IpaToolGui.exe
   ├─ Itunes.cs           iTunes Lookup/Search API：商店信息、截图、备用搜索
   ├─ DeviceTools.cs      运行 ideviceinfo / ideviceinstaller；下载并校验这些工具
   ├─ Usbmux.cs           向 Apple 驱动查询已连接的设备
   ├─ WifiLink.cs         在 Wi-Fi 上查找设备并保持连接
   ├─ DeviceMux.cs        让 iPhone 工具连接到 Wi-Fi 上的设备
   ├─ Lockdown.cs         配对记录以及与设备的加密会话
   ├─ AppStatus.cs        比较版本并决定每个 App 的主按钮
   ├─ PurchaseCache.cs    按 Apple ID 保存的已购项目列表
   ├─ Feedback.cs         GitHub 表单链接；从日志中去除个人信息
   ├─ Loc.cs              本地化 + XAML 标记扩展 {l:Tr key}
   ├─ ThemeManager.cs     深色/浅色/跟随系统主题，深色标题栏
   ├─ FolderPicker.cs     新版 Windows 文件夹选择对话框
   └─ Common.cs           设置（DPAPI）、JSON、友好的错误信息
```

`src/IpaToolGui.Cli` 生成 `ipatool-gui.exe`，这是嵌入在应用中的一个小型控制台程序。它只负责找到 `IpaToolGui.exe` 并运行其中的命令，因此应用和命令始终一致。

## 参与贡献

欢迎提交 issue 和 pull request：修复错误、改进界面，尤其欢迎 **翻译**。[CONTRIBUTING.zh-Hans.md](CONTRIBUTING.zh-Hans.md) 介绍了如何报告问题、构建和测试应用、添加语言以及提交 pull request。所有参与者都应遵守[行为准则](CODE_OF_CONDUCT.zh-Hans.md)。

## 许可与致谢

- 本项目基于 **[MIT 许可证](LICENSE)** 发布。
- [ipatool](https://github.com/majd/ipatool) © Majd Alfhaily，MIT 许可证。本应用 **不** 捆绑 ipatool，而是在运行时下载官方版本。
- 安装到 iPhone 的功能使用 [libimobiledevice](https://libimobiledevice.org) 的命令行工具（LGPL-2.1 / GPL-2.0），同样在需要时下载，并作为独立程序运行。参见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。
- 本项目与 Apple Inc. **无关联，也未获得其认可或赞助**。Apple、App Store、Apple ID、iPhone、iPad 和 Mac 是 Apple Inc. 的商标。
- 请只下载你的 Apple ID 有权获取的 App（免费或已购买），并遵守 Apple 的条款。作者不对滥用行为负责。
