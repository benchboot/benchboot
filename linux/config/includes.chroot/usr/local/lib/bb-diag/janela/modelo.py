"""Estado da verificação, montado a partir dos eventos do acao.py. Não usa GTK nem lê o equipamento."""
import re
from dataclasses import dataclass, field
from datetime import datetime
from pathlib import Path

ETAPAS = ("laudos", "discos", "bateria", "video", "inventario")
# Testes que exigem o equipamento. ação: (seção da janela, minutos sugeridos). A peça tem o nome da ação.
CARGAS = {"cpu-memoria": ("cpu", 10), "video-carga": ("video", 10), "fonte": ("fonte", 15), "bateria-descarga": ("bateria", 30)}
ESPERA_DA_DESCARGA = 15   # segundos que o teste dá para o técnico desconectar o carregador
PONTOS_DO_GRAFICO = 300
SEM_AVALIACAO = "NÃO FOI POSSÍVEL AVALIAR"
# Resultado fora desta tabela é "neutro": nunca aparece como bom.
TONS = {
    "TROCAR": "ruim", "COM FALHA": "ruim", "COM ERROS": "ruim",
    "ATENÇÃO": "atencao", "DESGASTADA": "atencao",
    "BOM": "bom", "BOA": "bom", "FUNCIONANDO": "bom", "SEM ERROS": "bom", "SEM QUEDA": "bom",
    "SEM DESLIGAMENTO": "bom",
}
ORDEM = {"ruim": 0, "atencao": 1, "neutro": 2, "bom": 3, "ausente": 4}
CORES_ANSI = re.compile(r"\x1b\[[0-9;]*m")


FORMATO_DA_HORA = {"pt": "%d/%m/%Y %H:%M", "en": "%Y-%m-%d %H:%M"}


def ler_hora(digitado, lingua):
    """O que o técnico digitou, no formato que o acao.py aceita, ou None se a data não existe."""
    try:
        return datetime.strptime(" ".join(digitado.split()), FORMATO_DA_HORA[lingua]).strftime("%Y-%m-%d %H:%M")
    except ValueError:
        return None


def mostrar_hora(da_bios, lingua):
    return datetime.strptime(da_bios, FORMATO_DA_HORA["pt"]).strftime(FORMATO_DA_HORA[lingua])


@dataclass
class Peca:
    id: str
    grupo: str
    resultado: str
    motivo: str = ""
    outros: list = field(default_factory=list)
    medidas: dict = field(default_factory=dict)
    usb: bool = False

    @property
    def tom(self):
        return "ausente" if self.resultado == "AUSENTE" else TONS.get(self.resultado, "neutro")


def grupo_da_peca(peca):
    if peca in CARGAS:
        return CARGAS[peca][0]
    if peca.startswith("/dev/") or peca == "discos":
        return "discos"
    return "bateria" if peca.startswith("bateria") else "video"


