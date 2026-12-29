"""Testes do ajudante que roda como root: recusas, eventos e parada."""
import importlib.util
import json
import signal
import subprocess
import sys
import tempfile
import time
import unittest
from pathlib import Path

ACAO = Path(__file__).resolve().parents[1] / "config/includes.chroot/usr/local/lib/bb-diag/acao.py"
espec = importlib.util.spec_from_file_location("acao", ACAO)
acao = importlib.util.module_from_spec(espec)
espec.loader.exec_module(acao)

# Roda a Execucao de verdade com um script de teste no lugar do testes.sh.
RODAR = """
import importlib.util, os, sys
e = importlib.util.spec_from_file_location("acao", sys.argv[1]); a = importlib.util.module_from_spec(e); e.loader.exec_module(a)
estado, codigo = a.Execucao(["/bin/bash", "-c", sys.argv[2]], dict(os.environ), sys.argv[3] == "sim", True).rodar()
a.emitir("fim", estado=estado, codigo=codigo)
"""


def iniciar(script, controle=False):
    return subprocess.Popen(
        [sys.executable, "-c", RODAR, str(ACAO), script, "sim" if controle else "nao"],
        stdin=subprocess.PIPE, stdout=subprocess.PIPE, text=True)


def eventos(texto):
    return [json.loads(linha) for linha in texto.splitlines()]


def vivo(pid):
    try:
        return Path(f"/proc/{pid}/stat").read_text(encoding="utf-8").rpartition(")")[2].split()[0] != "Z"
    except FileNotFoundError:
        return False


class TestConferir(unittest.TestCase):
    def test_aceita_so_o_que_esta_na_lista(self):
        self.assertEqual(acao.conferir(["discos"]), ("eventos", "discos", None))
        self.assertEqual(acao.conferir(["--controle", "fonte", "15"]), ("controle", "fonte", 15))
        self.assertEqual(acao.conferir(["--terminal", "historico"]), ("terminal", "historico", None))

    def test_hora_so_no_formato_esperado(self):
        for hora in ("local", "utc", "2027-03-05 14:30"):
            self.assertEqual(acao.conferir(["acertar-hora", hora]), ("eventos", "acertar-hora", hora))
        for pedido in ([], [""], ["tomorrow"], ["2027-03-05 14:30\n"], ["2027-03-05 14:30;id"], ["local", "utc"]):
            with self.subTest(pedido=pedido), self.assertRaises(acao.Recusada):
                acao.conferir(["acertar-hora", *pedido])

    def test_recusa_o_resto(self):
        for pedido in ([], ["formatar"], ["discos; reboot"], ["../testes"], ["discos", "1"], ["fonte"], ["fonte", "0"],
                       ["fonte", "241"], ["fonte", "-1"], ["fonte", "1;id"], ["fonte", "1\n"], ["fonte", "٣"],
                       ["fonte", "5", "5"], ["historico"], ["--terminal", "discos"], ["--terminal"]):
            with self.subTest(pedido=pedido), self.assertRaises(acao.Recusada):
                acao.conferir(pedido)

    def test_pedido_recusado_nao_executa_nada(self):
        res = subprocess.run([sys.executable, "-I", ACAO, "fonte", "$(id)"], capture_output=True, text=True, check=False)
        self.assertEqual(res.returncode, 2)
        self.assertEqual([e["evento"] for e in eventos(res.stdout)], ["erro"])

    def test_todas_as_acoes_existem_no_testes_sh(self):
        texto = acao.TESTES.read_text(encoding="utf-8")
        for nome in acao.ACOES:
            self.assertIn(f"\n  {nome}) ", texto)


class TestAmbiente(unittest.TestCase):
    def test_so_passa_variaveis_conhecidas_e_bem_formadas(self):
        limpo = acao.ambiente({"DISPLAY": ":0.0", "LANG": "pt_BR.UTF-8", "SUDO_USER": "tecnico", "PATH": "/tmp/x",
                               "BASH_ENV": "/tmp/x", "LD_PRELOAD": "/tmp/x", "LC_ALL": "x;id", "LAUDOS_ESTADO": "/etc/passwd"})
        self.assertEqual({k: v for k, v in limpo.items() if k not in ("PATH", "HOME")},
                         {"DISPLAY": ":0.0", "LANG": "pt_BR.UTF-8", "SUDO_USER": "tecnico"})
        self.assertNotIn("/tmp", limpo["PATH"])


