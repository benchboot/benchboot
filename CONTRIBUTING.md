# Como contribuir

## Versões (SemVer 2.0.0)

Toda versão segue [SemVer 2.0.0](https://semver.org/lang/pt-BR/): `MAIOR.MENOR.CORREÇÃO`.

| Produto | Tag | Exemplo | Quando sobe |
| --- | --- | --- | --- |
| Sistema Live (WinPE + Linux Live + config do Ventoy) | `vX.Y.Z` | `v0.1.0` | **MAIOR**: muda o layout do pendrive ou quebra pendrives antigos · **MENOR**: ferramenta ou teste novo · **CORREÇÃO**: correções e atualização de versões de ferramentas |
| App montador do pendrive | `app-vX.Y.Z` | `app-v1.1.0-beta.1` | mesma regra, aplicada ao app |
| Espelho de ISOs de terceiros | `isos-vX.Y.Z` | `isos-v1.2.0` | Automático no workflow: **MENOR** quando `isos/terceiros.json` muda (ISO nova ou nova versão), **CORREÇÃO** quando só reespelha. **MAIOR** só manual (ISO removida) |

- Antes da 1.0.0, a API e o layout podem mudar a qualquer momento (`0.y.z`).
- Pré-lançamentos usam sufixo SemVer: `-alpha.N`, `-beta.N`, `-rc.N`.
- As ISOs ficam nos Releases dessas tags (ver [`docs/releases.md`](docs/releases.md)).

## Branches

Formato: `tipo/escopo-descricao`, tudo minúsculo em kebab-case, com número da issue
opcional logo após o tipo.

| Tipo | Uso |
| --- | --- |
| `feat` | funcionalidade nova |
| `fix` | correção de bug |
| `hotfix` | correção urgente sobre uma versão publicada |
| `refactor` | mudança de código sem mudar comportamento |
| `test` | testes |
| `docs` | só documentação |
| `ci` | workflows do GitHub Actions |
| `chore` | manutenção (dependências, configuração do repositório) |

Escopos comuns: `winpe`, `linux`, `ventoy`, `isos`, `app`, `repo`.

Exemplos: `feat/winpe-driver-nvidia`, `fix/isos-memtest-url`, `feat/42-app-login-github`,
`docs/repo-roteiro-testes`.

## Commits (Conventional Commits)

Formato: `tipo(escopo): descrição no imperativo, em português`.

```
feat(linux): adiciona teste de descarga de bateria
fix(isos): corrige URL do Memtest86+
docs(winpe): explica como extrair drivers AMD
```

Mudança que quebra compatibilidade: `feat(ventoy)!: ...` e um rodapé `BREAKING CHANGE: ...`.

## Pull requests

- Um PR por assunto, a partir de uma branch no padrão acima.
- Título do PR no formato de Conventional Commits: ele vira a mensagem do commit.
- Merge sempre por **squash**.
- A branch é apagada depois do merge.

## Como relatar um bug ou pedir uma melhoria

- Use as [issues do GitHub](https://github.com/benchboot/benchboot/issues). Antes, procure
  se já existe uma issue parecida, aberta ou fechada.
- Para bug, informe a versão (tag), o componente (BB Live, BB Diag, BB Maker, scripts),
  o modelo da máquina e da placa, se o boot foi em BIOS ou UEFI, e os passos para
  reproduzir. Se o problema foi num teste, anexe o laudo da pasta `Laudos`.
- Para melhoria, descreva o problema que ela resolve na bancada.
- **Falha de segurança não vai em issue pública**: siga o [SECURITY.md](SECURITY.md).
- Todo relato recebe resposta. Issues e PRs ficam arquivados e pesquisáveis no GitHub.
- Relatos em português ou em inglês são bem-vindos (*bug reports and comments in English
  are welcome*).

## Requisitos para aceitar uma contribuição

Todo PR passa pelos checks automáticos do GitHub Actions e pela revisão do mantenedor.
Para ser aceito, ele precisa:

- seguir as convenções de branch, commit e título acima;
- passar no build sem avisos: o app compila com `TreatWarningsAsErrors` e os analisadores
  do .NET no nível `latest-recommended` (`app/Directory.Build.props`);
- estar formatado: `dotnet format app/BenchBoot.slnx --verify-no-changes`;
- passar em todos os testes e manter a cobertura mínima por camada do app
  (Domínio 95%, Aplicação 90%);
- passar no workflow **Segurança**, que roda em todo PR: varredura de segredos (gitleaks),
  vulnerabilidades e configuração (Trivy), revisão de dependências novas e análise
  estática (CodeQL) dos workflows e do Python; e, quando o PR mexe no app, no CodeQL de
  C# e na checagem de pacotes vulneráveis;
- não trazer binário de terceiros para o repositório nem ferramenta sem licença que
  permita uso comercial (ver [`tools/manifest.json`](tools/manifest.json)).

## Testes

**Funcionalidade nova ou correção de bug entra com teste automatizado.** O app segue TDD:
o teste que falha vem antes do código.

| Parte | Como rodar os testes |
| --- | --- |
| App BB Maker (`app/`) | `dotnet test app/BenchBoot.slnx` (xUnit) |
| Painel do site (`tools/painel/`) | `python3 -m unittest` dentro de `tools/painel` |
| Laudo de disco do BB Diag (`linux/testes/`) | `python3 -m unittest discover -s linux/testes` (precisa de `jq`) |
| Sistema Live (BB Live e BB Diag) | Roteiro manual de bancada em [`docs/roteiro-de-testes.md`](docs/roteiro-de-testes.md) |
| ISOs e pendrives, antes da bancada | VM de testes em [`tools/vm-testes/`](tools/vm-testes/README.md) |

Os testes rodam no GitHub Actions em todo PR e em todo push na `main`.
