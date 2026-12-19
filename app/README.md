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

## Rodar localmente

Requer o SDK do .NET 11 (`winget install Microsoft.DotNet.SDK.11`).

```powershell
cd app
dotnet test                                                   # todos os testes
dotnet format BenchBoot.slnx --verify-no-changes    # mesma checagem do CI
dotnet run --project src/BenchBoot.App              # abre o app (o UAC só aparece ao gravar o Ventoy)
# Sem a pasta ventoy\ e o hash embutido pelo workflow de release, o app não instala o Ventoy.
```

## Regras de trabalho

- **TDD:** o teste entra antes do código, no histórico de commits do PR.
- **Clean Code:** avisos são erros, `.editorconfig` vale no build, `dotnet format` no CI.
- **Pacotes:** versões centralizadas em `Directory.Packages.props`, travadas por
  `packages.lock.json`; o CI restaura em modo travado. Atualizações chegam pelo Dependabot.
- **Esteira** (`.github/workflows/app.yml`): build e testes no Windows, cobertura,
  pacotes vulneráveis, CodeQL e varredura de segredos. A cobertura de linhas barra o merge
  abaixo de 95% no Domínio, 90% na Aplicação e 85% na Apresentação (`build/verificar_cobertura.py`).
- Versões, branches e commits seguem o [CONTRIBUTING.md](../CONTRIBUTING.md) (tags `app-vX.Y.Z`).
