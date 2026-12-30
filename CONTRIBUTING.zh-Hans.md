# 参与贡献

[English](CONTRIBUTING.md) · [Tiếng Việt](CONTRIBUTING.vi.md) · **简体中文** · [Русский](CONTRIBUTING.ru.md)

感谢你的帮助！欢迎报告问题、修复错误、改进界面，尤其欢迎 **翻译**。你可以使用上述四种语言中的任意一种撰写 issue 和 pull request。所有参与者都应遵守[行为准则](CODE_OF_CONDUCT.zh-Hans.md)。

## 报告问题或建议功能

- **问题和想法：** 使用应用中的 **设置 → 反馈**，或创建一个 [issue](https://github.com/DuyTaDinh/ipatool-gui/issues/new/choose)。报告问题时，请用 **报告问题** 或 **复制** 附上 **日志**。其中已去除你的 Apple ID 和姓名，但保留 App 名称，请先检查一遍，切勿发布密码或双重认证验证码。
- **ipatool 本身的问题**（命令行也出现同样的错误）：请到 [majd/ipatool](https://github.com/majd/ipatool/issues) 报告。
- **安全漏洞：** 请按照 [SECURITY.zh-Hans.md](SECURITY.zh-Hans.md#报告安全漏洞) 中的说明私下报告。

## 构建和测试

需要 Windows 10 或 11，以及 [.NET SDK 6+](https://dotnet.microsoft.com/download)。

```powershell
./build.ps1                          # → dist\IpaToolGui.exe
dotnet test tests/IpaToolGui.Tests   # 不需要 Apple ID 或 iPhone
```

如果想试用自己的构建而不影响真实的设置和列表，请让它使用一个空文件夹：

```powershell
$env:IPATOOLGUI_DATA = "$env:TEMP\ipatoolgui-dev"; ./dist/IpaToolGui.exe
```

第一个 Apple ID 的会话仍是共用的：在其中登录、退出登录或重置会话会影响真实会话，除非你也将 `HOMEDRIVE` 和 `HOMEPATH` 指向其他文件夹。源代码的结构见 [README](README.zh-Hans.md#从源代码构建)。

## 添加或改进语言

改进翻译时，直接编辑 `src/IpaToolGui/Languages` 中对应的文件。添加新语言的步骤：

1. 将 `en.json` 复制为 `<代码>.json` 并翻译其中的值。保留所有键以及 `{0}`、`{1}` 占位符，测试会检查这两项。
2. 在 `Services/Loc.cs` 中，将该语言添加到 `Loc.Languages`，并添加到 `Resolve`，这样使用该语言的 Windows 会自动选中它。设置页面中的列表会自动更新。

应用中的新文本需要在每个语言文件中都有对应的键。如果你不会某种语言，请使用英文文本，并在 pull request 中说明。

## 修改文档

README、安装指南、`SECURITY.md`、`CODE_OF_CONDUCT.md` 和本文件都有英文版（`NAME.md`）、越南语版（`NAME.vi.md`）、简体中文版（`NAME.zh-Hans.md`）和俄语版（`NAME.ru.md`）。修改其中一个时，请同时更新四个版本，或在 pull request 中说明哪些版本未能更新。其他文档只有英文版。

## 提交 pull request

1. 如果改动较大，请先创建 issue，商定方案后再投入时间。
2. Fork 本仓库，从 `main` 创建分支，每个 pull request 只处理一个主题。
3. 确保 `./build.ps1` 和测试都能通过。修复错误或改变行为时，请添加测试。
4. 如果用户会注意到这项改动，请用英文在 [CHANGELOG.md](CHANGELOG.md) 的 `## [Unreleased]` 下添加一行（如果没有该部分，请在文件顶部创建）。
5. 说明改了什么以及原因，界面改动请附截图。

GitHub Actions 会构建并测试每个 pull request。你的贡献将以本项目的 [MIT 许可证](LICENSE)发布。
