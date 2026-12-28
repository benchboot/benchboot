#!/usr/bin/env python3
"""Gera o painel de desenvolvimento (painel.html) e preenche a página inicial (versões
publicadas e o que está em andamento) com dados públicos deste repositório.

Uso: python3 tools/painel/painel.py <pasta_do_site>
Variáveis: GITHUB_TOKEN (o token automático do workflow) e GITHUB_REPOSITORY.

Regras de segurança:
- Só lê a API REST do GitHub deste repositório; o token do workflow não enxerga outros.
- A página não tem script: tudo é calculado aqui, na hora do deploy.
- Todo texto vindo da API é escapado. Títulos de PR de fora da equipe não são publicados
  (aparecem só como contagem), e títulos com termo proibido são omitidos.
- Só biblioteca padrão do Python: nada a instalar, nada a auditar além deste arquivo.
"""
import html
import io
import json
import os
import re
import sys
import urllib.parse
import urllib.request
import xml.etree.ElementTree as ET
import zipfile
from datetime import datetime, timedelta, timezone
from pathlib import Path

PASTA = Path(__file__).resolve().parent
API = "https://api.github.com/"

# Assuntos que não vão para a página pública: infraestrutura interna e negócio.
TERMOS_PROIBIDOS = (
    "proxmox", "benchboot/infra", "vlan", "self-hosted", "custo", "preço", "precificação",
    "r$", "us$", "€", "faturamento", "margem", "modelo de negócio", "concorrente",
)

# Uma Issue com um destes termos não entra sozinha no roteiro: só depois de revisada e citada
# em roteiro.json. Na dúvida, fica de fora.
TERMOS_QUE_PEDEM_REVISAO = (
    "monetiz", "estratégi", "cloud", "pago", "paga", "cobrança", "cliente", "parceir", "contrato",
    "segurança", "vulnerab", "auditoria", "credencia", "token", "servidor", "infra",
)

ASSOCIACOES_DA_EQUIPE = {"OWNER", "MEMBER", "COLLABORATOR"}
# A associação informada pela API depende do token usado, então os mantenedores também são
# reconhecidos pelo id da conta, que não muda com o login.
IDS_DA_EQUIPE = {12684528}  # mendsec
LOGIN_DEPENDABOT = "dependabot[bot]"

ESTADOS = {"concluida": "Concluída", "andamento": "Em andamento", "planejada": "Planejada"}

FAMILIAS_DE_RELEASE = (
    ("v", "BB Diag"),
    ("app-v", "BB Maker"),
    ("isos-v", "ISOs de terceiros"),
)

# Metas do plano do app (app/README.md). None = sem meta de linhas (testes de integração).
CAMADAS = (
    ("Domínio", "BenchBoot.Dominio", 95),
    ("Aplicação", "BenchBoot.Aplicacao", 90),
    ("Telas (ViewModels)", "BenchBoot.App", 85),
    ("Infraestrutura", "BenchBoot.Infraestrutura", None),
)
WORKFLOW_DO_APP = ".github/workflows/app.yml"
ARTEFATO_DE_COBERTURA = "cobertura"

# Títulos como "feat(app): fulano" entram sozinhos na frente que tem o escopo "app".
TITULO_DE_FUNCIONALIDADE = re.compile(r"feat\(([a-z-]+)\)!?:\s*(\S.*)")
# "Closes #12" e "Refs #12" na descrição ligam o PR à Issue.
ISSUES_CITADAS = re.compile(r"\b(?:clos(?:e|es|ed)|fix(?:es|ed)?|resolv(?:e|es|ed)|refs?):?\s+#(\d{1,9})\b", re.I)
MAXIMO_DE_PAGINAS = 50

# Trecho de site/index.html trocado no deploy. Sem dados, fica o texto que está no arquivo.
MARCA_INICIO = "<!-- progresso:inicio -->"
MARCA_FIM = "<!-- progresso:fim -->"

SITUACOES_CI = {
    "sucesso": ("✓", "Passou"),
    "falha": ("✗", "Falhou"),
    "andamento": ("●", "Rodando"),
    "outro": ("–", "Cancelado ou ignorado"),
    "sem-dados": ("○", "Sem execução na main"),
}

SEMVER = re.compile(
    r"(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)"
    r"(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?(?:\+[0-9A-Za-z.-]+)?")


# ---------------------------------------------------------------- regras

def versao_semver(tag, prefixo):
    """Chave ordenável de uma tag `<prefixo>X.Y.Z[-pre]`, ou None fora do padrão."""
    if not tag.startswith(prefixo):
        return None
    m = SEMVER.fullmatch(tag[len(prefixo):])
    if not m:
        return None
    maior, menor, correcao, pre = m.groups()
    if pre is None:
        return (int(maior), int(menor), int(correcao), 1, ())
    ids = tuple((0, int(p), "") if p.isdigit() else (1, 0, p) for p in pre.split("."))
    return (int(maior), int(menor), int(correcao), 0, ids)


