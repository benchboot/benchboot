"""Testes da identidade visual do BB Diag: ícones, papel de parede, painel e menu de boot."""
import struct
import subprocess
import tempfile
import unittest
import xml.etree.ElementTree as ET
from pathlib import Path

RAIZ = Path(__file__).resolve().parents[1]
REPO = RAIZ.parent
CHROOT = RAIZ / "config/includes.chroot"
BINARIO = RAIZ / "config/includes.binary"
ICONES = CHROOT / "usr/share/icons/hicolor/scalable/apps"
XFCONF = CHROOT / "etc/xdg/xfce4/xfconf/xfce-perchannel-xml"
PLYMOUTH = CHROOT / "usr/share/plymouth/themes/benchboot"
HOOK_MENU = RAIZ / "config/hooks/normal/0210-menu-de-boot.hook.binary"
HOOK_CHROOT = RAIZ / "config/hooks/normal/0110-identidade.hook.chroot"


def tamanho_png(arquivo: Path) -> tuple[int, int]:
    dados = arquivo.read_bytes()
    assert dados[:8] == b"\x89PNG\r\n\x1a\n", f"{arquivo} não é PNG"
    return struct.unpack(">II", dados[16:24])


class TestAtalhoEIcones(unittest.TestCase):
    def test_atalho_usa_o_icone_do_bb_diag_no_atalho_e_na_janela(self):
        atalho = (CHROOT / "etc/skel/Desktop/bb-diag.desktop").read_text(encoding="utf-8")
        self.assertIn("\nIcon=bb-diag\n", atalho)
        terminal = (CHROOT / "usr/share/applications/bb-diag-terminal.desktop").read_text(encoding="utf-8")
        self.assertIn("--icon bb-diag ", terminal)

    def test_atalho_e_inicio_abrem_a_janela_e_o_menu_de_terminal_continua_no_menu(self):
        atalho = CHROOT / "etc/skel/Desktop/bb-diag.desktop"
        self.assertIn("\nExec=/usr/local/bin/bb-diag-janela\n", atalho.read_text(encoding="utf-8"))
        self.assertEqual(atalho.read_bytes(), (CHROOT / "etc/xdg/autostart/bb-diag.desktop").read_bytes())
        terminal = (CHROOT / "usr/share/applications/bb-diag-terminal.desktop").read_text(encoding="utf-8")
        self.assertIn(" -x /usr/local/bin/bb-diag\n", terminal)

    def test_menu_de_aplicativos_tem_o_mesmo_atalho(self):
        self.assertEqual(
            (CHROOT / "etc/skel/Desktop/bb-diag.desktop").read_bytes(),
            (CHROOT / "usr/share/applications/bb-diag.desktop").read_bytes(),
        )

    def test_icones_sao_os_simbolos_aprovados(self):
        self.assertEqual(
            (ICONES / "bb-diag.svg").read_bytes(), (REPO / "docs/marca/bb-diag-simbolo.svg").read_bytes()
        )
        self.assertEqual((ICONES / "benchboot.svg").read_bytes(), (REPO / "site/icone.svg").read_bytes())


class TestAreaDeTrabalho(unittest.TestCase):
    def test_svgs_sao_validos_e_nao_dependem_de_fonte_instalada(self):
        for svg in [*CHROOT.rglob("*.svg"), *(RAIZ / "marca").glob("*.svg")]:
            with self.subTest(svg=svg.name):
                tags = {e.tag.rsplit("}", 1)[-1] for e in ET.parse(svg).iter()}
                self.assertNotIn("text", tags)

    def test_tema_e_icones_benchboot_sao_o_padrao(self):
        valores = {p.get("name"): p.get("value") for p in ET.parse(XFCONF / "xsettings.xml").iter("property")}
        self.assertEqual(valores["ThemeName"], "BenchBoot")
        self.assertEqual(valores["IconThemeName"], "BenchBoot")
        self.assertTrue((CHROOT / "usr/share/themes/BenchBoot/gtk-3.0/gtk.css").is_file())
        self.assertTrue((CHROOT / "usr/share/icons/BenchBoot/index.theme").is_file())

    def test_painel_so_lista_plugins_definidos_e_tem_o_bb_diag(self):
        raiz = ET.parse(CHROOT / "etc/xdg/xfce4/panel/default.xml").getroot()
        usados = [
            int(v.get("value"))
            for p in raiz.iter("property")
            if p.get("name") == "plugin-ids"
            for v in p.iter("value")
        ]
        plugins = next(p for p in raiz if p.get("name") == "plugins")
        definidos = [int(p.get("name").removeprefix("plugin-")) for p in plugins]
        self.assertEqual(sorted(usados), sorted(definidos))
        self.assertIn("bb-diag.desktop", [v.get("value") for v in raiz.iter("value")])

    def test_hook_aponta_para_o_papel_de_parede_que_existe(self):
        self.assertIn("../benchboot/bb-diag.svg", HOOK_CHROOT.read_text(encoding="utf-8"))
        self.assertTrue((CHROOT / "usr/share/backgrounds/benchboot/bb-diag.svg").is_file())

    def test_nome_do_usuario_nao_e_o_padrao_do_debian(self):
        conf = (CHROOT / "etc/live/config.conf.d/benchboot.conf").read_text(encoding="utf-8")
        self.assertIn('\nLIVE_USER_FULLNAME="BB Diag"\n', conf)


