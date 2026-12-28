"""Testes da análise dos registros copiados (historico_uso.py)."""
import importlib.util
import struct
import tempfile
import unittest
from datetime import datetime, timedelta, timezone
from pathlib import Path

BASE = Path(__file__).resolve().parents[1] / "config/includes.chroot/usr/local/lib/bb-diag"
_spec = importlib.util.spec_from_file_location("historico_uso", BASE / "historico_uso.py")
hu = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(hu)

KERNEL = "Microsoft-Windows-Kernel-General"
ENERGIA = "Microsoft-Windows-Kernel-Power"
LOGON = "Microsoft-Windows-Winlogon"


def utc(*partes):
    return datetime(*partes, tzinfo=timezone.utc)


def registro(quando, origem, numero, textos=()):
    return hu.Registro(quando, origem, numero, tuple(textos))


def log(nome, *registros, ilegiveis=0):
    return hu.Log(nome, tuple(registros), ilegiveis)


def filetime(quando):
    return struct.pack("<Q", int((quando - utc(1601, 1, 1)) / timedelta(microseconds=1)) * 10)


def systemtime(ano, mes, dia, hora, minuto):
    return struct.pack("<8H", ano, mes, 0, dia, hora, minuto, 0, 0)


class Valor:
    def __init__(self, nome, dado):
        self.name, self.data = nome, dado
        self.data_as_integer = dado if isinstance(dado, int) else None
        self.data_as_string = dado if isinstance(dado, str) else None


class Chave:
    def __init__(self, nome, valores=None, filhas=()):
        self.name = nome
        self.values = [Valor(n, d) for n, d in (valores or {}).items()]
        self.sub_keys = list(filhas)


class Colmeia:
    """Imita o pyregf.file: caminho completo -> chave, ou None."""

    def __init__(self, **chaves):
        self.chaves = chaves

    def get_key_by_path(self, caminho):
        return self.chaves.get(caminho.strip("\\").replace("\\", "/"))


def colmeia(chaves):
    return Colmeia(**chaves)


class TestIdioma(unittest.TestCase):
    def test_portugues_so_em_sistema_em_portugues(self):
        for lang, esperado in (("pt_BR.UTF-8", "sim"), ("pt_PT", "sim"), ("en_US.UTF-8", "yes"),
                               ("es_MX.UTF-8", "yes"), ("C", "yes"), ("", "yes")):
            with self.subTest(lang=lang):
                self.assertEqual(hu.Textos(lang)("sim", "yes"), esperado)


