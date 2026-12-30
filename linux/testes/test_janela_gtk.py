"""Abre a janela de verdade, com um ajudante de exemplo no lugar do acao.py. Precisa de GTK 4 e de uma tela
(no CI, xvfb-run). Sem eles, os testes são pulados."""
import itertools
import json
import os
import shutil
import subprocess
import sys
import tempfile
import time
import unittest
import unittest.mock
from pathlib import Path

CHROOT = Path(__file__).resolve().parents[1] / "config/includes.chroot"
sys.path.insert(0, str(CHROOT / "usr/local/lib/bb-diag"))
os.environ["GSK_RENDERER"] = "cairo"

try:
    from janela import app, modelo   # escolhe a versão 4 do GTK
    from gi.repository import GLib, Gtk
    from janela.ajudante import Ajudante
    TEM_TELA = Gtk.init_check()
except (ImportError, ValueError):
    TEM_TELA = False

NUMEROS = itertools.count(1)
LAUDO = "Disco_Exemplo.txt"
EVENTOS = {
    "hora": [{"evento": "hora", "local": "28/12/2026 02:40", "utc": "27/12/2026 22:40", "situacao": ""}],
    "laudos": [{"evento": "pasta", "caminho": "PASTA", "na_memoria": "sim"}],
    "discos": [
        {"evento": "laudo", "arquivo": f"PASTA/{LAUDO}"},
        {"evento": "veredito", "peca": "/dev/sda", "resultado": "TROCAR", "motivo": "Setores realocados: 304",
         "outros": "Temperatura alta: 61 °C", "local": "pc"},
        {"evento": "medida", "peca": "/dev/sda", "nome": "Capacidade", "valor": "1,0 TB"},
        {"evento": "veredito", "peca": "/dev/sdc", "resultado": "NÃO FOI POSSÍVEL AVALIAR",
         "motivo": "O disco ou o adaptador não entrega os dados de saúde", "local": "usb"}],
    "bateria": [{"evento": "veredito", "peca": "bateria", "resultado": "DESGASTADA",
                 "motivo": "71.0% da capacidade de fábrica"}],
    "inventario": [{"evento": "texto", "linha": "CPU: exemplo"}],
    "laudo-completo": [{"evento": "laudo", "arquivo": "PASTA/Completo_Exemplo.txt"}],
}
# O vídeo não entrega veredito nenhum: a janela precisa dizer que ele não foi avaliado.
AJUDANTE = """import json, pathlib, sys
if sys.argv[2] == "acertar-hora":
    pathlib.Path("PASTA/acerto").write_text(sys.argv[3])
    pathlib.Path("PASTA/conferida").touch()
eventos = json.loads(EVENTOS)
if sys.argv[2] in ("cpu-memoria", "fonte", "sensores-ao-vivo"):
    with open("PASTA/pedidos", "a") as pedidos:
        pedidos.write(" ".join(sys.argv[2:]) + "\\n")
    print(json.dumps({"evento": "laudo", "arquivo": "PASTA/Disco_Exemplo.txt"}))
    for cpu in ("61", "71"):
        print(json.dumps({"evento": "amostra", "cpu": cpu, "limite": "100", "gpu": "", "v12": "11.98", "v5": "", "v33": "",
                          "erros_cpu": "0", "erros_memoria": "0"}), flush=True)
    if not pathlib.Path("PASTA/termina").exists():
        sys.stdin.read()   # roda até a janela mandar parar
        with open("PASTA/pedidos", "a") as pedidos:
            pedidos.write("parou\\n")
        print(json.dumps({"evento": "fim", "estado": "interrompido", "codigo": 0}))
        sys.exit()
    print(json.dumps({"evento": "veredito", "peca": sys.argv[2], "resultado": "SEM ERROS", "motivo": "Carga de 10 min com verificação"}))
if sys.argv[2] == "retomada" and pathlib.Path("PASTA/cortado").exists():
    print(pathlib.Path("PASTA/cortado").read_text())
if sys.argv[2] == "historico-janela":
    def dizer(**evento):
        print(json.dumps(evento), flush=True)
    def etapa(nome, situacao, motivo=""):
        dizer(evento="uso-etapa", particao="sda3", etapa=nome, situacao=situacao, motivo=motivo)
    disco = {"evento": "uso-disco", "disco": "sda", "nome": "SSD EXEMPLO 256G"}
    dizer(**disco, situacao="bloqueando")
    if pathlib.Path("PASTA/sem-bloqueio").exists():
        dizer(**disco, situacao="falhou", motivo="Não foi possível bloquear a gravação em sda.")
        print(json.dumps({"evento": "fim", "estado": "falhou", "codigo": 1}))
        sys.exit()
    dizer(**disco, situacao="bloqueado", particoes="2", sistemas="sda1 vfat\\nsda3 BitLocker")
    etapa("abrir", "fazendo")
    motivo = ""
    while True:
        dizer(evento="uso-chave", particao="sda3", motivo=motivo)
        resposta = sys.stdin.readline().strip()
        with open("PASTA/respostas", "a") as respostas:
            respostas.write((resposta or "fechou") + "\\n")
        if not resposta:
            print(json.dumps({"evento": "fim", "estado": "interrompido", "codigo": 0}))
            sys.exit()
        if resposta == "pular":
            etapa("abrir", "pulado", "Partição pulada, sem a chave")
            print(json.dumps({"evento": "fim", "estado": "falhou", "codigo": 1}))
            sys.exit()
        if resposta.startswith("chave 135795"):
            break
        motivo = "A partição não abriu com essa chave."
    for nome in ("abrir", "copiar", "relatorio"):
        etapa(nome, "feito")
    dizer(evento="uso-leitura", particao="sda3", pasta="PASTA", relatorio="sim")
    if pathlib.Path("PASTA/segunda").exists():
        dizer(evento="uso-chave", particao="sda4", motivo="")
        sys.stdin.read()
        print(json.dumps({"evento": "fim", "estado": "interrompido", "codigo": 0}))
        sys.exit()
for evento in eventos.get(sys.argv[2], []):
    print(json.dumps(evento))
print(json.dumps({"evento": "fim", "estado": "concluido", "codigo": 0}))
"""


