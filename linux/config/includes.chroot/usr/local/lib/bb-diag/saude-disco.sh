# shellcheck shell=bash
# Leitura da saúde dos discos, usada pelo bb-diag. Só consulta: nenhum comando daqui grava no
# disco, liga o SMART ou inicia autoteste.

SAUDE_DISCO_JQ="${BASH_SOURCE[0]%/*}/saude-disco.jq"
SYS_BLOCK="${SYS_BLOCK:-/sys/block}"

# Discos inteiros, um por linha: "nome transporte". Ficam de fora leitor de cartão vazio,
# disco em RAM e as áreas de boot de eMMC.
discos_listar() {
  lsblk -dbrno NAME,SIZE,TYPE,TRAN 2>/dev/null \
    | awk '$2 > 0 && $3 == "disk" && $1 !~ /^(zram|ram|loop|nbd|fd)/ && $1 !~ /boot[0-9]+$/ {print $1, ($4 == "" ? "-" : $4)}'
}

# Fabricante do adaptador USB (idVendor), achado subindo pelo caminho do dispositivo.
disco_fabricante_usb() {
  local pasta
  pasta=$(readlink -f "$SYS_BLOCK/$1/device" 2>/dev/null) || return 0
  while [[ -n "$pasta" && "$pasta" != / ]]; do
    if [[ -r "$pasta/idVendor" ]]; then cat "$pasta/idVendor"; return 0; fi
    pasta=${pasta%/*}
  done
}

# Modos do smartctl a tentar num disco USB. Os modos próprios de um fabricante enviam comandos
# que outro adaptador pode interpretar de outro jeito, então só entram quando o fabricante é o
# mesmo. O usbcypress fica de fora: o manual do smartctl avisa de risco para os dados.
disco_modos_usb() {
  echo "auto sat sat,12"
  case "$(disco_fabricante_usb "$1")" in
    152d) echo "usbjmicron sntjmicron" ;;
    174c) echo "sntasmedia" ;;
    0bda) echo "sntrealtek" ;;
    067b) echo "usbprolific" ;;
    04fc) echo "usbsunplus" ;;
  esac
}

# Verdadeiro quando a resposta traz dados de saúde, e não só a identificação do disco.
disco_respondeu() {
  jq -e '.smart_status.passed == false
    or (.ata_smart_attributes.table | length) > 0
    or .nvme_smart_health_information_log != null' >/dev/null 2>&1 <<<"$1"
}

# Escreve o JSON do smartctl para o disco. Em USB, tenta os modos até um responder.
disco_ler() {
  local nome=$1 transporte=$2 modo saida primeira=""
  if [[ "$transporte" != usb ]]; then
    timeout 60 smartctl --json --all --log=devstat "/dev/$nome" </dev/null 2>/dev/null
    return 0
  fi
  for modo in $(disco_modos_usb "$nome"); do
    saida=$(timeout 60 smartctl --json --all --device="$modo" "/dev/$nome" </dev/null 2>/dev/null)
    if disco_respondeu "$saida"; then printf '%s\n' "$saida"; return 0; fi
    [[ -n "$primeira" ]] || primeira=$saida
  done
  printf '%s\n' "$primeira"
}

# Laudo de um disco, em texto.
disco_laudo() {
  local nome=$1 transporte=$2 json modelo bytes
  json=$(disco_ler "$nome" "$transporte")
  jq -e 'type == "object"' >/dev/null 2>&1 <<<"$json" || json='{}'
  modelo=$(lsblk -dno MODEL "/dev/$nome" 2>/dev/null)
  bytes=$(lsblk -dbno SIZE "/dev/$nome" 2>/dev/null)
  jq -r --arg formato laudo --arg disco "/dev/$nome" --arg modelo "$modelo" --arg bytes "$bytes" -f "$SAUDE_DISCO_JQ" <<<"$json"
  if [[ "$transporte" == usb ]] && ! disco_respondeu "$json"; then
    echo "  Observação: o pendrive ou adaptador USB não permite ler a saúde. Se for um disco em case, ligue-o direto na placa-mãe."
  fi
}

# Laudo de todos os discos.
discos_laudo() {
  local nome transporte achou=0
  while read -r nome transporte; do
    achou=1
    disco_laudo "$nome" "$transporte"
    echo
  done < <(discos_listar)
  [[ $achou -eq 1 ]] || echo "Nenhum disco encontrado."
  echo "O resultado vale para o momento da leitura. Um disco pode falhar sem aviso: mantenha cópia dos dados."
}
