# BB Maker

O app montador do BenchBoot. Prepara o pendrive de atendimento no Windows: instala o Ventoy, baixa as ISOs dos
Releases, confere o SHA-256 e grava o menu BenchBoot. Plano aprovado em 16/12/2026.

## Estrutura (Clean Architecture)

| Projeto | Papel | Pode referenciar |
| --- | --- | --- |
| `src/BenchBoot.Dominio` | Regras do negócio, C# puro | nada |
| `src/BenchBoot.Aplicacao` | Casos de uso e portas (interfaces) | Domínio |
| `src/BenchBoot.Infraestrutura` | GitHub Releases, discos USB, Ventoy, cache, credenciais | Aplicação |
| `src/BenchBoot.Apresentacao` | ViewModels das 5 telas (MVVM), sem WPF: testados em qualquer sistema | Aplicação |
| `src/BenchBoot.App` | XAML das telas e composição; roda como usuário comum (só o Ventoy pede elevação) | Aplicação, Apresentação, Infraestrutura |

## As telas

Início (pendrives, versão publicada, cache e histórico) → Pendrive (escolha e confirmação
digitando a letra) → Conteúdo (ISOs, espaço e download) → Montagem (Ventoy, SHA-256, cópia,
menu) → Pronto (menu de boot e conferência). O teste `BenchBoot.App.Testes` abre as cinco
telas no Windows, falha com qualquer erro de binding do XAML e salva uma imagem de cada uma
no artefato **telas** do CI.

Fontes: Manrope e JetBrains Mono (SIL OFL 1.1, licenças em `src/BenchBoot.App/Fontes`).

A regra de dependência é verificada em `tests/BenchBoot.Arquitetura.Testes`:
se alguém fizer o Domínio usar disco, rede ou WPF, o build quebra.

## Idioma

O app segue o idioma de exibição do Windows: português em Windows em português (Brasil ou Portugal),
espanhol da América Latina em Windows em qualquer espanhol (inclusive o da Espanha) e inglês nos
demais, inclusive nos idiomas ainda sem tradução. Números, datas e horas seguem o formato
regional do Windows (`3,1 GB` ou `3.1 GB`). O instalador faz o mesmo.

- Os textos de cada camada ficam em `src/<Camada>/Textos.resx` (inglês, o idioma neutro),
  `Textos.pt.resx` (português) e `Textos.es.resx` (espanhol da América Latina). Os códigos de erro
  (`disco.nao-usb`...) não mudam com o idioma.
- A classe `Textos` de cada camada é gerada: depois de mudar um `.resx`, rode
  `python3 build/gerar_textos.py` (`--conferir` só verifica). No XAML: `{x:Static t:Textos.Chave}`.
- Nova tradução: copie `Textos.resx` para `Textos.<idioma>.resx` em cada camada, traduza os valores
  sem mexer nos `{0}`, acrescente o idioma em `SatelliteResourceLanguages` (`src/Directory.Build.props`)
  e em `Idiomas` no teste `TextosTestes`.
- `tests/BenchBoot.Arquitetura.Testes/TextosTestes.cs` reprova o build se surgir texto visível fora
  dos recursos, se faltar chave num idioma ou se a classe `Textos` estiver desatualizada. Os demais
  testes rodam em pt-BR (`tests/xunit.runner.json`); os de idioma trocam com `Idioma.Usar("en-US")`.

## Rodar localmente

Requer o SDK do .NET 11 (`winget install Microsoft.DotNet.SDK.11`).

```powershell
cd app
dotnet test                                                   # todos os testes
dotnet format BenchBoot.slnx --verify-no-changes    # mesma checagem do CI
dotnet run --project src/BenchBoot.App              # abre o app (o UAC só aparece ao gravar o Ventoy)
# Sem a pasta ventoy\ e o hash embutido pelo workflow de release, o app não instala o Ventoy.
```

## Instalador

O Release traz o instalador `BB-Maker-X.Y.Z-win-x64-setup.exe` (Inno Setup) e o zip portátil.

- **Só para mim (padrão):** instala em `%LOCALAPPDATA%\Programs\BB Maker`, sem administrador.
- **Para todos os usuários:** instala em `%ProgramFiles%\BB Maker`. Só essa escolha pede
  administrador: o instalador se reabre elevado e o app, no fim, abre como o usuário.
- Atualizar é rodar a versão nova por cima: mesma pasta e mesmo modo.
- Desinstala por Configurações › Aplicativos instalados. Os dados em `%LOCALAPPDATA%\BenchBoot`
  só saem se o usuário pedir.
- Silencioso: `setup.exe /VERYSILENT /CURRENTUSER` ou `/ALLUSERS`; `/ATALHO=1` cria o atalho
  na área de trabalho; `/DIR="..."` troca a pasta.

| Arquivo | Papel |
| --- | --- |
| `instalador/BBMaker.iss` | Script do Inno Setup: telas, modos, atalhos e desinstalação |
| `instalador/Construir-Instalador.ps1` | Compila o instalador a partir do app publicado |
| `instalador/testes/` | Testes Pester: instala, confere, abre, atualiza e desinstala |
| `build/inno.json` | Versão e SHA-256 do Inno Setup, conferidos antes de usar |
| `build/Obter-Ventoy.ps1`, `build/Publicar-App.ps1` | Mesmos passos no PR e no Release |

O job **instalador** do `app.yml` roda em todo PR que mexe no app: instala numa conta local
sem administrador, instala para todos com administrador, atualiza de uma versão anterior,
abre o app instalado e desinstala, conferindo que não sobra pasta, atalho nem registro.

## Regras de trabalho

- **TDD:** o teste entra antes do código, no histórico de commits do PR.
- **Clean Code:** avisos são erros, `.editorconfig` vale no build, `dotnet format` no CI.
- **Pacotes:** versões centralizadas em `Directory.Packages.props`, travadas por
  `packages.lock.json`; o CI restaura em modo travado. Atualizações chegam pelo Dependabot.
- **Esteira** (`.github/workflows/app.yml`): build e testes no Windows, cobertura,
  pacotes vulneráveis, CodeQL e varredura de segredos. A cobertura de linhas barra o merge
  abaixo de 95% no Domínio, 90% na Aplicação e 85% na Apresentação (`build/verificar_cobertura.py`).
- Versões, branches e commits seguem o [CONTRIBUTING.md](../CONTRIBUTING.md) (tags `app-vX.Y.Z`).
