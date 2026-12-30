<p align="center">
  <img src="docs/images/icon.png" width="96" alt="IPA Tool GUI icon">
</p>

<h1 align="center">IPA Tool GUI</h1>

<p align="center">
  A friendly Windows app for <a href="https://github.com/majd/ipatool">ipatool</a>: search, preview and download <b>IPA</b> files from the App Store with your own Apple ID, and install them on your iPhone. No commands to remember.
</p>

<p align="center">
  <b>English</b> · <a href="README.vi.md">Tiếng Việt</a> · <a href="README.zh-Hans.md">简体中文</a> · <a href="README.ru.md">Русский</a>
</p>

<p align="center">
  <a href="https://github.com/DuyTaDinh/ipatool-gui/releases/latest"><img alt="Release" src="https://img.shields.io/github/v/release/DuyTaDinh/ipatool-gui?color=4F6BFF"></a>
  <a href="https://github.com/DuyTaDinh/ipatool-gui/actions/workflows/build.yml"><img alt="Build" src="https://img.shields.io/github/actions/workflow/status/DuyTaDinh/ipatool-gui/build.yml?branch=main"></a>
  <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4">
  <img alt="Languages" src="https://img.shields.io/badge/UI-EN%20%7C%20VI%20%7C%20ZH%20%7C%20KO%20%7C%20TR%20%7C%20RU-8E5CFF">
  <a href="LICENSE"><img alt="MIT License" src="https://img.shields.io/github/license/DuyTaDinh/ipatool-gui?color=1A8F5A"></a>
</p>

<p align="center">
  <a href="https://github.com/DuyTaDinh/ipatool-gui/releases/latest/download/IpaToolGui.exe"><b>⬇ Download IpaToolGui.exe</b></a>
  &nbsp;·&nbsp;
  <a href="docs/INSTALL.md">Install &amp; usage guide</a>
  &nbsp;·&nbsp;
  <a href="CHANGELOG.md">Changelog</a>
</p>

<p align="center">
  <img src="docs/images/owned-dark.png" alt="Owned apps compared with a connected iPhone: install, update or download each one" width="860">
</p>

## Why?

