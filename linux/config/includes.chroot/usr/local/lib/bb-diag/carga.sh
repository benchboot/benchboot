# shellcheck shell=bash
# Acompanhamento dos testes com carga: amostras de temperatura e tensão enquanto o teste roda e o
# registro que sobrevive se o equipamento desligar no meio.
# Usa evento, de testes.sh, e LAUDOS, de pasta-laudos.sh.

CARGA_BOOT="${CARGA_BOOT:-/proc/sys/kernel/random/boot_id}"
CARGA_REGISTRO=.bb-diag-teste   # nome, sem o fim -1.json ou -2.json, na pasta dos laudos, só enquanto um teste roda

# Lê a saída de "sensors -j": cpu|limite|gpu|v12|v5|v33. Campo vazio: o equipamento não informa.
# As tensões só valem com o nome da linha no sensor e num valor possível. Sem isso, o número é a
# leitura crua do chip, sem a escala da placa-mãe, e enganaria o técnico.
# shellcheck disable=SC2016  # os $ são do jq
CARGA_SENSORES='
  [to_entries[] | .key as $chip | .value | objects | to_entries[] | .key as $nome | .value | objects
    | to_entries[] | {$chip, $nome, campo: .key, valor: .value} | select(.valor | type == "number")] as $l
  | def temperatura($chip; $campo):
      [$l[] | select((.chip | test($chip)) and (.campo | test($campo)) and .valor > 0 and .valor < 150) | .valor]
      | if length == 0 then "" else max | round end;
    def tensao($nome; $volts):
      [$l[] | select((.nome | test($nome; "i")) and (.campo | test("^in[0-9]+_input$"))
        and .valor > $volts * 0.7 and .valor < $volts * 1.3) | .valor]
      | if length == 0 then "" else (.[0] * 100 | round | tostring | .[:-2] + "." + .[-2:]) end;
  [ temperatura("^(coretemp|k10temp|zenpower)"; "^temp[0-9]+_input$"),
    temperatura("^(coretemp|k10temp|zenpower)"; "^temp[0-9]+_crit$"),
    temperatura("^(amdgpu|radeon|nouveau)"; "^temp[0-9]+_input$"),
    tensao("^[+]?12 ?V$"; 12), tensao("^([+]?5 ?V|VCC5)$"; 5), tensao("^([+]?3[.]3 ?V|3VCC)$"; 3.3)
  ] | map(tostring) | join("|")'

carga_boot() { cat "$CARGA_BOOT" 2>/dev/null; }

# Identifica o equipamento sem gravar o número de série no pendrive.
carga_maquina() { cat /sys/class/dmi/id/{product_uuid,board_serial,product_name} 2>/dev/null | sha256sum | cut -c1-16; }

# Uso: carga_comecar AÇÃO MINUTOS LAUDO
carga_comecar() {
  CARGA_ACAO=$1 CARGA_MINUTOS=$2 CARGA_LAUDO=$3
  CARGA_INICIO=$(date +%s) CARGA_VEZ=2 CARGA_GRAVADO=0 CARGA_MAXIMA=""
  # shellcheck disable=SC2034  # lidas por nome em carga_extremos e em fonte_veredito
  CARGA_MIN12="" CARGA_MAX12="" CARGA_MIN5="" CARGA_MAX5="" CARGA_MIN33="" CARGA_MAX33=""
  carga_apagar
}

