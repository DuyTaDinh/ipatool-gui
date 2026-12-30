# Changelog

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [1.4.0] - 2026-12-30

### Added
- **Downloads** has a filter, can show the **largest** files first, and says how many IPA files there are and how much room they take. Hundreds of files stay fast.
- **Retry failed** on the Downloads page starts every failed download again.
- Without a network, or when Apple gets too many requests, a download is tried again by itself after 2 minutes, up to 3 times. The ones behind it wait instead of failing one after the other.
- **Delete the IPA after installing** in **Settings** (off by default) saves disk space: a file that was only downloaded to be installed is deleted once the app is on the device.
- **Report a bug** and **Suggest an idea** in **Settings → Feedback**, and **Report a bug** in **Log**. They open the form on GitHub in your browser. For a bug, the versions and the connected device are filled in and the log is copied, ready to paste. The app itself sends nothing.
- **Update & restart** in **Settings → About** installs a new version of the app: it downloads the exe, checks its SHA-256, replaces the old one in the same place and opens it. Before, the button only opened the GitHub page.
- A newer `IpaToolGui.exe` that you download and open yourself offers to replace the older one you used until now, also while that one is open. Before, the older window only came to the front.

### Changed
- **Settings** is much shorter: one line for each setting, with a switch, a list or a button at its end. The explanations open from the ⓘ next to a setting, and what is rarely needed is in the **⋯** menus.
- **Copy** in **Log** takes out your Apple ID, your name, your Windows user name and device IDs, because the log usually ends up in a public bug report.

### Fixed
- The app could stay in the background after its window was closed.

## [1.3.0] - 2026-12-28

### Added
- **Several Apple IDs**: click your name in the sidebar to switch, add one or sign one out. The session you already have stays the first one. Each Apple ID has its own session, passphrase, favorites, owned apps and store country. A download runs with the Apple ID it was started with, also after you switch, and stops instead of using the wrong one if a terminal signs another Apple ID in to ipatool's shared session meanwhile.
- **Install over Wi-Fi**: connect an iPhone or iPad with the cable once and tick **Also use it over Wi-Fi**. After that the app finds it on your network, shows how much of an app has been copied, and lets waiting apps go on when the device is back. While the device is away, the page says when it looks again, when the device was last seen and what helps, instead of searching forever. The cable still works, and wins when it is plugged in.
- **`ipatool-gui` command** for terminals and AI agents, next to ipatool on the PATH: `run` uses the session of any Apple ID without a passphrase, and `devices` and `install` put an IPA on a device connected with a cable. See section 11 of the install guide.
- **Unfinished downloads survive a restart**: the next start offers to continue them, with the Apple ID they were started with and, when it is connected, on the device they were meant for.
- **Remove from iPhone** (or iPad) in an app's details uninstalls it from the device, over the cable or Wi-Fi. An installation of that app that was on its way is cancelled.
- **Delete file** on a finished download deletes the IPA (to the Recycle Bin), instead of only taking it out of the list until the next start.
- A download that waits for a sign-in has a **Sign in again** button for its Apple ID.
- **Use another Apple ID** on a download that failed because of the country or a missing license, or because the iPhone refused the signature.
- **Update all** is also on the **iPhone** page.
- An older version is installed with two clicks: **Older versions**, then **Install**.
- The button of an app shows its progress while it is downloaded or installed, and messages about downloads have a **View** button.
- The app can be used with the keyboard alone, and with a screen reader: a ring shows where you are, and everything has a name.

### Changed
- When a session ends, the app keeps showing your name and apps, and the waiting downloads go on after you sign in again instead of failing one by one.
- All texts have enough contrast to be read easily (WCAG AA) in both themes. The blue is slightly darker.
- The main button of an app says **Install** or **Update**, which leaves more room for the app's name. The device is in its tooltip.
- Searching, app details and the list of older versions show that they are loading. A list that failed can be tried again on the spot.
- Questions such as signing out are asked in the app's own look and language, and the button says what it does.
- Only one window can be open; starting the app again brings it to the front.
- **Reset session** signs out every saved Apple ID.
- **Use another passphrase** no longer saves a passphrase that doesn't open the session.
- **Show in folder** in **Downloads** is an icon, so that the app name has more room.
- When the connection breaks while the device is already installing, the app says that the device may finish alone, and notices when it did.

### Fixed
- An app that was being installed could be installed a second time when it was downloaded again meanwhile.
- Starting a second copy of the app with another data folder could break an installation of the first one.
- An expired session of an Apple ID with two-factor authentication (`auth code is required`) is recognized, and the app offers to sign in again.
- **Reset session** deletes the right folder when `XDG_STATE_HOME` or `XDG_DATA_HOME` is set.

## [1.2.0] - 2026-12-25

