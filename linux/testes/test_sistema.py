"""Testes dos ajustes do sistema do BB Diag: menu de boot e atalho da área de trabalho."""
import hashlib
import os
import subprocess
import tempfile
import unittest
from pathlib import Path

CONFIG = Path(__file__).resolve().parent.parent / "config"
HOOK = CONFIG / "hooks/normal/0200-menu-de-boot.hook.binary"
CHROOT = CONFIG / "includes.chroot"
ATALHO = CHROOT / "etc/skel/Desktop/bb-diag.desktop"


class PastaTemporaria(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.pasta = Path(tmp.name)


class MenuDeBoot(PastaTemporaria):
    def preparar(self, grub, isolinux):
        (self.pasta / "boot/grub").mkdir(parents=True)
        (self.pasta / "isolinux").mkdir()
        (self.pasta / "boot/grub/config.cfg").write_text(grub)
        (self.pasta / "isolinux/isolinux.cfg").write_text(isolinux)
        return subprocess.run(["sh", str(HOOK)], cwd=self.pasta).returncode

    def test_contagem_em_uefi_e_bios(self):
        rc = self.preparar("set default=0\n\nsource /boot/grub/theme.cfg\n",
                           "include menu.cfg\ndefault vesamenu.c32\nprompt 0\ntimeout 0\n")
        self.assertEqual(rc, 0)
        self.assertEqual((self.pasta / "boot/grub/config.cfg").read_text(),
                         "set default=0\nset timeout_style=menu\nset timeout=5\n\nsource /boot/grub/theme.cfg\n")
        self.assertEqual((self.pasta / "isolinux/isolinux.cfg").read_text(),
                         "include menu.cfg\ndefault vesamenu.c32\nprompt 0\ntimeout 50\n")

    def test_arquivo_diferente_do_esperado_para_o_build(self):
        self.assertNotEqual(self.preparar("set default=0\n", "timeout 30\n"), 0)


class AtalhoConfiavel(PastaTemporaria):
    def rodar(self, conteudo):
        bin_ = self.pasta / "bin"
        bin_.mkdir()
        (bin_ / "xdg-user-dir").write_text(f'#!/bin/sh\necho "{self.pasta}/Área de trabalho"\n')
        (bin_ / "gio").write_text(f'#!/bin/sh\nprintf "%s\\n" "$@" > "{self.pasta}/gio"\n')
        for p in bin_.iterdir():
            p.chmod(0o755)
        (self.pasta / "Área de trabalho").mkdir()
        self.atalho = self.pasta / "Área de trabalho/bb-diag.desktop"
        if conteudo is not None:
            self.atalho.write_bytes(conteudo)
        subprocess.run(["sh", str(CHROOT / "usr/local/bin/bb-diag-atalho")], check=True,
                       env=dict(os.environ, PATH=f"{bin_}:{os.environ['PATH']}", BB_DIAG_ATALHO=str(ATALHO)))
        chamada = self.pasta / "gio"
        return chamada.read_text().splitlines() if chamada.exists() else None

    def test_atalho_da_iso_e_marcado(self):
        self.assertEqual(self.rodar(ATALHO.read_bytes()),
                         ["set", "-t", "string", str(self.atalho), "metadata::xfce-exe-checksum",
                          hashlib.sha256(ATALHO.read_bytes()).hexdigest()])

    def test_atalho_alterado_continua_com_aviso(self):
        self.assertIsNone(self.rodar(ATALHO.read_bytes() + b"Exec=outro\n"))

    def test_sem_atalho_nao_falha(self):
        self.assertIsNone(self.rodar(None))


if __name__ == "__main__":
    unittest.main()
