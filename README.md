<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/marca/benchboot-horizontal-escuro.svg">
  <img src="docs/marca/benchboot-horizontal.svg" alt="BenchBoot" width="300" height="64">
</picture>

**O pendrive de serviço da assistência técnica, em código aberto.**

Um pendrive que dá boot em qualquer PC, em BIOS ou UEFI e com Secure Boot, com um Windows
Live completo, um Linux de diagnóstico de hardware e as ferramentas de recuperação do dia a
dia. Nada pirata: só software livre, gratuito para uso comercial ou licenciado.

[Site](https://benchboot.com/) ·
[Releases](https://github.com/benchboot/benchboot/releases) ·
[Arquitetura](docs/arquitetura.md) ·
[Roteiro de testes](docs/roteiro-de-testes.md) ·
[Como contribuir](CONTRIBUTING.md) ·
[Privacidade](PRIVACY.md) ·
[Assinatura de código](CODE_SIGNING_POLICY.md) ·
[English](README.en.md)

[![Licença: MIT](https://img.shields.io/badge/licen%C3%A7a-MIT-blue)](LICENSE)
[![Último Release](https://img.shields.io/github/v/release/benchboot/benchboot)](https://github.com/benchboot/benchboot/releases)
[![BB Maker: build e testes](https://github.com/benchboot/benchboot/actions/workflows/app.yml/badge.svg)](https://github.com/benchboot/benchboot/actions/workflows/app.yml)
[![Página do projeto](https://github.com/benchboot/benchboot/actions/workflows/pages.yml/badge.svg)](https://github.com/benchboot/benchboot/actions/workflows/pages.yml)
[![OpenSSF Scorecard](https://api.scorecard.dev/projects/github.com/benchboot/benchboot/badge)](https://scorecard.dev/viewer/?uri=github.com/benchboot/benchboot)

</div>

> [!WARNING]
> **Protótipo.** Os builds ainda estão sendo validados em máquinas reais. Não use em
> produção antes da `v1.0.0`.

## A família BB

| Componente | O que é | Para que serve |
| --- | --- | --- |
| <img src="docs/marca/bb-live-simbolo.svg" alt="" width="20" height="20" align="top"> **[BB Live](winpe/)** | Windows Live com Explorer, menu Iniciar e barra de tarefas, gerado com o [PhoenixPE](https://github.com/PhoenixPE/PhoenixPE) | Diagnóstico, backup, recuperação de arquivos e de contas, com as ferramentas de Windows que o técnico já conhece |
| <img src="docs/marca/bb-diag-simbolo.svg" alt="" width="20" height="20" align="top"> **[BB Diag](linux/)** | Debian 13 Live com o utilitário `bb-diag` | Testes de GPU, bateria, fonte, CPU, RAM e saúde do disco, com laudos gravados no pendrive |
| <img src="docs/marca/bb-maker-simbolo.svg" alt="" width="20" height="20" align="top"> **[BB Maker](app/)** *(em desenvolvimento)* | App de Windows | Monta o pendrive com um clique: instala o Ventoy, baixa as imagens e confere os hashes |

Junto com eles, o pendrive leva:

- **Ferramentas de terceiros:** Clonezilla, Rescuezilla, GParted e Memtest86+, espelhadas
  nos Releases com hash conferido ([lista](isos/)).
- **Instalação do Windows:** ISOs oficiais do Windows 10 e 11, baixadas direto da Microsoft.
- **[Ventoy](ventoy/)** como motor de boot, sem modificações: um menu único para todas as
  imagens, com Secure Boot.

## O que é aberto e o que é à parte

**Aberto e gratuito, inclusive para uso comercial:** BB Maker, BB Live, BB Diag e tudo o que
vai no pendrive, sob a [licença MIT](LICENSE). Não pede conta, não envia dados e os testes
rodam sem internet. Os laudos ficam na pasta `Laudos` do próprio pendrive.

**BenchBoot Cloud *(em preparação)*:** um serviço online e pago da Fabrintek, separado deste
repositório e fora da licença MIT. Ele vai reunir os laudos com a marca da loja, o histórico
de cada equipamento e o envio do laudo ao cliente. O núcleo aberto não depende dele.

## BB Maker: prévia do design

O técnico escolhe o pendrive, marca o que vai nele e o BB Maker faz o resto: instala o
Ventoy, baixa as imagens (ou usa o cache local), confere o SHA-256 de cada uma antes de
copiar e grava o menu BenchBoot.

![Tela inicial: pendrives conectados, versão publicada e cache local](site/imagens/app/1-inicio.webp)

<details>
<summary><b>Ver os quatro passos</b></summary>

| | |
| --- | --- |
| ![Passo 1: escolher o pendrive, com confirmação antes de apagar](site/imagens/app/2-pendrive.webp) | ![Passo 2: escolher o que vai no pendrive](site/imagens/app/3-conteudo.webp) |
| **1. Pendrive:** só pendrives USB aparecem, e apagar exige confirmação | **2. Conteúdo:** BenchBoot, Windows oficial e ferramentas de terceiros, com o espaço calculado |
| ![Passo 3: montagem com progresso e conferência de hash](site/imagens/app/4-montagem.webp) | ![Passo 4: pendrive pronto, com o resumo da verificação](site/imagens/app/5-pronto.webp) |
| **3. Montagem:** nenhum arquivo vai para o pendrive antes de ter o hash conferido | **4. Pronto:** resumo do menu de boot e da verificação |

</details>

> As telas são do protótipo de design aprovado, com dados de exemplo. A versão final pode
> mudar.

## Princípios

- **Nada pirata ou "ativado".** Entram só ferramentas livres, gratuitas com uso comercial
  permitido ou pagas com licença financiada pela comunidade técnica. A licença e a decisão
  de cada uma estão em [`tools/manifest.json`](tools/manifest.json).
- **Nenhum binário de terceiros no Git.** Os scripts baixam cada ferramenta da fonte
  oficial na hora do build.
- **Tudo conferido.** Cada imagem publicada tem SHA-256, e o download recusa arquivo sem
  hash ou com hash diferente.
- **Builds rastreáveis.** O que sai do GitHub Actions vem deste código e pode ser conferido
  pelo hash e pelo histórico dos workflows.

## Montar um pendrive hoje

Enquanto o BB Maker não fica pronto, a montagem é manual, num PC com Windows:

1. Instale o [Ventoy](https://github.com/ventoy/Ventoy/releases) no pendrive com
   **Suporte Secure Boot** ligado. Isso apaga o pendrive.
2. Baixe as imagens para a raiz do pendrive, com o hash conferido:

   ```powershell
   .\tools\baixar-isos.ps1 -Destino E:\
   .\tools\baixar-windows.ps1 -Destino E:\ -Windows 11
   ```

3. Copie a pasta [`ventoy/ventoy/`](ventoy/) deste repositório para `E:\ventoy\`.
4. Crie a pasta `Laudos` na raiz do pendrive.

Passo a passo completo em [`ventoy/README.md`](ventoy/README.md) e
[`docs/releases.md`](docs/releases.md).

## Gerar as imagens

| Imagem | Onde gerar | Guia |
| --- | --- | --- |
| BB Live | Windows 10/11 x64, com a ISO oficial do Windows 11 | [`winpe/README.md`](winpe/README.md) |
| BB Diag | Debian 13 ou Ubuntu 24.04+, ou pelo workflow do GitHub Actions | [`linux/README.md`](linux/README.md) |
| BB Maker | Windows com .NET 11 SDK | [`app/README.md`](app/README.md) |

> [!NOTE]
> A ISO pronta do BB Live **não é distribuída publicamente**: ela contém arquivos da mídia
> do Windows, drivers de fabricantes e programas cujos termos não permitem redistribuição.
> Quem quiser usá-la gera a própria com `winpe/build.ps1`.

## Estrutura do repositório

| Pasta | Conteúdo |
| --- | --- |
| [`winpe/`](winpe/) | BB Live: script de preparação, scripts PEBakery da BenchBoot e perfil de build |
| [`linux/`](linux/) | BB Diag: build do Linux Live (`live-build`) e o utilitário `bb-diag` |
| [`app/`](app/) | BB Maker: app de Windows (.NET 11, WPF, Clean Architecture) |
| [`ventoy/`](ventoy/) | `ventoy.json` com o menu do pendrive |
| [`tools/`](tools/) | Catálogo de ferramentas, scripts para publicar e baixar imagens e o [painel de desenvolvimento](tools/painel/) |
| [`isos/`](isos/) | Lista das ISOs de terceiros espelhadas nos Releases |
| [`site/`](site/) | Página do projeto, publicada em [benchboot.com](https://benchboot.com/) |
| [`docs/`](docs/) | [Arquitetura](docs/arquitetura.md), [Releases](docs/releases.md) e [roteiro de testes](docs/roteiro-de-testes.md) |

## Versões

Seguimos o [SemVer 2.0.0](https://semver.org/lang/pt-BR/), com uma tag por produto:

| Produto | Tag |
| --- | --- |
| Sistema Live (BB Live, BB Diag e configuração do Ventoy) | `vX.Y.Z` |
| BB Maker | `app-vX.Y.Z` |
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

O código deste repositório é da Fabrintek e está sob a
[licença MIT](LICENSE). As ferramentas e imagens de terceiros têm as próprias licenças,
listadas em [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md). Windows é marca da
Microsoft; as demais marcas citadas pertencem aos respectivos donos.
