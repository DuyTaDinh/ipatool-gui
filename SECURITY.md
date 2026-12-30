# Security & privacy

**English** · [Tiếng Việt](SECURITY.vi.md) · [简体中文](SECURITY.zh-Hans.md) · [Русский](SECURITY.ru.md)

## How the app handles your credentials

- Your **Apple ID password** is only handed to the `ipatool.exe` process on your PC, as a command-line argument, because ipatool takes no other way to receive a password when it runs non-interactively. IPA Tool GUI **doesn't store** the password and **doesn't send** it to any server other than Apple's (ipatool does the sending).
- The **session** of your first Apple ID is stored, encrypted, by ipatool in `%USERPROFILE%\.ipatool`. Every other Apple ID has its own folder in `%LOCALAPPDATA%\IpaToolGui\accounts`. ipatool also keeps the password inside the encrypted session, to renew it when it expires. Signing out deletes it.
- The **keychain passphrase** that encrypts a session is random, and every Apple ID has its own. They are stored in `%LOCALAPPDATA%\IpaToolGui` (`settings.json` for the first Apple ID, the file `key` in the folder of every other one) protected with **Windows DPAPI**, so only your Windows account can decrypt them. **Copy passphrase** gives out the first one only.
- The emails, names and store countries of the saved Apple IDs are in `%LOCALAPPDATA%\IpaToolGui\accounts.json`, not encrypted.
- The **Log** in the app hides passwords, 2FA codes, the passphrase and your iPhone's ID (UDID). **Copy** and **Report a bug** also take out your Apple ID, your name and your Windows user name. Review the log before sharing anyway: it still contains app names.
- **Report a bug** and **Suggest an idea** open a GitHub form in your browser. The link only carries the versions of the app, ipatool and Windows, and the model and iOS version of a connected device; the log goes to the clipboard. The app sends nothing itself.
- The list of **owned apps** is saved in `%LOCALAPPDATA%\IpaToolGui\purchases` so it opens quickly. Signing out or resetting the session deletes it.
- **Unfinished downloads** are saved in `%LOCALAPPDATA%\IpaToolGui\queue.json`, so that the next start can offer them again: which apps, the email of the Apple ID each one uses and the ID of the device it was meant for. A download leaves the file when it finishes or when you discard it.
- **DPAPI** keeps the passphrases from other Windows accounts, not from programs that run under yours. The `ipatool-gui` command (**Add to the Start menu and PATH**) makes that use easy on purpose: a terminal or an AI agent can download with any of your Apple IDs and install on a connected device without a passphrase. It can't sign in or out. Only run programs and agents you trust.
- With **Automatically get licenses** on, ipatool 2.8.2 and later also **accept new App Store terms for you** when Apple asks for that while getting a free app. Turn the option off in Settings if you prefer to accept them on a device.
- The app itself only connects to `api.github.com` / `github.com` (checking for and downloading ipatool and the iPhone tools, checking for new GUI releases, and downloading one when you click **Update & restart**; it is only installed when its SHA-256 matches the one in the release), `itunes.apple.com` (app info, also for the apps you own, the top chart, and the public App Store search used when you are signed out or `ipatool search` fails) and Apple's image CDN (icons, screenshots). Every other App Store connection is made by ipatool.

## Where ipatool connects

Based on the [majd/ipatool](https://github.com/majd/ipatool) 2.8.x source. Since 2.8, ipatool sets up its "virtual device" (anisette) **locally**, by running some Apple frameworks in the Unicorn emulator. It does not use a third-party anisette server.

| Host | When | What |
|---|---|---|
| `github.com` → `release-assets.githubusercontent.com` | First sign-in | Downloads the Unicorn 2.1.4 emulator (`unicorn-engine/unicorn` releases), cached in `%LOCALAPPDATA%\ipatool\unicorn`. |
| `updates.cdn-apple.com` (Apple CDN, may be served by Akamai) | First sign-in | Downloads part of a macOS restore image to extract a few Apple frameworks, checked against pinned hashes. Cached in `%LOCALAPPDATA%\ipatool\sap`. |
| `gsa.apple.com` | Virtual device setup | Provisions the virtual device with Apple, saved as `anisette-v4` next to the session of that Apple ID. |
| `auth.itunes.apple.com`, `*.itunes.apple.com`, `apps.apple.com` | Sign-in, search, purchase, download | Sends the Apple ID, password and 2FA code; receives the session, app metadata and IPA files. |

The password only goes to Apple's servers. GitHub is only used to download a public library. In some regions `github.com` resolves to Microsoft Azure addresses (e.g. `57.155.x.x`); check them against GitHub's published ranges at <https://api.github.com/meta>.

**Note:** while a sign-in runs, the ipatool process command line (including the password) can be read by other programs running **under the same Windows account**. Only use the app on a PC you trust.

## Your iPhone

- The app talks to an iPhone or iPad over the USB cable, through Apple's own driver on your PC (`127.0.0.1:27015`). If you tick **Also use it over Wi-Fi**, it also uses your local network. Nothing about the device is sent to anybody else.
- It reads the device's name, model, iOS version, storage and the names, versions and bundle IDs of the installed apps. That is kept in memory only. Of a device you use over Wi-Fi, the ID, the name, the last network address and when it was last seen are saved in `settings.json`.
- It changes only what you ask for: it installs, updates or removes the apps you choose, and turns on the device's Wi-Fi setting when you tick the box. It never reads the apps' data.
- **Over Wi-Fi**, the app asks the local network which devices accept connections from their computers (mDNS), and connects to the one that is paired with your PC. If nobody answers, it tries the address your device had last. The connection is encrypted. The app's own connection checks that the device still has the key it had when you tapped **Trust**. `ideviceinfo` and `ideviceinstaller` don't check that, so somebody who controls the network could pretend to be your device and receive the IPA you are installing, which contains the email of your Apple ID. Use the cable on networks you don't trust.
- The pairing, which includes a private key, stays with Apple's software. For Wi-Fi the app reads it from there and hands the key to Windows for as long as it is needed. It is never written to the app's files or its log.
- The Wi-Fi setting is the one that Apple Devices calls "Show this iPhone when on Wi-Fi": computers the device trusts can reach it over the network. When you untick the box, the app stops using it, but the setting on the device stays on, because other programs may use it. You can turn it off in Apple Devices or iTunes.
- The tools it uses, `ideviceinfo` and `ideviceinstaller` from [libimobiledevice](https://libimobiledevice.org), are built from pinned sources by [this repository's CI](.github/workflows/device-tools.yml), downloaded from its GitHub releases the first time you need them, and only installed if the SHA-256 of the download matches the one in the app's source code. They are stored in `%LOCALAPPDATA%\IpaToolGui\device-tools`. The check is made when they are downloaded, not every time they run, and tools you copy into that folder yourself are used as they are.
- If the path of an IPA has letters these tools can't read (such as `Nguyễn`), the app gives them a temporary link to the file (or a copy, if the file is on another drive) in `%PROGRAMDATA%\IpaToolGui`, readable only by your Windows account, and removes it after the installation.
- **Trust This Computer** is an iOS setting: it lets programs on this PC talk to the device. To undo it, use **Settings → General → Transfer or Reset iPhone → Reset → Reset Location & Privacy** on the device.

## Reporting a vulnerability

Please **don't** open a public issue for a security vulnerability. Use this repository's
[GitHub private vulnerability reporting](https://github.com/DuyTaDinh/ipatool-gui/security/advisories/new) instead.

Vulnerabilities in ipatool itself should go to the upstream project: <https://github.com/majd/ipatool/security>.
