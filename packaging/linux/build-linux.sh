#!/usr/bin/env bash
# Buduje wszystkie paczki Pakera dla Linuksa (x86_64):
#   Paker-<wersja>-linux-x64.tar.gz   – wersja przenośna (rozpakuj i uruchom ./paker)
#   Paker-<wersja>-x86_64.AppImage    – jeden plik, działa na każdej dystrybucji i na SteamOS
#   paker_<wersja>_amd64.deb          – Ubuntu, Debian, Mint, Pop!_OS
#   paker-<wersja>-1.x86_64.rpm       – Fedora, openSUSE
#   (Flatpak budowany jest osobno: packaging/linux/flatpak/build-flatpak.sh)
#
# Użycie:  packaging/linux/build-linux.sh [wersja]      (domyślnie wersja z PakerLinux.csproj)
# Wymaga:  .NET 8 SDK, dpkg-deb, rpmbuild (pakiet „rpm”), curl (do pobrania appimagetool).
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
PKG="$ROOT/packaging/linux"
VERSION="${1:-$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$ROOT/PakerLinux/PakerLinux.csproj" | head -1)}"
OUT="$ROOT/dist-linux"
APPID="io.github.jkusa87_art.Paker"
REPO="${GITHUB_REPOSITORY:-jkusa87-art/Paker}"
echo "== Paker $VERSION dla Linuksa =="

rm -rf "$OUT" && mkdir -p "$OUT"
PUB="$OUT/publish"

# 1) program (samodzielny – nie wymaga zainstalowanego .NET)
dotnet publish "$ROOT/PakerLinux/PakerLinux.csproj" -c Release -r linux-x64 --self-contained true \
  -p:Version="$VERSION" -p:UpdateRepo="$REPO" -p:PublishSingleFile=false -p:DebugType=none -o "$PUB"
