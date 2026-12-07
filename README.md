# Paker – free WinRAR / WinZip alternative for Windows, Linux & Android

**Darmowy zamiennik WinRAR, WinZip i Bandizip – archiwizator ZIP, RAR, 7z dla Windows, Linuksa (także SteamOS) i Androida.**

<p align="center"><img src="art/paker-badge.png" width="220" alt="Paker – free archiver, WinRAR alternative"></p>

<p align="center">
  <a href="https://github.com/jkusa87-art/Paker/releases/latest"><img src="https://img.shields.io/github/v/release/jkusa87-art/Paker?label=download&style=for-the-badge&color=f08a24" alt="Download"></a>
  <a href="https://github.com/jkusa87-art/Paker/releases"><img src="https://img.shields.io/github/downloads/jkusa87-art/Paker/total?style=for-the-badge" alt="Downloads"></a>
  <a href="LICENSE.txt"><img src="https://img.shields.io/badge/license-MIT-green?style=for-the-badge" alt="MIT license"></a>
  <img src="https://img.shields.io/badge/platform-Windows%20%7C%20Linux%20%7C%20SteamOS%20%7C%20Android-blue?style=for-the-badge" alt="Windows | Linux | SteamOS | Android">
</p>

## 🇵🇱 Po polsku

**Paker** to **darmowy zamiennik WinRAR-a, WinZipa i Bandizipa** – bez okresu próbnego, bez przypominania o licencji, bez reklam. Rozpakowuje ZIP, RAR (także z hasłem i wieloczęściowe) i 7z, pakuje do ZIP (z hasłem AES-256) i 7z, ma menu pod prawym przyciskiem myszy jak WinRAR. Działa na Windows i Androidzie, w 14 językach, darmowy także w firmie (licencja MIT).

## 📥 Pobierz

