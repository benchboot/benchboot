# shellcheck shell=bash
# Histórico de Uso: lê, de um Windows instalado, os registros que mostram quando ele foi usado.
# Regra: o disco lido nunca é alterado. Sem bloqueio de gravação confirmado, nada é aberto.
# Só esta parte roda como root. Quem interpreta os arquivos é o historico_uso.py, sem privilégios.
# Usa discos_listar, particao_sistema e SYS_BLOCK, de saude-disco.sh.

USO_PASTA_LIB="$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
USO_LOGS=(
  "System.evtx"
  "Security.evtx"
  "Microsoft-Windows-NetworkProfile%4Operational.evtx"
  "Microsoft-Windows-WLAN-AutoConfig%4Operational.evtx"
)
USO_TEMPORARIO="${USO_TEMPORARIO:-/tmp/bb-diag-uso}"
USO_PARCIAL=".parcial"
USO_ABERTOS="${USO_ABERTOS:-/dev/mapper}"
USO_COLMEIAS=(SYSTEM SYSTEM.LOG1 SYSTEM.LOG2 SOFTWARE SOFTWARE.LOG1 SOFTWARE.LOG2)

# Português em sistema em português; inglês em qualquer outro idioma.
uso_t() {
  local idioma="${LC_ALL:-${LANG:-}}"
  if [[ "${idioma,,}" == pt* ]]; then echo "$1"; else echo "$2"; fi
}

# Andamento para a janela. No terminal não há marca, e o texto já diz tudo.
uso_evento() { [[ -z "${BB_DIAG_MARCA:-}" ]] || evento "$@"; }

# Situação de uma etapa da partição em leitura: abrir, copiar ou relatorio.
uso_etapa() { uso_evento uso-etapa particao="${particao:-}" etapa="$1" situacao="$2" motivo="${3:-}"; }

# Diz na tela o motivo e o entrega à janela. Uso: uso_falhou ETAPA PORTUGUES INGLES
uso_falhou() {
  local motivo
  motivo=$(uso_t "$2" "$3")
  echo "$motivo"
  uso_etapa "$1" falhou "$motivo"
}

# Setores gravados no disco desde que o kernel o reconheceu. Vazio quando não dá para saber.
uso_setores_gravados() { awk '{print $7}' "$SYS_BLOCK/$1/stat" 2>/dev/null; }

# Caminho dentro de uma pasta sem diferenciar maiúsculas, como o Windows faz.
uso_achar() {
  local atual="$1" parte; shift
  for parte in "$@"; do
    atual=$(find "$atual" -maxdepth 1 -mindepth 1 -iname "$parte" -print -quit 2>/dev/null)
    [[ -n "$atual" ]] || return 1
  done
  echo "$atual"
}

# Bloqueia a gravação no disco e em todas as partições, e confere uma a uma.
# Em erro, escreve o motivo e retorna 1.
uso_proteger() {
  local disco="$1" nome
  if lsblk -nro MOUNTPOINTS "/dev/$disco" | grep -q .; then
    uso_t "O disco $disco já está aberto neste sistema e pode ter sido alterado. Reinicie o BB Diag e não abra o disco pela área de trabalho." \
          "Disk $disco is already open on this system and may have been changed. Restart BB Diag and do not open the disk from the desktop."
    return 1
  fi
  while read -r nome; do
    if ! blockdev --setro "/dev/$nome" || [[ "$(blockdev --getro "/dev/$nome")" != 1 ]]; then
      uso_t "Não foi possível bloquear a gravação em $nome. Nada foi lido deste disco." \
            "Could not block writing to $nome. Nothing was read from this disk."
      return 1
    fi
  done < <(lsblk -nro NAME "/dev/$disco")
}

# Abre a partição BitLocker com a chave digitada na janela, que chega pela entrada: "chave NUMEROS" ou
# "pular". O printf é interno do bash: a chave não aparece na lista de processos nem em arquivo.
uso_abrir_pela_janela() {
  local particao="$1" resposta motivo=""
  while true; do
    uso_evento uso-chave particao="$particao" motivo="$motivo"
    IFS= read -r resposta || return 1
    if [[ "$resposta" != "chave "* ]]; then
      uso_etapa abrir pulado "$(uso_t "Partição pulada, sem a chave" "Partition skipped, no key")"
      return 1
    fi
    uso_etapa abrir fazendo
    if printf '%s\n' "${resposta#chave }" | cryptsetup open --type bitlk --readonly "/dev/$particao" "uso-$particao"; then
      return 0
    fi
    motivo=$(uso_t "A partição não abriu com essa chave. Confira os números e se a chave é deste PC." \
                   "The partition did not open with that key. Check the digits and that the key belongs to this PC.")
  done
}

