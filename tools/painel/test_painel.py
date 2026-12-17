"""Testes do gerador do painel de desenvolvimento.

Rodar: python3 -m unittest discover -s tools/painel -v
"""
import io
import json
import unittest
import zipfile
from datetime import datetime, timezone
from pathlib import Path

import painel

PASTA = Path(__file__).resolve().parent
REPO = "benchboot/benchboot"


def release(tag, publicada="2026-12-10T12:00:00Z", rascunho=False, pre=False):
    return {"tag_name": tag, "published_at": publicada, "draft": rascunho,
            "prerelease": pre, "assets": [{}, {}]}


def pr(numero, titulo="feat: algo", associacao="MEMBER", login="mendsec",
       tipo="User", rascunho=False, criado="2026-12-16T12:00:00Z"):
    return {"number": numero, "title": titulo, "author_association": associacao,
            "user": {"login": login, "type": tipo}, "draft": rascunho,
            "created_at": criado, "merged_at": None, "state": "open"}


class VersaoSemVer(unittest.TestCase):
    def test_le_versao_estavel_com_prefixo(self):
        self.assertEqual(painel.versao_semver("app-v1.2.3", "app-v")[:3], (1, 2, 3))

    def test_prefixo_v_nao_confunde_com_app_v(self):
        self.assertIsNone(painel.versao_semver("app-v1.2.3", "v"))

    def test_rejeita_tag_fora_do_padrao(self):
        self.assertIsNone(painel.versao_semver("v1.2", "v"))
        self.assertIsNone(painel.versao_semver("v01.2.3", "v"))

    def test_estavel_vence_pre_lancamento_da_mesma_versao(self):
        estavel = painel.versao_semver("v1.0.0", "v")
        rc = painel.versao_semver("v1.0.0-rc.1", "v")
        self.assertGreater(estavel, rc)

    def test_pre_lancamento_compara_numeros_como_numeros(self):
        self.assertGreater(painel.versao_semver("v1.0.0-beta.10", "v"),
                           painel.versao_semver("v1.0.0-beta.2", "v"))


class UltimaRelease(unittest.TestCase):
    RELEASES = [release("v1.10.0", "2026-01-01T00:00:00Z"), release("v1.9.0", "2026-12-01T00:00:00Z"),
                release("v2.0.0-rc.1", pre=True), release("app-v9.0.0"),
                release("v3.0.0", rascunho=True)]

    def test_escolhe_por_semver_e_nao_pela_data(self):
        self.assertEqual(painel.ultima_release(self.RELEASES, "v", estavel=True)["tag_name"], "v1.10.0")

    def test_pre_lancamento_mais_novo(self):
        self.assertEqual(painel.ultima_release(self.RELEASES, "v", estavel=False)["tag_name"], "v2.0.0-rc.1")

    def test_ignora_rascunho(self):
        self.assertNotEqual(painel.ultima_release(self.RELEASES, "v", estavel=True)["tag_name"], "v3.0.0")

    def test_familia_sem_release(self):
        self.assertIsNone(painel.ultima_release(self.RELEASES, "isos-v", estavel=True))

    def test_pre_lancamento_mais_velho_que_a_estavel_nao_aparece(self):
        lista = [release("v1.0.0"), release("v1.0.0-rc.1", pre=True)]
        self.assertIsNone(painel.ultima_release(lista, "v", estavel=False))


class EstadoDoItem(unittest.TestCase):
    PRS = {5: {"state": "closed", "merged": True}, 9: {"state": "open", "merged": False},
           7: {"state": "closed", "merged": False}}

    def test_sem_pr_esta_planejado(self):
        self.assertEqual(painel.estado_do_item({"titulo": "x"}, self.PRS), "planejada")

    def test_todos_os_prs_mergeados_conclui(self):
        self.assertEqual(painel.estado_do_item({"prs": [5]}, self.PRS), "concluida")

    def test_algum_pr_aberto_esta_em_andamento(self):
        self.assertEqual(painel.estado_do_item({"prs": [5, 9]}, self.PRS), "andamento")

    def test_pr_fechado_sem_merge_nao_conta(self):
        self.assertEqual(painel.estado_do_item({"prs": [7]}, self.PRS), "planejada")

    def test_pr_desconhecido_conta_como_andamento(self):
        self.assertEqual(painel.estado_do_item({"prs": [99]}, {}), "andamento")

    def test_estado_explicito_vence(self):
        self.assertEqual(painel.estado_do_item({"prs": [9], "estado": "concluida"}, self.PRS), "concluida")


