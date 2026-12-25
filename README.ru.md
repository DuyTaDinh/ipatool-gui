<p align="center">
  <img src="docs/images/icon.png" width="96" alt="Значок IPA Tool GUI">
</p>

<h1 align="center">IPA Tool GUI</h1>

<p align="center">
  Удобная программа для Windows на основе <a href="https://github.com/majd/ipatool">ipatool</a>: находите приложения в App Store, скачивайте файлы <b>IPA</b> со своим Apple ID и устанавливайте их на iPhone. Команды запоминать не нужно.
</p>

<p align="center">
  <a href="README.md">English</a> · <a href="README.vi.md">Tiếng Việt</a> · <a href="README.zh-Hans.md">简体中文</a> · <b>Русский</b>
</p>

<p align="center">
  <a href="https://github.com/DuyTaDinh/ipatool-gui/releases/latest"><img alt="Релиз" src="https://img.shields.io/github/v/release/DuyTaDinh/ipatool-gui?color=4F6BFF"></a>
  <a href="https://github.com/DuyTaDinh/ipatool-gui/actions/workflows/build.yml"><img alt="Сборка" src="https://img.shields.io/github/actions/workflow/status/DuyTaDinh/ipatool-gui/build.yml?branch=main"></a>
  <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4">
  <img alt="Языки" src="https://img.shields.io/badge/UI-EN%20%7C%20VI%20%7C%20ZH%20%7C%20KO%20%7C%20TR%20%7C%20RU-8E5CFF">
  <a href="LICENSE"><img alt="Лицензия MIT" src="https://img.shields.io/github/license/DuyTaDinh/ipatool-gui?color=1A8F5A"></a>
</p>

<p align="center">
  <a href="https://github.com/DuyTaDinh/ipatool-gui/releases/latest/download/IpaToolGui.exe"><b>⬇ Скачать IpaToolGui.exe</b></a>
  &nbsp;·&nbsp;
  <a href="docs/INSTALL.ru.md">Установка и использование</a>
  &nbsp;·&nbsp;
  <a href="CHANGELOG.md">Список изменений</a>
</p>

<p align="center">
  <img src="docs/images/lang-ru.png" alt="Мои покупки в сравнении с подключённым iPhone: каждое приложение можно установить, обновить или скачать" width="860">
</p>

## Зачем это нужно?

