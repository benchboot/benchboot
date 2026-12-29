"""Testes das ações do BB Diag com comandos falsos no lugar dos que leem o equipamento."""
import json
import os
import pty
import select
import signal
import subprocess
import tempfile
import time
import unittest
from pathlib import Path

BASE = Path(__file__).resolve().parents[1] / "config/includes.chroot"
TESTES = BASE / "usr/local/lib/bb-diag/testes.sh"
SENSORES = {"coretemp-isa-0000": {"Adapter": "ISA adapter", "Package id 0": {"temp1_input": 71.0, "temp1_crit": 100.0},
                                  "Core 0": {"temp2_input": 68.0, "temp2_crit": 100.0}},
            "acpitz-acpi-0": {"temp1": {"temp1_input": 119.0}},
            "amdgpu-pci-0100": {"edge": {"temp1_input": 60.4}, "vddgfx": {"in0_input": 0.9}},
            "nct6779-isa-0290": {"+12V": {"in4_input": 11.312, "in4_min": 0.0}, "+5V": {"in5_input": 5.02}, "in2": {"in2_input": 3.31},
                                 "AVCC": {"in3_input": 3.3}, "5VSB": {"in6_input": 4.4}, "fan1": {"fan1_input": 900.0}}}
SEM_AVALIACAO = "NÃO FOI POSSÍVEL AVALIAR"
BATERIA = """energy-full: {cheia} Wh
    energy-full-design: 50 Wh
    state: discharging"""


class ComFalsos(unittest.TestCase):
    def setUp(self):
        pasta = tempfile.TemporaryDirectory()
        self.addCleanup(pasta.cleanup)
        self.pasta = Path(pasta.name)
        self.laudos = self.pasta / "Laudos"
        (self.pasta / "bin").mkdir()
        for nome in ("lsblk", "sensors", "inxi", "smartctl", "glxinfo", "lspci", "stress-ng", "modprobe"):
            self.falso(nome, "exit 0")
        self.falso("sleep", "exec /bin/sleep 0.1")

    def falso(self, nome, script):
        arquivo = self.pasta / "bin" / nome
        arquivo.write_text(f"#!/bin/bash\n{script}\n", encoding="utf-8")
        arquivo.chmod(0o755)

    def rodar(self, *argumentos):
        ambiente = {k: v for k, v in os.environ.items() if k != "SUDO_USER"}
        res = subprocess.run(["bash", TESTES, *argumentos], capture_output=True, text=True, check=False, env={
            **ambiente, "PATH": f"{self.pasta}/bin:{os.environ['PATH']}", "LAUDOS_MEMORIA": str(self.laudos),
            "LAUDOS_VENTOY": "/nao-existe", "BB_DIAG_MARCA": "\x1e", "LAUDOS_ESTADO": str(self.pasta / "estado"),
            "RELOGIO_CONFERIDO": str(self.pasta / "conferida"), "CARGA_BOOT": str(self.pasta / "boot")})
        linhas = res.stdout.split("\n")
        eventos = [json.loads(li[1:]) for li in linhas if li.startswith("\x1e")]
        return res, eventos, [li for li in linhas if not li.startswith("\x1e")]

    def veredito(self, *argumentos):
        _, eventos, _ = self.rodar(*argumentos)
        return [(e["peca"], e["resultado"]) for e in eventos if e["evento"] == "veredito"]


