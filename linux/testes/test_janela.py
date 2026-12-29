"""Testes da janela sem abrir janela: resultados, frases, traduções e conversa com o ajudante."""
import re
import string
import sys
import tempfile
import unittest
import unittest.mock
from pathlib import Path

LIB = Path(__file__).resolve().parents[1] / "config/includes.chroot/usr/local/lib/bb-diag"
sys.path.insert(0, str(LIB))
from janela import modelo, textos  # noqa: E402
from janela.ajudante import Ajudante  # noqa: E402

T = textos.Textos("pt")
EN = textos.Textos("en")


def verificacao(*pecas):
    """Cada peça é (id, resultado) ou (id, resultado, tipo, local)."""
    v = modelo.Verificacao()
    for ident, resultado, *resto in pecas:
        tipo, local = (*resto, "", "pc")[:2] if len(resto) < 2 else resto
        v.receber("discos", {"evento": "veredito", "peca": ident, "resultado": resultado, "local": local})
        if tipo:
            v.receber("discos", {"evento": "medida", "peca": ident, "nome": "Tipo", "valor": tipo})
    return v


class TestModelo(unittest.TestCase):
    def test_titulo_comeca_pelo_que_trocar(self):
        casos = [
            ([("/dev/sda", "TROCAR", "HD"), ("bateria", "DESGASTADA"), ("/dev/sdb", "BOM", "SSD SATA")],
             "Troque o HD. A bateria está gasta."),
            ([("/dev/sda", "TROCAR", "HD"), ("bateria", "TROCAR")], "Troque 2 peças."),
            ([("/dev/sdb", "TROCAR", "SSD SATA", "usb")], "Troque o SSD USB."),
            ([("/dev/sda", "ATENÇÃO", "SSD NVMe"), ("video", modelo.SEM_AVALIACAO)],
             "Fique de olho no SSD. Não foi possível avaliar o vídeo."),
            ([("/dev/sda", "BOM"), ("bateria", "AUSENTE")], "Nenhum defeito encontrado nesta verificação."),
            ([("/dev/sda", modelo.SEM_AVALIACAO), ("video", "FUNCIONANDO")],
             "Nenhum defeito no que foi avaliado. Não foi possível avaliar o disco."),
        ]
        for pecas, frase in casos:
            with self.subTest(frase):
                self.assertEqual(modelo.titulo(verificacao(*pecas), T), frase)

    def test_resultado_desconhecido_nunca_e_bom(self):
        for resultado in ("", "QUALQUER", "NÃO TESTADO", "NÃO TERMINADO", modelo.SEM_AVALIACAO):
            self.assertEqual(modelo.Peca("x", "video", resultado).tom, "neutro")

    def test_etapa_sem_resultado_aparece_como_nao_avaliada(self):
        for estado, motivo in (("falhou", "sudo: negado"), ("interrompido", ""), ("concluido", "")):
            v = modelo.Verificacao()
            v.terminar("discos", estado, motivo)
            self.assertEqual([(p.id, p.resultado, p.motivo) for p in v.pecas.values()],
                             [("discos", modelo.SEM_AVALIACAO, motivo)])

    def test_etapa_que_falhou_nao_apaga_o_que_ja_chegou(self):
        v = verificacao(("/dev/sda", "TROCAR"))
        v.terminar("discos", "falhou", "x")
        self.assertEqual([p.id for p in v.pecas.values()], ["/dev/sda"])

    def test_termina_so_com_todas_as_etapas(self):
        v = modelo.Verificacao()
        for etapa in modelo.ETAPAS:
            self.assertFalse(v.terminou)
            v.terminar(etapa, "concluido", "")
        self.assertTrue(v.terminou)

    def test_eventos(self):
        v = modelo.Verificacao()
        v.receber("laudos", {"evento": "pasta", "caminho": "/tmp/Laudos", "na_memoria": "sim"})
        v.receber("discos", {"evento": "laudo", "arquivo": "/tmp/Laudos/Disco_x.txt"})
        v.receber("discos", {"evento": "veredito", "peca": "/dev/sda", "resultado": "TROCAR", "motivo": "a", "outros": "b\nc"})
        v.receber("discos", {"evento": "medida", "peca": "/dev/sda", "nome": "Horas de uso", "valor": "9 h"})
        v.receber("discos", {"evento": "medida", "peca": "/dev/outro", "nome": "x", "valor": "y"})
        v.receber("inventario", {"evento": "texto", "linha": "\x1b[1mCPU\x1b[0m"})
        self.assertTrue(v.na_memoria)
        self.assertEqual(v.laudos, {"discos": "/tmp/Laudos/Disco_x.txt"})
        self.assertEqual((v.pecas["/dev/sda"].outros, v.pecas["/dev/sda"].medidas), (["b", "c"], {"Horas de uso": "9 h"}))
        self.assertEqual(v.inventario, ["CPU"])

    def test_nome_na_lista(self):
        disco = modelo.Peca("/dev/sda", "discos", "BOM", medidas={"Tipo": "SSD NVMe", "Capacidade": "1,0 TB"})
        self.assertEqual(modelo.nome_na_lista(disco, T), "SSD NVMe 1,0 TB")
        self.assertEqual(modelo.nome_na_lista(disco, EN), "SSD NVMe 1.0 TB")
        mudo = modelo.Peca("/dev/sdb", "discos", modelo.SEM_AVALIACAO, medidas={"Tipo": "Disco", "Capacidade": "não informada"}, usb=True)
        self.assertEqual(modelo.nome_na_lista(mudo, T), "Disco USB /dev/sdb")
        self.assertEqual(modelo.nome_na_lista(modelo.Peca("bateria-2", "bateria", "BOA"), T), "Bateria 2")

    def test_discos_parecidos_tem_nomes_diferentes(self):
        v = verificacao(("/dev/sda", "BOM", "SSD SATA"), ("/dev/sdb", "TROCAR", "SSD SATA"))
        self.assertEqual(modelo.titulo(v, T), "Troque o SSD /dev/sdb.")
        for peca in v.pecas.values():
            peca.medidas["Capacidade"] = "512 GB"
        self.assertEqual([modelo.nome_na_lista(p, T, v.pecas.values()) for p in v.pecas.values()], ["SSD 512 GB (sda)", "SSD 512 GB (sdb)"])
        self.assertEqual(modelo.titulo(v, T), "Troque o SSD 512 GB (sdb).")

    def test_equipamento_ignora_texto_de_fabrica(self):
        with tempfile.TemporaryDirectory() as nome:
            pasta = Path(nome)
            self.assertEqual(modelo.equipamento(T, pasta), "Equipamento sem modelo informado")
            for arquivo, valor in (("sys_vendor", "System manufacturer"), ("product_name", "System Product Name"),
                                   ("board_vendor", "Exemplo"), ("board_name", "B1")):
                (pasta / arquivo).write_text(valor + "\n", encoding="utf-8")
            self.assertEqual(modelo.equipamento(T, pasta), "Exemplo B1")
            (pasta / "product_name").write_text("Notebook X14\n", encoding="utf-8")
            self.assertEqual(modelo.equipamento(T, pasta), "Notebook X14")

    def test_lista_de_laudos(self):
        with tempfile.TemporaryDirectory() as nome:
            for arquivo in ("CPU_RAM_X_1.txt", "Disco_X_1.txt", "foto.png", ".oculto"):
                (Path(nome) / arquivo).write_text("", encoding="utf-8")
            self.assertEqual(sorted(laudo.tipo for laudo in modelo.listar_laudos(nome)), ["CPU_RAM", "Disco", "outro"])
        self.assertEqual(modelo.listar_laudos("/nao-existe"), [])


