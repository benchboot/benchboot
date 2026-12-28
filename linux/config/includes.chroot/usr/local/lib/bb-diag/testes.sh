#!/usr/bin/env bash
# Testes do BB Diag. Roda como root, chamado só pelo acao.py, que confere a ação e a duração.
# O texto sai na saída normal. Os eventos saem na mesma ordem, em linhas marcadas (ver evento).
set -uo pipefail

VERDE=$'\e[32m'; AMARELO=$'\e[33m'; VERMELHO=$'\e[31m'; NEGRITO=$'\e[1m'; FIM=$'\e[0m'
LAUDOS_ESTADO="${LAUDOS_ESTADO:-/run/bb-diag-laudos}"
LAUDOS_FEITOS="$LAUDOS_ESTADO-feitos"

BB_DIAG_MARCA="${BB_DIAG_MARCA:-}"
PASTA_LIB="$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
# shellcheck source=saude-disco.sh
source "$PASTA_LIB/saude-disco.sh"
# shellcheck source=laudo.sh
source "$PASTA_LIB/laudo.sh"
# shellcheck source=historico-uso.sh
source "$PASTA_LIB/historico-uso.sh"
# shellcheck source=pasta-laudos.sh
source "$PASTA_LIB/pasta-laudos.sh"
# shellcheck source=relogio.sh
source "$PASTA_LIB/relogio.sh"

exec 4>&1   # os eventos não podem cair dentro do laudo quando o texto passa por "salvar"

# Uso: evento TIPO chave=valor...
evento() {
  local tipo=$1; shift
  printf '%s%s\n' "$BB_DIAG_MARCA" "$(jq -cn --arg evento "$tipo" \
    '{evento: $evento} + ($ARGS.positional | map(capture("^(?<key>[^=]+)=(?<value>.*)$"; "s")) | from_entries)' \
    --args "$@")" >&4
}

# Anuncia um laudo e o anota na lista deste equipamento, que some ao reiniciar.
laudo_novo() {
  echo "${1##*/}" >> "$LAUDOS_FEITOS"
  evento laudo arquivo="$1"
}

# Os programas gráficos não precisam de root: rodam como o usuário da área de trabalho.
# O setpriv mantém o processo na sessão da ação, para que parar o teste alcance todos.
como_usuario() {
  if [[ $EUID -ne 0 || -z "${SUDO_USER:-}" ]]; then "$@"; return; fi
  setpriv --reuid "$SUDO_USER" --regid "$(id -g "$SUDO_USER")" --init-groups \
    env HOME="$(getent passwd "$SUDO_USER" | cut -d: -f6)" "$@"
}

# Cada ação é um processo novo: a pasta escolhida fica guardada até reiniciar.
laudos_escolher() {
  LAUDOS=$(cat "$LAUDOS_ESTADO" 2>/dev/null)
  [[ -d "$LAUDOS" ]] || LAUDOS=""
  laudos_atualizar
  echo "$LAUDOS" > "$LAUDOS_ESTADO"
}

laudos_pasta() {
  local memoria=nao
  if laudos_na_memoria; then memoria=sim; fi
  evento pasta caminho="$LAUDOS" na_memoria="$memoria"
}

MODELO="$(head -n 1 /sys/class/dmi/id/product_name 2>/dev/null | tr -c '[:alnum:]-' '_' | sed 's/_*$//')"
# Com segundos: dois laudos feitos no mesmo minuto não podem ter o mesmo nome.
CARIMBO() { date +%Y%m%d_%H%M%S; }

cabecalho() {
  echo "${NEGRITO}BB DIAG${FIM}  -  $(date '+%d/%m/%Y %H:%M')"
  relogio_situacao
  echo "Equipamento: $(cat /sys/class/dmi/id/sys_vendor 2>/dev/null) $(cat /sys/class/dmi/id/product_name 2>/dev/null)"
  echo "Laudos em: $LAUDOS"
  echo
}