def ultima_release(releases, prefixo, estavel):
    """Maior versão por SemVer (nunca pela data). Pré-lançamento só se for mais novo."""
    publicadas = [(versao_semver(r["tag_name"], prefixo), r) for r in releases if not r.get("draft")]
    publicadas = [(v, r) for v, r in publicadas if v is not None]
    estaveis = [(v, r) for v, r in publicadas if v[3] == 1]
    maior_estavel = max(estaveis, key=lambda par: par[0], default=None)
    if estavel:
        return maior_estavel[1] if maior_estavel else None
    pres = [(v, r) for v, r in publicadas if v[3] == 0]
    if maior_estavel:
        pres = [(v, r) for v, r in pres if v > maior_estavel[0]]
    maior_pre = max(pres, key=lambda par: par[0], default=None)
    return maior_pre[1] if maior_pre else None


def da_equipe(item):
    autor = item["user"]
    return autor["type"] != "Bot" and (
        autor.get("id") in IDS_DA_EQUIPE or item["author_association"] in ASSOCIACOES_DA_EQUIPE)


def _estado_das_issues(numeros, issues):
    """Todas concluídas = concluída; alguma concluída ou com PR = em andamento."""
    situacoes = [issues[n] for n in numeros if n in issues and not issues[n]["descartada"]]
    if any(s["pr_aberto"] for s in situacoes):
        return "andamento"
    if situacoes and all(s["concluida"] for s in situacoes):
        return "concluida"
    if any(s["concluida"] or s["pr_mergeado"] for s in situacoes):
        return "andamento"
    return "planejada"


def estado_do_item(item, prs, issues=None):
    """Estado de um item do roteiro a partir das Issues (ou dos PRs) ligadas a ele."""
    if item.get("estado"):
        return item["estado"]
    if item.get("issues"):
        return _estado_das_issues(item["issues"], issues or {})
    numeros = item.get("prs") or []
    situacoes = [prs.get(n, {"state": "open", "merged": False}) for n in numeros]
    if any(s["state"] == "open" for s in situacoes):
        return "andamento"
    if situacoes and all(s["merged"] for s in situacoes if s["state"] == "closed") \
            and any(s["merged"] for s in situacoes):
        return "concluida"
    return "planejada"


def situacao_das_issues(itens):
    """{número: situação} das Issues, com os PRs da equipe que as citam.

    `itens` é a lista de /issues da API, que mistura Issues e PRs.
    """
    issues = {}
    for i in itens:
        if "pull_request" not in i:
            fechada = i["state"] == "closed"
            descartada = fechada and i.get("state_reason") in ("not_planned", "duplicate")
            issues[i["number"]] = {
                "titulo": i["title"], "equipe": da_equipe(i), "descartada": descartada,
                "concluida": fechada and not descartada, "pr_aberto": False, "pr_mergeado": False}
    for p in itens:
        if "pull_request" not in p or not da_equipe(p):
            continue
        for numero in {int(n) for n in ISSUES_CITADAS.findall(p.get("body") or "")} & issues.keys():
            if p["state"] == "open":
                issues[numero]["pr_aberto"] = True
            elif p["pull_request"].get("merged_at"):
                issues[numero]["pr_mergeado"] = True
    return issues


def itens_automaticos(frente, issues, citadas):
    """Issues `feat(escopo): ...` da equipe que o roteiro ainda não cita."""
    itens = []
    for numero, issue in sorted(issues.items()):
        m = TITULO_DE_FUNCIONALIDADE.fullmatch(issue["titulo"].strip())
        if not m or m[1] not in frente.get("escopos", []) or numero in citadas:
            continue
        if issue["equipe"] and not issue["descartada"] and pode_entrar_sozinho(issue["titulo"]):
            itens.append({"titulo": m[2][0].upper() + m[2][1:], "issues": [numero]})
    return itens


def termos_proibidos(texto):
    minusculo = texto.lower()
    return [t for t in TERMOS_PROIBIDOS if t in minusculo]


def pode_entrar_sozinho(titulo):
    minusculo = titulo.lower()
    return not termos_proibidos(titulo) and not any(t in minusculo for t in TERMOS_QUE_PEDEM_REVISAO)


def titulo_publico(titulo):
    return None if termos_proibidos(titulo) else titulo


def validar_roteiro(roteiro):
    erros = []
    for frente in roteiro.get("frentes", []):
        for item in frente.get("itens", []):
            nome = item.get("titulo") or "(sem título)"
            if not item.get("titulo"):
                erros.append(f"{frente.get('titulo')}: item sem título")
            for campo in ("prs", "issues"):
                if not all(isinstance(n, int) for n in item.get(campo, [])):
                    erros.append(f"{nome}: {campo} deve ser lista de números")
            if "estado" in item and item["estado"] not in ESTADOS:
                erros.append(f"{nome}: estado deve ser um de {sorted(ESTADOS)}")
    return erros