class Verificacao:
    def __init__(self, anterior=None):
        """Verificar de novo não apaga o resultado dos testes com carga, que demoram e já terminaram."""
        self.pecas = {n: p for n, p in anterior.pecas.items() if n in CARGAS} if anterior else {}
        self.laudos = {n: a for n, a in anterior.laudos.items() if n in CARGAS} if anterior else {}
        self.pasta = None
        self.na_memoria = False
        self.inventario = []
        self.prontas = set()

    def receber(self, etapa, evento):
        tipo = evento.get("evento")
        if tipo == "pasta":
            self.pasta, self.na_memoria = evento["caminho"], evento["na_memoria"] == "sim"
        elif tipo == "laudo":
            self.laudos[etapa] = evento["arquivo"]
        elif tipo == "texto" and etapa == "inventario":
            self.inventario.append(CORES_ANSI.sub("", evento["linha"]))
        elif tipo == "veredito":
            peca = evento["peca"]
            if etapa in CARGAS and peca != etapa:
                return   # o teste com carga também lê a placa de vídeo, que já tem o próprio resultado
            self.pecas[peca] = Peca(peca, grupo_da_peca(peca), evento["resultado"], evento.get("motivo", ""),
                                    [m for m in evento.get("outros", "").split("\n") if m],
                                    usb=evento.get("local") == "usb")
        elif tipo == "medida" and evento.get("peca") in self.pecas and evento.get("valor"):
            self.pecas[evento["peca"]].medidas[evento["nome"]] = evento["valor"]

    def terminar(self, etapa, estado, motivo):
        """Fim de uma etapa. Peça sem veredito aparece como não avaliada, em vez de sumir."""
        self.prontas.add(etapa)
        if etapa in ("discos", "bateria", "video") and not [p for p in self.do_grupo(etapa) if p.id not in CARGAS]:
            self.pecas[etapa] = Peca(etapa, etapa, SEM_AVALIACAO, motivo if estado != "concluido" else "")

    def esquecer(self, acao):
        self.pecas.pop(acao, None)
        self.laudos.pop(acao, None)

    def terminar_teste(self, teste, estado, motivo, agora):
        """Fim de um teste com carga. Sem veredito, o teste não chegou ao fim e não aprova a peça."""
        if teste.acao in self.pecas:
            return
        if teste.erros:
            resultado, motivo = "COM ERROS", "A verificação encontrou erros durante a carga"
        elif estado == "interrompido":
            resultado, motivo = "NÃO TERMINADO", f"Teste parado aos {duracao(teste.decorrido(agora))}"
        else:
            resultado = SEM_AVALIACAO
        peca = Peca(teste.acao, grupo_da_peca(teste.acao), resultado, motivo)
        if teste.maxima is not None:
            peca.medidas["Temperatura máxima da CPU"] = f"{teste.maxima} °C"
        self.pecas[teste.acao] = peca

    def retomar(self, evento):
        """O equipamento desligou no meio de um teste. Só conta para este equipamento."""
        acao = evento["acao"]
        if evento["mesmo"] != "sim":
            return
        self.pecas[acao] = Peca(acao, grupo_da_peca(acao), "ATENÇÃO", "O equipamento desligou durante o teste")
        if evento.get("laudo"):
            self.laudos[acao] = evento["laudo"]

    @property
    def terminou(self):
        return self.prontas.issuperset(ETAPAS)

    def do_grupo(self, grupo):
        return [p for p in self.pecas.values() if p.grupo == grupo]

    def em_ordem(self):
        """As peças, da mais grave para a que está boa."""
        return sorted(self.pecas.values(), key=lambda p: ORDEM[p.tom])


def numero(evento, campo):
    """Número de uma amostra, ou None quando o equipamento não informa."""
    try:
        return float(evento.get(campo) or "")
    except ValueError:
        return None


def duracao(segundos):
    minutos, resto = divmod(int(segundos), 60)
    return " ".join(p for p in (minutos and f"{minutos} min", (resto or not minutos) and f"{resto} s") if p)


class Leituras:
    """Amostras de temperatura e tensão, na ordem em que chegam."""

    def __init__(self, comeco):
        self.comeco, self.pontos, self.ultima, self.maxima = comeco, [], {}, None

    def receber(self, evento, agora):
        if evento.get("evento") != "amostra":
            return
        self.ultima = evento
        cpu = numero(evento, "cpu")
        if cpu is not None:
            self.maxima = max(round(cpu), self.maxima or 0)
            self.pontos.append((agora - self.comeco, cpu))
        if len(self.pontos) > 2 * PONTOS_DO_GRAFICO:
            # Junta de dois em dois e fica com o mais quente: o gráfico não esconde um pico.
            self.pontos = [max(self.pontos[i:i + 2], key=lambda ponto: ponto[1]) for i in range(0, len(self.pontos), 2)]


class Teste(Leituras):
    def __init__(self, acao, minutos, comeco):
        super().__init__(comeco)
        self.acao, self.minutos, self.parando = acao, minutos, False

    @property
    def total(self):
        return self.minutos * 60 + (ESPERA_DA_DESCARGA if self.acao == "bateria-descarga" else 0)

    def decorrido(self, agora):
        return max(0, agora - self.comeco)

    def restante(self, agora):
        return max(0, round(self.total - self.decorrido(agora)))

    @property
    def erros(self):
        return sum(numero(self.ultima, campo) or 0 for campo in ("erros_cpu", "erros_memoria"))