# ---------------------------------------------------------------- inventário
inventario() {
  local f
  f="$LAUDOS/Inventario_${MODELO}_$(CARIMBO).txt"
  laudo_novo "$f"
  { cabecalho; inxi -c 0 -Fxxz --no-host 2>/dev/null || true; echo; smartctl --scan 2>/dev/null; } | salvar "$f"
  echo; echo "${VERDE}Salvo em $f${FIM}"
}

# Junta num arquivo só o laudo mais recente de cada tipo feito neste equipamento.
laudo_completo() {
  local f tipo nome achou=nao
  f="$LAUDOS/Completo_${MODELO}_$(CARIMBO).txt"
  for tipo in Disco Bateria GPU CPU_RAM Fonte Descarga Inventario; do
    nome=$(grep "^${tipo}_.*[.]\(txt\|log\)$" "$LAUDOS_FEITOS" 2>/dev/null | tail -n 1)
    [[ -n "$nome" && -f "$LAUDOS/$nome" ]] || continue
    achou=sim
    printf '===== %s =====\n\n' "$nome"
    cat "$LAUDOS/$nome"
    echo
  done > "$f"
  if [[ "$achou" == nao ]]; then
    rm -f "$f"
    echo "Nenhum laudo feito neste equipamento ainda."
    return 1
  fi
  laudo_novo "$f"
  echo "${VERDE}Salvo em $f${FIM}"
}

# ---------------------------------------------------------------- bateria
bateria_dispositivos() { upower -e 2>/dev/null | grep -i battery; }

# Uso: bateria_medidas PEÇA TEXTO_DO_UPOWER
bateria_medidas() {
  local rotulo campo valor
  while IFS='|' read -r rotulo campo; do
    valor=$(sed -n "s/^ *$campo: *//p" <<<"$2" | head -n 1)
    [[ -z "$valor" ]] || evento medida peca="$1" nome="$rotulo" valor="$valor"
  done <<'CAMPOS'
Modelo|model
Carga agora|percentage
Capacidade atual|energy-full
Capacidade de fábrica|energy-full-design
Ciclos|charge-cycles
CAMPOS
}

bateria_laudo() {
  local f achou=0 peca
  f="$LAUDOS/Bateria_${MODELO}_$(CARIMBO).txt"
  laudo_novo "$f"
  {
    cabecalho
    for b in $(bateria_dispositivos); do
      achou=$((achou + 1))
      peca=bateria; [[ $achou -eq 1 ]] || peca="bateria-$achou"
      local info full design cap
      info=$(upower -i "$b")
      echo "$info" | grep -E 'vendor|model|serial|technology|energy-full|energy-full-design|energy-rate|voltage|charge-cycles|capacity|state|percentage'
      full=$(echo "$info"   | awk '/energy-full:/ {print $2}' | tr , .)
      design=$(echo "$info" | awk '/energy-full-design:/ {print $2}' | tr , .)
      if [[ -n "$full" && -n "$design" && "$design" != "0" ]]; then
        cap=$(echo "scale=1; $full*100/$design" | bc)
        local nota="BOA"
        (( $(echo "$cap < 80" | bc) )) && nota="DESGASTADA"
        (( $(echo "$cap < 60" | bc) )) && nota="TROCAR"
        echo "  => Saúde: ${cap}% da capacidade de fábrica  =>  $nota"
        evento veredito peca="$peca" resultado="$nota" motivo="${cap}% da capacidade de fábrica"
      else
        echo "  => Saúde: NÃO FOI POSSÍVEL AVALIAR. A bateria não informou a capacidade."
        evento veredito peca="$peca" resultado="NÃO FOI POSSÍVEL AVALIAR" motivo="A bateria não informou a capacidade"
      fi
      bateria_medidas "$peca" "$info"
      echo
    done
    [[ $achou -gt 0 ]] || echo "Nenhuma bateria encontrada (normal em desktop)."
    [[ $achou -gt 0 ]] || evento veredito peca=bateria resultado=AUSENTE motivo="Nenhuma bateria encontrada"
  } | salvar "$f"
  echo "${VERDE}Salvo em $f${FIM}"
}

