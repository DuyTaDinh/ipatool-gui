# 安全与隐私

[English](SECURITY.md) · [Tiếng Việt](SECURITY.vi.md) · **简体中文** · [Русский](SECURITY.ru.md)

## 应用如何处理你的登录信息

- **Apple ID 密码** 只会传给你电脑上的 `ipatool.exe` 进程（通过命令行参数，因为 ipatool 在非交互模式下没有其他方式接收密码）。IPA Tool GUI **不保存** 密码，也 **不会** 将其发送到 Apple 以外的任何服务器（发送由 ipatool 完成）。
- 第一个 Apple ID 的 **登录会话** 由 ipatool 加密保存在 `%USERPROFILE%\.ipatool` 中。其他每个 Apple ID 在 `%LOCALAPPDATA%\IpaToolGui\accounts` 中都有自己的文件夹。ipatool 还会在加密的会话中保存密码，以便在会话过期时续期。退出登录会将其删除。
- 用于加密会话的 **keychain passphrase（密码短语）** 是随机生成的，每个 Apple ID 各不相同。它们以 **Windows DPAPI** 保护的形式保存在 `%LOCALAPPDATA%\IpaToolGui` 中（第一个 Apple ID 在 `settings.json`，其他的在各自文件夹的 `key` 文件），只有当前 Windows 账户能够解密。**复制密码短语** 只会给出第一个。
- 已保存的 Apple ID 的邮箱、姓名和商店国家/地区保存在 `%LOCALAPPDATA%\IpaToolGui\accounts.json` 中，未加密。
- 应用中的 **日志** 会隐藏密码、双重认证验证码、密码短语和 iPhone 标识符（UDID）。**复制** 和 **报告问题** 还会去除你的 Apple ID、姓名和 Windows 用户名。分享前请自行检查，因为日志中仍包含 App 名称。
- **报告问题** 和 **提出建议** 会在浏览器中打开 GitHub 表单。链接只包含应用、ipatool 和 Windows 的版本，以及已连接设备的型号和 iOS 版本；日志放在剪贴板中。应用本身不发送任何内容。
- **已购项目** 列表保存在 `%LOCALAPPDATA%\IpaToolGui\purchases` 中，以便快速打开。退出登录或重置会话时会将其删除。
- **未完成的下载** 保存在 `%LOCALAPPDATA%\IpaToolGui\queue.json` 中，以便下次启动时询问是否继续：包括哪些 App、每个下载所用 Apple ID 的邮箱，以及要安装到的设备 ID。下载完成或被放弃后会从文件中移除。
- **DPAPI** 能挡住其他 Windows 账户，但挡不住在你的账户下运行的程序。`ipatool-gui` 命令（**添加到开始菜单和 PATH**）有意让这一点变得方便：终端或 AI 代理无需密码短语，就能用你的任一 Apple ID 下载，并安装到已连接的设备上。它不能登录或退出登录。只运行你信任的程序和代理。
- 开启 **自动获取许可** 后，如果 Apple 在获取免费 App 时要求同意新条款，ipatool 2.8.2 及以上版本会 **替你同意新的 App Store 条款**。如果希望自行在设备上同意，请在设置中关闭该选项。
- 应用本身只连接：`api.github.com` / `github.com`（检查并下载 ipatool 和 iPhone 工具、检查 GUI 新版本，并在你点击 **更新并重启** 时下载；仅当 SHA-256 与发布版本一致时才会安装）、`itunes.apple.com`（App 信息（包括你拥有的 App）、排行榜，以及未登录或 `ipatool search` 失败时使用的公开 App Store 搜索）和 Apple 的图片 CDN（图标、截图）。其他所有 App Store 连接都由 ipatool 完成。

## ipatool 会连接哪些服务器

