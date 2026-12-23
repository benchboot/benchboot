# Roteiro de testes do protótipo

Objetivo: provar, em máquinas reais da bancada, que o sistema Live testa **GPU, bateria e
fonte**, e decidir o que fica no WinPE e o que vai para o Linux Live.

## Máquinas mínimas

| # | Tipo | Por quê |
| --- | --- | --- |
| 1 | Desktop com GPU NVIDIA dedicada | Driver NVIDIA no WinPE; sensores de tensão da fonte |
| 2 | Desktop ou notebook com GPU AMD | Driver AMD no WinPE |
| 3 | Notebook só com Intel integrada | Driver Intel e bateria |
| 4 | Notebook com bateria visivelmente gasta | Confirmar que o laudo acusa desgaste |
| 5 | Máquina com Secure Boot ligado | Boot pelo Ventoy com a chave registrada |

## Antes da bancada: VM

Inicie a ISO na [VM de testes](../tools/vm-testes/README.md), em UEFI e em BIOS. Ela mostra cedo
se a ISO inicia e se os menus funcionam, mas não substitui os testes abaixo.

## Checklist por máquina

Anotar ✓ / ✗ e observações. Laudos ficam na pasta `Laudos` do pendrive.

### Boot
- [ ] Menu do Ventoy aparece com os nomes BenchBoot (BIOS e UEFI)
- [ ] Boot com Secure Boot ligado (após *Enroll key*)
- [ ] WinPE abre com Explorer, menu Iniciar e rede funcionando
- [ ] Linux Live inicia sozinho em 5 segundos e abre na área de trabalho com o atalho *BB Diag*
- [ ] Linux: o atalho *BB Diag* abre sem aviso de aplicativo não confiável
- [ ] Linux: depois de 30 minutos parado, a tela não pede senha

### GPU
- [ ] WinPE: `Info-Sistema.ps1` mostra o nome real da GPU (não "Basic Display")
- [ ] WinPE: GPU-Z lê clock, temperatura e memória
- [ ] WinPE: FurMark 2 roda 10 min em tela cheia
- [ ] Linux: opção 4 mostra o renderizador real (não llvmpipe)
- [ ] Linux: opção 5 roda 10 min sem queda

### Bateria
- [ ] WinPE: `Laudo-Bateria.ps1` encontra a bateria e calcula a saúde
- [ ] WinPE: BatteryInfoView mostra capacidade de fábrica, atual e ciclos
- [ ] Linux: opção 2 gera o laudo com BOA / DESGASTADA / TROCAR
- [ ] Teste de descarga de 30 min (WinPE ou Linux) gera autonomia estimada
- [ ] Os três números (WinPE, BatteryInfoView, Linux) batem entre si (±3%)

### Fonte
- [ ] Linux: opção 7 mostra tensões 12 V / 5 V / 3,3 V no log (em desktop)
- [ ] Linux: carga CPU + GPU por 15 min sem desligar
- [ ] Comparar com o testador de fonte da bancada (quando houver)

### CPU e RAM
- [ ] WinPE: Prime95 roda 10 min
- [ ] Linux: opção 6 roda 10 min sem erro de verificação

### Disco
- [ ] Linux: opção 10 gera o laudo de um HD, de um SSD SATA e de um NVMe
- [ ] Linux: disco em adaptador USB é avaliado, ou o laudo diz que o adaptador não permite
- [ ] Linux: pendrive aparece como NÃO FOI POSSÍVEL AVALIAR, nunca como BOM
- [ ] Modelo, horas e temperatura batem com o CrystalDiskInfo ou o GSmartControl

## Critério de decisão

| Resultado | Decisão |
| --- | --- |
| GPU 3D funciona no WinPE nas máquinas 1, 2 e 3 | WinPE é o caminho principal; Linux fica como reserva |
| GPU 3D falha no WinPE em alguma marca | Teste de GPU passa a ser oficial no Linux Live |
| Bateria não aparece no WinPE | Laudo de bateria oficial no Linux Live |
| Tensões não aparecem em nenhum dos dois | Teste de fonte = carga + testador físico de bancada |
