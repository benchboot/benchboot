"""Testes do ajuste de contagem regressiva (5 s) no menu de boot (UEFI/GRUB e BIOS/syslinux)."""
import subprocess
import tempfile
import unittest
from pathlib import Path

RAIZ = Path(__file__).resolve().parents[1]
HOOK = RAIZ / "config/hooks/normal/0200-boot-timeout.hook.binary"


class TestBootTimeout(unittest.TestCase):
    def _rodar(self, binary_dir: Path) -> subprocess.CompletedProcess:
        return subprocess.run(
            ["sh", str(HOOK), str(binary_dir)],
            capture_output=True,
            text=True,
            check=False,
        )

    def test_grub_substitui_timeout_existente(self):
        with tempfile.TemporaryDirectory() as tmp:
            binary = Path(tmp)
            grub = binary / "boot/grub/grub.cfg"
            grub.parent.mkdir(parents=True)
            grub.write_text(
                "set default=0\nset timeout=-1\nmenuentry 'BB Diag' {\n  linux /live/vmlinuz\n}\n",
                encoding="utf-8",
            )

            res = self._rodar(binary)
            self.assertEqual(res.returncode, 0, res.stderr)
            texto = grub.read_text(encoding="utf-8")
            self.assertIn("set timeout=5\n", texto)
            self.assertNotIn("set timeout=-1", texto)

    def test_grub_adiciona_timeout_quando_ausente(self):
        with tempfile.TemporaryDirectory() as tmp:
            binary = Path(tmp)
            grub = binary / "boot/grub/grub.cfg"
            grub.parent.mkdir(parents=True)
            grub.write_text(
                "set default=0\nmenuentry 'BB Diag' {\n  linux /live/vmlinuz\n}\n",
                encoding="utf-8",
            )

            res = self._rodar(binary)
            self.assertEqual(res.returncode, 0, res.stderr)
            texto = grub.read_text(encoding="utf-8")
            self.assertIn("set timeout=5\n", texto)

    def test_syslinux_substitui_timeout_0_por_50_decimos(self):
        with tempfile.TemporaryDirectory() as tmp:
            binary = Path(tmp)
            iso_cfg = binary / "isolinux/isolinux.cfg"
            iso_cfg.parent.mkdir(parents=True)
            iso_cfg.write_text(
                "include menu.cfg\ndefault vesamenu.c32\nprompt 0\ntimeout 0\n",
                encoding="utf-8",
            )

            res = self._rodar(binary)
            self.assertEqual(res.returncode, 0, res.stderr)
            texto = iso_cfg.read_text(encoding="utf-8")
            self.assertIn("timeout 50\n", texto)
            self.assertNotIn("timeout 0\n", texto)

    def test_syslinux_adiciona_timeout_quando_ausente(self):
        with tempfile.TemporaryDirectory() as tmp:
            binary = Path(tmp)
            iso_cfg = binary / "isolinux/isolinux.cfg"
            iso_cfg.parent.mkdir(parents=True)
            iso_cfg.write_text(
                "include menu.cfg\ndefault vesamenu.c32\nprompt 0\n",
                encoding="utf-8",
            )

            res = self._rodar(binary)
            self.assertEqual(res.returncode, 0, res.stderr)
            texto = iso_cfg.read_text(encoding="utf-8")
            self.assertIn("timeout 50\n", texto)

    def test_sem_argumento_usa_diretorio_atual(self):
        with tempfile.TemporaryDirectory() as tmp:
            binary = Path(tmp)
            grub = binary / "boot/grub/grub.cfg"
            grub.parent.mkdir(parents=True)
            grub.write_text("set default=0\nset timeout=-1\n", encoding="utf-8")

            res = subprocess.run(
                ["sh", str(HOOK)],
                cwd=str(binary),
                capture_output=True,
                text=True,
                check=False,
            )
            self.assertEqual(res.returncode, 0, res.stderr)
            self.assertIn("set timeout=5\n", grub.read_text(encoding="utf-8"))

    def test_falha_se_nao_encontrar_nenhum_menu(self):
        with tempfile.TemporaryDirectory() as tmp:
            res = self._rodar(Path(tmp))
            self.assertNotEqual(res.returncode, 0)


if __name__ == "__main__":
    unittest.main()
