# Contributing

**English** · [Tiếng Việt](CONTRIBUTING.vi.md) · [简体中文](CONTRIBUTING.zh-Hans.md) · [Русский](CONTRIBUTING.ru.md)

Thanks for helping! Bug reports, fixes, UI polish and especially **translations** are welcome. You can write issues and pull requests in any of the four languages above. Everyone taking part follows the [Code of Conduct](CODE_OF_CONDUCT.md).

## Report a bug or suggest a feature

- **Bugs and ideas:** use **Settings → Feedback** in the app, or open an [issue](https://github.com/DuyTaDinh/ipatool-gui/issues/new/choose). For a bug, attach the **Log** with **Report a bug** or **Copy**. Your Apple ID and name are taken out, but app names stay, so review it first, and never post your password or a 2FA code.
- **Problems in ipatool itself** (the command line fails the same way): report them at [majd/ipatool](https://github.com/majd/ipatool/issues).
- **Security vulnerabilities:** report them privately, as described in [SECURITY.md](SECURITY.md#reporting-a-vulnerability).

## Build and test

You need Windows 10 or 11 and the [.NET SDK 6+](https://dotnet.microsoft.com/download).

```powershell
./build.ps1                          # → dist\IpaToolGui.exe
dotnet test tests/IpaToolGui.Tests   # needs neither an Apple ID nor an iPhone
```

To try your build without touching your real settings and lists, point it at an empty folder:

```powershell
$env:IPATOOLGUI_DATA = "$env:TEMP\ipatoolgui-dev"; ./dist/IpaToolGui.exe
```

The session of the first Apple ID is still shared: signing in, signing out or resetting it there affects your real one, unless you also point `HOMEDRIVE` and `HOMEPATH` at another folder. The [README](README.md#building-from-source) shows how the source is organized.

## Add or improve a language

To improve a translation, edit its file in `src/IpaToolGui/Languages`. To add a language:

1. Copy `en.json` to `<code>.json` and translate the values. Keep every key and the `{0}`, `{1}` placeholders; the tests check both.
2. In `Services/Loc.cs`, add the language to `Loc.Languages`, and to `Resolve` so that Windows in that language selects it. The list on the Settings page follows by itself.

New text in the app needs a key in every language file. If you don't speak a language, use the English text and say so in the pull request.

## Change the documentation

The README, the install guide, `SECURITY.md`, `CODE_OF_CONDUCT.md` and this file exist in English (`NAME.md`), Vietnamese (`NAME.vi.md`), Simplified Chinese (`NAME.zh-Hans.md`) and Russian (`NAME.ru.md`). Update all four when you change one, or say in the pull request which ones you couldn't. The other documents are in English only.

## Open a pull request

1. For a large change, open an issue first so we can agree on the approach before you spend time on it.
2. Fork the repository, create a branch from `main` and keep each pull request to one topic.
3. Make sure `./build.ps1` and the tests succeed. Add a test when you fix a bug or change behavior.
4. If users will notice the change, add a line to [CHANGELOG.md](CHANGELOG.md) under `## [Unreleased]` (create that section at the top if it's missing).
5. Describe what changed and why, and add a screenshot for UI changes.

GitHub Actions builds and tests every pull request. Your contribution is released under the project's [MIT License](LICENSE).