def separar_prs(prs):
    equipe, externos, dependencias = [], 0, 0
    for p in prs:
        if p["user"]["login"] == LOGIN_DEPENDABOT:
            dependencias += 1
        elif da_equipe(p):
            equipe.append(p)
        else:
            externos += 1
    return {"equipe": equipe, "externos": externos, "dependencias": dependencias}


def cobertura(xmls):
    """{pacote: (linhas cobertas, linhas totais)} unindo vários relatórios Cobertura."""
    linhas = {}
    for texto in xmls:
        raiz = ET.fromstring(texto)
        for pacote in raiz.iter("package"):
            nome = pacote.get("name")
            for classe in pacote.iter("class"):
                arquivo = classe.get("filename")
                for linha in classe.iter("line"):
                    chave = (nome, arquivo, linha.get("number"))
                    linhas[chave] = linhas.get(chave, False) or int(linha.get("hits", "0")) > 0
    resultado = {}
    for (nome, _, _), coberta in linhas.items():
        cobertas, total = resultado.get(nome, (0, 0))
        resultado[nome] = (cobertas + int(coberta), total + 1)
    return resultado


def xmls_do_zip(dados):
    with zipfile.ZipFile(io.BytesIO(dados)) as z:
        return [z.read(n).decode("utf-8") for n in z.namelist() if n.endswith(".xml")]


def percentual(cobertas, total):
    return round(100 * cobertas / total, 1) if total else None


def situacao_ci(run):
    if not run:
        return "sem-dados"
    if run.get("status") != "completed":
        return "andamento"
    return {"success": "sucesso", "failure": "falha"}.get(run.get("conclusion"), "outro")


def fuso_de_porto_velho():
    try:
        from zoneinfo import ZoneInfo
        return ZoneInfo("America/Porto_Velho")
    except Exception:  # sem base de fusos no sistema: Porto Velho é UTC-4 o ano todo
        return timezone(timedelta(hours=-4))


def formatar_data(valor):
    if not valor:
        return "—"
    if isinstance(valor, str):
        valor = datetime.fromisoformat(valor.replace("Z", "+00:00"))
    return valor.astimezone(fuso_de_porto_velho()).strftime("%d/%m/%Y %H:%M")


# ---------------------------------------------------------------- coleta

def _tentar(nome, funcao):
    """Uma seção com erro vira 'indisponível' sem derrubar o painel inteiro."""
    try:
        return funcao()
    except Exception as erro:  # noqa: BLE001 (o erro vai para o log do workflow)
        print(f"::warning::Painel: seção '{nome}' indisponível: {type(erro).__name__}: {erro}")
        return None


def _run_da_main(run, repo):
    """Um PR de fork vindo de uma branch chamada main também aparece em branch=main."""
    origem = (run.get("head_repository") or {}).get("full_name", repo)
    return run.get("event") != "pull_request" and origem == repo


def _coletar_ci(api, base, repo):
    workflows = api.get(f"{base}/actions/workflows?per_page=100")["workflows"]
    resultado = []
    for w in workflows:
        if w["state"] != "active" or not w["path"].startswith(".github/workflows/"):
            continue
        runs = api.get(f"{base}/actions/workflows/{w['id']}/runs?branch=main&per_page=10"
                       "&exclude_pull_requests=true")["workflow_runs"]
        run = next((r for r in runs if _run_da_main(r, repo)), None)
        jobs = api.get(f"{base}/actions/runs/{run['id']}/jobs?per_page=100")["jobs"] if run else []
        resultado.append({"nome": w["name"], "caminho": w["path"], "run": run,
                          "situacao": situacao_ci(run),
                          "jobs": [{"nome": j["name"], "situacao": situacao_ci(j)} for j in jobs]})
    return sorted(resultado, key=lambda w: w["nome"])


def _coletar_cobertura(api, base):
    workflows = api.get(f"{base}/actions/workflows?per_page=100")["workflows"]
    app = next((w for w in workflows if w["path"] == WORKFLOW_DO_APP), None)
    if not app:
        return None
    # Só push na main: o relatório nunca vem de código de PR.
    runs = api.get(f"{base}/actions/workflows/{app['id']}/runs?branch=main&event=push"
                   "&status=success&per_page=1&exclude_pull_requests=true")["workflow_runs"]
    if not runs:
        return None
    artefatos = api.get(f"{base}/actions/runs/{runs[0]['id']}/artifacts?per_page=100")["artifacts"]
    artefato = next((a for a in artefatos
                     if a["name"] == ARTEFATO_DE_COBERTURA and not a["expired"]), None)
    if not artefato:
        return None
    pacotes = cobertura(xmls_do_zip(api.baixar(f"{base}/actions/artifacts/{artefato['id']}/zip")))
    camadas = []
    for nome, pacote, meta in CAMADAS:
        cobertas, total = pacotes.get(pacote, (0, 0))
        camadas.append({"camada": nome, "percentual": percentual(cobertas, total),
                        "linhas": total, "meta": meta})
    return {"camadas": camadas, "run": runs[0]}


