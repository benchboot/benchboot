#!/usr/bin/env bash
# Gera os PNGs do menu de boot e da tela de carregamento a partir dos SVGs desta pasta.
#   sudo apt install librsvg2-bin
#   ./linux/marca/gerar-imagens.sh
set -euo pipefail

aqui="$(cd "$(dirname "$0")" && pwd)"
menu="$aqui/../config/includes.binary"
tela="$aqui/../config/includes.chroot/usr/share/plymouth/themes/benchboot"

rsvg-convert "$aqui/boot-grub.svg" -o "$menu/boot/grub/splash.png"
rsvg-convert "$aqui/boot-isolinux.svg" -o "$menu/isolinux/splash.png"
rsvg-convert "$aqui/carregando-logo.svg" -o "$tela/logo.png"
rsvg-convert "$aqui/carregando-trilho.svg" -o "$tela/trilho.png"
rsvg-convert "$aqui/carregando-ponto.svg" -o "$tela/ponto.png"