class ConteudoPublico(unittest.TestCase):
    def test_detecta_infraestrutura_e_dinheiro(self):
        self.assertTrue(painel.termos_proibidos("runner no Proxmox"))
        self.assertTrue(painel.termos_proibidos("custa US$ 300 por ano"))
        self.assertTrue(painel.termos_proibidos("repo benchboot/infra"))

    def test_texto_tecnico_passa(self):
        self.assertEqual(painel.termos_proibidos("feat(app): regras de negócio do Domínio"), [])

    def test_titulo_com_termo_proibido_e_omitido(self):
        self.assertIsNone(painel.titulo_publico("chore: VLAN dos runners"))
        self.assertEqual(painel.titulo_publico("fix: hash"), "fix: hash")

    def test_roteiro_versionado_nao_tem_termo_proibido(self):
        texto = (PASTA / "roteiro.json").read_text(encoding="utf-8")
        self.assertEqual(painel.termos_proibidos(texto), [])

    def test_roteiro_valido(self):
        roteiro = json.loads((PASTA / "roteiro.json").read_text(encoding="utf-8"))
        self.assertEqual(painel.validar_roteiro(roteiro), [])

    def test_validar_roteiro_aponta_erros(self):
        erros = painel.validar_roteiro({"frentes": [{"titulo": "A", "itens": [
            {"titulo": "x", "prs": ["5"]}, {"titulo": "y", "estado": "talvez"}, {}]}]})
        self.assertEqual(len(erros), 3)


class SepararPrs(unittest.TestCase):
    def test_separa_equipe_externos_e_dependencias(self):
        grupos = painel.separar_prs([
            pr(1), pr(2, associacao="OWNER"), pr(3, associacao="CONTRIBUTOR", login="alguem"),
            pr(4, associacao="NONE", login="outro"), pr(8, login="dependabot[bot]", tipo="Bot",
                                                         associacao="NONE")])
        self.assertEqual([p["number"] for p in grupos["equipe"]], [1, 2])
        self.assertEqual(grupos["externos"], 2)
        self.assertEqual(grupos["dependencias"], 1)


def cobertura_xml(pacote, linhas):
    classes = "".join(
        f'<class name="C" filename="{arq}"><lines>'
        + "".join(f'<line number="{n}" hits="{h}"/>' for n, h in pontos)
        + "</lines></class>" for arq, pontos in linhas)
    return (f'<?xml version="1.0"?><coverage line-rate="0"><packages>'
            f'<package name="{pacote}"><classes>{classes}</classes></package>'
            f'</packages></coverage>')


class Cobertura(unittest.TestCase):
    def test_soma_linhas_de_um_pacote(self):
        xml = cobertura_xml("BenchBoot.Dominio", [("a.cs", [(1, 1), (2, 0), (3, 4), (4, 1)])])
        self.assertEqual(painel.cobertura([xml]), {"BenchBoot.Dominio": (3, 4)})

    def test_une_varios_arquivos_sem_contar_linha_duas_vezes(self):
        a = cobertura_xml("P", [("a.cs", [(1, 1), (2, 0)])])
        b = cobertura_xml("P", [("a.cs", [(1, 0), (2, 3)]), ("b.cs", [(1, 0)])])
        self.assertEqual(painel.cobertura([a, b]), {"P": (2, 3)})

    def test_le_xmls_de_um_zip(self):
        dados = io.BytesIO()
        with zipfile.ZipFile(dados, "w") as z:
            z.writestr("x/abc.cobertura.xml", cobertura_xml("P", [("a.cs", [(1, 1)])]))
            z.writestr("x/leiame.txt", "nada")
        self.assertEqual(len(painel.xmls_do_zip(dados.getvalue())), 1)

    def test_percentual(self):
        self.assertEqual(painel.percentual(3, 4), 75.0)
        self.assertIsNone(painel.percentual(0, 0))


class SituacaoCi(unittest.TestCase):
    def test_situacoes(self):
        self.assertEqual(painel.situacao_ci({"status": "completed", "conclusion": "success"}), "sucesso")
        self.assertEqual(painel.situacao_ci({"status": "completed", "conclusion": "failure"}), "falha")
        self.assertEqual(painel.situacao_ci({"status": "in_progress", "conclusion": None}), "andamento")
        self.assertEqual(painel.situacao_ci({"status": "completed", "conclusion": "cancelled"}), "outro")
        self.assertEqual(painel.situacao_ci(None), "sem-dados")


