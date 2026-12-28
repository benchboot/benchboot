"""Testes da coleta do Histórico de Uso (historico-uso.sh): o disco lido nunca pode ser alterado."""
import hashlib
import importlib.util
import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

BASE = Path(__file__).resolve().parents[1] / "config/includes.chroot/usr/local/lib/bb-diag"
SCRIPT = BASE / "historico-uso.sh"
TEM_LEITORES = all(importlib.util.find_spec(nome) for nome in ("pyevtx", "pyregf"))
PODE_MONTAR = os.geteuid() == 0 and all(map(shutil.which, ("mkntfs", "ntfs-3g", "losetup")))


def rodar(comando, entrada="", **ambiente):
    return subprocess.run(
        ["bash", "-c", f'source "{BASE}/saude-disco.sh"; source "{SCRIPT}"; {comando}'],
        input=entrada, capture_output=True, text=True, check=False,
        env={**os.environ, "LANG": "pt_BR.UTF-8", "LC_ALL": "", **ambiente},
    )


class ComandosFalsos(unittest.TestCase):
    """Troca os comandos do sistema por versões que só anotam a chamada."""

    def setUp(self):
        pasta = tempfile.TemporaryDirectory()
        self.addCleanup(pasta.cleanup)
        self.pasta = Path(pasta.name)
        self.bin = self.pasta / "bin"
        self.bin.mkdir()

    def falso(self, nome, corpo):
        arquivo = self.bin / nome
        arquivo.write_text(f'#!/bin/bash\necho "{nome} $*" >> "{self.pasta}/chamadas"\n{corpo}\n', encoding="utf-8")
        arquivo.chmod(0o755)

    def chamadas(self):
        arquivo = self.pasta / "chamadas"
        return arquivo.read_text(encoding="utf-8") if arquivo.exists() else ""

    def rodar(self, comando, entrada=""):
        return rodar(comando, entrada, PATH=f"{self.bin}:{os.environ['PATH']}", SYS_BLOCK=str(self.pasta / "sys"))


class TestProteger(ComandosFalsos):
    def lsblk(self, montagem=""):
        self.falso("lsblk", f'case "$*" in *MOUNTPOINTS*) echo "{montagem}";; *) printf "sda\\nsda1\\nsda3\\n";; esac')

    def test_bloqueia_o_disco_e_todas_as_particoes(self):
        self.lsblk()
        self.falso("blockdev", '[[ $1 == --getro ]] && echo 1; exit 0')
        self.assertEqual(self.rodar("uso_proteger sda").returncode, 0)
        for nome in ("sda", "sda1", "sda3"):
            self.assertIn(f"blockdev --setro /dev/{nome}\n", self.chamadas())

    def test_recusa_disco_ja_montado(self):
        self.lsblk("/media/tecnico/Windows")
        self.falso("blockdev", "exit 0")
        res = self.rodar("uso_proteger sda")
        self.assertNotEqual(res.returncode, 0)
        self.assertIn("já está aberto", res.stdout)
        self.assertNotIn("blockdev", self.chamadas())

    def test_recusa_quando_o_bloqueio_nao_pega(self):
        self.lsblk()
        for corpo in ('[[ $1 == --setro ]] && exit 1; echo 1', '[[ $1 == --getro ]] && echo 0; exit 0'):
            with self.subTest(corpo=corpo):
                self.falso("blockdev", corpo)
                self.assertNotEqual(self.rodar("uso_proteger sda").returncode, 0)


