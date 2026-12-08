#!/usr/bin/env bash
# Buduje Pakera dla macOS: Paker.app dla Apple Silicon (M1…) i dla Intela, spakowane do .dmg i .zip.
# Uruchamiać na macOS (GitHub Actions: macos-latest). Aplikacja jest podpisana tylko „ad-hoc”
# (bez konta Apple Developer) – przy pierwszym uruchomieniu trzeba ją zatwierdzić w Ustawieniach.
#   bash packaging/macos/build-mac.sh 1.8.0 [właściciel/repozytorium]
set -euo pipefail
VERSION="${1:-1.0.0}"
REPO="${2:-jkusa87-art/Paker}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
OUT="$ROOT/dist-mac"
rm -rf "$OUT"
mkdir -p "$OUT"

for RID in osx-arm64 osx-x64; do
  if [ "$RID" = osx-arm64 ]; then ARCH=AppleSilicon; else ARCH=Intel; fi
  PUB="$OUT/pub-$RID"
  dotnet publish "$ROOT/PakerLinux/PakerLinux.csproj" -c Release -r "$RID" -o "$PUB" \
    -p:Version="$VERSION" -p:UpdateRepo="$REPO"

  APP="$OUT/$ARCH/Paker.app"
  mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
  cp -R "$PUB/." "$APP/Contents/MacOS/"
  rm -f "$APP/Contents/MacOS/"*.pdb
  cp "$ROOT/packaging/macos/paker.icns" "$APP/Contents/Resources/"
  sed "s/__VERSION__/$VERSION/g" "$ROOT/packaging/macos/Info.plist" > "$APP/Contents/Info.plist"
  printf 'APPL????' > "$APP/Contents/PkgInfo"
  chmod +x "$APP/Contents/MacOS/paker"

  # podpis ad-hoc: najpierw każdy plik w Contents/MacOS (także .dll i .json – macOS traktuje je jako
  # składniki programu i wymaga podpisu), na końcu program i cała aplikacja
  find "$APP/Contents/MacOS" -type f ! -name 'paker' -exec codesign --force --sign - {} \;
  codesign --force --sign - "$APP/Contents/MacOS/paker"
  codesign --force --sign - "$APP"
  codesign --verify --verbose "$APP"

  ditto -c -k --keepParent "$APP" "$OUT/Paker-$VERSION-macOS-$ARCH.zip"
  STAGE="$OUT/dmg-$ARCH"
  mkdir -p "$STAGE"
  cp -R "$APP" "$STAGE/"
  ln -s /Applications "$STAGE/Applications"
  # hdiutil na maszynach GitHuba bywa „Resource busy” – ponawiamy
  for TRY in 1 2 3 4 5; do
    if hdiutil create -volname "Paker $VERSION" -srcfolder "$STAGE" -ov -format UDZO "$OUT/Paker-$VERSION-macOS-$ARCH.dmg"; then break; fi
    [ "$TRY" = 5 ] && exit 1
    sleep $((TRY * 5))
  done
done
ls -la "$OUT"/*.dmg "$OUT"/*.zip
