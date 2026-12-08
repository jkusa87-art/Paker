#!/usr/bin/env bash
# Buduje Pakera dla iPhone'a i iPada jako NIEPODPISANY plik .ipa (bez konta Apple Developer).
# Taki plik instaluje się narzędziem, które podpisuje go własnym Apple ID użytkownika (Sideloadly, AltStore).
# Uruchamiać na macOS z Xcode (GitHub Actions: macos-15).
#   bash packaging/ios/build-ios.sh 1.8.0 [właściciel/repozytorium]
set -euo pipefail
VERSION="${1:-1.0.0}"
REPO="${2:-jkusa87-art/Paker}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
OUT="$ROOT/dist-ios"
rm -rf "$OUT"
mkdir -p "$OUT"

# .NET 8 dla iOS wymaga Xcode 16 – wybieramy najnowsze dostępne Xcode 16.x
ls -d /Applications/Xcode*.app || true
X=$(ls -d /Applications/Xcode_16.[0-9].app 2>/dev/null | sort -V | tail -1 || true)
if [ -n "$X" ]; then sudo xcode-select -s "$X"; fi
xcodebuild -version

# .NET 8 (na maszynie mogą być nowsze wersje)
SDK8=$(dotnet --list-sdks | grep '^8\.' | tail -1 | cut -d' ' -f1)
cd "$ROOT"
dotnet new globaljson --sdk-version "$SDK8" --force
dotnet workload install ios

IFS=. read -r MA MI PA <<< "$VERSION"
CODE=$((MA*10000 + MI*100 + ${PA:-0}))
dotnet build PakerIOS/PakerIOS.csproj -c Release -r ios-arm64 \
  -p:ApplicationDisplayVersion="$VERSION" -p:ApplicationVersion="$CODE" -p:UpdateRepo="$REPO" \
  -p:EnableCodeSigning=false
rm -f global.json

APP=$(find PakerIOS/bin/Release -type d -name 'Paker.app' | head -1)
[ -n "$APP" ] || { echo "Nie znaleziono Paker.app"; exit 1; }
mkdir -p "$OUT/Payload"
cp -R "$APP" "$OUT/Payload/"
(cd "$OUT" && zip -qry "Paker-$VERSION-iOS.ipa" Payload && rm -rf Payload)
ls -la "$OUT"