class TestFluxo(ComandosFalsos):
    def discos(self, *linhas, **sistemas):
        """Cada linha é um disco. `sistemas` traz o sistema de arquivos de cada partição."""
        sistemas = sistemas or {"sda1": "vfat", "sda3": "ntfs"}
        casos = "".join(f'*FSTYPE*/dev/{nome}) echo "{tipo}";;\n' for nome, tipo in sistemas.items())
        nomes = "".join(f"{nome} part\\n" for nome in sistemas if nome != "sda")
        self.falso("lsblk", f'''case "$*" in
          *TRAN*) printf "{'\\n'.join(linhas)}\\n";;
          *MODEL*) echo 'Disco\\x20de\\x20Teste 100G';;
          {casos}*FSTYPE*) echo;;
          *MOUNTPOINTS*) echo;;
          *NAME,TYPE*) printf "sda disk\\n{nomes}";;
          *) printf "sda\\nsda1\\nsda3\\n";; esac''')
        self.falso("blkid", "exit 2")

    def ler(self, entrada=""):
        return self.rodar(f'historico_uso "{self.pasta}/Laudos"', entrada)

    def test_sem_bloqueio_nenhuma_particao_e_aberta(self):
        self.discos("sda 256000000000 disk sata")
        self.falso("blockdev", "exit 1")
        for nome in ("mount", "cryptsetup"):
            self.falso(nome, "exit 0")
        res = self.rodar(f'historico_uso "{self.pasta}/Laudos"')
        self.assertNotRegex(self.chamadas(), r"(?m)^(mount|cryptsetup) ")
        self.assertNotIn("Bloqueado para gravação", res.stdout)
        self.assertIn("Nenhum Windows foi lido", res.stdout)

    def test_disco_usb_fica_de_fora(self):
        self.discos("sdb 128000000000 disk usb")
        self.falso("blockdev", "echo 1")
        res = self.rodar(f'historico_uso "{self.pasta}/Laudos"')
        self.assertNotIn("blockdev", self.chamadas())
        self.assertIn("Disco USB: não é lido", res.stdout)

    def test_diz_o_que_achou_em_cada_particao(self):
        self.discos("sda 256000000000 disk nvme", sda1="vfat", sda2="", sda3="ext4")
        self.falso("blockdev", "echo 1")
        res = self.ler()
        self.assertIn("sda: Disco de Teste 100G", res.stdout)
        self.assertIn("sda1: vfat, não é do Windows", res.stdout)
        self.assertIn("sda2: sistema de arquivos não reconhecido", res.stdout)
        self.assertIn("sda3: ext4, não é do Windows", res.stdout)
        # Mesmo sem Windows, o disco fica bloqueado: a tela diz isso.
        self.assertIn("blockdev --setro /dev/sda\n", self.chamadas())
        self.assertIn("Bloqueado para gravação", res.stdout)
        self.assertNotIn("RAID/VMD", res.stdout)

    def test_disco_sem_particao(self):
        self.discos("sda 256000000000 disk nvme", sda="")
        self.falso("blockdev", "echo 1")
        res = self.ler()
        self.assertIn("Nenhuma partição encontrada", res.stdout)
        self.assertNotEqual(res.returncode, 0)

    def test_sem_disco_interno_sugere_olhar_a_bios(self):
        self.discos("sdb 128000000000 disk usb")
        self.assertIn("RAID/VMD", self.ler().stdout)

    def test_acha_o_windows_que_o_udev_nao_anotou(self):
        self.discos("sda 256000000000 disk nvme", sda3="")
        self.falso("blkid", '[[ "$*" == *sda3 ]] && echo ntfs')
        self.falso("blockdev", "echo 1")
        self.falso("mount", "exit 1")
        res = self.ler()
        self.assertIn("sda3: ntfs", res.stdout)
        self.assertRegex(self.chamadas(), r"mount -t ntfs-3g -o ro,\S+ /dev/sda3 ")
        self.assertIn("Não foi possível abrir /dev/sda3", res.stdout)

    def test_bitlocker_sem_chave_nao_e_aberto(self):
        self.discos("sda 256000000000 disk sata", sda3="BitLocker")
        self.falso("blockdev", "echo 1")
        self.falso("cryptsetup", "exit 0")
        res = self.rodar(f'historico_uso "{self.pasta}/Laudos"', "n\n")
        self.assertIn("BitLocker", res.stdout)
        self.assertNotIn("cryptsetup", self.chamadas())

    def test_bitlocker_abre_so_para_leitura(self):
        self.falso("cryptsetup", "exit 0")
        self.assertEqual(self.rodar("uso_abrir_bitlocker sda3", "s\n").returncode, 0)
        self.assertIn("cryptsetup open --type bitlk --readonly /dev/sda3 ", self.chamadas())

    def test_bitlocker_avisa_a_chave_errada_e_deixa_tentar_de_novo(self):
        self.falso("cryptsetup", f'[[ $(grep -c "^cryptsetup" "{self.pasta}/chamadas") -ge 2 ]]')
        res = self.rodar("uso_abrir_bitlocker sda3", "s\ns\n")
        self.assertEqual(res.returncode, 0)
        self.assertEqual(res.stdout.count("não abriu com essa chave"), 1)

    def test_bitlocker_desiste_e_diz_que_nao_leu(self):
        self.falso("cryptsetup", "exit 1")
        res = self.rodar("uso_abrir_bitlocker sda3", "s\nn\n")
        self.assertNotEqual(res.returncode, 0)
        self.assertIn("não foi lida", res.stdout)

    def test_mensagens_em_ingles_fora_do_portugues(self):
        res = rodar("uso_t sim yes", LANG="es_MX.UTF-8")
        self.assertEqual(res.stdout, "yes\n")