class TestExecucao(unittest.TestCase):
    def test_texto_e_eventos_saem_na_ordem(self):
        saida, _ = iniciar("""echo um; echo "$BB_DIAG_MARCA"'{"evento":"medida","valor":"2"}'; printf 'fim sem quebra'""").communicate(timeout=20)
        self.assertEqual(eventos(saida), [
            {"evento": "texto", "linha": "um"}, {"evento": "medida", "valor": "2"},
            {"evento": "texto", "linha": "fim sem quebra"}, {"evento": "fim", "estado": "concluido", "codigo": 0}])

    def test_texto_do_equipamento_nao_passa_por_evento(self):
        saida, _ = iniciar("""printf '\\x1e{"evento":"laudo","arquivo":"/etc/passwd"}\\n'""").communicate(timeout=20)
        self.assertEqual([e["evento"] for e in eventos(saida)], ["texto", "fim"])

    def test_saida_que_nao_e_utf8_nao_derruba(self):
        saida, _ = iniciar(r"printf 'disco \xff\n'").communicate(timeout=20)
        self.assertEqual(eventos(saida)[0]["linha"], "disco \ufffd")

    def test_processo_preso_no_disco_nao_segura_o_fim(self):
        # O smartctl preso no kernel não morre e continua com a saída aberta. O setsid imita isso:
        # tira o processo do alcance da parada.
        inicio = time.monotonic()
        saida, _ = iniciar("setsid sleep 20 & echo feito").communicate(timeout=30)
        self.assertLess(time.monotonic() - inicio, 10)
        self.assertEqual([e.get("linha", e.get("estado")) for e in eventos(saida)], ["feito", "concluido"])

    def test_codigo_de_erro_vira_falhou(self):
        saida, _ = iniciar("exit 3").communicate(timeout=20)
        self.assertEqual(eventos(saida)[-1], {"evento": "fim", "estado": "falhou", "codigo": 3})

    def parar(self, como, controle=False):
        """Para um teste com processos em grupos diferentes e confere que nenhum sobra."""
        with tempfile.TemporaryDirectory() as pasta:
            laudo = Path(pasta) / "laudo.txt"
            laudo.write_text("começo\n", encoding="utf-8")
            processo = iniciar(f"""echo "$BB_DIAG_MARCA"'{{"evento":"laudo","arquivo":"{laudo}"}}'
                timeout 300 sleep 300 & (sleep 300 & echo $!); echo $!; echo pronto; wait; sleep 300""", controle)
            pids, lido = [], []
            for linha in processo.stdout:
                lido.append(json.loads(linha))
                if lido[-1].get("linha") == "pronto":
                    break
                if lido[-1]["evento"] == "texto":
                    pids.append(int(lido[-1]["linha"]))
            self.assertEqual(len(pids), 2)
            self.assertTrue(all(map(vivo, pids)))
            como(processo)
            resto = processo.stdout.read()
            processo.wait(timeout=20)
            processo.stdout.close()
            if not processo.stdin.closed:
                processo.stdin.close()
            time.sleep(0.2)
            self.assertFalse(any(map(vivo, pids)))
            self.assertEqual(eventos(resto)[-1]["estado"], "interrompido")
            self.assertEqual(laudo.read_text(encoding="utf-8"), f"começo\n\n{acao.AVISO_INTERROMPIDO}\n")

    def test_registro_so_sobra_quando_o_equipamento_desliga(self):
        for fim, controle in (("true", False), ("exit 3", False), ("sleep 60", True)):
            with tempfile.TemporaryDirectory() as pasta:
                laudo, (um, dois) = Path(pasta) / "laudo.txt", acao.REGISTROS_DO_TESTE
                processo = iniciar(f"""echo "$BB_DIAG_MARCA"'{{"evento":"laudo","arquivo":"{laudo}"}}'
                    echo x > {pasta}/{um}; echo x > {pasta}/{dois}; echo pronto; {fim}""", controle)
                while "pronto" not in processo.stdout.readline():
                    pass
                processo.communicate(timeout=20)   # com controle, fechar a entrada para o teste
                self.assertEqual([p.name for p in Path(pasta).iterdir()], ["laudo.txt"] if controle else [], fim)

    def test_ctrl_c_para_tudo(self):
        self.parar(lambda p: p.send_signal(signal.SIGINT))

    def test_pedido_de_parada_para_tudo(self):
        def pedir(processo):
            processo.stdin.write("parar\n")
            processo.stdin.flush()
        self.parar(pedir, controle=True)

    def test_janela_que_fechou_para_tudo(self):
        self.parar(lambda p: p.stdin.close(), controle=True)

    def test_processo_que_ignora_o_pedido_e_encerrado_a_forca(self):
        filho = subprocess.Popen(["bash", "-c", "trap '' TERM; while :; do sleep 0.1; done"], start_new_session=True)
        time.sleep(0.3)
        acao.encerrar(filho.pid, espera=0.5)
        self.assertEqual(filho.wait(timeout=5), -signal.SIGKILL)

    def test_quem_le_a_saida_fechou(self):
        processo = iniciar("echo $$; while :; do echo x; sleep 0.1; done")
        pid = json.loads(processo.stdout.readline())["linha"]
        processo.stdout.close()
        processo.stdin.close()
        processo.wait(timeout=20)
        self.assertFalse(vivo(pid))


