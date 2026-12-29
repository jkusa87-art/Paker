<p align="center"><a href="https://pakersoft.com/?app=paker"><img src=".github/readme/baner-pl.png" width="100%" alt="Paker"></a></p>

<p align="center"><b>🇵🇱 Polski</b> &nbsp;|&nbsp; <a href="README.en.md">🇬🇧 English</a></p>

<p align="center">
  <a href="https://github.com/jkusa87-art/Paker/releases/latest"><img src="https://img.shields.io/github/v/release/jkusa87-art/Paker?label=pobierz&style=for-the-badge&color=f08a24" alt="Najnowsza wersja"></a>
  <a href="https://github.com/jkusa87-art/Paker/releases"><img src="https://img.shields.io/github/downloads/jkusa87-art/Paker/total?label=pobrania&style=for-the-badge" alt="Liczba pobrań"></a>
  <a href="LICENSE.txt"><img src="https://img.shields.io/badge/licencja-GPL%20v3-green?style=for-the-badge" alt="GPL v3"></a>
  <img src="https://img.shields.io/badge/działa%20na-Windows%20%7C%20Linux%20%7C%20SteamOS%20%7C%20Android-blue?style=for-the-badge" alt="Windows | Linux | SteamOS | Android">
  <a href="https://pakersoft.com/?app=paker"><img src="https://img.shields.io/badge/strona-pakersoft.com-c2410c?style=for-the-badge" alt="pakersoft.com"></a>
</p>

# Paker – archiwizator ZIP, RAR, 7z | darmowy zamiennik WinRAR i WinZip

**Darmowy zamiennik WinRAR, WinZip i Bandizip – archiwizator ZIP, RAR, 7z dla Windows, Linuksa (także SteamOS) i Androida.**

## 🇵🇱 Po polsku

**Paker** to **darmowy zamiennik WinRAR-a, WinZipa i Bandizipa** – bez okresu próbnego i bez przypominania o licencji. Rozpakowuje ZIP, RAR (także z hasłem i wieloczęściowe) i 7z, pakuje do ZIP (z hasłem AES-256) i 7z, ma menu pod prawym przyciskiem myszy jak WinRAR. Działa na Windows i Androidzie, w 14 językach, darmowy także w firmie (licencja GPL v3).

## 📥 Pobierz