# Abre a partição BitLocker só para leitura. O cryptsetup pede a chave: ela não passa por aqui.
uso_abrir_bitlocker() {
  local particao="$1" resposta
  if [[ -n "${BB_DIAG_MARCA:-}" ]]; then uso_abrir_pela_janela "$particao"; return; fi
  uso_t "A partição $particao está protegida pelo BitLocker." "Partition $particao is protected by BitLocker."
  while true; do
    resposta=""
    read -rp "$(uso_t "Você tem a chave de recuperação de 48 dígitos? [s/N] " "Do you have the 48-digit recovery key? [y/N] ")" resposta
    if [[ "${resposta,,}" != [sy]* ]]; then
      uso_t "A partição $particao não foi lida." "Partition $particao was not read."
      return 1
    fi
    uso_t "Digite a chave com os hifens. Ela não aparece na tela e não é guardada." \
          "Type the key with its hyphens. It is not shown on screen or stored."
    if cryptsetup open --type bitlk --readonly "/dev/$particao" "uso-$particao"; then return 0; fi
    uso_t "A partição $particao não abriu com essa chave. Confira os números e se a chave é deste PC." \
          "Partition $particao did not open with that key. Check the digits and that the key belongs to this PC."
  done
}

# Copia os registros de uma partição NTFS para DESTINO e fecha a partição.
# Retorna 0 se copiou, 1 em erro e 2 se não há Windows ali.
uso_copiar_registros() (
  dispositivo="$1" destino="$2" faltou=""
  ponto=$(mktemp -d "$USO_TEMPORARIO.XXXXXX")
  trap 'umount "$ponto" 2>/dev/null; rmdir "$ponto" 2>/dev/null' EXIT
  mount -t ntfs-3g -o ro,nodev,nosuid,noexec "$dispositivo" "$ponto" || {
    uso_falhou abrir "Não foi possível abrir $dispositivo só para leitura." "Could not open $dispositivo read-only."
    exit 1
  }

  if ! config=$(uso_achar "$ponto" Windows System32 config) || ! uso_achar "$config" SYSTEM >/dev/null; then
    motivo=$(uso_t "A partição foi aberta, mas não tem Windows instalado." "The partition was opened, but it has no Windows installed.")
    echo "$motivo"
    uso_etapa abrir pulado "$motivo"
    exit 2
  fi
  uso_etapa abrir feito
  uso_etapa copiar fazendo
  eventos=$(uso_achar "$ponto" Windows System32 winevt Logs) || eventos=""

  copiar() {
    local origem
    [[ -n "$1" ]] && origem=$(uso_achar "$1" "$2") || return 0
    if ! cp --preserve=timestamps "$origem" "$destino/$2" || ! cmp -s "$origem" "$destino/$2"; then
      uso_t "Falha ao copiar $2." "Failed to copy $2."
      faltou+="${faltou:+, }$2"
      rm -f "$destino/$2"
    fi
  }
  for nome in "${USO_COLMEIAS[@]}"; do copiar "$config" "$nome"; done
  for nome in "${USO_LOGS[@]}"; do copiar "$eventos" "$nome"; done
  uso_etapa copiar feito "${faltou:+$(uso_t "Falha ao copiar: $faltou" "Failed to copy: $faltou")}"
)

uso_dmi() { cat "/sys/class/dmi/id/$1" 2>/dev/null; }

# Hora do relógio do PC, como ele estava antes de o Linux o acertar pela internet: a que o kernel
# leu no boot, mais o tempo decorrido. Sem essa linha no log, lê o relógio agora.
# Uso: uso_relogio_do_pc SEGUNDOS_DESDE_O_BOOT
uso_relogio_do_pc() {
  local linha padrao='^\[ *([0-9]+)\.[0-9]+\].*setting system clock to ([0-9-]+)T([0-9:]+) UTC'
  linha=$(dmesg 2>/dev/null | grep -m1 'setting system clock to')
  if [[ "$linha" =~ $padrao ]]; then
    date -u -d "${BASH_REMATCH[2]} ${BASH_REMATCH[3]} UTC + $((${1%.*} - BASH_REMATCH[1])) seconds" '+%F %T'
  else
    echo "$(cat /sys/class/rtc/rtc0/date 2>/dev/null) $(cat /sys/class/rtc/rtc0/time 2>/dev/null)"
  fi
}

