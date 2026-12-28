"""Testes da conferência da data e da hora. Nenhum acerta o relógio de verdade."""
import os
import subprocess
import tempfile
import unittest
from pathlib import Path

LIB = Path(__file__).resolve().parents[1] / "config/includes.chroot/usr/local/lib/bb-diag/relogio.sh"
# BIOS fixa, "date -s" anotado em vez de executado, e a ação chamada sem o ajudante.
FALSOS = """
uso_relogio_do_pc() { echo "$BIOS"; }
date() { if [[ "$1" == -s ]]; then echo "$2" >> "$ACERTOS"; else command date "$@"; fi; }
evento() { shift; jq -cn '{evento: "hora"} + ($ARGS.positional | map(split("=") | {key: .[0], value: .[1]}) | from_entries)' --args "$@"; }
acao() { relogio_evento; }
executar() { relogio_acertar "$2"; }
"""


class TestRelogio(unittest.TestCase):
    def setUp(self):
        pasta = tempfile.TemporaryDirectory()
        self.addCleanup(pasta.cleanup)
        self.acertos = Path(pasta.name) / "acertos"
        self.marca = Path(pasta.name) / "conferido"

    def rodar(self, comando, entrada="", bios="2026-12-27 20:44:10"):
        return subprocess.run(
            ["bash", "-uo", "pipefail", "-c", f'source "{LIB}"; {FALSOS} {comando}'],
            input=entrada, capture_output=True, text=True, check=False,
            env={**os.environ, "TZ": "America/Porto_Velho", "BIOS": bios,
                 "ACERTOS": str(self.acertos), "RELOGIO_CONFERIDO": str(self.marca)})

    def perguntar(self, entrada, **opcoes):
        res = self.rodar("relogio_perguntar", entrada, **opcoes)
        return res, self.acertos.read_text(encoding="utf-8").splitlines() if self.acertos.exists() else []

    def test_mostra_as_duas_leituras_da_bios(self):
        res, _ = self.perguntar("0\n")
        self.assertIn("1) 27/12/2026 20:44", res.stdout)
        self.assertIn("2) 27/12/2026 16:44", res.stdout)

    def test_bios_em_hora_local(self):
        res, acertos = self.perguntar("1\n")
        self.assertEqual((res.returncode, acertos), (0, ["2026-12-27 20:44:10"]))
        self.assertTrue(self.marca.exists())

    def test_bios_em_utc(self):
        _, acertos = self.perguntar("2\n")
        self.assertEqual(acertos, ["2026-12-27 16:44:10"])

    def test_hora_digitada_so_vale_se_existir(self):
        res, acertos = self.perguntar("3\n31/02/2027 10:00\n3\n2027-03-05 14:30\n3\n05/03/2027 14:30\n")
        self.assertEqual((res.returncode, acertos), (0, ["2027-03-05 14:30"]))
        self.assertEqual(res.stdout.count("inválida"), 2)

    def test_sem_conferir_nao_mexe_na_hora(self):
        for entrada in ("0\n", "", "\nx\n0\n"):
            res, acertos = self.perguntar(entrada)
            self.assertEqual((res.returncode, acertos), (1, []), repr(entrada))
        self.assertFalse(self.marca.exists())

    def test_acertar_recusa_o_que_nao_for_data(self):
        for texto in ("", "tomorrow", "2027-03-05", "2027-03-05 14:30; reboot", "2027-03-05 14:30\n"):
            self.assertEqual(self.rodar(f"relogio_acertar '{texto}'").returncode, 1, texto)
        self.assertFalse(self.acertos.exists() or self.marca.exists())

    def test_bios_que_nao_responde(self):
        res, acertos = self.perguntar("1\n2\n3\n05/03/2027 14:30\n", bios=" ")
        self.assertNotIn("1) ", res.stdout)
        self.assertEqual(acertos, ["2027-03-05 14:30"])
        self.assertIn("Relógio da BIOS: não lido", self.rodar("relogio_situacao", bios=" ").stdout)

    def test_laudo_diz_se_a_hora_foi_conferida(self):
        self.assertEqual(self.rodar("relogio_situacao").stdout,
                         "Hora NÃO conferida pelo técnico. Relógio da BIOS: 27/12/2026 20:44\n")
        self.marca.touch()
        self.assertIn("Hora conferida pelo técnico.", self.rodar("relogio_situacao").stdout)


if __name__ == "__main__":
    unittest.main()