rm -f "$PUB"/*.pdb

# Wspólny układ plików zgodny z FHS: /usr/lib/paker/* + /usr/bin/paker + /usr/share/...
make_root() {   # $1 = katalog docelowy (np. AppDir albo korzeń paczki), $2 = prefiks (/usr)
  local R="$1" P="$2"
  mkdir -p "$R$P/lib/paker" "$R$P/bin" "$R$P/share/applications" "$R$P/share/metainfo"
  cp -r "$PUB"/. "$R$P/lib/paker/"
  ln -sf "../lib/paker/paker" "$R$P/bin/paker"
  cp "$PKG/$APPID.desktop" "$R$P/share/applications/"
  sed "s/<release version=\"[^\"]*\"/<release version=\"$VERSION\"/" "$PKG/$APPID.metainfo.xml" > "$R$P/share/metainfo/$APPID.metainfo.xml"
  for d in "$PKG"/icons/*x*; do
    s="$(basename "$d")"; mkdir -p "$R$P/share/icons/hicolor/$s/apps"
    cp "$d/$APPID.png" "$R$P/share/icons/hicolor/$s/apps/"
  done
  mkdir -p "$R$P/share/icons/hicolor/scalable/apps" && cp "$PKG/icons/$APPID.svg" "$R$P/share/icons/hicolor/scalable/apps/"
  mkdir -p "$R$P/share/doc/paker" && cp "$ROOT/LICENSE.txt" "$ROOT/THIRD-PARTY-NOTICES.txt" "$ROOT/README.md" "$R$P/share/doc/paker/"
}

# 2) tar.gz – wersja przenośna
T="$OUT/Paker"
mkdir -p "$T"
cp -r "$PUB"/. "$T/"
cp "$ROOT/LICENSE.txt" "$ROOT/THIRD-PARTY-NOTICES.txt" "$ROOT/README.md" "$T/"
cp "$PKG/install-user.sh" "$T/zainstaluj.sh"; chmod +x "$T/zainstaluj.sh"
tar -C "$OUT" -czf "$OUT/Paker-$VERSION-linux-x64.tar.gz" Paker
rm -rf "$T"

# 3) .deb
D="$OUT/deb"
make_root "$D" /usr
mkdir -p "$D/DEBIAN"
SIZE=$(du -sk "$D/usr" | cut -f1)
cat > "$D/DEBIAN/control" <<EOF
Package: paker
Version: $VERSION
Section: utils
Priority: optional
Architecture: amd64
Maintainer: Jacek Kusa <j.kusa87@gmail.com>
Installed-Size: $SIZE
Depends: libc6, libgcc-s1, libstdc++6, zlib1g, libicu76 | libicu75 | libicu74 | libicu73 | libicu72 | libicu71 | libicu70 | libicu67 | libicu66, libfontconfig1, libx11-6, libice6, libsm6
Recommends: xdg-utils
Homepage: https://github.com/$REPO
Description: Free ZIP, RAR and 7z archiver – no ads, no trial
 Paker extracts ZIP, RAR (RAR5, multi-part), 7z, TAR, GZ, BZ2, XZ, ZST, LZ, ARJ
 and ZIPX, and creates ZIP (with AES-256 password), 7z, TAR, TAR.GZ, TAR.BZ2 and GZ.
 Right-click menu commands for Nautilus, Nemo, Dolphin and Caja. 14 languages.
EOF
cat > "$D/DEBIAN/postinst" <<'EOF'
#!/bin/sh
set -e
command -v update-desktop-database >/dev/null && update-desktop-database -q /usr/share/applications || true
command -v update-mime-database >/dev/null && update-mime-database /usr/share/mime || true
command -v gtk-update-icon-cache >/dev/null && gtk-update-icon-cache -q -t /usr/share/icons/hicolor || true
exit 0
EOF
cp "$D/DEBIAN/postinst" "$D/DEBIAN/postrm"
chmod 755 "$D/DEBIAN/postinst" "$D/DEBIAN/postrm"
find "$D/usr" -type d -exec chmod 755 {} +
dpkg-deb --root-owner-group --build "$D" "$OUT/paker_${VERSION}_amd64.deb"
rm -rf "$D"

# 4) .rpm
if command -v rpmbuild >/dev/null; then
  RB="$OUT/rpmbuild"; mkdir -p "$RB"/{BUILD,RPMS,SOURCES,SPECS,SRPMS,BUILDROOT}
  STAGE="$OUT/rpmroot"; make_root "$STAGE" /usr
  cat > "$RB/SPECS/paker.spec" <<EOF
Name:           paker
Version:        $VERSION
Release:        1
Summary:        Free ZIP, RAR and 7z archiver – no ads, no trial
License:        MIT
URL:            https://github.com/$REPO
BuildArch:      x86_64
AutoReqProv:    no
Requires:       glibc, libgcc, libstdc++, zlib, libicu, fontconfig, libX11, libICE, libSM

%description
Paker extracts ZIP, RAR (RAR5, multi-part), 7z, TAR, GZ, BZ2, XZ, ZST, LZ, ARJ
and ZIPX, and creates ZIP (with AES-256 password), 7z, TAR, TAR.GZ, TAR.BZ2 and GZ.

%define __strip /bin/true
%define debug_package %{nil}
%define _build_id_links none

%install
mkdir -p %{buildroot}
cp -a $STAGE/. %{buildroot}/

%post
update-desktop-database -q /usr/share/applications >/dev/null 2>&1 || :
gtk-update-icon-cache -q -t /usr/share/icons/hicolor >/dev/null 2>&1 || :

%postun
update-desktop-database -q /usr/share/applications >/dev/null 2>&1 || :

%files
/usr/lib/paker
/usr/bin/paker
/usr/share/applications/$APPID.desktop
/usr/share/metainfo/$APPID.metainfo.xml
/usr/share/icons/hicolor/*/apps/$APPID.*
/usr/share/doc/paker
EOF
  rpmbuild --define "_topdir $RB" -bb "$RB/SPECS/paker.spec" >/dev/null
  cp "$RB"/RPMS/x86_64/paker-"$VERSION"-1.x86_64.rpm "$OUT/"
  rm -rf "$RB" "$STAGE"
else
  echo "!! brak rpmbuild – pomijam .rpm (sudo apt install rpm)"
fi

# 5) AppImage (pobiera appimagetool z GitHuba; pomiń: SKIP_APPIMAGE=1)
if [ "${SKIP_APPIMAGE:-0}" != "1" ]; then
A="$OUT/Paker.AppDir"
make_root "$A" /usr
cp "$PKG/$APPID.desktop" "$A/"
cp "$PKG/icons/256x256/$APPID.png" "$A/$APPID.png"
cp "$PKG/icons/256x256/$APPID.png" "$A/.DirIcon"
cat > "$A/AppRun" <<'EOF'
#!/bin/sh
HERE="$(dirname "$(readlink -f "$0")")"
export XDG_DATA_DIRS="$HERE/usr/share:${XDG_DATA_DIRS:-/usr/local/share:/usr/share}"
exec "$HERE/usr/lib/paker/paker" "$@"
EOF
chmod +x "$A/AppRun"
TOOL="$OUT/appimagetool"
curl -fsSL -o "$TOOL" "https://github.com/AppImage/appimagetool/releases/download/continuous/appimagetool-x86_64.AppImage"
chmod +x "$TOOL"
ARCH=x86_64 APPIMAGE_EXTRACT_AND_RUN=1 "$TOOL" --no-appstream "$A" "$OUT/Paker-$VERSION-x86_64.AppImage" >/dev/null
rm -rf "$A" "$TOOL"
fi
rm -rf "$PUB"

echo "== gotowe =="
ls -la "$OUT"
( cd "$OUT" && sha256sum * > SHA256SUMS.txt )
