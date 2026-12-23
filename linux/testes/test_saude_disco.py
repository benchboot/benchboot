"""Testes do laudo de saúde do disco do BB Diag.

Rodar: python3 -m unittest discover -s linux/testes -v   (precisa de bash e jq)

As leituras vêm de saídas reais do smartctl (ver saidas-smartctl/LEIAME.md). Quando um caso
não existe entre elas, o teste parte de uma saída real e muda só o campo em questão.
"""
import json
import os
import subprocess
import tempfile
import unittest
from pathlib import Path

AQUI = Path(__file__).resolve().parent
SAIDAS = AQUI / "saidas-smartctl"
LIB = AQUI.parent / "config/includes.chroot/usr/local/lib/bb-diag"
SEM_AVALIACAO = "NÃO FOI POSSÍVEL AVALIAR"


def saida(nome):
    return json.loads((SAIDAS / f"{nome}.json").read_text(encoding="utf-8"))


def avaliar(dados):
    r = subprocess.run(
        ["jq", "--arg", "formato", "json", "--arg", "disco", "/dev/sda",
         "--arg", "modelo", "", "--arg", "bytes", "", "-f", str(LIB / "saude-disco.jq")],
        input=json.dumps(dados), capture_output=True, text=True, check=True)
    return json.loads(r.stdout)


def com_atributo(dados, nome, texto):
    for a in dados["ata_smart_attributes"]["table"]:
        if a["name"] == nome:
            a["raw"]["string"] = str(texto)
            return dados
    raise AssertionError(f"atributo {nome} não existe na saída")


class SaidasReais(unittest.TestCase):
    ESPERADO = {
        "hd-sem-defeito": "BOM",
        "hd-1-setor-realocado": "ATENÇÃO",
        "hd-304-setores-realocados": "TROCAR",
        "hd-reprovado-em-adaptador-usb": "TROCAR",
        "ssd-sem-defeito": "BOM",
        "ssd-85-por-cento-gasto": "ATENÇÃO",
        "nvme-sem-defeito": "BOM",
        "nvme-com-erros-de-midia": "ATENÇÃO",
        "nvme-reprovado": "TROCAR",
        "sem-acesso-ao-disco": SEM_AVALIACAO,
        "sem-autoavaliacao": SEM_AVALIACAO,
        "volume-raid": SEM_AVALIACAO,
        "disco-sas": SEM_AVALIACAO,
    }

    def test_classificacao_e_motivo(self):
        for nome, esperado in self.ESPERADO.items():
            with self.subTest(nome):
                r = avaliar(saida(nome))
                self.assertEqual(r["classificacao"], esperado)
                self.assertTrue(r["motivos"])

    def test_toda_saida_tem_resultado_esperado(self):
        self.assertEqual({p.stem for p in SAIDAS.glob("*.json")}, set(self.ESPERADO))

    def test_dados_do_hd(self):
        r = avaliar(saida("hd-304-setores-realocados"))
        self.assertEqual((r["tipo"], r["horas"], r["temperatura"], r["realocados"], r["pendentes"]),
                         ("HD", 44668, 33, 304, 0))

    def test_dados_do_ssd(self):
        r = avaliar(saida("ssd-85-por-cento-gasto"))
        self.assertEqual((r["tipo"], r["desgaste"]), ("SSD SATA", 85))

    def test_dados_do_nvme(self):
        r = avaliar(saida("nvme-com-erros-de-midia"))
        self.assertEqual((r["tipo"], r["desgaste"], r["horas"]), ("SSD NVMe", 3, 12798))

    def test_capacidade_do_nvme_vem_do_total_quando_falta_a_do_namespace(self):
        d = saida("nvme-sem-defeito")
        d.pop("user_capacity", None)
        d["nvme_total_capacity"] = 250059350016
        self.assertEqual(avaliar(d)["capacidade"], 250059350016)