class TestLinhaDoTempo(unittest.TestCase):
    def test_reconhece_origem_e_numero_juntos(self):
        eventos = hu.linha_do_tempo([log(
            "System",
            registro(utc(2026, 1, 2, 8), KERNEL, 12),
            registro(utc(2026, 1, 2, 9), "Outro programa", 12),
            registro(utc(2026, 1, 2, 18), KERNEL, 13),
        )])
        self.assertEqual([e.tipo for e in eventos], ["ligou", "desligou"])

    def test_ordena_por_data_mesmo_entre_logs(self):
        eventos = hu.linha_do_tempo([
            log("System", registro(utc(2026, 3, 1), LOGON, 7002), registro(utc(2026, 1, 1), LOGON, 7001)),
            log("Security", registro(utc(2026, 2, 1), "Microsoft-Windows-Eventlog", 1102)),
        ])
        self.assertEqual([e.tipo for e in eventos], ["entrou", "apagado", "saiu"])
        self.assertEqual(eventos[1].log, "Security")

    def test_ajuste_pequeno_do_relogio_e_ignorado(self):
        def ajuste(novo, velho):
            return registro(utc(2026, 1, 1), KERNEL, 1, (novo, velho))
        eventos = hu.linha_do_tempo([log(
            "System",
            ajuste("2026-01-01T10:00:01.5000000Z", "2026-01-01T10:00:00.0000000Z"),
            ajuste("2026-01-01T10:00:00.0000000Z", "2025-06-01T10:00:00.0000000Z"),
            ajuste("ilegivel", "tambem"),
        )])
        self.assertEqual([e.tipo for e in eventos], ["relogio"])
        self.assertIn("2025-06-01 10:00:00", eventos[0].detalhe)

    def test_separa_o_acerto_ao_acordar_de_uma_alteracao(self):
        dormiu, acordou = "2026-01-05T10:00:00.1000000Z", "2026-01-05T11:30:00.5000000Z"
        volta = registro(utc(2026, 1, 5, 10), "Microsoft-Windows-Kernel-Power", 107)
        for nome, textos, extras, esperado in (
                ("ao acordar", (acordou, dormiu, "2"), [volta], "acertou"),
                ("Windows antigo, sem o motivo", (acordou, dormiu), [volta], "acertou"),
                ("um programa mudou a hora", (acordou, dormiu, "1"), [volta], "relogio"),
                ("para trás", (dormiu, acordou, "2"), [volta], "relogio"),
                ("sem suspensão", (acordou, dormiu, "2"), [], "relogio"),
                ("bem depois de acordar", (acordou, "2026-01-05T10:20:00.0000000Z", "2"), [volta], "relogio")):
            with self.subTest(nome):
                eventos = hu.linha_do_tempo([log("System", *extras, registro(utc(2026, 1, 5, 11, 30), KERNEL, 1, textos))])
                self.assertEqual(eventos[-1].tipo, esperado)
                self.assertIn("2026-01-05 10:", eventos[-1].detalhe)  # nunca some da linha do tempo


class TestSistema(unittest.TestCase):
    def test_le_o_conjunto_em_uso_e_o_fuso(self):
        desligou = utc(2026, 5, 4, 21, 30)
        dados = hu.ler_sistema(colmeia({
            "Select": Chave("Select", {"Current": 2}),
            "ControlSet002/Control/Windows": Chave("Windows", {"ShutdownTime": filetime(desligou)}),
            "ControlSet002/Control/TimeZoneInformation": Chave(
                "TimeZoneInformation", {"ActiveTimeBias": 240, "TimeZoneKeyName": "SA Western Standard Time\0\0"}),
            "ControlSet002/Control/ComputerName/ComputerName": Chave("ComputerName", {"ComputerName": "BANCADA"}),
        }))
        self.assertEqual(dados.desligamento, desligou)
        self.assertEqual(dados.fuso, timezone(timedelta(hours=-4)))
        self.assertEqual((dados.nome_do_fuso, dados.computador), ("SA Western Standard Time", "BANCADA"))

    def test_fuso_a_leste_vem_como_numero_sem_sinal(self):
        dados = hu.ler_sistema(colmeia({
            "ControlSet001/Control/TimeZoneInformation": Chave("T", {"ActiveTimeBias": 2**32 - 60}),
        }))
        self.assertEqual(dados.fuso, timezone(timedelta(hours=1)))

    def test_sem_valores_fica_vazio(self):
        dados = hu.ler_sistema(colmeia({}))
        self.assertEqual((dados.desligamento, dados.fuso, dados.relogio_em_utc), (None, None, False))

    def test_relogio_do_pc_mantido_em_utc(self):
        dados = hu.ler_sistema(colmeia({
            "ControlSet001/Control/TimeZoneInformation": Chave("T", {"RealTimeIsUniversal": 1}),
        }))
        self.assertTrue(dados.relogio_em_utc)

    def test_windows_11_que_se_diz_10(self):
        def nome(build):
            return hu.ler_programas(colmeia({"Microsoft/Windows NT/CurrentVersion": Chave("CurrentVersion", {
                "ProductName": "Windows 10 Pro", "DisplayVersion": "24H2", "CurrentBuild": build})})).windows
        self.assertEqual(nome("26100"), "Windows 11 Pro 24H2 (26100)")
        self.assertEqual(nome("19045"), "Windows 10 Pro 24H2 (19045)")

    def test_redes_da_mais_recente_para_a_mais_antiga(self):
        def rede(nome, mes):
            return Chave("{x}", {"ProfileName": nome, "DateCreated": systemtime(2025, 1, 1, 8, 0),
                                 "DateLastConnected": systemtime(2026, mes, 3, 14, 5)})
        redes = hu.ler_programas(colmeia({
            "Microsoft/Windows NT/CurrentVersion/NetworkList/Profiles": Chave(
                "Profiles", filhas=[rede("Antiga", 1), rede("Nova", 6), Chave("{vazia}")])})).redes
        self.assertEqual([r.nome for r in redes], ["Nova", "Antiga"])
        self.assertEqual(redes[0].ultima, datetime(2026, 6, 3, 14, 5))

    def test_registro_com_dados_pendentes(self):
        with tempfile.TemporaryDirectory() as pasta:
            arquivo = Path(pasta) / "SYSTEM"
            for seq, esperado in (((7, 7), False), ((8, 7), True)):
                arquivo.write_bytes(b"regf" + struct.pack("<2I", *seq) + bytes(500))
                self.assertIs(hu.tem_dados_pendentes(arquivo), esperado)