bateria_descarga() {
  local minutos=$1
  local b; b=$(bateria_dispositivos | head -1)
  [[ -n "$b" ]] || { echo "Nenhuma bateria encontrada."; return; }
  echo "${AMARELO}Desconecte o carregador. Começa em 15 s. A tela fica ligada com carga moderada (glmark2 em janela).${FIM}"
  sleep 15
  grep -q 'state:.*discharging' <<<"$(upower -i "$b")" || echo "${VERMELHO}Atenção: a bateria não está descarregando (carregador conectado?).${FIM}"

  local f
  f="$LAUDOS/Descarga_${MODELO}_$(CARIMBO).csv"
  laudo_novo "$f.txt"
  echo "hora,energia_Wh,taxa_W,tensao_V,percentual" > "$f"
  # carga de uso típica e constante: glmark2 em janela pequena
  como_usuario glmark2 --run-forever -s 640x360 >/dev/null 2>&1 &
  local carga=$!
  local fim=$(( $(date +%s) + minutos*60 ))
  while (( $(date +%s) < fim )); do
    local i e r v p
    i=$(upower -i "$b")
    e=$(echo "$i" | awk '/ energy:/ {print $2}' | tr , .)
    r=$(echo "$i" | awk '/energy-rate:/ {print $2}' | tr , .)
    v=$(echo "$i" | awk '/voltage:/ {print $2}' | tr , .)
    p=$(echo "$i" | awk '/percentage:/ {print $2}')
    echo "$(date +%H:%M:%S),$e,$r,$v,$p" | tee -a "$f"
    evento medida nome=bateria_energia valor="$e" unidade=Wh
    sleep 30
  done
  pkill -P "$carga"; wait "$carga" 2>/dev/null

  local e0 e1 full
  e0=$(sed -n 2p "$f" | cut -d, -f2); e1=$(tail -1 "$f" | cut -d, -f2)
  full=$(upower -i "$b" | awk '/energy-full:/ {print $2}' | tr , .)
  if [[ -n "$e0" && -n "$e1" ]] && (( $(echo "$e0 > $e1" | bc) )); then
    local consumo autonomia
    consumo=$(echo "scale=2; ($e0-$e1)*60/$minutos" | bc)
    autonomia=$(echo "scale=1; $full/$consumo" | bc)
    echo; echo "${NEGRITO}Consumo médio: ${consumo} W  |  Autonomia estimada com carga cheia: ${autonomia} h${FIM}" | salvar -a "$f.txt"
  else
    echo "Sem queda de energia medida."
  fi
  echo "${VERDE}Dados salvos em $f${FIM}"
}

# ---------------------------------------------------------------- disco
disco_saude() {
  local f
  f="$LAUDOS/Disco_${MODELO}_$(CARIMBO).txt"
  laudo_novo "$f"
  cabecalho | sem_cores > "$f"
  discos_laudo "$f"
  discos_vereditos "$f"
  echo "${VERDE}Salvo em $f${FIM}"
}

