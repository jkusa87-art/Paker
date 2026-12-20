# Paker Assistant – pilotaż .NET (20.12.2026)

Pierwszy tekstowy adapter C#/.NET 8 dla archiwizatora Windows. Rdzeń `PakerCore/AssistantController.cs` jest niezależny od WinForms i od operacji na plikach. Kontrakt celowo zawężony do poleceń bez parametrów: rejestr identyfikatorów, lokalne aliasy, tryb, ryzyko, autoryzacja, plan z rewizją, 60 s ważności i jednokrotne zużycie. Nie jest pełną implementacją wszystkich schematów JSON rdzenia JS.

- 14 języków; etykiety, polecenia zgodne z tłumaczeniami aplikacji i podstawowe teksty panelu. Pomoc, otwarcie archiwum, test integralności i przygotowanie rozpakowania; doradca/przewodnik podają kolejny krok, wykonawca wyłącznie przekazuje wybrane polecenie do istniejącego UI.
- Rozpakowanie wymaga odrębnego potwierdzenia, potem oryginalnego okna wyboru miejsca i polityki konfliktów. Test używa istniejącego silnika, dialogu postępu, hasła i anulowania. Nie deklaruje sukcesu przed wynikiem oryginalnej operacji.
- Bez dostępu do arbitralnych ścieżek, powłoki, usuwania, nadpisywania bez mechanizmu istniejącego UI, kluczy, sieci ani hasła archiwum w asystencie.
- Przycisk w menu głównym obok języka, motywu i ustawień, a także w menu Pomoc. Native dialog respektuje istniejący motyw. Nie dodano STT/TTS; następnym etapem są zweryfikowane lokalne adaptery mowy dla Windows/Android/iOS. Pozostałe platformy nie mają jeszcze panelu.
- Automatyczne testy rdzenia na 14 językach, zmiana trybu/stanu, odwołanie zgody, anulowanie, potwierdzenie, replay, TTL i nieznane polecenia. CI również uruchamia istniejące testy rozpakowywania oraz build Windows i PakerShell.
- Przed wydaniem: ręczny test Windows (DPI, układ paska, 14 języków, motywy, archiwum zaszyfrowane/niepoprawne, anulowanie i konflikty), test mowy na urządzeniu, docelowa izolowana paczka testowa, test aktualizacji. Bez zmiany produkcyjnej wersji, podpisu, identyfikatora oraz kanału aktualizacji.