def _coletar_releases(api, base):
    releases = api.get(f"{base}/releases?per_page=100")
    return [{"prefixo": prefixo, "nome": nome,
             "estavel": ultima_release(releases, prefixo, estavel=True),
             "pre": ultima_release(releases, prefixo, estavel=False)}
            for prefixo, nome in FAMILIAS_DE_RELEASE]


def _coletar_historico(api, base):
    """Todas as Issues e PRs, abertos e fechados."""
    itens = []
    for pagina in range(1, MAXIMO_DE_PAGINAS + 1):
        lote = api.get(f"{base}/issues?state=all&per_page=100&page={pagina}")
        itens += lote
        if len(lote) < 100:
            return itens
    raise RuntimeError(f"mais de {MAXIMO_DE_PAGINAS} páginas de Issues")


def _contar_issues(historico):
    issues = [i for i in historico if i["state"] == "open" and "pull_request" not in i]
    bugs = [i for i in issues if any(r["name"] == "bug" for r in i.get("labels", []))]
    return {"abertas": len(issues), "bugs": len(bugs)}


def _situacao_dos_prs(api, base, abertos, fechados, roteiro):
    prs = {p["number"]: {"state": p["state"], "merged": bool(p.get("merged_at"))}
           for p in (abertos or []) + (fechados or [])}
    citados = {n for f in roteiro["frentes"] for i in f["itens"] for n in i.get("prs", [])}
    for numero in sorted(citados - prs.keys()):
        p = _tentar(f"PR {numero}", lambda n=numero: api.get(f"{base}/pulls/{n}"))
        if p:
            prs[numero] = {"state": p["state"], "merged": bool(p.get("merged_at"))}
    return prs


def _montar_roteiro(roteiro, prs, issues):
    citadas = {n for f in roteiro["frentes"] for i in f["itens"] for n in i.get("issues", [])}
    ordem = list(ESTADOS)
    frentes = []
    for f in roteiro["frentes"]:
        itens = [{**i, "estado": estado_do_item(i, prs, issues)}
                 for i in f["itens"] + itens_automaticos(f, issues, citadas)]
        frentes.append({"titulo": f["titulo"], "descricao": f.get("descricao", ""),
                        "itens": sorted(itens, key=lambda i: ordem.index(i["estado"]))})
    return frentes


def _mergeados(fechados):
    equipe = separar_prs([p for p in fechados if p.get("merged_at")])["equipe"]
    return sorted(equipe, key=lambda p: p["merged_at"], reverse=True)[:8]


def coletar(api, repo, roteiro):
    base = f"repos/{repo}"
    abertos = _tentar("PRs abertos", lambda: api.get(f"{base}/pulls?state=open&per_page=100"))
    fechados = _tentar("PRs fechados", lambda: api.get(
        f"{base}/pulls?state=closed&sort=updated&direction=desc&per_page=30"))
    prs = _situacao_dos_prs(api, base, abertos, fechados, roteiro)
    historico = _tentar("Issues", lambda: _coletar_historico(api, base))
    return {
        # Sem as Issues, o estado sairia errado: melhor dizer que está indisponível.
        "roteiro": _montar_roteiro(roteiro, prs, situacao_das_issues(historico))
        if historico is not None else None,
        "ci": _tentar("integração contínua", lambda: _coletar_ci(api, base, repo)),
        "prs": separar_prs(abertos) if abertos is not None else None,
        "mergeados": _mergeados(fechados) if fechados is not None else None,
        "issues": _contar_issues(historico) if historico is not None else None,
        "releases": _tentar("releases", lambda: _coletar_releases(api, base)),
        "cobertura": _tentar("cobertura", lambda: _coletar_cobertura(api, base)),
        "gerado_em": datetime.now(timezone.utc),
    }


# ---------------------------------------------------------------- HTML

def escapar(texto):
    return html.escape(str(texto), quote=True)


def _link(url, texto):
    return f'<a href="{escapar(url)}">{escapar(texto)}</a>'


def _indisponivel():
    return '<p class="nota">Dados indisponíveis nesta atualização. Tente de novo mais tarde.</p>'


def _etiqueta_estado(estado):
    return f'<span class="estado estado--{estado}">{ESTADOS[estado]}</span>'


def _etiqueta_ci(situacao):
    simbolo, texto = SITUACOES_CI[situacao]
    return (f'<span class="ci ci--{situacao}"><span aria-hidden="true">{simbolo}</span> '
            f'{texto}</span>')