# Um veredito por disco e as medidas dele, tirados do próprio laudo, para os dois nunca divergirem.
discos_vereditos() {
  local linha disco="" local_disco=pc resultado="" motivo="" outros="" achou=nao
  local -a medidas=()
  while IFS= read -r linha; do
    case "$linha" in
      "OUTROS DISCOS USB") local_disco=usb ;;
      /dev/*) disco="${linha%%:*}"; resultado="" motivo="" outros=""; medidas=("Modelo=${linha#*: }") ;;
      "  Resultado: "*) resultado="${linha#  Resultado: }" ;;
      "  Motivo: "*)
        # O primeiro motivo é o mais grave.
        if [[ -z "$motivo" ]]; then motivo="${linha#  Motivo: }"; else outros+="${outros:+$'\n'}${linha#  Motivo: }"; fi ;;
      "  "*": "*) linha="${linha#  }"; medidas+=("${linha%%: *}=${linha#*: }") ;;
      "")
        if [[ -n "$disco" && -n "$resultado" ]]; then
          achou=sim
          evento veredito peca="$disco" resultado="$resultado" motivo="$motivo" outros="$outros" local="$local_disco"
          for linha in "${medidas[@]}"; do evento medida peca="$disco" nome="${linha%%=*}" valor="${linha#*=}"; done
        fi
        disco="" ;;
    esac
  done < "$1"
  [[ "$achou" == sim ]] || evento veredito peca=discos resultado=AUSENTE motivo="Nenhum disco encontrado"
}

# ---------------------------------------------------------------- GPU
gpu_info() {
  echo "${NEGRITO}Placas de vídeo:${FIM}"; lspci -nnk | grep -A3 -Ei 'vga|3d|display'
  echo; echo "${NEGRITO}Renderizador OpenGL:${FIM}"; como_usuario glxinfo -B 2>/dev/null | grep -E 'OpenGL renderer|OpenGL version|Video memory' || echo "glxinfo indisponível"
  if grep -qi 'llvmpipe\|softpipe' <<<"$(como_usuario glxinfo -B 2>/dev/null)"; then
    echo "${VERMELHO}A GPU está em renderização por software: o teste 3D não vale. Verifique o driver/firmware.${FIM}"
    evento veredito peca=video resultado="NÃO TESTADO" motivo="Renderização por software"
  fi
}

# Só olha: sem o teste de estresse, o resultado diz se o vídeo funciona, não se aguenta carga.
gpu_vereditos() {
  local info placa
  info=$(como_usuario glxinfo -B 2>/dev/null)
  placa=$(lspci 2>/dev/null | grep -Ei 'vga|3d|display' | head -n 1 | sed 's/^[^ ]* [^:]*: //')
  if ! grep -q 'OpenGL renderer' <<<"$info"; then
    echo "Resultado: NÃO FOI POSSÍVEL AVALIAR. O vídeo não informou o renderizador."
    evento veredito peca=video resultado="NÃO FOI POSSÍVEL AVALIAR" motivo="O vídeo não informou o renderizador"
  elif ! grep -qi 'llvmpipe\|softpipe' <<<"$info"; then
    echo "Resultado: FUNCIONANDO. Aceleração 3D ativa."
    evento veredito peca=video resultado=FUNCIONANDO motivo="Aceleração 3D ativa"
  fi
  [[ -z "$placa" ]] || evento medida peca=video nome="Placa" valor="$placa"
  evento medida peca=video nome="Renderizador" valor="$(sed -n 's/^OpenGL renderer string: //p' <<<"$info")"
  evento medida peca=video nome="Versão do OpenGL" valor="$(sed -n 's/^OpenGL version string: //p' <<<"$info")"
}

gpu_estresse() {
  local minutos=$1
  local f
  f="$LAUDOS/GPU_${MODELO}_$(CARIMBO).txt"
  laudo_novo "$f"
  gpu_info | salvar "$f"
  echo; echo "Rodando glmark2 em tela cheia por $minutos min. Observe artefatos, travamentos ou reinício. Esc fecha o teste." | salvar -a "$f"
  como_usuario timeout "$((minutos*60))" glmark2 --run-forever --fullscreen >/dev/null 2>&1
  local rc=$?
  if [[ $rc -eq 0 ]]; then
    # Só termina com 0 antes do tempo quando alguém fecha: a tela cheia recebe as teclas, e Esc sai.
    echo "${AMARELO}Teste fechado antes do tempo. O resultado não aprova nem reprova o vídeo.${FIM}" | salvar -a "$f"
    evento veredito peca=video resultado="NÃO TERMINADO" motivo="Fechado antes de $minutos min"
    return
  fi
  { echo; echo "Sensores ao final:"; sensors 2>/dev/null; echo
    echo "Benchmark curto (pontuação):"; como_usuario glmark2 -s 1280x720 2>/dev/null | grep -E 'glmark2 Score' ; } | salvar -a "$f"
  if [[ $rc -eq 124 ]]; then
    echo "${VERDE}Estresse concluído sem queda do glmark2.${FIM}" | salvar -a "$f"
    evento veredito peca=video resultado="SEM QUEDA" motivo="Carga de $minutos min"
  else
    echo "${VERMELHO}glmark2 encerrou antes do tempo (código $rc): possível falha de GPU/driver.${FIM}" | salvar -a "$f"
    evento veredito peca=video resultado="COM FALHA" motivo="glmark2 encerrou antes do tempo, com o código $rc"
  fi
}

# ---------------------------------------------------------------- CPU/RAM
cpu_estresse() {
  local minutos=$1
  local f
  f="$LAUDOS/CPU_RAM_${MODELO}_$(CARIMBO).txt"
  laudo_novo "$f"
  { cabecalho; echo "stress-ng: CPU em todos os núcleos + 70% da RAM por $minutos min"; } | salvar "$f"
  stress-ng --cpu 0 --vm 2 --vm-bytes 70% --verify --timeout "${minutos}m" --metrics-brief 2>&1 | salvar -a "$f"
  local rc=${PIPESTATUS[0]}
  if [[ $rc -eq 0 ]]; then evento veredito peca=cpu-memoria resultado="SEM ERROS" motivo="Carga de $minutos min com verificação"
  else evento veredito peca=cpu-memoria resultado="COM ERROS" motivo="stress-ng terminou com o código $rc"; fi
  sensors 2>/dev/null | salvar -a "$f" || true   # sem sensores, o teste vale do mesmo jeito
}

# ---------------------------------------------------------------- fonte
fonte_teste() {
  local minutos=$1
  modprobe -a nct6775 it87 drivetemp 2>/dev/null || true   # chips de sensores comuns em desktops
  sensors-detect --auto >/dev/null 2>&1 || true

  local f
  f="$LAUDOS/Fonte_${MODELO}_$(CARIMBO).log"
  laudo_novo "$f"
  { cabecalho | sem_cores; echo "Início do teste de carga ($minutos min)"; sensors; } > "$f" 2>&1
  # O log vai sendo gravado no pendrive com sync: se a máquina desligar, o último registro fica salvo.
  stress-ng --cpu 0 --timeout "${minutos}m" >/dev/null 2>&1 &
  local pid_cpu=$!
  como_usuario timeout "$((minutos*60))" glmark2 --run-forever --fullscreen >/dev/null 2>&1 &
  local pid_gpu=$!
  local fim=$(( $(date +%s) + minutos*60 ))
  while (( $(date +%s) < fim )); do
    { echo "--- $(date +%H:%M:%S)"; sensors 2>/dev/null | grep -Ei 'in[0-9]|12v|5v|3\.3v|vcore|temp|tctl|package|edge|power'; } >> "$f"
    sync
    sleep 5
  done
  wait "$pid_cpu"
  local rc=0; wait "$pid_gpu" || rc=$?
  if [[ $rc -ne 124 ]]; then
    echo "Teste incompleto: a carga de vídeo parou antes do fim (código $rc). O resultado não aprova a fonte." >> "$f"
    echo "${AMARELO}Teste incompleto: a carga de vídeo parou antes do fim. Log: $f${FIM}"
    return
  fi
  echo "Fim do teste: a máquina não desligou durante a carga." >> "$f"
  echo "${VERDE}Teste concluído sem desligamento. Log: $f${FIM}"
  echo "Confira no log se 12 V ficou entre 11,4 e 12,6 V, 5 V entre 4,75 e 5,25 V e 3,3 V entre 3,14 e 3,47 V (±5%, norma ATX)."
}

# ---------------------------------------------------------------- ações
laudos_escolher
case "$1" in
  laudos) laudos_pasta ;;
  hora) relogio_evento ;;
  acertar-hora) relogio_acertar "$2" ;;
  inventario) inventario ;;
  laudo-completo) laudo_completo ;;
  bateria) bateria_laudo ;;
  bateria-descarga) bateria_descarga "$2" ;;
  video) gpu_info; gpu_vereditos ;;
  video-carga) gpu_estresse "$2" ;;
  cpu-memoria) cpu_estresse "$2" ;;
  fonte) fonte_teste "$2" ;;
  discos) disco_saude ;;
  sensores) s-tui ;;
  historico) historico_uso "$LAUDOS" "HistoricoDeUso_${MODELO}_$(CARIMBO)" ;;
  *) echo "Ação desconhecida." >&2; exit 2 ;;
esac
resultado=$?
# Grava no disco o que ainda está em cache: o técnico pode desligar o PC logo depois do teste.
sync -f "$LAUDOS"
exit "$resultado"