**Bez instalowania?** Otwórz **[Paker w przeglądarce](https://pakersoft.com/Paker/)** – rozpakujesz ZIP, RAR, 7z, TAR i spakujesz do ZIP, 7z lub TAR na dowolnym komputerze i telefonie. Pliki nie opuszczają urządzenia.

**Wolisz Sklep?** Paker jest też w **[Microsoft Store](https://apps.microsoft.com/detail/9nngtrhjcnmq)** – instalacja i aktualizacje jednym kliknięciem.

**Który plik kliknąć?** Na stronie pobierania (sekcja **Assets** na dole) jest kilka plików – wybierz jeden:

| Mam… | Kliknij ten plik | Co to jest |
|---|---|---|
| 💻 **Komputer lub laptop z Windows** (większość osób) | **`Paker-Setup-…exe`** | instalator – uruchom i klikaj „Dalej” |
| 💻 Windows, ale bez instalowania (np. na pendrive) | `Paker-…-przenosny.zip` | wersja przenośna – rozpakuj i uruchom `Paker.exe` |
| 📱 **Telefon lub tablet z Androidem** | **`Paker-….apk`** | aplikacja na Androida (8.0 lub nowszy) |
| 🐧 **Komputer z Linuxem** | `Paker-Linux.AppImage` (albo `.deb` / `.rpm` / `.tar.gz`) | wersja na Linuxa – dowolna dystrybucja |
| 🎮 **Steam Deck** (tryb pulpitu) | `Paker-SteamOS.flatpak` | wersja na SteamOS |
| 🍏 **Mac z procesorem Apple** (M1, M2, M3, M4…) | `Paker-macOS-AppleSilicon.dmg` | wersja testowa na Maca – **[jak zainstalować](docs/macos-ios.md)** |
| 🍏 **Mac z procesorem Intel** | `Paker-macOS-Intel.dmg` | wersja testowa na Maca – **[jak zainstalować](docs/macos-ios.md)** |
| 📱 **iPhone lub iPad** | `Paker-iOS.ipa` | wersja testowa, wgrywana przez Sideloadly – **[jak zainstalować](docs/macos-ios.md#-iphone-i-ipad-ios--ipados-15-lub-nowszy)** |
| ⚙️ – | `Paker-…-Store.msix` | pakiet wgrywany do Sklepu Microsoft – nie do ręcznej instalacji, **możesz go pominąć** |

Wymagania Windows: Windows 10 / 11, 64-bit. Wszystko za darmo, w 14 językach.

📜 **[Zasady podpisywania kodu / Code signing policy](CODE_SIGNING_POLICY.md)** – Paker przygotowuje wniosek do darmowego podpisu [SignPath Foundation](https://signpath.org).

👉 **Szybkie pobieranie** (zawsze najnowsza wersja) – tabela na samej górze tej strony. Pozostałe pliki: **[wszystkie pobrania](https://github.com/jkusa87-art/Paker/releases/latest)**.

Obie wersje same sprawdzają, czy jest nowa wersja, i proponują aktualizację.

Licencja: **GNU GPL v3** (darmowy także do użytku komercyjnego). Nazwa i logo Pakera nie są objęte licencją – szczegóły w [NOTICE.md](NOTICE.md).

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

## 📲 Przesyłanie plików komputer ⇄ telefon

Paker przesyła pliki między komputerem z Windows a telefonem z Androidem w tej samej sieci Wi-Fi – bez kabla, internetu i konta.
Prawy przycisk na pliku → **„Wyślij przez Paker”**, na telefonie **„Odbierz z innego urządzenia”** i wpisujesz 3-cyfrowy kod.
W drugą stronę: na telefonie **„Wyślij na inne urządzenie”**, na komputerze **„Odbierz plik z innego urządzenia…”**.
Kod zawsze pokazuje urządzenie, które wysyła. 👉 **[Instrukcja krok po kroku ze zrzutami](docs/wysylanie.md)**

## 🍏 macOS, iPhone i iPad (wersje testowe)

Paker działa też na Macu (Apple Silicon i Intel) i na iPhonie/iPadzie. Wersje nie są jeszcze podpisane przez Apple,
więc instalacja ma kilka dodatkowych kroków. 👉 **[Jak zainstalować na Macu i iPhonie](docs/macos-ios.md)**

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

📜 **Code signing policy / Zasady podpisywania kodu:** [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md) –
Paker przygotowuje wniosek do darmowego podpisu [SignPath Foundation](https://signpath.org) /
Paker is preparing an application for free code signing by the [SignPath Foundation](https://signpath.org).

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


## Standard

Program trzyma się [standardu programów Paker](https://jkusa87-art.github.io/STANDARD.md): instalator, ikona i animacja, 14 języków, motyw, pasek banerowy.

<!-- PAKER:START -->
<p align="center"><a href="https://pakersoft.com/?app=paker"><img src=".github/readme/baner-pl.png" width="100%" alt="Paker – spakuje wszystko"></a></p>

<p align="center"><b>🇵🇱 Polski</b> &nbsp;|&nbsp; <a href="README.en.md">🇬🇧 English</a></p>

<p align="center">
  <a href="https://github.com/jkusa87-art/Paker/releases/latest"><img src="https://img.shields.io/github/v/release/jkusa87-art/Paker?label=pobierz&style=for-the-badge&color=f08a24" alt="Najnowsza wersja"></a>
  <a href="https://github.com/jkusa87-art/Paker/releases"><img src="https://img.shields.io/github/downloads/jkusa87-art/Paker/total?label=pobrania&style=for-the-badge" alt="Liczba pobrań"></a>
  <a href="LICENSE.txt"><img src="https://img.shields.io/badge/licencja-GPL%20v3-green?style=for-the-badge" alt="GPL v3"></a>
  <img src="https://img.shields.io/badge/działa%20na-Windows%20%7C%20Android%20%7C%20Linux%20%7C%20macOS-blue?style=for-the-badge" alt="Windows | Android | Linux | macOS">
  <a href="https://pakersoft.com/pomoc/?app=paker&lang=pl"><img src="https://img.shields.io/badge/instrukcja-jak%20to%20działa-7c3aed?style=for-the-badge" alt="Instrukcja: jak to działa"></a>
  <a href="https://pakersoft.com/?app=paker"><img src="https://img.shields.io/badge/strona-pakersoft.com-c2410c?style=for-the-badge" alt="pakersoft.com"></a>
</p>

# Paker

**Spakuje wszystko.**

Darmowy zamiennik WinRAR-a i WinZipa. Rozpakowuje ZIP, RAR i 7z, pakuje do ZIP (z hasłem AES-256) i 7z, przesyła pliki między urządzeniami w sieci domowej.

## 📥 Pobierz

Zawsze najnowsza wersja. Za darmo i bez konta.

| System | Plik |
|---|---|
| **Windows 10 i 11** | [`Paker-Windows.exe`](https://github.com/jkusa87-art/Paker/releases/latest/download/Paker-Windows.exe) |
| **Windows 7, 8.1 i komputery 32-bitowe (wersja testowa)** | [`Paker-Windows7.exe`](https://github.com/jkusa87-art/Paker/releases/latest/download/Paker-Windows7.exe) |
| **Android** | [`Paker-Android.apk`](https://github.com/jkusa87-art/Paker/releases/latest/download/Paker-Android.apk) |
| **Linux** | [`Paker-Linux.AppImage`](https://github.com/jkusa87-art/Paker/releases/latest/download/Paker-Linux.AppImage) |
| **macOS** | [`Paker-macOS-AppleSilicon.dmg`](https://github.com/jkusa87-art/Paker/releases/latest/download/Paker-macOS-AppleSilicon.dmg) |
| **macOS** | [`Paker-macOS-Intel.dmg`](https://github.com/jkusa87-art/Paker/releases/latest/download/Paker-macOS-Intel.dmg) |

Windows może pokazać ostrzeżenie SmartScreen, bo pliki nie mają płatnego podpisu cyfrowego. Sumy kontrolne są w pliku `SHA256SUMS.txt` przy wydaniu.

Android (Google Play Protect) też może ostrzec, bo ten plik pobierasz spoza sklepu Google Play. Jeśli komunikat mówi wprost o wirusie, nie instaluj programu i napisz do nas. **[Masz ostrzeżenie albo problem? Zajrzyj tutaj](https://pakersoft.com/ostrzezenie/)**.

Bez instalowania: **[otwórz w przeglądarce](https://pakersoft.com/Paker/)**.

Wszystkie programy zainstalujesz i zaktualizujesz jednym kliknięciem w **[Menedżerze Paker](https://github.com/jkusa87-art/Paker-Menedzer)**.

## 🎬 Jak to działa

Krótkie animowane instrukcje krok po kroku, do obejrzenia albo przeczytania: **[zobacz wszystkie](https://pakersoft.com/pomoc/?app=paker&lang=pl)**.

- [Rozpakuj archiwum](https://pakersoft.com/pomoc/?app=paker&lang=pl&g=0)
- [Spakuj pliki](https://pakersoft.com/pomoc/?app=paker&lang=pl&g=1)
- [Wyślij plik na inne urządzenie](https://pakersoft.com/pomoc/?app=paker&lang=pl&g=2)

## 💬 Uwagi i pomysły

Coś nie działa albo czegoś brakuje? **[Napisz albo nagraj wiadomość głosową](https://pakersoft.com/feedback/index.html#app=paker&lang=pl)**. Możesz też pisać na pakersoft@gmail.com.

[Prywatność](PRIVACY.md) · [Bezpieczeństwo](SECURITY.md) · [Licencja GNU GPL v3](LICENSE.txt) · [Składniki](NOTICE.md)

## 🧰 Inne programy Paker

<p align="center">
  <a href="https://pakersoft.com/?app=pdf-reader"><img src="https://pakersoft.com/banner/pdf-reader.png" width="48" height="48" alt="Czytnik PDF by Paker" title="Czytnik PDF by Paker"></a>
  <a href="https://pakersoft.com/?app=pdf-editor"><img src="https://pakersoft.com/banner/pdf-editor.png" width="48" height="48" alt="Edytor PDF by Paker" title="Edytor PDF by Paker"></a>
  <a href="https://pakersoft.com/?app=office"><img src="https://pakersoft.com/banner/office.png" width="48" height="48" alt="Office by Paker" title="Office by Paker"></a>
  <a href="https://pakersoft.com/?app=print-to-pdf"><img src="https://pakersoft.com/banner/print-to-pdf.png" width="48" height="48" alt="Drukuj do PDF by Paker" title="Drukuj do PDF by Paker"></a>
  <a href="https://pakersoft.com/?app=photo"><img src="https://pakersoft.com/banner/photo.png" width="48" height="48" alt="Przeglądarka i Edytor Zdjęć by Paker" title="Przeglądarka i Edytor Zdjęć by Paker"></a>
  <a href="https://pakersoft.com/?app=video"><img src="https://pakersoft.com/banner/video.png" width="48" height="48" alt="Całe Twoje Wideo by Paker" title="Całe Twoje Wideo by Paker"></a>
  <a href="https://pakersoft.com/?app=music"><img src="https://pakersoft.com/banner/music.png" width="48" height="48" alt="Cała Twoja Muzyka by Paker" title="Cała Twoja Muzyka by Paker"></a>
  <a href="https://pakersoft.com/?app=radio"><img src="https://pakersoft.com/banner/radio.png" width="48" height="48" alt="Radio by Paker" title="Radio by Paker"></a>
  <a href="https://pakersoft.com/?app=iptv"><img src="https://pakersoft.com/banner/iptv.png" width="48" height="48" alt="IPTV by Paker" title="IPTV by Paker"></a>
  <a href="https://pakersoft.com/?app=wifi-scanner"><img src="https://pakersoft.com/banner/wifi-scanner.png" width="48" height="48" alt="Skaner Wi-Fi by Paker" title="Skaner Wi-Fi by Paker"></a>
  <a href="https://pakersoft.com/?app=remote"><img src="https://pakersoft.com/banner/remote.png" width="48" height="48" alt="Pomoc i Dostęp Zdalny by Paker" title="Pomoc i Dostęp Zdalny by Paker"></a>
  <a href="https://pakersoft.com/?app=hardcheck"><img src="https://pakersoft.com/banner/hardcheck.png" width="48" height="48" alt="HardCheck by Paker" title="HardCheck by Paker"></a>
  <a href="https://pakersoft.com/?app=qr"><img src="https://pakersoft.com/banner/qr.png" width="48" height="48" alt="QR Skaner i Generator by Paker" title="QR Skaner i Generator by Paker"></a>
</p>
<p align="center"><a href="https://pakersoft.com/"><b>Zobacz wszystkie na pakersoft.com</b></a></p>

<!-- PAKER:KONIEC -->