def _resumo(dados):
    blocos = []
    if dados["roteiro"] is not None:
        itens = [i for f in dados["roteiro"] for i in f["itens"]]
        concluidos = sum(i["estado"] == "concluida" for i in itens)
        blocos.append((f"{concluidos} de {len(itens)}", "itens do roteiro concluídos"))
    if dados["prs"] is not None:
        p = dados["prs"]
        blocos.append((str(len(p["equipe"]) + p["externos"] + p["dependencias"]), "pull requests abertos"))
    if dados["ci"] is not None:
        com_dados = [w for w in dados["ci"] if w["situacao"] != "sem-dados"]
        verdes = sum(w["situacao"] == "sucesso" for w in com_dados)
        blocos.append((f"{verdes} de {len(com_dados)}", "workflows passando na main"))
    if dados["issues"] is not None:
        blocos.append((str(dados["issues"]["abertas"]), "issues abertas"))
    lis = "".join(f'<li class="numero"><strong>{escapar(v)}</strong><span>{escapar(r)}</span></li>'
                  for v, r in blocos)
    return f'<ul class="numeros" aria-label="Resumo">{lis}</ul>'


def _links_do_item(item, repo):
    return "".join(f' {_link(f"https://github.com/{repo}/{caminho}/{int(n)}", f"#{n}")}'
                   for campo, caminho in (("issues", "issues"), ("prs", "pull"))
                   for n in item.get(campo, []))


def _roteiro(dados, repo):
    if dados["roteiro"] is None:
        return _indisponivel()
    partes = []
    for frente in dados["roteiro"]:
        total = len(frente["itens"])
        feitos = sum(i["estado"] == "concluida" for i in frente["itens"])
        itens = "".join(
            f'<li>{_etiqueta_estado(i["estado"])} <span>{escapar(i["titulo"])}'
            f'{_links_do_item(i, repo)}</span></li>' for i in frente["itens"])
        partes.append(
            f'<li class="cartao frente"><h3>{escapar(frente["titulo"])}</h3>'
            f'<p>{escapar(frente["descricao"])}</p>'
            f'<p class="frente__progresso"><progress max="{total}" value="{feitos}" '
            f'aria-label="{escapar(frente["titulo"])}: {feitos} de {total}"></progress> '
            f'{feitos} de {total}</p><ul class="itens">{itens}</ul></li>')
    return f'<ul class="cartoes cartoes--largos">{"".join(partes)}</ul>'


def _ci(dados, repo):
    if dados["ci"] is None:
        return _indisponivel()
    linhas = []
    for w in dados["ci"]:
        run = w["run"]
        quando = _link(f"https://github.com/{repo}/actions/runs/{int(run['id'])}",
                       formatar_data(run["updated_at"])) if run else "—"
        jobs = "".join(f'<li>{_etiqueta_ci(j["situacao"])} {escapar(j["nome"])}</li>' for j in w["jobs"])
        detalhe = f'<ul class="jobs">{jobs}</ul>' if len(w["jobs"]) > 1 else ""
        linhas.append(f'<tr><th scope="row">{escapar(w["nome"])}{detalhe}</th>'
                      f'<td>{_etiqueta_ci(w["situacao"])}</td><td>{quando}</td></tr>')
    return ('<div class="tabela"><table><caption>Última execução de cada workflow na branch main'
            '</caption><thead><tr><th scope="col">Workflow</th><th scope="col">Situação</th>'
            f'<th scope="col">Quando</th></tr></thead><tbody>{"".join(linhas)}</tbody></table></div>')


def _linha_de_pr(p, repo, data):
    titulo = titulo_publico(p["title"])
    texto = escapar(titulo) if titulo else "<em>título omitido</em>"
    rascunho = ' <span class="etiqueta">rascunho</span>' if p.get("draft") else ""
    numero = int(p["number"])
    return (f'<tr><td>{_link(f"https://github.com/{repo}/pull/{numero}", f"#{numero}")}</td>'
            f'<td>{texto}{rascunho}</td><td>{formatar_data(p[data])}</td></tr>')


def _tabela_de_prs(prs, repo, data, rotulo):
    linhas = "".join(_linha_de_pr(p, repo, data) for p in prs)
    return ('<div class="tabela"><table><thead><tr><th scope="col">PR</th><th scope="col">Título</th>'
            f'<th scope="col">{rotulo}</th></tr></thead><tbody>{linhas}</tbody></table></div>')


def _prs_abertos(dados, repo):
    p = dados["prs"]
    if p is None:
        return _indisponivel()
    partes = [_tabela_de_prs(p["equipe"], repo, "created_at", "Aberto em")] if p["equipe"] else \
        ["<p>Nenhum PR da equipe aberto.</p>"]
    extras = []
    if p["dependencias"]:
        extras.append(f'{p["dependencias"]} atualização(ões) de dependência do Dependabot')
    if p["externos"]:
        extras.append(f'{p["externos"]} contribuição(ões) da comunidade aguardando revisão')
    if extras:
        partes.append(f'<p class="secao__intro">Além disso: {escapar("; ".join(extras))}. '
                      f'{_link(f"https://github.com/{repo}/pulls", "Ver todos no GitHub")}.</p>')
    return "".join(partes)


