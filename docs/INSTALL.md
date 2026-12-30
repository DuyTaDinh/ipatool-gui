# Install & usage guide

[← Back to README](../README.md) · **English** · [Tiếng Việt](INSTALL.vi.md) · [简体中文](INSTALL.zh-Hans.md) · [Русский](INSTALL.ru.md)

- [1. Requirements](#1-requirements)
- [2. Download](#2-download)
- [3. First launch](#3-first-launch)
- [4. Sign in with your Apple ID](#4-sign-in-with-your-apple-id)
- [5. Search and download an IPA](#5-search-and-download-an-ipa)
- [6. Download an older version](#6-download-an-older-version)
- [7. Owned apps](#7-owned-apps)
- [8. Install on an iPhone or iPad](#8-install-on-an-iphone-or-ipad)
- [9. Language & theme](#9-language--theme)
- [10. Updates](#10-updates)
- [11. Using the ipatool CLI with the same session](#11-using-the-ipatool-cli-with-the-same-session)
- [12. Uninstall](#12-uninstall)
- [Troubleshooting](#troubleshooting)

---

## 1. Requirements

| | |
|---|---|
| OS | Windows 10 version 1903 or later, or Windows 11 (x64 / ARM64) |
| Software to install | None: .NET Framework 4.8 is part of Windows |
| Account | An Apple ID that has used the App Store (and accepted Apple's latest terms) |
| To install on an iPhone/iPad | [Apple Devices](https://apps.microsoft.com/detail/9np83lwlpz9k) from the Microsoft Store, or iTunes (Apple's USB driver), and a USB cable. On an ARM64 PC this needs Windows 11 |
| Network | Access to `github.com`, `api.github.com`, `itunes.apple.com` and Apple's App Store servers |

## 2. Download

1. Open the [Releases](https://github.com/DuyTaDinh/ipatool-gui/releases/latest) page and download **`IpaToolGui.exe`**.
2. Put it anywhere, e.g. `D:\Tools\IpaToolGui.exe`. There's no installer and nothing is written to Program Files. The only changes outside the app's folders are optional: a Start menu shortcut and ipatool on your user PATH (section 3).
3. *(Optional)* Check that the file is genuine:
   - Compare the checksum with `IpaToolGui.exe.sha256` from the release:

     ```powershell
     (Get-FileHash .\IpaToolGui.exe -Algorithm SHA256).Hash
     ```

   - Or verify the build provenance (proves the file was built by this repository's GitHub Actions), using the [GitHub CLI](https://cli.github.com/):

     ```powershell
     gh attestation verify .\IpaToolGui.exe --repo DuyTaDinh/ipatool-gui
     ```

## 3. First launch

1. Run `IpaToolGui.exe`.
2. If Windows shows **"Windows protected your PC"** (SmartScreen), click **More info → Run anyway**.
   The warning appears because the exe isn't code-signed yet (certificates cost money), not because it contains malware. All source code is in this repository and every release is built by GitHub Actions.
   > If *Run anyway* doesn't show up for a file downloaded through a browser: right-click the file → **Properties** → tick **Unblock** → **OK**.
3. The **Preparing ipatool** screen appears. The app downloads the latest ipatool (~27 MB) from GitHub and verifies its SHA-256.
   - If your network blocks GitHub: click **Choose an existing ipatool.exe...** and pick an `ipatool-x.y.z-windows-amd64.exe` you downloaded from [majd/ipatool/releases](https://github.com/majd/ipatool/releases) (extract the `.tar.gz` first).
   - **Add to the Start menu and PATH** is ticked by default. It creates a Start menu shortcut, so Windows Search finds **IPA Tool GUI**, and adds `%LOCALAPPDATA%\IpaToolGui\bin` to your user PATH, so a terminal or an AI agent (Claude Code, Codex, Cursor…) can run `ipatool` by name. No admin rights needed. If you move the exe, the shortcut follows it the next time you open the app. Untick it if you don't want that; you can change it later in **Settings → ipatool**.

## 4. Sign in with your Apple ID

1. Click **Sign in** in the bottom-left corner.
2. Enter your Apple ID (email or phone number) and password, then click **Sign in**.
   - The **first** sign-in can take a few minutes: ipatool downloads the components it needs once, then sets up a virtual device on your PC. The sign-in window shows a progress bar, the elapsed time and the current step. See [SECURITY.md](../SECURITY.md#where-ipatool-connects) for what it downloads.
3. If two-factor authentication is on, Apple sends a prompt to your iPhone/iPad/Mac:
   tap **Allow** on the device, enter the **6-digit code** in the app and click **Verify code**.
4. Once signed in, your name and email appear in the bottom-left corner. You stay signed in the next time you open the app.

> **Tip:** you can search and browse iPhone/iPad and Mac apps without signing in. Downloading, older versions and **Owned apps** need it.

### Several Apple IDs

Click your name in the bottom-left corner to open the list of Apple IDs.

- **Add another Apple ID...** signs in to one more. The others stay signed in. Pick its App Store country too: the app remembers one for each Apple ID.
- Click an Apple ID to use it. Its owned apps, favorites and store country come with it. Downloads that are running or waiting go on with the Apple ID they were started with.
- **Sign out** removes the Apple ID you are using from this PC; the others stay.
- When a session ends, the app asks you to sign in to that Apple ID again. Its waiting downloads go on by themselves after that. **Sign in again** on a waiting download in **Downloads** does the same.
- When a download fails because of the country or a missing license, **Use another Apple ID** in **Downloads** tries it with one of the others.

## 5. Search and download an IPA

1. **Search & download** starts with the top free iPhone apps of the selected store. Type one of:
   - an app name: `Wikipedia`
   - a bundle ID: `org.wikimedia.wikipedia`
   - an App ID (the number in an App Store link such as `apps.apple.com/.../id324715238`): `324715238`
   - or the App Store link itself: `https://apps.apple.com/us/app/wikipedia/id324715238` (the country in the link is used for that lookup)
2. Pick a **platform** (iPhone/iPad by default), the number of **results** and the **Store** country if needed, then press **Enter**.
   Apps released only in some countries appear only in that country's store: for a game released only in China, pick `CN China` in the **Store** list (type `CN` to jump to it). The same value is used in **Settings → App Store country**.
3. Click an app to open its **details**: screenshots, description, what's new and **Open in the App Store**.
4. Click **Download IPA**. The app joins the queue in **Downloads**, with a progress bar. While an iPhone is connected the main button says **Install** or **Update** instead (section 8), and **Download IPA** moves to the **…** menu.
5. When it's done, click the folder button (**Show in folder**) to find `bundleID_appID_version.ipa`. If you are in another window, Windows shows a notification.
6. To get rid of a downloaded IPA, click the bin button (**Delete file**) on its row. The file goes to the Recycle Bin; on a drive that has none (a USB stick, a network folder) the app says that it will be gone for good.
7. With many files, use the filter on top of **Downloads**, or **Largest** to see what takes the most room. To keep the folder small, turn on **Settings → Delete the IPA after installing**: files that were only downloaded to be installed are then deleted for good once the app is on the device.

Without a network, or when Apple gets too many requests, a download waits 2 minutes and is tried again, up to 3 times. The ones behind it wait, too. **Retry failed** starts everything that failed again.

The default folder is `%USERPROFILE%\Downloads\IPA`; change it in **Settings → IPA download folder**. A download only starts when the drive has room for it.

### Apps you don't own yet
- **Free apps:** with **Settings → Automatically get licenses for free apps** on (the default), the app "Gets" them for you, like the App Store's GET button. If Apple has published new App Store terms, ipatool accepts them for you at that moment; turn the option off if you prefer to accept them on a device.
- **Paid apps:** buy them on an iPhone/Mac with that Apple ID first. IPA Tool GUI **never** pays for anything.

### Pre-order apps
Apps that aren't released yet show a **Coming <date>** badge. There is no IPA to download until the release date.

### Cancel / resume
Click **Cancel** to stop; **Retry** resumes from where it stopped instead of starting over.

If you close the app while downloads are running or waiting, the next start asks whether to **Continue** them (with the same Apple ID, and on the same device if it is connected) or **Discard** them.

## 6. Download an older version

1. Click **Older versions** on an app card (or in the details view).
2. Every version Apple still has is listed, **newest first**. The first few show their version number and release date automatically;
   click **Show version number** or **Get version numbers for the next 10** for more (about 1–3 seconds each).
3. Click **Download this** on the version you need. With an iPhone connected the button says **Install**, and does both.

## 7. Owned apps

**Owned apps** lists everything this Apple ID has downloaded or bought, including apps that were removed from the App Store, as long as Apple still has them. The list is saved on your PC, so it opens at once and is then refreshed in the background. The first load of a large library can take a few minutes.

- **Filter** by name, developer, bundle ID or App ID, or pick a platform.
- With an iPhone connected, the tabs **Not on iPhone**, **On iPhone** and **Updates** compare the list with it, and **Update all** updates everything that is out of date.
- **Tick several apps** to download or install them together. After installing, **Downloads** shows how many worked, what went wrong with the others, grouped by reason, and a **Retry failed** button.
- The **…** menu of an app has its older versions, the bundle ID and the App Store page.

Signing out deletes the saved list from your PC.

## 8. Install on an iPhone or iPad

1. Install [Apple Devices](https://apps.microsoft.com/detail/9np83lwlpz9k) from the Microsoft Store, or iTunes, and open it once. Windows needs Apple's driver to talk to an iPhone.
2. Connect the device with a USB cable and unlock it. Open the **iPhone** page.
3. The first time, click **Download the toolkit**. The app gets the tools that talk to the iPhone from this project's GitHub releases and checks their SHA-256.
4. Tap **Trust** on the device and enter its passcode. The page then shows its name, model, iOS version and free space.

Now every app has one main button:

| Button | Meaning |
|---|---|
| **Install** | Downloads the IPA if it isn't on your PC yet, then installs it |
| **Update** | The App Store has a newer version than your iPhone. The app's data is kept |
| **Needs iOS N** | The current version doesn't run on your device. Click it to pick an older one. **Install on iPhone after downloading** is ticked there; untick it to only download |
| **Download IPA** | The device already has the current version |

While an app is on its way, its button shows how far it is. **Update all** on the iPhone page updates everything that is out of date.

To install IPA files you already have, drop them anywhere on the window or click **Install an IPA file...**.

To remove an app from the device, open its details and click **Remove from iPhone** (or iPad). Its data on the device goes with it, except what the app keeps in iCloud. If the same app was waiting to be installed on that device, the installation is cancelled; its download goes on.

App Store IPAs only work on a device that is **signed in with the Apple ID that downloaded them**. The app doesn't re-sign files.

**Good to know**

- With several devices plugged in, the app uses the first one that is ready. Apps that wait to be installed stay with the device you chose them for: if you plug in another one, they are not installed on it.
- If you cancel while the file is being copied, nothing changes on the device. After that the device finishes on its own.

### Without the cable (Wi-Fi)

1. Connect the device with the cable once and tick **Also use it over Wi-Fi** on the **iPhone** page.
2. Unplug the cable. The page looks for the device and shows it again, with **Wi-Fi** next to its name. From now on the app finds it by itself while your PC and the device are on the same network.

- Keep the device unlocked while an app is being copied. If the connection breaks, that app stops and can be tried again. The apps behind it wait, and go on when the device is back.
- You can plug the cable in at any time: the next app goes over it.
- With several devices on Wi-Fi, the app uses the one that apps are waiting for, then the one you last connected with the cable. A device on the cable comes before those on Wi-Fi.
- Large apps take longer than over the cable.
- Guest networks, company networks and VPNs often keep devices apart. Use the cable there.
- Apple Devices (or iTunes) has to stay installed: it keeps what your PC and the device agreed on when you tapped **Trust**.

## 9. Language & theme

Open **Settings → Appearance**:

- **Language:** *Auto (Windows)* (default) follows your Windows display language and falls back to English. Or pick Tiếng Việt, English, 简体中文, 한국어, Türkçe or Русский. The change applies immediately.
- **Theme:** *System* (default) follows Windows' light/dark setting, including the window title bar. Or force **Dark** or **Light**.

### Keyboard shortcuts

`Ctrl+1` … `Ctrl+7` open the pages from top to bottom, `Ctrl+F` goes to the search or filter box, `F5` refreshes the page and `Esc` closes a window inside the app. `Tab` goes through everything on a page, with a ring around where you are. A screen reader such as Narrator reads the name of every button and field.

## 10. Updates

- **ipatool:** checked and updated every time the app opens. To check manually, use the ⟳ button in the bottom-left corner or **Settings → Check & update**.
- **IPA Tool GUI:** when a new release is published on GitHub, the app shows a notice, and **Settings → About** gets an **Update & restart** button. It downloads the new exe, checks its SHA-256, puts it in the place of the old one and opens it. Your settings and sessions are kept. While something is being downloaded or installed, it asks you to wait.
  - You can also download the new `IpaToolGui.exe` yourself and open it. When it finds the older one you used until now, it offers to replace it; an open one is closed first.
  - Version 1.3.0 and older don't have this button: update them the second way. If the new exe doesn't find the old one, close the app and replace the file yourself.

To turn off automatic checks, turn off **Settings → Update when the app opens**.

## 11. Using the ipatool CLI with the same session

**Settings → Add to the Start menu and PATH** puts two commands on your user PATH: `ipatool-gui` and `ipatool`. Open a new terminal, or restart the agent, after turning it on.

- **`ipatool-gui`** (easiest, also for AI agents): runs ipatool with the session of any Apple ID signed in to the app, without a passphrase, and installs IPA files on an iPhone or iPad connected with a cable.

  ```powershell
  ipatool-gui accounts
  ipatool-gui run -- search "wikipedia" --limit 5 --format json
  ipatool-gui run --account me@example.com -- download -i 284882215 -o . --format json
  ipatool-gui devices
  ipatool-gui install "$env:USERPROFILE\Downloads\IPA\app.ipa"
  ```

  `run` uses the Apple ID in use in the app unless you give `--account`; everything after `--` goes to ipatool. Sign in and out in the app: `run` refuses `auth login` and `auth revoke`. `accounts`, `devices` and `install` take `--json` for output a program can read, and `ipatool-gui help` lists everything. Installing over Wi-Fi is only in the app for now. If you move `IpaToolGui.exe`, open it once so that `ipatool-gui` finds it again.

- **Let an AI agent use it:** turn on the option, sign in once in the app (the agent then never has to handle 2FA), restart the agent, and tell it to use `ipatool-gui` (`ipatool-gui help` explains the commands). It doesn't need the passphrase, but it can download with your Apple IDs and install on your device, so only let an agent you trust use it.

- **Plain `ipatool`:** on Windows, ipatool encrypts its session with a *keychain passphrase*. The app generates a random one and protects it with Windows DPAPI. Plain `ipatool` always uses the first Apple ID, whichever is in use in the app: only that session is in `%USERPROFILE%\.ipatool`. **Settings → Session & security → ⋯ → Copy passphrase**, then:

  ```powershell
  ipatool search "wikipedia" --keychain-passphrase "<passphrase>"
  ```

  Without the PATH option: `& "$env:LOCALAPPDATA\IpaToolGui\bin\ipatool.exe" ...`. The passphrase unlocks your Apple ID session, so only give it to an agent you trust. ipatool updates replace the exe in the same folder, so PATH keeps working after an update.

- **You signed in with the CLI before, using your own passphrase:** **Settings → Session & security → ⋯ → Use another passphrase...**, enter it, then **Save & check**.

## 12. Uninstall

1. If you turned on **Add to the Start menu and PATH**, turn it off in **Settings → ipatool** first. (Or later: delete `IPA Tool GUI` from the Start menu, and Windows search → *Edit environment variables for your account* → **Path** → remove `...\IpaToolGui\bin`.)
2. Delete `IpaToolGui.exe`.
3. Delete `%LOCALAPPDATA%\IpaToolGui` (ipatool, the iPhone tools, settings, saved lists and the sessions of added Apple IDs) and, if it exists, `%PROGRAMDATA%\IpaToolGui`.
4. *(Optional)* Sign out in the app first, or delete `%USERPROFILE%\.ipatool` to remove the session.
5. Downloaded IPA files stay in `Downloads\IPA`; keep or delete them as you like.

---

## Troubleshooting

| Symptom | Common cause | What to do |
|---|---|---|
| `HTTP 403` / `unexpected response from Apple` at sign-in | Outdated ipatool, or Apple temporarily blocking | **Settings → Check & update**; wait 15–30 minutes and retry; try another network |
| No 2FA code field appears | Apple didn't require 2FA this time | Normal: sign-in still succeeds |
| `apple did not complete verification` | The 2FA code expired | Click **‹ Change account** and sign in again to get a new code |
| `account is disabled` | The Apple ID is locked | Unlock it at [iforgot.apple.com](https://iforgot.apple.com) |
| `invalid credentials` | Wrong Apple ID or password | Check both, or sign in at [account.apple.com](https://account.apple.com) to be sure |
| "Not signed in" after using the CLI | Different keychain passphrase | Sign in again, or enter the old passphrase (section 11) |
| "Stopped before it could use the wrong Apple ID" | A terminal signed another Apple ID in to `%USERPROFILE%\.ipatool`, the session that the app's first Apple ID shares with plain `ipatool` | Sign in to that Apple ID again in the app. To use several Apple IDs from a terminal, use `ipatool-gui run --account` (section 11) |
| `license is required` | The Apple ID doesn't own the app | Turn on **Automatically get licenses** (free apps) / buy it on a device (paid apps) / **Use another Apple ID** that owns it |
| `purchasing paid apps is not supported` | Paid app not bought yet | Buy it on an iPhone/Mac with this Apple ID |
| `app not found` | Wrong bundle ID, or the app isn't sold in the Apple ID's country | Check the ID; click **Use another Apple ID** and pick one from the app's country |
| `country code is invalid` when searching by name | A problem in ipatool 2.8.1 | **Settings → Check & update**: fixed in 2.8.2 |
| No icon / screenshots | The app isn't available in the selected country | Change **Settings → App Store country** (e.g. `us`) |
| ipatool can't be downloaded on first launch | Network/proxy blocks GitHub | Use **Choose an existing ipatool.exe...** (section 3) |
| `ipatool` is not recognized in a terminal or by an AI agent | The terminal/agent was started before PATH changed, or the option is off | Open a new terminal or restart the agent; check **Settings → Add to the Start menu and PATH** |
| A terminal runs a different ipatool version | Another ipatool (scoop, winget, manual) comes first on PATH | The app warns about it when you turn the option on; remove the other copy or call the full path (section 11) |
| `429 Too Many Requests` | Too many requests | Wait a few minutes |
| "Not enough space on drive" | The download needs about 1.5 times the app's size while it is being saved | Free some space, or change **Settings → IPA download folder** |
| "Apple's USB driver isn't running" | Apple Devices / iTunes isn't installed or was never opened | Install [Apple Devices](https://apps.microsoft.com/detail/9np83lwlpz9k), open it once, then click **Check again** |
| The iPhone is connected but the page still says "Connect your iPhone" | A charge-only cable, a hub, or a locked iPhone | Try another cable directly on the PC and unlock the iPhone |
| "… isn't on this network right now" | The device is asleep or on another network, or the network keeps devices apart (guest, company, VPN). The app keeps looking every 30 seconds by itself | Unlock the device, check its Wi-Fi and click **Check again**. Or connect the cable: that also turns the setting on again if something turned it off. **Stop using Wi-Fi…** under the card turns it off for good |
| "… is on the network but won't connect" | The device is locked, or no longer trusts this PC | Unlock it. If it still refuses, connect the cable once and tap **Trust** |
| "Your iPhone refused the app's signature" | The iPhone is signed in with another Apple ID than the one that downloaded the IPA, or the file was changed | Click **Use another Apple ID** and pick the one of the iPhone, or sign in to the App Store on the iPhone with the Apple ID that downloaded it |
| "This version of the app needs a newer system" | The IPA requires a newer iOS | **Older versions** → pick an earlier one |
| "The App Store on your iPhone is already installing or updating this app" | The iPhone is updating the same app by itself | Wait until it is done, or cancel it on the iPhone, then install again |

Still stuck? Click **Report a bug** in **Log** (or in **Settings → Feedback**): the form on GitHub opens with the versions filled in, and the log is copied, so paste it into the **Log** field with Ctrl+V. You need a free GitHub account; you can also create an [issue](https://github.com/DuyTaDinh/ipatool-gui/issues/new/choose) yourself. Passwords, 2FA codes, your Apple ID, your name and your iPhone's ID are hidden, but app names stay, so read the log before you submit it: issues are public.
