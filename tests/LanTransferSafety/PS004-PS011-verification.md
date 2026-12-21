# PS-004 / PS-011 — weryfikacja wydania 1.8.19 (bez danych prywatnych)

Weryfikacja automatyczna jest uzupełnieniem, nie zastępuje testu na fizycznym telefonie z laptopem. Testy nie zmieniają wersji i nie wydają aplikacji.

## Dowody automatyczne

- Istniejący `LAN transfer safety` — realne TCP/SHA-256, błędna integralność i przerwany zapis, odmowa, legacy, wygaśnięcie/replay, QR z pikseli i luminancji, uprawnienie i cykl życia emulowanej kamery, MediaStore.
- `LAN visual and camera evidence` — po prawdziwym transferze przez produkcyjne formularze Windows: dwa motywy × pięć jawnie syntetycznych skal (96/120/144/168/192). Kontrola przedwczesnego kciuka, układu, malowania, nazwy, 100%, przycisków i zapisu. `Form.Scale` nie zmienia DPI monitora; zrzuty PNG zawierają tylko fikcyjny plik po zweryfikowanym transferze.
- 21.12, head `7b52e6c`: test obu źródeł `imagefile:` i `videofile:` niezaliczony (workflow 50910944936). Pierwszy backend dostarczył zniekształconą, niedekodowalną klatkę; drugi zastąpił nieinicjalizowaną scenę jednolitym kolorem. Zachowano diagnostykę w repo i wyniki w historii CI. Następna próba wykorzystuje udokumentowane źródło `virtualscene` z syntetycznym kwadratowym posterem umieszczonym przed domyślną pozycją kamery (tylko zasoby SDK tymczasowego hosta CI; przywracane po teście). Wymagania bez zmian: prawdziwy podgląd Activity, callback, dekodowanie QR i potwierdzenie prawidłowego adresu przed anulowaniem, bez automatycznego połączenia. Nie zastępuje testu fizycznej kamery. Wynik nowej metody zależy od faktycznego CI.
- Android dialogi: rzeczywisty transfer z hostem emulatora w obu kierunkach, plik z normalnego ACTION_SEND w izolowanym APK DEBUG, potwierdzenie oferty oraz rendering obu dialogów przy gęstościach emulatora 160/240/320 i dwóch motywach. Nie jest to fizyczna para Windows↔Android.
- Wynik uznać za pozytywny wyłącznie po zielonym CI dla aktualnego head i obejrzeniu faktycznych zrzutów. Samo dodanie testu nie oznacza, że test przeszedł.

## Fizyczne kryteria odbioru (do wykonania przez Jacka)

Dwa urządzenia z zainstalowanym stabilnym Pakerem 1.8.19, w zaufanej sieci Wi-Fi; mały publiczny lub losowy plik testowy. Nie udostępniać prywatnych adresów ani QR; jeśli potrzeba zrzutu, tylko stan końcowy po transferze.

1. Windows → Android: otworzyć udostępnianie pliku; wybrać na Androidzie „Zeskanuj QR aparatem”. Sprawdzić zgodę, czytelny podgląd, ostrość i wykrycie bez robienia zdjęcia. Nie potwierdzać od razu; upewnić się, że plik nie pobiera się automatycznie. Potwierdzić połączenie i metadane. Oczekiwane: pełny zapis, duży pomarańczowy kciuk, 100%, nazwa i Zamknij na obu urządzeniach. Porównać SHA-256 źródła z celem.
2. Android → Windows: udostępnić ten sam plik; odczytać QR ze zdjęcia w Windows, zaakceptować metadane. Zweryfikować pełny zapis i kciuk po obu stronach. Powtórzyć kierunki kodem ręcznym; osobno odczyt zdjęcia z galerii Androida. Jeśli aparat systemowy oferuje otwarcie linku `paker-transfer`, sprawdzić, czy Paker go obsługuje z potwierdzeniem; brak obsługi niestandardowego URI przez konkretne skanery nie zastępuje testu własnego skanera Pakera.
3. Anulowanie skanera, odmowa zgody aparatu, QR nie-Pakera, wygasły QR, druga sieć, odmowa oferty, przerwany przesył, brak miejsca/zapisu, ponowne użycie jednorazowego QR, starszy klient: brak kciuka potwierdzonego sukcesu; komunikat pasujący do wyniku; brak częściowego pliku i automatycznego otwierania URL. Próby na kontrolowanych plikach tylko w lokalnej sieci.
4. macierz Windows — oba okna: motyw jasny i ciemny; rzeczywiste DPI systemu/monitora 100%, 125%, 150%, 175%, 200%. Sprawdzić czytelny kciuk, kontrast, pełną nazwę (także długą), tekst 100%, Zamknij i Pokaż w folderze, brak nakładania i ucinania. W miarę możliwości przenieść między monitorami o różnym DPI.
5. macierz Android — oba dialogi: jasny i ciemny, domyślna i powiększona gęstość/rozmiar tekstu, pion/poziom. Sprawdzić kciuk, status, pełny tekst 100%, nazwę (długą), Zamknij i dalsze opcje po odbiorze. Na skanerze powtórzyć obrót, małą odległość, umiarkowany odblask i słabsze światło.

Odnotować model/wersję systemu, wersję aplikacji, kierunek, tryb, DPI/motyw, wynik, bez IP/QR/tokenów/prywatnych nazw. Zgłoszenia #17 i #19 pozostają otwarte do potwierdzenia tych kryteriów; nie ma potrzeby wydawać kolejnego pakietu po samym potwierdzeniu testów.
