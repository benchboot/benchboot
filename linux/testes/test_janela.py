"""Testes da janela sem abrir janela: resultados, frases, traduções e conversa com o ajudante."""
import re
import string
import sys
import tempfile
import unittest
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

    def test_tudo_o_que_os_testes_dizem_tem_traducao(self):
        jq = (LIB / "saude-disco.jq").read_text(encoding="utf-8")
        sh = (LIB / "testes.sh").read_text(encoding="utf-8")
        frases = re.findall(r'motivo\([^;]*;\s*"(.*?)"\)', jq) + re.findall(r'then motivo\("[^"]+"; "(.*?)"\)', jq)
        frases += re.findall(r'\n\s+then "(O [^"]+)"', jq) + re.findall(r'\["(Nenhum[^"]+)"\]', jq)
        frases += re.findall(r'linha\("([^"]+)"', jq) + re.findall(r'"  ([A-Z][a-z]+): ', jq)
        frases += re.findall(r'nome="([^"$]+)"', sh) + re.findall(r'^([A-Z][^|\n"$]+)\|', sh, re.M)
        frases += [f for linha in sh.splitlines() if "video-carga" not in linha and "minutos" not in linha and "rc" not in linha
                   for f in re.findall(r'(?:motivo|resultado)="?([A-ZÃÇ][^"=]*?)"?(?= motivo=|$)', linha)]
        self.assertGreater(len(frases), 45)
        for frase in frases:
            exemplo = re.sub(r"\\\((?:[^()]|\([^()]*\))*\)|\$\{?\w+\}?", "7", frase)
            if exemplo in ("7", "Resultado", "Motivo", "HD"):
                continue
            with self.subTest(exemplo):
                self.assertNotEqual(EN.traduzir(exemplo), exemplo)

    def test_traducao_mantem_o_valor_e_nao_some_com_o_desconhecido(self):
        self.assertEqual(EN.traduzir("Setores realocados: 304"), "Reallocated sectors: 304")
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

    def test_fechar_a_janela_para_o_teste(self):
        eventos, fim = [], []
        ajudante = Ajudante(lambda funcao, *dados: funcao(*dados),
                            ["bash", "-c", """echo '{"evento":"texto","linha":"x"}'; read -r _; echo '{"evento":"fim","estado":"interrompido"}'"""])
        ajudante.parar()   # sem processo, não faz nada
        thread = ajudante.rodar("discos", lambda e: (eventos.append(e), ajudante.parar()), lambda *d: fim.append(d))
        thread.join(20)
        self.assertEqual(fim, [("interrompido", "")])


if __name__ == "__main__":
    unittest.main()
