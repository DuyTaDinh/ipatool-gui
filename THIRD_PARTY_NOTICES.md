# Third-party notices

## ipatool

IPA Tool GUI is a graphical front end for **ipatool** by Majd Alfhaily.
ipatool is **not bundled** in this repository or in `IpaToolGui.exe`: on first run the app downloads the
official Windows build from <https://github.com/majd/ipatool/releases>, verifies its SHA-256 checksum and
runs it as a separate process.

```
MIT License

Copyright (c) 2021 Majd Alfhaily

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## libimobiledevice

Installing apps on an iPhone or iPad uses `ideviceinfo` and `ideviceinstaller`, command-line tools of the
[libimobiledevice](https://libimobiledevice.org) project, © Martin Szulecki, Nikias Bassen and contributors.
They are **not bundled** in `IpaToolGui.exe`: the app downloads them on first use from this repository's
[`device-tools-*` releases](https://github.com/DuyTaDinh/ipatool-gui/releases), verifies their SHA-256 and runs
them as separate processes.

| Component | License |
|---|---|
| `ideviceinstaller` | GPL-2.0-or-later |
| `libimobiledevice` (with `ideviceinfo`), `libplist`, `libimobiledevice-glue`, `libusbmuxd`, `libtatsu` | LGPL-2.1-or-later |
| OpenSSL, libzip and the other libraries they load | see the `*.txt` files in the package |

Each of those releases contains the complete corresponding source of the GPL and LGPL components
(`device-tools-src.tar`). `SOURCES.txt` in the package lists the exact commits and versions, and where to download the
sources of the other libraries, next to the license texts.

## Apple services and trademarks

- App metadata, icons and screenshots shown in the app are fetched at runtime from Apple's public
  iTunes Search/Lookup API and remain the property of their respective owners. Nothing from the
  App Store is stored in this repository except the screenshots of this app under `docs/`.
- Apple, App Store, Apple ID, iPhone, iPad, Mac, Apple TV, Apple Watch and Vision Pro are trademarks of
  Apple Inc., registered in the U.S. and other countries. This project is not affiliated with, endorsed
  by or sponsored by Apple Inc.

## Fonts and icons

The UI uses the Segoe UI, Microsoft YaHei UI, Malgun Gothic, Segoe Fluent Icons / Segoe MDL2 Assets and Cascadia Mono / Consolas fonts that
ship with Windows. No font files are redistributed.
