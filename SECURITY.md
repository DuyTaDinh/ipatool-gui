# Security & privacy

**English** · [Tiếng Việt](SECURITY.vi.md) · [简体中文](SECURITY.zh-Hans.md)

## How the app handles your credentials

- Your **Apple ID password** is only handed to the `ipatool.exe` process on your PC, as a command-line argument, because ipatool takes no other way to receive a password when it runs non-interactively. IPA Tool GUI **doesn't store** the password and **doesn't send** it to any server other than Apple's (ipatool does the sending).
- The **session** is stored, encrypted, by ipatool in `%USERPROFILE%\.ipatool`.
- The **keychain passphrase** that encrypts that session is random and is stored in `%LOCALAPPDATA%\IpaToolGui\settings.json` protected with **Windows DPAPI**, so only your Windows account can decrypt it.
- The **Log** in the app hides passwords, 2FA codes and the passphrase. Review it before sharing anyway: it still contains your Apple ID email and app names.
- The app itself only connects to `api.github.com` / `github.com` (checking for and downloading ipatool, checking for new GUI releases), `itunes.apple.com` (app info, and the public App Store search used when `ipatool search` fails) and Apple's image CDN (icons, screenshots). Every other App Store connection is made by ipatool.

## Where ipatool connects

Based on the [majd/ipatool](https://github.com/majd/ipatool) 2.8.x source. Since 2.8, ipatool sets up its "virtual device" (anisette) **locally**, by running some Apple frameworks in the Unicorn emulator. It does not use a third-party anisette server.

| Host | When | What |
|---|---|---|
| `github.com` → `release-assets.githubusercontent.com` | First sign-in | Downloads the Unicorn 2.1.4 emulator (`unicorn-engine/unicorn` releases), cached in `%LOCALAPPDATA%\ipatool\unicorn`. |
| `updates.cdn-apple.com` (Apple CDN, may be served by Akamai) | First sign-in | Downloads part of a macOS restore image to extract a few Apple frameworks, checked against pinned hashes. Cached in `%LOCALAPPDATA%\ipatool\sap`. |
| `gsa.apple.com` | Virtual device setup | Provisions the virtual device with Apple, saved in `%USERPROFILE%\.ipatool\anisette-v4`. |
| `auth.itunes.apple.com`, `*.itunes.apple.com`, `apps.apple.com` | Sign-in, search, purchase, download | Sends the Apple ID, password and 2FA code; receives the session, app metadata and IPA files. |

The password only goes to Apple's servers. GitHub is only used to download a public library. In some regions `github.com` resolves to Microsoft Azure addresses (e.g. `57.155.x.x`); check them against GitHub's published ranges at <https://api.github.com/meta>.

**Note:** while a sign-in runs, the ipatool process command line (including the password) can be read by other programs running **under the same Windows account**. Only use the app on a PC you trust.

## Reporting a vulnerability

Please **don't** open a public issue for a security vulnerability. Use this repository's
[GitHub private vulnerability reporting](https://github.com/DuyTaDinh/ipatool-gui/security/advisories/new) instead.

Vulnerabilities in ipatool itself should go to the upstream project: <https://github.com/majd/ipatool/security>.