class TestCarga(unittest.TestCase):
    @staticmethod
    def amostra(**campos):
        return {"evento": "amostra", **{c: "" for c in ("cpu", "limite", "gpu", "v12", "v5", "v33")}, **campos}

    def test_tempo_que_falta(self):
        teste = modelo.Teste("cpu-memoria", 10, 100.0)
        self.assertEqual((teste.restante(100), teste.restante(450), teste.restante(9999)), (600, 250, 0))
        self.assertEqual(modelo.Teste("bateria-descarga", 1, 0).total, 75)
        self.assertEqual([modelo.duracao(s) for s in (0, 9, 60, 250)], ["0 s", "9 s", "1 min", "4 min 10 s"])

    def test_sem_sensor_nao_vira_zero(self):
        teste = modelo.Teste("fonte", 10, 0)
        teste.receber(self.amostra(), 1)
        self.assertEqual((teste.maxima, teste.pontos, modelo.numero(teste.ultima, "v12")), (None, [], None))

    def test_grafico_guarda_o_pico_num_teste_longo(self):
        teste = modelo.Teste("fonte", 240, 0)
        for segundo in range(5000):
            teste.receber(self.amostra(cpu="99" if segundo == 1234 else "60"), segundo)
        self.assertLessEqual(len(teste.pontos), 2 * modelo.PONTOS_DO_GRAFICO)
        self.assertEqual((max(t for _, t in teste.pontos), teste.maxima), (99, 99))

    def test_teste_parado_nao_aprova(self):
        for acao in modelo.CARGAS:
            v, teste = modelo.Verificacao(), modelo.Teste(acao, 10, 0)
            teste.receber(self.amostra(cpu="71", erros_cpu="0", erros_memoria="0"), 5)
            v.terminar_teste(teste, "interrompido", "", 350)
            peca = v.pecas[acao]
            self.assertEqual((peca.resultado, peca.motivo, peca.tom), ("NÃO TERMINADO", "Teste parado aos 5 min 50 s", "neutro"))
            self.assertEqual(peca.medidas, {"Temperatura máxima da CPU": "71 °C"})
            v.esquecer(acao)
            v.terminar_teste(modelo.Teste(acao, 10, 0), "falhou", "sudo: negado", 1)
            self.assertEqual((v.pecas[acao].resultado, v.pecas[acao].motivo), (modelo.SEM_AVALIACAO, "sudo: negado"))

    def test_erro_visto_antes_da_parada_nao_some(self):
        v, teste = modelo.Verificacao(), modelo.Teste("cpu-memoria", 10, 0)
        teste.receber(self.amostra(erros_cpu="0", erros_memoria="2"), 5)
        v.terminar_teste(teste, "interrompido", "", 60)
        self.assertEqual(v.pecas["cpu-memoria"].tom, "ruim")
        self.assertEqual(modelo.titulo(v, T), "Erros na CPU ou na memória.")

    def test_verificar_de_novo_mantem_os_testes_com_carga(self):
        v = verificacao(("/dev/sda", "TROCAR"))
        v.receber("fonte", {"evento": "laudo", "arquivo": "/l/Fonte_x.log"})
        v.receber("fonte", {"evento": "veredito", "peca": "fonte", "resultado": "SEM DESLIGAMENTO"})
        nova = modelo.Verificacao(v)
        self.assertEqual((list(nova.pecas), nova.laudos, nova.terminou), (["fonte"], {"fonte": "/l/Fonte_x.log"}, False))

    def test_carga_de_video_nao_troca_o_resultado_do_video(self):
        v = verificacao(("video", "FUNCIONANDO"))
        v.receber("video-carga", {"evento": "veredito", "peca": "video", "resultado": "NÃO TESTADO"})
        v.receber("video-carga", {"evento": "veredito", "peca": "video-carga", "resultado": "SEM QUEDA"})
        self.assertEqual([p.resultado for p in v.do_grupo("video")], ["FUNCIONANDO", "SEM QUEDA"])
        so_carga = modelo.Verificacao(v)
        so_carga.terminar("video", "falhou", "x")
        self.assertIn("video", so_carga.pecas, "a etapa sem resposta aparece mesmo com um teste de carga guardado")

    def test_retomada(self):
        evento = {"acao": "fonte", "mesmo": "sim", "laudo": "/l/Fonte_x.log", "v12": "11.21", "cpu": "78", "limite": "100"}
        v = modelo.Verificacao()
        v.retomar({**evento, "mesmo": "nao"})
        self.assertEqual(v.pecas, {})
        v.retomar(evento)
        self.assertEqual((v.pecas["fonte"].tom, v.laudos["fonte"]), ("atencao", "/l/Fonte_x.log"))
        self.assertEqual(modelo.titulo(v, T), "Fique de olho na fonte.")
        for campos, esperado in (({}, "indicio_12v"), ({"v12": "12.0", "cpu": "97"}, "indicio_calor"), ({"v12": ""}, "indicio_nenhum"),
                                 ({"acao": "bateria-descarga"}, "indicio_bateria")):
            self.assertEqual(modelo.indicio({**evento, **campos}), esperado)


