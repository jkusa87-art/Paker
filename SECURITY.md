# Bezpieczeństwo / Security

Zgłaszaj podatności prywatnie (GitHub Security → Report a vulnerability, jeśli funkcja jest włączona). Jeśli nie ma prywatnego formularza, poproś właściciela o prywatny kanał kontaktu. Nie publikuj szczegółów umożliwiających wykorzystanie podatności ani danych prywatnych w Issues.

Report vulnerabilities privately through GitHub Security → Report a vulnerability if available. Otherwise request a private contact channel from the repository owner.

## Rozpakowywanie / Extraction

- Sprawdzamy ścieżkę docelową względem katalogu, odmawiamy zapisu przez istniejące dowiązania i punkty ponownej analizy w nim oraz chronimy archiwum źródłowe przed przypadkowym nadpisaniem.
- Plik powstaje pod unikatową nazwą tymczasową i zastępuje istniejący dopiero po zakończeniu zapisu i sprawdzeniu anulowania.
- ExtractOptions: domyślnie maksymalnie 1 TiB danych i 1 000 000 wpisów. Limity można dostosować w API; nie obejmują całkowitego czasu CPU ani wczytywania metadanych archiwum. Testy: `dotnet run --project tests/ExtractionSafety/ExtractionSafety.csproj -c Release`.
- Kontrola ścieżek nie gwarantuje izolacji przed innym lokalnym procesem z uprawnieniami do modyfikacji folderu docelowego w czasie rozpakowywania. Nie rozpakowuj niezaufanych plików do uprzywilejowanych katalogów ani z uprawnieniami administratora bez potrzeby.
