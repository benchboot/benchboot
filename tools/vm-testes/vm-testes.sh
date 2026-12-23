#!/usr/bin/env bash
# VM só para testar ISOs e pendrives virtuais do BenchBoot, com Podman e sem root.
# Ajuda: ./tools/vm-testes/vm-testes.sh ajuda
set -euo pipefail

AQUI="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PASTA="${BB_VM_PASTA:-$HOME/VMs/benchboot-testes}"
PORTA="${BB_VM_PORTA:-8010}"
IMAGEM=localhost/benchboot-vm-testes
NOME=benchboot-vm-testes

ajuda() {
  cat <<TXT
Uso: vm-testes.sh <comando>

  criar                          Monta a imagem, os discos virtuais e o pendrive "laudos"
  iniciar [opções] [arquivo.iso] Liga a VM e mostra o endereço da tela
      --bios                     Inicia em BIOS (o padrão é UEFI)
      --iso-usb                  Apresenta a ISO como pendrive, e não como DVD
      --pendrive <nome>          Conecta um pendrive virtual (pode repetir)
      --boot-pendrive            Inicia pelo primeiro --pendrive
      --memoria <MB> --cpus <n>  Padrão: 4096 e 2
  parar                          Desliga a VM na hora, como tirar da tomada
  estado                         Mostra se a VM está ligada
  pendrive <nome> <tamanho> [--vazio]
                                 Cria um pendrive em FAT32, ou sem formatar (ex.: loja 16G --vazio)
  laudos [nome]                  Copia os laudos do pendrive para a pasta da VM (VM desligada)
  nvme-aviso <0-31>              Simula um aviso crítico no NVMe com a VM ligada (0 limpa)

Pasta da VM: $PASTA   (mude com BB_VM_PASTA)
Porta da tela: $PORTA   (mude com BB_VM_PORTA)
TXT
}

erro() { echo "$*" >&2; exit 1; }
ligada() { [[ "$(podman inspect -f '{{.State.Running}}' "$NOME" 2>/dev/null)" == true ]]; }
exigir_desligada() { ! ligada || erro "Desligue a VM antes: vm-testes.sh parar"; }
nome_valido() { [[ "$1" =~ ^[a-z0-9][a-z0-9-]*$ ]] || erro "Nome de pendrive inválido: use letras minúsculas, números e hífen."; }

# --userns=keep-id: os arquivos criados ficam no nome de quem rodou o script.
no_conteiner() {
  podman run --userns=keep-id --user "$(id -u):$(id -g)" --cap-drop=all \
    --security-opt=no-new-privileges --read-only --tmpfs /tmp \
    --volume "$PASTA:/dados" "$@"
}

# Só mostra o endereço quando a página da tela já responde.
esperar_tela() {
  local i resposta
  for ((i = 0; i < 30; i++)); do
    ligada || erro "A VM desligou ao iniciar. Confira a memória livre e as opções usadas."
    resposta=""
    { exec 3<>"/dev/tcp/127.0.0.1/$PORTA" && printf 'GET /vnc.html HTTP/1.0\r\n\r\n' >&3 && read -r -t 2 resposta <&3; } 2>/dev/null || true
    { exec 3>&-; } 2>/dev/null || true
    sleep 1
    # Confere de novo se está ligada: a página responde antes de o QEMU recusar alguma opção.
    if [[ "$resposta" == *" 200 "* ]] && ligada; then return 0; fi
  done
  erro "A tela da VM não respondeu em $PORTA. Veja: podman logs $NOME"
}

preparar_pastas() { mkdir -p "$PASTA"/{discos,pendrives,isos,laudos}; }

criar() {
  exigir_desligada
  preparar_pastas
  podman build --tag "$IMAGEM" ${BB_VM_IMAGEM_BASE:+--build-arg "IMAGEM_BASE=$BB_VM_IMAGEM_BASE"} "$AQUI"
  no_conteiner --rm "$IMAGEM" preparar
  [[ -e "$PASTA/pendrives/laudos.img" ]] || no_conteiner --rm "$IMAGEM" pendrive laudos 4G fat32
  echo "VM criada em $PASTA"
}

