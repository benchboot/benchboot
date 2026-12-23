# VM de testes para ISOs e pendrives virtuais

VM só para testar ISOs do BenchBoot e pendrives virtuais. Roda em Podman, sem root, com QEMU.
A tela abre no navegador e só fica acessível no próprio PC. A VM não enxerga os discos do PC:
ela usa arquivos na pasta `~/VMs/benchboot-testes`.

## Requisitos

- Linux com Podman 4.3 ou mais novo, configurado para uso sem root
- Leitura e gravação em `/dev/kvm`. Sem isso a VM funciona, mas bem devagar
- 4 GB de RAM livres e 10 GB de disco, mais o espaço das ISOs

## Criar e usar

```bash
./tools/vm-testes/vm-testes.sh criar
./tools/vm-testes/vm-testes.sh iniciar --pendrive laudos ~/VMs/benchboot-testes/isos/BB-Diag-Linux.iso
```

O segundo comando mostra o endereço da tela, normalmente
<http://127.0.0.1:8010/vnc.html?autoconnect=1&resize=scale>.

| Para | Comando |
| --- | --- |
| Iniciar em BIOS | `iniciar --bios <iso>` |
| Apresentar a ISO como pendrive | `iniciar --iso-usb <iso>` |
| Criar um pendrive em FAT32 | `pendrive cliente 8G` |
| Criar um pendrive sem formatar | `pendrive ventoy 16G --vazio` |
| Conectar mais de um pendrive | `iniciar --pendrive laudos --pendrive cliente <iso>` |
| Iniciar por um pendrive | `iniciar --pendrive ventoy --boot-pendrive` |
| Copiar os laudos para o PC | desligue pelo menu do sistema e rode `laudos` |
| Simular defeito no NVMe | com a VM ligada, `nvme-aviso 4`; `nvme-aviso 0` limpa |
| Desligar à força | `parar` |

`ajuda` lista todas as opções. Desligue pelo menu do sistema em teste antes de copiar os laudos:
`parar` corta a energia, e o que ainda não foi gravado se perde.

## O que há na VM

| Disco | O que o laudo do BB Diag deve mostrar |
| --- | --- |
| HD de 20 GB, SATA | BOM |
| SSD de 20 GB, SATA | BOM |
| NVMe de 20 GB | BOM; TROCAR depois de `nvme-aviso 4` |
| Pendrives | NÃO FOI POSSÍVEL AVALIAR |

Os discos ocupam só o que for gravado neles. Não há como simular setores com defeito no HD ou
no SSD SATA: isso é coberto pelos testes automatizados do laudo.

## O que ela não substitui

Bateria, fonte, sensores, GPU, Secure Boot, adaptadores USB e discos reais continuam no
[roteiro de bancada](../../docs/roteiro-de-testes.md).

## Remover

Isto apaga a VM, os pendrives virtuais, as ISOs e os laudos copiados:

```bash
./tools/vm-testes/vm-testes.sh parar
podman rmi localhost/benchboot-vm-testes
rm -r ~/VMs/benchboot-testes
```