class Historico:
    """Andamento e resultado de uma leitura do Histórico de Uso."""
    ETAPAS = ("bloquear", "abrir", "copiar", "relatorio")

    def __init__(self):
        self.discos, self.leituras, self.motivos = {}, [], {}
        self.particao, self.pergunta, self.parando = None, None, False
        self.estado, self.motivo = None, ""
        self._recomecar("bloquear")

    def _recomecar(self, primeira):
        posicao = self.ETAPAS.index(primeira)
        anteriores = {nome: self.etapas[nome] for nome in self.ETAPAS[:posicao]}
        self.etapas = {**anteriores, **{nome: ("espera", "") for nome in self.ETAPAS[posicao:]}}

    def receber(self, evento):
        """Devolve True quando a tela muda."""
        tipo = evento.get("evento")
        if tipo == "uso-disco":
            self.discos[evento["disco"]] = evento
            if evento["situacao"] == "usb":
                return True
            self._recomecar("bloquear")
            situacao = {"bloqueando": "fazendo", "bloqueado": "feito"}.get(evento["situacao"], "falhou")
            self.etapas["bloquear"] = (situacao, evento.get("motivo", ""))
        elif tipo == "uso-etapa":
            self.pergunta = None
            if evento["particao"] != self.particao:
                self.particao = evento["particao"]
                self._recomecar("abrir")
            self.etapas[evento["etapa"]] = (evento["situacao"], evento["motivo"])
            if evento["situacao"] in ("falhou", "pulado"):
                self.motivos[self.particao] = evento["motivo"]
        elif tipo == "uso-chave":
            self.pergunta = evento
        elif tipo == "uso-leitura":
            self.leituras.append(evento)
        else:
            return False
        return True

    def terminar(self, estado, motivo):
        self.estado, self.motivo, self.pergunta = estado, motivo, None

    @property
    def lendo(self):
        return self.estado is None

    @property
    def bloqueados(self):
        return [nome for nome, disco in self.discos.items() if disco["situacao"] == "bloqueado"]

    def particoes(self, disco):
        """(nome, sistema de arquivos) do que foi achado no disco. O sistema "-" é um que o Linux não reconhece."""
        linhas = self.discos[disco].get("sistemas", "").splitlines()
        return [tuple(linha.split(" ", 1)) for linha in linhas if " " in linha]


def chave_bitlocker(digitado):
    """(chave no formato do acao.py, None) ou (None, (texto do erro, valores)).

    Cada grupo da chave de recuperação é múltiplo de 11, então um dígito errado aparece antes da tentativa."""
    numeros = re.sub(r"[\s-]", "", digitado)
    if not re.fullmatch("[0-9]*", numeros):
        return None, ("chave_letras", {})
    if len(numeros) != 48:
        return None, ("chave_tamanho", {"n": len(numeros)})
    grupos = [numeros[i:i + 6] for i in range(0, 48, 6)]
    for ordem, grupo in enumerate(grupos, 1):
        if int(grupo) % 11 or int(grupo) // 11 > 0xFFFF:
            return None, ("chave_grupo", {"n": ordem})
    return "-".join(grupos), None


def ler_relatorio(texto):
    """O que a tela mostra do relatório do Histórico de Uso: (resumo em pares, avisos, integridade)."""
    partes = {}
    for bloco in texto.lstrip("\ufeff").split("\n\n"):
        titulo_do_bloco, *linhas = bloco.strip("\n").split("\n")
        partes[titulo_do_bloco] = [linha.strip() for linha in linhas]
    resumo, avisos, integridade = (partes.get(pt) or partes.get(en) or [] for pt, en in
                                   (("RESUMO", "SUMMARY"), ("AVISOS", "WARNINGS"), ("INTEGRIDADE", "INTEGRITY")))
    pares = [tuple(p.strip() for p in linha.split(": ", 1)) for linha in resumo if ": " in linha]
    return pares, [aviso.removeprefix("- ") for aviso in avisos], integridade


def indicio(evento):
    """O que o último registro sugere, sem afirmar o defeito: a chave do texto."""
    v12, cpu, limite = (numero(evento, campo) for campo in ("v12", "cpu", "limite"))
    if evento["acao"] == "bateria-descarga":
        return "indicio_bateria"
    if v12 is not None and v12 < 11.4:
        return "indicio_12v"
    if cpu is not None and limite and cpu >= limite - 5:
        return "indicio_calor"
    return "indicio_nenhum"


def nome_curto(peca, textos):
    """Como a peça é chamada numa frase: "HD", "SSD USB"."""
    tipo = peca.medidas.get("Tipo", "")
    nome = tipo.split()[0] if tipo.startswith(("HD", "SSD")) else textos("disco")
    nome = textos.traduzir(nome)
    return textos("usb", nome=nome) if peca.usb else nome


def nome_na_lista(peca, textos, todas=()):
    """Nome com a capacidade. Se outro disco de todas tem o mesmo nome, leva também o do sistema, como sda."""
    if peca.id in ("video-carga", "bateria-descarga"):
        return textos(f"nome_{peca.id}")
    if peca.grupo != "discos":
        ordem = peca.id.rpartition("-")[2]
        return textos(peca.grupo) + (f" {ordem}" if ordem.isdigit() else "")
    if peca.id == "discos":
        return textos("discos")
    nome = nome_curto(peca, textos)
    if peca.medidas.get("Tipo") == "SSD NVMe":
        nome = nome.replace("SSD", "SSD NVMe")
    capacidade = peca.medidas.get("Capacidade", "")
    nome = nome[:1].upper() + nome[1:]
    if not re.match("[0-9]", capacidade):
        return f"{nome} {peca.id}"
    nome = f"{nome} {textos.traduzir(capacidade)}"
    iguais = [p for p in todas if p.grupo == "discos" and nome_na_lista(p, textos) == nome]
    return f"{nome} ({peca.id.rpartition('/')[2]})" if len(iguais) > 1 else nome


