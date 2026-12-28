# shellcheck shell=bash
# Leitura da saúde dos discos, usada pelo bb-diag. Só consulta: nenhum comando daqui grava no
# disco, liga o SMART ou inicia autoteste.

SAUDE_DISCO_JQ="${BASH_SOURCE[0]%/*}/saude-disco.jq"
SYS_BLOCK="${SYS_BLOCK:-/sys/block}"
DISCOS_SEM_RESPOSTA="${DISCOS_SEM_RESPOSTA:-/run/bb-diag/discos-sem-resposta}"
# Segundos de espera por disco. Um HD parado leva uns 15 s para girar.
LIMITE_DISCO="${LIMITE_DISCO:-60}"
LIMITE_DISCO_USB="${LIMITE_DISCO_USB:-30}"

# Discos inteiros, um por linha: "nome transporte". Ficam de fora leitor de cartão vazio,
# disco em RAM e as áreas de boot de eMMC.
discos_listar() {
  lsblk -dbrno NAME,SIZE,TYPE,TRAN 2>/dev/null \
    | awk '$2 > 0 && $3 == "disk" && $1 !~ /^(zram|ram|loop|nbd|fd)/ && $1 !~ /boot[0-9]+$/ {print $1, ($4 == "" ? "-" : $4)}'
}

# Sistema de arquivos de uma partição. Vazio quando o Linux não reconhece nenhum.
# O lsblk responde pelo que o udev anotou no boot; sem essa anotação, o blkid lê a própria partição.
particao_sistema() {
  local sistema
  sistema=$(lsblk -dnro FSTYPE "/dev/$1" 2>/dev/null)
  [[ -n "$sistema" ]] || sistema=$(blkid -p -s TYPE -o value "/dev/$1" 2>/dev/null)
  echo "$sistema"
}

# Discos de onde o BB Diag iniciou, um por linha. Com Ventoy, o sistema roda de um dispositivo
# virtual (/dev/mapper/ventoy) criado sobre o disco, por isso a busca sobe até o disco físico.
discos_do_benchboot() {
  local origem
  {
    findmnt -nro SOURCE /run/live/medium
    findmnt -nro SOURCE /run/live/findiso
    printf '%s\n' /dev/mapper/ventoy /dev/mapper/VentoyPart
  } 2>/dev/null | while read -r origem; do
    lsblk -nrso NAME,TYPE "$origem" 2>/dev/null
  done | awk '$2 == "disk" && !visto[$1]++ {print $1}'
}

# Verdadeiro quando a resposta traz dados de saúde, e não só a identificação do disco.
disco_respondeu() {
  jq -e '.smart_status.passed == false
    or (.ata_smart_attributes.table | length) > 0
    or .nvme_smart_health_information_log != null' >/dev/null 2>&1 <<<"$1"
}

# Marca do disco que não respondeu nesta sessão. O diskseq muda quando o disco é reconectado,
# então religar o disco permite tentar de novo.
disco_marca() { echo "$DISCOS_SEM_RESPOSTA/$1-$(cat "$SYS_BLOCK/$1/diskseq" 2>/dev/null)"; }

# Roda o smartctl por no máximo LIMITE segundos. Uso: disco_smartctl NOME LIMITE OPÇÕES...
# O timeout não serve aqui: preso no kernel, o smartctl não morre nem com KILL, e o timeout
# ficaria esperando por ele. Passado o limite, o processo é abandonado e o disco fica marcado.
disco_smartctl() {
  local nome=$1 fim=$((SECONDS + $2)) saida pid
  shift 2
  saida=$(mktemp) || return 1
  smartctl --json --all "$@" "/dev/$nome" </dev/null >"$saida" 2>/dev/null &
  pid=$!
  while kill -0 "$pid" 2>/dev/null; do
    if (( SECONDS >= fim )); then
      kill -KILL "$pid" 2>/dev/null
      rm -f "$saida"
      mkdir -p "$DISCOS_SEM_RESPOSTA" && : >"$(disco_marca "$nome")"
      return 1
    fi
    sleep 0.1
  done
  cat "$saida"
  rm -f "$saida"
}

# Escreve o JSON do smartctl para o disco.
# Em USB, o modo auto escolhe o comando pelo modelo do adaptador, na tabela do smartctl. Só num
# adaptador fora da tabela vale tentar o modo sat, que é padronizado. Os modos próprios de
# fabricante nunca são forçados: no adaptador errado, podem derrubar o disco.
disco_ler() {
  local nome=$1 transporte=$2 saida
  [[ ! -e "$(disco_marca "$nome")" ]] || return 0
  if [[ "$transporte" != usb ]]; then
    disco_smartctl "$nome" "$LIMITE_DISCO" --log=devstat
    return 0
  fi
  saida=$(disco_smartctl "$nome" "$LIMITE_DISCO_USB" --device=auto) || return 0
  if jq -e 'any(.smartctl.messages[]?; .string | test("Unknown USB bridge"))' >/dev/null 2>&1 <<<"$saida"; then
    saida=$(disco_smartctl "$nome" "$LIMITE_DISCO_USB" --device=sat) || return 0
  fi
  printf '%s\n' "$saida"
}