本节基于 [majd/ipatool](https://github.com/majd/ipatool) 2.8.x 的源代码。从 2.8 起，ipatool 会 **在你的电脑上** 通过 Unicorn 模拟器运行部分 Apple 框架来创建“虚拟设备”（anisette），不使用第三方 anisette 服务器。

| 服务器 | 时机 | 发送 / 接收的内容 |
|---|---|---|
| `github.com` → `release-assets.githubusercontent.com` | 首次登录 | 下载 Unicorn 2.1.4 模拟器（`unicorn-engine/unicorn` releases），缓存于 `%LOCALAPPDATA%\ipatool\unicorn`。 |
| `updates.cdn-apple.com`（Apple CDN，可能经由 Akamai） | 首次登录 | 下载 macOS 恢复镜像的一部分以提取几个 Apple 框架，使用前会核对固定的哈希值。缓存于 `%LOCALAPPDATA%\ipatool\sap`。 |
| `gsa.apple.com` | 创建虚拟设备时 | 向 Apple 注册虚拟设备，结果以 `anisette-v4` 保存在该 Apple ID 的会话旁。 |
| `auth.itunes.apple.com`、`*.itunes.apple.com`、`apps.apple.com` | 登录、搜索、购买、下载 | 发送 Apple ID、密码和验证码；接收会话、App 信息和 IPA 文件。 |

密码只会发送到 Apple 的服务器。连接 GitHub 只是为了下载公开的库。在部分地区，`github.com` 会解析到 Microsoft Azure 的地址（例如 `57.155.x.x`），可以与 GitHub 在 <https://api.github.com/meta> 公布的地址范围进行核对。

**注意：** 登录过程中，ipatool 进程的命令行参数（包括密码）可能会被 **同一 Windows 账户下** 运行的其他程序看到。请只在你信任的电脑上使用本应用。

## 你的 iPhone

- 应用通过 USB 数据线，并借助电脑上 Apple 自己的驱动（`127.0.0.1:27015`）与 iPhone 或 iPad 通信。如果勾选 **也通过 Wi-Fi 使用**，还会使用你的本地网络。设备的任何信息都不会发送给其他人。
- 应用会读取设备的名称、型号、iOS 版本、存储空间，以及已安装 App 的名称、版本和 Bundle ID。这些信息只保留在内存中。对于通过 Wi-Fi 使用的设备，其 ID、名称、最近的网络地址和上次发现它的时间会保存在 `settings.json` 中。
- 应用只做你要求的更改：安装、更新或删除你选择的 App，并在你勾选时开启设备的 Wi-Fi 设置。它不会读取 App 的数据。
- **通过 Wi-Fi** 时，应用会在本地网络中询问哪些设备接受来自电脑的连接（mDNS），并连接与此电脑配对的那一台。如果没有设备应答，它会尝试该设备最近使用的地址。连接是加密的。应用自身的连接会检查设备的密钥是否与你点按 **信任** 时相同。`ideviceinfo` 和 `ideviceinstaller` 不做这项检查，因此控制该网络的人可能冒充你的设备，并收到你正在安装的 IPA，其中包含你的 Apple ID 邮箱。在不信任的网络中请使用数据线。
- 配对信息（包括一个私钥）由 Apple 的软件保存。使用 Wi-Fi 时，应用从那里读取，并在需要期间把密钥交给 Windows。它绝不会写入应用的文件或日志。
- 这个 Wi-Fi 设置就是 Apple 设备中的“在 Wi-Fi 时显示此 iPhone”（Show this iPhone when on Wi-Fi）：设备信任的电脑可以通过网络连接它。取消勾选后，应用不再使用 Wi-Fi，但设备上的设置仍保持开启，因为其他程序可能在使用。你可以在 Apple 设备或 iTunes 中关闭它。
- 所用工具为 [libimobiledevice](https://libimobiledevice.org) 的 `ideviceinfo` 和 `ideviceinstaller`，由[本仓库的 CI](.github/workflows/device-tools.yml) 从固定版本的源代码构建，在首次需要时从 GitHub Releases 下载，并且只有在下载包的 SHA-256 与应用源代码中记录的值一致时才会安装。它们保存在 `%LOCALAPPDATA%\IpaToolGui\device-tools`。该检查在下载时进行，而不是每次运行时；你自己复制到该文件夹的工具会按原样使用。
- 如果 IPA 的路径包含这些工具无法读取的字符（例如 `Nguyễn`），应用会在 `%PROGRAMDATA%\IpaToolGui` 中创建一个指向该文件的临时链接（如果文件在其他驱动器上，则为临时副本），只有你的 Windows 账户可以读取，并在安装后删除。
- **信任此电脑** 是 iOS 的设置：它允许此电脑上的程序与设备通信。如需撤销，请在设备上前往 **设置 → 通用 → 传输或还原 iPhone → 还原 → 还原位置与隐私**。

## 报告安全漏洞

请 **不要** 为安全漏洞创建公开 issue，而是使用本仓库的
[GitHub 私密漏洞报告](https://github.com/DuyTaDinh/ipatool-gui/security/advisories/new)。

ipatool 本身的漏洞请报告给上游项目：<https://github.com/majd/ipatool/security>。
