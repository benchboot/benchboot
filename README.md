# BenchBoot

**O pendrive de serviço da assistência técnica, em código aberto.**
Um único pendrive que dá boot em qualquer PC (BIOS ou UEFI, com Secure Boot) e reúne um
Windows Live com interface gráfica, um Linux de diagnóstico de hardware e as ferramentas
de recuperação que um técnico usa no dia a dia. Só com software livre, gratuito com uso
comercial permitido ou licenciado.

[![App: build e testes](https://github.com/benchboot/benchboot/actions/workflows/app.yml/badge.svg)](https://github.com/benchboot/benchboot/actions/workflows/app.yml)
[![Página do projeto](https://github.com/benchboot/benchboot/actions/workflows/pages.yml/badge.svg)](https://github.com/benchboot/benchboot/actions/workflows/pages.yml)
[![Espelhar ISOs](https://github.com/benchboot/benchboot/actions/workflows/espelhar-isos.yml/badge.svg)](https://github.com/benchboot/benchboot/actions/workflows/espelhar-isos.yml)
[![OpenSSF Scorecard](https://api.scorecard.dev/projects/github.com/benchboot/benchboot/badge)](https://scorecard.dev/viewer/?uri=github.com/benchboot/benchboot)

[![Licença: MIT](https://img.shields.io/github/license/benchboot/benchboot)](LICENSE)
[![Último Release](https://img.shields.io/github/v/release/benchboot/benchboot)](https://github.com/benchboot/benchboot/releases)
[![.NET 11](https://img.shields.io/badge/.NET-11-512BD4)](app/README.md)

Site do projeto: <https://benchboot.com/>

> **Status: protótipo.** Os builds ainda estão sendo validados em máquinas reais
> ([roteiro de testes](docs/roteiro-de-testes.md)). Não use em produção antes da `v1.0.0`.

## O que vem no pendrive

| Item | O que é | Para que serve |
| --- | --- | --- |
| **BB Live** | Windows Live com Explorer, menu Iniciar e barra de tarefas, gerado com o [PhoenixPE](https://github.com/PhoenixPE/PhoenixPE) | Diagnóstico, backup, recuperação de arquivos e de contas, com as ferramentas de Windows que o técnico já conhece |
| **Linux Live de diagnóstico** | Debian 13 Live com o utilitário `bb-diag` | Testes de GPU, bateria, fonte, CPU e RAM, com laudos gravados no pendrive |
| **ISOs de terceiros** | Clonezilla, Rescuezilla, GParted e Memtest86+ | Clonagem, imagem de disco, partições e teste de memória |
| **Instalação do Windows** | ISOs oficiais do Windows 10 e 11, baixadas direto da Microsoft | Formatação e reinstalação |
| **Ventoy** | Motor de boot, sem modificações | Menu único para todas as ISOs, com Secure Boot |
| **App montador** *(em desenvolvimento)* | App de Windows | Prepara o pendrive com um clique: instala o Ventoy, baixa as ISOs e confere os hashes |

## O app montador (prévia do design)

> As telas abaixo são do **protótipo de design aprovado**, com dados de exemplo. O app está
> em desenvolvimento em [`app/`](app/) e a versão final pode mudar.

O técnico escolhe o pendrive, marca o que vai nele e o app faz o resto: instala o Ventoy,
baixa as imagens (ou usa o cache local), confere o SHA-256 de cada uma antes de copiar e
grava o menu BenchBoot.

![Tela inicial: pendrives conectados, versão publicada e cache local](site/imagens/app/1-inicio.webp)

| | |
| --- | --- |
| ![Passo 1: escolher o pendrive, com confirmação antes de apagar](site/imagens/app/2-pendrive.webp) | ![Passo 2: escolher o que vai no pendrive](site/imagens/app/3-conteudo.webp) |
| **1. Pendrive**: só pendrives USB aparecem, e apagar exige confirmação | **2. Conteúdo**: BenchBoot, Windows oficial e ferramentas de terceiros, com o espaço calculado |
| ![Passo 3: montagem com progresso e conferência de hash](site/imagens/app/4-montagem.webp) | ![Passo 4: pendrive pronto, com o resumo da verificação](site/imagens/app/5-pronto.webp) |
| **3. Montagem**: nenhum arquivo vai para o pendrive antes de ter o hash conferido | **4. Pronto**: resumo do menu de boot e da verificação |

## Princípios

- **Nada pirata ou "ativado".** Entram só ferramentas livres, gratuitas com uso comercial
  permitido ou pagas com licença financiada pela comunidade técnica. O catálogo, com a licença e a
  decisão de cada ferramenta, está em [`tools/manifest.json`](tools/manifest.json).
- **Nenhum binário de terceiros no Git.** Os scripts baixam cada ferramenta da fonte
  oficial na hora do build.
- **Tudo conferido.** Cada ISO publicada tem SHA-256, e o script de download recusa
  arquivos sem hash ou com hash diferente.
- **Builds rastreáveis.** O que é gerado no GitHub Actions sai daqui, deste código, e pode
  ser conferido pelo hash e pelo histórico dos workflows.

## Como montar um pendrive (hoje)

Enquanto o app montador não fica pronto, a montagem é manual, num PC com Windows:

1. Instale o [Ventoy](https://github.com/ventoy/Ventoy/releases) no pendrive, com
   **Suporte Secure Boot** ligado. Isso apaga o pendrive.
2. Baixe as ISOs dos [Releases](https://github.com/benchboot/benchboot/releases)
   para a raiz do pendrive, com o hash conferido:

   ```powershell
   .\tools\baixar-isos.ps1 -Destino E:\
   .\tools\baixar-windows.ps1 -Destino E:\ -Windows 11
   ```

3. Copie a pasta [`ventoy/ventoy/`](ventoy/) deste repositório para `E:\ventoy\`.
4. Crie a pasta `Laudos` na raiz do pendrive.

Passo a passo completo em [`ventoy/README.md`](ventoy/README.md) e
[`docs/releases.md`](docs/releases.md).

## Como gerar as imagens

| Imagem | Onde gerar | Guia |
| --- | --- | --- |
| BB Live | Windows 10/11 x64, com a ISO oficial do Windows 11 | [`winpe/README.md`](winpe/README.md) |
| Linux Live de diagnóstico | Debian 13 ou Ubuntu 24.04+, ou pelo workflow do GitHub Actions | [`linux/README.md`](linux/README.md) |
| App montador | Windows com .NET 11 SDK | [`app/README.md`](app/README.md) |

A ISO do WinPE pronta **não é distribuída publicamente**: ela contém arquivos da mídia do
Windows, drivers de fabricantes e programas com termos próprios que não permitem
redistribuição. Quem quiser usá-la gera a própria com `winpe/build.ps1`.

## Estrutura do repositório

| Pasta | Conteúdo |
| --- | --- |
| [`winpe/`](winpe/) | Build do WinPE: script de preparação, scripts PEBakery da BenchBoot e perfil de build |
| [`linux/`](linux/) | Build do Linux Live (`live-build`) e o utilitário `bb-diag` |
| [`ventoy/`](ventoy/) | `ventoy.json` com o menu do pendrive |
| [`app/`](app/) | App montador do pendrive (.NET 11, WPF, Clean Architecture) |
| [`tools/`](tools/) | Catálogo de ferramentas e scripts para publicar e baixar ISOs |
| [`isos/`](isos/) | Lista das ISOs de terceiros espelhadas nos Releases |
| [`site/`](site/) | Página do projeto no GitHub Pages |
| [`docs/`](docs/) | [Arquitetura](docs/arquitetura.md), Releases, roteiro de testes e assinatura de código |

## Versões

Seguimos [SemVer 2.0.0](https://semver.org/lang/pt-BR/). Cada produto tem a sua tag:

| Produto | Tag |
| --- | --- |
| Sistema Live (WinPE, Linux Live e configuração do Ventoy) | `vX.Y.Z` |
| App montador | `app-vX.Y.Z` |
| Espelho de ISOs de terceiros | `isos-vX.Y.Z` |

## Contribuir

Sugestões e correções são bem-vindas. Antes de abrir um PR, leia o
[`CONTRIBUTING.md`](CONTRIBUTING.md): branches `tipo/escopo-descricao`,
[Conventional Commits](https://www.conventionalcommits.org/pt-br/) em português e merge
por *squash*.

Para indicar uma ferramenta nova, abra uma issue com o nome, o site oficial e a licença.
Ferramentas que exigem licença paga para uso comercial só entram quando houver licença
financiada pela comunidade técnica.

## Segurança

Encontrou uma vulnerabilidade? **Não abra uma issue pública.** Veja como relatar em
[`SECURITY.md`](SECURITY.md).

## Licença

O código deste repositório é da Fabrintek e está sob a [licença MIT](LICENSE).
As ferramentas e ISOs de terceiros têm as próprias licenças, listadas em
[`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md). Windows é marca da Microsoft; as demais
marcas citadas pertencem aos respectivos donos.
