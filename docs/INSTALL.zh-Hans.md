# 安装与使用指南

[← 返回 README](../README.zh-Hans.md) · [English](INSTALL.md) · [Tiếng Việt](INSTALL.vi.md) · **简体中文** · [Русский](INSTALL.ru.md)

- [1. 系统要求](#1-系统要求)
- [2. 下载](#2-下载)
- [3. 首次启动](#3-首次启动)
- [4. 登录 Apple ID](#4-登录-apple-id)
- [5. 搜索并下载 IPA](#5-搜索并下载-ipa)
- [6. 下载历史版本](#6-下载历史版本)
- [7. 已购项目](#7-已购项目)
- [8. 安装到 iPhone 或 iPad](#8-安装到-iphone-或-ipad)
- [9. 语言与主题](#9-语言与主题)
- [10. 更新](#10-更新)
- [11. 在 ipatool 命令行中使用同一会话](#11-在-ipatool-命令行中使用同一会话)
- [12. 卸载](#12-卸载)
- [故障排除](#故障排除)

---

## 1. 系统要求

| | |
|---|---|
| 操作系统 | Windows 10 1903 及以上版本，或 Windows 11（x64 / ARM64） |
| 需要安装的软件 | 无：.NET Framework 4.8 已内置于 Windows |
| 账户 | 使用过 App Store（并已同意 Apple 最新条款）的 Apple ID |
| 安装到 iPhone/iPad | Microsoft Store 中的 [Apple 设备](https://apps.microsoft.com/detail/9np83lwlpz9k)，或 iTunes（提供 Apple 的 USB 驱动），以及一根 USB 数据线。ARM64 电脑需要 Windows 11 |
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

> **提示：** 不登录也可以搜索和浏览 iPhone/iPad 和 Mac App。下载、历史版本和 **已购项目** 需要登录。

### 使用多个 Apple ID

点击左下角你的姓名，打开 Apple ID 列表。

- **添加其他 Apple ID...** 可再登录一个，其他的保持登录。请同时选择它的 App Store 国家/地区：应用会为每个 Apple ID 分别记住。
- 点击某个 Apple ID 即可使用它。已购项目、收藏和商店国家/地区会随之切换。正在下载或等待中的项目会继续使用开始时的 Apple ID。
- **退出** 会将当前使用的 Apple ID 从此电脑移除，其他的不受影响。
- 会话过期时，应用会请你重新登录该 Apple ID，之后等待中的下载会自动继续。也可以在 **下载** 中点击等待项目上的 **重新登录**。
- 如果下载因国家/地区或缺少许可而失败，可在 **下载** 中点击 **使用其他 Apple ID** 换一个再试。

## 5. 搜索并下载 IPA

1. **搜索与下载** 打开时会显示所选商店的 iPhone 免费 App 排行。输入以下任意一种：
   - App 名称：`Wikipedia`
   - Bundle ID：`org.wikimedia.wikipedia`
   - App ID（App Store 链接中的数字，例如 `apps.apple.com/.../id324715238`）：`324715238`
   - 或直接粘贴 App Store 链接：`https://apps.apple.com/cn/app/wikipedia/id324715238`（本次查询会使用链接中的国家/地区）
2. 根据需要选择 **平台**（默认 iPhone/iPad）、**结果数量** 和 **商店** 国家/地区，然后按 **Enter**。
   仅在部分国家/地区发布的 App 只会出现在对应的商店中：例如仅在中国大陆发布的游戏，请在 **商店** 列表中选择 `CN China`（输入 `CN` 可快速跳转）。该值与 **设置 → App Store 国家/地区** 相同。
3. 点击某个 App 打开 **详情**：截图、描述、新功能以及 **在 App Store 中打开**。
4. 点击 **下载 IPA**。该 App 会加入 **下载** 中的队列，并显示进度条。连接 iPhone 时，主按钮会变为 **安装** 或 **更新**（第 8 节），**下载 IPA** 则移到 **…** 菜单中。
5. 下载完成后，点击文件夹按钮（**在文件夹中显示**）即可找到 `bundleID_appID_version.ipa`。如果你正在使用其他窗口，Windows 会显示通知。
6. 要删除已下载的 IPA，点击该行的垃圾桶按钮（**删除文件**）。文件会移到回收站；如果驱动器没有回收站（U 盘、网络文件夹），应用会提示文件将被永久删除。
7. 文件较多时，可使用 **下载** 页顶部的筛选框，或点击 **最大** 查看最占空间的文件。如需保持文件夹精简，请开启 **设置 → 安装后删除 IPA 文件**：仅为安装而下载的文件，在 App 安装到设备后会被永久删除。

断网或向 Apple 发送的请求过多时，下载会等待 2 分钟后自动重试，最多 3 次，后面的下载也会一起等待。点击 **重试失败项** 可重新开始所有失败的下载。

默认文件夹为 `%USERPROFILE%\Downloads\IPA`，可在 **设置 → IPA 下载文件夹** 中更改。只有磁盘空间足够时才会开始下载。

### 尚未拥有的 App
- **免费 App：** 开启 **设置 → 自动为免费 App 获取许可**（默认开启）后，应用会像 App Store 的“获取”按钮一样为你获取。如果 Apple 更新了 App Store 条款，ipatool 会在此时替你同意；如果希望自行在设备上同意，请关闭此选项。
- **付费 App：** 请先用该 Apple ID 在 iPhone/Mac 上购买。IPA Tool GUI **绝不会**进行任何付款。

### 预订中的 App
尚未推出的 App 会显示 **<日期> 推出** 标签。正式推出前没有可下载的 IPA。

### 取消 / 继续下载
点击 **取消** 停止下载；点击 **重试** 会从中断处继续，而不是重新开始。

如果关闭应用时仍有正在下载或等待中的项目，下次启动时会询问你要 **继续**（仍使用原来的 Apple ID，若原设备已连接也会安装到该设备）还是 **放弃**。

## 6. 下载历史版本

1. 在 App 卡片（或详情页）上点击 **历史版本**。
2. 列出 Apple 仍保留的所有版本，**最新的在前**。前几个版本会自动显示版本号和发布日期；
   点击 **显示版本号** 或 **获取接下来 10 个版本的版本号** 可查看更多（每个约 1–3 秒）。
3. 在需要的版本上点击 **下载此版本**。连接 iPhone 时，该按钮会变为 **安装**，一次完成下载和安装。

## 7. 已购项目

**已购项目** 列出该 Apple ID 下载或购买过的所有 App，包括已从 App Store 下架的 App，只要 Apple 仍保留它们。列表保存在你的电脑上，打开即可查看，随后在后台刷新。如果 App 很多，首次加载可能需要几分钟。

- 按名称、开发者、Bundle ID 或 App ID **筛选**，或选择平台。
- 连接 iPhone 后，**iPhone 上没有**、**iPhone 上已有** 和 **可更新** 标签会将列表与设备进行对比，**全部更新** 会更新所有过期的 App。
- **勾选多个 App** 可一起下载或安装。安装完成后，**下载** 页面会显示成功的数量，按原因归类列出失败的 App，并提供 **重试失败项** 按钮。
- 每个 App 的 **…** 菜单中有历史版本、Bundle ID 和 App Store 页面。

退出登录时，会从电脑上删除已保存的列表。

## 8. 安装到 iPhone 或 iPad

1. 从 Microsoft Store 安装 [Apple 设备](https://apps.microsoft.com/detail/9np83lwlpz9k)，或安装 iTunes，并打开一次。Windows 需要 Apple 的驱动才能与 iPhone 通信。
2. 用 USB 数据线连接设备并解锁。打开 **iPhone** 页面。
3. 首次使用时，点击 **下载工具包**。应用会从本项目的 GitHub Releases 获取与 iPhone 通信的工具，并校验其 SHA-256。
4. 在设备上点按 **信任** 并输入密码。页面随后会显示设备的名称、型号、iOS 版本和可用空间。

此后每个 App 都有一个主按钮：

| 按钮 | 含义 |
|---|---|
| **安装** | 如果电脑上还没有 IPA，则先下载，然后安装 |
| **更新** | App Store 中的版本比 iPhone 上的新。App 的数据会保留 |
| **需要 iOS N** | 当前版本无法在你的设备上运行。点击可选择旧版本。其中 **下载后安装到 iPhone** 默认勾选；如果只想下载，请取消勾选 |
| **下载 IPA** | 设备上已是当前版本 |

App 正在下载或安装时，其按钮会显示进度。iPhone 页面上的 **全部更新** 会更新所有过期的 App。

要安装已有的 IPA 文件，请将其拖到窗口任意位置，或点击 **安装 IPA 文件...**。

要从设备移除 App，请打开它的详情并点击 **从 iPhone 移除**（或 iPad）。该 App 在设备上的数据会一并删除（存储在 iCloud 中的除外）。如果同一个 App 正等待安装到该设备，安装会被取消，下载仍会继续。

App Store 的 IPA 只能在 **登录了下载所用 Apple ID** 的设备上使用。本应用不会重新签名文件。

**注意事项**

- 连接多台设备时，应用会使用第一台就绪的设备。等待安装的 App 只会安装到你当时选择的设备：即使中途换插另一台设备，也不会安装到那台设备上。
- 在复制文件期间取消，设备上不会有任何改变。复制完成后，设备会自行完成安装。

### 不用数据线（Wi-Fi）

1. 先用数据线连接设备一次，并在 **iPhone** 页面勾选 **也通过 Wi-Fi 使用**。
2. 拔下数据线。页面会查找设备并重新显示它，名称旁边会标有 **Wi-Fi**。此后只要电脑和设备在同一网络中，应用就会自动找到它。

- 复制 App 时请保持设备解锁。如果连接中断，正在安装的 App 会停止，可以重试；后面的 App 会等待，设备恢复连接后自动继续。
- 可以随时插上数据线：下一个 App 会通过数据线安装。
- 如果有多台设备使用 Wi-Fi，应用会优先使用有 App 等待安装的设备，其次是最近一次用数据线连接的设备。连接数据线的设备优先于使用 Wi-Fi 的设备。
- 较大的 App 比使用数据线更慢。
- 访客网络、公司网络和 VPN 常会让设备之间无法互相访问，此时请使用数据线。
- 需要保留 Apple 设备（或 iTunes）：点按 **信任** 时电脑与设备之间的约定由它保存。

## 9. 语言与主题

打开 **设置 → 外观**：

- **语言：** *自动（跟随 Windows）*（默认）跟随 Windows 显示语言，无法匹配时使用英语。也可以选择 Tiếng Việt、English、简体中文、한국어、Türkçe 或 Русский。更改会立即生效。
- **主题：** *跟随系统*（默认）跟随 Windows 的浅色/深色设置，包括窗口标题栏。也可以固定为 **深色** 或 **浅色**。

### 键盘快捷键

`Ctrl+1` … `Ctrl+7` 按从上到下的顺序打开各页面，`Ctrl+F` 跳转到搜索框或筛选框，`F5` 刷新页面，`Esc` 关闭应用内的窗口。`Tab` 可依次移动到页面上的每个控件，当前位置会有边框标示。讲述人等屏幕阅读器可以读出每个按钮和输入框的名称。

## 10. 更新

- **ipatool：** 每次打开应用时都会检查并更新。如需手动检查，请使用左下角的 ⟳ 按钮或 **设置 → 检查并更新**。
- **IPA Tool GUI：** 当 GitHub 上发布新版本时，应用会显示通知，并在 **设置 → 关于** 中提供 **更新并重启** 按钮。它会下载新的 exe、校验 SHA-256、替换旧文件并重新打开应用，设置和会话都会保留。如果正在下载或安装应用，请先等待其完成。
  - 也可以自行下载新的 `IpaToolGui.exe` 并打开。如果它找到您之前使用的旧版本，会询问是否替换；旧版本正在运行时会先将其关闭。
  - 1.3.0 及更早版本没有此按钮，请使用第二种方法更新。如果新的 exe 没有找到旧版本，请关闭应用并手动替换文件。

如需关闭自动检查，请关闭 **设置 → 打开应用时更新**。

## 11. 在 ipatool 命令行中使用同一会话

**设置 → 添加到开始菜单和 PATH** 会把两个命令加入用户 PATH：`ipatool-gui` 和 `ipatool`。开启后请打开新的终端，或重新启动代理。

- **`ipatool-gui`**（最简单，也适合 AI 代理）：使用应用中任意已登录 Apple ID 的会话运行 ipatool，无需密码短语；还能把 IPA 安装到用数据线连接的 iPhone 或 iPad。

  ```powershell
  ipatool-gui accounts
  ipatool-gui run -- search "wikipedia" --limit 5 --format json
  ipatool-gui run --account me@example.com -- download -i 284882215 -o . --format json
  ipatool-gui devices
  ipatool-gui install "$env:USERPROFILE\Downloads\IPA\app.ipa"
  ```

  除非指定 `--account`，`run` 使用应用当前使用的 Apple ID；`--` 之后的内容全部交给 ipatool。请在应用中登录和退出：`run` 会拒绝 `auth login` 和 `auth revoke`。`accounts`、`devices` 和 `install` 支持 `--json`，输出便于程序读取；`ipatool-gui help` 列出全部命令。通过 Wi-Fi 安装目前只能在应用中进行。如果移动了 `IpaToolGui.exe`，请打开它一次，让 `ipatool-gui` 重新找到它。

- **让 AI 代理使用：** 开启该选项，在应用中登录一次（代理就无需处理双重认证），重新启动代理，并让它使用 `ipatool-gui`（`ipatool-gui help` 会说明各命令）。代理不需要密码短语，但它可以用你的 Apple ID 下载并安装到你的设备，所以只让你信任的代理使用。

- **直接使用 `ipatool`：** 在 Windows 上，ipatool 使用 *keychain passphrase（密码短语）* 加密会话。应用会随机生成一个，并用 Windows DPAPI 保护。无论应用当前使用哪个 Apple ID，直接运行的 `ipatool` 始终使用第一个：只有该会话位于 `%USERPROFILE%\.ipatool`。**设置 → 会话与安全 → ⋯ → 复制密码短语**，然后：

  ```powershell
  ipatool search "wikipedia" --keychain-passphrase "<passphrase>"
  ```

  未开启 PATH 选项时：`& "$env:LOCALAPPDATA\IpaToolGui\bin\ipatool.exe" ...`。密码短语可以解锁你的 Apple ID 会话，只交给你信任的代理。ipatool 更新时会替换同一文件夹中的 exe，因此更新后 PATH 仍然有效。

- **你以前用自己的密码短语在命令行中登录过：** **设置 → 会话与安全 → ⋯ → 使用其他密码短语...**，输入后点击 **保存并检查**。

## 12. 卸载

1. 如果开启过 **添加到开始菜单和 PATH**，请先在 **设置 → ipatool** 中将其关闭。（或者之后从开始菜单删除 `IPA Tool GUI`，并在 Windows 搜索 *编辑账户的环境变量* → **Path** → 删除 `...\IpaToolGui\bin`。）
2. 删除 `IpaToolGui.exe`。
3. 删除 `%LOCALAPPDATA%\IpaToolGui`（ipatool、iPhone 工具、设置、已保存的列表和后来添加的 Apple ID 的会话）；如果存在 `%PROGRAMDATA%\IpaToolGui`，也一并删除。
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
| `invalid credentials` | Apple ID 或密码错误 | 检查两者，或在 [account.apple.com](https://account.apple.com) 登录以确认 |
| 使用过命令行后显示“未登录” | 密码短语不同 | 重新登录，或输入旧的密码短语（第 11 节） |
| “已停止，以免使用错误的 Apple ID” | 终端在 `%USERPROFILE%\.ipatool` 中登录了另一个 Apple ID，而应用的第一个 Apple ID 与普通 `ipatool` 共用这个会话 | 在应用中重新登录该 Apple ID。若要在终端中使用多个 Apple ID，请使用 `ipatool-gui run --account`（第 11 节） |
| `license is required` | 该 Apple ID 尚未拥有此 App | 开启 **自动获取许可**（免费 App）/ 在设备上购买（付费 App）/ 通过 **使用其他 Apple ID** 换用已拥有它的账户 |
| `purchasing paid apps is not supported` | 付费 App 尚未购买 | 用此 Apple ID 在 iPhone/Mac 上购买 |
| `app not found` | Bundle ID 错误，或该 App 未在此 Apple ID 所在国家/地区销售 | 检查 ID；点击 **使用其他 Apple ID**，选择与 App 同一国家/地区的账户 |
| 按名称搜索时出现 `country code is invalid` | ipatool 2.8.1 的问题 | **设置 → 检查并更新**：已在 2.8.2 中修复 |
| 没有图标 / 截图 | 该 App 在所选国家/地区不可用 | 更改 **设置 → App Store 国家/地区**（例如 `us`、`cn`） |
| 首次启动时无法下载 ipatool | 网络/代理屏蔽了 GitHub | 使用 **选择已有的 ipatool.exe...**（第 3 节） |
| 终端或 AI 代理无法识别 `ipatool` | 终端/代理在 PATH 更改前就已启动，或未开启该选项 | 打开新终端或重启代理；检查 **设置 → 添加到开始菜单和 PATH** |
| 终端运行的是另一个版本的 ipatool | 另一个 ipatool（scoop、winget、手动下载）在 PATH 中排在前面 | 开启该选项时应用会提示；删除另一个副本，或使用完整路径（第 11 节） |
| `429 Too Many Requests` | 请求过多 | 等待几分钟 |
| “驱动器空间不足” | 保存过程中，下载约需 App 大小的 1.5 倍空间 | 清理磁盘空间，或更改 **设置 → IPA 下载文件夹** |
| “Apple 的 USB 驱动未运行” | 未安装 Apple 设备 / iTunes，或从未打开过 | 安装 [Apple 设备](https://apps.microsoft.com/detail/9np83lwlpz9k)，打开一次，然后点击 **重新检查** |
| 已连接 iPhone，但页面仍显示“连接你的 iPhone 或 iPad” | 仅充电线缆、使用了集线器，或 iPhone 已锁定 | 换一根线直接连接电脑，并解锁 iPhone |
| “… 目前不在此网络中” | 设备处于睡眠状态或在其他网络中，或者网络不允许设备互相访问（访客网络、公司网络、VPN）。应用会每 30 秒自动重新查找 | 解锁设备，检查其 Wi-Fi，然后点击 **重新检查**。或者插上数据线：如果有其他程序关闭了该设置，这也会重新开启它。卡片下方的 **停止使用 Wi-Fi…** 会彻底关闭它 |
| “… 在网络中，但拒绝连接” | 设备已锁定，或不再信任此电脑 | 解锁设备。如果仍被拒绝，请用数据线连接一次并点击 **信任** |
| “你的 iPhone 拒绝了该 App 的签名” | iPhone 登录的 Apple ID 与下载 IPA 的不同，或文件被修改过 | 点击 **使用其他 Apple ID** 并选择 iPhone 所用的 Apple ID，或在 iPhone 的 App Store 中登录下载所用的 Apple ID |
| “此版本的 App 需要比你的 iPhone 更新的系统” | IPA 要求更高版本的 iOS | **历史版本** → 选择更早的版本 |
| “iPhone 上的 App Store 正在安装或更新此 App” | iPhone 正在自行更新同一个 App | 等待完成，或在 iPhone 上取消，然后重新安装 |

仍未解决？在 **日志** 页（或 **设置 → 反馈**）点击 **报告问题**：GitHub 表单会打开并已填好版本信息，日志也已复制，按 Ctrl+V 粘贴到 **Log** 栏即可。需要免费的 GitHub 账户；你也可以自己创建一个 [issue](https://github.com/DuyTaDinh/ipatool-gui/issues/new/choose)。密码、验证码、Apple ID、你的姓名和 iPhone 标识符都已隐藏，但 App 名称会保留；issue 是公开的，提交前请先看一遍。
