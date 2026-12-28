# shellcheck shell=bash
# Conferência da data e da hora pelo técnico, antes dos testes.
# O Windows guarda a hora local no relógio da BIOS e o Linux guarda UTC. Não há como saber qual
# dos dois vale neste PC, e o relógio pode estar errado: por isso quem decide é o técnico.
# Só a hora deste sistema muda. O relógio da BIOS nunca é gravado.
# Usa uso_relogio_do_pc, de historico-uso.sh.

# Existe, até desligar, quando o técnico já conferiu a hora.
RELOGIO_CONFERIDO="${RELOGIO_CONFERIDO:-/run/bb-diag-hora-conferida}"

# Hora crua do relógio da BIOS, "AAAA-MM-DD HH:MM:SS". Vazia quando não dá para ler.
relogio_da_bios() {
  local hora
  hora=$(uso_relogio_do_pc "$(cut -d' ' -f1 /proc/uptime)")
  [[ "$hora" != ' ' ]] && echo "$hora"
}

relogio_br() { date -d "$1" '+%d/%m/%Y %H:%M'; }

# Converte "DD/MM/AAAA HH:MM" para "AAAA-MM-DD HH:MM". Retorna 1 se a data não existe.
relogio_ler_br() {
  local iso
  [[ "$1" =~ ^([0-9]{2})/([0-9]{2})/([0-9]{4})\ +([0-9]{1,2}):([0-9]{2})$ ]] || return 1
  iso="${BASH_REMATCH[3]}-${BASH_REMATCH[2]}-${BASH_REMATCH[1]} ${BASH_REMATCH[4]}:${BASH_REMATCH[5]}"
  date -d "$iso" '+%F %H:%M' 2>/dev/null
}

# Acerta a hora do sistema, em "AAAA-MM-DD HH:MM[:SS]", e marca como conferida.
relogio_acertar() {
  if [[ "$1" =~ ^[0-9]{4}-[0-9]{2}-[0-9]{2}\ [0-9]{2}:[0-9]{2}(:[0-9]{2})?$ ]] && date -s "$1" >/dev/null 2>&1; then
    : > "$RELOGIO_CONFERIDO"
  else
    echo "Não foi possível acertar a hora."
    return 1
  fi
}

# Pergunta a hora certa até ter uma resposta. Volta 1 se o técnico preferir não conferir.
relogio_perguntar() {
  local bios utc opcao texto hora
  while true; do
    bios=$(relogio_da_bios); utc=""
    [[ -z "$bios" ]] || utc=$(date -d "$bios UTC" '+%F %T')
    echo "${NEGRITO:-}CONFIRA A DATA E A HORA${FIM:-}"
    echo "Compare com o celular. A hora entra nos laudos, e o relógio deste PC pode estar errado."
    echo
    if [[ -n "$bios" ]]; then
      echo "  1) $(relogio_br "$bios")   comum em PC com Windows"
      echo "  2) $(relogio_br "$utc")   comum em PC com Linux"
    fi
    echo "  3) Nenhuma: digitar a data e a hora certas"
    echo "  0) Continuar sem conferir"
    read -rp "Qual está certa? " opcao || return 1
    case "$opcao" in
      # Lê de novo: o relógio andou enquanto o técnico conferia.
      1) [[ -z "$bios" ]] || { relogio_acertar "$(relogio_da_bios)" && return 0; } ;;
      2) [[ -z "$bios" ]] || { relogio_acertar "$(date -d "$(relogio_da_bios) UTC" '+%F %T')" && return 0; } ;;
      3)
        read -rp "Data e hora (DD/MM/AAAA HH:MM): " texto || return 1
        if hora=$(relogio_ler_br "$texto"); then
          relogio_acertar "$hora" && return 0
        else
          echo "Data ou hora inválida. Exemplo: 05/03/2027 14:30"
        fi ;;
      0) return 1 ;;
    esac
    echo
  done
}

# Linha do cabeçalho e dos laudos: diz se a hora foi conferida e o que a BIOS marca.
relogio_situacao() {
  local bios situacao="NÃO conferida pelo técnico"
  [[ ! -e "$RELOGIO_CONFERIDO" ]] || situacao="conferida pelo técnico"
  bios=$(relogio_da_bios)
  echo "Hora $situacao. Relógio da BIOS: $([[ -n "$bios" ]] && relogio_br "$bios" || echo "não lido")"
}
