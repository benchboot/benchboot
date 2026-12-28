# shellcheck shell=bash
# Conferência da data e da hora pelo técnico, antes dos testes.
# O Windows guarda a hora local no relógio da BIOS e o Linux guarda UTC. Não há como saber qual
# dos dois vale neste PC, e o relógio pode estar errado: por isso quem decide é o técnico.
# Só a hora deste sistema muda. O relógio da BIOS nunca é gravado.

# Existe, até desligar, quando o técnico já conferiu a hora.
RELOGIO_CONFERIDO="${RELOGIO_CONFERIDO:-/run/bb-diag-hora-conferida}"

relogio_br() { date -d "$1" '+%d/%m/%Y %H:%M'; }

# ---------------------------------------------------------------- com root, no testes.sh
# Usa uso_relogio_do_pc, de historico-uso.sh, e evento, de testes.sh.

# Hora do relógio da BIOS, "AAAA-MM-DD HH:MM:SS", lida como "local" ou "utc".
# Retorna 1 quando não dá para ler.
relogio_da_bios() {
  local hora
  hora=$(uso_relogio_do_pc "$(cut -d' ' -f1 /proc/uptime)")
  [[ "$hora" != ' ' ]] || return 1
  if [[ "$1" == utc ]]; then hora="$hora UTC"; fi
  date -d "$hora" '+%F %T'
}

# Acerta a hora do sistema e marca como conferida. Aceita "local" ou "utc", para usar a BIOS como
# está agora, ou "AAAA-MM-DD HH:MM".
relogio_acertar() {
  local hora="$1"
  if [[ "$hora" == local || "$hora" == utc ]]; then hora=$(relogio_da_bios "$hora"); fi
  if [[ "$hora" =~ ^[0-9]{4}-[0-9]{2}-[0-9]{2}\ [0-9]{2}:[0-9]{2}(:[0-9]{2})?$ ]] && date -s "$hora" >/dev/null 2>&1; then
    : > "$RELOGIO_CONFERIDO"
  else
    echo "Não foi possível acertar a hora."
    return 1
  fi
}

# Linha do menu e dos laudos: diz se a hora foi conferida e o que a BIOS marca.
relogio_situacao() {
  local bios situacao="NÃO conferida pelo técnico"
  [[ ! -e "$RELOGIO_CONFERIDO" ]] || situacao="conferida pelo técnico"
  if bios=$(relogio_da_bios local); then bios=$(relogio_br "$bios"); else bios="não lido"; fi
  echo "Hora $situacao. Relógio da BIOS: $bios"
}

# As duas leituras da BIOS, vazias quando ela não responde.
relogio_evento() {
  local como_local="" como_utc=""
  if como_local=$(relogio_da_bios local); then
    como_local=$(relogio_br "$como_local")
    como_utc=$(relogio_br "$(relogio_da_bios utc)")
  fi
  evento hora local="$como_local" utc="$como_utc" situacao="$(relogio_situacao)"
}

# ---------------------------------------------------------------- sem root, no menu
# Usa acao e executar, do bb-diag.

# Converte "DD/MM/AAAA HH:MM" para "AAAA-MM-DD HH:MM". Retorna 1 se a data não existe.
relogio_ler_br() {
  local iso
  [[ "$1" =~ ^([0-9]{2})/([0-9]{2})/([0-9]{4})\ +([0-9]{1,2}):([0-9]{2})$ ]] || return 1
  iso="${BASH_REMATCH[3]}-${BASH_REMATCH[2]}-${BASH_REMATCH[1]} ${BASH_REMATCH[4]}:${BASH_REMATCH[5]}"
  date -d "$iso" '+%F %H:%M' 2>/dev/null
}

# Pergunta a hora certa até ter uma resposta. Volta 1 se o técnico preferir não conferir.
relogio_perguntar() {
  local como_local como_utc opcao texto hora
  while true; do
    IFS='|' read -r como_local como_utc < <(acao hora | jq -r 'select(.evento == "hora") | "\(.local)|\(.utc)"')
    echo "${NEGRITO:-}CONFIRA A DATA E A HORA${FIM:-}"
    echo "Compare com o celular. A hora entra nos laudos, e a deste PC pode estar errada."
    echo
    if [[ -n "$como_local" ]]; then
      echo "  1) $como_local   comum em PC com Windows"
      echo "  2) $como_utc   comum em PC com Linux"
    fi
    echo "  3) Nenhuma: digitar a data e a hora certas"
    echo "  0) Continuar sem conferir"
    read -rp "Qual está certa? " opcao || return 1
    hora=""
    case "$opcao" in
      1) [[ -z "$como_local" ]] || hora=local ;;
      2) [[ -z "$como_local" ]] || hora=utc ;;
      3)
        read -rp "Data e hora (DD/MM/AAAA HH:MM): " texto || return 1
        hora=$(relogio_ler_br "$texto") || echo "Data ou hora inválida. Exemplo: 05/03/2027 14:30" ;;
      0) return 1 ;;
    esac
    if [[ -n "$hora" ]]; then
      executar acertar-hora "$hora"
      [[ ! -e "$RELOGIO_CONFERIDO" ]] || return 0
    fi
    echo
  done
}
