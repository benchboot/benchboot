"""Estado da verificação, montado a partir dos eventos do acao.py. Não usa GTK nem lê o equipamento."""
import re
from dataclasses import dataclass, field
from datetime import datetime
from pathlib import Path

ETAPAS = ("laudos", "discos", "bateria", "video", "inventario")
SEM_AVALIACAO = "NÃO FOI POSSÍVEL AVALIAR"
# Resultado fora desta tabela é "neutro": nunca aparece como bom.
TONS = {
    "TROCAR": "ruim", "COM FALHA": "ruim", "COM ERROS": "ruim",
    "ATENÇÃO": "atencao", "DESGASTADA": "atencao",
    "BOM": "bom", "BOA": "bom", "FUNCIONANDO": "bom", "SEM ERROS": "bom", "SEM QUEDA": "bom",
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
    if peca.startswith("/dev/") or peca == "discos":
        return "discos"
    return "bateria" if peca.startswith("bateria") else "video"


class Verificacao:
    def __init__(self):
        self.pecas = {}
        self.laudos = {}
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
            self.pecas[peca] = Peca(peca, grupo_da_peca(peca), evento["resultado"], evento.get("motivo", ""),
                                    [m for m in evento.get("outros", "").split("\n") if m],
                                    usb=evento.get("local") == "usb")
        elif tipo == "medida" and evento.get("peca") in self.pecas and evento.get("valor"):
            self.pecas[evento["peca"]].medidas[evento["nome"]] = evento["valor"]

    def terminar(self, etapa, estado, motivo):
        """Fim de uma etapa. Peça sem veredito aparece como não avaliada, em vez de sumir."""
        self.prontas.add(etapa)
        if etapa in ("discos", "bateria", "video") and not self.do_grupo(etapa):
            self.pecas[etapa] = Peca(etapa, etapa, SEM_AVALIACAO, motivo if estado != "concluido" else "")

    @property
    def terminou(self):
        return self.prontas.issuperset(ETAPAS)

    def do_grupo(self, grupo):
        return [p for p in self.pecas.values() if p.grupo == grupo]

    def em_ordem(self):
        """As peças, da mais grave para a que está boa."""
        return sorted(self.pecas.values(), key=lambda p: ORDEM[p.tom])


def nome_curto(peca, textos):
    """Como a peça é chamada numa frase: "HD", "SSD USB"."""
    tipo = peca.medidas.get("Tipo", "")
    nome = tipo.split()[0] if tipo.startswith(("HD", "SSD")) else textos("disco")
    nome = textos.traduzir(nome)
    return textos("usb", nome=nome) if peca.usb else nome


def nome_na_lista(peca, textos, todas=()):
    """Nome com a capacidade. Se outro disco de todas tem o mesmo nome, leva também o do sistema, como sda."""
    if peca.grupo != "discos":
        numero = peca.id.rpartition("-")[2]
        return textos(peca.grupo) + (f" {numero}" if numero.isdigit() else "")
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
    frases = []
    if ruins:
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
