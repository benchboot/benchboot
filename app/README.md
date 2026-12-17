# App montador do pendrive (BenchBoot)

App de Windows que prepara o pendrive de atendimento: instala o Ventoy, baixa as ISOs dos
Releases, confere o SHA-256 e grava o menu BenchBoot. Plano aprovado em 16/12/2026.

## Estrutura (Clean Architecture)

| Projeto | Papel | Pode referenciar |
| --- | --- | --- |
| `src/BenchBoot.Dominio` | Regras do negócio, C# puro | nada |
| `src/BenchBoot.Aplicacao` | Casos de uso e portas (interfaces) | Domínio |
| `src/BenchBoot.Infraestrutura` | GitHub Releases, discos USB, Ventoy, cache, credenciais | Aplicação |
| `src/BenchBoot.App` | Interface WPF (MVVM), roda como administrador | Aplicação, Infraestrutura |

A regra de dependência é verificada em `tests/BenchBoot.Arquitetura.Testes`:
se alguém fizer o Domínio usar disco, rede ou WPF, o build quebra.

## Rodar localmente

Requer o SDK do .NET 10 (`winget install Microsoft.DotNet.SDK.10`).

```powershell
cd app
dotnet test                                                   # todos os testes
dotnet format BenchBoot.slnx --verify-no-changes    # mesma checagem do CI
dotnet run --project src/BenchBoot.App              # abre o app (pede administrador)
```

## Regras de trabalho

- **TDD:** o teste entra antes do código, no histórico de commits do PR.
- **Clean Code:** avisos são erros, `.editorconfig` vale no build, `dotnet format` no CI.
- **Pacotes:** versões centralizadas em `Directory.Packages.props`, travadas por
  `packages.lock.json`; o CI restaura em modo travado. Atualizações chegam pelo Dependabot.
- **Esteira** (`.github/workflows/app.yml`): build e testes no Windows, cobertura,
  pacotes vulneráveis, CodeQL e varredura de segredos. A cobertura de linhas barra o merge
  abaixo de 95% no Domínio e 90% na Aplicação (`build/verificar_cobertura.py`).
- Versões, branches e commits seguem o [CONTRIBUTING.md](../CONTRIBUTING.md) (tags `app-vX.Y.Z`).