class TestAcoes(ComFalsos):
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

    def test_inventario_sem_codigos_de_cor(self):
        # Sem um terminal conhecido, o inxi usa as cores de IRC, que não são ANSI.
        self.falso("inxi", '[[ "$*" == *"-c 0"* ]] && echo "System:" || printf "\\00312System:\\003\\n"')
        _, eventos, _ = self.rodar("inventario")
        laudo = Path(next(e["arquivo"] for e in eventos if e["evento"] == "laudo")).read_text(encoding="utf-8")
        self.assertIn("\nSystem:\n", laudo)
        self.assertNotIn("\x03", laudo)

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

    def test_bateria_que_nao_informa_nao_e_boa(self):
        self.falso("upower", "[[ $1 == -e ]] && printf '/battery_BAT0\\n/battery_BAT1\\n' || echo '  percentage: 50%'")
        self.assertEqual(self.veredito("bateria"), [("bateria", SEM_AVALIACAO), ("bateria-2", SEM_AVALIACAO)])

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
        veredito = next(e for e in eventos if e["evento"] == "veredito")
        self.assertEqual((veredito["peca"], veredito["resultado"], veredito["local"]), ("/dev/sda", "TROCAR", "pc"))
        self.assertIn(f"  Motivo: {veredito['motivo']}\n", laudo)
        medidas = {e["nome"]: e["valor"] for e in eventos if e["evento"] == "medida" and e["peca"] == "/dev/sda"}
        self.assertEqual(medidas["Setores realocados"], "304")
        for nome, valor in medidas.items():
            self.assertIn(f"/dev/sda: {valor}\n" if nome == "Modelo" else f"  {nome}: {valor}\n", laudo)

    def test_disco_usb_e_todos_os_motivos(self):
        laudo = self.pasta / "laudo.txt"
        laudo.write_text("DISCOS DESTE PC\n\n/dev/sda: X: Y\n  Resultado: TROCAR\n  Motivo: um\n  Motivo: dois\n  Motivo: três\n\n"
                         "OUTROS DISCOS USB\n\n/dev/sdb: Z\n  Resultado: BOM\n  Motivo: quatro\n  Tipo: HD\n\n"
                         "DISCO DO BENCHBOOT (não faz parte do PC)\n\n/dev/sdc: W\n  O BB Diag iniciou deste disco. Nada: lido.\n\n",
                         encoding="utf-8")
        texto = TESTES.read_text(encoding="utf-8")
        funcao = texto[texto.index("discos_vereditos() {"):texto.index("# ---------------------------------------------------------------- GPU")]
        res = subprocess.run(["bash", "-uc", f'evento() {{ echo "$@"; }}\n{funcao}\ndiscos_vereditos "{laudo}"'],
                             capture_output=True, text=True, check=True)
        self.assertEqual(res.stdout, "veredito peca=/dev/sda resultado=TROCAR motivo=um outros=dois\ntrês local=pc\n"
                                     "medida peca=/dev/sda nome=Modelo valor=X: Y\n"
                                     "veredito peca=/dev/sdb resultado=BOM motivo=quatro outros= local=usb\n"
                                     "medida peca=/dev/sdb nome=Modelo valor=Z\nmedida peca=/dev/sdb nome=Tipo valor=HD\n")

    def test_sem_disco_nao_fica_calado(self):
        self.assertEqual(self.veredito("discos"), [("discos", "AUSENTE")])

    def test_laudo_completo_junta_os_desta_sessao(self):
        self.assertEqual(self.rodar("laudo-completo")[0].returncode, 1)
        self.assertEqual([p.name for p in self.laudos.iterdir()], [])
        # Um laudo de outro equipamento no mesmo pendrive fica de fora.
        (self.laudos / "Disco_outro_20260101_000000.txt").write_text("DE OUTRO PC", encoding="utf-8")
        self.falso("upower", "exit 0")
        for acao in ("discos", "bateria"):
            self.rodar(acao)
        _, eventos, _ = self.rodar("laudo-completo")
        texto = Path(eventos[0]["arquivo"]).read_text(encoding="utf-8")
        self.assertLess(texto.index("Nenhum disco interno encontrado"), texto.index("Nenhuma bateria encontrada"))
        self.assertNotIn("DE OUTRO PC", texto)

    def test_cpu_e_memoria(self):
        self.assertEqual(self.veredito("cpu-memoria", "1"), [("cpu-memoria", "SEM ERROS")])
        self.falso("stress-ng", "exit 2")
        self.assertEqual(self.veredito("cpu-memoria", "1"), [("cpu-memoria", "COM ERROS")])
        # 3 é falta de recursos: o teste não rodou, e a peça não foi reprovada.
        self.falso("stress-ng", "exit 3")
        self.assertEqual(self.veredito("cpu-memoria", "1"), [("cpu-memoria", "NÃO TERMINADO")])

    def test_erros_da_cpu_e_da_memoria_aparecem_durante_o_teste(self):
        self.falso("sleep", "exec /bin/sleep 0.2")
        self.falso("stress-ng", """echo 'stress-ng: fail:  [12] cpu: calculation error'
            echo 'stress-ng: fail:  [13] vm: detected 1 memory error'; echo 'stress-ng: fail:  [13] vm: detected 2 memory errors'
            echo 'stress-ng: info:  [12] failed: 0'; exec /bin/sleep 1""")
        _, eventos, _ = self.rodar("cpu-memoria", "1")
        ultima = [e for e in eventos if e["evento"] == "amostra"][-1]
        self.assertEqual((ultima["erros_cpu"], ultima["erros_memoria"]), ("1", "2"))
        self.assertIn(("cpu-memoria", "COM ERROS"), [(e["peca"], e["resultado"]) for e in eventos if e["evento"] == "veredito"])

    def amostra(self, sensores):
        self.falso("sensors", f"echo '{json.dumps(sensores)}'")
        _, eventos, _ = self.rodar("cpu-memoria", "1")
        return next(e for e in eventos if e["evento"] == "amostra")

    def test_amostra_le_so_o_que_tem_nome(self):
        a = self.amostra(SENSORES)
        self.assertEqual((a["cpu"], a["limite"], a["gpu"], a["v12"], a["v5"]), ("71", "100", "60", "11.31", "5.02"))
        self.assertEqual(a["v33"], "", "in2 e AVCC não dizem que são a linha de 3,3 V")

    def test_tensao_impossivel_e_nao_informada_e_nunca_zero(self):
        for valor in (0.0, 1.65, 200.0):
            a = self.amostra({"nct6779-isa-0290": {"+12V": {"in4_input": valor}, "+5V": {"in5_input": valor}}})
            self.assertEqual((a["cpu"], a["v12"], a["v5"], a["v33"]), ("", "", "", ""), valor)

    def test_falta_de_sensores_nao_reprova(self):
        self.falso("sensors", "exit 1")
        self.assertEqual(self.rodar("cpu-memoria", "1")[0].returncode, 0)

    def test_video(self):
        pontos = self.pasta / "pontos"
        self.falso("timeout", f'[[ $1 == 90 ]] || exit 124; echo x >> {pontos}; shift; exec "$@"')
        self.falso("glmark2", "echo 'glmark2 Score: 10'")
        _, eventos, _ = self.rodar("video-carga", "1")
        self.assertEqual([(e["peca"], e["resultado"]) for e in eventos if e["evento"] == "veredito"], [("video-carga", "SEM QUEDA")])
        self.assertIn("glmark2 Score: 10", Path(eventos[0]["arquivo"]).read_text(encoding="utf-8"))
        pontos.unlink()
        self.falso("glxinfo", "echo 'OpenGL renderer string: llvmpipe'")
        self.assertEqual(self.veredito("video-carga", "1")[-1], ("video-carga", "NÃO TESTADO"))
        self.assertFalse(pontos.exists(), "a pontuação da CPU não diz nada da placa")
        self.falso("timeout", "exit 139")
        self.assertEqual(self.veredito("video-carga", "1")[-1], ("video-carga", "COM FALHA"))

    def test_video_fechado_pelo_tecnico_nao_e_falha(self):
        # Com Esc, o glmark2 termina com o código 0.
        self.falso("glmark2", f"echo x >> {self.pasta}/vezes")
        _, eventos, _ = self.rodar("video-carga", "1")
        self.assertEqual([e["resultado"] for e in eventos if e["evento"] == "veredito"], ["NÃO TERMINADO"])
        laudo = Path(eventos[0]["arquivo"]).read_text(encoding="utf-8")
        self.assertIn("fechado antes do tempo", laudo)
        self.assertNotIn("possível falha", laudo)
        self.assertEqual((self.pasta / "vezes").read_text(encoding="utf-8"), "x\n", "não abre o vídeo de novo")

    def fonte(self, codigo):
        self.falso("sleep", "exec /bin/sleep 0.2")
        self.falso("date", f"""[[ $1 == +%s ]] || exec /bin/date "$@"
            n=$(cat {self.pasta}/n 2>/dev/null || echo 0); echo $((n + 40)) | tee {self.pasta}/n""")
        for nome in ("sync", "sensors-detect"):
            self.falso(nome, "exit 0")
        self.falso("timeout", f"exit {codigo}")
        return self.fonte_com_tempo()

    def fonte_com_tempo(self):
        _, eventos, _ = self.rodar("fonte", "1")
        self.vereditos = [e for e in eventos if e["evento"] == "veredito"]
        self.medidas = {e["nome"]: e["valor"] for e in eventos if e["evento"] == "medida"}
        return Path(eventos[0]["arquivo"]).read_text(encoding="utf-8")

    def test_fonte_so_conclui_com_a_carga_de_video_ate_o_fim(self):
        self.assertIn("não desligou durante a carga", self.fonte(124))
        incompleto = self.fonte(0)
        self.assertNotIn("não desligou durante a carga", incompleto)
        self.assertIn("a carga de vídeo parou antes do fim", incompleto)
        self.assertEqual([(v["resultado"], v["motivo"]) for v in self.vereditos], [("NÃO TERMINADO", "Fechado antes de 1 min")])
        self.fonte(139)
        self.assertEqual([(v["resultado"], v["motivo"]) for v in self.vereditos],
                         [("NÃO TERMINADO", "A carga de vídeo caiu, com o código 139")])

    def test_fonte_nao_aprova_com_o_video_por_software(self):
        self.falso("glxinfo", "echo 'OpenGL renderer string: llvmpipe'")
        laudo = self.fonte(124)
        self.assertEqual([v["resultado"] for v in self.vereditos], ["NÃO TESTADO"])
        self.assertIn("a placa de vídeo ficou sem carga", laudo)

    def test_fonte_diz_as_tensoes_e_o_que_a_placa_nao_informa(self):
        laudo = self.fonte(124)
        self.assertEqual(self.vereditos[0]["resultado"], "SEM DESLIGAMENTO")
        self.assertEqual(self.medidas["Linha de 12 V"], "não informada")
        self.assertIn("Linha de 12 V: não informada\n", laudo)
        self.falso("stress-ng", "exec /bin/sleep 0.5")
        self.falso("sensors", f"echo '{json.dumps(SENSORES)}'")
        (self.pasta / "bin/timeout").write_text("#!/bin/bash\n/bin/sleep 0.5; exit 124\n", encoding="utf-8")
        self.fonte_com_tempo()
        self.assertEqual((self.vereditos[0]["resultado"], self.vereditos[0]["motivo"]), ("ATENÇÃO", "Linha de 12 V chegou a 11,31 V"))
        self.assertEqual(self.medidas["Linha de 5 V"], "5,02 a 5,02 V")
        self.assertEqual(self.medidas["Temperatura máxima da CPU"], "71 °C")

    def test_video_so_funciona_com_prova(self):
        self.assertEqual(self.veredito("video"), [("video", SEM_AVALIACAO)])
        self.falso("glxinfo", "echo 'OpenGL renderer string: Mesa Intel UHD 630'")
        self.assertEqual(self.veredito("video"), [("video", "FUNCIONANDO")])

    def test_video_por_software_nao_e_avaliado(self):
        self.falso("glxinfo", "echo 'OpenGL renderer string: llvmpipe'")
        self.assertEqual(self.veredito("video"), [("video", "NÃO TESTADO")])

    def test_descarga_da_bateria_mede_a_autonomia(self):
        self.falso("date", f"""[[ $1 == +%s ]] || exec /bin/date "$@"
            n=$(cat {self.pasta}/n 2>/dev/null || echo 0); echo $((n + 5)) | tee {self.pasta}/n""")
        self.falso("glmark2", "exec /bin/sleep 60")
        self.falso("upower", f"""[[ $1 == -e ]] && {{ echo /battery_BAT0; exit; }}
            e=$(cat {self.pasta}/e 2>/dev/null || echo 41); echo $((e - 1)) > {self.pasta}/e
            printf ' energy: %s Wh\\n energy-full: 45 Wh\\n state: discharging\\n' "$e" """)
        _, eventos, _ = self.rodar("bateria-descarga", "1")
        veredito = next(e for e in eventos if e["evento"] == "veredito")
        self.assertEqual(veredito["resultado"], "MEDIDA")
        self.assertRegex(veredito["motivo"], r"^Autonomia com carga cheia: \d+,\d h$")

    def test_descarga_da_bateria_encerra_a_carga(self):
        self.falso("sleep", "exec /bin/sleep 0.2")
        # O relógio falso avança 40 s a cada consulta: um minuto de teste passa em poucas voltas.
        self.falso("date", f"""[[ $1 == +%s ]] || exec /bin/date "$@"
            n=$(cat {self.pasta}/n 2>/dev/null || echo 0); echo $((n + 40)) | tee {self.pasta}/n""")
        self.falso("upower", """[[ $1 == -e ]] && echo /battery_BAT0 || printf ' energy: 40 Wh\\n energy-full: 45 Wh\\n state: discharging\\n'""")
        self.falso("glmark2", f"echo $$ > {self.pasta}/pid; exec /bin/sleep 60")
        _, eventos, _ = self.rodar("bateria-descarga", "1")
        self.assertEqual({e["energia"] for e in eventos if e["evento"] == "amostra"}, {"40"})
        self.assertEqual([e["resultado"] for e in eventos if e["evento"] == "veredito"], [SEM_AVALIACAO])
        pid = (self.pasta / "pid").read_text(encoding="utf-8").strip()
        self.assertFalse(Path(f"/proc/{pid}").exists())


