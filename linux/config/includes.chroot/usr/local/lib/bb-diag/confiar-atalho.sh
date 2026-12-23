#!/bin/sh
# Marca somente o atalho do BB Diag na área de trabalho como confiável no XFCE.
set -eu

desktop="${XDG_DESKTOP_DIR:-}"
if [ -z "$desktop" ] && command -v xdg-user-dir >/dev/null 2>&1; then
    desktop="$(xdg-user-dir DESKTOP)"
fi
[ -n "$desktop" ] || desktop="$HOME/Desktop"

atalho="$desktop/bb-diag.desktop"
# Só aceita arquivo regular (nunca link simbólico) para não confiar em outro destino.
[ -f "$atalho" ] && [ ! -L "$atalho" ] || exit 0
command -v gio >/dev/null 2>&1 || exit 0

soma="$(sha256sum "$atalho" | awk '{print $1}')"
gio set -t string "$atalho" metadata::xfce-exe-checksum "$soma"
