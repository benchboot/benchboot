# Painel de desenvolvimento

Gera `painel.html`, publicado junto com a página do projeto no GitHub Pages pelo workflow
**Página do projeto** (`.github/workflows/pages.yml`): depois de cada push na `main` que
mexa no site, depois de cada esteira na `main` e a cada 3 horas.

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

Edite `roteiro.json`: cada item tem `titulo` e, quando já há trabalho, `prs` (números).
O estado vem dos PRs: todos com merge = concluída; algum aberto = em andamento; sem PR =
planejada. Use `"estado": "concluida"` só para item sem PR que já terminou.

## Rodar localmente

```bash
python3 -m unittest discover -s tools/painel -v
GITHUB_TOKEN=$(gh auth token) GITHUB_REPOSITORY=benchboot/benchboot \
  python3 -I tools/painel/painel.py /tmp/site   # copie site/estilo.css, site/icone.svg e site/fontes/ para ver
```