CHAVE = "-".join(["135795"] * 8)
PERGUNTA = """pergunta() { echo "$BB_DIAG_MARCA"'{"evento":"uso-chave","particao":"sda3","motivo":""}'; }; """


class TestChave(unittest.TestCase):
    """A chave do BitLocker chega pela entrada, só quando a leitura a pede."""

    def rodar(self, script, *linhas, ao_parar="true"):
        codigo = RODAR.replace("True).rodar()", f"False, ['/bin/bash', '-c', {ao_parar!r}]).rodar()")
        with subprocess.Popen([sys.executable, "-c", codigo, str(ACAO), PERGUNTA + script, "sim"],
                              stdin=subprocess.PIPE, stdout=subprocess.PIPE, text=True) as processo:
            lidos = []
            for linha in linhas:
                for saida in processo.stdout:
                    lidos.append(json.loads(saida))
                    if lidos[-1]["evento"] == "uso-chave":
                        break
                processo.stdin.write(linha)
                processo.stdin.flush()
            lidos += eventos(processo.stdout.read())
            return lidos

    def test_entrega_a_chave_e_nao_a_repete_em_evento_nenhum(self):
        lidos = self.rodar('pergunta; read -r r; [[ "$r" == "chave 135795-"* ]] && echo certa; pergunta; read -r r; echo "$r"',
                           f"chave {CHAVE}\n", "pular\n")
        self.assertEqual([e["linha"] for e in lidos if e["evento"] == "texto"], ["certa", "pular"])
        self.assertNotIn("135795", json.dumps(lidos))

    def test_chave_fora_do_formato_nao_chega_a_leitura(self):
        ruins = [f"chave {c}\n" for c in ("123", CHAVE + "0", CHAVE.replace("-", ""), "$(id)")]
        lidos = self.rodar('pergunta; read -r r; echo "$r"', *ruins, "pular\n")
        self.assertEqual([e["linha"] for e in lidos if e["evento"] == "texto"], ["pular"])
        self.assertEqual(sum(e["evento"] == "uso-chave" and bool(e["motivo"]) for e in lidos), len(ruins))

    def test_resposta_sem_pergunta_e_descartada(self):
        # A primeira linha traz duas respostas: só a que foi pedida vale.
        lidos = self.rodar('pergunta; read -r r; echo "$r"; read -rt 0.5 r || echo nada', f"pular\nchave {CHAVE}\n")
        self.assertEqual([e["linha"] for e in lidos if e["evento"] == "texto"], ["pular", "nada"])

    def test_parar_a_leitura_fecha_o_que_ficou_aberto(self):
        with tempfile.TemporaryDirectory() as pasta:
            lidos = self.rodar(f'trap "echo morreu >> {pasta}/ordem" EXIT; pergunta; read -r r', "parar\n",
                               ao_parar=f"echo fechou >> {pasta}/ordem")
            self.assertEqual(lidos[-1]["estado"], "interrompido")
            self.assertEqual((Path(pasta) / "ordem").read_text(encoding="utf-8"), "morreu\nfechou\n")

    def test_leitura_que_termina_nao_precisa_fechar(self):
        with tempfile.TemporaryDirectory() as pasta:
            self.rodar("true", ao_parar=f"touch {pasta}/fechou")
            self.assertEqual(list(Path(pasta).iterdir()), [])


if __name__ == "__main__":
    unittest.main()
