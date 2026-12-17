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
