# Paker – darmowy archiwizator dla Windows i Androida

![Paker](art/paker-512.png)

## 📥 Pobierz

Paker jest dostępny w dwóch wersjach – obie za darmo, w 14 językach:

| | Wersja | Plik do pobrania | Wymagania |
|---|---|---|---|
| 🖥️ | **Windows** | `Paker-Setup-…exe` (instalator) lub `Paker-…-przenosny.zip` (bez instalacji) | Windows 10 / 11, 64-bit |
| 📱 | **Android** | `Paker-….apk` | Android 8.0 lub nowszy |

👉 **[Pobierz najnowszą wersję](https://github.com/jkusa87-art/Paker/releases/latest)** – pliki są na dole strony, w sekcji **Assets**.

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

Pod prawym przyciskiem myszy:
- na archiwum: **Otwórz w Pakerze**, **Wypakuj pliki…**, **Wypakuj tutaj**, **Wypakuj do osobnego folderu**, **Testuj archiwum**
- na dowolnych plikach i folderach: **Dodaj do archiwum…**, **Spakuj do ZIP**, **Spakuj do 7z**

Windows 11 chowa polecenia programów pod „Pokaż więcej opcji”. Instalator może włączyć pełne menu od razu
(opcja do wyłączenia w Narzędzia → Ustawienia integracji z Windows).

Wersja przenośna (bez instalacji): `Paker.exe` z paczki `Paker-…-przenosny.zip`.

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
