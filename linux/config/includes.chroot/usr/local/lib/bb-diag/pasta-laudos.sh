# shellcheck shell=bash
# Escolha da pasta dos laudos: sempre num disco USB, nunca nos discos internos do equipamento.
# Sem disco USB gravável, os laudos ficam na memória e o menu avisa.

LAUDOS_MEMORIA="${LAUDOS_MEMORIA:-/tmp/Laudos}"
# Ao iniciar por um pendrive Ventoy, a partição de dados fica ocupada pela ISO em uso e só pode ser
# montada por este dispositivo, que o Ventoy cria (1.1.18 ou mais novo).
LAUDOS_VENTOY="${LAUDOS_VENTOY:-/dev/mapper/VentoyPart}"

# Verdadeiro quando o dispositivo fica num disco USB. Sobe até o disco, passando pelo device-mapper.
laudos_em_usb() { lsblk -nrso TYPE,TRAN "$1" 2>/dev/null | grep -qx 'disk usb'; }

# Partições onde os laudos podem ficar, uma por linha. A do pendrive que iniciou o PC vem primeiro.
# A VTOYEFI, de boot do Ventoy, fica de fora: é pequena e o Windows não a mostra.
laudos_particoes() {
  [[ ! -b "$LAUDOS_VENTOY" ]] || echo "$LAUDOS_VENTOY"
  lsblk -nrpo NAME,TYPE,FSTYPE,LABEL 2>/dev/null \
    | awk '$2 == "part" && $3 ~ /^(exfat|vfat|ntfs)$/ && $4 != "VTOYEFI" {print $1}'
}

# Mostra a pasta Laudos do primeiro disco USB gravável, montando a partição se preciso.
# Retorna 1 quando não há onde gravar.
laudos_no_usb() {
  local dispositivo ponto
  while read -r dispositivo; do
    laudos_em_usb "$dispositivo" || continue
    ponto=$(findmnt -nro TARGET "$dispositivo" 2>/dev/null | head -1)
    ponto=$(printf '%b' "$ponto")   # o findmnt escreve espaço como \x20
    if [[ -z "$ponto" ]]; then
      ponto="/mnt/benchboot-${dispositivo##*/}"
      mkdir -p "$ponto"
      mount "$dispositivo" "$ponto" 2>/dev/null || { rmdir "$ponto" 2>/dev/null; continue; }
    fi
    if mkdir -p "$ponto/Laudos" 2>/dev/null && touch "$ponto/Laudos/.benchboot-teste" 2>/dev/null; then
      rm -f "$ponto/Laudos/.benchboot-teste"
      echo "$ponto/Laudos"
      return 0
    fi
  done < <(laudos_particoes)
  return 1
}

# Define LAUDOS. Chamada a cada volta do menu: se os laudos estão na memória e aparece um disco
# USB, copia para ele o que já foi feito.
laudos_atualizar() {
  local usb arquivo
  [[ -z "${LAUDOS:-}" || "$LAUDOS" == "$LAUDOS_MEMORIA" ]] || return 0
  LAUDOS="$LAUDOS_MEMORIA"
  mkdir -p "$LAUDOS"
  usb=$(laudos_no_usb) || return 0
  # Os arquivos ocultos ficam: são o registro de um teste que ainda roda, não um laudo.
  for arquivo in "$LAUDOS_MEMORIA"/*; do
    [[ ! -e "$arquivo" ]] || cp -r "$arquivo" "$usb/" || return 0
  done
  if sync -f "$usb"; then LAUDOS="$usb"; fi
}

laudos_na_memoria() { [[ "$LAUDOS" == "$LAUDOS_MEMORIA" ]]; }

laudos_aviso() {
  laudos_na_memoria || return 0
  echo "${NEGRITO:-}${VERMELHO:-}ATENÇÃO: OS LAUDOS SERÃO PERDIDOS AO DESLIGAR O PC.${FIM:-}"
  echo "${VERMELHO:-}Nenhum disco USB gravável foi encontrado, e eles estão só na memória.${FIM:-}"
  echo "${VERMELHO:-}Conecte um pendrive exFAT, FAT32 ou NTFS e tecle Enter para copiar os laudos.${FIM:-}"
  echo
}

# Verdadeiro quando dá para sair sem perder laudos, ou quando o técnico confirma a perda.
laudos_pode_sair() {
  local resposta
  laudos_na_memoria && [[ -n "$(ls -A "$LAUDOS")" ]] || return 0
  read -rp "Há laudos só na memória. Eles se perdem ao desligar. Sair mesmo assim? [s/N] " resposta
  [[ "${resposta,,}" == s* ]]
}