[ipatool](https://github.com/majd/ipatool) отлично скачивает IPA, но это программа командной строки: нужно помнить её команды, обновлять её вручную каждый раз, когда Apple меняет вход, и разбираться, что такое «keychain passphrase». IPA Tool GUI собирает всё это в одном окне:

- **Ничего не нужно устанавливать.** Один файл `IpaToolGui.exe` (около 500 КБ) работает на любом компьютере с Windows 10/11, без .NET, Python и Node.
- **Всегда свежий ipatool.** Программа скачивает официальную сборку с GitHub, проверяет её SHA-256 и обновляет.
- **Из App Store прямо на iPhone.** Подключите его, и у каждого приложения будет одно нужное действие: установить, обновить или выбрать старую версию, которая на нём ещё работает.
- **Просто и на вашем языке.** English, Tiếng Việt, 简体中文, 한국어, Türkçe и русский. Тёмная и светлая темы. Сообщения об ошибках объясняют, что делать.

## Возможности

| | |
|---|---|
| 🔎 **Поиск** | По названию, **bundle ID** (`com.facebook.Facebook`) или **App ID** (`284882215`), для iPhone/iPad и Mac. Можно вставить ссылку на App Store и выбрать страну магазина рядом с фильтрами (приложения, выпущенные только в некоторых странах, видны только в их магазинах). Искать можно без входа, а страница открывается со списка популярных бесплатных приложений. |
| 🖼️ **Карточка приложения как в App Store** | Значок, **снимки экрана**, описание, что нового, оценка, размер, минимальная версия системы, возрастной рейтинг и кнопка **Открыть в App Store**. |
| 📱 **Установка на iPhone / iPad** | По USB-кабелю. У каждого приложения одна главная кнопка, которая зависит от вашего устройства: **Установить**, **Обновить** или **Нужна iOS N** (открывает старые версии). Файлы `.ipa` можно перетащить в любое место окна. Нужен USB-драйвер Apple из программы [Устройства Apple](https://apps.microsoft.com/detail/9np83lwlpz9k) или iTunes. См. [руководство](docs/INSTALL.ru.md#8-установка-на-iphone-или-ipad). |
| ⬇️ **Очередь загрузок** | Ход загрузки, отмена, продолжение после обрыва, показ файла в Проводнике, проверка места на диске до начала и уведомление Windows, когда всё готово. |
| 🕘 **Старые версии** | Показывает все версии, которые ещё есть у Apple, их номера и даты выпуска, и скачивает именно ту, которую вы выбрали. |
| 🛍️ **Мои покупки** | Всё, что ваш Apple ID скачивал или покупал, включая приложения, удалённые из App Store. Список хранится на компьютере и открывается сразу, в нём есть фильтр, и видно, каких приложений не хватает на iPhone и какие устарели. Выберите несколько, чтобы скачать или установить их вместе, или нажмите **Обновить все**; после установки сводка покажет, что не получилось и почему, и позволит повторить. |
| ⭐ **Избранное** | Отмечайте приложения звёздочкой в поиске, в покупках или на карточке. У каждого Apple ID свой список (хранится на этом компьютере в `%LOCALAPPDATA%\IpaToolGui\favorites.json`) с фильтром, сортировкой и обновлением, которое отмечает новые версии. |
| 🔐 **Вход с Apple ID** | Поддерживается двухфакторная аутентификация. Сеанс зашифрован, а его ключ защищён Windows DPAPI. |
| 🤖 **Терминал и ИИ-агенты** | По желанию создаёт ярлык в меню «Пуск» (программу найдёт поиск Windows) и добавляет ipatool в ваш PATH, чтобы терминал или ИИ-агент (Claude Code, Codex, Cursor…) мог запускать `ipatool` с сеансом, в который вы вошли в программе. См. [руководство](docs/INSTALL.ru.md#11-ipatool-в-командной-строке-с-тем-же-сеансом). |
| 🎟️ **Автоматические лицензии** | Бесплатные приложения, которых у вас ещё нет, программа «загружает» за вас, как кнопка в App Store. Платные приложения никогда не покупаются. |
| 🌐 **6 языков** | Язык выбирается по языку Windows; сменить его можно в любой момент без перезапуска. |
| 🌗 **Тёмная, светлая или системная тема** | По умолчанию как в Windows, включая заголовок окна. |
| 🔄 **Автообновление** | ipatool обновляется сам, а о новой версии IPA Tool GUI программа сообщит. |
| 🧾 **Журнал** | Выполненные команды ipatool и их вывод, установки и ошибки инструментов для iPhone. Пароли, коды 2FA, парольные фразы и идентификатор iPhone скрыты. Удобно для сообщений об ошибках. |

## Снимки экрана

| Тёмная тема | Светлая тема |
|---|---|
| ![Карточка приложения, тёмная тема](docs/images/detail-dark.png) | ![Поиск со списком популярных приложений, светлая тема](docs/images/search-light.png) |
| ![Страница iPhone, тёмная тема](docs/images/iphone-dark.png) | ![Карточка приложения, светлая тема](docs/images/detail-light.png) |
| ![Поиск, тёмная тема](docs/images/search-dark.png) | ![Настройки, светлая тема](docs/images/settings-light.png) |

<details>
<summary><b>Вход и другие языки</b></summary>

| Вход (с 2FA) | Tiếng Việt |
|---|---|
| ![Вход](docs/images/login-dark.png) | ![Вьетнамский](docs/images/lang-vi.png) |
| **简体中文** | **한국어** |
| ![Китайский](docs/images/lang-zh.png) | ![Корейский](docs/images/lang-ko.png) |
| **Türkçe** | **Русский** |
| ![Турецкий](docs/images/lang-tr.png) | ![Русский](docs/images/lang-ru.png) |

</details>

## Быстрый старт

1. Скачайте [`IpaToolGui.exe`](https://github.com/DuyTaDinh/ipatool-gui/releases/latest/download/IpaToolGui.exe) и запустите его.
   Если появится предупреждение Windows SmartScreen (у файла пока нет цифровой подписи), нажмите **Подробнее → Выполнить в любом случае**.
2. При первом запуске программа скачает ipatool (около 27 МБ, несколько секунд).
3. Нажмите **Войти**, введите Apple ID и пароль, а затем код 2FA, если Apple его запросит.
4. Найдите приложение и нажмите **Скачать IPA**. Файлы сохраняются в `Downloads\IPA`.
5. Чтобы устанавливать приложения на iPhone, установите [Устройства Apple](https://apps.microsoft.com/detail/9np83lwlpz9k), подключите iPhone кабелем и откройте страницу **iPhone**.

Подробное руководство, удаление и решение проблем: **[docs/INSTALL.ru.md](docs/INSTALL.ru.md)**.

### Требования

- Windows 10 (1903 или новее) или Windows 11, x64 или ARM64. .NET Framework 4.8 уже входит в Windows.
- Apple ID, с которым уже пользовались App Store.
- Для установки на iPhone или iPad: [Устройства Apple](https://apps.microsoft.com/detail/9np83lwlpz9k) или iTunes, ради USB-драйвера Apple. На компьютере с ARM64 для этого нужна Windows 11.
- Доступ к `github.com`, `itunes.apple.com` и серверам App Store.

## Вопросы и ответы

<details>
<summary><b>Можно ли скачать приложение, которое удалили из App Store?</b></summary>

Да, если этот Apple ID уже скачивал или покупал его раньше и файл ещё есть у Apple. Откройте **Мои покупки**: удалённые приложения отмечены «Нет в App Store». Можно также ввести App ID в поиске. Приложение, которое вы никогда не получали, скачать нельзя: новую лицензию на него Apple не выдаёт.
</details>

<details>
<summary><b>При входе появляется <code>HTTP 403</code> / <code>unexpected response from Apple</code></b></summary>

Обычно это устаревший ipatool: Apple изменила вход, и новый способ поддерживают ipatool 2.8.0 и новее. Откройте **Настройки → Проверить и обновить**. Если не помогло, подождите несколько минут (после нескольких неудачных попыток Apple может ненадолго вас заблокировать) и попробуйте снова.
</details>

<details>
<summary><b><code>license is required</code> при загрузке</b></summary>

У этого Apple ID ещё нет приложения. Для бесплатных включите **Настройки → Автоматически получать лицензии**. Платные нужно сначала купить на iPhone или Mac с этим Apple ID. Программа никогда ни за что не платит.
</details>

<details>
<summary><b>«Вход не выполнен», хотя раньше я входил через ipatool в командной строке</b></summary>

Тот сеанс зашифрован другой парольной фразой. Войдите снова (старый сеанс будет заменён) или введите прежнюю фразу в **Настройки → Использовать другую фразу**.
</details>

<details>
<summary><b>Можно ли установить скачанный IPA?</b></summary>

Да: подключите iPhone или iPad и нажмите **Установить**. IPA из App Store зашифрованы (FairPlay) и привязаны к Apple ID, который их скачал, поэтому работают только на устройствах **с тем же Apple ID**. Это оригинальные сборки, а не взломанные копии.
</details>

<details>
<summary><b>Программа не видит мой iPhone</b></summary>

Установите [Устройства Apple](https://apps.microsoft.com/detail/9np83lwlpz9k) из Microsoft Store (или iTunes) и откройте программу один раз: без драйвера Apple Windows не может работать с iPhone. Затем подключите iPhone кабелем, который передаёт данные, разблокируйте его и нажмите **Доверять**. Подробнее: [docs/INSTALL.ru.md](docs/INSTALL.ru.md#8-установка-на-iphone-или-ipad).
</details>

<details>
<summary><b>Почему SmartScreen предупреждает? Файл безопасен?</b></summary>

У файла пока нет цифровой подписи, а новые неподписанные файлы всегда вызывают SmartScreen. Каждый релиз собирается из исходного кода этого репозитория в GitHub Actions и сопровождается контрольной суммой SHA-256 и [подтверждением происхождения сборки](https://docs.github.com/actions/security-for-github-actions/using-artifact-attestations), поэтому можно проверить, что скачанный файл собран именно здесь: см. [docs/INSTALL.ru.md](docs/INSTALL.ru.md#2-загрузка).
</details>

<details>
<summary><b>Поиск по названию выдаёт <code>country code is invalid</code></b></summary>

Это ошибка ipatool 2.8.1, исправленная в 2.8.2. Откройте **Настройки → Проверить и обновить**.
</details>

Ещё: [решение проблем](docs/INSTALL.ru.md#решение-проблем).

## Безопасность и конфиденциальность

- Пароль передаётся только `ipatool.exe` на вашем компьютере. Программа **не хранит** его и **никуда больше не отправляет**.
- ipatool хранит сеанс зашифрованным; ключ шифрования случайный и защищён Windows DPAPI.
- То, что программа читает с iPhone (имя, модель, версия iOS, память, установленные приложения), остаётся на вашем компьютере.
- Программа обращается только к GitHub (ipatool, инструменты для iPhone, проверка обновлений) и Apple (App Store, iTunes Lookup). Никакой аналитики и телеметрии.

Подробности и как сообщить об уязвимости: [SECURITY.ru.md](SECURITY.ru.md).

## Сборка из исходного кода

[.NET SDK 6+](https://dotnet.microsoft.com/download) нужен только на компьютере, где идёт сборка:

```powershell
git clone https://github.com/DuyTaDinh/ipatool-gui.git
cd ipatool-gui
./build.ps1                 # → dist\IpaToolGui.exe
dotnet test tests/IpaToolGui.Tests
```

Устройство проекта, тесты и выпуск релизов описаны в [английском README](README.md#building-from-source).

## Участие в проекте

Будем рады сообщениям об ошибках и pull request, особенно **улучшениям перевода**.

- **Русский перевод** лежит в `src/IpaToolGui/Languages/ru.json`. Заметили неточность? Исправьте файл или просто создайте [issue](https://github.com/DuyTaDinh/ipatool-gui/issues/new/choose).
- **Сообщения об ошибках:** используйте шаблон [Bug report](https://github.com/DuyTaDinh/ipatool-gui/issues/new/choose) и приложите **Журнал** (но никогда не пароль). Можно писать по-русски.
- **Ошибки самого ipatool** (то же самое происходит в командной строке) сообщайте в [majd/ipatool](https://github.com/majd/ipatool/issues).
- Остальное, включая правила для документации и pull request, см. в [английском README](README.md#contributing).

## Лицензия и благодарности

- Проект распространяется по **[лицензии MIT](LICENSE)**.
- [ipatool](https://github.com/majd/ipatool) © Majd Alfhaily, лицензия MIT. ipatool **не входит** в программу: она скачивает официальный релиз при запуске.
- Для установки на iPhone используются программы командной строки [libimobiledevice](https://libimobiledevice.org) (LGPL-2.1 / GPL-2.0), которые тоже скачиваются при первом использовании и запускаются отдельно. См. [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
- Проект **не связан с Apple Inc., не одобрен и не спонсируется ею**. Apple, App Store, Apple ID, iPhone, iPad и Mac являются товарными знаками Apple Inc.
- Скачивайте только приложения, на которые у вашего Apple ID есть право (бесплатные или купленные), в соответствии с условиями Apple. Авторы не отвечают за неправомерное использование.