class Datas(unittest.TestCase):
    def test_horario_de_porto_velho(self):
        self.assertEqual(painel.formatar_data("2026-12-17T14:19:42Z"), "17/12/2026 10:19")

    def test_data_vazia(self):
        self.assertEqual(painel.formatar_data(None), "—")


class ApiFalsa:
    """Responde caminhos da API REST do GitHub a partir de um dicionário."""

    def __init__(self, respostas, arquivos=None):
        self.respostas = respostas
        self.arquivos = arquivos or {}

    def get(self, caminho):
        if caminho not in self.respostas:
            raise KeyError(caminho)
        return self.respostas[caminho]

    def baixar(self, caminho):
        return self.arquivos[caminho]


def zip_de_cobertura():
    dados = io.BytesIO()
    with zipfile.ZipFile(dados, "w") as z:
        z.writestr("c.cobertura.xml", cobertura_xml("BenchBoot.Dominio",
                                                    [("a.cs", [(1, 1), (2, 1), (3, 1), (4, 0)])]))
    return dados.getvalue()


def api_completa():
    base = f"repos/{REPO}"
    run_app = {"id": 77, "name": "App montador do pendrive", "status": "completed",
               "conclusion": "success", "updated_at": "2026-12-16T21:30:00Z", "event": "push",
               "head_repository": {"full_name": REPO}}
    run_de_fork = {**run_app, "id": 78, "event": "pull_request", "conclusion": "failure",
                   "head_repository": {"full_name": "alguem/benchboot"}}
    return ApiFalsa({
        f"{base}/actions/workflows?per_page=100": {"workflows": [
            {"id": 1, "name": "App montador do pendrive", "path": ".github/workflows/app.yml", "state": "active"},
            {"id": 2, "name": "Higiene do PR", "path": ".github/workflows/higiene-pr.yml", "state": "active"}]},
        f"{base}/actions/workflows/1/runs?branch=main&per_page=10&exclude_pull_requests=true":
            {"workflow_runs": [run_de_fork, run_app]},
        f"{base}/actions/workflows/2/runs?branch=main&per_page=10&exclude_pull_requests=true":
            {"workflow_runs": []},
        f"{base}/actions/runs/77/jobs?per_page=100": {"jobs": [
            {"name": "Build, formatação e testes (Windows)", "status": "completed", "conclusion": "success"},
            {"name": "Análise estática de segurança (CodeQL)", "status": "completed", "conclusion": "success"}]},
        f"{base}/actions/workflows/1/runs?branch=main&event=push&status=success&per_page=1&exclude_pull_requests=true":
            {"workflow_runs": [run_app]},
        f"{base}/actions/runs/77/artifacts?per_page=100": {"artifacts": [
            {"id": 501, "name": "cobertura", "expired": False}]},
        f"{base}/pulls?state=open&per_page=100": [
            pr(9, "feat(app): regras de negócio do Domínio"),
            pr(12, "<script>alert(1)</script>", associacao="NONE", login="x"),
            pr(8, "ci: bump", login="dependabot[bot]", tipo="Bot", associacao="NONE")],
        f"{base}/pulls?state=closed&sort=updated&direction=desc&per_page=30": [
            {**pr(5, "feat(app): esqueleto da solução .NET e esteira de CI"), "state": "closed",
             "merged_at": "2026-12-16T21:21:06Z"},
            {**pr(1, "Protótipo do sistema Live"), "state": "closed", "merged_at": "2026-12-16T19:55:20Z"},
            {**pr(6, "fechado sem merge"), "state": "closed"}],
        f"{base}/releases?per_page=100": [release("isos-v1.0.0")],
        f"{base}/issues?state=open&per_page=100": [
            {"number": 20, "labels": [{"name": "bug"}]}, {"number": 9, "pull_request": {}}],
    }, arquivos={f"{base}/actions/artifacts/501/zip": zip_de_cobertura()})


ROTEIRO = {"frentes": [{"titulo": "App montador", "itens": [
    {"titulo": "Esqueleto e esteira", "prs": [5]},
    {"titulo": "Domínio", "prs": [9]},
    {"titulo": "Telas"}]}]}