class TestTelasDeInicio(unittest.TestCase):
    def test_imagens_do_menu_no_tamanho_da_tela_do_menu(self):
        self.assertEqual(tamanho_png(BINARIO / "boot/grub/splash.png"), (800, 600))
        self.assertEqual(tamanho_png(BINARIO / "isolinux/splash.png"), (640, 480))

    def test_imagens_usadas_na_tela_de_carregamento_existem(self):
        script = (PLYMOUTH / "benchboot.script").read_text(encoding="utf-8")
        for nome in ("logo.png", "trilho.png", "ponto.png"):
            self.assertIn(f'Image("{nome}")', script)
            tamanho_png(PLYMOUTH / nome)


class TestMenuDeBoot(unittest.TestCase):
    GRUB = (
        'menuentry "Live system (amd64)" --hotkey=l {\n\tlinux\t/live/vmlinuz boot=live\n}\n'
        'menuentry "Live system (amd64 fail-safe mode)" {\n\tlinux\t/live/vmlinuz boot=live nomce\n}\n'
    )
    SYSLINUX = (
        "label live-amd64\n\tmenu label ^Live system (amd64)\n\tlinux /live/vmlinuz\n\n"
        "label live-amd64-failsafe\n\tmenu label Live system (amd64 fail-safe mode)\n\tlinux /live/vmlinuz\n"
    )

    def _rodar(self, arquivos: dict[str, str]) -> tuple[subprocess.CompletedProcess, dict[str, str]]:
        with tempfile.TemporaryDirectory() as tmp:
            for nome, texto in arquivos.items():
                alvo = Path(tmp) / nome
                alvo.parent.mkdir(parents=True, exist_ok=True)
                alvo.write_text(texto, encoding="utf-8")
            res = subprocess.run(["sh", str(HOOK_MENU), tmp], capture_output=True, text=True, check=False)
            return res, {n: (Path(tmp) / n).read_text(encoding="utf-8") for n in arquivos}

    def test_troca_so_os_titulos_nos_dois_menus(self):
        res, saida = self._rodar({"boot/grub/grub.cfg": self.GRUB, "isolinux/live.cfg": self.SYSLINUX})
        self.assertEqual(res.returncode, 0, res.stderr)
        seguro = "BB Diag - modo seguro (safe mode)"
        self.assertEqual(
            saida["boot/grub/grub.cfg"],
            self.GRUB.replace("Live system (amd64 fail-safe mode)", seguro).replace("Live system (amd64)", "BB Diag"),
        )
        self.assertEqual(
            saida["isolinux/live.cfg"],
            self.SYSLINUX.replace("Live system (amd64 fail-safe mode)", seguro).replace(
                "Live system (amd64)", "BB Diag"
            ),
        )

    def test_falha_se_o_titulo_esperado_mudou(self):
        res, _ = self._rodar({"boot/grub/grub.cfg": 'menuentry "Outro" {\n}\n'})
        self.assertNotEqual(res.returncode, 0)

    def test_falha_sem_nenhum_menu(self):
        res, _ = self._rodar({})
        self.assertNotEqual(res.returncode, 0)


if __name__ == "__main__":
    unittest.main()
