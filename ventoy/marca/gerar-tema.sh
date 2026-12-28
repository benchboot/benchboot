#!/usr/bin/env bash
# Gera as imagens e as fontes do tema do Ventoy a partir dos SVGs desta pasta.
#   sudo apt install librsvg2-bin imagemagick grub-common
#   ./ventoy/marca/gerar-tema.sh
set -euo pipefail

aqui="$(cd "$(dirname "$0")" && pwd)"
tema="$aqui/../ventoy/benchboot"
fontes="$aqui/../../app/src/BenchBoot.App/Fontes"
mkdir -p "$tema/icons"
cp "$fontes/OFL-Manrope.txt" "$tema/"

rsvg-convert "$aqui/fundo.svg" -o "$tema/fundo.png"
rsvg-convert "$aqui/logo.svg" -o "$tema/logo.png"

# O Ventoy procura icons/<classe>.png; as classes vtoy* são dele, as outras vêm do ventoy.json.
icone() { rsvg-convert -w 32 -h 32 "$aqui/icones/$1.svg" -o "$tema/icons/$2.png"; }
for nome in bb-live bb-diag windows memoria clonar particoes resgate; do icone "$nome" "$nome"; done
for classe in vtoyiso vtoywim vtoyefi vtoyimg vtoyvhd vtoyvtoy; do icone iso "$classe"; done
icone pasta vtoydir
icone pasta vtoydisk
icone voltar vtoyret
icone ferramenta F5tool

# Item selecionado (faixa âmbar à esquerda), caixa das mensagens e barra de rolagem.
cor() { convert -size "$1" "xc:$2" -define png:color-type=2 "$tema/$3.png"; }
convert -size 12x4 'xc:#24262D' -fill '#FFB020' -draw 'rectangle 0,0 3,3' -define png:color-type=2 "$tema/selecionado_w.png"
cor 4x4 '#24262D' selecionado_c
cor 4x4 '#24262D' selecionado_e
cor 8x8 '#16171B' caixa_c
for lado in n s e w ne nw se sw; do cor 2x2 '#33363F' "caixa_$lado"; done
cor 6x6 '#33363F' rolagem_c

# O GRUB não faz a barra de contagem com menos de 28 px: a faixa fina fica no meio, com o resto transparente.
faixa_fina() { convert -size 4x28 xc:none -fill "$1" -draw 'rectangle 0,12 3,15' "PNG32:$tema/$2.png"; }
faixa_fina '#33363F' barra_c
faixa_fina '#FFB020' contagem_c

# Latim completo; o que faltar (cirílico, chinês) sai na fonte do próprio Ventoy.
faixa=0x20-0x24F,0x2010-0x2027,0x20AC-0x20AC,0x2122-0x2122
grub-mkfont -s 22 -r "$faixa" -n Manrope -o "$tema/manrope-22.pf2" "$fontes/Manrope-SemiBold.ttf"
grub-mkfont -s 14 -r "$faixa" -n Manrope -o "$tema/manrope-14.pf2" "$fontes/Manrope-SemiBold.ttf"
