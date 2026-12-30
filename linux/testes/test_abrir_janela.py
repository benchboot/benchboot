"""Testes do bb-diag-janela: qualquer falha da janela tem de levar ao menu de terminal."""
import os
import re
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

LANCADOR = Path(__file__).resolve().parents[1] / "config/includes.chroot/usr/local/bin/bb-diag-janela"
# No lugar da janela de verdade. O corpo de "run" muda em cada teste.
JANELA = """import os, sys, time
class Aplicativo:
    def __init__(self, ao_aparecer):
        self.ao_aparecer = ao_aparecer
    def register(self, _):
        pass
    def get_is_remote(self):
        return {remota}
    def run(self, _):
        {corpo}
"""


class TestAbrirJanela(unittest.TestCase):
    def abrir(self, corpo, remota=False, janela=JANELA):
        """Devolve o que o menu de terminal recebeu, ou None se ele não abriu."""
        with tempfile.TemporaryDirectory() as temporaria:
            pasta = Path(temporaria)
            (pasta / "bin").mkdir()
            (pasta / "lib/bb-diag/janela").mkdir(parents=True)
            shutil.copy(LANCADOR, pasta / "bin")
            lancador = pasta / "bin/bb-diag-janela"
            lancador.write_text(re.sub(r"\nESPERA = \d+", "\nESPERA = 2", lancador.read_text(encoding="utf-8")), encoding="utf-8")
            (pasta / "lib/bb-diag/janela/app.py").write_text(janela.format(corpo=corpo, remota=remota), encoding="utf-8")
            terminal = pasta / "bin/xfce4-terminal"
            terminal.write_text(f'#!/bin/sh\necho "$*" > "{pasta}/menu"\n', encoding="utf-8")
            terminal.chmod(0o755)
            res = subprocess.run(["python3", "-I", lancador], capture_output=True, text=True, timeout=30, check=False,
                                 env={**os.environ, "PATH": f"{pasta}/bin:{os.environ['PATH']}"})
            self.assertEqual(res.returncode, 0, res.stderr)
            menu = pasta / "menu"
            return menu.read_text(encoding="utf-8") if menu.exists() else None

    def test_falha_da_janela_abre_o_menu(self):
        casos = {
            "erro ao abrir": "raise RuntimeError('sem tela')",
            "saiu sem aparecer": "return 0",
            "derrubada antes de aparecer": "os.abort()",
            "travada": "time.sleep(60)",
            "derrubada depois de aparecer": "self.ao_aparecer(); os.kill(os.getpid(), 11)",
        }
        for nome, corpo in casos.items():
            with self.subTest(nome):
                self.assertRegex(self.abrir(corpo) or "", r"-x /usr/local/bin/bb-diag --sem-janela$")

    def test_sem_gtk_abre_o_menu(self):
        self.assertIn("bb-diag", self.abrir("", janela="raise ImportError('gi')") or "")

    def test_janela_fechada_pelo_tecnico_nao_abre_o_menu(self):
        self.assertIsNone(self.abrir("self.ao_aparecer(); time.sleep(3); return 0"))

    def test_segunda_janela_so_mostra_a_primeira(self):
        self.assertIsNone(self.abrir("return 0", remota=True))


if __name__ == "__main__":
    unittest.main()
