"""Testes da escolha da pasta dos laudos, inclusive num pendrive Ventoy em uso."""
import os
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

LIB = Path(__file__).resolve().parents[1] / "config/includes.chroot/usr/local/lib/bb-diag/pasta-laudos.sh"


def rodar(comando, entrada="", **ambiente):
    return subprocess.run(
        ["bash", "-uo", "pipefail", "-c", f'source "{LIB}"; {comando}'],
        input=entrada, capture_output=True, text=True, check=False, env={**os.environ, **ambiente},
    )


class TestDiscoUsb(unittest.TestCase):
    def em_usb(self, saida):
        return rodar(f"lsblk() {{ printf '{saida}'; }}; laudos_em_usb /dev/x").returncode == 0

    def test_so_aceita_disco_usb(self):
        self.assertTrue(self.em_usb(r"part \ndisk usb\n"))
        self.assertTrue(self.em_usb(r"dm \npart \ndisk usb\n"))
        for interno in ("sata", "nvme", ""):
            self.assertFalse(self.em_usb(rf"part \ndisk {interno}\n"), interno)

    def test_lista_so_particoes_que_servem(self):
        res = rodar(
            "lsblk() { printf '%s\\n' '/dev/sdb disk' '/dev/sdb1 part exfat Meu\\x20Disco' '/dev/sdb2 part vfat VTOYEFI'"
            " '/dev/sdb3 part ext4' '/dev/sdb4 part'; }; laudos_particoes", LAUDOS_VENTOY="/dev/nao-existe")
        self.assertEqual(res.stdout, "/dev/sdb1\n")

    def test_particao_interna_nunca_e_montada(self):
        res = rodar(
            "laudos_particoes() { echo /dev/sda1; }; lsblk() { printf 'part \\ndisk sata\\n'; };"
            "mount() { echo MONTOU >&2; }; laudos_no_usb")
        self.assertEqual((res.returncode, res.stdout, res.stderr), (1, "", ""))


class TestMemoria(unittest.TestCase):
    def setUp(self):
        self.base = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, self.base)
        self.memoria = self.base / "memoria"
        self.usb = self.base / "Meu Disco"
        self.usb.mkdir()

    def rodar(self, comando, entrada=""):
        return rodar(comando, entrada, LAUDOS_MEMORIA=str(self.memoria), USB=str(self.usb))

    def test_sem_usb_fica_na_memoria_e_avisa(self):
        res = self.rodar('laudos_no_usb() { return 1; }; laudos_atualizar; echo "$LAUDOS"; laudos_aviso')
        self.assertEqual(res.stdout.splitlines()[0], str(self.memoria))
        self.assertIn("OS LAUDOS SERÃO PERDIDOS AO DESLIGAR O PC", res.stdout)

    def test_com_usb_nao_avisa(self):
        res = self.rodar('laudos_no_usb() { echo "$USB"; }; laudos_atualizar; echo "$LAUDOS"; laudos_aviso')
        self.assertEqual(res.stdout, f"{self.usb}\n")

    def test_usb_conectado_depois_recebe_os_laudos_ja_feitos(self):
        res = self.rodar(
            'laudos_no_usb() { return 1; }; laudos_atualizar; mkdir "$LAUDOS/pasta"; echo a > "$LAUDOS/pasta/a.txt"; touch "$LAUDOS/.bb-diag-teste-1.json";'
            'laudos_no_usb() { echo "$USB"; }; laudos_atualizar; echo "$LAUDOS"')
        self.assertEqual(res.stdout, f"{self.usb}\n")
        self.assertEqual((self.usb / "pasta/a.txt").read_text(encoding="utf-8"), "a\n")
        self.assertFalse((self.usb / ".bb-diag-teste-1.json").exists(), "registro de um teste que ainda roda")

    def test_copia_que_falha_mantem_a_memoria(self):
        res = self.rodar(
            'mkdir -p "$LAUDOS_MEMORIA"; touch "$LAUDOS_MEMORIA/a.txt"; laudos_no_usb() { echo "$USB"; }; cp() { return 1; }; laudos_atualizar; laudos_na_memoria')
        self.assertEqual(res.returncode, 0)

    def test_sair_com_laudos_na_memoria_pede_confirmacao(self):
        preparo = 'laudos_no_usb() { return 1; }; laudos_atualizar; '
        self.assertEqual(self.rodar(preparo + "laudos_pode_sair").returncode, 0)
        preparo += 'touch "$LAUDOS/a.txt"; '
        self.assertEqual(self.rodar(preparo + "laudos_pode_sair", "\n").returncode, 1)
        self.assertEqual(self.rodar(preparo + "laudos_pode_sair", "s\n").returncode, 0)


@unittest.skipUnless(
    os.geteuid() == 0 and Path("/dev/mapper/control").exists()
    and shutil.which("dmsetup") and shutil.which("mkfs.vfat"),
    "precisa de root, device-mapper e dosfstools")
class TestPendriveVentoyEmUso(unittest.TestCase):
    """Repete o que o Ventoy faz: a ISO e a partição inteira viram dispositivos do device-mapper."""

    NOME = "BBTesteVentoyPart"

    def executar(self, *comando):
        return subprocess.run(comando, check=True, capture_output=True, text=True).stdout.strip()

    def setUp(self):
        pasta = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, pasta)
        imagem = pasta / "pendrive.img"
        with imagem.open("wb") as arquivo:
            arquivo.truncate(64 * 1024 * 1024)
        self.executar("mkfs.vfat", str(imagem))
        self.particao = self.executar("losetup", "--find", "--show", str(imagem))
        self.addCleanup(self.executar, "losetup", "-d", self.particao)
        for nome, setores in (("BBTesteIso", 2048), (self.NOME, 64 * 2048)):
            self.executar("dmsetup", "create", nome, "--table", f"0 {setores} linear {self.particao} 0")
            self.addCleanup(self.executar, "dmsetup", "remove", "--retry", nome)

    def test_grava_pela_particao_que_o_ventoy_oferece(self):
        ponto = f"/mnt/benchboot-{self.NOME}"
        self.addCleanup(subprocess.run, ["rmdir", ponto], check=False)
        self.addCleanup(subprocess.run, ["umount", ponto], check=False)
        # Só o transporte e a lista são simulados: não há USB de verdade no teste.
        comum = (f'laudos_em_usb() {{ [[ "$1" == "{self.particao}" || "$1" == "$LAUDOS_VENTOY" ]]; }};'
                 f'lsblk() {{ echo "{self.particao} part vfat Ventoy"; }}; laudos_no_usb')

        so_original = rodar(comum, LAUDOS_VENTOY="/dev/nao-existe")
        self.assertEqual((so_original.returncode, so_original.stdout), (1, ""), "a partição deveria estar ocupada")

        res = rodar(comum, LAUDOS_VENTOY=f"/dev/mapper/{self.NOME}")
        self.assertEqual((res.returncode, res.stdout), (0, f"{ponto}/Laudos\n"), res.stderr)
        self.assertEqual(list(Path(ponto, "Laudos").iterdir()), [])


if __name__ == "__main__":
    unittest.main()
