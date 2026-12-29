"""Janela do BB Diag. Roda como o usuário da área de trabalho e não lê disco nem sensor: pede ao acao.py."""
import os
import subprocess
import time
from datetime import datetime
from pathlib import Path

import gi

gi.require_version("Gdk", "4.0")
gi.require_version("Gtk", "4.0")
from gi.repository import Gdk, Gio, GLib, Gtk, Pango  # noqa: E402

from . import icones, modelo  # noqa: E402
from .ajudante import Ajudante  # noqa: E402
from .textos import Textos, idioma  # noqa: E402

SECOES = ("inicio", "discos", "bateria", "video", "cpu", "fonte", "sensores", "historico", "inventario", "laudos")
LEITURAS = {   # o que cada teste mostra além das temperaturas: (campo, unidade)
    "cpu-memoria": (("erros_cpu", ""), ("erros_memoria", "")), "video-carga": (),
    "fonte": (("v12", " V"), ("v5", " V"), ("v33", " V")),
    "bateria-descarga": (("energia", " Wh"), ("taxa", " W"), ("percentual", "")),
}
MAIOR_LAUDO = 2_000_000
# Existe, até desligar, quando o técnico já conferiu a hora, aqui ou no menu de terminal.
HORA_CONFERIDA = Path("/run/bb-diag-hora-conferida")


def texto(conteudo, *classes, **propriedades):
    propriedades = {"xalign": 0, "wrap": True, "wrap_mode": Pango.WrapMode.WORD_CHAR, "max_width_chars": 70, **propriedades}
    return Gtk.Label(label=conteudo, css_classes=list(classes), **propriedades)


def caixa(*filhos, vertical=True, espaco=0, classes=(), **propriedades):
    orientacao = Gtk.Orientation.VERTICAL if vertical else Gtk.Orientation.HORIZONTAL
    nova = Gtk.Box(orientation=orientacao, spacing=espaco, css_classes=list(classes), **propriedades)
    for filho in filhos:
        if filho:
            nova.append(filho)
    return nova


def botao(rotulo, ao_clicar, *classes, **propriedades):
    novo = Gtk.Button(label=rotulo, css_classes=list(classes), halign=Gtk.Align.END if "menor" in classes else Gtk.Align.START,
                      valign=Gtk.Align.CENTER, **propriedades)
    novo.connect("clicked", lambda _: ao_clicar())
    return novo


