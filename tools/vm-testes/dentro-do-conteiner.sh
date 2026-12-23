#!/usr/bin/env bash
# Roda dentro do contêiner. Quem chama é o vm-testes.sh; não use direto.
#   /dados/discos      discos virtuais internos
#   /dados/pendrives   pendrives virtuais (.img)
#   /iso/teste.iso     ISO em teste, só leitura
set -euo pipefail

DISCOS=/dados/discos
PENDRIVES=/dados/pendrives
INICIO_PARTICAO=$((1024 * 1024))   # 1 MiB

criar_pendrive() {
  local arquivo="$PENDRIVES/$1.img" tamanho=$2 parcial="$PENDRIVES/.$1.parcial"
  [[ ! -e "$arquivo" ]] || { echo "O pendrive $1 já existe." >&2; exit 1; }
  rm -f "$parcial"
  truncate -s "$tamanho" "$parcial"
  if [[ "$3" == vazio ]]; then mv "$parcial" "$arquivo"; return; fi
  # FAT32: o BB Diag grava os laudos nele e o mtools lê depois, sem montar nem usar root.
  printf 'label: dos\nstart=2048, type=c\n' | sfdisk --quiet "$parcial"
  local blocos=$(( ($(stat -c %s "$parcial") - INICIO_PARTICAO) / 1024 ))
  mkfs.fat -F 32 -n PENDRIVE --offset 2048 "$parcial" "$blocos" >/dev/null
  mv "$parcial" "$arquivo"
}

criar_discos() {
  local d
  for d in hd ssd nvme; do
    [[ -e "$DISCOS/$d.qcow2" ]] || qemu-img create -q -f qcow2 "$DISCOS/$d.qcow2" 20G
  done
}

copiar_laudos() {
  mkdir -p /dados/laudos
  mcopy -s -n -m -i "$PENDRIVES/$1.img@@$INICIO_PARTICAO" ::Laudos /dados/laudos/ \
    || { echo "O pendrive $1 não tem a pasta Laudos em FAT32." >&2; exit 1; }
}

ligar() {
  local ordem_iso=1 ordem_pendrive=2 n=0 nome
  # shellcheck disable=SC2054  # as vírgulas fazem parte das opções do QEMU
  local -a q=(
    -name "BenchBoot testes" -machine q35 -smp "$VM_CPUS" -m "$VM_MEMORIA"
    -vga virtio -display none -vnc unix:/tmp/vnc.sock
    -monitor unix:/tmp/monitor.sock,server=on,wait=off
    -device qemu-xhci,id=usb -device usb-tablet,bus=usb.0
    -nic user,model=virtio-net-pci
    -drive "file=$DISCOS/hd.qcow2,if=none,id=d_hd" -device "ide-hd,bus=ide.0,drive=d_hd,rotation_rate=7200,model=HD VIRTUAL,serial=BBTESTEHD01"
    -drive "file=$DISCOS/ssd.qcow2,if=none,id=d_ssd" -device "ide-hd,bus=ide.1,drive=d_ssd,rotation_rate=1,model=SSD VIRTUAL,serial=BBTESTESSD01"
    -drive "file=$DISCOS/nvme.qcow2,if=none,id=d_nvme" -device "nvme,id=nvme0,drive=d_nvme,serial=BBTESTENVME01"
  )
  if [[ -c /dev/kvm && -r /dev/kvm && -w /dev/kvm ]]; then q+=(-accel kvm -cpu host)
  else echo "Sem acesso ao KVM: a VM vai ficar bem lenta."; q+=(-accel tcg -cpu max); fi

  if [[ "$VM_FIRMWARE" == uefi ]]; then
    # Cópia nova a cada partida: o teste nunca herda a ordem de boot do teste anterior.
    cp /usr/share/OVMF/OVMF_VARS_4M.fd /tmp/vars.fd
    q+=(-drive "if=pflash,format=raw,readonly=on,file=/usr/share/OVMF/OVMF_CODE_4M.fd"
        -drive "if=pflash,format=raw,file=/tmp/vars.fd")
  fi

  if [[ "$VM_BOOT" == pendrive ]]; then ordem_iso=99; ordem_pendrive=1; fi
  if [[ -e /iso/teste.iso ]]; then
    q+=(-drive "file=/iso/teste.iso,if=none,id=iso,format=raw,readonly=on")
    if [[ "$VM_BOOT" == iso-usb ]]; then
      q+=(-device "usb-storage,bus=usb.0,drive=iso,bootindex=$ordem_iso")
    else
      q+=(-device "ide-cd,bus=ide.2,drive=iso,bootindex=$ordem_iso")
    fi
  fi
  for nome in $VM_PENDRIVES; do
    q+=(-drive "file=$PENDRIVES/$nome.img,if=none,id=p$n,format=raw"
        -device "usb-storage,bus=usb.0,drive=p$n,removable=on,serial=BBPEN$n,bootindex=$((ordem_pendrive + n))")
    n=$((n + 1))
  done

  websockify --web /usr/share/novnc 6080 --unix-target=/tmp/vnc.sock >/dev/null 2>&1 &
  exec qemu-system-x86_64 "${q[@]}"
}

# Muda o aviso crítico do NVMe e lê de volta, porque o monitor do QEMU não devolve código de erro.
nvme_aviso() {
  local alvo="/machine/peripheral/nvme0 smart_critical_warning" resposta
  resposta=$(printf 'qom-set %s %s\nqom-get %s\n' "$alvo" "$1" "$alvo" | socat -t 2 - UNIX-CONNECT:/tmp/monitor.sock)
  tr -d '\r' <<<"$resposta" | grep -qx "$1" || { echo "O QEMU não aceitou o aviso." >&2; exit 1; }
}

case "${1:-}" in
  preparar) criar_discos ;;
  pendrive) criar_pendrive "$2" "$3" "$4" ;;
  laudos) copiar_laudos "$2" ;;
  ligar) criar_discos; ligar ;;
  nvme-aviso) nvme_aviso "$2" ;;
  *) echo "Uso interno do vm-testes.sh" >&2; exit 2 ;;
esac