class TestRelatorio(unittest.TestCase):
    COLETA = {"disco": "MODELO X", "relogio_rtc": "2026-06-10 12:00:00", "gravados_antes": "0", "gravados_depois": "0"}

    def relatorio(self, logs=(), lang="pt_BR.UTF-8", **mudancas):
        caso = {"coleta": self.COLETA, "logs": list(logs), "sistema": hu.Sistema(), "programas": hu.Programas(),
                "pendentes": [], "ausentes": []}
        return hu.montar_relatorio(hu.Caso(**{**caso, **mudancas}), hu.Textos(lang))

    def test_ultimo_uso_e_o_registro_mais_recente_de_qualquer_log(self):
        texto = self.relatorio([
            log("System", registro(utc(2026, 5, 1, 8), LOGON, 7001), registro(utc(2026, 5, 2, 8), KERNEL, 13)),
            log("WLAN", registro(utc(2026, 5, 3, 9, 7, 5), "Rede", 99)),
        ], sistema=hu.Sistema(fuso=timezone(timedelta(hours=-4))))
        self.assertIn("Último registro do Windows: 03/05/2026 05:07:05 (2026-05-03 09:07:05 UTC), em WLAN", texto)
        self.assertIn("Última sessão iniciada    : 01/05/2026 04:00:00", texto)

    def test_desligamento_que_so_ficou_no_registro_do_windows(self):
        # O Windows fecha o log de eventos antes de anotar o próprio desligamento.
        texto = self.relatorio(
            [log("System", registro(utc(2026, 5, 1, 8), KERNEL, 13), registro(utc(2026, 5, 2, 8, 0, 9), KERNEL, 12))],
            sistema=hu.Sistema(desligamento=utc(2026, 5, 2, 8, 0, 11)))
        self.assertIn("Último desligamento       : 2026-05-02 08:00:11 UTC", texto)
        self.assertIn("Último registro do Windows: 2026-05-02 08:00:11 UTC, em SYSTEM", texto)

    def test_desligamento_mais_recente_no_log(self):
        texto = self.relatorio([log("System", registro(utc(2026, 5, 3, 8), KERNEL, 13))],
                               sistema=hu.Sistema(desligamento=utc(2026, 5, 2)))
        self.assertIn("Último desligamento       : 2026-05-03 08:00:00 UTC", texto)

    def test_pede_para_conferir_o_relogio(self):
        self.assertIn("Compare agora o relógio do PC", self.relatorio())

    def test_acerto_ao_acordar_nao_gera_aviso_mas_aparece(self):
        volta = registro(utc(2026, 5, 1, 12), "Microsoft-Windows-Kernel-Power", 107)
        acerto = registro(utc(2026, 5, 1, 14), KERNEL, 1, ("2026-05-01T14:00:00Z", "2026-05-01T12:00:00Z", "2"))
        manual = registro(utc(2026, 5, 2, 14), KERNEL, 1, ("2026-05-02T14:00:00Z", "2026-05-02T12:00:00Z", "1"))
        texto = self.relatorio([log("System", volta, acerto)])
        self.assertIn("Relógio acertado ao voltar da suspensão", texto)
        self.assertNotIn("foi alterado em mais", texto)
        self.assertIn("foi alterado em mais", self.relatorio([log("System", volta, acerto, manual)]))

    def test_registro_minutos_depois_do_relogio_do_pc(self):
        sistema = hu.Sistema(fuso=timezone(timedelta(hours=-4)))  # 12:00 no relógio = 16:00 UTC
        self.assertNotIn("depois do relógio", self.relatorio(
            [log("System", registro(utc(2026, 6, 10, 15, 50), KERNEL, 12))], sistema=sistema))
        self.assertIn("depois do relógio", self.relatorio(
            [log("System", registro(utc(2026, 6, 10, 17), KERNEL, 12))], sistema=sistema))

    def test_sem_registros_nao_inventa_data(self):
        texto = self.relatorio([log("System")], ausentes=["Security.evtx"])
        self.assertIn("NÃO FOI POSSÍVEL AVALIAR", texto)
        self.assertNotIn("Último registro do Windows", texto)
        self.assertIn("Security.evtx", texto)

    def test_avisa_o_que_pode_enganar(self):
        texto = self.relatorio(
            [log("System", registro(utc(2026, 5, 1), "Microsoft-Windows-Eventlog", 104),
                 registro(utc(2027, 1, 1), KERNEL, 12), ilegiveis=3)],
            pendentes=["SYSTEM"])
        for trecho in ("apagados", "depois do relógio", "SYSTEM", "3 registro(s)"):
            with self.subTest(trecho=trecho):
                self.assertIn(trecho, texto)

    def test_gravacao_no_disco(self):
        self.assertIn("Setores gravados no disco desde o boot do BB Diag: 0 antes, 0 depois", self.relatorio())
        self.assertNotIn("ATENÇÃO", self.relatorio())
        mudou = self.relatorio(coleta={**self.COLETA, "gravados_antes": "8", "gravados_depois": "8"})
        self.assertIn("ATENÇÃO", mudou)

    def test_contagem_desconhecida_nao_vira_zero(self):
        texto = self.relatorio(coleta={"disco": "X"})
        self.assertIn("não foi possível contar", texto)

    def test_ingles_nao_mistura_portugues(self):
        texto = self.relatorio([log("System", registro(utc(2026, 5, 1, 8), LOGON, 7001))], lang="de_DE.UTF-8")
        self.assertIn("USAGE HISTORY", texto)
        self.assertIn("Last Windows record", texto)
        for palavra in ("Último", "Registros", "não", "relógio"):
            self.assertNotIn(palavra, texto)

    def test_lembra_que_nao_e_laudo_pericial(self):
        self.assertIn("não substitui um laudo pericial", self.relatorio())

    def test_texto_do_disco_nao_controla_o_terminal(self):
        texto = self.relatorio(sistema=hu.Sistema(computador="PC\x1b[2J\nfalso"))
        self.assertNotIn("\x1b", texto)
        self.assertNotIn("\nfalso", texto)


class TestCsv(unittest.TestCase):
    def test_celula_nao_vira_formula(self):
        texto = hu.montar_csv([hu.Evento(utc(2026, 1, 1), "ligou", "System", 12, "=1+1")], None, hu.Textos("en"))
        self.assertIn("'=1+1", texto)


if __name__ == "__main__":
    unittest.main()
