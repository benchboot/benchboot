"""Testes das ações do BB Diag com comandos falsos no lugar dos que leem o equipamento."""
import json
import os
import subprocess
import tempfile
import unittest
from pathlib import Path

BASE = Path(__file__).resolve().parents[1] / "config/includes.chroot"
TESTES = BASE / "usr/local/lib/bb-diag/testes.sh"
BATERIA = """energy-full: {cheia} Wh
    energy-full-design: 50 Wh
    state: discharging"""


class TestAcoes(unittest.TestCase):
    def setUp(self):
        pasta = tempfile.TemporaryDirectory()
        self.addCleanup(pasta.cleanup)
        self.pasta = Path(pasta.name)
        self.laudos = self.pasta / "Laudos"
        (self.pasta / "bin").mkdir()
        for nome in ("lsblk", "sensors", "inxi", "smartctl", "glxinfo", "lspci", "stress-ng", "modprobe"):
            self.falso(nome, "exit 0")

    def falso(self, nome, script):
        arquivo = self.pasta / "bin" / nome
        arquivo.write_text(f"#!/bin/bash\n{script}\n", encoding="utf-8")
        arquivo.chmod(0o755)

    def rodar(self, *argumentos):
        ambiente = {k: v for k, v in os.environ.items() if k != "SUDO_USER"}
        res = subprocess.run(["bash", TESTES, *argumentos], capture_output=True, text=True, check=False, env={
            **ambiente, "PATH": f"{self.pasta}/bin:{os.environ['PATH']}", "LAUDOS_MEMORIA": str(self.laudos),
            "LAUDOS_VENTOY": "/nao-existe", "BB_DIAG_MARCA": "\x1e", "LAUDOS_ESTADO": str(self.pasta / "estado"),
            "RELOGIO_CONFERIDO": str(self.pasta / "conferida")})
        linhas = res.stdout.split("\n")
        eventos = [json.loads(li[1:]) for li in linhas if li.startswith("\x1e")]
        return res, eventos, [li for li in linhas if not li.startswith("\x1e")]

    def veredito(self, *argumentos):
        _, eventos, _ = self.rodar(*argumentos)
        return [(e["peca"], e["resultado"]) for e in eventos if e["evento"] == "veredito"]

    def test_pasta_dos_laudos(self):
        _, eventos, _ = self.rodar("laudos")
        self.assertEqual(eventos, [{"evento": "pasta", "caminho": str(self.laudos), "na_memoria": "sim"}])

    def test_hora_e_laudo_dizem_se_foi_conferida(self):
        _, eventos, _ = self.rodar("hora")
        self.assertEqual(sorted(eventos[0]), ["evento", "local", "situacao", "utc"])
        self.assertTrue(eventos[0]["situacao"].startswith("Hora NÃO conferida pelo técnico."))
        _, eventos, _ = self.rodar("inventario")
        laudo = Path(eventos[0]["arquivo"]).read_text(encoding="utf-8")
        self.assertIn("Hora NÃO conferida pelo técnico.", laudo)

    def test_acertar_hora_recusa_o_que_nao_e_data(self):
        res, _, texto = self.rodar("acertar-hora", "amanha")
        self.assertEqual((res.returncode, texto[0]), (1, "Não foi possível acertar a hora."))

    def test_pasta_escolhida_vale_para_as_proximas_acoes(self):
        outra = self.pasta / "usb com espaço"
        outra.mkdir()
        (self.pasta / "estado").write_text(f"{outra}\n", encoding="utf-8")
        _, eventos, _ = self.rodar("laudos")
        self.assertEqual((eventos[0]["caminho"], eventos[0]["na_memoria"]), (str(outra), "nao"))

    def test_eventos_nao_entram_no_laudo(self):
        self.falso("upower", f'[[ $1 == -e ]] && echo /battery_BAT0 || echo "{BATERIA.format(cheia=35)}"')
        _, eventos, texto = self.rodar("bateria")
        laudo = Path(eventos[0]["arquivo"]).read_text(encoding="utf-8")
        self.assertNotIn("\x1e", laudo)
        self.assertIn("Saúde: 70.0% da capacidade de fábrica  =>  DESGASTADA", laudo)
        self.assertTrue(any("DESGASTADA" in linha for linha in texto))

    def test_veredito_da_bateria(self):
        for cheia, nota in ((45, "BOA"), (35, "DESGASTADA"), (20, "TROCAR")):
            self.falso("upower", f'[[ $1 == -e ]] && echo /battery_BAT0 || echo "{BATERIA.format(cheia=cheia)}"')
            self.assertEqual(self.veredito("bateria"), [("bateria", nota)])

    def test_sem_bateria_nao_e_bateria_boa(self):
        self.falso("upower", "exit 0")
        self.assertEqual(self.veredito("bateria"), [("bateria", "AUSENTE")])

    def test_veredito_do_disco_e_o_do_laudo(self):
        self.falso("lsblk", """case "$*" in
            *NAME,SIZE,TYPE,TRAN*) echo "sda 1000 disk sata" ;; *MODEL*) echo "HD X" ;; *SIZE*) echo 1000 ;; esac""")
        self.falso("smartctl", f"cat {Path(__file__).parent}/saidas-smartctl/hd-304-setores-realocados.json")
        res, eventos, _ = self.rodar("discos")
        self.assertEqual(res.returncode, 0)
        laudo = Path(eventos[0]["arquivo"]).read_text(encoding="utf-8")
        ultimo = eventos[-1]
        self.assertEqual((ultimo["peca"], ultimo["resultado"]), ("/dev/sda", "TROCAR"))
        self.assertIn(f"  Motivo: {ultimo['motivo']}\n", laudo)

    def test_cpu_e_memoria(self):
        self.assertEqual(self.veredito("cpu-memoria", "1"), [("cpu-memoria", "SEM ERROS")])
        self.falso("stress-ng", "exit 2")
        self.assertEqual(self.veredito("cpu-memoria", "1"), [("cpu-memoria", "COM ERROS")])

    def test_falta_de_sensores_nao_reprova(self):
        self.falso("sensors", "exit 1")
        self.assertEqual(self.rodar("cpu-memoria", "1")[0].returncode, 0)

    def test_video(self):
        self.falso("timeout", "exit 124")
        self.falso("glmark2", "echo 'glmark2 Score: 10'")
        self.assertEqual(self.veredito("video-carga", "1"), [("video", "SEM QUEDA")])
        self.falso("timeout", "exit 139")
        self.assertEqual(self.veredito("video-carga", "1"), [("video", "COM FALHA")])

    def test_video_por_software_nao_e_avaliado(self):
        self.falso("glxinfo", "echo 'OpenGL renderer string: llvmpipe'")
        self.assertEqual(self.veredito("video"), [("video", "NÃO TESTADA")])

    def test_descarga_da_bateria_encerra_a_carga(self):
        self.falso("sleep", "exec /bin/sleep 0.2")
        # O relógio falso avança 40 s a cada consulta: um minuto de teste passa em poucas voltas.
        self.falso("date", f"""[[ $1 == +%s ]] || exec /bin/date "$@"
            n=$(cat {self.pasta}/n 2>/dev/null || echo 0); echo $((n + 40)) | tee {self.pasta}/n""")
        self.falso("upower", """[[ $1 == -e ]] && echo /battery_BAT0 || printf ' energy: 40 Wh\\n energy-full: 45 Wh\\n state: discharging\\n'""")
        self.falso("glmark2", f"echo $$ > {self.pasta}/pid; exec /bin/sleep 60")
        _, eventos, _ = self.rodar("bateria-descarga", "1")
        self.assertIn({"evento": "medida", "nome": "bateria_energia", "valor": "40", "unidade": "Wh"}, eventos)
        pid = (self.pasta / "pid").read_text(encoding="utf-8").strip()
        self.assertFalse(Path(f"/proc/{pid}").exists())