# Laudo de um disco, em texto.
disco_laudo() {
  local nome=$1 transporte=$2 json modelo bytes
  json=$(disco_ler "$nome" "$transporte")
  jq -e 'type == "object"' >/dev/null 2>&1 <<<"$json" || json='{}'
  modelo=$(lsblk -dno MODEL "/dev/$nome" 2>/dev/null)
  bytes=$(lsblk -dbno SIZE "/dev/$nome" 2>/dev/null)
  jq -r --arg formato laudo --arg disco "/dev/$nome" --arg modelo "$modelo" --arg bytes "$bytes" -f "$SAUDE_DISCO_JQ" <<<"$json"
  if [[ -e "$(disco_marca "$nome")" ]]; then
    echo "  Observação: o disco parou de responder e não será consultado de novo. Para tentar outra vez, reconecte o disco ou reinicie o BB Diag."
  elif [[ "$transporte" == usb ]] && ! disco_respondeu "$json"; then
    echo "  Observação: o pendrive ou adaptador USB não permite ler a saúde. Se for um disco em case, ligue-o direto na placa-mãe."
  fi
}

# Identifica o disco do BenchBoot sem consultar a saúde dele: se o adaptador cair, o sistema
# inteiro para, porque está rodando desse disco.
disco_do_benchboot_laudo() {
  echo "/dev/$1: $(lsblk -dno MODEL,SIZE "/dev/$1" 2>/dev/null | tr -s ' ')"
  echo "  O BB Diag iniciou deste disco. A saúde dele não é lida, para não travar o sistema."
}

# Mostra a entrada na tela, com o resultado em cores, e a acrescenta sem cores ao arquivo.
discos_gravar() {
  tee -a "$1" | sed -e "s/Resultado: BOM$/Resultado: ${VERDE:-}BOM${FIM:-}/" \
    -e "s/Resultado: TROCAR$/Resultado: ${VERMELHO:-}TROCAR${FIM:-}/" \
    -e "s/Resultado: \(ATENÇÃO\|NÃO FOI POSSÍVEL AVALIAR\)$/Resultado: ${AMARELO:-}\1${FIM:-}/"
}

# Laudo de todos os discos, acrescentado a ARQUIVO. Cada disco aparece na tela assim que é lido.
# O andamento sai só na tela. Uso: discos_laudo ARQUIVO
discos_laudo() {
  local arquivo=$1 linha nome transporte benchboot n=0
  local -a discos do_pc=() usb=() de_boot=()
  mapfile -t discos < <(discos_listar)
  benchboot=" $(discos_do_benchboot | tr '\n' ' ')"
  for linha in "${discos[@]}"; do
    read -r nome transporte <<<"$linha"
    if [[ "$transporte" != usb ]]; then do_pc+=("$linha")
    elif [[ "$benchboot" == *" $nome "* ]]; then de_boot+=("$nome")
    else usb+=("$linha"); fi
  done

  discos_grupo() {
    local titulo=$1; shift
    [[ $# -gt 0 ]] || return 0
    printf '%s\n\n' "$titulo" | discos_gravar "$arquivo"
    for linha in "$@"; do
      read -r nome transporte <<<"$linha"
      n=$((n + 1))
      echo "Lendo /dev/$nome ($n de $((${#do_pc[@]} + ${#usb[@]})))..."
      { disco_laudo "$nome" "$transporte"; echo; } | discos_gravar "$arquivo"
    done
  }
  if [[ ${#do_pc[@]} -eq 0 ]]; then
    printf 'Nenhum disco interno encontrado.\n\n' | discos_gravar "$arquivo"
  fi
  discos_grupo "DISCOS DESTE PC" "${do_pc[@]}"
  discos_grupo "OUTROS DISCOS USB" "${usb[@]}"
  if [[ ${#de_boot[@]} -gt 0 ]]; then
    {
      printf 'DISCO DO BENCHBOOT (não faz parte do PC)\n\n'
      for nome in "${de_boot[@]}"; do disco_do_benchboot_laudo "$nome"; echo; done
    } | discos_gravar "$arquivo"
  fi
  echo "O resultado vale para o momento da leitura. Um disco pode falhar sem aviso: mantenha cópia dos dados." \
    | discos_gravar "$arquivo"
}
