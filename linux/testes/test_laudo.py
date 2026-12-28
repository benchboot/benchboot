"""Testes da gravação dos laudos e da abertura da pasta de laudos."""
import os
import subprocess
import tempfile
import unittest
from pathlib import Path

BASE = Path(__file__).resolve().parents[1] / "config/includes.chroot/usr/local"
LAUDO = BASE / "lib/bb-diag/laudo.sh"
TESTES = BASE / "lib/bb-diag/testes.sh"


def rodar(comando, entrada="", **ambiente):
    return subprocess.run(
        ["bash", "-c", f'source "{LAUDO}"; {comando}'],
        input=entrada, capture_output=True, text=True, check=False,
        env={**os.environ, "ESPERA_PASTA": "0.3", **ambiente},
    )


class TestSalvar(unittest.TestCase):
    def setUp(self):
        self.pasta = tempfile.TemporaryDirectory()
        self.addCleanup(self.pasta.cleanup)
        self.arquivo = Path(self.pasta.name) / "laudo.txt"

    def salvar(self, entrada, opcao=""):
        return rodar(f'salvar {opcao} "{self.arquivo}"', entrada)

    def test_cores_ficam_na_tela_e_nao_no_arquivo(self):
        entrada = "\x1b[1mBB DIAG\x1b[0m  -  23/12\n\x1b[32mBOA\x1b[0m \\ 100%  \n"
        self.assertEqual(self.salvar(entrada).stdout, entrada)
        self.assertEqual(self.arquivo.read_text(encoding="utf-8"), "BB DIAG  -  23/12\nBOA \\ 100%  \n")

    def test_grava_ultima_linha_sem_quebra(self):
        self.salvar("a\nb")
        self.assertEqual(self.arquivo.read_text(encoding="utf-8"), "a\nb\n")

    def test_substitui_ou_acrescenta(self):
        self.salvar("velho\n")
        self.salvar("novo\n")
        self.salvar("mais\n", "-a")
        self.assertEqual(self.arquivo.read_text(encoding="utf-8"), "novo\nmais\n")


class TestAbrirPasta(unittest.TestCase):
    def abrir(self, sudo):
        with tempfile.TemporaryDirectory() as pasta:
            falso = Path(pasta) / "sudo"
            falso.write_text(f"#!/bin/sh\necho \"$@\" > '{pasta}/chamada'\n{sudo}\n", encoding="utf-8")
            falso.chmod(0o755)
            res = rodar('abrir_pasta "/mnt/Meus Laudos" tecnico', PATH=f"{pasta}:{os.environ['PATH']}")
            return res, (Path(pasta) / "chamada").read_text(encoding="utf-8").strip()

    def test_abre_como_usuario_da_area_de_trabalho(self):
        res, chamada = self.abrir("exit 0")
        self.assertEqual((res.returncode, res.stdout), (0, ""))
        self.assertEqual(chamada, "-u tecnico exo-open /mnt/Meus Laudos")

    def test_janela_que_continua_aberta_nao_e_erro(self):
        res, _ = self.abrir("exec sleep 1")
        self.assertEqual((res.returncode, res.stdout), (0, ""))

    def test_falha_mostra_onde_estao_os_laudos(self):
        res, _ = self.abrir("exit 1")
        self.assertEqual(res.returncode, 1)
        self.assertIn("Os laudos estão em: /mnt/Meus Laudos", res.stdout)


class TestLaudosSemCores(unittest.TestCase):
    def test_nenhum_laudo_colorido_vai_direto_para_o_arquivo(self):
        # O CSV da descarga não tem cores e é o único que ainda usa tee.
        usos = [li for li in TESTES.read_text(encoding="utf-8").splitlines() if "| tee" in li]
        self.assertEqual(len(usos), 1, usos)
        self.assertIn("$e,$r,$v,$p", usos[0])


if __name__ == "__main__":
    unittest.main()