class Limites(unittest.TestCase):
    def test_setores(self):
        casos = [
            ("Reallocated_Sector_Ct", 0, "BOM"), ("Reallocated_Sector_Ct", 1, "ATENÇÃO"),
            ("Reallocated_Sector_Ct", 49, "ATENÇÃO"), ("Reallocated_Sector_Ct", 50, "TROCAR"),
            ("Current_Pending_Sector", 1, "ATENÇÃO"), ("Current_Pending_Sector", 9, "ATENÇÃO"),
            ("Current_Pending_Sector", 10, "TROCAR"),
            ("Offline_Uncorrectable", 1, "ATENÇÃO"), ("Offline_Uncorrectable", 10, "TROCAR"),
        ]
        for nome, n, esperado in casos:
            with self.subTest(atributo=nome, valor=n):
                r = avaliar(com_atributo(saida("hd-sem-defeito"), nome, n))
                self.assertEqual(r["classificacao"], esperado)

    def test_contador_principal_do_texto(self):
        r = avaliar(com_atributo(saida("hd-sem-defeito"), "Reallocated_Sector_Ct", "3 (0 65535)"))
        self.assertEqual((r["realocados"], r["classificacao"]), (3, "ATENÇÃO"))

    def test_ssd_com_realocados_nao_vira_trocar_sozinho(self):
        r = avaliar(com_atributo(saida("ssd-sem-defeito"), "Reallocated_Sector_Ct", 200))
        self.assertEqual(r["classificacao"], "ATENÇÃO")

    def test_desgaste_nvme(self):
        for usado, esperado in [(79, "BOM"), (80, "ATENÇÃO"), (99, "ATENÇÃO"), (100, "TROCAR"), (140, "TROCAR")]:
            with self.subTest(usado):
                d = saida("nvme-sem-defeito")
                d["nvme_smart_health_information_log"]["percentage_used"] = usado
                self.assertEqual(avaliar(d)["classificacao"], esperado)

    def test_avisos_criticos_nvme(self):
        for bit, esperado in [(1, "TROCAR"), (2, "ATENÇÃO"), (4, "TROCAR"), (8, "TROCAR"), (16, "TROCAR"), (32, "ATENÇÃO"), (6, "TROCAR")]:
            with self.subTest(bit):
                d = saida("nvme-sem-defeito")
                d["nvme_smart_health_information_log"]["critical_warning"] = bit
                d["smart_status"]["passed"] = False
                self.assertEqual(avaliar(d)["classificacao"], esperado)

    def test_temperatura(self):
        for nome, graus, esperado in [("hd-sem-defeito", 59, "BOM"), ("hd-sem-defeito", 60, "ATENÇÃO"),
                                      ("ssd-sem-defeito", 69, "BOM"), ("ssd-sem-defeito", 70, "ATENÇÃO")]:
            with self.subTest(nome=nome, graus=graus):
                d = saida(nome)
                d["temperature"]["current"] = graus
                self.assertEqual(avaliar(d)["classificacao"], esperado)

    def test_ultimo_autoteste_falhou(self):
        d = saida("hd-sem-defeito")
        d["ata_smart_self_test_log"] = {"standard": {"table": [{"status": {"passed": False}}, {"status": {"passed": True}}]}}
        self.assertEqual(avaliar(d)["classificacao"], "ATENÇÃO")
        d["ata_smart_self_test_log"]["standard"]["table"].reverse()
        self.assertEqual(avaliar(d)["classificacao"], "BOM")

    def test_atributo_abaixo_do_limite(self):
        for quando, pre_falha, esperado in [("now", True, "TROCAR"), ("now", False, "ATENÇÃO"), ("past", True, "ATENÇÃO")]:
            with self.subTest(quando=quando, pre_falha=pre_falha):
                d = saida("hd-sem-defeito")
                d["ata_smart_attributes"]["table"][0]["when_failed"] = quando
                d["ata_smart_attributes"]["table"][0]["flags"]["prefailure"] = pre_falha
                self.assertEqual(avaliar(d)["classificacao"], esperado)


class NuncaBomSemDados(unittest.TestCase):
    def test_campos_retirados(self):
        for nome in ("hd-sem-defeito", "ssd-sem-defeito", "nvme-sem-defeito"):
            for campo in ("smart_status", "ata_smart_attributes", "nvme_smart_health_information_log", "device"):
                d = saida(nome)
                if campo not in d:
                    continue
                del d[campo]
                d.pop("ata_device_statistics", None)
                with self.subTest(nome=nome, sem=campo):
                    self.assertEqual(avaliar(d)["classificacao"], SEM_AVALIACAO)

    def test_resposta_vazia(self):
        self.assertEqual(avaliar({})["classificacao"], SEM_AVALIACAO)

    def test_smart_desligado(self):
        d = saida("hd-sem-defeito")
        d["smart_support"] = {"available": True, "enabled": False}
        r = avaliar(d)
        self.assertEqual(r["classificacao"], SEM_AVALIACAO)
        self.assertIn("desligado", r["motivos"][0])

    def test_sem_dados_completos_defeito_continua_aparecendo(self):
        d = saida("hd-304-setores-realocados")
        del d["smart_status"]
        self.assertEqual(avaliar(d)["classificacao"], "TROCAR")