class TestContagem(ComandosFalsos):
    def test_setores_gravados_vem_do_kernel(self):
        (self.pasta / "sys/sda").mkdir(parents=True)
        (self.pasta / "sys/sda/stat").write_text(" 10 1 200 3 4 0 56 7 0 8 9\n", encoding="utf-8")
        self.assertEqual(self.rodar("uso_setores_gravados sda").stdout.strip(), "56")
        self.assertEqual(self.rodar("uso_setores_gravados sdz").stdout.strip(), "")


class TestRelogio(ComandosFalsos):
    """O relógio do PC antes de o Linux o acertar pela internet."""

    def test_usa_a_hora_lida_pelo_kernel_no_boot(self):
        self.falso("dmesg", "echo '[    2.500000] rtc_cmos rtc_cmos: setting system clock to 2026-06-10T08:00:00 UTC (1781078400)'")
        self.assertEqual(self.rodar("uso_relogio_do_pc 62.90").stdout, "2026-06-10 08:01:00\n")

    def test_nada_aqui_usa_a_rede(self):
        # O PRIVACY.md promete que o BB Diag roda sem internet.
        codigo = SCRIPT.read_text(encoding="utf-8") + (BASE / "historico_uso.py").read_text(encoding="utf-8")
        self.assertNotRegex(codigo, r"\b(socket|urllib|http|curl|wget|ntp\w*)\b")


class TestAchar(unittest.TestCase):
    def test_ignora_maiusculas(self):
        with tempfile.TemporaryDirectory() as pasta:
            (Path(pasta) / "WINDOWS/system32").mkdir(parents=True)
            self.assertEqual(rodar(f'uso_achar "{pasta}" Windows System32').stdout.strip(),
                             f"{pasta}/WINDOWS/system32")
            self.assertNotEqual(rodar(f'uso_achar "{pasta}" Windows config').returncode, 0)