class Janela(Gtk.ApplicationWindow):
    def __init__(self, app, ajudante, textos):
        super().__init__(application=app, title="BB Diag", default_width=1024, default_height=700, css_classes=["bb"])
        self.t, self.ajudante = textos, ajudante
        self.equipamento = modelo.equipamento(textos)
        self.verificacao = modelo.Verificacao()
        self.secao, self.escolhida, self.laudo_aberto = "inicio", {}, None
        self.ocupado, self.recado, self.segundos, self.etapa = False, "", 0, 0
        self.teste, self.vivo, self.minutos = None, None, {acao: padrao for acao, (_, padrao) in modelo.CARGAS.items()}
        self.sensores, self.leituras, self.sensores_falhou = None, None, False
        self.retomada, self.retomada_vista = None, False
        self.historico, self.erro_chave, self.volta_do_laudo = None, "", "laudos"
        self.rolagem = Gtk.ScrolledWindow(hscrollbar_policy=Gtk.PolicyType.NEVER, hexpand=True, vexpand=True)
        self.set_child(caixa(self._lateral(), self.rolagem, vertical=False))
        self._atalhos()
        self.connect("close-request", self._fechar)
        self.conferindo_hora, self.hora, self.erro_hora = False, None, ""
        if HORA_CONFERIDA.exists():
            self.retomar()
        else:
            self.conferir_hora()

    # ------------------------------------------------------------ estrutura
    def _lateral(self):
        self.botoes = {}
        lateral = caixa(espaco=4, classes=["lateral"], width_request=232)
        lateral.append(caixa(icones.marca(), texto("BB Diag", "marca"), vertical=False, espaco=12, margin_start=8, margin_bottom=18))
        for nome in SECOES:
            novo = Gtk.ToggleButton(css_classes=["secao"], group=self.botoes.get("inicio"))
            novo.update_property([Gtk.AccessibleProperty.LABEL], [self.t(nome)])
            novo.connect("toggled", lambda b, n=nome: b.get_active() and n != self.secao and self.ir(n))
            self.botoes[nome] = novo
            lateral.append(novo)
        self.rodape = caixa(vertical=False, espaco=10, margin_start=12, margin_top=18, vexpand=True, valign=Gtk.Align.END)
        lateral.append(self.rodape)
        return lateral

    def _atalhos(self):
        teclas = Gtk.ShortcutController(scope=Gtk.ShortcutScope.GLOBAL)

        def ligar(tecla, funcao):
            teclas.add_shortcut(Gtk.Shortcut(trigger=Gtk.ShortcutTrigger.parse_string(tecla),
                                             action=Gtk.CallbackAction.new(lambda *_: funcao() or True)))
        for numero, nome in enumerate(SECOES, 1):
            ligar(f"<Alt>{numero % 10}", lambda n=nome: self.ir(n) or self.botoes[n].grab_focus())
        ligar("F5", self.verificar)
        ligar("Escape", self.voltar)
        self.add_controller(teclas)
        self.apertado = None
        clique = Gtk.GestureClick(propagation_phase=Gtk.PropagationPhase.CAPTURE)
        clique.connect("pressed", lambda _g, _n, x, y: self._apertou(x, y))
        clique.connect("released", lambda _g, _n, x, y: self._soltou(x, y))
        self.add_controller(clique)

    def _botao_em(self, x, y):
        achado = self.pick(x, y, Gtk.PickFlags.DEFAULT)
        return achado and (achado if isinstance(achado, Gtk.Button) else achado.get_ancestor(Gtk.Button))

    def _apertou(self, x, y):
        """Quando a tela muda debaixo do mouse parado, o GTK ainda não sabe que há um botão ali e perde o
        primeiro clique. O sinal disso é o botão sem o destaque de quando o mouse está em cima."""
        alvo = self._botao_em(x, y)
        self.apertado = alvo if alvo and not alvo.get_state_flags() & Gtk.StateFlags.PRELIGHT else None

    def _soltou(self, x, y):
        alvo, self.apertado = self.apertado, None
        if alvo and alvo is self._botao_em(x, y) and alvo.is_sensitive():
            alvo.emit("clicked")

    def _fechar(self, *_):
        self.ajudante.parar()
        self.parar_sensores()
        return False

    # ------------------------------------------------------------ ações
    def conferir_hora(self):
        if self.ocupado:
            return
        self.conferindo_hora, self.hora, self.erro_hora = True, None, ""
        self.secao, self.laudo_aberto = "inicio", None

        def terminou(_estado, eventos):
            self.hora = next((e for e in eventos if e["evento"] == "hora"), {})
        self._pedir("hora", terminou)

    def acertar_hora(self, hora):
        if not hora:
            self.erro_hora = self.t("hora_invalida")
            self.mostrar()
            return

        def terminou(estado, _eventos):
            if estado == "concluido":
                self.sair_da_hora()
            else:
                self.erro_hora = self.t("hora_falhou")
        self._pedir("acertar-hora", terminou, hora)

    def sair_da_hora(self):
        """Verifica de novo mesmo que já tenha verificado: os laudos de antes do acerto levam a hora antiga."""
        self.conferindo_hora = False
        self.retomar()

    def pular_hora(self):
        self.conferindo_hora = False
        if self.verificacao.terminou:
            self.mostrar()
        else:
            self.retomar()

    def retomar(self):
        """Antes da primeira verificação, procura no pendrive o registro de um teste cortado por um desligamento."""
        if self.retomada_vista:
            self.verificar()
            return

        def terminou(_estado, eventos):
            self.retomada_vista = True
            self.retomada = next((e for e in eventos if e["evento"] == "retomada"), None)
            if self.retomada:
                self.verificacao.retomar(self.retomada)
            self.verificar()
        self._pedir("retomada", terminou)

    def sair_da_retomada(self):
        self.retomada = None
        self.mostrar()

    def verificar(self):
        if self.ocupado or self.conferindo_hora:
            return
        self.verificacao, self.recado, self.laudo_aberto = modelo.Verificacao(self.verificacao), "", None
        self.comeco = time.monotonic()
        self._etapa(0)

    def _etapa(self, numero):
        if numero == len(modelo.ETAPAS):
            self.ocupado, self.segundos = False, round(time.monotonic() - self.comeco)
            self.mostrar()
            return
        nome, atual = modelo.ETAPAS[numero], self.verificacao

        def terminou(estado, motivo):
            atual.terminar(nome, estado, motivo)
            self._etapa(numero + 1)
        self.ocupado, self.etapa = True, numero
        self.mostrar()
        self.ajudante.rodar(nome, lambda evento: atual.receber(nome, evento), terminou)

    def _pedir(self, acao, ao_terminar, *parametros):
        """Uma ação fora da verificação. Só uma por vez."""
        if self.ocupado:
            return
        eventos = []

        def terminou(estado, _motivo):
            self.ocupado = False
            ao_terminar(estado, eventos)
            self.mostrar()
        self.ocupado = True
        self.mostrar()
        self.ajudante.rodar(acao, eventos.append, terminou, *parametros)

    def salvar_completo(self):
        def terminou(estado, eventos):
            arquivo = next((e["arquivo"] for e in eventos if e["evento"] == "laudo"), None)
            self.recado = (self.t("salvo", arquivo=arquivo) if estado == "concluido" and arquivo else self.t("nao_salvo"))
        self._pedir("laudo-completo", terminou)

    def procurar_pendrive(self):
        def terminou(_estado, eventos):
            for evento in eventos:
                self.verificacao.receber("laudos", evento)
        self._pedir("laudos", terminou)

    def abrir_fora(self, *comando):
        try:
            subprocess.Popen(comando, stdin=subprocess.DEVNULL, start_new_session=True)   # pylint: disable=consider-using-with
        except OSError as erro:
            self.recado = self.t("nao_abriu", erro=erro)
            self.mostrar()

    # ------------------------------------------------------------ testes com carga
    def comecar_teste(self, acao):
        if self.ocupado:
            return
        self.verificacao.esquecer(acao)
        teste = self.teste = modelo.Teste(acao, self.minutos[acao], time.monotonic())
        self.ocupado, self.recado = True, ""

        def terminou(estado, motivo):
            self.verificacao.terminar_teste(teste, estado, motivo, time.monotonic())
            self.escolhida[modelo.CARGAS[acao][0]] = acao
            self.teste, self.ocupado = None, False
            self.mostrar()

        def receber(evento):
            teste.receber(evento, time.monotonic())
            self.verificacao.receber(acao, evento)

        def segundo():
            if self.teste is teste:
                self._atualizar_vivo()
            return self.teste is teste
        self.ajudante.rodar(acao, receber, terminou, str(teste.minutos))
        GLib.timeout_add_seconds(1, segundo)
        self.ir(modelo.CARGAS[acao][0])

    def parar_teste(self):
        if self.teste and not self.teste.parando:
            self.teste.parando = True
            self.ajudante.parar()
            self.mostrar()

    # ------------------------------------------------------------ histórico de uso
    def ler_historico(self):
        if self.ocupado:
            return
        historico = self.historico = modelo.Historico()
        self.ocupado, self.recado, self.erro_chave = True, "", ""

        def receber(evento):
            if historico.receber(evento) and self.secao in ("historico", "inicio") and not self.laudo_aberto:
                self.mostrar()

        def terminou(estado, motivo):
            historico.terminar(estado, motivo)
            self.ocupado = False
            self.mostrar()
        self.ajudante.rodar("historico-janela", receber, terminou)
        self.ir("historico")

    def parar_historico(self):
        self.historico.parando = True
        self.ajudante.parar()
        self.mostrar()

    def abrir_com_chave(self, campo):
        chave, erro = modelo.chave_bitlocker(campo.get_text())
        if erro:
            self.erro_chave = self.t(erro[0], **erro[1])
            self.aviso_chave.set_label(self.erro_chave)   # sem refazer a tela: o técnico corrige o que digitou
            self.aviso_chave.set_visible(True)
            campo.grab_focus()
            campo.set_position(-1)   # o foco seleciona tudo, e a próxima tecla apagaria os 48 dígitos
            return
        campo.set_text("")
        self._responder_chave(f"chave {chave}")

    def _responder_chave(self, resposta):
        self.erro_chave, self.historico.pergunta = "", None
        self.ajudante.responder(resposta)
        self.mostrar()

    def ler_sensores(self):
        """Lê enquanto a tela de sensores está aberta. Durante um teste, ela mostra as leituras do teste."""
        if self.sensores or self.teste or "laudos" not in self.verificacao.prontas:
            return
        self.sensores, self.leituras, self.sensores_falhou = self.ajudante.outro(), modelo.Leituras(time.monotonic()), False
        atual = self.sensores

        def receber(evento):
            if self.sensores is atual:
                self.leituras.receber(evento, time.monotonic())
                self._atualizar_vivo()

        def terminou(*_):
            if self.sensores is atual:   # acabou sem ninguém pedir
                self.sensores, self.sensores_falhou = None, True
                self._atualizar_vivo()
        atual.rodar("sensores-ao-vivo", receber, terminou)

    def parar_sensores(self):
        if self.sensores:
            atual, self.sensores = self.sensores, None
            atual.parar()

    def ir(self, secao, peca=None):
        self.secao, self.laudo_aberto = secao, None
        if peca:
            self.escolhida[secao] = peca
        self.mostrar()
        self.rolagem.get_vadjustment().set_value(0)

    def voltar(self):
        if self.laudo_aberto:
            self.laudo_aberto, self.secao = None, self.volta_do_laudo
            self.mostrar()
        elif self.teste and self.secao == modelo.CARGAS[self.teste.acao][0]:
            self.parar_teste()
        elif self.secao != "inicio":
            self.ir("inicio")

    def abrir_laudo(self, caminho):
        # Só o relatório volta para onde foi aberto: é lá que está o resto da leitura.
        self.volta_do_laudo = "historico" if self.secao == "historico" else "laudos"
        self.secao, self.laudo_aberto = "laudos", Path(caminho)
        self.mostrar()

    # ------------------------------------------------------------ telas
    def mostrar(self):
        for nome, item in self.botoes.items():
            item.set_child(caixa(icones.icone(nome, cor="#FFB020" if nome == self.secao else "#B4AFA6"), texto(self.t(nome), wrap=False),
                                 vertical=False, espaco=12))
        self.botoes[self.secao].set_active(True)
        self._mostrar_rodape()
        self.vivo = self.campo_chave = None
        if self.secao != "sensores":
            self.parar_sensores()
            self.sensores_falhou = False
        elif not self.sensores_falhou:
            self.ler_sensores()
        foco = self.get_focus()
        refazer_foco = foco is not None and foco.is_ancestor(self.rolagem)
        if self.laudo_aberto:
            tela = self._tela_laudo(self.laudo_aberto)
        elif self.teste and self.secao == modelo.CARGAS[self.teste.acao][0]:
            tela = self._tela_teste()
        else:
            tela = {"inicio": self._tela_inicio, "historico": self._tela_historico, "inventario": self._tela_inventario, "sensores": self._tela_sensores,
                    "laudos": self._tela_laudos}.get(self.secao, self._tela_peca)()
        tela.set_margin_top(32)
        tela.set_margin_bottom(32)
        tela.set_margin_start(36)
        tela.set_margin_end(36)
        self.rolagem.set_child(tela)
        if self.secao == "historico" and self.campo_chave and not self.laudo_aberto:
            self.campo_chave.grab_focus()
        elif refazer_foco:
            tela.child_focus(Gtk.DirectionType.TAB_FORWARD)

    def _mostrar_rodape(self):
        while filho := self.rodape.get_first_child():
            self.rodape.remove(filho)
        v = self.verificacao
        chave, cor = (("rodape_espera", "#B4AFA6") if not v.pasta else
                      ("rodape_memoria", "#FFB020") if v.na_memoria else ("rodape_usb", "#6CC48A"))
        self.rodape.append(icones.icone("pendrive", 18, cor))
        self.rodape.append(texto(self.t(chave), "suave", "pequeno", max_width_chars=20))

    def _cabecalho(self, titulo, sub):
        return caixa(texto(titulo, "titulo", accessible_role=Gtk.AccessibleRole.HEADING), sub and texto(sub, "suave"), espaco=6)

    def _aviso_memoria(self):
        if not self.verificacao.na_memoria:
            return None
        return caixa(caixa(texto(self.t("memoria_titulo"), "subtitulo"), texto(self.t("memoria_texto")), espaco=4, hexpand=True),
                     botao(self.t("memoria_botao"), self.procurar_pendrive, sensitive=not self.ocupado),
                     vertical=False, espaco=16, classes=["aviso"])

    def _resultado(self, peca):
        # O resultado mais longo quebra em duas linhas: a coluna não pode empurrar o resto da linha.
        return caixa(icones.do_tom(peca.tom), texto(self.t.traduzir(peca.resultado), "resultado", peca.tom, max_width_chars=16),
                     vertical=False, espaco=8, width_request=190, valign=Gtk.Align.CENTER)

    def _linha(self, icone, nome, detalhe, resultado, acao):
        return caixa(icones.icone(icone, 24),
                     caixa(texto(nome, "forte"), detalhe and texto(detalhe, "suave", "pequeno"), hexpand=True, valign=Gtk.Align.CENTER),
                     resultado, caixa(acao, width_request=132, valign=Gtk.Align.CENTER), vertical=False, espaco=16, classes=["linha"])

    def _tela_hora(self):
        t = self.t
        tela = caixa(self._cabecalho(t("hora_titulo"), t("hora_texto")), espaco=24)
        if self.hora is None:
            tela.append(texto(t("hora_lendo")))
            return tela
        tem_bios = bool(self.hora.get("local") and self.hora.get("utc"))
        if tem_bios:
            lista = caixa(classes=["lista"])
            for leitura in ("local", "utc"):
                lista.append(caixa(caixa(texto(modelo.mostrar_hora(self.hora[leitura], t.lingua), "subtitulo"),
                                         texto(t(f"hora_{leitura}"), "suave", "pequeno"), hexpand=True),
                                   botao(t("hora_usar"), lambda h=leitura: self.acertar_hora(h), sensitive=not self.ocupado),
                                   vertical=False, espaco=16, classes=["linha"]))
            tela.append(lista)
        rotulo = t("hora_digitar" if tem_bios else "hora_sem_bios")
        campo = Gtk.Entry(placeholder_text=t("hora_formato"), width_chars=20, max_length=20, sensitive=not self.ocupado)
        campo.update_property([Gtk.AccessibleProperty.LABEL], [f"{rotulo} ({t('hora_formato')})"])

        def digitada(*_):
            self.acertar_hora(modelo.ler_hora(campo.get_text(), t.lingua))
        campo.connect("activate", digitada)
        tela.append(caixa(texto(rotulo, "forte"),
                          caixa(campo, botao(t("hora_acertar"), digitada, sensitive=not self.ocupado), vertical=False, espaco=14),
                          self.erro_hora and texto(self.erro_hora, "forte"), espaco=10))
        tela.append(botao(t("hora_pular"), self.pular_hora, sensitive=not self.ocupado))
        return tela

    def _tela_inicio(self):
        if self.conferindo_hora:
            return self._tela_hora()
        if self.retomada:
            return self._tela_retomada()
        t, v = self.t, self.verificacao
        if v.terminou:
            topo = self._cabecalho(modelo.titulo(v, t), t("verificado", equipamento=self.equipamento, segundos=self.segundos))
        else:
            topo = self._cabecalho(t("verificando"), t("etapa", n=self.etapa + 1, total=len(modelo.ETAPAS),
                                                       nome=t(f"etapa_{modelo.ETAPAS[self.etapa]}")))
            topo.append(Gtk.ProgressBar(fraction=(self.etapa + 0.5) / len(modelo.ETAPAS), margin_top=12))
        lista = caixa(classes=["lista"])
        for peca in v.em_ordem():
            lista.append(self._linha(peca.grupo, modelo.nome_na_lista(peca, t, v.pecas.values()), t.traduzir(peca.motivo), self._resultado(peca),
                                     botao(t("ver"), lambda p=peca: self.ir(p.grupo, p.id), "menor")))
        if "cpu-memoria" not in v.pecas and not self.teste:
            cpu = modelo.Peca("cpu", "cpu", "FALTA TESTAR")
            lista.append(self._linha("cpu", t("cpu"), t("cpu_motivo"), self._resultado(cpu), botao(t("testar"), lambda: self.ir("cpu"), "menor")))
        acoes = caixa(botao(t("salvar_completo"), self.salvar_completo, "principal", sensitive=not self.ocupado),
                      botao(t("verificar_de_novo"), self.verificar, sensitive=not self.ocupado), vertical=False, espaco=14)
        andamento = self.teste and caixa(texto(t("em_andamento"), "subtitulo", hexpand=True),
                                         botao(t("ver_teste"), lambda: self.ir(modelo.CARGAS[self.teste.acao][0])),
                                         vertical=False, espaco=16, classes=["aviso"])
        if self.historico and self.historico.lendo:
            andamento = caixa(texto(t("historico_espera_chave" if self.historico.pergunta else "historico_andamento"), "subtitulo", hexpand=True),
                              botao(t("ver_leitura"), lambda: self.ir("historico")), vertical=False, espaco=16, classes=["aviso"])
        return caixa(andamento, self._aviso_memoria(), topo, lista, self.recado and texto(self.recado, "forte", selectable=True), acoes,
                     texto(t("carga_aviso"), "suave", "pequeno"),
                     caixa(texto(t("hora_conferida" if HORA_CONFERIDA.exists() else "hora_nao_conferida"), "suave", "pequeno", hexpand=True),
                           botao(t("hora_conferir"), self.conferir_hora, "menor", sensitive=not self.ocupado),
                           vertical=False, espaco=16), espaco=24)

    def _tela_peca(self):
        t, v = self.t, self.verificacao
        pecas = v.do_grupo(self.secao)
        carga = next(acao for acao, (secao, _) in modelo.CARGAS.items() if secao == self.secao) if self.secao != "discos" else None
        if not pecas and self.secao in ("cpu", "fonte"):
            return caixa(self._cabecalho(t(self.secao), None), self._bloco_do_teste(carga), espaco=24)
        if not pecas:
            return caixa(self._cabecalho(t(self.secao), t("esperando")))
        peca = next((p for p in pecas if p.id == self.escolhida.get(self.secao)), min(pecas, key=lambda p: modelo.ORDEM[p.tom]))
        tela = caixa(espaco=24)
        if len(pecas) > 1:
            abas = Gtk.FlowBox(selection_mode=Gtk.SelectionMode.NONE, column_spacing=10, row_spacing=10, max_children_per_line=6)
            grupo = None
            for outra in pecas:
                aba = Gtk.ToggleButton(css_classes=["secao"], group=grupo, active=outra is peca)
                aba.set_child(caixa(icones.do_tom(outra.tom), texto(modelo.nome_na_lista(outra, t, pecas), wrap=False), vertical=False, espaco=10))
                aba.connect("toggled", lambda b, p=outra: b.get_active() and self.ir(self.secao, p.id))
                grupo = grupo or aba
                abas.append(aba)
            tela.append(abas)
        else:
            tela.append(texto(modelo.nome_na_lista(peca, t), "titulo", accessible_role=Gtk.AccessibleRole.HEADING))
        tela.append(caixa(texto(t.traduzir(peca.resultado), "grande"), peca.motivo and texto(t.traduzir(peca.motivo), "motivo"),
                          espaco=6, classes=["faixa", peca.tom]))
        if peca.outros:
            tela.append(caixa(texto(t("tambem"), "subtitulo"), *(texto(t.traduzir(m)) for m in peca.outros), espaco=6))
        tela.append(caixa(texto(t("o_que_fazer"), "subtitulo"), texto(modelo.o_que_fazer(peca, t)), espaco=8))
        observacao = peca.medidas.get("Observação")
        if observacao:
            tela.append(texto(f"{t.traduzir('Observação')}: {t.traduzir(observacao)}"))
        medidas = [(n, valor) for n, valor in peca.medidas.items() if n != "Observação"]
        if medidas:
            tela.append(self._medidas(medidas))
        if carga and all(p.tom != "ausente" for p in pecas):
            tela.append(self._bloco_do_teste(carga))
        laudo = v.laudos.get(peca.id if peca.id in modelo.CARGAS else self.secao)
        tela.append(caixa(laudo and botao(t("abrir_laudo"), lambda: self.abrir_laudo(laudo), "principal"),
                          botao(t("voltar_inicio"), lambda: self.ir("inicio")), vertical=False, espaco=14))
        if peca.id in modelo.CARGAS:
            tela.append(texto(t(f"nota_{peca.id}"), "suave", "pequeno"))
        elif self.secao != "video" or peca.tom == "bom":   # a nota do vídeo só vale para um vídeo que funcionou
            tela.append(texto(t({"discos": "nota_disco"}.get(self.secao, f"nota_{self.secao}")), "suave", "pequeno"))
        return tela

    def _bloco_do_teste(self, acao):
        t = self.t
        minutos = Gtk.SpinButton.new_with_range(1, 240, 1)
        minutos.set_value(self.minutos[acao])
        minutos.update_property([Gtk.AccessibleProperty.LABEL], [t("minutos")])
        minutos.connect("value-changed", lambda campo: self.minutos.update({acao: campo.get_value_as_int()}))

        def comecar():
            minutos.update()   # o número digitado só vale depois disto
            self.comecar_teste(acao)
        return caixa(texto(t(f"nome_{acao}") if f"nome_{acao}" in t.tabela else t("testar_carga"), "subtitulo"), texto(t(f"teste_{acao}")),
                     self.verificacao.na_memoria and texto(t("teste_sem_pendrive"), "atencao", "forte"),
                     caixa(texto(t("minutos"), wrap=False), minutos,
                           botao(t("comecar"), comecar, *(() if self.verificacao.do_grupo(self.secao) else ("principal",)),
                                 sensitive=not self.ocupado), vertical=False, espaco=14, margin_top=4),
                     self.ocupado and texto(t("teste_espera"), "suave", "pequeno"), espaco=10)

    def _tela_teste(self):
        t, teste = self.t, self.teste
        relogio, faltam = texto("", "relogio"), texto("", "motivo")
        barra, leituras = Gtk.ProgressBar(), caixa(espaco=24)
        self.vivo = {"relogio": relogio, "faltam": faltam, "barra": barra, "leituras": leituras, "vista": None}
        tela = caixa(self._cabecalho(t(f"testando_{teste.acao}"), t(f"teste_{teste.acao}")),
                     caixa(relogio, faltam, barra, espaco=8, classes=["faixa"]),
                     caixa(botao(t("parar"), self.parar_teste, "principal", sensitive=not teste.parando),
                           texto(t("parar_dica"), "suave", "pequeno", hexpand=True, valign=Gtk.Align.CENTER), vertical=False, espaco=16),
                     leituras, espaco=24)
        self._atualizar_vivo()
        return tela

    # ------------------------------------------------------------ telas do histórico de uso
    def _tela_historico(self):
        if not self.historico:
            return self._historico_inicio()
        return self._historico_lendo() if self.historico.lendo else self._historico_fim()

    def _etapas_do_historico(self, etapas):
        """As quatro etapas, com o que aconteceu em cada uma."""
        t, lista = self.t, caixa(espaco=18, valign=Gtk.Align.START)
        for numero, nome in enumerate(modelo.Historico.ETAPAS, 1):
            situacao, motivo = etapas.get(nome, ("espera", ""))
            if nome == "abrir" and self.historico and self.historico.pergunta:
                motivo = t("uso_aguardando")
            tom = {"feito": "bom", "falhou": "ruim", "pulado": "neutro"}.get(situacao)
            marca = icones.do_tom(tom, 28) if tom else texto(str(numero), "numero", "atencao" if situacao == "fazendo" else "suave",
                                                             xalign=0.5, wrap=False, width_request=28, height_request=28)
            marca.set_valign(Gtk.Align.START)
            detalhe = motivo or t(f"uso_{nome}_{'feito' if situacao == 'feito' else 'sobre'}")
            lista.append(caixa(marca, caixa(texto(t(f"uso_{nome}"), "forte", *(() if situacao != "espera" else ("suave",)), max_width_chars=30),
                                            texto(detalhe, "suave", "pequeno", max_width_chars=34), hexpand=True), vertical=False, espaco=14))
        return lista

    def _faixa_do_bloqueio(self):
        t, nomes = self.t, self.historico.bloqueados if self.historico else []
        if not nomes:
            return None
        chave = "uso_bloqueado" if len(nomes) == 1 else "uso_bloqueados"
        return caixa(icones.icone("cadeado", 28, icones.CORES["bom"]),
                     caixa(texto(t(chave, nomes=", ".join(nomes)), "forte"), texto(t("uso_bloqueado_ate"), "suave", "pequeno"), espaco=4),
                     vertical=False, espaco=16, classes=["faixa"])

    def _historico_inicio(self):
        t = self.t
        return caixa(self._aviso_memoria(), self._cabecalho(t("historico"), t("historico_texto")), self._etapas_do_historico({}),
                     texto(t("historico_autorizacao")),
                     botao(t("historico_comecar"), self.ler_historico, "principal", sensitive=not self.ocupado),
                     self.ocupado and texto(t("historico_espera"), "suave", "pequeno"), texto(t("historico_nota"), "suave", "pequeno"), espaco=24)

    def _historico_lendo(self):
        t, h = self.t, self.historico
        if h.pergunta:
            topo, esquerda = self._cabecalho(t("chave_titulo"), t("chave_texto", particao=h.pergunta["particao"])), self._pedido_da_chave()
        else:
            topo = self._cabecalho(t("historico_lendo"), t("parando_leitura") if h.parando else
                                   t("historico_lendo_particao", particao=h.particao) if h.particao else None)
            esquerda = None
        etapas = self._etapas_do_historico(h.etapas)
        if esquerda:
            etapas = caixa(esquerda, etapas, vertical=False, espaco=40)
        parar = botao(t("parar_leitura"), self.parar_historico, sensitive=not h.parando)
        return caixa(topo, self._faixa_do_bloqueio(), etapas, parar, espaco=24)

    def _pedido_da_chave(self):
        t = self.t
        campo = self.campo_chave = Gtk.PasswordEntry(show_peek_icon=True, hexpand=True, placeholder_text=t("chave_dica"), css_classes=["mono"])
        campo.update_property([Gtk.AccessibleProperty.LABEL], [t("chave_nome")])
        campo.connect("activate", lambda _: self.abrir_com_chave(campo))
        recusada = self.historico.pergunta.get("motivo") or self.erro_chave
        self.aviso_chave = texto(recusada, "atencao", "forte", visible=bool(recusada), max_width_chars=40)
        return caixa(texto(t("chave_nome"), "forte"), campo, self.aviso_chave, texto(t("chave_uso"), "suave", "pequeno", max_width_chars=44),
                     caixa(botao(t("chave_abrir"), lambda: self.abrir_com_chave(campo), "principal"),
                           botao(t("chave_pular"), lambda: self._responder_chave("pular")), vertical=False, espaco=14), espaco=12)

    def _historico_fim(self):
        t, h = self.t, self.historico
        if h.estado == "interrompido":
            topo = self._cabecalho(t("historico_parado"), t("historico_parado_parte" if h.leituras else "historico_parado_texto"))
        elif h.leituras:
            topo = self._cabecalho(t("historico_lido"), t("historico_salvo"))
        else:
            sem_disco = not [d for d in h.discos.values() if d["situacao"] != "usb"]
            topo = self._cabecalho(t("historico_nada"), h.motivo or t("historico_sem_disco" if sem_disco else "historico_nada_texto"))
        tela = caixa(self._aviso_memoria(), topo, espaco=24)
        for particao, motivo in h.falhas.items() if h.leituras else ():
            tela.append(caixa(icones.do_tom("ruim"), texto(f"{particao}: {motivo}", "forte", hexpand=True), vertical=False, espaco=10))
        for leitura in h.leituras:
            tela.append(self._leitura(leitura))
        if h.discos:
            lista = caixa(classes=["lista"])
            for nome, disco in h.discos.items():
                lista.append(self._disco_do_historico(nome, disco))
            tela.append(caixa(texto(t("historico_discos"), "subtitulo"), lista, espaco=8))
        faixa = self._faixa_do_bloqueio()
        if faixa:
            tela.append(faixa)
        tela.append(botao(t("historico_de_novo"), self.ler_historico, sensitive=not self.ocupado))
        return tela

    def _leitura(self, leitura):
        t, pasta = self.t, Path(leitura["pasta"])
        relatorio = pasta / "relatorio.txt"
        try:
            pares, avisos, integridade = modelo.ler_relatorio(relatorio.read_text(encoding="utf-8", errors="replace"))
        except OSError:
            pares, avisos, integridade = [], [t("historico_sem_relatorio")], []
        linhas = caixa(classes=["lista"])
        for nome, valor in pares:
            linhas.append(caixa(texto(nome, "suave", max_width_chars=28, width_request=250, valign=Gtk.Align.START),
                                texto(valor, "forte", hexpand=True), vertical=False, espaco=16, classes=["linha"]))
        return caixa(texto(t("historico_windows", particao=leitura["particao"]), "subtitulo"), pares and linhas,
                     *(caixa(icones.do_tom("atencao"), texto(aviso, hexpand=True), vertical=False, espaco=10) for aviso in avisos),
                     *(texto(linha, "suave", "pequeno") for linha in integridade),
                     caixa(leitura["relatorio"] == "sim" and botao(t("historico_relatorio"), lambda: self.abrir_laudo(relatorio), "principal"),
                           botao(t("abrir_pasta"), lambda: self.abrir_fora("exo-open", str(pasta))), vertical=False, espaco=14, margin_top=6),
                     espaco=10)

    def _disco_do_historico(self, nome, disco):
        """Um disco e o que aconteceu com cada partição: sem leitura, o motivo fica sempre à vista."""
        t, h = self.t, self.historico
        lidas = {leitura["particao"] for leitura in h.leituras}
        linhas = [texto(f"{nome}: {disco['nome'].strip()}", "forte")]
        if disco["situacao"] == "usb":
            linhas.append(texto(t("disco_usb"), "suave", "pequeno"))
        elif disco["situacao"] == "falhou":
            linhas.append(texto(disco["motivo"], "ruim"))
        elif disco["situacao"] == "bloqueado" and not h.particoes(nome):
            linhas.append(texto(t("disco_sem_particao"), "suave", "pequeno"))
        for particao, sistema in h.particoes(nome) if disco["situacao"] == "bloqueado" else ():
            if particao in lidas:
                motivo = t("particao_lida")
            elif sistema in ("ntfs", "BitLocker"):
                motivo = h.motivos.get(particao) or t("particao_nao_lida")
            else:
                motivo = t("particao_desconhecida") if sistema == "-" else t("particao_outra", sistema=sistema)
            linhas.append(texto(f"{particao}: {motivo}", "suave", "pequeno"))
        return caixa(*linhas, espaco=4, classes=["linha"])

    def _tela_sensores(self):
        t = self.t
        leituras = caixa(espaco=24)
        self.vivo = {"leituras": leituras, "vista": None}
        tela = caixa(self._cabecalho(t("sensores"), t("sensores_texto")), leituras, texto(t("nota_sensores"), "suave", "pequeno"), espaco=24)
        self._atualizar_vivo()
        return tela

    def _atualizar_vivo(self):
        """Troca só o que muda a cada segundo. Refazer a tela inteira tiraria o foco do botão de parar."""
        if not self.vivo:
            return
        t, vivo, teste, agora = self.t, self.vivo, self.teste, time.monotonic()
        if "relogio" in vivo:
            falta = teste.restante(agora)
            terminando = f"terminando_{teste.acao}" if f"terminando_{teste.acao}" in t.tabela else "terminando"
            vivo["relogio"].set_label(f"{falta // 60:02d}:{falta % 60:02d}")
            vivo["faltam"].set_label(t("parando") if teste.parando else t(terminando) if not falta else
                                     t("faltam", falta=modelo.duracao(falta), total=modelo.duracao(teste.total)))
            vivo["barra"].set_fraction(min(1, teste.decorrido(agora) / teste.total))
        leituras = teste or self.leituras
        ultima = leituras.ultima if leituras else None
        if ultima and vivo["vista"] is ultima:
            return
        vivo["vista"] = ultima
        while filho := vivo["leituras"].get_first_child():
            vivo["leituras"].remove(filho)
        if not ultima:
            vivo["leituras"].append(texto(t("sensores_falhou" if self.sensores_falhou and not teste else "sensores_lendo"), "suave"))
            return
        campos = LEITURAS[teste.acao] if "relogio" in vivo else LEITURAS["fonte"]
        maxima = "temp_maxima" if teste else "temp_maxima_sensores"
        valores = [(t("temp_cpu"), self._valor(ultima, "cpu", " °C")),
                   (t(maxima), t("nao_informada") if leituras.maxima is None else f"{leituras.maxima} °C"),
                   (t("temp_limite"), self._valor(ultima, "limite", " °C")), (t("temp_gpu"), self._valor(ultima, "gpu", " °C")),
                   *((t(campo), self._valor(ultima, campo, unidade)) for campo, unidade in campos)]
        vivo["leituras"].append(self._medidas(valores, selecionavel=False))
        if len(leituras.pontos) > 1:
            limite = modelo.numero(ultima, "limite")
            decorrido = agora - leituras.comeco
            desenho = icones.grafico(leituras.pontos, limite, teste.total if teste else decorrido,
                                     (limite and t("grafico_limite", limite=round(limite)), t("grafico_comeco"),
                                      modelo.duracao(teste.total if teste else decorrido)))
            if desenho:
                vivo["leituras"].append(caixa(texto(t("grafico"), "forte"), desenho, espaco=10))

    def _valor(self, evento, campo, unidade):
        """Sem número, diz que o equipamento não informa. Nunca mostra zero no lugar."""
        valor = evento.get(campo)
        return self.t.numero(valor) + unidade if valor else self.t("nao_informada")

    def _tela_retomada(self):
        t, r = self.t, self.retomada
        teste = t(f"nome_{r['acao']}") if f"nome_{r['acao']}" in t.tabela else t(modelo.CARGAS[r["acao"]][0])
        valores = [(t(campo), self._valor(r, campo, " V")) for campo in ("v12", "v5", "v33")]
        valores += [(t("temp_cpu"), self._valor(r, "cpu", " °C")), (t("temp_limite"), self._valor(r, "limite", " °C")),
                    (t("temp_gpu"), self._valor(r, "gpu", " °C"))]
        laudo = r.get("laudo")
        return caixa(self._cabecalho(t("retomada_titulo"), t("retomada_texto", teste=teste, decorrido=modelo.duracao(int(r["decorrido"])),
                                                             total=modelo.duracao(int(r["minutos"]) * 60))),
                     r["mesmo"] != "sim" and texto(t("retomada_outro", equipamento=r.get("equipamento") or t("equipamento")), "atencao", "forte"),
                     caixa(texto(t("retomada_valores"), "subtitulo"), self._medidas(valores), espaco=8),
                     caixa(texto(t("retomada_indica"), "subtitulo"), texto(t(modelo.indicio(r))), espaco=8),
                     caixa(botao(t("retomada_continuar"), self.sair_da_retomada, "principal"),
                           laudo and botao(t("abrir_laudo"), lambda: self.abrir_laudo(laudo)), vertical=False, espaco=14), espaco=24)

    def _medidas(self, medidas, selecionavel=True):
        grade = Gtk.Grid(column_spacing=40, column_homogeneous=True, css_classes=["lista"])
        for posicao, (nome, valor) in enumerate(medidas):
            celula = caixa(texto(self.t.traduzir(nome), "suave", hexpand=True, max_width_chars=22),
                           texto(self.t.traduzir(valor), "forte", xalign=1, selectable=selecionavel, max_width_chars=26, justify=Gtk.Justification.RIGHT),
                           vertical=False, espaco=16, classes=["linha"])
            grade.attach(celula, posicao % 2, posicao // 2, 1, 1)
        return grade

    def _bloco_de_texto(self, conteudo):
        area = Gtk.TextView(editable=False, monospace=True, wrap_mode=Gtk.WrapMode.WORD_CHAR, css_classes=["mono"], accepts_tab=False)
        area.get_buffer().set_text(conteudo)
        return area

    def _tela_inventario(self):
        linhas = self.verificacao.inventario
        pronto = "inventario" in self.verificacao.prontas
        return caixa(self._cabecalho(self.t("inventario"), self.equipamento if pronto else self.t("esperando")),
                     pronto and self._bloco_de_texto("\n".join(linhas).strip()), espaco=24)

    def _tela_laudos(self):
        t, v = self.t, self.verificacao
        tela = caixa(self._aviso_memoria(), self._cabecalho(t("laudos_titulo"), v.pasta and t("laudos_onde", pasta=v.pasta)), espaco=24)
        laudos = modelo.listar_laudos(v.pasta) if v.pasta else []
        lista = caixa(classes=["lista"])
        for laudo in laudos:
            chave = f"tipo_{laudo.tipo}" if f"tipo_{laudo.tipo}" in t.tabela else "tipo_outro"
            quando = datetime.fromtimestamp(laudo.quando).strftime("%d/%m/%Y %H:%M" if t.lingua == "pt" else "%Y-%m-%d %H:%M")
            abrir = ((lambda c=laudo.caminho: self.abrir_fora("exo-open", str(c))) if laudo.caminho.is_dir()
                     else (lambda c=laudo.caminho: self.abrir_laudo(c)))
            lista.append(self._linha("laudos", t(chave), f"{quando}  {laudo.caminho.name}", None, botao(t("abrir"), abrir, "menor")))
        tela.append(lista if laudos else texto(t("laudos_vazio")))
        if v.pasta:
            tela.append(botao(t("abrir_pasta"), lambda: self.abrir_fora("exo-open", v.pasta)))
        if self.recado:
            tela.append(texto(self.recado, "forte"))
        return tela

    def _tela_laudo(self, caminho):
        try:
            with open(caminho, encoding="utf-8-sig", errors="replace") as arquivo:
                conteudo = arquivo.read(MAIOR_LAUDO)
        except OSError as erro:
            conteudo = self.t("laudos_ilegivel", erro=erro.strerror)
        # O TextView para no primeiro caractere nulo, que aparece em arquivo cortado por desligamento.
        return caixa(self._cabecalho(caminho.name, None), botao(self.t("voltar"), self.voltar),
                     self._bloco_de_texto(conteudo.replace("\0", "")), espaco=24)


class Aplicativo(Gtk.Application):
    def __init__(self, ajudante=None, ambiente=None, ao_aparecer=None):
        super().__init__(application_id="com.benchboot.BBDiag", flags=Gio.ApplicationFlags.DEFAULT_FLAGS)
        self.ajudante, self.ao_aparecer = ajudante or Ajudante(GLib.idle_add), ao_aparecer
        self.textos = Textos(idioma(os.environ if ambiente is None else ambiente))

    def do_activate(self):   # pylint: disable=arguments-differ
        if janela := self.get_active_window():
            janela.present()
            return
        estilo = Gtk.CssProvider()
        estilo.load_from_path(str(Path(__file__).with_name("estilo.css")))
        Gtk.StyleContext.add_provider_for_display(Gdk.Display.get_default(), estilo, Gtk.STYLE_PROVIDER_PRIORITY_APPLICATION)
        Gtk.Window.set_default_icon_name("bb-diag")
        # Sem isto, o primeiro valor da tela nova aparece selecionado quando recebe o foco.
        Gtk.Settings.get_default().set_property("gtk-label-select-on-focus", False)
        janela = Janela(self, self.ajudante, self.textos)
        if self.ao_aparecer:
            quadros = []

            def quadro(*_):
                """O segundo quadro só vem depois de o primeiro ter sido desenhado."""
                quadros.append(1)
                if len(quadros) < 2:
                    janela.queue_draw()
                    return GLib.SOURCE_CONTINUE
                self.ao_aparecer()
                return GLib.SOURCE_REMOVE
            janela.add_tick_callback(quadro)
        janela.maximize()
        janela.present()