class TestTextos(unittest.TestCase):
    def test_idioma_do_sistema(self):
        for ambiente, lingua in (({"LANG": "pt_BR.UTF-8"}, "pt"), ({"LANG": "pt_PT"}, "pt"), ({"LANG": "en_US.UTF-8"}, "en"),
                                 ({"LANG": "es_ES.UTF-8"}, "en"), ({"LANG": "C"}, "en"), ({}, "en"),
                                 ({"LANG": "pt_BR.UTF-8", "LC_ALL": "de_DE.UTF-8"}, "en"), ({"LANG": "en_US", "LC_ALL": ""}, "en")):
            self.assertEqual(textos.idioma(ambiente), lingua, ambiente)

    def test_as_duas_linguas_tem_os_mesmos_textos(self):
        self.assertEqual(textos.PT.keys(), textos.EN.keys())

        def campos(texto):
            return {campo for _, campo, _, _ in string.Formatter().parse(texto) if campo}
        for chave, texto in textos.PT.items():
            self.assertEqual(campos(texto), campos(textos.EN[chave]), chave)

    def test_toda_peca_tem_o_que_fazer(self):
        for grupo in ("discos", "bateria", "video"):
            for resultado in ("TROCAR", "ATENÇÃO", "BOM", modelo.SEM_AVALIACAO, "AUSENTE"):
                self.assertTrue(modelo.o_que_fazer(modelo.Peca("x", grupo, resultado), T))

        # Cada teste com carga, com os resultados que o testes.sh e a janela podem dar a ele.
        for acao, resultados in {"cpu-memoria": ("COM ERROS", "SEM ERROS"), "video-carga": ("COM FALHA", "SEM QUEDA"),
                                 "fonte": ("SEM DESLIGAMENTO",), "bateria-descarga": ("MEDIDA", "AUSENTE")}.items():
            for resultado in (*resultados, "NÃO TERMINADO", "ATENÇÃO", modelo.SEM_AVALIACAO):
                self.assertTrue(modelo.o_que_fazer(modelo.Peca(acao, modelo.grupo_da_peca(acao), resultado), T))
            for chave in ("teste", "testando", "nota"):
                self.assertIn(f"{chave}_{acao}", textos.PT)

    def test_tudo_o_que_os_testes_dizem_tem_traducao(self):
        jq = (LIB / "saude-disco.jq").read_text(encoding="utf-8")
        sh = (LIB / "testes.sh").read_text(encoding="utf-8")
        frases = re.findall(r'motivo\([^;]*;\s*"(.*?)"\)', jq) + re.findall(r'then motivo\("[^"]+"; "(.*?)"\)', jq)
        frases += re.findall(r'\n\s+then "(O [^"]+)"', jq) + re.findall(r'\["(Nenhum[^"]+)"\]', jq)
        frases += re.findall(r'linha\("([^"]+)"', jq) + re.findall(r'"  ([A-Z][a-z]+): ', jq)
        frases += re.findall(r'nome="([^"$]+)"', sh) + re.findall(r'^([A-Z][^|\n"$]+)\|', sh, re.M)
        frases += [f for linha in sh.splitlines() for f in re.findall(r'(?:motivo|resultado)="?([A-ZÃÇ][^"=]*?)"?(?= motivo=|$)', linha)]
        self.assertGreater(len(frases), 45)
        for frase in frases:
            exemplo = re.sub(r"\\\((?:[^()]|\([^()]*\))*\)|\$\{?\w+\}?", "7", frase)
            if exemplo in ("7", "Resultado", "Motivo", "HD"):
                continue
            with self.subTest(exemplo):
                self.assertNotEqual(EN.traduzir(exemplo), exemplo)

    def test_traducao_mantem_o_valor_e_nao_some_com_o_desconhecido(self):
        self.assertEqual(EN.traduzir("Setores realocados: 304"), "Reallocated sectors: 304")
        self.assertEqual(EN.traduzir("Linha de 3,3 V chegou a 3,01 V"), "The 3.3 V rail reached 3.01 V")
        self.assertEqual(EN.traduzir("Linha de 12 V chegou a 11,31 V"), "The 12 V rail reached 11.31 V")
        self.assertEqual(EN.traduzir("11,31 a 12,02 V"), "11.31 to 12.02 V")
        self.assertEqual(EN.traduzir("Teste parado aos 5 min 50 s"), "Stopped at 5 min 50 s")
        self.assertEqual((T.numero("11.31"), EN.numero("11.31")), ("11,31", "11.31"))
        self.assertEqual(EN.traduzir("Frase nova"), "Frase nova")
        self.assertEqual(T.traduzir("TROCAR"), "TROCAR")


