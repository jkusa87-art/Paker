# Paker na Maca, iPhone'a i iPada – instalacja krok po kroku

🇬🇧 [English version](macos-ios.en.md)

> **Od 30 grudnia 2026 nie robimy nowych wersji na Maca, iPhone'a i iPada.** Ostatnia to 1.8.36. Najwygodniej otworzyć [Pakera w przeglądarce](https://pakersoft.com/Paker/), bez instalowania.

> **Dlaczego są dodatkowe kroki?** Paker jest darmowy i nie ma (płatnego) konta Apple Developer, więc Apple nie
> „podpisuje” tych wersji. Program jest ten sam co na Windows i Androidzie – system po prostu nie zna wydawcy
> i trzeba mu raz potwierdzić, że chcesz go uruchomić. Problemy zgłaszaj na pakersoft@gmail.com.

---

## 🍏 Mac (macOS 12 Monterey lub nowszy)

### 1. Sprawdź, jaki masz procesor

Kliknij w lewym górnym rogu  → **Ten Mac** (albo **Informacje o tym Macu**).

| Widzisz… | Pobierz |
|---|---|
| **Układ:** Apple M1 / M2 / M3 / M4 … | **[Paker-macOS-AppleSilicon.dmg](../../../releases/download/v1.8.36/Paker-macOS-AppleSilicon.dmg)** |
| **Procesor:** … Intel … | **[Paker-macOS-Intel.dmg](../../../releases/download/v1.8.36/Paker-macOS-Intel.dmg)** |

### 2. Zainstaluj

1. Otwórz pobrany plik `.dmg` (w folderze **Pobrane**).
2. W okienku, które się pojawi, **przeciągnij ikonę Paker na folder Aplikacje**.
3. Zamknij okienko i wysuń dysk „Paker” (ikona wysuwania w Finderze).

### 3. Pierwsze uruchomienie (tylko raz)

1. Otwórz **Launchpad** albo folder **Aplikacje** i kliknij **Paker**.
   Pojawi się komunikat, że *„nie można zweryfikować Pakera”* albo że *„Apple nie może sprawdzić, czy nie zawiera złośliwego oprogramowania”*.
   Kliknij **Gotowe** (albo **OK**) – **nie** „Przenieś do Kosza”.
2. Otwórz **Ustawienia systemowe → Prywatność i ochrona**.
3. Przewiń na sam dół do sekcji **Ochrona**. Jest tam napis *„Paker został zablokowany…”* – kliknij **Otwórz mimo to**.
4. Potwierdź hasłem do Maca (albo Touch ID) i jeszcze raz kliknij **Otwórz**.

Od teraz Paker uruchamia się normalnie.

> **macOS 14 Sonoma i starsze:** wystarczy w folderze Aplikacje kliknąć Pakera **prawym przyciskiem** (albo z klawiszem Control)
> → **Otwórz** → **Otwórz**.

#### Jeśli macOS pisze, że Paker jest „uszkodzony” albo przycisku „Otwórz mimo to” nie ma

Otwórz **Terminal** (Launchpad → Inne → Terminal), wklej poniższą linię i naciśnij Enter:

```
xattr -dr com.apple.quarantine /Applications/Paker.app
```

Potem uruchom Pakera zwyczajnie. (To polecenie zdejmuje tylko znacznik „pobrane z internetu” z tego jednego programu.)

### 4. Jak używać

- **Otwieranie archiwum:** kliknij dwa razy plik ZIP/RAR/7z… albo prawym przyciskiem → **Otwórz za pomocą → Paker**.
- **Paker jako domyślny:** zaznacz dowolne archiwum → **Plik → Pokaż informacje** → sekcja **Otwórz za pomocą** → wybierz **Paker**
  → **Zmień wszystkie…** → **Kontynuuj**. Powtórz dla każdego typu (ZIP, RAR, 7z), jeśli chcesz.
- **Pakowanie:** przeciągnij pliki lub foldery na okno Pakera albo na jego ikonę w Docku.
- **Aktualizacja:** pobierz nowy `.dmg` i przeciągnij Pakera do Aplikacji jeszcze raz (**Zastąp**). Krok 3 może być potrzebny ponownie.
- **Odinstalowanie:** przeciągnij Pakera z Aplikacji do Kosza.

Na Macu działa przeglądanie, wypakowywanie, testowanie i pakowanie (ZIP także z hasłem, 7z, TAR…).
**„Wyślij przez Paker” (przesyłanie z telefonem) pojawi się na Macu w kolejnej wersji.**

---

## 📱 iPhone i iPad (iOS / iPadOS 15 lub nowszy)

Paker na iPhone'a nie jest w App Store. Plik **[Paker-iOS.ipa](../../../releases/download/v1.8.36/Paker-iOS.ipa)**
wgrywasz sam programem **Sideloadly**, który podpisuje go **Twoim Apple ID** (wystarczy zwykłe, darmowe konto Apple).

**Potrzebujesz:** komputera z Windows albo Maca, kabla USB do iPhone'a i swojego Apple ID (e-mail i hasło).

### 1. Przygotuj komputer (jednorazowo)

**Windows:**
1. Zainstaluj **iTunes** i **iCloud** ze strony Apple – wersje **ze strony Apple, nie z Microsoft Store**
   (Sideloadly podaje linki na swojej stronie, w sekcji pobierania).
