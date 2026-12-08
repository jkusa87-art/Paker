# Przesyłanie plików między komputerem a telefonem – „Wyślij przez Paker”

🇬🇧 [English version](sending.en.md)

Paker przesyła pliki **między komputerem z Windows a telefonem z Androidem w tej samej sieci Wi-Fi** –
bez kabla, bez internetu, bez konta i bez wysyłania czegokolwiek do chmury. Działa w obie strony.

**Jedna zasada:** kod pokazuje urządzenie, **które wysyła**. Wpisujesz go na urządzeniu, **które odbiera**.

## Czego potrzebujesz

- Pakera **1.8 lub nowszego** na komputerze i na telefonie,
- komputera i telefonu **w tej samej sieci** (podłączonych do tego samego routera Wi-Fi; komputer może być na kablu).

---

## 💻 → 📱 Z komputera na telefon

**1. Na komputerze** kliknij plik prawym przyciskiem myszy i wybierz **„Wyślij przez Paker”**.
Możesz zaznaczyć kilka plików albo folder – Paker najpierw spakuje je do jednego pliku ZIP.
(Ta sama opcja jest w Pakerze: **Plik → Wyślij plik na inne urządzenie…**)

<img src="img/win-menu-wyslij.png" width="420" alt="Menu Eksploratora z pozycją „Wyślij przez Paker”">

**2.** Pojawi się okno z **3-cyfrowym kodem**. Zostaw je otwarte.

<img src="img/win-wyslij-kod.png" width="440" alt="Okno „Wyślij przez Paker” z kodem 628">

**3. Na telefonie** otwórz Pakera i stuknij **„📥 Odbierz z innego urządzenia”**. Wybierz swój komputer z listy.

<img src="img/android-wybierz-komputer.png" width="380" alt="Lista komputerów w Pakerze na telefonie">

**4.** Wpisz kod z ekranu komputera. Po trzeciej cyfrze pobieranie zaczyna się samo.

<img src="img/android-wpisz-kod.png" width="380" alt="Wpisywanie kodu na telefonie">

**5. Gotowe.** Plik jest w folderze **Pobrane / Paker** (`Download/Paker`). Możesz go od razu otworzyć albo udostępnić dalej,
a archiwum – otworzyć w Pakerze. Na komputerze pojawi się „Gotowe! Telefon odebrał plik.”

<img src="img/android-odebrano.png" width="380" alt="Telefon: odebrano Umowa.pdf">
<img src="img/win-wyslij-gotowe.png" width="440" alt="Komputer: Gotowe! Telefon odebrał plik">

---

## 📱 → 💻 Z telefonu na komputer

**1. Na telefonie** otwórz Pakera i stuknij **„📤 Wyślij na inne urządzenie”**, a potem wybierz pliki.
Możesz też w galerii albo menedżerze plików wybrać **Udostępnij → Paker → 💻 Wyślij na inne urządzenie**.
Kilka plików Paker spakuje do jednego ZIP-a.

<img src="img/android-ekran-glowny.png" width="300" alt="Ekran główny Pakera na Androidzie">

**2.** Telefon pokaże **kod**. Nie wyłączaj tego okna (ekran nie zgaśnie sam).

<img src="img/android-wyslij-kod.png" width="380" alt="Telefon pokazuje kod 514">

**3. Na komputerze** otwórz okno odbierania – na jeden z dwóch sposobów:

- w Pakerze: **Plik → Odbierz plik z innego urządzenia…** (Ctrl+Shift+R) – plik trafi do folderu **Pobrane\Paker**,
- albo kliknij prawym przyciskiem **w folderze** (albo w pustym miejscu pulpitu czy otwartego folderu) i wybierz
  **„Odbierz tu przez Paker”** – plik trafi właśnie **do tego folderu**.

<img src="img/win-menu-odbierz.png" width="280" alt="Menu „Odbierz tu przez Paker” na pulpicie">

**4.** Telefon pojawi się na liście sam (gdy jest jeden – od razu jest zaznaczony). Wpisz **kod z telefonu** –
po trzeciej cyfrze pobieranie rusza samo. Przyciskiem **Zmień…** możesz wybrać inny folder.

<img src="img/win-odbierz-okno.png" width="440" alt="Okno „Odbierz plik przez Paker” z telefonem Pixel 9a na liście">

**5. Gotowe.** Przycisk **„Pokaż w folderze”** otworzy folder z odebranym plikiem.
Jeśli plik o tej samej nazwie już istnieje, nowy dostanie numer, np. `Umowa (2).pdf` – nic nie zostanie nadpisane.

---

## 🔒 Bezpieczeństwo

- Plik jest dostępny tylko w **Twojej sieci lokalnej** i tylko wtedy, gdy okno z kodem jest otwarte.
- Kod ma **3 cyfry** i są **łącznie 3 próby** (niezależnie od tego, kto próbuje). Po trzeciej błędnej próbie plik przestaje być dostępny.
- Kod **wygasa po 5 minutach** albo **po pierwszym pobraniu**. Przyciskiem **„Nowy kod”** udostępnisz plik jeszcze raz.
- Nic nie przechodzi przez internet ani serwery – urządzenia łączą się bezpośrednio.
- Plik jest przesyłany w sieci lokalnej **bez szyfrowania**. W domowej sieci to bez znaczenia; w obcej sieci (hotel, kawiarnia)
  dokumenty poufne najpierw spakuj do **ZIP-a z hasłem**.

## ❓ Urządzenia się nie widzą

1. Sprawdź, czy **oba urządzenia są w tej samej sieci**. Sieć „dla gości” i opcja routera „izolacja klientów / AP isolation”
   blokują połączenia między urządzeniami.
2. Wyłącz na chwilę **VPN** na telefonie lub komputerze.
3. Wpisz adres ręcznie: okno wysyłania pokazuje **„Adres do ręcznego wpisania”** (np. `192.168.10.103`).
   Na telefonie wybierz **„⌨ Wpisz adres komputera…”**, na komputerze wpisz go w polu **„albo adres urządzenia”**.
4. **Zapora Windows:** instalator Pakera dodaje regułę zapory (Windows pyta wtedy o zgodę administratora).
   Jeśli jej nie dodano, w oknie wysyłania kliknij **„Telefon nie widzi komputera?”** – Paker zaproponuje jej dodanie.
   Gdy Windows sam zapyta o dostęp do sieci dla Pakera, kliknij **„Zezwól”**.

## 🛠 Szczegóły techniczne

- Wyszukiwanie urządzeń: zapytanie rozgłoszeniowe **UDP, port 47321**.
- Przesyłanie: **TCP, port 47322** (gdy zajęty – dowolny wolny port, pokazany w adresie, np. `192.168.10.103:50123`).
- Własny prosty protokół (bez FTP i bez serwera WWW). Odbiorca potwierdza zapisanie całego pliku;
  jeśli połączenie zerwie się w trakcie, ten sam kod działa dalej i nie zużywa próby.
- Z wiersza poleceń (Windows): `Paker.exe /send plik…` oraz `Paker.exe /receive [folder]`.