class TestAjudante(unittest.TestCase):
    def rodar(self, script):
        eventos, fim = [], []
        ajudante = Ajudante(lambda funcao, *dados: funcao(*dados), ["bash", "-c", script, "ajudante"])
        ajudante.rodar("discos", eventos.append, lambda *dados: fim.append(dados)).join(20)
        return eventos, fim

    def test_entrega_os_eventos_e_o_fim(self):
        eventos, fim = self.rodar("""echo "{\\"evento\\":\\"texto\\",\\"linha\\":\\"$*\\"}"; echo lixo; echo '{"evento":"fim","estado":"concluido"}'""")
        self.assertEqual(eventos, [{"evento": "texto", "linha": "--controle discos"}])
        self.assertEqual(fim, [("concluido", "")])

    def test_falhas_chegam_com_o_motivo(self):
        self.assertEqual(self.rodar("echo 'sudo: a password is required' >&2; exit 1")[1], [("falhou", "sudo: a password is required")])
        self.assertEqual(self.rodar("""echo '{"evento":"erro","mensagem":"Ação desconhecida."}'; exit 2""")[1], [("falhou", "Ação desconhecida.")])
        fim = []
        Ajudante(lambda funcao, *dados: funcao(*dados), ["/nao-existe"]).rodar("discos", None, lambda *d: fim.append(d)).join(20)
        self.assertEqual(fim[0][0], "falhou")

    def test_parar_antes_de_o_processo_existir(self):
        fim = []
        ajudante = Ajudante(lambda funcao, *dados: funcao(*dados), ["bash", "-c", """read -r _; echo '{"evento":"fim","estado":"interrompido"}'"""])
        with unittest.mock.patch("janela.ajudante.threading.Thread") as thread:
            ajudante.rodar("discos", None, lambda *d: fim.append(d))
        ajudante.parar()
        thread.call_args.kwargs["target"](*thread.call_args.kwargs["args"])
        self.assertEqual(fim, [("interrompido", "")])

    def test_fechar_a_janela_para_o_teste(self):
        eventos, fim = [], []
        ajudante = Ajudante(lambda funcao, *dados: funcao(*dados),
                            ["bash", "-c", """echo '{"evento":"texto","linha":"x"}'; read -r _; echo '{"evento":"fim","estado":"interrompido"}'"""])
        ajudante.parar()   # sem processo, não faz nada
        thread = ajudante.rodar("discos", lambda e: (eventos.append(e), ajudante.parar()), lambda *d: fim.append(d))
        thread.join(20)
        self.assertEqual(fim, [("interrompido", "")])


