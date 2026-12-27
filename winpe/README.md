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
| `benchboot/scripts/BenchBoot-Toolkit.script` | Protege os discos internos na imagem, copia os scripts BenchBoot para o WinPE e cria atalhos no menu Iniciar |
| `benchboot/scripts/BenchBoot/Proteger-Discos.ps1` | Confere e bloqueia os discos internos na inicialização e mostra o resultado |
| `benchboot/scripts/BenchBoot/Liberar-Disco.ps1` | Libera um disco escolhido pelo técnico, com confirmação |
| `benchboot/scripts/BenchBoot/Discos.ps1` | Funções usadas pelos dois acima e pelos laudos |
| `benchboot/scripts/BenchBoot/Laudo-Bateria.ps1` | Laudo de bateria (fábrica x atual, desgaste, ciclos) e teste de descarga |
| `benchboot/scripts/BenchBoot/Info-Sistema.ps1` | Resumo do equipamento para a OS; avisa quando a GPU está no driver básico |
| `benchboot/scripts/BatteryInfoView.script` | Integra o BatteryInfoView (NirSoft), baixado do site oficial |
| `drivers/` | Onde colocar os drivers de vídeo/rede/armazenamento extraídos (não versionado) |

## Discos internos

O BB Live não deve alterar os discos do equipamento. Por padrão, o WinPE liga todos eles ao
iniciar, então a proteção tem duas camadas:

1. **Na imagem:** a [política de discos 4](https://learn.microsoft.com/windows-hardware/manufacture/desktop/winpe-storage-area-network--san--policy)
   deixa os discos internos desligados desde o início. Também não há arquivo de paginação.
2. **Na inicialização:** antes da área de trabalho, o `Proteger-Discos.ps1` desliga o que tiver
   escapado e bloqueia a gravação. Depois, mostra a situação de cada disco. A janela fecha sozinha
   se estiver tudo certo e fica aberta se algum disco não foi protegido.

Os laudos vão para a pasta `Laudos` do pendrive do BenchBoot, em qualquer partição dele. Sem o
pendrive, ficam na memória, com um aviso.

Para instalar o Windows, trocar uma senha ou recuperar arquivos, use **BenchBoot > Discos >
Liberar um disco interno**. Só o disco escolhido é liberado, até desligar ou até usar
**Proteger discos internos**.

Limites:

- Discos ligados por USB não são bloqueados.
- Um disco liberado pode ser alterado pelo Windows Live e pelas ferramentas.
- A janela avisa quando um disco já estava ligado antes da conferência. Nesse caso, ele pode ter
  sido alterado.
- A proteção ainda não foi testada num BB Live gerado nem em disco real. Veja
  [`../docs/roteiro-de-testes.md`](../docs/roteiro-de-testes.md).

## GPU no WinPE

O WinPE comum só tem o driver de vídeo básico, sem 3D. Para o FurMark 2, OCCT e GPU-Z
funcionarem, o build precisa de:

1. Script **Components > DirectX** marcado.
2. Drivers NVIDIA, AMD e Intel extraídos em `winpe/drivers/x64` (ver [`drivers/README.md`](drivers/README.md)).
3. Script **Drivers > Driver Integration** marcado, com **Load Drivers At Startup**.

Isso é o que o protótipo precisa provar. Roteiro em [`../docs/roteiro-de-testes.md`](../docs/roteiro-de-testes.md).
