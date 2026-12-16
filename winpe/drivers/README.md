# Drivers para o WinPE

Esta pasta não é versionada (só este README). Quem faz o build baixa os drivers dos sites
oficiais, extrai e coloca em `winpe/drivers/x64/<fabricante>/`. O `build.ps1` copia tudo
para `Workbench\Drivers\x64` do PhoenixPE, e o script *Driver Integration* injeta no WinPE.

| Pasta | De onde baixar | Como extrair |
| --- | --- | --- |
| `x64/nvidia` | <https://www.nvidia.com/pt-br/drivers/> (Game Ready ou Studio, Windows 11 64-bit) | Abrir o `.exe` com 7-Zip e extrair; usar a pasta `Display.Driver` |
| `x64/amd` | <https://www.amd.com/pt/support/download/drivers.html> (Adrenalin) | Rodar o instalador até ele extrair em `C:\AMD\...` e cancelar; copiar a pasta com os `.inf` |
| `x64/intel-gpu` | <https://www.intel.com.br/content/www/br/pt/download-center/home.html> (Intel Arc & Iris Xe Graphics) | Baixar a versão `.zip` ou extrair o `.exe` com 7-Zip |
| `x64/rede` | Intel/Realtek (sites oficiais) | Pastas com `.inf` |
| `x64/armazenamento` | Intel RST/VMD (site da Intel) | Pastas com `.inf` (o PhoenixPE também tem script próprio para RST) |

Observações:

- Driver de vídeo completo deixa a ISO bem maior (NVIDIA + AMD + Intel somam ~2 GB). Se
  ficar grande demais, a alternativa é carregar os drivers de vídeo de uma pasta no pendrive
  sob demanda, em vez de embutir no `boot.wim`. Vamos decidir isso no protótipo.
- Nunca usar pacotes de drivers de terceiros "all-in-one" de origem desconhecida.
