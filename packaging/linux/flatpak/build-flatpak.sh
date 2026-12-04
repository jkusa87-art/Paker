#!/usr/bin/env bash
# Buduje plik Paker-<wersja>-x86_64.flatpak (instalacja: flatpak install --user Paker-*.flatpak).
# Wymaga: .NET 8 SDK, flatpak, flatpak-builder oraz dostępu do Flathub (pobiera runtime org.freedesktop.Platform 24.08).
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/../../.." && pwd)"
PKG="$ROOT/packaging/linux"
VERSION="${1:-$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$ROOT/PakerLinux/PakerLinux.csproj" | head -1)}"
OUT="$ROOT/dist-linux"; mkdir -p "$OUT"
SRC="$PKG/build-src"
rm -rf "$SRC" && mkdir -p "$SRC"
dotnet publish "$ROOT/PakerLinux/PakerLinux.csproj" -c Release -r linux-x64 --self-contained true \
  -p:Version="$VERSION" -p:UpdateRepo="${GITHUB_REPOSITORY:-jkusa87-art/Paker}" -p:DebugType=none -o "$SRC/app"
cp "$PKG/io.github.jkusa87_art.Paker.desktop" "$SRC/"
sed "s/<release version=\"[^\"]*\"/<release version=\"$VERSION\"/" "$PKG/io.github.jkusa87_art.Paker.metainfo.xml" > "$SRC/io.github.jkusa87_art.Paker.metainfo.xml"
cp -r "$PKG/icons" "$SRC/"
flatpak remote-add --user --if-not-exists flathub https://dl.flathub.org/repo/flathub.flatpakrepo
flatpak-builder --user --install-deps-from=flathub --force-clean --repo="$OUT/flatpak-repo" "$OUT/flatpak-build" "$PKG/flatpak/io.github.jkusa87_art.Paker.yml"
flatpak build-bundle "$OUT/flatpak-repo" "$OUT/Paker-$VERSION-x86_64.flatpak" io.github.jkusa87_art.Paker --runtime-repo=https://dl.flathub.org/repo/flathub.flatpakrepo
rm -rf "$SRC" "$OUT/flatpak-build" "$OUT/flatpak-repo"
ls -la "$OUT"/*.flatpak
