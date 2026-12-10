# Paker Web – archiwizator ZIP, RAR, 7z w przeglądarce

Wersja przeglądarkowa [Pakera](../README.md) jako aplikacja PWA (da się ją zainstalować na komputerze i telefonie).
**Wszystko dzieje się na urządzeniu użytkownika** – pliki nie są nigdzie wysyłane. Po pierwszym otwarciu działa bez internetu.

## Co potrafi (prototyp 0.1)
- **Otwiera i rozpakowuje:** ZIP, 7z, RAR, TAR, TAR.GZ/TGZ, GZ, BZ2, XZ, ISO, CAB i inne formaty obsługiwane przez 7-Zip.
- **Pakuje do:** ZIP, 7z, TAR, TAR.GZ – trzy poziomy kompresji.
- **Hasła:** odczyt archiwów z hasłem; tworzenie ZIP i 7z z szyfrowaniem AES-256 (w 7z także szyfrowanie nazw plików).
- Podgląd zawartości z folderami, wyszukiwanie, pobieranie pojedynczych plików, rozpakowanie zaznaczonych.
- **Rozpakowanie do folderu** (Chrome/Edge na komputerze) – z „inteligentnym rozpakowaniem” jak w Bandizip.
- **Zapisz jako ZIP** – zamiana RAR/7z/TAR na ZIP (przydatne na telefonie).
- **Sprawdź archiwum** – test integralności.
- Komentarz archiwum ZIP (wyświetlanie).
- Po instalacji PWA na Windows/ChromeOS: „Otwórz za pomocą → Paker” dla .zip, .7z, .rar, .tar, .gz…
- Język polski i angielski, tryb ciemny, powiadomienie o nowej wersji.

## Ograniczenia
- Pliki trzymane są w pamięci przeglądarki – praktyczny limit to ok. 1,5–2 GB na operację. Do większych archiwów: Paker na komputer.
- Firefox i Safari nie umieją zapisać całego folderu naraz – pliki pobierają się osobno albo jako ZIP.
- Tworzenie RAR niemożliwe (licencja RAR) – tak jak w pełnym Pakerze.

## Budowa
Bez kroku kompilacji – czyste HTML/CSS/JS. Silnik to [7-Zip 24.09 skompilowany do WebAssembly](https://www.npmjs.com/package/7z-wasm) (`lib/`),
uruchamiany w Web Workerze. Archiwa wejściowe są montowane przez WORKERFS (bez kopiowania do pamięci).

Test lokalny: `python -m http.server` w tym folderze albo na Windows `Uruchom test.cmd`, potem http://localhost:8765/.

Publikacja: workflow `.github/workflows/strona.yml` wysyła ten folder na GitHub Pages → https://jkusa87-art.github.io/Paker/

## Licencje
Paker Web – GNU GPL v3 z dodatkowym zezwoleniem na użycie 7-Zip/unRAR (patrz `NOTICE.md` w głównym katalogu). 7-Zip – GNU LGPL + ograniczenie unRAR (`lib/License.txt`, `lib/unRarLicense.txt`).