def _na_frase(peca, textos, todas, lugar=False):
    if peca.id == "discos":
        return textos("os_discos")
    if peca.grupo == "bateria":
        return textos("na_bateria" if lugar else "a_bateria")
    if peca.grupo == "video":
        return textos("no_video" if lugar else "o_video")
    if peca.grupo in ("cpu", "fonte"):
        return textos(f"na_{peca.grupo}" if lugar else f"a_{peca.grupo}")
    nome = nome_curto(peca, textos)
    if sum(p.grupo == "discos" and nome_curto(p, textos) == nome for p in todas) > 1:
        nome = nome_na_lista(peca, textos, todas)   # dois SSDs: a frase precisa dizer qual
    return textos("artigo_no" if lugar else "artigo", nome=nome)


def titulo(verificacao, textos):
    """O veredito em uma ou duas frases curtas, começando pelo que trocar."""
    por_tom, todas = {}, verificacao.pecas.values()
    for peca in todas:
        por_tom.setdefault(peca.tom, []).append(peca)
    ruins, atencao, neutros = (por_tom.get(t, []) for t in ("ruim", "atencao", "neutro"))
    neutros = [p for p in neutros if p.id not in CARGAS]   # um teste parado aparece na lista, não no veredito
    frases = []
    if ruins and ruins[0].id in CARGAS and len(ruins) == 1:
        frases.append(textos(f"defeito_{ruins[0].id}"))   # o erro pode ser da CPU ou da memória: não manda trocar
    elif any(p.id in CARGAS for p in ruins):
        frases.append(textos("defeito_varios", n=len(ruins)))
    elif ruins:
        frases.append(textos("trocar", o_nome=_na_frase(ruins[0], textos, todas)) if len(ruins) == 1
                      else textos("trocar_varios", n=len(ruins)))
    if len(atencao) == 1 and atencao[0].resultado == "DESGASTADA":
        frases.append(textos("bateria_gasta"))
    elif atencao:
        frases.append(textos("atencao", no_nome=_na_frase(atencao[0], textos, todas, lugar=True)) if len(atencao) == 1
                      else textos("atencao_varios", n=len(atencao)))
    if not frases:
        frases.append(textos("nada_no_avaliado" if neutros else "nada_encontrado"))
    if neutros and len(frases) < 2:
        frases.append(textos("nao_avaliado", o_nome=_na_frase(neutros[0], textos, todas)) if len(neutros) == 1
                      else textos("nao_avaliado_varios", n=len(neutros)))
    return " ".join(frases)


def o_que_fazer(peca, textos):
    if peca.id in CARGAS:
        return textos(f"faca_{peca.id}_{'medida' if peca.resultado == 'MEDIDA' else peca.tom}")
    grupo = "disco" if peca.grupo == "discos" else peca.grupo
    return textos(f"faca_{grupo}_{peca.tom}")


def equipamento(textos, dmi=Path("/sys/class/dmi/id")):
    """Fabricante e modelo. Placas avulsas trazem textos de fábrica no lugar do nome: aí vale a placa."""
    def ler(nome):
        try:
            valor = (dmi / nome).read_text(encoding="utf-8", errors="replace").strip()
        except OSError:
            return ""
        generico = re.search(r"to be filled|system (product|manufacturer)|default string|o\.e\.m|^none$|not applicable", valor, re.I)
        return "" if generico else valor
    for fabricante, modelo in (("sys_vendor", "product_name"), ("board_vendor", "board_name")):
        if ler(modelo):
            return f"{ler(fabricante)} {ler(modelo)}".strip()
    return textos("equipamento")


@dataclass
class Laudo:
    caminho: Path
    tipo: str
    quando: float


def listar_laudos(pasta):
    """Laudos da pasta, do mais novo para o mais velho. O Histórico de Uso é uma pasta própria."""
    achados = []
    try:
        for caminho in Path(pasta).iterdir():
            tipo = re.match(r"(CPU_RAM|[A-Za-z]+)_", caminho.name)
            if caminho.name.startswith("."):
                continue
            achados.append(Laudo(caminho, tipo[1] if tipo else "outro", caminho.stat().st_mtime))
    except OSError:
        pass   # pendrive retirado: a lista mostra o que deu para ler
    return sorted(achados, key=lambda laudo: laudo.quando, reverse=True)