2. Pobierz i zainstaluj **Sideloadly** ze strony **[sideloadly.io](https://sideloadly.io)**.

**Mac:** pobierz i zainstaluj **Sideloadly** ze strony **[sideloadly.io](https://sideloadly.io)** (iTunes nie jest potrzebny).

### 2. Wgraj Pakera

1. Pobierz **[Paker-iOS.ipa](../../../releases/download/v1.8.36/Paker-iOS.ipa)** na komputer.
2. Podłącz iPhone'a kablem, **odblokuj go** i na pytanie *„Ufać temu komputerowi?”* stuknij **Ufaj** i wpisz kod telefonu.
3. Uruchom **Sideloadly**. W polu **iDevice** powinien pojawić się Twój iPhone.
4. **Przeciągnij plik `Paker-iOS.ipa`** na duże pole z ikoną IPA (albo kliknij je i wskaż plik).
5. W polu **Apple account** wpisz swój Apple ID (e-mail) i kliknij **Start**.
6. Wpisz hasło do Apple ID, a jeśli przyjdzie kod weryfikacyjny na telefon – przepisz go.
7. Poczekaj na komunikat **Done** na dole okna.

### 3. Zezwól na uruchomienie na iPhonie (jednorazowo)

1. **Tryb dewelopera** (iOS 16 i nowszy): **Ustawienia → Prywatność i ochrona → Tryb dewelopera** → włącz →
   **Uruchom ponownie**. Po restarcie odblokuj telefon i potwierdź **Włącz**.
   *(Ta opcja pojawia się dopiero po wgraniu pierwszej aplikacji, czyli po kroku 2.)*
2. **Zaufaj sobie jako wydawcy:** **Ustawienia → Ogólne → VPN i urządzenia zarządzane** → w sekcji **Aplikacja dewelopera**
   stuknij swój Apple ID → **Ufaj „…”** → **Ufaj**.
3. Gotowe – uruchom **Paker** z ekranu głównego.

### 4. Ważne: odnawianie co 7 dni

Przy darmowym Apple ID Apple pozwala na aplikację tylko przez **7 dni**. Potem Paker przestanie się uruchamiać –
wtedy **powtórz krok 2** (podłącz telefon, przeciągnij ten sam plik, Start). **Twoje pliki w Pakerze zostają.**

Sideloadly może robić to samo: zaznacz w nim **Automatically refresh** (komputer musi być włączony, a telefon w tej samej sieci Wi-Fi).
Darmowe konto pozwala mieć tak wgrane najwyżej 3 aplikacje naraz.

Aktualizacja do nowej wersji Pakera wygląda tak samo – wgrywasz nowszy plik `.ipa`.

### 5. Jak używać

- **Otwieranie archiwum:** w aplikacji **Pliki**, Poczcie lub Safari stuknij archiwum → przycisk **Udostępnij** → **Paker**
  (albo w Pakerze: **📂 Otwórz archiwum**).
- **Wypakowane i odebrane pliki** są w aplikacji **Pliki → Na moim iPhonie → Paker** (przycisk **📁 Pokaż pliki Pakera**).
- **Pakowanie:** **🗜️ Spakuj pliki** – ZIP (także z hasłem AES-256), 7z albo TAR.GZ.
- **Przesyłanie z komputerem:** **📥 Odbierz z innego urządzenia** i **📤 Wyślij na inne urządzenie** –
  zobacz [instrukcję „Wyślij przez Paker”](wysylanie.md).

> **Ważne przy przesyłaniu:** przy pierwszym połączeniu iOS zapyta, czy Paker może korzystać z **sieci lokalnej** – stuknij **Zezwól**.
> Apple nie pozwala zwykłym aplikacjom wyszukiwać urządzeń w sieci, więc iPhone i komputer **mogą nie widzieć się na liście**.
> Wtedy wpisz ręcznie adres IP pokazany na drugim urządzeniu:
> na iPhonie **⌨ Wpisz adres komputera…**, a na komputerze pole **„albo adres urządzenia”** w oknie **Odbierz plik z innego urządzenia…**.

---

## ❓ Najczęstsze problemy

| Problem | Rozwiązanie |
|---|---|
| Mac: „Paker jest uszkodzony i nie można go otworzyć” | Polecenie `xattr` z sekcji Mac → krok 3. |
| Mac: brak przycisku „Otwórz mimo to” | Najpierw spróbuj uruchomić Pakera (przycisk pojawia się dopiero po próbie, na ok. godzinę) albo użyj polecenia `xattr`. |
| Mac: pobrałem złą wersję (Intel/Apple) | Program nie uruchomi się albo będzie bardzo wolny – pobierz drugi plik `.dmg` (krok 1). |
| Sideloadly nie widzi iPhone'a | Odblokuj telefon, stuknij **Ufaj**, zmień kabel/port. Na Windows zainstaluj iTunes **ze strony Apple**. |
| Sideloadly: błąd logowania / „Your session has expired” | Sprawdź Apple ID i hasło; jeśli masz włączone dwuetapowe logowanie, wpisz kod z telefonu. |
| iPhone: „Niezaufany deweloper” | Krok 3 → punkt 2 (VPN i urządzenia zarządzane → Ufaj). |
| iPhone: Paker przestał się uruchamiać po tygodniu | Minęło 7 dni – wgraj go ponownie (krok 2). Dane zostają. |
| iPhone: brak opcji „Tryb dewelopera” | Najpierw wgraj Pakera Sideloadly (krok 2), wtedy opcja się pojawi. |
