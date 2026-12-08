# Code signing policy / Zasady podpisywania kodu

## English

### Status

Paker is preparing to apply to the [SignPath Foundation](https://signpath.org) free code signing program for
open source software. **Until the application is approved, Windows release files are not code-signed.**
The Microsoft Store version is signed by Microsoft.

Once the application is approved, Windows release files will use:

> Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org)

### What will be signed

Only files built from the source code in this repository:

- `Paker-Windows.exe` (installer) and the Windows executables inside it and inside the portable version,
- `PakerShell.dll` (Explorer right-click menu extension).

Third-party libraries (e.g. SharpCompress, Avalonia – MIT license) are not presented as Paker's own code.

### How release files are built

- All release files are built automatically by **GitHub Actions** (`.github/workflows/wydanie.yml`) from a tagged
  commit (`v*`) of the public repository [jkusa87-art/Paker](https://github.com/jkusa87-art/Paker).
- No file is built or modified by hand on a private computer.
- Every signing request is approved manually by an approver (see below).

### Team roles

| Role | Who |
|---|---|
| Committers and reviewers | [Jacek Kusa (@jkusa87-art)](https://github.com/jkusa87-art) |
| Approvers | [Jacek Kusa (@jkusa87-art)](https://github.com/jkusa87-art) |

Changes from outside contributors are accepted only through pull requests reviewed by a reviewer.
All team members use multi-factor authentication on GitHub (and on SignPath once approved).

### Privacy policy

See [PRIVACY.md](PRIVACY.md). In short: Paker does not collect any personal data. This program will not transfer any
information to other networked systems unless specifically requested by the user or the person installing or
operating it (update check, sending a file to another device on the local network).

---

## Polski

### Stan

Paker przygotowuje wniosek do darmowego programu podpisywania kodu [SignPath Foundation](https://signpath.org)
dla projektów open source. **Do czasu przyjęcia wniosku pliki wydań dla Windows nie są podpisane cyfrowo.**
Wersję ze Sklepu Microsoft podpisuje Microsoft.

Po przyjęciu wniosku pliki dla Windows będą podpisywane z adnotacją:

> Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org)

### Co będzie podpisywane

Wyłącznie pliki zbudowane z kodu w tym repozytorium:

- `Paker-Windows.exe` (instalator) oraz pliki wykonywalne Windows w nim i w wersji przenośnej,
- `PakerShell.dll` (rozszerzenie menu pod prawym przyciskiem myszy w Eksploratorze).

Biblioteki zewnętrzne (np. SharpCompress, Avalonia – licencja MIT) nie są przedstawiane jako kod Pakera.

### Jak powstają pliki wydań

- Wszystkie pliki wydań budują się automatycznie w **GitHub Actions** (`.github/workflows/wydanie.yml`) z otagowanego
  commita (`v*`) publicznego repozytorium [jkusa87-art/Paker](https://github.com/jkusa87-art/Paker).
- Żaden plik nie jest budowany ani zmieniany ręcznie na prywatnym komputerze.
- Każde podpisanie zatwierdza ręcznie osoba zatwierdzająca (niżej).

### Role w projekcie

| Rola | Kto |
|---|---|
| Autorzy i recenzenci zmian | [Jacek Kusa (@jkusa87-art)](https://github.com/jkusa87-art) |
| Zatwierdzający podpisanie | [Jacek Kusa (@jkusa87-art)](https://github.com/jkusa87-art) |

Zmiany od innych osób są przyjmowane tylko przez pull requesty sprawdzone przez recenzenta.
Wszyscy członkowie zespołu używają logowania dwuetapowego (MFA) na GitHubie (i w SignPath po przyjęciu wniosku).

### Polityka prywatności

Zobacz [PRIVACY.md](PRIVACY.md). W skrócie: Paker nie zbiera żadnych danych osobowych i nie przesyła żadnych
informacji do innych systemów w sieci, chyba że wyraźnie zażąda tego użytkownik (sprawdzenie aktualizacji,
wysłanie pliku na inne urządzenie w sieci lokalnej).
