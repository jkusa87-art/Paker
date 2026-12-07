# Paker na Maca, iPhone'a i iPada

🇬🇧 [English version](macos-ios.en.md)

> **Wersje testowe.** Paker dla macOS i iOS nie jest jeszcze podpisany certyfikatem Apple
> (wymaga to płatnego konta Apple Developer), dlatego instalacja ma kilka dodatkowych kroków.
> Uwagi i błędy zgłaszaj w [Issues](../../../issues).

## 🍏 macOS (12 Monterey lub nowszy)

1. Pobierz plik `.dmg` z najnowszego wydania:
   - **Paker-macOS-AppleSilicon.dmg** – Maki z procesorem Apple (M1, M2, M3, M4…),
   - **Paker-macOS-Intel.dmg** – starsze Maki z procesorem Intel.

   Nie wiesz, który? Menu  → **Ten Mac** → wiersz **Układ** (Chip) albo **Procesor**.
2. Otwórz `.dmg` i przeciągnij **Paker** do folderu **Aplikacje**.
3. **Pierwsze uruchomienie:** macOS zablokuje program („nie można zweryfikować dewelopera”). Kliknij **Gotowe**,
   otwórz **Ustawienia systemowe → Prywatność i ochrona**, przewiń w dół i kliknij **Otwórz mimo to** przy Pakerze.
   (Na macOS 14 i starszych wystarczy kliknąć Pakera prawym przyciskiem → **Otwórz** → **Otwórz**.)

   Zamiast tego możesz w Terminalu wpisać:
   ```
   xattr -dr com.apple.quarantine /Applications/Paker.app
   ```
4. Archiwa otworzysz podwójnym kliknięciem albo prawym przyciskiem → **Otwórz za pomocą → Paker**.
   Żeby Paker był domyślny: zaznacz archiwum → **Plik → Pokaż informacje** → „Otwórz za pomocą” → Paker → **Zmień wszystkie…**.
   Pliki do spakowania możesz też upuścić na ikonę Pakera w Docku.

Wersja na Maca ma te same funkcje co wersja na Linuksa: przeglądanie, wypakowywanie, pakowanie (ZIP z hasłem, 7z, TAR…).
**„Wyślij przez Paker” (przesyłanie z/do telefonu) pojawi się na Macu w kolejnej wersji.**

## 📱 iPhone i iPad (iOS / iPadOS 15 lub nowszy)

Bez konta Apple Developer aplikacji nie ma w App Store. Plik **Paker-iOS.ipa** instaluje się samodzielnie programem,
który podpisuje go **Twoim własnym (darmowym) Apple ID**:

### Sideloadly (Windows lub Mac)

1. Zainstaluj [Sideloadly](https://sideloadly.io) i (na Windows) iTunes ze strony Apple – nie ze Sklepu Microsoft.
2. Podłącz iPhone'a kablem, odblokuj go i zatwierdź „Ufaj temu komputerowi”.
3. Przeciągnij **Paker-iOS.ipa** do Sideloadly, wpisz swój Apple ID i kliknij **Start**.
4. Na iPhonie: **Ustawienia → Ogólne → VPN i urządzenia zarządzane** → Twój Apple ID → **Ufaj**.
5. iOS 16 i nowszy: **Ustawienia → Prywatność i ochrona → Tryb dewelopera → Włącz** (telefon się zrestartuje).

**Ważne:** przy darmowym Apple ID aplikacja działa **7 dni** – potem trzeba ją ponownie wgrać Sideloadly (dane zostają).
Wygodniej jest z [AltStore](https://altstore.io), który sam odnawia podpis, gdy telefon i komputer są w tej samej sieci.

### Co potrafi Paker na iPhonie

- otwiera ZIP, RAR (także RAR5 i z hasłem), 7z, TAR, GZ, BZ2, XZ, ZST – z aplikacji Pliki, Poczty, Safari („Udostępnij” → Paker),
- podgląd plików z archiwum, wypakowywanie do **Pliki → Na moim iPhonie → Paker**,
- pakowanie do ZIP (także z hasłem AES-256), 7z i TAR.GZ,
- [**„Wyślij przez Paker”**](wysylanie.md) – pliki z komputera na iPhone'a i z iPhone'a na komputer.

**Ograniczenie iOS:** Apple bez specjalnej zgody nie pozwala aplikacjom wyszukiwać urządzeń przez rozgłoszenie w sieci,
więc iPhone i komputer mogą się nie widzieć na liście. Wtedy wpisz adres IP pokazany na drugim urządzeniu
(„⌨ Wpisz adres komputera…” na iPhonie albo pole „albo adres urządzenia” w oknie „Odbierz plik z telefonu…” na komputerze).
Przy pierwszym połączeniu iOS zapyta o dostęp do **sieci lokalnej** – wybierz **Zezwól**.