[ipatool](https://github.com/majd/ipatool) is a great command-line tool for downloading IPAs. Using it, though, means remembering its syntax, updating it by hand whenever Apple changes how sign-in works, and figuring out what a "keychain passphrase" is. IPA Tool GUI puts all of that into one window:

- **Nothing to install.** A single `IpaToolGui.exe` (under 1 MB) that runs on any Windows 10/11 PC, with no .NET, Python or Node needed.
- **Always the latest ipatool.** The app downloads the official build from GitHub, verifies its SHA-256 and keeps it updated.
- **From the App Store to your iPhone.** Plug it in and every app shows the one thing to do: install it, update it, or pick an older version that still runs on it.
- **Easy to use, in your language.** English, Tiếng Việt, 简体中文, 한국어, Türkçe and Русский. Dark and light themes. Works with the keyboard alone and with a screen reader. Error messages tell you how to fix the problem instead of dumping raw errors.

## Features

| | |
|---|---|
| 🔎 **Search** | By name, **bundle ID** (`com.facebook.Facebook`) or **App ID** (`284882215`), for iPhone/iPad and Mac. You can also paste an App Store link, and pick the store country next to the filters (apps released only in some countries appear only in their store). Searching works without signing in, and the page starts with the country's top free apps. |
| 🖼️ **App Store-style preview** | Icon, **screenshots**, description, what's new, rating, size, minimum OS, age rating and an **Open in the App Store** button. |
| 📱 **Install on iPhone / iPad** | Over a USB cable or Wi-Fi. Every app has one main button that follows your device: **Install**, **Update**, or **Needs iOS N**, which opens the older versions. You can also drop `.ipa` files anywhere on the window, and remove an app from the device in its details. Needs Apple's USB driver, from [Apple Devices](https://apps.microsoft.com/detail/9np83lwlpz9k) or iTunes. See [the install guide](docs/INSTALL.md#8-install-on-an-iphone-or-ipad). |
| ⬇️ **Download queue** | Progress bar, cancel, resume after an interruption or a restart of the app, a filter and largest files first, show the file in Explorer or delete it, another try by itself when the network was gone, a disk space check before it starts and a Windows notification when everything is done. |
| 🕘 **Older versions** | Lists every version Apple still has, resolves version numbers and release dates, and downloads exactly the one you pick. |
| 🛍️ **Owned apps** | Everything your Apple ID has downloaded or bought, including apps removed from the Store. The list is kept on your PC so it opens at once, has a filter, and shows which apps are missing or out of date on your iPhone. Select several to download or install them together, or click **Update all**; after installing, a summary says what failed, why, and lets you retry. |
| ⭐ **Favorites** | Star apps from Search, Owned apps or the detail view. Each Apple ID keeps its own list (saved on this PC in `%LOCALAPPDATA%\IpaToolGui\favorites.json`), with filter, sort and a refresh that flags new versions. |
| 🔐 **Several Apple IDs** | Switch between them from the sidebar without signing out. Downloads go on with the Apple ID they were started with, and an app that one can't get can be tried with another. When a session ends, its downloads wait and go on after you sign in again. Two-factor authentication supported. Every session is encrypted and its key is protected with Windows DPAPI. |
| 🤖 **Terminal & AI agents** | Optionally adds a Start menu shortcut (find the app in Windows Search) and puts two commands on your user PATH: `ipatool-gui`, with which a terminal or an AI agent (Claude Code, Codex, Cursor…) uses any of your Apple IDs without a passphrase and installs IPAs on a connected device, and plain `ipatool`. See [the install guide](docs/INSTALL.md#11-using-the-ipatool-cli-with-the-same-session). |
| 🎟️ **Automatic licenses** | Free apps you don't own yet are "Get"-ed for you, like on the App Store. Paid apps are never bought. |
| 🌐 **6 languages** | Follows your Windows language automatically; switch at any time without restarting. |
| 🌗 **Dark / Light / System theme** | Follows Windows by default, including the window title bar. |
| 🔄 **Auto-update** | ipatool updates itself. When a new IPA Tool GUI release is out, the app tells you and installs it with one click (**Settings → About → Update & restart**). |
| 🧾 **Log** | The ipatool commands that ran and their output, the installations and any errors of the iPhone tools, with passwords, 2FA codes, passphrases and your iPhone's ID hidden. **Report a bug** opens the GitHub form with the versions filled in and copies the log, without your Apple ID and name. |

## Screenshots

| Dark | Light |
|---|---|
| ![App details with App Store screenshots, dark](docs/images/detail-dark.png) | ![Search page with the top free apps, light](docs/images/search-light.png) |
| ![iPhone page, dark](docs/images/iphone-dark.png) | ![App details, light](docs/images/detail-light.png) |
| ![Search, dark](docs/images/search-dark.png) | ![Settings, light](docs/images/settings-light.png) |

<details>
<summary><b>Sign-in and other languages</b></summary>

| Sign in (with 2FA) | Tiếng Việt |
|---|---|
| ![Sign in](docs/images/login-dark.png) | ![Vietnamese](docs/images/lang-vi.png) |
| **简体中文** | **한국어** |
| ![Chinese](docs/images/lang-zh.png) | ![Korean](docs/images/lang-ko.png) |
| **Türkçe** | **Русский** |
| ![Turkish](docs/images/lang-tr.png) | ![Русский](docs/images/lang-ru.png) |

</details>

## Quick start

1. Download [`IpaToolGui.exe`](https://github.com/DuyTaDinh/ipatool-gui/releases/latest/download/IpaToolGui.exe) and run it.
   If Windows SmartScreen warns you (the exe isn't code-signed yet), click **More info → Run anyway**.
2. On first launch the app downloads ipatool (~27 MB, a few seconds).
3. Click **Sign in**, enter your Apple ID and password, then the 2FA code if Apple asks for one.
4. Search for an app and click **Download IPA**. Files are saved to `Downloads\IPA`.
5. To put apps on an iPhone, get [Apple Devices](https://apps.microsoft.com/detail/9np83lwlpz9k), connect the iPhone with a cable and open the **iPhone** page.

Step-by-step guide, uninstalling and troubleshooting: **[docs/INSTALL.md](docs/INSTALL.md)**.

### Requirements

- Windows 10 (1903 or later) or Windows 11, x64 or ARM64. .NET Framework 4.8 is already part of Windows.
- An Apple ID that has used the App Store before.
- To install on an iPhone or iPad: [Apple Devices](https://apps.microsoft.com/detail/9np83lwlpz9k) or iTunes, for Apple's USB driver. On an ARM64 PC this needs Windows 11.
- Access to `github.com`, `itunes.apple.com` and Apple's App Store servers.

## FAQ

<details>
<summary><b>Can I download an app that was removed from the App Store?</b></summary>

Yes, if this Apple ID has downloaded or bought it before and Apple still has the file. Open **Owned apps**, or search for its App ID. An app you never had can't be downloaded: Apple doesn't give out new licenses for it.
</details>

<details>
<summary><b>Sign-in fails with <code>HTTP 403</code> / <code>unexpected response from Apple</code></b></summary>

Usually an outdated ipatool: Apple changed its sign-in flow, and ipatool 2.8.0 and later handle the new one. Open **Settings → Check &amp; update**. If it still fails, wait a few minutes (Apple may block you briefly after several failed attempts) and try again.
</details>

<details>
<summary><b><code>license is required</code> when downloading</b></summary>

The Apple ID doesn't own the app yet. For free apps, turn on **Settings → Automatically get licenses**. Paid apps must be bought on an iPhone/Mac with that Apple ID first. This app never pays for anything.
</details>

<details>
<summary><b>"Not signed in" although I signed in with the ipatool CLI before</b></summary>

That session was encrypted with a different passphrase. Either sign in again (the old session is replaced), or enter your old passphrase in **Settings → Session & security → ⋯ → Use another passphrase**.
</details>

<details>
<summary><b>Can I install the downloaded IPA?</b></summary>

Yes: connect your iPhone or iPad and click **Install**. App Store IPAs are encrypted (FairPlay) and tied to the Apple ID that downloaded them, so they only work on devices **signed in with the same Apple ID**. They are Apple's original builds, not cracked copies.
</details>

<details>
<summary><b>My iPhone isn't detected</b></summary>

Install [Apple Devices](https://apps.microsoft.com/detail/9np83lwlpz9k) from the Microsoft Store (or iTunes) and open it once: Windows needs Apple's driver to talk to an iPhone. Then connect the iPhone with a cable that carries data, unlock it and tap **Trust**. More: [docs/INSTALL.md](docs/INSTALL.md#8-install-on-an-iphone-or-ipad).
</details>

<details>
<summary><b>Why does SmartScreen warn me? Is the exe safe?</b></summary>

The exe isn't code-signed yet, and new unsigned files always trigger SmartScreen. Every release is built from this repository's source by GitHub Actions and ships with a SHA-256 checksum and a [build provenance attestation](https://docs.github.com/actions/security-for-github-actions/using-artifact-attestations), so you can check that the file you downloaded came from this repo's CI: see [docs/INSTALL.md](docs/INSTALL.md#2-download).
</details>

<details>
<summary><b>Searching by name fails with <code>country code is invalid</code></b></summary>

That was a problem in ipatool 2.8.1, fixed in 2.8.2. Open **Settings → Check &amp; update**.
</details>

More: [docs/INSTALL.md#troubleshooting](docs/INSTALL.md#troubleshooting).

## Security & privacy

- Your password is only handed to `ipatool.exe` running on your PC. The app **doesn't store** it and **doesn't send** it anywhere else.
- ipatool keeps the session encrypted; the encryption key is random and protected with Windows DPAPI.
- What the app reads from your iPhone (name, model, iOS version, storage, installed apps) stays on your PC.
- The app only talks to GitHub (ipatool, the iPhone tools and update checks), Apple (App Store, iTunes Lookup and Search) and, if you use Wi-Fi, your own iPhone or iPad on the local network. No analytics, no telemetry.

Details and how to report a vulnerability: [SECURITY.md](SECURITY.md).

## Building from source

Requires the [.NET SDK 6+](https://dotnet.microsoft.com/download) on the build machine only:

```powershell
git clone https://github.com/DuyTaDinh/ipatool-gui.git
cd ipatool-gui
./build.ps1                 # → dist\IpaToolGui.exe
dotnet test tests/IpaToolGui.Tests
```

The tests use stand-ins for ipatool and the iPhone tools (`tests/FakeTools`), so they need neither an Apple ID nor an iPhone. Set `IPATOOLGUI_DATA` to an empty folder to give a build its own settings and lists. The session of the first Apple ID (`%USERPROFILE%\.ipatool`) is still shared: signing in, signing out or resetting it there affects your real one. To separate that too, point `HOMEDRIVE` and `HOMEPATH` at another folder.

GitHub Actions builds and tests every pull request and every push to `main`. Pushing a `vX.Y.Z` tag publishes a release with `IpaToolGui.exe`, its `.sha256` and a provenance attestation. Before tagging, write what's new for users in `docs/releases/X.Y.Z.md`; `release-notes.ps1` joins it with `docs/release-notes.md`. The iPhone tools have their own workflow, [device-tools.yml](.github/workflows/device-tools.yml); the comment at its top explains how to publish a new version.

```
src/IpaToolGui/
├─ MainWindow.xaml(.cs)   UI and app flow
│  ├─ .Accounts.cs        Apple IDs: switching, signing in and out, ended sessions
│  ├─ .Purchases.cs       owned apps: cache, filter, tabs, multi-select
│  ├─ .Device.cs          iPhone page and the install queue
│  ├─ .Wifi.cs            devices on Wi-Fi: the search and what the page says meanwhile
│  └─ .Queue.cs           unfinished downloads, offered again after a restart
├─ Cli/CliMain.cs         the ipatool-gui command: accounts, run, devices, install
├─ Languages/*.json       UI strings, one file per language
├─ Themes/                Colors.Dark/Light.xaml (palettes) + Theme.xaml (styles)
├─ Controls/              loading spinner, questions in the app's own look, rows of the Settings page
├─ Models/Models.cs       AppItem, DownloadJob, VersionItem
└─ Services/
   ├─ IpaTool.cs          runs ipatool (--format json) and parses its output
   ├─ Accounts.cs         the saved Apple IDs and the folder of each session
   ├─ Updater.cs          finds/downloads/verifies/installs ipatool; GUI update check
   ├─ SelfUpdate.cs       replaces IpaToolGui.exe with a newer one
   ├─ Itunes.cs           iTunes Lookup/Search API: store info, screenshots, fallback search
   ├─ DeviceTools.cs      runs ideviceinfo / ideviceinstaller; downloads and verifies them
   ├─ Usbmux.cs           asks Apple's driver which devices are connected
   ├─ WifiLink.cs         finds a device on Wi-Fi and keeps the connection alive
   ├─ DeviceMux.cs        leads the iPhone tools to a device on Wi-Fi
   ├─ Lockdown.cs         pair record and encrypted session with a device
   ├─ AppStatus.cs        compares versions and picks the main button of an app
   ├─ PurchaseCache.cs    owned apps saved per Apple ID
   ├─ QueueStore.cs       unfinished downloads saved in queue.json
   ├─ CliCommand.cs       puts ipatool-gui.exe next to ipatool
   ├─ Feedback.cs         links to the GitHub forms; takes personal data out of the log
   ├─ Loc.cs              localization + {l:Tr key} XAML markup extension
   ├─ ThemeManager.cs     dark/light/system theme, dark title bar
   ├─ FolderPicker.cs     modern Windows folder dialog
   └─ Common.cs           settings (DPAPI), JSON, friendly error messages
```

`src/IpaToolGui.Cli` builds `ipatool-gui.exe`, a small console program embedded in the app. It only finds `IpaToolGui.exe` and runs the command there, so the app and the command never differ.

## Contributing

Issues and pull requests are welcome: bug fixes, UI polish, and especially **translations**. [CONTRIBUTING.md](CONTRIBUTING.md) explains how to report a bug, build and test the app, add a language and open a pull request. Everyone taking part follows the [Code of Conduct](CODE_OF_CONDUCT.md).

## License & credits

- This project is released under the **[MIT License](LICENSE)**.
- [ipatool](https://github.com/majd/ipatool) © Majd Alfhaily, MIT License. ipatool is **not** bundled: the app downloads the official release at runtime.
- Installing on an iPhone uses the command-line tools of [libimobiledevice](https://libimobiledevice.org) (LGPL-2.1 / GPL-2.0), also downloaded at runtime and run as separate programs. See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
- This project is **not affiliated with, endorsed or sponsored by** Apple Inc. Apple, App Store, Apple ID, iPhone, iPad and Mac are trademarks of Apple Inc.
- Only download apps your Apple ID is entitled to (free or purchased), in line with Apple's terms. The authors aren't responsible for misuse.
