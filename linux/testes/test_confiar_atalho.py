"""Testes do script que marca só o atalho bb-diag.desktop como confiável no XFCE."""
import hashlib
import os
import stat
import subprocess
import tempfile
import unittest
from pathlib import Path

RAIZ = Path(__file__).resolve().parents[1]
SCRIPT = RAIZ / "config/includes.chroot/usr/local/lib/bb-diag/confiar-atalho.sh"
AUTOSTART = RAIZ / "config/includes.chroot/etc/xdg/autostart/bb-diag-confiar-atalho.desktop"


def criar_gio_falso(pasta_bin: Path, log: Path) -> None:
    gio = pasta_bin / "gio"
    gio.write_text(
        f'#!/bin/sh\nprintf "%s\\n" "$*" >> "{log}"\n',
        encoding="utf-8",
    )
    gio.chmod(gio.stat().st_mode | stat.S_IXUSR)


class TestConfiarAtalho(unittest.TestCase):
    def _rodar(self, desktop: Path, pasta_bin: Path) -> tuple[subprocess.CompletedProcess, list[str]]:
        log = pasta_bin / "gio.log"
        criar_gio_falso(pasta_bin, log)
        env = os.environ.copy()
        env["XDG_DESKTOP_DIR"] = str(desktop)
        env["PATH"] = f"{pasta_bin}:{env['PATH']}"
        res = subprocess.run(["sh", str(SCRIPT)], env=env, capture_output=True, text=True, check=False)
        linhas = log.read_text(encoding="utf-8").splitlines() if log.exists() else []
        return res, linhas

    def test_autostart_existe_e_roda_script_so_no_xfce(self):
        self.assertTrue(AUTOSTART.is_file(), f"Autostart ausente: {AUTOSTART}")
        texto = AUTOSTART.read_text(encoding="utf-8")
        self.assertIn("Exec=/usr/local/lib/bb-diag/confiar-atalho.sh", texto)
        self.assertIn("OnlyShowIn=XFCE;", texto)
        self.assertIn("NoDisplay=true", texto)

    def test_marca_somente_bb_diag_desktop_com_sha256_correto(self):
        with tempfile.TemporaryDirectory() as tmp:
            base = Path(tmp)
            desktop = base / "Desktop"
            desktop.mkdir()
            pasta_bin = base / "bin"
            pasta_bin.mkdir()

            atalho = desktop / "bb-diag.desktop"
            atalho.write_text("[Desktop Entry]\nName=BB Diag\n", encoding="utf-8")
            outro = desktop / "outro.desktop"
            outro.write_text("[Desktop Entry]\nName=Outro\n", encoding="utf-8")

            esperado = hashlib.sha256(atalho.read_bytes()).hexdigest()
            res, linhas = self._rodar(desktop, pasta_bin)

            self.assertEqual(res.returncode, 0, res.stderr)
            self.assertEqual(linhas, [f"set -t string {atalho} metadata::xfce-exe-checksum {esperado}"])

    def test_ignora_symlink(self):
        with tempfile.TemporaryDirectory() as tmp:
            base = Path(tmp)
            desktop = base / "Desktop"
            desktop.mkdir()
            pasta_bin = base / "bin"
            pasta_bin.mkdir()

            alvo = base / "malicioso.desktop"
            alvo.write_text("[Desktop Entry]\nExec=id\n", encoding="utf-8")
            (desktop / "bb-diag.desktop").symlink_to(alvo)

            res, linhas = self._rodar(desktop, pasta_bin)

            self.assertEqual(res.returncode, 0, res.stderr)
            self.assertEqual(linhas, [])

    def test_sem_atalho_sai_sem_erro(self):
        with tempfile.TemporaryDirectory() as tmp:
            base = Path(tmp)
            desktop = base / "Desktop"
            desktop.mkdir()
            pasta_bin = base / "bin"
            pasta_bin.mkdir()

            res, linhas = self._rodar(desktop, pasta_bin)

            self.assertEqual(res.returncode, 0, res.stderr)
            self.assertEqual(linhas, [])


if __name__ == "__main__":
    unittest.main()