**Wolisz Sklep?** Paker jest też w **[Microsoft Store](https://apps.microsoft.com/detail/9nngtrhjcnmq)** – instalacja i aktualizacje jednym kliknięciem.

**Który plik kliknąć?** Na stronie pobierania (sekcja **Assets** na dole) jest kilka plików – wybierz jeden:

| Mam… | Kliknij ten plik | Co to jest |
|---|---|---|
| 💻 **Komputer lub laptop z Windows** (większość osób) | **`Paker-Setup-…exe`** | instalator – uruchom i klikaj „Dalej” |
| 💻 Windows, ale bez instalowania (np. na pendrive) | `Paker-…-przenosny.zip` | wersja przenośna – rozpakuj i uruchom `Paker.exe` |
| 📱 **Telefon lub tablet z Androidem** | **`Paker-….apk`** | aplikacja na Androida (8.0 lub nowszy) |
| 🐧 **Komputer z Linuxem** | `Paker-Linux.AppImage` (albo `.deb` / `.rpm` / `.tar.gz`) | wersja na Linuxa – dowolna dystrybucja |
| 🎮 **Steam Deck** (tryb pulpitu) | `Paker-SteamOS.flatpak` | wersja na SteamOS |
| ⚙️ – | `Paker-…-Store.msix` | pakiet wgrywany do Sklepu Microsoft – nie do ręcznej instalacji, **możesz go pominąć** |

Wymagania Windows: Windows 10 / 11, 64-bit. Wszystko za darmo, w 14 językach.

👉 **Szybkie pobieranie** (zawsze najnowsza wersja) – tabela na samej górze tej strony. Pozostałe pliki: **[wszystkie pobrania](https://github.com/jkusa87-art/Paker/releases/latest)**.

Obie wersje same sprawdzają, czy jest nowa wersja, i proponują aktualizację.

Licencja: **MIT** (darmowy także do użytku komercyjnego).

## Co potrafi

| | Formaty |
|---|---|
| **Rozpakowuje** | ZIP, ZIPX, RAR 1.5–5 (także wieloczęściowe `.part1.rar` / `.r00` i z hasłem), 7z (także dzielone `.7z.001`, z hasłem), TAR, TAR.GZ/TGZ, TAR.BZ2, TAR.XZ, TAR.ZST, TAR.LZ, TAR.Z, GZ, BZ2, XZ, ARJ |
| **Pakuje** | ZIP (opcjonalnie z hasłem **AES-256**), 7z (LZMA2), TAR, TAR.GZ, TAR.BZ2, GZ |
| **Modyfikuje** | ZIP, 7z, TAR, TAR.GZ, TAR.BZ2 – dodawanie i usuwanie plików w otwartym archiwum |

- Przeglądanie archiwum jak folderu, podwójne kliknięcie otwiera plik, przeciąganie plików do i z Eksploratora
- „Wypakuj tutaj” (inteligentnie: jeden folder w archiwum → bez dodatkowego folderu), „Wypakuj do…”, wypakowanie zaznaczonych
- Test integralności (CRC), pytanie o nadpisanie (Tak / Nie / dla wszystkich / zmień nazwę)
- Polskie znaki: nazwy w ZIP zapisywane w UTF-8, stare archiwa z polskiego Windowsa (CP852) odczytywane poprawnie
- Ochrona przed „zip slip” (pliki nie wyjdą poza folder docelowy)
- Menu kontekstowe Eksploratora (Dodaj do archiwum, Spakuj do ZIP/7z, Wypakuj tutaj…), obsługa wielu zaznaczonych plików
- Instalacja bez uprawnień administratora (Narzędzia → Integracja z Windows), wpis w „Aplikacje i funkcje”

RAR można tylko rozpakowywać – tworzenie RAR jest zastrzeżone przez autora formatu (tak samo w 7-Zipie i Bandizipie).

---

## 🇬🇧 In English

**Paker** is a **free, open-source file archiver** – a no-nag, no-trial, no-ads replacement for paid tools like **WinRAR**, **WinZip**, **Bandizip Pro** or **PowerArchiver**, and a friendlier alternative to **7-Zip**.

- **Extract:** ZIP, **RAR** (RAR4 & RAR5, multi-volume, password-protected), **7z**, TAR, TAR.GZ, TGZ, TAR.BZ2, TAR.XZ, TAR.ZST, GZ, BZ2, XZ, ARJ, ZIPX
- **Create:** ZIP (with **AES-256 password**), 7z, TAR, TAR.GZ, TAR.BZ2, GZ
- **Windows Explorer right-click menu:** *Extract here*, *Extract to folder*, *Add to archive…*, *Compress to ZIP / 7z* – just like WinRAR
- **Android app:** open ZIP / RAR / 7z from any app, share files to pack them
- Double-click installer, **no admin rights** needed, portable version available
- Built-in auto-update, **14 languages** (English, Polski, Deutsch, Français, Español, Italiano, Português, Nederlands, Čeština, Slovenčina, Українська, Русский, Türkçe, 中文)
- **100% free – also for commercial use** (MIT license). No 40-day trial, no license nag screen.

## ⬇ Quick download – always the latest version

| Platform / Platforma | One-click download / Szybkie pobieranie |
|---|---|
| 💻 **Windows** 10 / 11 | **[⬇ Paker-Windows.exe](https://github.com/jkusa87-art/Paker/releases/latest/download/Paker-Windows.exe)** |
| 🛍️ **Microsoft Store** (Windows 10 / 11) | **[⬇ Get it from Microsoft Store](https://apps.microsoft.com/detail/9nngtrhjcnmq)** |
| 📱 **Android** 8+ | **[⬇ Paker-Android.apk](https://github.com/jkusa87-art/Paker/releases/latest/download/Paker-Android.apk)** |
| 🐧 **Linux** (any distro, AppImage) | **[⬇ Paker-Linux.AppImage](https://github.com/jkusa87-art/Paker/releases/latest/download/Paker-Linux.AppImage)** |
| 🎮 **SteamOS / Steam Deck** (Flatpak, desktop mode) | **[⬇ Paker-SteamOS.flatpak](https://github.com/jkusa87-art/Paker/releases/latest/download/Paker-SteamOS.flatpak)** |

Other files (portable ZIP, .deb, .rpm, tar.gz): [all downloads](https://github.com/jkusa87-art/Paker/releases/latest).

**Which file do I click?** (scroll to **Assets** at the bottom of the download page)

| I have… | Click this file | What it is |
|---|---|---|
| 💻 **A Windows PC or laptop** (most people) | **`Paker-Setup-…exe`** | installer – run it and click “Next” |
| 💻 Windows, no installation (e.g. USB stick) | `Paker-…-przenosny.zip` | portable version – unzip and run `Paker.exe` |
| 📱 **An Android phone or tablet** | **`Paker-….apk`** | Android app (8.0 or newer) |
| 🐧 **A Linux PC** | `Paker-Linux.AppImage` (or `.deb` / `.rpm` / `.tar.gz`) | Linux version – any distro |
| 🎮 **A Steam Deck** (desktop mode) | `Paker-SteamOS.flatpak` | SteamOS version |
| ⚙️ – | `Paker-…-Store.msix` | package uploaded to the Microsoft Store – not for manual installation, **you can ignore it** |

> **First run on Windows:** you may see a blue **“Windows protected your PC”** screen. That's normal — Paker's installer is not yet digitally code-signed, **it is not a virus** (full source is in this repo). Click **“More info” → “Run anyway”** to continue. It only appears the first time.

| | Paker | WinRAR | WinZip | 7-Zip |
|---|:-:|:-:|:-:|:-:|
| Price | **Free** | Paid (trial) | Paid (trial) | Free |
| Free for companies, schools & offices | ✅ | ❌ (license per user) | ❌ (license per user) | ✅ |
| No license nag screen | ✅ | ❌ | ❌ | ✅ |
| Open RAR / ZIP / 7z | ✅ | ✅ | ✅ | ✅ |
| Right-click menu | ✅ | ✅ | ✅ | ✅ |
| AES-256 ZIP password | ✅ | ✅ | ✅ | ✅ |
| Android app | ✅ | ✅ | ✅ | ❌ |
| Modern UI, 14 languages | ✅ | – | – | – |
| Open source | ✅ (MIT) | ❌ | ❌ | ✅ (LGPL) |

## 🏢 For businesses, schools and offices / Dla firm, szkół i urzędów

**Paker is free for everyone – at home, in a company, in a school or in a public office.** MIT license: no per-user fees, no registration, no license keys, no audits.

- **No admin rights needed** – installs per user; a portable `.zip` is available too.
- **Silent install:** `Paker-Setup-….exe /S` (standard NSIS switch).
- **No telemetry, no ads.** The only network connection is an optional update check on GitHub; turn it off in the *Help* menu, or set the registry value `HKCU\Software\Paker\Settings\AutoUpdateCheck` (DWORD) to `0`.
- **Open source** – the whole code is here to review; third-party libraries are listed in `THIRD-PARTY-NOTICES.txt`.
- Windows 10 / 11 (64-bit), **14 languages** including Polish and English.

**Paker jest darmowy dla wszystkich – w domu, w firmie, w szkole i w urzędzie.** Licencja MIT: bez opłat za stanowisko, bez rejestracji, kluczy licencyjnych i audytów.

- **Bez uprawnień administratora** – instalacja per użytkownik; jest też wersja przenośna `.zip`.
- **Cicha instalacja:** `Paker-Setup-….exe /S` (standardowy przełącznik NSIS).
- **Bez telemetrii i reklam.** Jedyne połączenie z siecią to opcjonalne sprawdzanie aktualizacji na GitHubie; wyłączysz je w menu *Pomoc* albo ustawiając wartość rejestru `HKCU\Software\Paker\Settings\AutoUpdateCheck` (DWORD) na `0`.
- **Otwarty kod** – można go w całości sprawdzić; biblioteki zewnętrzne są wymienione w `THIRD-PARTY-NOTICES.txt`.
- Windows 10 / 11 (64-bit), **14 języków**, w tym polski.

<sub>WinRAR, WinZip, 7-Zip, Bandizip and PowerArchiver are trademarks of their respective owners. Paker is an independent project, not affiliated with them. Creating RAR archives is not supported (RAR format is proprietary) – Paker extracts RAR.</sub>

---

## Języki / Languages

Paker (Windows i Android) działa w 14 językach: polski, English, Deutsch, Français, Español, Italiano, Português, Nederlands, Čeština, Slovenčina, Українська, Русский, Türkçe, 中文.

- Domyślnie program używa języka systemu; jeśli go nie ma na liście – angielskiego.
- Język zmienisz w menu **🌐 Język / Language** (Windows: pasek menu, Android: menu ⋮).
- Instalator Windows pyta o język (podpowiada język systemu) i ustawia go też w programie.

Dodanie języka: skopiuj `PakerCore/Lang/en.json` jako `<kod>.json`, przetłumacz wartości (klucze to oryginalne polskie teksty, zachowaj `{0}`, `{1}`), dopisz kod do `L.Languages` w `PakerCore/L.cs`.

## Instalacja

Uruchom **`Paker-Setup-…exe`** i klikaj „Dalej”. Instalator nie wymaga uprawnień administratora
(program trafia do `%LOCALAPPDATA%\Programs\Paker`), dodaje skrót w Menu Start, polecenia pod prawym
przyciskiem myszy, skojarzenia archiwów z ikonami i wpis w „Aplikacje i funkcje” (odinstalowanie).

### ⚠️ Przy pierwszym uruchomieniu Windows może pokazać niebieskie okno

Paker to nowy, darmowy program bez drogiego certyfikatu (taki certyfikat kosztuje kilkaset dolarów
rocznie), więc za pierwszym razem Windows może wyświetlić niebieskie okno
**„System Windows ochronił ten komputer”**. **To normalne i to nie jest wirus** – kod źródłowy jest
publicznie dostępny tutaj na GitHubie, a każdy plik budowany jest automatycznie przez GitHub.

Jeśli zobaczysz to okno, zrób tak:

1. Kliknij mały napis **„Więcej informacji”** (pod tekstem).
2. Na dole pojawi się przycisk **„Uruchom mimo to”** – kliknij go.
3. Instalacja ruszy normalnie. To okno pokazuje się tylko za pierwszym razem.

> 💡 Jeśli przeglądarka (Chrome, Edge) ostrzega już przy pobieraniu pliku, wybierz
> **„Zachowaj” / „Zachowaj mimo to”**. Antywirus może na chwilę „sprawdzać” nowy plik – to też normalne.

Pod prawym przyciskiem myszy:
- na archiwum: **Otwórz w Pakerze**, **Wypakuj pliki…**, **Wypakuj tutaj**, **Wypakuj do osobnego folderu**, **Testuj archiwum**
- na dowolnych plikach i folderach: **Dodaj do archiwum…**, **Spakuj do ZIP**, **Spakuj do 7z**

Windows 11 chowa polecenia programów pod „Pokaż więcej opcji”. Instalator może włączyć pełne menu od razu
(opcja do wyłączenia w Narzędzia → Ustawienia integracji z Windows).

Wersja przenośna (bez instalacji): `Paker.exe` z paczki `Paker-…-przenosny.zip`.

## Linux i SteamOS

<p align="center"><img src="packaging/linux/screenshots/main.png" width="640" alt="Paker na Linuksie"></p>

Paczki z [najnowszego wydania](https://github.com/jkusa87-art/Paker/releases/latest) (x86_64):

| Paczka | Dla kogo | Instalacja |
|---|---|---|
| `Paker-…-x86_64.AppImage` | każda dystrybucja, **SteamOS** | pobierz, nadaj prawo uruchamiania i kliknij dwukrotnie |
| `Paker-…-x86_64.flatpak` | każda dystrybucja, **SteamOS** (tryb pulpitu) | `flatpak install --user Paker-…-x86_64.flatpak` |
| `paker_…_amd64.deb` | Ubuntu, Debian, Mint, Pop!_OS | `sudo apt install ./paker_…_amd64.deb` |
| `paker-…x86_64.rpm` | Fedora, openSUSE | `sudo dnf install ./paker-…x86_64.rpm` |
| `Paker-…-linux-x64.tar.gz` | wersja przenośna | rozpakuj, uruchom `./paker` (skróty: `./zainstaluj.sh`) |

**SteamOS (Steam Deck):** przełącz się w tryb pulpitu, pobierz AppImage albo Flatpak i zainstaluj jak wyżej
(paczki .deb/.rpm nie zadziałają, bo system plików SteamOS jest tylko do odczytu).

- Te same formaty co na Windows: rozpakowuje ZIP, RAR (RAR5, wieloczęściowe, z hasłem), 7z, TAR, GZ, BZ2, XZ, ZST, LZ, ARJ, ZIPX; pakuje ZIP (AES-256), 7z, TAR, TAR.GZ, TAR.BZ2, GZ
- Przeglądanie archiwów jak folderów, przeciągnij i upuść, 14 języków, jasny i ciemny wygląd
- **„Wypakuj tutaj”, „Wypakuj do osobnego folderu”, „Dodaj do archiwum…”, „Spakuj do ZIP/7z”** pod prawym przyciskiem
  w Nautilusie (Skrypty → Paker), Dolphinie, Nemo i Cai – włączane przy pierwszym uruchomieniu albo w **Narzędzia**
- Paker może być programem domyślnym dla archiwów (Narzędzia → Ustaw Pakera jako domyślny)

Wiersz poleceń: `paker archiwum.zip`, `paker --extract-here pliki…`, `paker --zip pliki…`, `paker --help`.

Źródła: `PakerLinux` (Avalonia UI, ten sam silnik `PakerCore`). Budowanie paczek: `packaging/linux/build-linux.sh`
oraz `packaging/linux/flatpak/build-flatpak.sh` (robi to też GitHub Actions przy każdym wydaniu).

## Android

Plik `Paker-…apk` z [najnowszego wydania](https://github.com/jkusa87-art/Paker/releases/latest) – Android 8 lub nowszy.

- Otwieranie archiwów prosto z menedżera plików, przeglądarki i załączników (ZIP, RAR, RAR5, 7z, TAR, GZ… także z hasłem)
- Przeglądanie jak folderu, podgląd plików, wypakowanie wszystkiego lub zaznaczonych do **Pobrane/Paker** albo wybranego folderu
- Pakowanie plików i folderów do ZIP (z hasłem AES-256), 7z, TAR.GZ – także przez **Udostępnij → Spakuj w Pakerze**
- Powiadomienie o nowej wersji i aktualizacja z poziomu aplikacji

Źródła: `PakerAndroid` (.NET for Android, ten sam silnik `PakerCore` co wersja na Windows).

## Aktualizacje

Paker raz na dobę sprawdza, czy na GitHubie jest nowsze wydanie, i proponuje aktualizację (pobiera instalator,
sprawdza sumę kontrolną i instaluje go po cichu z zachowaniem ustawień). Ręcznie: **Pomoc → Sprawdź aktualizacje…**.

## Podpisywanie kodu / Code signing

Instalator i wersja przenośna Pakera **nie są jeszcze podpisane cyfrowo**, dlatego Windows może przy pierwszym
uruchomieniu pokazać ostrzeżenie SmartScreen albo „Nieznany wydawca”. Kod programu jest w całości w tym
repozytorium, a pliki wydań budują się automatycznie w GitHub Actions z tego kodu. Jak przejść dalej, opisano wyżej
(„Więcej informacji” → „Uruchom mimo to”). Wersja w Sklepie Microsoft jest podpisywana przez Microsoft.

The Paker installer and portable version are **not yet digitally code-signed**, so Windows may show a SmartScreen
warning or “Unknown publisher” on first launch. All source code is in this repository and the release files are
built automatically by GitHub Actions from it. The Microsoft Store version is signed by Microsoft.

## Wydawanie nowej wersji

```
git tag v1.3.0
git push origin v1.3.0
```

GitHub Actions (`.github/workflows/wydanie.yml`) zbuduje program, instalator i wersję przenośną i opublikuje je jako wydanie.

## Wiersz poleceń

```
Paker.exe archiwum.zip                   otwórz archiwum
Paker.exe /add pliki…                    okno „Dodaj do archiwum”
Paker.exe /zip pliki…   /7z pliki…       szybkie pakowanie obok plików
Paker.exe /extract-here archiwum…        wypakuj tutaj (inteligentnie)
Paker.exe /extract-folder archiwum…      wypakuj do folderu o nazwie archiwum
Paker.exe /extract-to archiwum           wypakuj do… (okno wyboru)
Paker.exe /test archiwum…                testuj
Paker.exe /settings | /register | /unregister
```

## Budowanie ze źródeł

Wymagany .NET 8 SDK (instalator: NSIS 3). Uruchom `build.cmd` albo:

```
dotnet publish Paker\Paker.csproj -c Release -o dist
```

Struktura: `art` – ikony (SVG), `installer` – skrypt instalatora NSIS, `PakerCore` – cała logika archiwów (bez interfejsu, wieloplatformowa), `Paker` – aplikacja WinForms.

Komponenty zewnętrzne: SharpCompress (MIT) – patrz `THIRD-PARTY-NOTICES.txt`.