def _mergeados_html(dados, repo):
    if dados["mergeados"] is None:
        return _indisponivel()
    if not dados["mergeados"]:
        return "<p>Nenhum merge recente.</p>"
    return _tabela_de_prs(dados["mergeados"], repo, "merged_at", "Merge em")


def _celula_release(r, repo):
    if not r:
        return "—"
    tag = r["tag_name"]
    url = f"https://github.com/{repo}/releases/tag/{urllib.parse.quote(tag)}"
    return f'{_link(url, tag)}<br><small>{formatar_data(r.get("published_at"))}</small>'


def _releases(dados, repo):
    if dados["releases"] is None:
        return _indisponivel()
    linhas = "".join(
        f'<tr><th scope="row">{escapar(f["nome"])} <code>{escapar(f["prefixo"])}X.Y.Z</code></th>'
        f'<td>{_celula_release(f["estavel"], repo)}</td><td>{_celula_release(f["pre"], repo)}</td></tr>'
        for f in dados["releases"])
    return ('<div class="tabela"><table><thead><tr><th scope="col">Família</th>'
            '<th scope="col">Última estável</th><th scope="col">Pré-lançamento mais novo</th>'
            f'</tr></thead><tbody>{linhas}</tbody></table></div>')


def _medidor(c):
    if c["percentual"] is None:
        return "<td>Sem código medido ainda</td><td>—</td>"
    meta = c["meta"]
    atributos = f' low="{meta}" high="{meta}" optimum="100"' if meta else ""
    texto = f'{c["percentual"]:.1f}%'.replace(".", ",")
    situacao = ""
    if meta:
        situacao = " (na meta)" if c["percentual"] >= meta else " (abaixo da meta)"
    return (f'<td><meter min="0" max="100" value="{c["percentual"]}"{atributos}></meter> '
            f'{texto}{situacao}</td><td>{c["linhas"]}</td>')


def _meta(camada):
    return f"{camada['meta']}%" if camada["meta"] else "—"


def _cobertura_html(dados, repo):
    c = dados["cobertura"]
    if c is None:
        return ('<p class="nota">Sem relatório de cobertura recente da main (os relatórios do '
                'GitHub Actions expiram em 14 dias).</p>')
    linhas = "".join(
        f'<tr><th scope="row">{escapar(x["camada"])}</th>'
        f'<td>{_meta(x)}</td>{_medidor(x)}</tr>'
        for x in c["camadas"])
    run = c["run"]
    origem = _link(f"https://github.com/{repo}/actions/runs/{int(run['id'])}",
                   f"execução de {formatar_data(run['updated_at'])}")
    return ('<div class="tabela"><table><caption>Cobertura de linhas por camada, da última '
            f'{origem} com sucesso na main</caption><thead><tr><th scope="col">Camada</th>'
            '<th scope="col">Meta</th><th scope="col">Cobertura</th><th scope="col">Linhas</th>'
            f'</tr></thead><tbody>{linhas}</tbody></table></div>')


def _secao(ident, titulo, intro, corpo, alternada=False):
    classe = "secao secao--alternada" if alternada else "secao"
    intro_html = f'<p class="secao__intro">{intro}</p>' if intro else ""
    return (f'<section id="{ident}" class="{classe}"><div class="largura">'
            f'<h2>{titulo}</h2>{intro_html}{corpo}</div></section>')


def _cartao_da_versao(familia, repo):
    r = familia["estavel"]
    tag = r["tag_name"]
    url = f"https://github.com/{repo}/releases/tag/{urllib.parse.quote(tag)}"
    versao = tag.removeprefix(familia["prefixo"])
    dia = formatar_data(r.get("published_at")).split(" ")[0]
    return (f'<li class="cartao"><h3>{escapar(familia["nome"])} {escapar(versao)}</h3>'
            f'<p>Publicada em {dia}.</p><p>{_link(url, "Baixar e ver as novidades")}</p></li>')


def progresso_da_pagina_inicial(dados, repo):
    """Versões publicadas e itens em andamento, ou None se não houver Release para mostrar."""
    familias = [f for f in dados["releases"] or [] if f["estavel"]]
    if not familias:
        return None
    partes = ['<ul class="cartoes">', *(_cartao_da_versao(f, repo) for f in familias), "</ul>"]
    andamento = [(f["titulo"], i) for f in dados["roteiro"] or [] for i in f["itens"]
                 if i["estado"] == "andamento"]
    if andamento:
        itens = "".join(f'<li>{escapar(frente)}: {escapar(i["titulo"])}{_links_do_item(i, repo)}</li>'
                        for frente, i in andamento)
        partes.append('<div class="nota"><p><strong>Em andamento, ainda fora das versões acima:'
                      f'</strong></p><ul>{itens}</ul></div>')
    partes.append(f'<p class="secao__intro atualizado">Atualizado em {formatar_data(dados["gerado_em"])} '
                  '(horário de Porto Velho). <a href="painel.html">Ver o painel completo</a>.</p>')
    return "\n".join(partes)


