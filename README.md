# BenchBoot

Pendrive de serviço da assistência técnica BenchBoot: um único pendrive que dá boot em
BIOS e UEFI (com Secure Boot) e traz:

- **BB Live**: ambiente Windows Live com interface gráfica completa, baseado no
  [PhoenixPE](https://github.com/PhoenixPE/PhoenixPE) (MIT) e no Windows ADK, com as
  ferramentas de diagnóstico, backup, recuperação, senhas e navegador.
- **Linux Live de diagnóstico (BB Diag)**: Debian Live com drivers de vídeo abertos, para
  testes de GPU, bateria e fonte quando o WinPE não der conta.
- **ISOs avulsas** (instalação do Windows, Clonezilla, GParted, Memtest86+ etc.).
- **Ventoy** como motor de boot, com menu e tema da BenchBoot.

> Regra do projeto: nenhum software pirata ou "ativado". Entram apenas ferramentas livres,
> gratuitas com uso comercial permitido, ou pagas com licença comprada pela BenchBoot.
> Binários de terceiros **nunca** são versionados aqui: os scripts baixam da fonte oficial
> durante o build.

## Estrutura

| Pasta | Conteúdo |
| --- | --- |
| `winpe/` | Build do WinPE: script de preparação (PowerShell), scripts PEBakery da BenchBoot, perfil de build |
| `linux/` | Build do Linux Live de diagnóstico (Debian `live-build`) e o utilitário `bb-diag` |
| `ventoy/` | `ventoy.json` com menu, nomes amigáveis e tema |
| `tools/` | `manifest.json` (catálogo), scripts para publicar e baixar ISOs dos Releases |
| `isos/` | Lista das ISOs de terceiros espelhadas nos Releases |
| `.github/workflows/` | Build do Linux Live e espelhamento das ISOs de terceiros |
| `docs/` | Arquitetura e roteiro de testes do protótipo |

## Como gerar

1. **WinPE** (numa máquina Windows 10/11 x64): veja [`winpe/README.md`](winpe/README.md).
2. **Linux Live** (numa máquina ou VM Debian/Ubuntu): veja [`linux/README.md`](linux/README.md).
3. **Pendrive**: instale o Ventoy, rode `tools/baixar-isos.ps1` para baixar as ISOs dos
   Releases e copie `ventoy/ventoy/` para `/ventoy/`. Veja [`ventoy/README.md`](ventoy/README.md).

As ISOs ficam nos **Releases** do GitHub (nunca no Git). Como publicar e baixar:
[`docs/releases.md`](docs/releases.md).

## Status

Protótipo (etapa 2). O objetivo agora é provar, em máquinas reais, que os testes de GPU,
bateria e fonte funcionam no sistema Live. Roteiro em [`docs/roteiro-de-testes.md`](docs/roteiro-de-testes.md).

Documentos de planejamento:
- [Arquitetura e decisões](docs/arquitetura.md)
- [Catálogo de ferramentas](tools/manifest.json)
- [Como contribuir: versões, branches e commits](CONTRIBUTING.md)
