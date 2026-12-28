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

SECOES = ("inicio", "discos", "bateria", "video", "inventario", "laudos")
MENU_DE_TERMINAL = ("xfce4-terminal", "--maximize", "--title", "BB Diag", "-x", "/usr/local/bin/bb-diag")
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
        self.ocupado, self.recado, self.segundos = False, "", 0
        self.rolagem = Gtk.ScrolledWindow(hscrollbar_policy=Gtk.PolicyType.NEVER, hexpand=True, vexpand=True)
        self.set_child(caixa(self._lateral(), self.rolagem, vertical=False))
        self._atalhos()
        self.connect("close-request", self._fechar)
        self.conferindo_hora, self.hora, self.erro_hora = False, None, ""
        if HORA_CONFERIDA.exists():
            self.verificar()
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
            ligar(f"<Alt>{numero}", lambda n=nome: self.ir(n) or self.botoes[n].grab_focus())
        ligar("F5", self.verificar)
        ligar("Escape", self.voltar)
        self.add_controller(teclas)

    def _fechar(self, *_):
        self.ajudante.parar()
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
        self.verificar()

    def pular_hora(self):
        self.conferindo_hora = False
        if self.verificacao.terminou:
            self.mostrar()
        else:
            self.verificar()

    def verificar(self):
        if self.ocupado or self.conferindo_hora:
            return
        self.verificacao, self.recado, self.laudo_aberto = modelo.Verificacao(), "", None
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

    def testar_carga(self):
        self.abrir_fora(*MENU_DE_TERMINAL)

    def ir(self, secao, peca=None):
        self.secao, self.laudo_aberto = secao, None
        if peca:
            self.escolhida[secao] = peca
        self.mostrar()
        self.rolagem.get_vadjustment().set_value(0)

    def voltar(self):
        if self.laudo_aberto:
            self.laudo_aberto = None
            self.mostrar()
        elif self.secao != "inicio":
            self.ir("inicio")

    def abrir_laudo(self, caminho):
        self.secao, self.laudo_aberto = "laudos", Path(caminho)
        self.mostrar()

    # ------------------------------------------------------------ telas
    def mostrar(self):
        for nome, item in self.botoes.items():
            item.set_child(caixa(icones.icone(nome, cor="#FFB020" if nome == self.secao else "#B4AFA6"), texto(self.t(nome), wrap=False),
                                 vertical=False, espaco=12))
        self.botoes[self.secao].set_active(True)
        self._mostrar_rodape()
        foco = self.get_focus()
        refazer_foco = foco is not None and foco.is_ancestor(self.rolagem)
        if self.laudo_aberto:
            tela = self._tela_laudo(self.laudo_aberto)
        else:
            tela = {"inicio": self._tela_inicio, "inventario": self._tela_inventario,
                    "laudos": self._tela_laudos}.get(self.secao, self._tela_peca)()
        tela.set_margin_top(32)
        tela.set_margin_bottom(32)
        tela.set_margin_start(36)
        tela.set_margin_end(36)
        self.rolagem.set_child(tela)
        if refazer_foco:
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
        cpu = modelo.Peca("cpu", "cpu", "FALTA TESTAR")
        lista.append(self._linha("cpu", t("cpu"), t("cpu_motivo"), self._resultado(cpu),
                                 botao(t("testar"), self.testar_carga, "menor", sensitive=not self.ocupado)))
        acoes = caixa(botao(t("salvar_completo"), self.salvar_completo, "principal", sensitive=not self.ocupado),
                      botao(t("testar_carga"), self.testar_carga, sensitive=not self.ocupado),
                      botao(t("verificar_de_novo"), self.verificar, sensitive=not self.ocupado), vertical=False, espaco=14)
        return caixa(self._aviso_memoria(), topo, lista, self.recado and texto(self.recado, "forte", selectable=True), acoes,
                     texto(t("carga_aviso"), "suave", "pequeno"),
                     caixa(texto(t("hora_conferida" if HORA_CONFERIDA.exists() else "hora_nao_conferida"), "suave", "pequeno", hexpand=True),
                           botao(t("hora_conferir"), self.conferir_hora, "menor", sensitive=not self.ocupado),
                           vertical=False, espaco=16), espaco=24)

    def _tela_peca(self):
        t, v = self.t, self.verificacao
        pecas = v.do_grupo(self.secao)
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
        laudo = v.laudos.get(self.secao)
        tela.append(caixa(laudo and botao(t("abrir_laudo"), lambda: self.abrir_laudo(laudo), "principal"),
                          botao(t("voltar_inicio"), lambda: self.ir("inicio")), vertical=False, espaco=14))
        if self.secao != "video" or peca.tom == "bom":   # a nota do vídeo só vale para um vídeo que funcionou
            tela.append(texto(t({"discos": "nota_disco"}.get(self.secao, f"nota_{self.secao}")), "suave", "pequeno"))
        return tela

    def _medidas(self, medidas):
        grade = Gtk.Grid(column_spacing=40, column_homogeneous=True, css_classes=["lista"])
        for posicao, (nome, valor) in enumerate(medidas):
            celula = caixa(texto(self.t.traduzir(nome), "suave", hexpand=True, max_width_chars=22),
                           texto(self.t.traduzir(valor), "forte", xalign=1, selectable=True, max_width_chars=26, justify=Gtk.Justification.RIGHT),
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
            with open(caminho, encoding="utf-8", errors="replace") as arquivo:
                conteudo = arquivo.read(MAIOR_LAUDO)
        except OSError as erro:
            conteudo = self.t("laudos_ilegivel", erro=erro.strerror)
        # O TextView para no primeiro caractere nulo, que aparece em arquivo cortado por desligamento.
        return caixa(self._cabecalho(caminho.name, None), botao(self.t("voltar"), self.voltar),
                     self._bloco_de_texto(conteudo.replace("\0", "")), espaco=24)


class Aplicativo(Gtk.Application):
    def __init__(self, ajudante=None, ambiente=None):
        super().__init__(application_id="com.benchboot.BBDiag", flags=Gio.ApplicationFlags.DEFAULT_FLAGS)
        self.ajudante = ajudante or Ajudante(GLib.idle_add)
        self.textos = Textos(idioma(os.environ if ambiente is None else ambiente))

    def do_activate(self):   # pylint: disable=arguments-differ
        if janela := self.get_active_window():
            janela.present()
            return
        estilo = Gtk.CssProvider()
        estilo.load_from_path(str(Path(__file__).with_name("estilo.css")))
        Gtk.StyleContext.add_provider_for_display(Gdk.Display.get_default(), estilo, Gtk.STYLE_PROVIDER_PRIORITY_APPLICATION)
        Gtk.Window.set_default_icon_name("bb-diag")
        janela = Janela(self, self.ajudante, self.textos)
        janela.maximize()
        janela.present()