# Dados da leitura que o relatório mostra, um "chave=valor" por linha.
uso_dados() {
  local disco="$1" particao="$2" gravados_antes="$3"
  echo "equipamento=$(uso_dmi sys_vendor) $(uso_dmi product_name)"
  echo "serie=$(uso_dmi product_serial)"
  echo "disco=$(lsblk -dno MODEL,SERIAL,SIZE "/dev/$disco" | tr -s ' ')"
  echo "particao=$particao"
  echo "relogio_rtc=$(uso_relogio_do_pc "$(cut -d' ' -f1 /proc/uptime)")"
  echo "gravados_antes=$gravados_antes"
  echo "gravados_depois=$(uso_setores_gravados "$disco")"
}

# Interpreta a coleta como "nobody", sem poder ganhar privilégios: os arquivos vêm de um disco
# que não é confiável.
uso_relatorio() {
  local coleta="$1" saida="$2"
  chown nobody "$saida" &&
    setpriv --reuid nobody --regid nogroup --clear-groups --no-new-privs \
      python3 -I "$USO_PASTA_LIB/historico_uso.py" "$coleta" "$saida"
}

# Lê uma partição e entrega a pasta pronta em PASTA_FINAL. Mesmos retornos de uso_copiar_registros.
uso_ler_particao() (
  disco="$1" particao="$2" sistema="$3" final="$4" gravados_antes="$5"
  dispositivo="/dev/$particao" parcial="$4$USO_PARCIAL"
  trabalho=$(mktemp -d "$USO_TEMPORARIO.XXXXXX")
  trap 'rm -rf "$trabalho"; if [[ "$dispositivo" == /dev/mapper/* ]]; then cryptsetup close "${dispositivo##*/}"; fi' EXIT
  chmod 755 "$trabalho"
  uso_etapa abrir fazendo

  if [[ "$sistema" == BitLocker ]]; then
    uso_abrir_bitlocker "$particao" || exit 1
    dispositivo="/dev/mapper/uso-$particao"
  fi
  mkdir "$trabalho/registros" "$trabalho/saida"
  uso_copiar_registros "$dispositivo" "$trabalho/registros" || exit
  uso_t "Registros copiados de $particao. Montando o relatório..." "Records copied from $particao. Building the report..."
  uso_etapa relatorio fazendo

  uso_dados "$disco" "$particao" "$gravados_antes" > "$trabalho/registros/coleta.txt"
  chmod -R u=rwX,go=rX "$trabalho/registros"
  montou=sim
  uso_relatorio "$trabalho/registros" "$trabalho/saida" || {
    montou=nao
    uso_falhou relatorio "Não foi possível montar o relatório. Os registros foram copiados mesmo assim." \
                         "Could not build the report. The records were copied anyway."
  }

  (cd "$trabalho" && find registros saida -type f -print0 | sort -z | xargs -0 sha256sum) \
    | sed 's#  saida/#  #' > "$trabalho/SHA256.txt"
  # O nome definitivo só aparece com tudo gravado e conferido: uma pasta pela metade não passa por completa.
  if ! { mkdir -p "$parcial" && cp -r "$trabalho/registros" "$trabalho/SHA256.txt" "$parcial/" &&
         cp -r "$trabalho/saida/." "$parcial/" && sync -f "$parcial" && (cd "$parcial" && sha256sum --quiet -c SHA256.txt) &&
         mv -T "$parcial" "$final"; } 2>/dev/null; then
    rm -rf "${parcial:?}"
    uso_falhou relatorio "Falha ao gravar em $final. Confira o espaço livre no pendrive." \
                         "Failed to write to $final. Check the free space on the USB drive."
    exit 1
  fi
  [[ $montou == nao ]] || uso_etapa relatorio feito
  uso_evento uso-leitura particao="$particao" pasta="$final" relatorio="$montou"
  echo
  cat "$final/relatorio.txt" 2>/dev/null
  echo
  uso_t "Salvo em $final" "Saved to $final"
)

# Partições de um disco com o sistema de arquivos ("-" se o Linux não reconhece). Um disco sem
# tabela de partições, formatado direto, entra como se fosse uma partição.
uso_particoes() {
  local disco="$1" nome tipo sistema
  while read -r nome tipo; do
    sistema=""
    [[ "$tipo" == disk || "$tipo" == part ]] && sistema=$(particao_sistema "$nome")
    [[ "$tipo" == disk && -z "$sistema" ]] || echo "$nome ${sistema:--}"
  done < <(lsblk -nro NAME,TYPE "/dev/$disco")
}