# Atualiza CARGA_MIN$1 e CARGA_MAX$1 com a tensão $2, em volts com duas casas.
carga_extremos() {
  local -n menor_visto="CARGA_MIN$1" maior_visto="CARGA_MAX$1"
  [[ -n "$2" ]] || return 0
  if [[ -z "$menor_visto" ]] || (( 10#${2/./} < 10#${menor_visto/./} )); then menor_visto=$2; fi
  if [[ -z "$maior_visto" ]] || (( 10#${2/./} > 10#${maior_visto/./} )); then maior_visto=$2; fi
}

# Lê os sensores uma vez, envia o evento e, num teste, guarda o registro a cada 5 s.
# Uso: carga_amostra [campo=valor...]
carga_amostra() {
  local cpu="" limite="" gpu="" v12="" v5="" v33="" agora
  IFS='|' read -r cpu limite gpu v12 v5 v33 < <(LC_ALL=C sensors -j 2>/dev/null | jq -r "$CARGA_SENSORES" 2>/dev/null)
  local -a campos=(cpu="$cpu" limite="$limite" gpu="$gpu" v12="$v12" v5="$v5" v33="$v33")
  evento amostra "${campos[@]}" "$@"
  [[ -n "${CARGA_ACAO:-}" ]] || return 0
  if [[ -n "$cpu" && "$cpu" -gt "${CARGA_MAXIMA:-0}" ]]; then CARGA_MAXIMA=$cpu; fi
  carga_extremos 12 "$v12"; carga_extremos 5 "$v5"; carga_extremos 33 "$v33"
  agora=$(date +%s)
  if (( agora - CARGA_GRAVADO >= 5 )); then
    CARGA_GRAVADO=$agora
    carga_gravar "$((agora - CARGA_INICIO))" "${campos[@]}"
  fi
}

# Grava ora num arquivo, ora no outro: se o equipamento desligar no meio da gravação, o anterior está
# inteiro. Trocar o nome de um arquivo pronto não serve: em FAT, o nome novo fica com tamanho zero até
# o sistema regravar a entrada dele.
carga_gravar() {
  local destino decorrido=$1; shift
  CARGA_VEZ=$(( 3 - CARGA_VEZ ))
  destino="$LAUDOS/$CARGA_REGISTRO-$CARGA_VEZ.json"
  jq -cn '$ARGS.positional | map(capture("^(?<key>[^=]+)=(?<value>.*)$"; "s")) | from_entries' --args \
    acao="$CARGA_ACAO" minutos="$CARGA_MINUTOS" decorrido="$decorrido" laudo="${CARGA_LAUDO##*/}" \
    equipamento="$(cat /sys/class/dmi/id/{sys_vendor,product_name} 2>/dev/null | tr '\n' ' ')" \
    maquina="$(carga_maquina)" boot="$(carga_boot)" "$@" 2>/dev/null > "$destino"
  sync "$destino" "$LAUDOS" 2>/dev/null
}

carga_apagar() { rm -f "${LAUDOS:?}/${CARGA_REGISTRO:?}"-[12].json; }

# Acompanha até o processo terminar. $2, se dado, é uma função que mostra campos extras.
carga_vigiar() {
  local -a extras=()
  while kill -0 "$1" 2>/dev/null; do
    if [[ -n "${2:-}" ]]; then mapfile -t extras < <("$2"); fi
    carga_amostra ${extras[@]+"${extras[@]}"}
    sleep 2
  done
}

# Espera o processo por até 10 s e o encerra se ele continuar. Volta o código dele.
carga_esperar() {
  local vezes=0
  while kill -0 "$1" 2>/dev/null && (( vezes++ < 10 )); do sleep 1; done
  kill "$1" 2>/dev/null
  wait "$1"
}

carga_duracao() {
  if (( $1 < 60 )); then echo "$1 s"; elif (( $1 % 60 )); then echo "$(($1 / 60)) min $(($1 % 60)) s"; else echo "$(($1 / 60)) min"; fi
}

carga_maxima() { if [[ -n "$CARGA_MAXIMA" ]]; then echo "$CARGA_MAXIMA °C"; else echo "não informada"; fi; }

# Uma tensão para o texto: "11,21 V" ou "não informada".
carga_volts() { if [[ -n "$1" ]]; then echo "${1/./,} V"; else echo "não informada"; fi; }

# Se um teste foi cortado por um desligamento, mostra o último registro, anota no laudo e apaga o
# registro. Um registro deste mesmo início é de um teste que ainda roda em outra tela.
carga_retomada() {
  local arquivo registro="" campo valor laudo mesmo=nao texto
  local -A r=()
  for arquivo in "$LAUDOS/$CARGA_REGISTRO"-[12].json; do
    [[ -f "$arquivo" && ! -L "$arquivo" ]] || continue
    valor=$(jq -ce 'select(type == "object" and (.boot | type == "string") and (.decorrido | tostring | test("^[0-9]{1,6}$"))
      and (.minutos | tostring | test("^[0-9]{1,3}$")) and (.acao | IN("cpu-memoria", "video-carga", "fonte", "bateria-descarga")))
      | map_values(tostring | gsub("[[:cntrl:]]"; " ") | .[:200])' "$arquivo" 2>/dev/null) || continue
    # Dos dois, vale o mais adiantado.
    registro=$(jq -cs 'max_by(.decorrido | tonumber)' <<<"$registro$valor")
  done
  [[ -n "$registro" ]] || return 0
  while IFS=$'\t' read -r campo valor; do r[$campo]=$valor; done \
    < <(jq -r 'to_entries[] | select(.key | test("^[a-z0-9]+$")) | "\(.key)\t\(.value)"' <<<"$registro")
  [[ "${r[boot]}" != "$(carga_boot)" ]] || return 0

  if [[ "${r[maquina]:-}" == "$(carga_maquina)" ]]; then mesmo=sim; fi
  laudo="$LAUDOS/$(basename -- "${r[laudo]:-x}")"
  [[ -f "$laudo" && ! -L "$laudo" ]] || laudo=""
  texto=$(
    echo "O EQUIPAMENTO DESLIGOU DURANTE O TESTE"
    [[ "$mesmo" == sim ]] || echo "Registro de outro equipamento: ${r[equipamento]:-não informado}"
    echo "Último registro: $(carga_duracao "$((10#${r[decorrido]}))") de um teste de $((10#${r[minutos]})) min"
    echo "Linha de 12 V: $(carga_volts "${r[v12]:-}")"
    echo "Linha de 5 V: $(carga_volts "${r[v5]:-}")"
    echo "Linha de 3,3 V: $(carga_volts "${r[v33]:-}")"
    if [[ -n "${r[cpu]:-}" ]]; then echo "Temperatura da CPU: ${r[cpu]} °C"; else echo "Temperatura da CPU: não informada"; fi
    echo "Isso não prova qual peça falhou. O resultado não aprova o equipamento."
  )
  echo "$texto"
  if [[ -n "$laudo" ]]; then printf '\n%s\n' "$texto" >> "$laudo"; sync "$laudo"; fi
  evento retomada acao="${r[acao]}" minutos="${r[minutos]}" decorrido="${r[decorrido]}" mesmo="$mesmo" laudo="$laudo" \
    equipamento="${r[equipamento]:-}" cpu="${r[cpu]:-}" limite="${r[limite]:-}" gpu="${r[gpu]:-}" \
    v12="${r[v12]:-}" v5="${r[v5]:-}" v33="${r[v33]:-}"
  carga_apagar
}