### Added
- **iPhone page**: connect an iPhone or iPad with a cable to see its model, iOS version and free space, and install IPA files by picking them or dropping them anywhere on the window. The page explains what is missing (Apple's USB driver, the toolkit, **Trust**). Installing uses `ideviceinfo` and `ideviceinstaller` from libimobiledevice, downloaded on first use and checked against a SHA-256 in the source.
- **One main button per app** that follows the connected device: **Install**, **Update**, **Needs iOS N** (opens the older versions) or **Download IPA**. Copy bundle ID and Open in the App Store moved to a **…** menu.
- **Owned apps** loads the whole list instead of 50 apps per page, saves it so it opens at once, and has a filter, the tabs **Not on iPhone** / **On iPhone** / **Updates**, multi-select and **Update all**. After installing several apps, **Downloads** says how many worked, groups the rest by reason and offers **Retry failed**.
- **Older versions** can be installed on the device as soon as they are downloaded.
- Search by name works without signing in (iPhone/iPad and Mac), and the Search page starts with the top free apps of the selected store.
- A Windows notification when downloads or installations finish while you are in another window.
- A disk space check before a download starts.
- Keyboard shortcuts: `Ctrl+1`–`Ctrl+7`, `Ctrl+F`, `F5`.
- Apps that the selected store doesn't list are marked.
- `IPATOOLGUI_DATA` points the app at another data folder, for trying a build without touching the real one.
- Russian: the app, the README, the install guide and `SECURITY.md`.
- Tests, with stand-ins for ipatool, the iPhone tools and Apple's driver.

### Changed
- The Log counts owned apps instead of naming them, and hides the iPhone's ID.
- `SECURITY.md` explains that ipatool 2.8.2 and later accept new App Store terms while getting a license.

### Removed
- The Apple TV, Apple Watch and Vision Pro filters on **Search**, and Apple TV on **Owned apps**. Only iPhone/iPad apps can be installed from Windows, and searching these platforms by name had no fallback when `ipatool search` failed. Such apps still appear under **Owned apps → All**.

### Fixed
- `invalid credentials` from ipatool 2.8.2 and later is shown as a translated message.
- The message for `country code is invalid` no longer describes the ipatool 2.8.1 problem that 2.8.2 fixed.
- A Mac app found by its App ID, or listed under **Owned apps → All**, is downloaded as a Mac app instead of failing.
- **Downloads** no longer lists a file as finished while ipatool is still writing it.
- Downloading ipatool ends with an error instead of waiting forever when the connection dies.

## [1.1.0] - 2026-12-10

### Added
- **Favorites**: a star on every app card and in the detail view, and a Favorites page (filter, sort by recently added or name, Refresh). Each Apple ID keeps its own list in `%LOCALAPPDATA%\IpaToolGui\favorites.json`, which signing out or resetting the session leaves in place. Refresh fetches the current store info and marks apps whose version changed. Starring while signed out opens the sign-in screen; an unreadable `favorites.json` is kept as `favorites.json.<time>.bad` and reported in the Log.
- Sign-in shows a progress bar, the elapsed time and the current step while ipatool sets up its virtual device.
- When `ipatool search` fails (ipatool 2.8.1 can no longer resolve the Apple ID's country), searching by name falls back to the public App Store search for iPhone/iPad and Mac.
- Search accepts App Store links, and has a **Store** country list next to the filters (shared with Settings → App Store country).
- Pre-order apps show a "Coming <date>" badge; downloading one shows a notice instead of an ipatool error.
- `SECURITY.md` lists the hosts ipatool 2.8 connects to and what it caches.
- The Downloads page lists the IPA/PKG files already in the download folder (from earlier sessions or copied in by hand), with the app name and icon from the App Store, and rescans when you open the page.
- **Add to the Start menu and PATH** (first-run screen, ticked by default, and **Settings → ipatool**): creates a Start menu shortcut so Windows Search finds the app (repointed when the exe moves), and adds `%LOCALAPPDATA%\IpaToolGui\bin` to the user PATH so a terminal or an AI agent can run `ipatool` by name. No admin rights; unticking removes both. Warns when another ipatool is already on PATH.

### Fixed
- Downloads failed with "failed to resolve the country code: available storefronts request failed" on ipatool 2.8.1. The GUI now downloads by App ID only, which skips ipatool's bundle-ID lookup (the only step that needs the country code), then renames the file back to `bundle_id_version.ipa`.

### Changed
- Documentation is split per language: every document has `NAME.md` (English), `NAME.vi.md` (Vietnamese) and `NAME.zh-Hans.md` (Simplified Chinese). Added `SECURITY.vi.md` and the Chinese README, install guide and security page; the Vietnamese README now has its own build and contributing sections.
- Translated the remaining English strings in the Vietnamese UI and the "Version ID" label in every language; added a clear message for the storefront error.

## [1.0.0] - 2026-11-16

### Added
- Downloads, verifies (SHA-256) and auto-updates the latest ipatool release from GitHub (Windows amd64/arm64).
- Apple ID sign-in with two-factor authentication.
- Search by app name, bundle ID or App ID; platform filter for iPhone/iPad, Mac, Apple TV, Apple Watch and Vision Pro.
- App details: icon, screenshots, description, what's new, rating, size and an Open in the App Store button.
- Older versions: list version IDs, resolve version numbers and release dates, download a specific version.
- Download queue with progress, cancel, resume and "show in folder".
- Owned apps list with paging.
- UI in English, Tiếng Việt, 简体中文, 한국어 and Türkçe; follows the Windows language by default and switches live.
- Dark, Light and System themes (System by default), including a matching window title bar.
- Settings: download folder, automatic licenses for free apps, App Store country, keychain passphrase (stored with DPAPI), session reset.
- Log of ipatool commands with passwords, 2FA codes and passphrases hidden.
- Notification when a new IPA Tool GUI release is published on GitHub.

[Unreleased]: https://github.com/DuyTaDinh/ipatool-gui/compare/v1.4.0...HEAD
[1.4.0]: https://github.com/DuyTaDinh/ipatool-gui/compare/v1.3.0...v1.4.0
[1.3.0]: https://github.com/DuyTaDinh/ipatool-gui/compare/v1.2.0...v1.3.0
[1.2.0]: https://github.com/DuyTaDinh/ipatool-gui/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/DuyTaDinh/ipatool-gui/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/DuyTaDinh/ipatool-gui/releases/tag/v1.0.0