@unittest.skipUnless(PODE_MONTAR, "precisa de root, ntfs-3g e losetup")
class TestDiscoReal(unittest.TestCase):
    """Lê uma partição NTFS de verdade e confere que nenhum byte mudou."""

    def setUp(self):
        pasta = tempfile.TemporaryDirectory()
        self.addCleanup(pasta.cleanup)
        self.pasta = Path(pasta.name)
        self.imagem = self.pasta / "disco.img"
        with open(self.imagem, "wb") as imagem:
            imagem.truncate(64 * 1024 * 1024)
        subprocess.run(["mkntfs", "-F", "-Q", "-q", self.imagem], check=True, capture_output=True)
        self.dispositivo = subprocess.run(["losetup", "-f", "--show", self.imagem], check=True,
                                          capture_output=True, text=True).stdout.strip()
        self.addCleanup(subprocess.run, ["losetup", "-d", self.dispositivo], check=False)
        # O bloqueio de gravação do teste anterior fica no dispositivo de loop.
        subprocess.run(["blockdev", "--setrw", self.dispositivo], check=True)

    def gravar_windows(self):
        ponto = self.pasta / "windows"
        ponto.mkdir()
        subprocess.run(["ntfs-3g", self.dispositivo, ponto], check=True)
        try:
            config = ponto / "Windows/System32/config"
            logs = ponto / "Windows/System32/winevt/Logs"
            config.mkdir(parents=True)
            logs.mkdir(parents=True)
            for nome in ("SYSTEM", "SYSTEM.LOG1", "SOFTWARE"):
                (config / nome).write_bytes(nome.encode() * 100)
            (logs / "System.evtx").write_bytes(b"ElfFile" * 500)
            (ponto / "Users").mkdir()
            (ponto / "Users/segredo.txt").write_text("documento", encoding="utf-8")
        finally:
            subprocess.run(["umount", ponto], check=True)

    def soma(self):
        subprocess.run(["sync"], check=True)
        return hashlib.sha256(self.imagem.read_bytes()).hexdigest()

    def ler(self):
        destino = self.pasta / "coleta"
        destino.mkdir()
        return rodar(f'uso_copiar_registros "{self.dispositivo}" "{destino}"'), destino

    def test_copia_os_registros_sem_mudar_o_disco(self):
        self.gravar_windows()
        subprocess.run(["blockdev", "--setro", self.dispositivo], check=True)
        antes = self.soma()
        res, destino = self.ler()
        self.assertEqual(res.returncode, 0, res.stdout + res.stderr)
        self.assertEqual(self.soma(), antes)
        self.assertEqual(sorted(p.name for p in destino.iterdir()),
                         ["SOFTWARE", "SYSTEM", "SYSTEM.LOG1", "System.evtx"])
        self.assertEqual((destino / "System.evtx").read_bytes(), b"ElfFile" * 500)
        self.assertNotIn(self.dispositivo, Path("/proc/mounts").read_text(encoding="utf-8"))

    def test_particao_sem_windows(self):
        subprocess.run(["blockdev", "--setro", self.dispositivo], check=True)
        res, destino = self.ler()
        self.assertEqual(res.returncode, 2)
        self.assertIn("não tem Windows instalado", res.stdout)
        self.assertEqual(list(destino.iterdir()), [])

    @unittest.skipUnless(TEM_LEITORES, "precisa de python3-libevtx e python3-libregf")
    def test_pasta_final_com_registros_corrompidos(self):
        # Os arquivos de teste não são registros válidos: o relatório tem de sair e dizer isso.
        self.gravar_windows()
        subprocess.run(["blockdev", "--setro", self.dispositivo], check=True)
        antes = self.soma()
        self.pasta.chmod(0o755)
        lib = self.pasta / "lib"  # o usuário nobody precisa conseguir ler o script
        shutil.copytree(BASE, lib)
        (self.pasta / "python3").symlink_to(sys.executable)
        nome, final = Path(self.dispositivo).name, self.pasta / "Laudos/Historico"
        res = rodar(f'USO_PASTA_LIB="{lib}"; uso_ler_particao {nome} {nome} ntfs "{final}" 0',
                    PATH=f"{self.pasta}:{os.environ['PATH']}")
        self.assertEqual(res.returncode, 0, res.stdout + res.stderr)
        self.assertEqual(self.soma(), antes)
        self.assertIn("NÃO FOI POSSÍVEL AVALIAR", (final / "relatorio.txt").read_text(encoding="utf-8-sig"))
        subprocess.run(["sha256sum", "--quiet", "-c", "SHA256.txt"], cwd=final, check=True)
        self.assertNotIn("segredo", " ".join(map(str, final.rglob("*"))))


if __name__ == "__main__":
    unittest.main()