class TestHistoricoNaJanela(ComFalsos):
    def test_evento_leva_as_particoes_uma_por_linha(self):
        # Um valor com mais de uma linha já sumiu do evento inteiro: a tela dizia que o disco não tinha partição.
        self.falso("blockdev", "echo 1")
        self.falso("blkid", "exit 2")
        self.falso("lsblk", """case "$*" in
          *TRAN*) echo "sda 256000000000 disk sata";;
          *MODEL*) echo 'Exemplo 100G';;
          *FSTYPE*/dev/sda1) echo vfat;; *FSTYPE*/dev/sda2) echo ext4;;  *FSTYPE*) echo;;
          *NAME,TYPE*) printf 'sda disk\\nsda1 part\\nsda2 part\\n';;
          *TYPE*) printf 'disk\\npart\\npart\\n';;
          *MOUNTPOINTS*) echo;;
          *NAME*) printf 'sda\\nsda1\\nsda2\\n';; esac""")
        _, eventos, _ = self.rodar("historico-janela")
        discos = [e for e in eventos if e["evento"] == "uso-disco"]
        self.assertEqual([d["situacao"] for d in discos], ["bloqueando", "bloqueado"])
        self.assertEqual((discos[1]["particoes"], discos[1]["sistemas"]), ("2", "sda1 vfat\nsda2 ext4"))