def preencher_pagina_inicial(documento, trecho):
    """Troca o que está entre as marcas; com as marcas ausentes ou repetidas, é erro."""
    if documento.count(MARCA_INICIO) != 1 or documento.count(MARCA_FIM) != 1:
        raise ValueError("index.html deve ter as marcas de progresso uma única vez")
    antes, resto = documento.split(MARCA_INICIO)
    _, depois = resto.split(MARCA_FIM)
    return f"{antes}{MARCA_INICIO}\n{trecho}\n{MARCA_FIM}{depois}"


DOMINIOS_PROPRIOS = {"benchboot/benchboot": "https://benchboot.com"}


def url_do_site(repo):
    """URL pública do site: o domínio próprio, se houver, ou o GitHub Pages de `dono/nome`."""
    if repo in DOMINIOS_PROPRIOS:
        return DOMINIOS_PROPRIOS[repo]
    dono, _, nome = repo.partition("/")
    return f"https://{dono}.github.io/{nome}" if nome else f"https://{dono}.github.io"


def renderizar(dados, repo):
    url_repo = f"https://github.com/{repo}"
    url_site = url_do_site(repo)
    secoes = "".join([
        _secao("roteiro", "Roteiro", "Frentes de trabalho e o estado de cada entrega. O estado "
               "vem das Issues: em andamento quando já há PR, concluída quando a Issue é fechada. "
               "O que está concluído na <code>main</code> chega ao técnico na versão seguinte.",
               _roteiro(dados, repo)),
        _secao("ci", "Integração contínua", "Build, testes, CodeQL, pacotes vulneráveis e "
               "varredura de segredos rodam no GitHub Actions.", _ci(dados, repo), alternada=True),
        _secao("prs", "Pull requests abertos", "", _prs_abertos(dados, repo)),
        _secao("entregas", "Entregas recentes", "Últimos PRs com merge na <code>main</code>.",
               _mergeados_html(dados, repo), alternada=True),
        _secao("releases", "Releases", "A versão mais nova é escolhida por SemVer, nunca pela data.",
               _releases(dados, repo)),
        _secao("cobertura", "Cobertura de testes do app", "Metas do plano do app; "
               "o Domínio também passa por teste de mutação.", _cobertura_html(dados, repo),
               alternada=True),
    ])
    return MODELO.format(
        resumo=_resumo(dados), secoes=secoes, gerado_em=formatar_data(dados["gerado_em"]),
        url_repo=escapar(url_repo), url_site=escapar(url_site))