class Leitura(unittest.TestCase):
    """A parte em bash, com smartctl e lsblk falsos no lugar dos reais."""

    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.pasta = Path(tmp.name)
        (self.pasta / "bin").mkdir()
        self.registro = self.pasta / "chamadas"
        self.registro.touch()

    def comando(self, nome, corpo):
        p = self.pasta / "bin" / nome
        p.write_text("#!/usr/bin/env bash\n" + corpo, encoding="utf-8")
        p.chmod(0o755)

    def smartctl(self, modos, padrao="sem-acesso-ao-disco"):
        casos = "".join(f'*"--device={m} "*) cat "{SAIDAS}/{s}.json";;\n' for m, s in modos.items())
        self.comando("smartctl", f'echo "$*" >> "{self.registro}"\ncase "$* " in\n{casos}*) cat "{SAIDAS}/{padrao}.json"; exit 2;;\nesac\n')

    def adaptador(self, fabricante):
        usb = self.pasta / "devices/usb1/1-1"
        (usb / "1-1:1.0/host0/target/alvo").mkdir(parents=True)
        (usb / "idVendor").write_text(fabricante + "\n")
        (self.pasta / "block/sdb").mkdir(parents=True)
        (self.pasta / "block/sdb/device").symlink_to(usb / "1-1:1.0/host0/target/alvo")

    def rodar(self, comando):
        ambiente = dict(os.environ, PATH=f"{self.pasta}/bin:{os.environ['PATH']}", SYS_BLOCK=str(self.pasta / "block"))
        r = subprocess.run(["bash", "-uo", "pipefail", "-c", f'source "{LIB}/saude-disco.sh"; {comando}'],
                           env=ambiente, capture_output=True, text=True, check=True)
        self.assertEqual(r.stderr, "")
        return r.stdout

    def test_usb_para_no_primeiro_modo_que_responde(self):
        self.smartctl({"sat": "hd-sem-defeito"})
        self.assertIn("Resultado: BOM", self.rodar("disco_laudo sdb usb"))
        self.assertEqual(len(self.registro.read_text().splitlines()), 2)

    def test_modo_do_fabricante_so_no_adaptador_dele(self):
        self.adaptador("152d")
        self.smartctl({"usbjmicron": "hd-reprovado-em-adaptador-usb"})
        self.assertIn("Resultado: TROCAR", self.rodar("disco_laudo sdb usb"))
        self.assertNotIn("sntasmedia", self.registro.read_text())

    def test_adaptador_desconhecido_so_recebe_modos_padrao(self):
        self.adaptador("ffff")
        self.smartctl({})
        texto = self.rodar("disco_laudo sdb usb")
        self.assertIn(f"Resultado: {SEM_AVALIACAO}", texto)
        self.assertIn("não permite ler a saúde", texto)
        modos = [c.split("--device=")[1].split()[0] for c in self.registro.read_text().splitlines()]
        self.assertEqual(modos, ["auto", "sat", "sat,12"])

    def test_smartctl_sem_saida(self):
        self.comando("smartctl", "exit 1\n")
        for transporte in ("sata", "usb"):
            with self.subTest(transporte):
                self.assertIn(f"Resultado: {SEM_AVALIACAO}", self.rodar(f"disco_laudo sdb {transporte}"))

    def test_todos_os_discos_e_filtros(self):
        self.comando("lsblk", "cat <<X\nsda 500107862016 disk sata\nnvme0n1 250059350016 disk nvme\n"
                              "zram0 4096 disk \nsdc 0 disk usb\nsr0 1073741312 rom sata\nmmcblk0boot0 4194304 disk \nmmcblk0 32000000000 disk \nX\n")
        self.assertEqual(self.rodar("discos_listar").splitlines(), ["sda sata", "nvme0n1 nvme", "mmcblk0 -"])
        self.smartctl({}, padrao="hd-sem-defeito")
        self.assertEqual(self.rodar("discos_laudo").count("Resultado:"), 3)

    def test_disco_que_nao_responde_e_identificado_pelo_linux(self):
        self.comando("lsblk", 'case "$*" in *MODEL*) echo "DataTraveler 3.0";; *SIZE*) echo 31037849600;; esac\n')
        self.comando("smartctl", "exit 1\n")
        texto = self.rodar("disco_laudo sdb usb")
        self.assertIn("/dev/sdb: DataTraveler 3.0", texto)
        self.assertIn("Capacidade: 31 GB", texto)
        self.assertNotIn("Horas de uso", texto)

    def test_nenhum_disco(self):
        self.comando("lsblk", "exit 0\n")
        self.assertIn("Nenhum disco encontrado", self.rodar("discos_laudo"))

    def test_so_consulta(self):
        self.adaptador("152d")
        self.smartctl({})
        self.rodar("disco_laudo sdb usb; disco_laudo sda sata")
        permitidas = {"--json", "--all", "--log=devstat"}
        for linha in self.registro.read_text().splitlines():
            for opcao in linha.split()[:-1]:
                self.assertTrue(opcao in permitidas or opcao.startswith("--device="), opcao)


if __name__ == "__main__":
    unittest.main()