class Coletar(unittest.TestCase):
    def setUp(self):
        self.dados = painel.coletar(api_completa(), REPO, ROTEIRO)

    def test_roteiro_recebe_estado_dos_prs(self):
        itens = self.dados["roteiro"][0]["itens"]
        self.assertEqual([i["estado"] for i in itens], ["concluida", "andamento", "planejada"])

    def test_ci_da_main_com_jobs_do_app(self):
        ci = {w["nome"]: w for w in self.dados["ci"]}
        self.assertEqual(ci["App montador do pendrive"]["situacao"], "sucesso")
        self.assertEqual(len(ci["App montador do pendrive"]["jobs"]), 2)
        self.assertEqual(ci["Higiene do PR"]["situacao"], "sem-dados")

    def test_ci_ignora_run_de_pr_de_fork_com_branch_main(self):
        ci = {w["nome"]: w for w in self.dados["ci"]}
        self.assertEqual(ci["App montador do pendrive"]["run"]["id"], 77)

    def test_prs(self):
        self.assertEqual([p["number"] for p in self.dados["prs"]["equipe"]], [9])
        self.assertEqual(self.dados["prs"]["externos"], 1)
        self.assertEqual(self.dados["prs"]["dependencias"], 1)

    def test_mergeados_recentes_so_com_merge(self):
        self.assertEqual([p["number"] for p in self.dados["mergeados"]], [5, 1])

    def test_issues_sem_contar_prs(self):
        self.assertEqual(self.dados["issues"], {"abertas": 1, "bugs": 1})

    def test_releases_por_familia(self):
        familias = {f["prefixo"]: f for f in self.dados["releases"]}
        self.assertEqual(familias["isos-v"]["estavel"]["tag_name"], "isos-v1.0.0")
        self.assertIsNone(familias["app-v"]["estavel"])

    def test_cobertura_por_camada(self):
        camadas = {c["camada"]: c for c in self.dados["cobertura"]["camadas"]}
        self.assertEqual(camadas["Domínio"]["percentual"], 75.0)
        self.assertEqual(camadas["Domínio"]["meta"], 95)
        self.assertIsNone(camadas["Aplicação"]["percentual"])

    def test_secao_com_erro_nao_derruba_as_outras(self):
        api = api_completa()
        del api.respostas[f"repos/{REPO}/releases?per_page=100"]
        dados = painel.coletar(api, REPO, ROTEIRO)
        self.assertIsNone(dados["releases"])
        self.assertIsNotNone(dados["prs"])


class Renderizar(unittest.TestCase):
    def setUp(self):
        dados = painel.coletar(api_completa(), REPO, ROTEIRO)
        dados["gerado_em"] = datetime(2026, 12, 17, 14, 0, tzinfo=timezone.utc)
        self.html = painel.renderizar(dados, REPO)

    def test_documento_completo_sem_script(self):
        self.assertTrue(self.html.startswith("<!DOCTYPE html>"))
        self.assertNotIn("<script", self.html.lower())
        self.assertNotIn("style=", self.html)  # a CSP proíbe estilo inline

    def test_titulos_de_fora_nao_aparecem(self):
        self.assertNotIn("alert(1)", self.html)

    def test_titulo_da_equipe_escapado_e_com_link_montado_pelo_numero(self):
        self.assertIn("feat(app): regras de negócio do Domínio", self.html)
        self.assertIn(f'href="https://github.com/{REPO}/pull/9"', self.html)

    def test_secoes(self):
        for titulo in ("Roteiro", "Integração contínua", "Pull requests abertos",
                       "Entregas recentes", "Releases", "Cobertura de testes do app"):
            self.assertIn(f">{titulo}</h2>", self.html)

    def test_progresso_do_roteiro(self):
        self.assertIn('<progress max="3" value="1"', self.html)

    def test_horario_de_geracao(self):
        self.assertIn("17/12/2026 10:00", self.html)

    def test_secao_indisponivel(self):
        dados = painel.coletar(api_completa(), REPO, ROTEIRO)
        dados["releases"] = None
        self.assertIn("Dados indisponíveis", painel.renderizar(dados, REPO))

    def test_escapa_html(self):
        self.assertEqual(painel.escapar('<a href="x">'), "&lt;a href=&quot;x&quot;&gt;")

    def test_html_gerado_nao_tem_termo_proibido(self):
        self.assertEqual(painel.termos_proibidos(self.html), [])


if __name__ == "__main__":
    unittest.main()