MODELO = """<!DOCTYPE html>
<html lang="pt-BR">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <meta http-equiv="Content-Security-Policy" content="default-src 'self'; img-src 'self' data:; style-src 'self'; script-src 'none'; base-uri 'none'; form-action 'none'">
  <meta name="referrer" content="strict-origin-when-cross-origin">
  <title>Painel de desenvolvimento · BenchBoot</title>
  <meta name="description" content="Andamento do BenchBoot: roteiro, integração contínua, pull requests, releases e cobertura de testes.">
  <link rel="canonical" href="{url_site}/painel.html">
  <meta property="og:type" content="website">
  <meta property="og:locale" content="pt_BR">
  <meta property="og:site_name" content="BenchBoot">
  <meta property="og:url" content="{url_site}/painel.html">
  <meta property="og:title" content="Painel de desenvolvimento · BenchBoot">
  <meta property="og:description" content="Andamento do BenchBoot: roteiro, integração contínua, pull requests, releases SemVer e cobertura de testes.">
  <meta property="og:image" content="{url_site}/imagens/compartilhar-painel.png">
  <meta property="og:image:type" content="image/png">
  <meta property="og:image:width" content="1200">
  <meta property="og:image:height" content="630">
  <meta property="og:image:alt" content="Cartão do Painel de desenvolvimento do BenchBoot: roteiro, integração contínua, releases SemVer e cobertura por camada.">
  <meta name="twitter:card" content="summary_large_image">
  <meta name="twitter:title" content="Painel de desenvolvimento · BenchBoot">
  <meta name="twitter:description" content="Andamento do BenchBoot: roteiro, integração contínua, pull requests, releases SemVer e cobertura de testes.">
  <meta name="twitter:image" content="{url_site}/imagens/compartilhar-painel.png">
  <meta name="twitter:image:alt" content="Cartão do Painel de desenvolvimento do BenchBoot: roteiro, integração contínua, releases SemVer e cobertura por camada.">
  <meta name="theme-color" content="#16171b">
  <link rel="icon" href="icone.svg" type="image/svg+xml">
  <link rel="stylesheet" href="estilo.css">
</head>
<body>
  <a class="pular" href="#conteudo">Pular para o conteúdo</a>
  <header class="topo">
    <div class="largura topo__barra">
      <a class="marca" href="./" aria-label="BenchBoot, início">
        <img src="icone.svg" alt="" width="32" height="32">
        <span>bench<strong>boot</strong></span>
      </a>
      <nav aria-label="Seções">
        <ul class="menu">
          <li><a href="#roteiro">Roteiro</a></li>
          <li><a href="#ci">CI</a></li>
          <li><a href="#prs">PRs</a></li>
          <li><a href="#releases">Releases</a></li>
          <li><a href="#cobertura">Cobertura</a></li>
          <li><a href="{url_repo}">GitHub</a></li>
        </ul>
      </nav>
    </div>
  </header>
  <main id="conteudo">
    <section class="abertura abertura--compacta">
      <div class="largura">
        <p class="selo">Atualizado em {gerado_em} (horário de Porto Velho)</p>
        <h1>Painel de desenvolvimento</h1>
        <p class="abertura__texto">Como anda o projeto, com dados públicos deste repositório no GitHub.
          A página é gerada pelo GitHub Actions a cada poucas horas e a cada mudança na <code>main</code>.</p>
        {resumo}
      </div>
    </section>
    {secoes}
  </main>
  <footer class="rodape">
    <div class="largura rodape__grade">
      <p class="rodape__marca"><img src="icone.svg" alt="" width="28" height="28"><span>bench<strong>boot</strong></span></p>
      <p>© 2026 Fabrintek · Código sob a <a href="{url_repo}/blob/main/LICENSE">licença MIT</a></p>
      <p class="rodape__marcas">FABRINTEK FABRICA DE INOVACAO E TECNOLOGIA F M SILVA LTDA · CNPJ 17.398.830/0001-11 · Porto Velho/RO</p>
      <ul class="rodape__links">
        <li><a href="./">Página do projeto</a></li>
        <li><a href="{url_repo}/blob/main/SECURITY.md">Segurança</a></li>
        <li><a href="{url_repo}/blob/main/tools/painel/roteiro.json">Fonte do roteiro</a></li>
      </ul>
      <p class="rodape__marcas">Sem scripts, cookies nem rastreadores. Títulos de PRs de fora da
        equipe não são reproduzidos aqui; veja-os direto no GitHub.</p>
    </div>
  </footer>
</body>
</html>
"""


# ---------------------------------------------------------------- execução

class _SemTokenEmOutroHost(urllib.request.HTTPRedirectHandler):
    """O download do artefato redireciona para outro host: o token não vai junto."""

    def redirect_request(self, req, fp, code, msg, headers, newurl):
        novo = super().redirect_request(req, fp, code, msg, headers, newurl)
        if novo and urllib.parse.urlsplit(newurl).hostname != urllib.parse.urlsplit(req.full_url).hostname:
            novo.remove_header("Authorization")
        return novo


class ApiDoGitHub:
    def __init__(self, token):
        self._abrir = urllib.request.build_opener(_SemTokenEmOutroHost()).open
        self._cabecalhos = {"Authorization": f"Bearer {token}", "Accept": "application/vnd.github+json",
                            "X-GitHub-Api-Version": "2022-11-28", "User-Agent": "benchboot-painel"}

    def baixar(self, caminho):
        pedido = urllib.request.Request(API + caminho, headers=self._cabecalhos)
        with self._abrir(pedido, timeout=60) as resposta:
            return resposta.read()

    def get(self, caminho):
        return json.loads(self.baixar(caminho))


def main(argv):
    if len(argv) != 2:
        print(__doc__)
        return 2
    roteiro = json.loads((PASTA / "roteiro.json").read_text(encoding="utf-8"))
    erros = validar_roteiro(roteiro) + [f"termo proibido no roteiro: {t}"
                                        for t in termos_proibidos(json.dumps(roteiro, ensure_ascii=False))]
    if erros:
        print("\n".join(f"::error::{e}" for e in erros))
        return 1
    repo = os.environ["GITHUB_REPOSITORY"]
    dados = coletar(ApiDoGitHub(os.environ["GITHUB_TOKEN"]), repo, roteiro)
    destino = Path(argv[1]) / "painel.html"
    destino.write_text(renderizar(dados, repo), encoding="utf-8")
    print(f"Painel gerado em {destino}")
    trecho = progresso_da_pagina_inicial(dados, repo)
    if trecho:
        inicial = Path(argv[1]) / "index.html"
        inicial.write_text(preencher_pagina_inicial(inicial.read_text(encoding="utf-8"), trecho),
                           encoding="utf-8")
        print(f"Página inicial atualizada em {inicial}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