def filhos(item):
    filho = item.get_first_child()
    while filho:
        yield filho
        yield from filhos(filho)
        filho = filho.get_next_sibling()


@unittest.skipUnless(TEM_TELA, "sem GTK 4 ou sem tela")
class TestJanelaAberta(unittest.TestCase):
    def setUp(self):
        temporaria = tempfile.TemporaryDirectory()
        self.addCleanup(temporaria.cleanup)
        self.pasta = Path(temporaria.name)
        (self.pasta / LAUDO).write_text("linha do laudo\0fim", encoding="utf-8")
        eventos = json.dumps(EVENTOS).replace("PASTA", str(self.pasta))
        roteiro = self.pasta / "ajudante"
        roteiro.write_text(AJUDANTE.replace("PASTA", str(self.pasta)).replace("EVENTOS", repr(eventos)), encoding="utf-8")
        self.comando = (sys.executable, "-I", str(roteiro))
        self.conferida = self.pasta / "conferida"
        self.conferida.touch()
        trocada = unittest.mock.patch.object(app, "HORA_CONFERIDA", self.conferida)
        trocada.start()
        self.addCleanup(trocada.stop)

    def abrir(self, lingua="pt_BR.UTF-8", verificar=True):
        aplicativo = app.Aplicativo(Ajudante(GLib.idle_add, self.comando), {"LANG": lingua})
        # Um id por janela: numa sessão com D-Bus, duas com o mesmo id se confundem.
        aplicativo.set_application_id(f"com.benchboot.BBDiag.Teste{next(NUMEROS)}")
        aplicativo.register(None)
        aplicativo.activate()
        janela = aplicativo.get_active_window()
        self.addCleanup(janela.destroy)
        if verificar:
            self.esperar(lambda: janela.verificacao.terminou and not janela.ocupado)
        return janela

    def abrir_sem_conferir(self, lingua="pt_BR.UTF-8"):
        self.conferida.unlink()
        janela = self.abrir(lingua, verificar=False)
        self.esperar(lambda: janela.hora is not None and not janela.ocupado)
        return janela

    def esperar(self, condicao):
        limite = time.monotonic() + 20
        while not condicao():
            self.assertLess(time.monotonic(), limite, "a janela não chegou ao estado esperado")
            GLib.MainContext.default().iteration(False)
            time.sleep(0.005)

    @staticmethod
    def textos(janela):
        return [f.get_text() for f in filhos(janela.rolagem) if isinstance(f, Gtk.Label)]

    @staticmethod
    def botao(janela, rotulo):
        return next(f for f in filhos(janela.rolagem) if isinstance(f, Gtk.Button) and f.get_label() == rotulo)

    @staticmethod
    def teclar(janela, tecla):
        gatilho = Gtk.ShortcutTrigger.parse_string(tecla).to_string()
        for controle in janela.observe_controllers():
            if isinstance(controle, Gtk.ShortcutController):
                for atalho in controle:
                    if atalho.get_trigger().to_string() == gatilho:
                        atalho.get_action().activate(Gtk.ShortcutActionFlags.EXCLUSIVE, janela, None)
                        return
        raise AssertionError(f"nenhum atalho para {tecla}")

    def test_inicio_mostra_cada_peca_com_o_resultado_dos_testes(self):
        textos = self.textos(self.abrir())
        for esperado in ("TROCAR", "DESGASTADA", "NÃO FOI POSSÍVEL AVALIAR", "FALTA TESTAR", "Setores realocados: 304"):
            self.assertIn(esperado, textos)

    def test_peca_sem_resposta_nao_aparece_como_boa(self):
        janela = self.abrir()
        video, = janela.verificacao.do_grupo("video")
        self.assertNotEqual(video.tom, "bom")
        self.assertNotIn("FUNCIONANDO", self.textos(janela))
        janela.ir("video")
        self.assertNotIn(janela.t("nota_video"), self.textos(janela))

    def test_todas_as_telas_abrem_pelo_teclado(self):
        for lingua in ("pt_BR.UTF-8", "de_DE.UTF-8"):
            janela = self.abrir(lingua)
            for numero, secao in enumerate(app.SECOES, 1):
                with self.subTest(lingua=lingua, secao=secao):
                    self.teclar(janela, f"<Alt>{numero % 10}")
                    self.assertEqual(janela.secao, secao)
                    self.assertTrue(janela.botoes[secao].get_active())
                    self.assertIs(janela.get_focus(), janela.botoes[secao])
                    self.assertTrue(self.textos(janela))
            self.teclar(janela, "Escape")
            self.assertEqual(janela.secao, "inicio")

    def test_outra_lingua_mostra_ingles(self):
        self.assertIn("REPLACE", self.textos(self.abrir("de_DE.UTF-8")))

    def test_laudo_aberto_mostra_o_arquivo_inteiro_e_esc_volta(self):
        janela = self.abrir()
        janela.abrir_laudo(self.pasta / LAUDO)
        area = next(f for f in filhos(janela.rolagem) if isinstance(f, Gtk.TextView))
        self.assertEqual(area.get_buffer().props.text, "linha do laudofim")
        self.teclar(janela, "Escape")
        self.assertIsNone(janela.laudo_aberto)
        self.assertEqual(janela.secao, "laudos")

    def test_pede_a_hora_antes_de_verificar(self):
        janela = self.abrir_sem_conferir()
        self.assertIn("28/12/2026 02:40", self.textos(janela))
        self.assertFalse(janela.verificacao.prontas)
        self.teclar(janela, "F5")
        self.assertFalse(janela.ocupado)
        self.botao(janela, janela.t("hora_usar")).emit("clicked")
        self.esperar(lambda: janela.verificacao.terminou and not janela.ocupado)
        self.assertEqual((self.pasta / "acerto").read_text(encoding="utf-8"), "local")
        self.assertIn(janela.t("hora_conferida"), self.textos(janela))

    def test_hora_digitada(self):
        for lingua, digitado in (("pt_BR.UTF-8", "05/03/2027 14:30"), ("en_US.UTF-8", "2027-03-05 14:30")):
            with self.subTest(lingua=lingua):
                janela = self.abrir_sem_conferir(lingua)
                for conteudo in ("31/02/2027 10:00", digitado):
                    campo = next(f for f in filhos(janela.rolagem) if isinstance(f, Gtk.Entry))
                    campo.set_text(conteudo)
                    campo.emit("activate")
                    if conteudo != digitado:
                        self.assertIn(janela.t("hora_invalida"), self.textos(janela))
                        self.assertFalse(janela.ocupado)
                self.esperar(lambda: janela.verificacao.terminou and not janela.ocupado)
                self.assertEqual((self.pasta / "acerto").read_text(encoding="utf-8"), "2027-03-05 14:30")

    def test_continuar_sem_conferir_deixa_o_aviso(self):
        janela = self.abrir_sem_conferir()
        self.botao(janela, janela.t("hora_pular")).emit("clicked")
        self.esperar(lambda: janela.verificacao.terminou and not janela.ocupado)
        self.assertFalse((self.pasta / "acerto").exists())
        self.assertIn(janela.t("hora_nao_conferida"), self.textos(janela))

    def test_salvar_laudo_completo_diz_onde_ficou(self):
        janela = self.abrir()
        self.botao(janela, janela.t("salvar_completo")).emit("clicked")
        self.assertTrue(janela.ocupado)
        self.assertFalse(self.botao(janela, janela.t("salvar_completo")).get_sensitive())
        self.esperar(lambda: not janela.ocupado)
        self.assertTrue(any("Completo_Exemplo.txt" in t for t in self.textos(janela)))

    def test_cabe_em_1024_por_768(self):
        janela = self.abrir()
        for secao in app.SECOES:
            janela.ir(secao)
            with self.subTest(secao=secao):
                self.assertLessEqual(janela.measure(Gtk.Orientation.HORIZONTAL, -1)[0], 1024)

    def pedidos(self):
        arquivo = self.pasta / "pedidos"
        return arquivo.read_text(encoding="utf-8").splitlines() if arquivo.exists() else []

    def em_teste(self, lingua="pt_BR.UTF-8"):
        janela = self.abrir(lingua)
        janela.ir("cpu")
        self.assertEqual(self.pedidos(), [], "nenhum teste com carga começa sozinho")
        self.botao(janela, janela.t("comecar")).emit("clicked")
        self.esperar(lambda: len(janela.teste.pontos) == 2)
        janela._atualizar_vivo()   # pylint: disable=protected-access  # sem esperar o próximo segundo
        return janela

    def test_teste_mostra_o_tempo_e_as_leituras(self):
        janela = self.em_teste()
        self.assertEqual(self.pedidos(), ["cpu-memoria 10"])
        textos = self.textos(janela)
        for esperado in ("Testando CPU e memória", "71 °C", "100 °C", "não informada", "0"):
            self.assertIn(esperado, textos)
        self.assertRegex(" ".join(textos), r"Faltam 9 min \d+ s de 10 min|Faltam 10 min de 10 min")
        self.assertTrue(any(isinstance(f, Gtk.Picture) for f in filhos(janela.rolagem)), "gráfico")
        janela.ir("inicio")
        self.assertIn(janela.t("em_andamento"), self.textos(janela))
        for rotulo in ("salvar_completo", "verificar_de_novo"):
            self.assertFalse(self.botao(janela, janela.t(rotulo)).get_sensitive())

    def test_esc_e_o_botao_param_o_teste(self):
        for parar in (lambda j: self.teclar(j, "Escape"), lambda j: self.botao(j, j.t("parar")).emit("clicked")):
            janela = self.em_teste()
            parar(janela)
            self.assertIn(janela.t("parando"), self.textos(janela))
            self.esperar(lambda j=janela: not j.ocupado)
            self.assertEqual(self.pedidos()[-1], "parou")
            self.assertIn("NÃO TERMINADO", self.textos(janela))
            self.assertTrue(any(t.startswith("Teste parado aos") for t in self.textos(janela)))
            self.assertTrue(self.botao(janela, janela.t("comecar")).get_sensitive())
            self.assertFalse([f for f in filhos(janela.rolagem) if isinstance(f, Gtk.Label) and f.get_selection_bounds()[0]],
                             "nenhum valor aparece selecionado")
            (self.pasta / "pedidos").unlink()

    def test_clique_com_o_mouse_parado_numa_tela_nova(self):
        janela = self.abrir()
        janela.ir("cpu")
        comecar = self.botao(janela, janela.t("comecar"))
        self.esperar(lambda: comecar.get_width() > 0)
        for destacado, esperado in ((True, []), (False, ["cpu-memoria"])):
            pedidos = []
            with unittest.mock.patch.object(janela, "comecar_teste", pedidos.append):
                _, area = comecar.compute_bounds(janela)
                ponto = (area.get_x() + area.get_width() / 2, area.get_y() + area.get_height() / 2)
                mudar = comecar.set_state_flags if destacado else comecar.unset_state_flags
                mudar(Gtk.StateFlags.PRELIGHT, *((False,) if destacado else ()))
                janela._apertou(*ponto)   # pylint: disable=protected-access
                janela._soltou(*ponto)   # pylint: disable=protected-access
            # Com o destaque, o GTK entrega o clique sozinho: a janela não pode dar o segundo.
            self.assertEqual(pedidos, esperado)

    def test_teste_que_termina_mostra_o_resultado_e_fica_no_inicio(self):
        (self.pasta / "termina").touch()
        janela = self.abrir()
        janela.minutos["cpu-memoria"] = 3
        janela.comecar_teste("cpu-memoria")
        self.esperar(lambda: not janela.ocupado)
        self.assertEqual(self.pedidos(), ["cpu-memoria 3"])
        self.assertIn("SEM ERROS", self.textos(janela))
        janela.verificar()
        self.esperar(lambda: janela.verificacao.terminou and not janela.ocupado)
        janela.ir("inicio")
        self.assertIn("SEM ERROS", self.textos(janela))
        self.assertNotIn("FALTA TESTAR", self.textos(janela))

    def test_duracao_digitada(self):
        janela = self.abrir()
        janela.ir("fonte")
        campo = next(f for f in filhos(janela.rolagem) if isinstance(f, Gtk.SpinButton))
        self.assertEqual(campo.get_value_as_int(), 15)
        campo.set_text("7")
        self.botao(janela, janela.t("comecar")).emit("clicked")
        self.esperar(lambda: self.pedidos())
        self.assertEqual(self.pedidos(), ["fonte 7"])
        janela.close()
        self.esperar(lambda: "parou" in self.pedidos())   # fechar a janela também para

    def test_sensores_leem_so_com_a_tela_aberta(self):
        janela = self.abrir()
        janela.ir("sensores")
        self.esperar(lambda: janela.leituras and len(janela.leituras.pontos) == 2)
        self.assertFalse(janela.ocupado)
        self.assertIn("11,98 V", self.textos(janela))
        self.assertIn("não informada", self.textos(janela))
        janela.ir("inicio")
        self.esperar(lambda: self.pedidos() == ["sensores-ao-vivo", "parou"])

    def test_sensores_que_param_avisam(self):
        (self.pasta / "termina").touch()
        janela = self.abrir()
        janela.ir("sensores")
        self.esperar(lambda: janela.sensores_falhou)
        self.assertEqual(self.pedidos(), ["sensores-ao-vivo"], "não tenta para sempre")

    def test_teste_cortado_aparece_ao_abrir(self):
        cortado = {"evento": "retomada", "acao": "fonte", "minutos": "15", "decorrido": "440", "mesmo": "sim", "equipamento": "X",
                   "laudo": str(self.pasta / LAUDO), "cpu": "78", "limite": "100", "gpu": "", "v12": "11.21", "v5": "4.98", "v33": ""}
        (self.pasta / "cortado").write_text(json.dumps(cortado), encoding="utf-8")
        janela = self.abrir()
        textos = self.textos(janela)
        for esperado in ("O equipamento desligou durante o teste", "11,21 V", "não informada", janela.t("indicio_12v")):
            self.assertIn(esperado, textos)
        self.assertTrue(any("7 min 20 s de um teste de 15 min" in t for t in textos))
        self.botao(janela, janela.t("retomada_continuar")).emit("clicked")
        self.assertIn("ATENÇÃO", self.textos(janela))
        janela.verificar()
        self.esperar(lambda: janela.verificacao.terminou and not janela.ocupado)
        self.assertIsNone(janela.retomada, "só aparece uma vez")

    def test_telas_de_teste_cabem_em_1024(self):
        for lingua in ("pt_BR.UTF-8", "en_US.UTF-8"):
            janela = self.em_teste(lingua)
            self.assertLessEqual(janela.measure(Gtk.Orientation.HORIZONTAL, -1)[0], 1024)
            janela.parar_teste()
            self.esperar(lambda j=janela: not j.ocupado)
            (self.pasta / "pedidos").unlink()

    def respostas(self):
        arquivo = self.pasta / "respostas"
        return arquivo.read_text(encoding="utf-8").splitlines() if arquivo.exists() else []

    def esperando_chave(self, lingua="pt_BR.UTF-8"):
        janela = self.abrir(lingua)
        janela.ir("historico")
        self.assertIsNone(janela.historico, "nada é lido nem bloqueado sozinho")
        self.botao(janela, janela.t("historico_comecar")).emit("clicked")
        self.esperar(lambda: janela.historico.pergunta)
        return janela

    def digitar_chave(self, janela, chave):
        campo = next(f for f in filhos(janela.rolagem) if isinstance(f, Gtk.PasswordEntry))
        campo.set_text(chave)
        campo.emit("activate")
        return campo

    def test_historico_mostra_o_bloqueio_antes_de_pedir_a_chave(self):
        for lingua in ("pt_BR.UTF-8", "en_US.UTF-8"):
            janela = self.esperando_chave(lingua)
            textos = self.textos(janela)
            self.assertLess(textos.index(janela.t("uso_bloqueado", nomes="sda")), textos.index(janela.t("chave_nome")))
            self.assertIn(janela.t("uso_aguardando"), textos)
            self.assertTrue(janela.get_focus().is_ancestor(janela.campo_chave))
            self.assertLessEqual(janela.measure(Gtk.Orientation.HORIZONTAL, -1)[0], 1024)
            janela.ir("inicio")
            self.assertIn(janela.t("historico_espera_chave"), self.textos(janela))
            self.assertFalse(self.botao(janela, janela.t("verificar_de_novo")).get_sensitive())
            janela.close()
            self.esperar(lambda: self.respostas() == ["fechou"])   # fechar a janela para a leitura
            (self.pasta / "respostas").unlink()

    def test_historico_com_a_chave(self):
        (self.pasta / "relatorio.txt").write_text(
            "\ufeffHISTÓRICO DE USO\n\nRESUMO\n  Última vez que ligou: 20/12/2026 08:14\n\nAVISOS\n  - Aviso de exemplo\n", encoding="utf-8")
        janela = self.esperando_chave()
        campo = self.digitar_chave(janela, "135795")
        self.assertIn("A chave tem 48 dígitos, e você digitou 6.", self.textos(janela))
        self.assertEqual((campo.get_text(), self.respostas()), ("135795", []), "o que foi digitado fica para corrigir")
        self.assertEqual((campo.get_selection_bounds(), campo.get_position()), ((), 6), "a próxima tecla não apaga a chave")
        self.digitar_chave(janela, "000011" * 8)
        self.esperar(lambda: janela.historico.pergunta and janela.historico.pergunta["motivo"])
        self.assertIn("A partição não abriu com essa chave.", self.textos(janela))
        self.assertEqual(next(f for f in filhos(janela.rolagem) if isinstance(f, Gtk.PasswordEntry)).get_text(), "")
        self.digitar_chave(janela, "135795" * 8)
        self.esperar(lambda: not janela.ocupado)
        self.assertEqual(self.respostas()[1], "chave " + "-".join(["135795"] * 8))
        textos = self.textos(janela)
        for esperado in ("Windows em sda3", "20/12/2026 08:14", "Aviso de exemplo", "sda1: vfat, não é do Windows", "sda3: lida"):
            self.assertIn(esperado, textos)
        self.assertNotIn("135795", " ".join(textos))
        self.botao(janela, janela.t("historico_relatorio")).emit("clicked")
        self.teclar(janela, "Escape")
        self.assertEqual(janela.secao, "historico")
        self.assertLessEqual(janela.measure(Gtk.Orientation.HORIZONTAL, -1)[0], 1024)

    def test_historico_sem_a_chave_e_parado(self):
        for rotulo, resposta, titulo in (("chave_pular", "pular", "historico_nada"), ("parar_leitura", "fechou", "historico_parado")):
            janela = self.esperando_chave()
            self.botao(janela, janela.t(rotulo)).emit("clicked")
            self.esperar(lambda j=janela: not j.ocupado)
            self.assertEqual(self.respostas(), [resposta])
            self.assertIn(janela.t(titulo), self.textos(janela))
            self.assertIn(janela.t("uso_bloqueado", nomes="sda"), self.textos(janela))
            (self.pasta / "respostas").unlink()

    def test_historico_parado_depois_da_primeira_particao_nao_diz_que_terminou(self):
        (self.pasta / "segunda").touch()
        janela = self.esperando_chave()
        self.digitar_chave(janela, "135795" * 8)
        self.esperar(lambda: janela.historico.leituras and janela.historico.pergunta)
        self.botao(janela, janela.t("parar_leitura")).emit("clicked")
        self.esperar(lambda: not janela.ocupado)
        textos = self.textos(janela)
        self.assertIn(janela.t("historico_parado"), textos)
        self.assertNotIn(janela.t("historico_lido"), textos)
        self.assertIn("Windows em sda3", textos)

    def test_historico_sem_bloqueio_diz_o_motivo(self):
        (self.pasta / "sem-bloqueio").touch()
        janela = self.abrir()
        janela.ler_historico()
        self.esperar(lambda: not janela.ocupado)
        self.assertIn("Não foi possível bloquear a gravação em sda.", self.textos(janela))
        self.assertNotIn(janela.t("uso_bloqueado", nomes="sda"), self.textos(janela))
        self.assertEqual(self.respostas(), [], "a chave não é pedida")

    def test_ajudante_que_nao_abre_nao_aprova_nada(self):
        self.comando = (str(self.pasta / "nao-existe"),)
        janela = self.abrir()
        self.assertFalse([p.id for p in janela.verificacao.em_ordem() if p.tom == "bom"])
        self.assertEqual(len(janela.verificacao.prontas), len(modelo.ETAPAS))

    def test_segunda_abertura_mostra_a_primeira_e_a_queda_abre_o_menu(self):
        """O bb-diag-janela de verdade, numa sessão D-Bus só dele e sem o ajudante."""
        copia = self.pasta / "local"
        shutil.copytree(CHROOT / "usr/local", copia, ignore=shutil.ignore_patterns("__pycache__"))
        for nome, corpo in (("sudo", "exit 1"), ("xfce4-terminal", f'echo "$*" >> "{self.pasta}/menu"')):
            falso = copia / "bin" / nome
            falso.write_text(f"#!/bin/sh\n{corpo}\n", encoding="utf-8")
            falso.chmod(0o755)
        lancador = [sys.executable, "-I", str(copia / "bin/bb-diag-janela")]
        roteiro = """import os, signal, subprocess, sys, time
from gi.repository import Gio, GLib
primeira = subprocess.Popen(sys.argv[1:])
onibus = Gio.bus_get_sync(Gio.BusType.SESSION)
def aberta():
    return onibus.call_sync("org.freedesktop.DBus", "/", "org.freedesktop.DBus", "NameHasOwner",
                            GLib.Variant("(s)", ("com.benchboot.BBDiag",)), None, 0, -1, None)[0]
prazo = time.monotonic() + 30
while not aberta() and time.monotonic() < prazo:
    time.sleep(.2)
time.sleep(3)
print("segunda", subprocess.call(sys.argv[1:]), "primeira", primeira.poll(), flush=True)
print("menu", os.path.exists(os.environ["MENU"]), flush=True)
filho = open(f"/proc/{primeira.pid}/task/{primeira.pid}/children").read().split()[0]
os.kill(int(filho), signal.SIGSEGV)
print("depois", primeira.wait(30), "menu", os.path.exists(os.environ["MENU"]), flush=True)
"""
        res = subprocess.run(["dbus-run-session", "--", sys.executable, "-c", roteiro, *lancador], text=True, capture_output=True,
                             timeout=90, check=False, env={**os.environ, "PATH": f"{copia}/bin:{os.environ['PATH']}",
                                                           "MENU": str(self.pasta / "menu")})
        ditos = [linha for linha in res.stdout.splitlines() if linha.startswith(("segunda", "menu", "depois"))]
        self.assertEqual(ditos, ["segunda 0 primeira None", "menu False", "depois 0 menu True"], res.stderr)


if __name__ == "__main__":
    unittest.main()