class TestHistorico(unittest.TestCase):
    CHAVE = ["135795", "000011", "720885", "000000", "135795", "135795", "135795", "135795"]

    @staticmethod
    def etapa(etapa, situacao, motivo="", particao="sda3"):
        return {"evento": "uso-etapa", "particao": particao, "etapa": etapa, "situacao": situacao, "motivo": motivo}

    def bloqueado(self, sistemas="sda3 BitLocker"):
        h = modelo.Historico()
        h.receber({"evento": "uso-disco", "disco": "sda", "nome": "X 1T", "situacao": "bloqueando"})
        self.assertEqual((h.etapas["bloquear"][0], h.bloqueados), ("fazendo", []))
        h.receber({"evento": "uso-disco", "disco": "sda", "nome": "X 1T", "situacao": "bloqueado", "particoes": "1", "sistemas": sistemas})
        return h

    def test_etapas_seguem_a_leitura(self):
        h = self.bloqueado()
        self.assertEqual((h.etapas["bloquear"][0], h.bloqueados), ("feito", ["sda"]))
        h.receber(self.etapa("abrir", "fazendo"))
        h.receber({"evento": "uso-chave", "particao": "sda3", "motivo": ""})
        self.assertTrue(h.pergunta)
        h.receber(self.etapa("abrir", "feito"))
        self.assertIsNone(h.pergunta)
        h.receber(self.etapa("abrir", "fazendo", particao="sda4"))
        self.assertEqual([h.etapas[e][0] for e in h.ETAPAS], ["feito", "fazendo", "espera", "espera"])
        h.receber(self.etapa("abrir", "pulado", "sem Windows", "sda4"))
        self.assertEqual(h.motivos, {"sda4": "sem Windows"})
        self.assertFalse(h.receber({"evento": "texto", "linha": "x"}))
        self.assertTrue(h.lendo)
        h.terminar("falhou", "")
        self.assertFalse(h.lendo)

    def test_disco_que_nao_bloqueou_nunca_aparece_como_bloqueado(self):
        h = modelo.Historico()
        h.receber({"evento": "uso-disco", "disco": "sda", "nome": "X", "situacao": "falhou", "motivo": "não pegou"})
        self.assertEqual((h.bloqueados, h.etapas["bloquear"]), ([], ("falhou", "não pegou")))
        h.receber(self.etapa("relatorio", "falhou", "sem espaço"))
        self.assertEqual(h.falhas, {"sda3": "sem espaço"})
        h.receber({"evento": "uso-disco", "disco": "sdb", "nome": "Y", "situacao": "usb"})
        self.assertEqual((h.bloqueados, h.etapas["bloquear"][0]), ([], "falhou"))

    def test_particoes_do_disco(self):
        self.assertEqual(self.bloqueado("sda1 vfat\nsda2 -\n").particoes("sda"), [("sda1", "vfat"), ("sda2", "-")])
        self.assertEqual(self.bloqueado("").particoes("sda"), [])

    def test_chave_com_ou_sem_hifens(self):
        certa = "-".join(self.CHAVE)
        for digitada in (certa, "".join(self.CHAVE), " " + " ".join(self.CHAVE) + "\n"):
            self.assertEqual(modelo.chave_bitlocker(digitada), (certa, None))

    def test_chave_com_erro_diz_onde(self):
        casos = (("", ("chave_tamanho", {"n": 0})), ("-".join(self.CHAVE)[:-1], ("chave_tamanho", {"n": 47})),
                 ("minha senha", ("chave_letras", {})), ("١" * 48, ("chave_letras", {})),
                 ("-".join([*self.CHAVE[:2], "135796", *self.CHAVE[3:]]), ("chave_grupo", {"n": 3})),
                 ("-".join([*self.CHAVE[:7], "720896"]), ("chave_grupo", {"n": 8})))
        for digitada, erro in casos:
            with self.subTest(erro=erro):
                self.assertEqual(modelo.chave_bitlocker(digitada), (None, erro))
                self.assertTrue(T(erro[0], **erro[1]) and EN(erro[0], **erro[1]))

    def test_le_o_relatorio_de_verdade_nas_duas_linguas(self):
        import historico_uso as uso   # pylint: disable=import-outside-toplevel
        coleta = {"gravados_antes": "0", "gravados_depois": "8"}
        for lang in ("pt_BR", "en_US"):
            relatorio = uso.montar_relatorio(uso.Caso(coleta, [], uso.Sistema(), uso.Programas(), [], ["System.evtx"]), uso.Textos(lang))
            pares, avisos, integridade = modelo.ler_relatorio("\ufeff" + relatorio)
            self.assertEqual(len(pares), 5)
            self.assertTrue(any("System.evtx" in a for a in avisos))
            self.assertTrue(any("8" in linha for linha in integridade), "a gravação no disco precisa aparecer")
        self.assertEqual(modelo.ler_relatorio(""), ([], [], []))


if __name__ == "__main__":
    unittest.main()
