#!/bin/sh
# Paker (wersja przenośna tar.gz): dodaje Pakera do menu aplikacji i do menu menedżera plików
# – tylko dla bieżącego użytkownika, bez uprawnień administratora.
#   ./zainstaluj.sh            – instaluje (program zostaje w tym folderze)
#   ./zainstaluj.sh --usun     – usuwa skróty i polecenia z menu
set -e
HERE="$(cd "$(dirname "$0")" && pwd)"
if [ "$1" = "--usun" ]; then
  "$HERE/paker" --uninstall-menu || true
  rm -f "${XDG_DATA_HOME:-$HOME/.local/share}/applications/io.github.jkusa87_art.Paker.desktop"
  echo "Usunięto polecenia Pakera z menu."
  exit 0
fi
"$HERE/paker" --install-menu
echo "Gotowe. Paker jest w menu aplikacji, a „Wypakuj tutaj” i „Dodaj do archiwum…” – pod prawym przyciskiem myszy."
echo "Program uruchomisz też poleceniem: $HERE/paker"
