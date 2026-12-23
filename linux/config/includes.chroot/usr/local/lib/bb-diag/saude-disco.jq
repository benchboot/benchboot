# Classifica a saúde de um disco a partir da saída de `smartctl --json`.
# Regra central: BOM exige prova. Sem autoavaliação aprovada e sem pelo menos um
# indicador de defeito ou desgaste, o resultado é "NÃO FOI POSSÍVEL AVALIAR".
# Os limites estão explicados em linux/README.md; mude os dois juntos.

def limites: {
  realocados_trocar: 50,   # só HD: em SSD, a troca segue o desgaste e o limite do fabricante
  pendentes_trocar: 10,
  desgaste_atencao: 80,
  desgaste_trocar: 100,
  temperatura_hd: 60,
  temperatura_ssd: 70
};

def atributos: [.ata_smart_attributes.table[]?];

# Usa o começo do texto: em alguns modelos o valor bruto junta vários contadores num
# número só, e o smartctl separa o contador principal no texto, como "10 (3 5)".
def contador: (.raw.string // "") | capture("^(?<n>[0-9]+)")? | .n | tonumber;

# O nome também é conferido, porque o mesmo número de atributo muda de sentido entre fabricantes.
def valor($nome): [atributos[] | select(.name | test($nome)) | contador] | max;

def realocados: valor("^(Reallocated_Sector_Ct|Retired_Block_Count|Reallocate_NAND_Blk_Cnt)$");
def pendentes: valor("^(Current_Pending_Sector|Pending_Sector_Count|Current_Pending_ECC_Cnt)$");
def incorrigiveis: valor("^Offline_Uncorrectable$");
def erros_relatados: valor("^(Reported_Uncorrect|Uncorrectable_Error_Cnt)$");
def erros_de_cabo: valor("^(UDMA_CRC_Error_Count|CRC_Error_Count)$");

# Porcentagem gasta da vida útil. Nos atributos, o valor normalizado é o que resta.
def desgaste:
  if .nvme_smart_health_information_log then .nvme_smart_health_information_log.percentage_used
  else
    [ (.ata_device_statistics.pages[]?.table[]?
        | select(.name == "Percentage Used Endurance Indicator" and .flags.valid) | .value),
      (atributos[]
        | select(.name | test("^(Wear_Leveling_Count|Media_Wearout_Indicator|Percent_Lifetime_Remain|SSD_Life_Left|Percent_Life_Remaining|Remaining_Lifetime_Perc)$"))
        | select(.value <= 100) | 100 - .value)
    ] | max
  end;

def eh_nvme: .device.protocol == "NVMe";
def eh_ata: .device.protocol == "ATA";
def eh_ssd: eh_nvme or .rotation_rate == 0;

def tipo:
  if eh_nvme then "SSD NVMe"
  elif eh_ata and .rotation_rate == 0 then "SSD SATA"
  elif eh_ata and (.rotation_rate // 0) > 0 then "HD"
  elif eh_ata then "Disco SATA ou IDE"
  else "Disco" end;

def motivo($nivel; $texto): {nivel: $nivel, texto: $texto};

def motivos_ata:
  limites as $l
  | (if .smart_status.passed == false
      then motivo("TROCAR"; "O próprio disco avisa que está falhando") else empty end),
    (atributos[] | select(.when_failed == "now")
      | motivo(if .flags.prefailure then "TROCAR" else "ATENÇÃO" end;
          "\(.name) está abaixo do limite do fabricante")),
    (atributos[] | select(.when_failed == "past")
      | motivo("ATENÇÃO"; "\(.name) já ficou abaixo do limite do fabricante")),
    (eh_ssd as $ssd | realocados | values | select(. > 0)
      | motivo(if ($ssd | not) and . >= $l.realocados_trocar then "TROCAR" else "ATENÇÃO" end;
          "Setores realocados: \(.)")),
    (pendentes | values | select(. > 0)
      | motivo(if . >= $l.pendentes_trocar then "TROCAR" else "ATENÇÃO" end;
          "Setores pendentes, com leitura instável: \(.)")),
    (incorrigiveis | values | select(. > 0)
      | motivo(if . >= $l.pendentes_trocar then "TROCAR" else "ATENÇÃO" end;
          "Setores que não puderam ser lidos: \(.)")),
    (erros_relatados | values | select(. > 0)
      | motivo("ATENÇÃO"; "Erros que o disco não conseguiu corrigir: \(.)")),
    (([.ata_smart_self_test_log[]?.table[0]? | values | .status.passed] | any(. == false))
      | select(.) | motivo("ATENÇÃO"; "O último autoteste do disco falhou"));

def motivos_nvme:
  .nvme_smart_health_information_log as $n
  | ($n.critical_warning // 0) as $aviso
  | def bit($b): (($aviso / $b) | floor) % 2 == 1;
    (if bit(1) then motivo("TROCAR"; "A reserva de blocos do SSD acabou") else empty end),
    (if bit(2) then motivo("ATENÇÃO"; "Temperatura fora da faixa do fabricante") else empty end),
    (if bit(4) then motivo("TROCAR"; "O SSD avisa que perdeu confiabilidade") else empty end),
    (if bit(8) then motivo("TROCAR"; "O SSD entrou em modo somente leitura") else empty end),
    (if bit(16) then motivo("TROCAR"; "Falhou a proteção do SSD contra queda de energia") else empty end),
    (if $aviso >= 32 then motivo("ATENÇÃO"; "O SSD registrou um aviso crítico (código \($aviso))") else empty end),
    (if .smart_status.passed == false and $aviso == 0
      then motivo("TROCAR"; "O próprio disco avisa que está falhando") else empty end),
    (if (bit(1) | not) and $n.available_spare != null and $n.available_spare_threshold != null
        and $n.available_spare < $n.available_spare_threshold
      then motivo("TROCAR"; "Reserva de blocos em \($n.available_spare)%, abaixo do limite") else empty end),
    ($n.media_errors | values | select(. > 0)
      | motivo("ATENÇÃO"; "Erros de leitura ou gravação que o SSD não corrigiu: \(.)"));

def motivo_desgaste:
  limites as $l
  | select(eh_ssd) | desgaste | values
  | if . >= $l.desgaste_trocar then motivo("TROCAR"; "Vida útil de gravação esgotada: \(.)% usada")
    elif . >= $l.desgaste_atencao then motivo("ATENÇÃO"; "Vida útil de gravação perto do fim: \(.)% usada")
    else empty end;

# No NVMe, quem define a faixa é o fabricante, pelo aviso crítico.
def motivo_temperatura:
  limites as $l
  | select(eh_ata)
  | (if eh_ssd then $l.temperatura_ssd else $l.temperatura_hd end) as $limite
  | .temperature.current | values | select(. >= $limite)
  | motivo("ATENÇÃO"; "Temperatura alta: \(.) °C");

# Porque o disco não pode receber BOM; vazio quando há dados suficientes.
def falta_para_avaliar:
  if .smart_support? | type == "object" and .enabled == false and .available == true
    then "O SMART está desligado neste disco"
  elif (eh_ata or eh_nvme) | not then "O disco ou o adaptador não entrega os dados de saúde"
  elif .smart_status.passed == null then "O disco não informou a própria avaliação de saúde"
  elif eh_nvme and .nvme_smart_health_information_log == null
    then "O disco não entregou o registro de saúde"
  elif eh_ata and ([realocados, pendentes, desgaste] | all(. == null))
    then "O disco não informou setores com defeito nem desgaste"
  else empty end;

def avaliar:
  [ (if eh_nvme then motivos_nvme else motivos_ata end), motivo_desgaste, motivo_temperatura ] as $motivos
  | [falta_para_avaliar] as $falta
  | { tipo: tipo,
      modelo: (.model_name // .scsi_model_name),
      serie_final: ((.serial_number // "") | if length > 4 then .[-4:] else null end),
      capacidade: (.user_capacity.bytes // .nvme_total_capacity // .nvme_namespaces[0].capacity.bytes),
      horas: .power_on_time.hours,
      temperatura: (.temperature.current | if . == 0 then null else . end),
      realocados: realocados,
      pendentes: pendentes,
      desgaste: (if eh_ssd then desgaste else null end),
      ssd: eh_ssd,
      nvme: eh_nvme,
      cabo: ((erros_de_cabo // 0) > 0),
      classificacao:
        (if any($motivos[]; .nivel == "TROCAR") then "TROCAR"
         elif any($motivos[]; .nivel == "ATENÇÃO") then "ATENÇÃO"
         elif ($falta | length) > 0 then "NÃO FOI POSSÍVEL AVALIAR"
         else "BOM" end),
      motivos:
        (if ($motivos | length) > 0 then ($motivos | sort_by(.nivel != "TROCAR") | map(.texto))
         elif ($falta | length) > 0 then $falta
         else ["Nenhum sinal de defeito nos dados do disco"] end) };

def tamanho:
  if . == null or . == 0 then "não informada"
  elif . >= 1e12 then "\((. / 1e11 | round) / 10) TB" | sub("[.]"; ",")
  else "\(. / 1e9 | round) GB" end;

def informado($unidade): if . == null then "não informado" else "\(.)\($unidade)" end;

def linha($rotulo; $valor; $unidade):
  # Sem avaliação, os campos vazios só fariam volume no laudo.
  if $valor == null and .classificacao == "NÃO FOI POSSÍVEL AVALIAR" then empty
  else "  \($rotulo): \($valor | informado($unidade))" end;

def laudo($disco):
  "\($disco): \(.modelo // "modelo não informado")",
  "  Resultado: \(.classificacao)",
  (.motivos[] | "  Motivo: \(.)"),
  "  Tipo: \(.tipo)",
  "  Capacidade: \(.capacidade | tamanho)",
  linha("Final do número de série"; .serie_final; ""),
  linha("Horas de uso"; .horas; " h"),
  linha("Temperatura"; .temperatura; " °C"),
  (if .nvme then empty else
    linha("Setores realocados"; .realocados; ""),
    linha("Setores pendentes"; .pendentes; "") end),
  (if .ssd then linha("Vida útil usada"; .desgaste; "%") else empty end),
  (if .cabo then "  Observação: houve erros de comunicação. Confira o cabo e o conector." else empty end);

if $formato == "laudo" then
  avaliar
  # O modelo e o tamanho vistos pelo Linux identificam o disco que não respondeu ao smartctl.
  | .modelo //= ($modelo | select(. != "") // null)
  | .capacidade //= ($bytes | tonumber? // null)
  | laudo($disco) else avaliar end