iniciar() {
  local iso="" firmware=uefi boot=iso memoria=4096 cpus=2 p
  local -a pendrives=() extras=()
  while (($#)); do
    case "$1" in
      --bios) firmware=bios ;;
      --iso-usb) boot="iso-usb" ;;
      --boot-pendrive) boot=pendrive ;;
      --pendrive|--memoria|--cpus)
        [[ -n "${2:-}" ]] || erro "Falta o valor de $1"
        case "$1" in --pendrive) pendrives+=("$2") ;; --memoria) memoria=$2 ;; --cpus) cpus=$2 ;; esac
        shift ;;
      -*) erro "Opção desconhecida: $1" ;;
      *) iso=$1 ;;
    esac
    shift
  done
  ligada && erro "A VM já está ligada: http://127.0.0.1:$PORTA/vnc.html"
  podman image exists "$IMAGEM" || erro "Crie a VM antes: vm-testes.sh criar"
  [[ "$memoria" =~ ^[0-9]+$ && "$cpus" =~ ^[0-9]+$ ]] || erro "Memória e CPUs precisam ser números."
  [[ -n "$iso" || "$boot" == pendrive ]] || erro "Informe a ISO, ou use --boot-pendrive com --pendrive."
  [[ "$boot" != pendrive || ${#pendrives[@]} -gt 0 ]] || erro "--boot-pendrive precisa de um --pendrive."
  for p in "${pendrives[@]}"; do
    nome_valido "$p"
    [[ -f "$PASTA/pendrives/$p.img" ]] || erro "Pendrive não encontrado: $PASTA/pendrives/$p.img"
  done
  if [[ -n "$iso" ]]; then
    [[ -f "$iso" ]] || erro "ISO não encontrada: $iso"
    extras+=(--mount "type=bind,source=$(realpath "$iso"),target=/iso/teste.iso,readonly")
  fi
  if [[ -r /dev/kvm && -w /dev/kvm ]]; then extras+=(--device /dev/kvm --group-add keep-groups)
  else echo "Sem acesso ao /dev/kvm: a VM vai ficar bem lenta."; fi

  no_conteiner --rm --detach --name "$NOME" --publish "127.0.0.1:$PORTA:6080" \
    --env VM_FIRMWARE="$firmware" --env VM_BOOT="$boot" --env VM_MEMORIA="$memoria" \
    --env VM_CPUS="$cpus" --env VM_PENDRIVES="${pendrives[*]}" "${extras[@]}" "$IMAGEM" ligar >/dev/null
  esperar_tela
  echo "Tela da VM: http://127.0.0.1:$PORTA/vnc.html?autoconnect=1&resize=scale"
}

case "${1:-ajuda}" in
  criar) criar ;;
  iniciar) shift; iniciar "$@" ;;
  parar) if ligada; then podman stop --time 10 "$NOME" >/dev/null; echo "VM desligada."; else echo "A VM já estava desligada."; fi ;;
  estado) if ligada; then echo "Ligada: http://127.0.0.1:$PORTA/vnc.html"; else echo "Desligada"; fi ;;
  pendrive)
    [[ $# -ge 3 ]] || erro "Uso: vm-testes.sh pendrive <nome> <tamanho> [--vazio]"
    nome_valido "$2"
    [[ "$3" =~ ^[0-9]+[MG]$ ]] || erro "Tamanho inválido: use, por exemplo, 16G."
    preparar_pastas
    no_conteiner --rm "$IMAGEM" pendrive "$2" "$3" "$([[ "${4:-}" == --vazio ]] && echo vazio || echo fat32)"
    echo "Pendrive criado: $PASTA/pendrives/$2.img" ;;
  laudos)
    exigir_desligada; nome_valido "${2:-laudos}"
    no_conteiner --rm "$IMAGEM" laudos "${2:-laudos}"
    echo "Laudos copiados para $PASTA/laudos/Laudos" ;;
  nvme-aviso)
    [[ "${2:-}" =~ ^([0-9]|[12][0-9]|3[01])$ ]] || erro "Use um número de 0 a 31."
    ligada || erro "A VM está desligada."
    podman exec "$NOME" vm nvme-aviso "$2"
    echo "Aviso crítico do NVMe: $2" ;;
  ajuda|-h|--help) ajuda ;;
  *) ajuda >&2; exit 2 ;;
esac
