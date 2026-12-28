# Painel de desenvolvimento

Gera `painel.html`, publicado junto com a página do projeto no GitHub Pages pelo workflow
**Página do projeto** (`.github/workflows/pages.yml`): depois de cada push na `main`, de
cada esteira na `main`, de cada Release e a cada 3 horas. No mesmo passo, preenche a seção
**Versões publicadas** da página inicial (entre as marcas `progresso:inicio` e
`progresso:fim` de `site/index.html`) com a última versão de cada produto e o que está em
andamento.

O painel mostra o roteiro técnico, a última execução de cada workflow na `main` (com os
jobs), os PRs abertos, os últimos merges, os Releases de cada família de tag e a
cobertura de testes do app por camada.

## O que pode e o que não pode ir para o painel

O repositório é público, então o painel também é. Ele só usa:

- dados públicos **deste** repositório, lidos pela API REST com o token automático do
  workflow (que não enxerga nenhum outro repositório);
- o roteiro técnico em [`roteiro.json`](roteiro.json).

Não entram: valores, contratos, estratégia ou planos de negócio, e nada da infraestrutura
interna. O teste `test_roteiro_versionado_nao_tem_termo_proibido` barra o roteiro que
tiver um dos termos de `TERMOS_PROIBIDOS` (em `painel.py`), e títulos de PR com esses
termos aparecem como "título omitido". Esse tipo de acompanhamento interno fica fora deste
repositório.

A equipe é quem o GitHub informa como membro ou colaborador, mais as contas dos
mantenedores em `IDS_DA_EQUIPE` (em `painel.py`), porque a associação informada pela API
depende do token usado.

Títulos de PRs de quem não é da equipe não são reproduzidos (aparecem só como contagem),
para a página da BenchBoot não republicar texto de terceiros. Relatório de cobertura só
vem de execução de push na `main`, nunca de código de PR.

## Segurança da página

- Sem JavaScript: tudo é calculado na hora do deploy. A CSP da página é a mesma do site
  (`script-src 'none'`, sem estilo inline).
- Todo texto que vem da API é escapado; links são montados pelo número do PR ou do run.
- Só biblioteca padrão do Python, sem dependências (o fuzzing usa o Atheris à parte).
- No download do artefato de cobertura, o token não acompanha o redirecionamento para o
  armazenamento do GitHub.

## Fuzzing

`fuzz_painel.py` passa entradas aleatórias (zip e XML de cobertura, tags de Release, texto
publicado) pelas funções que leem dados da API, com o [Atheris](https://github.com/google/atheris).
O workflow **Fuzzing** roda 2 minutos em PR e push que mexem nesta pasta e 20 minutos toda
quarta. Para rodar local:

```sh
python3 -m venv /tmp/fuzz
/tmp/fuzz/bin/pip install --no-deps --only-binary :all: --require-hashes -r tools/painel/requirements-fuzz.txt
/tmp/fuzz/bin/python tools/painel/fuzz_painel.py -max_total_time=60
```

O Atheris só serve ao fuzzing; o painel continua sem dependências.

## Atualizar o roteiro

Quase nunca é preciso. Uma Issue da equipe com título `feat(escopo): ...` entra sozinha na
frente que tem esse escopo em `escopos`, e o estado vem do GitHub:

- **Planejada:** Issue aberta, sem PR.
- **Em andamento:** há PR da equipe com `Closes #n` ou `Refs #n` na descrição, e a Issue
  continua aberta ou o PR ainda não entrou.
- **Concluída:** Issue fechada como concluída. Issue descartada (*not planned*) não aparece.

Issue com termo de `TERMOS_QUE_PEDEM_REVISAO` (em `painel.py`) não entra sozinha: só depois
de revisada e citada em `roteiro.json`.

Edite `roteiro.json` só para dar um título melhor ou incluir uma Issue fora desse formato
(cite o número em `issues`), criar uma frente, ou registrar um item antigo sem Issue
(`"estado": "concluida"`).

## Rodar localmente

```bash
python3 -m unittest discover -s tools/painel -v
GITHUB_TOKEN=$(gh auth token) GITHUB_REPOSITORY=benchboot/benchboot \
  python3 -I tools/painel/painel.py /tmp/site   # antes: cp -r site /tmp/site
```