class TestMenu(unittest.TestCase):
    def test_menu_e_atalho_nao_rodam_como_root(self):
        atalho = (BASE / "etc/skel/Desktop/bb-diag.desktop").read_text(encoding="utf-8")
        self.assertNotIn("sudo", atalho)

    def test_menu_mostra_o_texto_e_volta(self):
        """Menu de verdade, com um sudo falso no lugar do ajudante."""
        with tempfile.TemporaryDirectory() as nome:
            pasta = Path(nome)
            (pasta / "lib").mkdir()
            (pasta / "bin").mkdir()
            (pasta / "lib/bb-diag").symlink_to(BASE / "usr/local/lib/bb-diag")
            # Como root o menu chama o acao.py direto: a cópia troca só essa condição.
            menu = (BASE / "usr/local/bin/bb-diag").read_text(encoding="utf-8")
            self.assertIn("$EUID -eq 0", menu)
            (pasta / "bin/bb-diag").write_text(menu.replace("$EUID -eq 0", "0 -eq 1"), encoding="utf-8")
            (pasta / "sudo").write_text(f"""#!/bin/bash
                shift 2; echo "$@" >> {pasta}/chamadas
                case "$1" in
                  laudos) echo '{{"evento":"pasta","caminho":"/media/usb/Laudos","na_memoria":"nao"}}' ;;
                  hora) echo '{{"evento":"hora","local":"05/03/2027 14:30","utc":"05/03/2027 10:30","situacao":"Hora X"}}' ;;
                  acertar-hora) touch {pasta}/conferida ;;
                  --terminal) echo "tela do Histórico" ;;
                  fonte) echo '{{"evento":"erro","mensagem":"Duração recusada"}}' ;;
                  *) echo '{{"evento":"texto","linha":"linha do teste"}}'; echo '{{"evento":"veredito","peca":"x"}}'
                     echo '{{"evento":"fim","estado":"interrompido"}}' ;;
                esac""", encoding="utf-8")
            (pasta / "sudo").chmod(0o755)
            res = subprocess.run(["bash", pasta / "bin/bb-diag"], input="1\n10\n\n6\n\n\n7\n99999\n\n11\n\n0\n", text=True,
                                 capture_output=True, check=False, timeout=30,
                                 env={**os.environ, "PATH": f"{pasta}:{os.environ['PATH']}", "TERM": "xterm",
                                      "RELOGIO_CONFERIDO": str(pasta / "conferida")})
            chamadas = (pasta / "chamadas").read_text(encoding="utf-8").split("\n")
        self.assertEqual(res.returncode, 0, res.stderr)
        self.assertEqual([c for c in chamadas if c and c not in ("laudos", "hora")],
                         ["acertar-hora local", "discos", "cpu-memoria 10", "fonte 99999", "--terminal historico"])
        self.assertIn("1) 05/03/2027 14:30   comum em PC com Windows\n  2) 05/03/2027 10:30", res.stdout)
        self.assertIn("Hora X\n", res.stdout)
        self.assertIn("Laudos em: /media/usb/Laudos", res.stdout)
        self.assertIn("linha do teste\nTeste interrompido.", res.stdout)
        self.assertIn("Duração recusada", res.stdout)
        self.assertNotIn("veredito", res.stdout)


if __name__ == "__main__":
    unittest.main()
