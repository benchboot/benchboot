# BB Diag

O Linux Live de diagnóstico do BenchBoot: Debian 13 (trixie) Live com XFCE, Firefox e o utilitário **BB Diag**
(`bb-diag`, atalho na área de trabalho). Cobre os testes que o BB Live (WinPE) não
consegue fazer, porque o Linux já traz drivers de vídeo abertos (AMD, Intel e nouveau para
NVIDIA) e leitura de bateria e sensores.

## O que o `bb-diag` faz

| Opção | Ferramentas | Laudo |
| --- | --- | --- |
| Inventário do equipamento | inxi, smartctl | `Inventario_<modelo>_<data>.txt` |
| Bateria: laudo de saúde | upower | capacidade atual x fábrica, ciclos, BOA / DESGASTADA / TROCAR |
| Bateria: teste de descarga | upower + glmark2 (carga constante) | CSV com energia, consumo médio e autonomia estimada |
| GPU: informações | lspci, glxinfo | avisa se estiver em renderização por software |
| GPU: estresse | glmark2 em tela cheia | detecta queda do teste, temperaturas, pontuação |
| CPU e RAM | stress-ng com verificação | erros de memória/cálculo, temperaturas |
| Fonte | stress-ng + glmark2 juntos, sensores a cada 5 s com `sync` | log de tensões; se a máquina desligar, o log fica no pendrive |
| Sensores ao vivo | s-tui | — |

Os laudos são gravados na pasta `Laudos` do pendrive (partição exFAT do Ventoy) ou, se não
houver, em `/tmp/Laudos`.

## Gerar a ISO

Numa máquina ou VM Debian 13 / Ubuntu 24.04+ com internet:

```bash
sudo apt install live-build
sudo ./linux/build.sh
# saída: out/BB-Diag-Linux.iso (~1,5 GB)
```

## Limites conhecidos

- NVIDIA recente com nouveau tem desempenho 3D baixo: o teste serve para estabilidade e
  artefatos, não para comparar desempenho. Se for preciso, dá para criar uma variante com o
  driver proprietário da NVIDIA.
- Tensões da fonte só aparecem em placas-mãe cujo chip de sensores o Linux reconhece
  (comum em desktops; raro em notebooks).
