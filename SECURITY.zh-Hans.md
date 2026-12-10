# 安全与隐私

[English](SECURITY.md) · [Tiếng Việt](SECURITY.vi.md) · **简体中文**

## 应用如何处理你的登录信息

- **Apple ID 密码** 只会传给你电脑上的 `ipatool.exe` 进程（通过命令行参数，因为 ipatool 在非交互模式下没有其他方式接收密码）。IPA Tool GUI **不保存** 密码，也 **不会** 将其发送到 Apple 以外的任何服务器（发送由 ipatool 完成）。
- **登录会话** 由 ipatool 加密保存在 `%USERPROFILE%\.ipatool` 中。
- 用于加密该会话的 **keychain passphrase（密码短语）** 是随机生成的，以 **Windows DPAPI** 保护的形式保存在 `%LOCALAPPDATA%\IpaToolGui\settings.json` 中，只有当前 Windows 账户能够解密。
- 应用中的 **日志** 会隐藏密码、双重认证验证码和密码短语。分享前请自行检查，因为日志中仍包含 Apple ID 邮箱和 App 名称。
- 应用本身只连接：`api.github.com` / `github.com`（检查并下载 ipatool、检查 GUI 新版本）、`itunes.apple.com`（App 信息，以及 `ipatool search` 失败时使用的公开 App Store 搜索）和 Apple 的图片 CDN（图标、截图）。其他所有 App Store 连接都由 ipatool 完成。

## ipatool 会连接哪些服务器

本节基于 [majd/ipatool](https://github.com/majd/ipatool) 2.8.x 的源代码。从 2.8 起，ipatool 会 **在你的电脑上** 通过 Unicorn 模拟器运行部分 Apple 框架来创建“虚拟设备”（anisette），不使用第三方 anisette 服务器。

| 服务器 | 时机 | 发送 / 接收的内容 |
|---|---|---|
| `github.com` → `release-assets.githubusercontent.com` | 首次登录 | 下载 Unicorn 2.1.4 模拟器（`unicorn-engine/unicorn` releases），缓存于 `%LOCALAPPDATA%\ipatool\unicorn`。 |
| `updates.cdn-apple.com`（Apple CDN，可能经由 Akamai） | 首次登录 | 下载 macOS 恢复镜像的一部分以提取几个 Apple 框架，使用前会核对固定的哈希值。缓存于 `%LOCALAPPDATA%\ipatool\sap`。 |
| `gsa.apple.com` | 创建虚拟设备时 | 向 Apple 注册虚拟设备，结果保存在 `%USERPROFILE%\.ipatool\anisette-v4`。 |
| `auth.itunes.apple.com`、`*.itunes.apple.com`、`apps.apple.com` | 登录、搜索、购买、下载 | 发送 Apple ID、密码和验证码；接收会话、App 信息和 IPA 文件。 |

密码只会发送到 Apple 的服务器。连接 GitHub 只是为了下载公开的库。在部分地区，`github.com` 会解析到 Microsoft Azure 的地址（例如 `57.155.x.x`），可以与 GitHub 在 <https://api.github.com/meta> 公布的地址范围进行核对。

**注意：** 登录过程中，ipatool 进程的命令行参数（包括密码）可能会被 **同一 Windows 账户下** 运行的其他程序看到。请只在你信任的电脑上使用本应用。

## 报告安全漏洞

请 **不要** 为安全漏洞创建公开 issue，而是使用本仓库的
[GitHub 私密漏洞报告](https://github.com/DuyTaDinh/ipatool-gui/security/advisories/new)。

ipatool 本身的漏洞请报告给上游项目：<https://github.com/majd/ipatool/security>。
