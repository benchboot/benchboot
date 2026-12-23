#!/usr/bin/env bash
# Gera a ISO do Linux Live de diagnóstico (BB Diag) com o Debian live-build.
# Rodar como root numa máquina ou VM Debian 13 (trixie) ou Ubuntu 24.04+:
#   sudo apt install live-build
#   sudo ./linux/build.sh
set -euo pipefail

HERE="$(cd "$(dirname "$0")" && pwd)"
WORK="${WORK:-$HERE/build}"
DIST="${DIST:-trixie}"

if [[ $EUID -ne 0 ]]; then echo "Rode como root (sudo)." >&2; exit 1; fi
command -v lb >/dev/null || { echo "Instale o live-build: apt install live-build" >&2; exit 1; }

rm -rf "$WORK"
mkdir -p "$WORK"
cd "$WORK"

lb config \
  --distribution "$DIST" \
  --architectures amd64 \
  --archive-areas "main contrib non-free non-free-firmware" \
  --binary-images iso-hybrid \
  --bootloaders "grub-efi,syslinux" \
  --debian-installer none \
  --iso-application "BB Diag" \
  --iso-publisher "BenchBoot" \
  --iso-volume "BB_DIAG" \
  --image-name "bb-diag" \
  --bootappend-live "boot=live components quiet splash locales=pt_BR.UTF-8 keyboard-layouts=br timezone=America/Porto_Velho username=tecnico hostname=bb-diag" \
  --memtest none

cp -a "$HERE/config/." "$WORK/config/"
chmod +x "$WORK"/config/hooks/normal/*.hook.chroot \
         "$WORK"/config/hooks/normal/*.hook.binary \
         "$WORK"/config/includes.chroot/usr/local/bin/* || true

lb build

mkdir -p "$HERE/../out"
mv -f "$WORK"/bb-diag-amd64.hybrid.iso "$HERE/../out/BB-Diag-Linux.iso"
# Lista de pacotes com versões (oferta de código-fonte da GPL e conferência de vulnerabilidades).
pacotes=("$WORK"/*.packages)
cp -f "${pacotes[0]}" "$HERE/../out/BB-Diag-Linux.packages"
echo "ISO pronta: $(realpath "$HERE/../out/BB-Diag-Linux.iso")"