class TestRetomada(ComFalsos):
    """O registro do teste, quando o equipamento desliga no meio."""

    def setUp(self):
        super().setUp()
        self.registro = self.laudos / ".bb-diag-teste-1.json"
        (self.pasta / "boot").write_text("boot-1\n", encoding="utf-8")

    def cortar(self):
        """Roda a fonte e guarda o registro como ficaria sem o acao.py para apagar."""
        self.falso("sensors", f"echo '{json.dumps(SENSORES)}'")
        self.falso("stress-ng", "exec /bin/sleep 0.5")
        self.falso("glmark2", "exec /bin/sleep 0.5")
        _, eventos, _ = self.rodar("fonte", "15")
        return Path(eventos[0]["arquivo"])

    def test_registro_guarda_a_ultima_amostra(self):
        laudo = self.cortar()
        r = json.loads(self.registro.read_text(encoding="utf-8"))
        self.assertEqual((r["acao"], r["minutos"], r["laudo"], r["boot"], r["v12"], r["v33"]),
                         ("fonte", "15", laudo.name, "boot-1", "11.31", ""))

    def test_gravacao_cortada_deixa_valer_o_registro_anterior(self):
        self.cortar()
        (self.pasta / "boot").write_text("boot-2\n", encoding="utf-8")
        inteiro = json.loads(self.registro.read_text(encoding="utf-8"))
        outro = self.registro.with_name(".bb-diag-teste-2.json")
        for conteudo, esperado in (("", "20"), ('{"acao":"fonte","dec', "20"), (json.dumps({**inteiro, "decorrido": "25"}), "25"),
                                   (json.dumps({**inteiro, "decorrido": "9"}), "20")):
            self.registro.write_text(json.dumps({**inteiro, "decorrido": "20"}), encoding="utf-8")
            outro.write_text(conteudo, encoding="utf-8")
            _, eventos, _ = self.rodar("retomada")
            self.assertEqual(eventos[0]["decorrido"], esperado)
            self.assertFalse(self.registro.exists() or outro.exists())

    def test_grava_um_arquivo_de_cada_vez(self):
        self.falso("date", f"""[[ $1 == +%s ]] || exec /bin/date "$@"
            n=$(cat {self.pasta}/n 2>/dev/null || echo 0); echo $((n + 5)) | tee {self.pasta}/n""")
        self.cortar()
        tempos = [int(json.loads(p.read_text(encoding="utf-8"))["decorrido"]) for p in self.laudos.glob(".bb-diag-teste-[12].json")]
        self.assertEqual(len(tempos), 2)
        self.assertEqual(abs(tempos[0] - tempos[1]), 5)

    def test_so_depois_de_reiniciar(self):
        self.cortar()
        _, eventos, _ = self.rodar("retomada")
        self.assertEqual(eventos, [], "o teste ainda pode estar rodando em outra tela")
        self.assertTrue(self.registro.exists())

    def test_mostra_uma_vez_e_anota_no_laudo(self):
        laudo = self.cortar()
        (self.pasta / "boot").write_text("boot-2\n", encoding="utf-8")
        _, eventos, linhas = self.rodar("retomada")
        self.assertEqual((eventos[0]["evento"], eventos[0]["acao"], eventos[0]["v12"], eventos[0]["v33"], eventos[0]["mesmo"]),
                         ("retomada", "fonte", "11.31", "", "sim"))
        self.assertIn("Linha de 12 V: 11,31 V", linhas)
        self.assertIn("Linha de 3,3 V: não informada", linhas)
        self.assertIn("O EQUIPAMENTO DESLIGOU DURANTE O TESTE\n", laudo.read_text(encoding="utf-8"))
        self.assertEqual(self.rodar("retomada")[1], [])

    def test_registro_estranho_nao_sai_da_pasta_nem_executa(self):
        self.laudos.mkdir(exist_ok=True)
        fora = self.pasta / "fora.txt"
        fora.write_text("x", encoding="utf-8")
        base = {"acao": "fonte", "minutos": "08", "decorrido": "09", "boot": "outro", "laudo": "../fora.txt", "equipamento": "a\x1b[31m\nb"}
        self.registro.write_text(json.dumps(base), encoding="utf-8")
        _, eventos, linhas = self.rodar("retomada")
        self.assertEqual((eventos[0]["laudo"], eventos[0]["mesmo"]), ("", "nao"))
        self.assertNotIn("\x1b", "\n".join(linhas))
        self.assertIn("Último registro: 9 s de um teste de 8 min", linhas)
        self.assertEqual(fora.read_text(encoding="utf-8"), "x")
        for ruim in ("{", "[]", json.dumps({**base, "decorrido": "a[$(touch x)]"}), json.dumps({**base, "acao": "x"})):
            self.registro.write_text(ruim, encoding="utf-8")
            self.assertEqual(self.rodar("retomada")[1], [], ruim)