# Bloqueia a gravação em um disco interno, com ou sem Windows, lê o que houver de Windows nele e
# diz o que encontrou em cada partição.
# Retorna 0 se leu algum Windows.
uso_ler_disco() {
  local disco="$1" transporte="$2" destino="$3" volume particao sistema gravados motivo nome lidos=0
  local -a particoes
  nome=$(lsblk -dnro MODEL,SIZE "/dev/$disco" | sed 's/\\x20/ /g')
  echo
  echo "$disco: $nome"
  if [[ "$transporte" == usb ]]; then
    uso_t "  Disco USB: não é lido." "  USB disk: not read."
    uso_evento uso-disco disco="$disco" nome="$nome" situacao=usb
    return 1
  fi
  gravados=$(uso_setores_gravados "$disco")
  uso_evento uso-disco disco="$disco" nome="$nome" situacao=bloqueando
  if ! motivo=$(uso_proteger "$disco"); then
    echo "$motivo"
    uso_evento uso-disco disco="$disco" nome="$nome" situacao=falhou motivo="$motivo"
    return 1
  fi
  uso_t "  Bloqueado para gravação até reiniciar o BB Diag." "  Write-protected until BB Diag is restarted."
  mapfile -t particoes < <(uso_particoes "$disco")
  uso_evento uso-disco disco="$disco" nome="$nome" situacao=bloqueado \
    particoes="$(lsblk -nro TYPE "/dev/$disco" | grep -c part)" sistemas="$(printf '%s\n' "${particoes[@]}")"
  if [[ ${#particoes[@]} -eq 0 ]]; then
    uso_t "  Nenhuma partição encontrada. O disco pode estar vazio ou fazer parte de um RAID." \
          "  No partition found. The disk may be empty or part of a RAID."
    return 1
  fi
  for volume in "${particoes[@]}"; do
    read -r particao sistema <<< "$volume"
    case "$sistema" in
      ntfs|BitLocker) echo "  $particao: $sistema" ;;
      -) uso_t "  $particao: sistema de arquivos não reconhecido, não é lida" "  $particao: unknown file system, not read" ;;
      *) uso_t "  $particao: $sistema, não é do Windows" "  $particao: $sistema, not a Windows partition" ;;
    esac
  done
  mapfile -t particoes < <(printf '%s\n' "${particoes[@]}" | awk '$2 == "ntfs" || $2 == "BitLocker"')
  [[ ${#particoes[@]} -gt 0 ]] || return 1

  for volume in "${particoes[@]}"; do
    read -r particao sistema <<< "$volume"
    echo
    uso_t "Lendo $particao..." "Reading $particao..."
    if uso_ler_particao "$disco" "$particao" "$sistema" "${destino}_$particao" "$gravados"; then
      lidos=$((lidos + 1))
    fi
  done
  [[ $lidos -gt 0 ]]
}

# Fecha o que uma leitura parada no meio deixou aberto. Roda depois que os processos dela acabaram.
# Uso: uso_fechar PASTA_DOS_LAUDOS
uso_fechar() {
  local resto
  # A pasta /tmp é de todos: só conta o que o root criou.
  while read -r resto; do
    if mountpoint -q "$resto"; then umount "$resto" || umount -l "$resto"; fi
    rm -rf --one-file-system "${resto:?}"
  done < <(find "${USO_TEMPORARIO%/*}" -maxdepth 1 -type d -user root -name "${USO_TEMPORARIO##*/}.*")
  for resto in "$USO_ABERTOS"/uso-*; do
    [[ ! -e "$resto" ]] || cryptsetup close "${resto##*/}"
  done
  find "$1" -maxdepth 1 -type d -name "HistoricoDeUso*$USO_PARCIAL" -exec rm -rf {} +
}

# Lê todos os Windows dos discos internos. Uso: historico_uso PASTA_DOS_LAUDOS [PREFIXO]
historico_uso() {
  local laudos="$1" prefixo="${2:-HistoricoDeUso}" lidos=0 internos=0 disco transporte linha
  local -a discos
  mapfile -t discos < <(discos_listar)
  for linha in "${discos[@]}"; do
    read -r disco transporte <<< "$linha"
    [[ "$transporte" == usb ]] || internos=$((internos + 1))
    uso_ler_disco "$disco" "$transporte" "$laudos/$prefixo" && lidos=$((lidos + 1))
  done
  [[ $lidos -eq 0 ]] || return 0
  echo
  if [[ $internos -eq 0 ]]; then
    uso_t "Nenhum disco interno apareceu. Veja na BIOS se ele está em modo RAID/VMD." \
          "No internal disk was found. Check the BIOS for RAID/VMD mode."
  else
    uso_t "Nenhum Windows foi lido. O motivo está ao lado de cada disco, acima." \
          "No Windows was read. The reason is next to each disk above."
  fi
  return 1
}
