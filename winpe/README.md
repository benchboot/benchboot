# BB Live

O Windows Live do BenchBoot: WinPE com interface gráfica completa (Explorer, menu Iniciar, barra de tarefas), gerado com o
[PhoenixPE](https://github.com/PhoenixPE/PhoenixPE) (MIT) sobre o motor
[PEBakery](https://github.com/pebakery/pebakery).

## Requisitos da máquina de build

- Windows 10/11 x64, PowerShell 5.1+, executando como Administrador
- ~30 GB livres e internet
- ISO oficial do Windows 11 x64 em português:
  <https://www.microsoft.com/software-download/windows11>
- (Opcional) 7-Zip, se o release do PhoenixPE vier em `.7z`

## Passo a passo

```powershell
# na raiz do repositório
.\winpe\build.ps1 -WindowsIso D:\ISOs\Win11_x64_PTBR.iso
```

O script baixa o PhoenixPE fixado em `-PhoenixPETag`, copia a fonte do Windows, instala os
scripts BenchBoot em `Projects\MyApps\BenchBoot`, copia os drivers e abre o PEBakery.
No PEBakery, configure a fonte e os scripts conforme [`perfil-build.md`](perfil-build.md) e
clique em **Build**.

## O que é da BenchBoot aqui

| Arquivo | Função |
| --- | --- |
| `benchboot/scripts/BenchBoot-Toolkit.script` | Copia os scripts BenchBoot para o WinPE e cria atalhos no menu Iniciar |
| `benchboot/scripts/BenchBoot/Laudo-Bateria.ps1` | Laudo de bateria (fábrica x atual, desgaste, ciclos) e teste de descarga |
| `benchboot/scripts/BenchBoot/Info-Sistema.ps1` | Resumo do equipamento para a OS; avisa quando a GPU está no driver básico |
| `benchboot/scripts/BatteryInfoView.script` | Integra o BatteryInfoView (NirSoft), baixado do site oficial |
| `drivers/` | Onde colocar os drivers de vídeo/rede/armazenamento extraídos (não versionado) |

## GPU no WinPE

O WinPE comum só tem o driver de vídeo básico, sem 3D. Para o FurMark 2, OCCT e GPU-Z
funcionarem, o build precisa de:

1. Script **Components > DirectX** marcado.
2. Drivers NVIDIA, AMD e Intel extraídos em `winpe/drivers/x64` (ver [`drivers/README.md`](drivers/README.md)).
3. Script **Drivers > Driver Integration** marcado, com **Load Drivers At Startup**.

Isso é o que o protótipo precisa provar. Roteiro em [`../docs/roteiro-de-testes.md`](../docs/roteiro-de-testes.md).
