# 安装与使用指南

[← 返回 README](../README.zh-Hans.md) · [English](INSTALL.md) · [Tiếng Việt](INSTALL.vi.md) · **简体中文**

- [1. 系统要求](#1-系统要求)
- [2. 下载](#2-下载)
- [3. 首次启动](#3-首次启动)
- [4. 登录 Apple ID](#4-登录-apple-id)
- [5. 搜索并下载 IPA](#5-搜索并下载-ipa)
- [6. 下载历史版本](#6-下载历史版本)
- [7. 已购项目](#7-已购项目)
- [8. 语言与主题](#8-语言与主题)
- [9. 更新](#9-更新)
- [10. 在 ipatool 命令行中使用同一会话](#10-在-ipatool-命令行中使用同一会话)
- [11. 卸载](#11-卸载)
- [故障排除](#故障排除)

---

## 1. 系统要求

| | |
|---|---|
| 操作系统 | Windows 10 1903 及以上版本，或 Windows 11（x64 / ARM64） |
| 需要安装的软件 | 无：.NET Framework 4.8 已内置于 Windows |
| 账户 | 使用过 App Store（并已同意 Apple 最新条款）的 Apple ID |
| 网络 | 能访问 `github.com`、`api.github.com`、`itunes.apple.com` 以及 Apple 的 App Store 服务器 |

## 2. 下载

1. 打开 [Releases](https://github.com/DuyTaDinh/ipatool-gui/releases/latest) 页面，下载 **`IpaToolGui.exe`**。
2. 放在任意位置，例如 `D:\Tools\IpaToolGui.exe`。无需安装，不会写入 Program Files。应用文件夹之外的改动都是可选的：开始菜单快捷方式，以及将 ipatool 添加到用户 PATH（第 3 节）。
3. *（可选）* 校验文件是否为正版：
   - 将校验和与发布页中的 `IpaToolGui.exe.sha256` 进行比对：

     ```powershell
     (Get-FileHash .\IpaToolGui.exe -Algorithm SHA256).Hash
     ```

   - 或使用 [GitHub CLI](https://cli.github.com/) 验证构建来源证明（证明该文件由本仓库的 GitHub Actions 构建）：

     ```powershell
     gh attestation verify .\IpaToolGui.exe --repo DuyTaDinh/ipatool-gui
     ```

## 3. 首次启动

1. 运行 `IpaToolGui.exe`。
2. 如果 Windows 显示 **“Windows 已保护你的电脑”**（SmartScreen），请点击 **更多信息 → 仍要运行**。
   出现该警告是因为 exe 尚未进行代码签名（证书需要付费），并非因为含有恶意软件。全部源代码都在本仓库中，每个版本都由 GitHub Actions 构建。
   > 如果通过浏览器下载的文件没有出现 *仍要运行*：右键点击文件 → **属性** → 勾选 **解除锁定** → **确定**。
3. 出现 **正在准备 ipatool** 界面。应用会从 GitHub 下载最新的 ipatool（约 27 MB）并校验其 SHA-256。
   - 如果你的网络无法访问 GitHub：点击 **选择已有的 ipatool.exe...**，选择你从 [majd/ipatool/releases](https://github.com/majd/ipatool/releases) 下载的 `ipatool-x.y.z-windows-amd64.exe`（需先解压 `.tar.gz`）。
   - **添加到开始菜单和 PATH** 默认勾选。它会创建开始菜单快捷方式，让 Windows 搜索能找到 **IPA Tool GUI**，并把 `%LOCALAPPDATA%\IpaToolGui\bin` 添加到用户 PATH，让终端或 AI 代理（Claude Code、Codex、Cursor…）可以直接运行 `ipatool`。无需管理员权限。如果移动了 exe，下次打开应用时快捷方式会自动指向新位置。不需要的话取消勾选即可；之后可在 **设置 → ipatool** 中更改。

## 4. 登录 Apple ID

1. 点击左下角的 **登录**。
2. 输入 Apple ID（邮箱或手机号）和密码，然后点击 **登录**。
   - **首次**登录可能需要几分钟：ipatool 会一次性下载所需组件，然后在你的电脑上创建虚拟设备。登录窗口会显示进度条、已用时间和当前步骤。ipatool 会下载哪些内容，请参阅 [SECURITY.zh-Hans.md](../SECURITY.zh-Hans.md#ipatool-会连接哪些服务器)。
3. 如果开启了双重认证，Apple 会向你的 iPhone/iPad/Mac 发送提示：
   在设备上点击 **允许**，在应用中输入 **6 位验证码**，然后点击 **验证**。
4. 登录成功后，左下角会显示你的姓名和邮箱。下次打开应用时无需重新登录。

> **提示：** 不登录也可以通过 **Bundle ID** 或 **App ID** 查询（信息和截图）。

## 5. 搜索并下载 IPA

1. 在 **搜索与下载** 中，输入以下任意一种：
   - App 名称：`Wikipedia`（需要登录）
   - Bundle ID：`org.wikimedia.wikipedia`
   - App ID（App Store 链接中的数字，例如 `apps.apple.com/.../id324715238`）：`324715238`
   - 或直接粘贴 App Store 链接：`https://apps.apple.com/cn/app/wikipedia/id324715238`（本次查询会使用链接中的国家/地区）
2. 根据需要选择 **平台**（默认 iPhone/iPad）、**结果数量** 和 **商店** 国家/地区，然后按 **Enter**。
   仅在部分国家/地区发布的 App 只会出现在对应的商店中：例如仅在中国大陆发布的游戏，请在 **商店** 列表中选择 `CN China`（输入 `CN` 可快速跳转）。该值与 **设置 → App Store 国家/地区** 相同。
3. 点击某个 App 打开 **详情**：截图、描述、新功能以及 **在 App Store 中打开**。
4. 点击 **下载 IPA**。该 App 会加入 **下载** 中的队列，并显示进度条。
5. 下载完成后，点击 **在文件夹中显示** 即可找到 `bundleID_appID_version.ipa`。

默认文件夹为 `%USERPROFILE%\Downloads\IPA`，可在 **设置 → IPA 下载文件夹** 中更改。

### 尚未拥有的 App
- **免费 App：** 开启 **设置 → 自动为尚未拥有的免费 App 获取许可**（默认开启）后，应用会像 App Store 的“获取”按钮一样为你获取。
- **付费 App：** 请先用该 Apple ID 在 iPhone/Mac 上购买。IPA Tool GUI **绝不会**进行任何付款。

### 预订中的 App
尚未推出的 App 会显示 **<日期> 推出** 标签。正式推出前没有可下载的 IPA。

### 取消 / 继续下载
点击 **取消** 停止下载；点击 **重试** 会从中断处继续，而不是重新开始。

## 6. 下载历史版本

1. 在 App 卡片（或详情页）上点击 **历史版本**。
2. 列出 Apple 仍保留的所有版本，**最新的在前**。前几个版本会自动显示版本号和发布日期；
   点击 **显示版本号** 或 **获取接下来 10 个版本的版本号** 可查看更多（每个约 1–3 秒）。
3. 在需要的版本上点击 **下载此版本**。

## 7. 已购项目

**已购项目** 列出该 Apple ID 下载或购买过的所有 App（每页 50 个）。可用于重新下载 IPA，包括已从 App Store 下架的 App，只要 Apple 仍保留它们。

## 8. 语言与主题

打开 **设置 → 外观**：

- **语言：** *自动（跟随 Windows）*（默认）跟随 Windows 显示语言，无法匹配时使用英语。也可以选择 Tiếng Việt、English、简体中文、한국어 或 Türkçe。更改会立即生效。
- **主题：** *跟随系统*（默认）跟随 Windows 的浅色/深色设置，包括窗口标题栏。也可以固定为 **深色** 或 **浅色**。

## 9. 更新

- **ipatool：** 每次打开应用时都会检查并更新。如需手动检查，请使用左下角的 ⟳ 按钮或 **设置 → 检查并更新**。
- **IPA Tool GUI：** 当 GitHub 上发布新版本时，应用会在 **设置 → 关于** 中显示通知和 **下载更新** 按钮。下载新的 exe 替换旧文件即可，设置和会话都会保留。

如需关闭自动检查，请取消勾选 **设置 → 每次打开应用时检查并安装 ipatool 更新**。

## 10. 在 ipatool 命令行中使用同一会话

在 Windows 上，ipatool 使用 *keychain passphrase（密码短语）* 加密会话。应用会随机生成一个，并用 Windows DPAPI 保护。

- **在命令行中使用应用的会话：** **设置 → 复制密码短语**，然后：

  ```powershell
  & "$env:LOCALAPPDATA\IpaToolGui\bin\ipatool.exe" search "wikipedia" --keychain-passphrase "<passphrase>"
  ```

  开启 **设置 → 添加到开始菜单和 PATH** 后，新开的终端可直接运行 `ipatool search "wikipedia" --keychain-passphrase "<passphrase>"`。

- **让 AI 代理使用：** 开启 **添加到开始菜单和 PATH**，在应用中登录一次（代理就无需处理双重认证），重新启动代理，再把密码短语交给它。密码短语可以解锁你的 Apple ID 会话，只交给你信任的代理。ipatool 更新时会替换同一文件夹中的 exe，因此更新后 PATH 仍然有效。

- **你以前用自己的密码短语在命令行中登录过：** **设置 → 使用其他密码短语...**，输入后点击 **保存并检查**。

## 11. 卸载

1. 如果开启过 **添加到开始菜单和 PATH**，请先在 **设置 → ipatool** 中取消勾选。（或者之后从开始菜单删除 `IPA Tool GUI`，并在 Windows 搜索 *编辑账户的环境变量* → **Path** → 删除 `...\IpaToolGui\bin`。）
2. 删除 `IpaToolGui.exe`。
3. 删除 `%LOCALAPPDATA%\IpaToolGui`（ipatool 和设置）。
4. *（可选）* 先在应用中退出登录，或删除 `%USERPROFILE%\.ipatool` 以移除会话。
5. 已下载的 IPA 文件保留在 `Downloads\IPA` 中，可自行保留或删除。

---

## 故障排除

| 现象 | 常见原因 | 解决方法 |
|---|---|---|
| 登录时出现 `HTTP 403` / `unexpected response from Apple` | ipatool 版本过旧，或被 Apple 暂时限制 | **设置 → 检查并更新**；等待 15–30 分钟后重试；尝试更换网络 |
| 没有出现双重认证验证码输入框 | 本次 Apple 未要求双重认证 | 正常现象，登录仍会成功 |
| `apple did not complete verification` | 验证码已过期 | 点击 **‹ 更换账户** 并重新登录以获取新验证码 |
| `account is disabled` | Apple ID 已被锁定 | 前往 [iforgot.apple.com](https://iforgot.apple.com) 解锁 |
| 使用过命令行后显示“未登录” | 密码短语不同 | 重新登录，或输入旧的密码短语（第 10 节） |
| `license is required` | 该 Apple ID 尚未拥有此 App | 开启 **自动获取许可**（免费 App）/ 在设备上购买（付费 App） |
| `purchasing paid apps is not supported` | 付费 App 尚未购买 | 用此 Apple ID 在 iPhone/Mac 上购买 |
| `app not found` | Bundle ID 错误，或该 App 未在此 Apple ID 所在国家/地区销售 | 检查 ID；使用与 App 同一国家/地区的 Apple ID |
| 按名称搜索时出现 `country code is invalid` | ipatool 2.8.1 已无法查询 Apple ID 所在国家/地区 | iPhone/iPad 和 Mac 会自动改用公开的 App Store 搜索；其他平台请用 Bundle ID 或 App ID 搜索 |
| 没有图标 / 截图 | 该 App 在所选国家/地区不可用 | 更改 **设置 → App Store 国家/地区**（例如 `us`、`cn`） |
| 首次启动时无法下载 ipatool | 网络/代理屏蔽了 GitHub | 使用 **选择已有的 ipatool.exe...**（第 3 节） |
| 终端或 AI 代理无法识别 `ipatool` | 终端/代理在 PATH 更改前就已启动，或未开启该选项 | 打开新终端或重启代理；检查 **设置 → 添加到开始菜单和 PATH** |
| 终端运行的是另一个版本的 ipatool | 另一个 ipatool（scoop、winget、手动下载）在 PATH 中排在前面 | 开启该选项时应用会提示；删除另一个副本，或使用完整路径（第 10 节） |
| `429 Too Many Requests` | 请求过多 | 等待几分钟 |

仍未解决？打开 **日志 → 复制**，然后创建一个 [issue](https://github.com/DuyTaDinh/ipatool-gui/issues/new/choose) 并附上日志。日志已隐藏密码和验证码，但如果不想公开邮箱，请将其删除。