class TestMenu(unittest.TestCase):
    def test_menu_e_atalho_nao_rodam_como_root(self):
        for atalho in ("etc/skel/Desktop/bb-diag.desktop", "etc/xdg/autostart/bb-diag.desktop",
                       "usr/share/applications/bb-diag-terminal.desktop"):
            self.assertNotIn("sudo", (BASE / atalho).read_text(encoding="utf-8"))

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
                  retomada) echo '{{"evento":"texto","linha":"O EQUIPAMENTO DESLIGOU"}}' ;;
                  *) echo '{{"evento":"texto","linha":"linha do teste"}}'; echo '{{"evento":"veredito","peca":"x"}}'
                     echo '{{"evento":"fim","estado":"interrompido"}}' ;;
                esac""", encoding="utf-8")
            (pasta / "sudo").chmod(0o755)
            res = subprocess.run(["bash", pasta / "bin/bb-diag"], input="1\n\n10\n\n6\n\n\n7\n99999\n\n11\n\n0\n", text=True,
                                 capture_output=True, check=False, timeout=30,
                                 env={**os.environ, "PATH": f"{pasta}:{os.environ['PATH']}", "TERM": "xterm",
                                      "RELOGIO_CONFERIDO": str(pasta / "conferida")})
            chamadas = (pasta / "chamadas").read_text(encoding="utf-8").split("\n")
        self.assertEqual(res.returncode, 0, res.stderr)
        self.assertEqual([c for c in chamadas if c and c not in ("laudos", "hora")],
                         ["acertar-hora local", "retomada", "discos", "cpu-memoria 10", "fonte 99999", "--terminal historico"])
        self.assertIn("1) 05/03/2027 14:30   comum em PC com Windows\n  2) 05/03/2027 10:30", res.stdout)
        self.assertIn("O EQUIPAMENTO DESLIGOU\n", res.stdout)
        self.assertIn("Hora X\n", res.stdout)
        self.assertIn("Laudos em: /media/usb/Laudos", res.stdout)
        self.assertIn("linha do teste\nTeste interrompido.", res.stdout)
        self.assertIn("Duração recusada", res.stdout)
        self.assertNotIn("veredito", res.stdout)

    def test_ctrl_c_numa_pergunta_nao_fecha_o_menu(self):
        with tempfile.TemporaryDirectory() as nome:
            (Path(nome) / "sudo").write_text("#!/bin/bash\nexit 0\n", encoding="utf-8")
            (Path(nome) / "sudo").chmod(0o755)
            pid, terminal = pty.fork()
            if pid == 0:
                os.execvpe("bash", ["bash", str(BASE / "usr/local/bin/bb-diag")],
                           {**os.environ, "PATH": f"{nome}:{os.environ['PATH']}", "TERM": "xterm", "LAUDOS_MEMORIA": f"{nome}/Laudos",
                            "RELOGIO_CONFERIDO": f"{nome}/conferida"})
            self.addCleanup(os.close, terminal)
            for pergunta in ("Qual está certa? ", "Opção: "):
                self.esperar(terminal, pergunta)
                os.write(terminal, b"\x03")
                time.sleep(0.5)
                os.write(terminal, b"0\n")
            limite = time.monotonic() + 10
            while (fim := os.waitpid(pid, os.WNOHANG))[0] == 0 and time.monotonic() < limite:
                time.sleep(0.05)
            if fim[0] == 0:
                os.kill(pid, signal.SIGKILL)
                os.waitpid(pid, 0)
                self.fail("o menu não saiu com a opção 0")
            self.assertEqual(os.waitstatus_to_exitcode(fim[1]), 0)

    def esperar(self, terminal, texto):
        lido = b""
        while texto.encode() not in lido:
            self.assertTrue(select.select([terminal], [], [], 10)[0], f"sem '{texto}' em {lido!r}")
            lido += os.read(terminal, 4096)


if __name__ == "__main__":
    unittest.main()
