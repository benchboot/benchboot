"""Abre a janela de verdade, com um ajudante de exemplo no lugar do acao.py. Precisa de GTK 4 e de uma tela
(no CI, xvfb-run). Sem eles, os testes são pulados."""
import itertools
import json
import os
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
for evento in json.loads(EVENTOS).get(sys.argv[2], []):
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
                    self.teclar(janela, f"<Alt>{numero}")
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

    def test_ajudante_que_nao_abre_nao_aprova_nada(self):
        self.comando = (str(self.pasta / "nao-existe"),)
        janela = self.abrir()
        self.assertFalse([p.id for p in janela.verificacao.em_ordem() if p.tom == "bom"])
        self.assertEqual(len(janela.verificacao.prontas), len(modelo.ETAPAS))


if __name__ == "__main__":
    unittest.main()
