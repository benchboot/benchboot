#!/usr/bin/env python3
"""Monta o relatório do Histórico de Uso a partir dos arquivos que o historico-uso.sh copiou.

Roda sem privilégios e não abre o disco: só lê a pasta da coleta. Grava em PASTA_DE_SAIDA o
relatorio.txt e o linha-do-tempo.csv.

Uso: historico_uso.py PASTA_DA_COLETA PASTA_DE_SAIDA
"""
import csv
import io
import os
import struct
import sys
from dataclasses import dataclass, field
from datetime import datetime, timedelta, timezone
from pathlib import Path

LINHAS_NO_RELATORIO = 40
AJUSTE_DE_RELOGIO_NORMAL = timedelta(minutes=5)
FOLGA_DO_RELOGIO = timedelta(minutes=10)
FOLGA_SEM_FUSO = timedelta(days=1)
PRIMEIRO_BUILD_DO_WINDOWS_11 = 22000

LOGS_ESPERADOS = (
    "System.evtx",
    "Security.evtx",
    "Microsoft-Windows-NetworkProfile%4Operational.evtx",
    "Microsoft-Windows-WLAN-AutoConfig%4Operational.evtx",
)
COLMEIAS = ("SYSTEM", "SOFTWARE")

# (origem, número do evento) -> tipo. O número sozinho não basta: cada programa usa os seus.
EVENTOS = {
    ("Microsoft-Windows-Kernel-General", 12): "ligou",
    ("Microsoft-Windows-Kernel-General", 13): "desligou",
    ("Microsoft-Windows-Kernel-General", 1): "relogio",
    ("Microsoft-Windows-Kernel-Power", 41): "queda",
    ("Microsoft-Windows-Kernel-Power", 42): "suspendeu",
    ("Microsoft-Windows-Kernel-Power", 107): "voltou",
    ("Microsoft-Windows-Kernel-Power", 109): "pedido",
    ("Microsoft-Windows-Kernel-Power", 506): "suspendeu",
    ("Microsoft-Windows-Kernel-Power", 507): "voltou",
    ("EventLog", 6005): "log_abriu",
    ("EventLog", 6006): "log_fechou",
    ("EventLog", 6008): "queda",
    ("User32", 1074): "pedido",
    ("Microsoft-Windows-Winlogon", 7001): "entrou",
    ("Microsoft-Windows-Winlogon", 7002): "saiu",
    ("Microsoft-Windows-Eventlog", 104): "apagado",
    ("Microsoft-Windows-Eventlog", 1102): "apagado",
}

DESCRICOES = {
    "ligou": ("Windows ligou", "Windows started"),
    "desligou": ("Windows desligou", "Windows shut down"),
    "relogio": ("Relógio do Windows alterado", "Windows clock changed"),
    "queda": ("Desligamento inesperado", "Unexpected shutdown"),
    "suspendeu": ("Entrou em suspensão", "Went to sleep"),
    "voltou": ("Voltou da suspensão", "Woke from sleep"),
    "pedido": ("Desligamento ou reinício pedido", "Shutdown or restart requested"),
    "log_abriu": ("Registro de eventos iniciado", "Event log started"),
    "log_fechou": ("Registro de eventos encerrado", "Event log stopped"),
    "entrou": ("Sessão iniciada", "User signed in"),
    "saiu": ("Sessão encerrada", "User signed out"),
    "apagado": ("Registro de eventos apagado", "Event log cleared"),
}


class Textos:
    """Português em sistema em português; inglês em qualquer outro idioma."""

    def __init__(self, lang):
        self.portugues = lang.lower().startswith("pt")

    def __call__(self, portugues, ingles):
        return portugues if self.portugues else ingles


@dataclass(frozen=True)
class Registro:
    quando: datetime
    origem: str
    numero: int
    textos: tuple = ()


@dataclass(frozen=True)
class Log:
    nome: str
    registros: tuple
    ilegiveis: int = 0


@dataclass(frozen=True)
class Evento:
    quando: datetime
    tipo: str
    log: str
    numero: int
    detalhe: str = ""


@dataclass(frozen=True)
class Rede:
    nome: str
    primeira: datetime | None
    ultima: datetime | None


@dataclass(frozen=True)
class Sistema:
    desligamento: datetime | None = None
    fuso: timezone | None = None
    nome_do_fuso: str = ""
    computador: str = ""
    relogio_em_utc: bool = False


@dataclass(frozen=True)
class Programas:
    windows: str = ""
    instalado: datetime | None = None
    redes: tuple = ()


@dataclass(frozen=True)
class Caso:
    coleta: dict
    logs: list
    sistema: Sistema
    programas: Programas
    pendentes: list = field(default_factory=list)
    ausentes: list = field(default_factory=list)


# ---------------------------------------------------------------- regras

def _data_iso(texto):
    """Data UTC no formato dos eventos do Windows (7 a 9 casas decimais), ou None."""
    try:
        return datetime.strptime(texto[:19], "%Y-%m-%dT%H:%M:%S").replace(tzinfo=timezone.utc)
    except ValueError:
        return None


def _ajuste_do_relogio(registro):
    """Texto "antes -> depois", ou None quando o ajuste é pequeno ou não dá para ler."""
    datas = [data for data in map(_data_iso, registro.textos) if data][:2]
    if len(datas) < 2:
        return None
    novo, velho = datas
    if abs(novo - velho) < AJUSTE_DE_RELOGIO_NORMAL:
        return None
    return f"{velho:%Y-%m-%d %H:%M:%S} -> {novo:%Y-%m-%d %H:%M:%S} UTC"


def linha_do_tempo(logs):
    eventos = []
    for log in logs:
        for registro in log.registros:
            tipo = EVENTOS.get((registro.origem, registro.numero))
            if tipo is None:
                continue
            detalhe = ""
            if tipo == "relogio":
                detalhe = _ajuste_do_relogio(registro)
                if detalhe is None:
                    continue
            eventos.append(Evento(registro.quando, tipo, log.nome, registro.numero, detalhe))
    return sorted(eventos, key=lambda evento: evento.quando)


def _ultimo(eventos, *tipos):
    return max((e.quando for e in eventos if e.tipo in tipos), default=None)


# ---------------------------------------------------------------- registro do Windows

def _valores(colmeia, caminho):
    chave = colmeia.get_key_by_path("\\" + caminho)
    return {valor.name: valor for valor in chave.values} if chave else {}


def _texto(valores, nome):
    valor = valores.get(nome)
    return (valor.data_as_string or "").split("\0")[0] if valor else ""


def _inteiro(valores, nome):
    valor = valores.get(nome)
    return valor.data_as_integer if valor else None


def _bytes(valores, nome, tamanho):
    valor = valores.get(nome)
    dado = valor.data if valor else None
    return dado if dado and len(dado) >= tamanho else None


def _de_filetime(dado):
    if not dado:
        return None
    try:
        intervalos = struct.unpack("<Q", dado[:8])[0]
        return datetime(1601, 1, 1, tzinfo=timezone.utc) + timedelta(microseconds=intervalos // 10)
    except OverflowError:
        return None


def _de_systemtime(dado):
    """Data das redes: o Windows grava na hora local, sem fuso."""
    if not dado:
        return None
    ano, mes, _, dia, hora, minuto, segundo, _ = struct.unpack("<8H", dado[:16])
    try:
        return datetime(ano, mes, dia, hora, minuto, segundo)
    except ValueError:
        return None


def ler_sistema(colmeia):
    atual = _inteiro(_valores(colmeia, "Select"), "Current") or 1
    controle = f"ControlSet{atual:03d}\\Control"
    fuso = _valores(colmeia, f"{controle}\\TimeZoneInformation")
    minutos = _inteiro(fuso, "ActiveTimeBias")
    if minutos is not None and minutos >= 2**31:
        minutos -= 2**32
    return Sistema(
        desligamento=_de_filetime(_bytes(_valores(colmeia, f"{controle}\\Windows"), "ShutdownTime", 8)),
        fuso=timezone(timedelta(minutes=-minutos)) if minutos is not None and abs(minutos) < 24 * 60 else None,
        nome_do_fuso=_texto(fuso, "TimeZoneKeyName"),
        computador=_texto(_valores(colmeia, f"{controle}\\ComputerName\\ComputerName"), "ComputerName"),
        relogio_em_utc=_inteiro(fuso, "RealTimeIsUniversal") == 1,
    )


def _nome_do_windows(versao):
    nome, build = _texto(versao, "ProductName"), _texto(versao, "CurrentBuild")
    # O Windows 11 continua gravando "Windows 10" em ProductName.
    if build.isdigit() and int(build) >= PRIMEIRO_BUILD_DO_WINDOWS_11:
        nome = nome.replace("Windows 10", "Windows 11")
    return " ".join(parte for parte in (nome, _texto(versao, "DisplayVersion"), f"({build})" if build else "") if parte)


def ler_programas(colmeia):
    base = "Microsoft\\Windows NT\\CurrentVersion"
    versao = _valores(colmeia, base)
    instalado = _inteiro(versao, "InstallDate")
    redes = []
    perfis = colmeia.get_key_by_path(f"\\{base}\\NetworkList\\Profiles")
    for perfil in perfis.sub_keys if perfis else ():
        valores = {valor.name: valor for valor in perfil.values}
        ultima = _de_systemtime(_bytes(valores, "DateLastConnected", 16))
        if ultima:
            redes.append(Rede(_texto(valores, "ProfileName"),
                              _de_systemtime(_bytes(valores, "DateCreated", 16)), ultima))
    return Programas(
        windows=_nome_do_windows(versao),
        instalado=datetime.fromtimestamp(instalado, timezone.utc) if instalado else None,
        redes=tuple(sorted(redes, key=lambda rede: rede.ultima, reverse=True)),
    )


def tem_dados_pendentes(arquivo):
    """Verdadeiro quando as últimas mudanças do registro ainda estão só nos arquivos .LOG."""
    with open(arquivo, "rb") as hive:
        cabecalho = hive.read(12)
    if len(cabecalho) < 12 or cabecalho[:4] != b"regf":
        return True
    primeiro, segundo = struct.unpack("<2I", cabecalho[4:12])
    return primeiro != segundo


# ---------------------------------------------------------------- relatório

def _limpo(texto):
    """O texto vem do disco lido: sem caracteres de controle, não mexe no terminal nem cria linhas."""
    return "".join(c if c.isprintable() else "?" for c in str(texto))


class _Relatorio:
    def __init__(self, caso, t):
        self.caso, self.t = caso, t
        self.eventos = linha_do_tempo(caso.logs)

    def data(self, quando):
        return quando.strftime(self.t("%d/%m/%Y %H:%M:%S", "%Y-%m-%d %H:%M:%S"))

    def instante(self, quando):
        if quando is None:
            return self.t("não encontrado", "not found")
        utc = f"{quando.astimezone(timezone.utc):%Y-%m-%d %H:%M:%S} UTC"
        fuso = self.caso.sistema.fuso
        return f"{self.data(quando.astimezone(fuso))} ({utc})" if fuso else utc

    def campo(self, rotulo, valor):
        return f"  {rotulo:<26}: {_limpo(valor)}"

    def montar(self):
        partes = [self.cabecalho(), self.resumo(), self.avisos(), self.ultimos_eventos(), self.redes(),
                  self.registros(), self.integridade(), self.limites()]
        return "\n\n".join("\n".join(parte) for parte in partes if parte) + "\n"

    def cabecalho(self):
        t, coleta, sistema, programas = self.t, self.caso.coleta, self.caso.sistema, self.caso.programas
        fuso = sistema.nome_do_fuso or t("não encontrado; datas só em UTC", "not found; dates in UTC only")
        linhas = [t("HISTÓRICO DE USO - BENCHBOOT", "USAGE HISTORY - BENCHBOOT"),
                  self.campo(t("Equipamento", "Computer"), coleta.get("equipamento", "")),
                  self.campo(t("Série do equipamento", "Computer serial"), coleta.get("serie", "")),
                  self.campo(t("Disco", "Disk"), coleta.get("disco", "")),
                  self.campo(t("Partição", "Partition"), coleta.get("particao", "")),
                  self.campo("Windows", programas.windows),
                  self.campo(t("Nome do computador", "Computer name"), sistema.computador),
                  self.campo(t("Fuso do Windows", "Windows time zone"), fuso),
                  self.campo(t("Relógio do PC na leitura", "PC clock when read"),
                             coleta.get("relogio_rtc", ""))]
        if self.hora_certa():
            linhas.append(self.campo(t("Hora certa (internet)", "Correct time (internet)"),
                                     self.instante(self.hora_certa())))
        if programas.instalado:
            linhas.append(self.campo(t("Windows instalado em", "Windows installed on"),
                                     self.instante(programas.instalado)))
        return linhas

    def ultimo_registro(self):
        """(data, origem) do sinal mais recente do Windows, ou None."""
        sinais = [(r.quando, log.nome) for log in self.caso.logs for r in log.registros]
        # O Windows fecha os logs antes de terminar de desligar: o fim só fica no arquivo SYSTEM.
        if sinais and self.caso.sistema.desligamento:
            sinais.append((self.caso.sistema.desligamento, "SYSTEM"))
        return max(sinais, default=None)

    def ultimo_desligamento(self):
        datas = (_ultimo(self.eventos, "desligou"), self.caso.sistema.desligamento)
        return max((data for data in datas if data), default=None)

    def resumo(self):
        t = self.t
        ultimo = self.ultimo_registro()
        if ultimo:
            quando, nome = ultimo
            linhas = [self.campo(t("Último registro do Windows", "Last Windows record"),
                                 f"{self.instante(quando)}, {t('em', 'in')} {nome}")]
        else:
            linhas = [t("  NÃO FOI POSSÍVEL AVALIAR: nenhum registro de eventos legível.",
                        "  COULD NOT ASSESS: no readable event records.")]
        for rotulo, quando in (
                (t("Última sessão iniciada", "Last sign-in"), _ultimo(self.eventos, "entrou")),
                (t("Última vez que ligou", "Last start"), _ultimo(self.eventos, "ligou")),
                (t("Último desligamento", "Last shutdown"), self.ultimo_desligamento()),
                (t("Última suspensão", "Last sleep"), _ultimo(self.eventos, "suspendeu"))):
            linhas.append(self.campo(rotulo, self.instante(quando)))
        return [t("RESUMO", "SUMMARY"), *linhas]

    def avisos(self):
        t, caso, avisos = self.t, self.caso, []
        if any(e.tipo == "apagado" for e in self.eventos):
            avisos.append(t("Há registros de eventos apagados. Pode ter havido uso antes disso que não aparece aqui.",
                            "Event logs were cleared. Earlier use may not appear here."))
        if any(e.tipo == "relogio" for e in self.eventos):
            avisos.append(t("O relógio do Windows foi alterado em mais de 5 minutos. Veja a linha do tempo.",
                            "The Windows clock was changed by more than 5 minutes. See the timeline."))
        diferenca = self.erro_do_relogio()
        if diferenca is None:
            if not self.hora_certa():
                avisos.append(t("Compare o relógio do PC com a hora certa. Se ele estiver errado, as datas podem ter o mesmo erro.",
                                "Compare the PC clock with the correct time. If it is wrong, the dates may be off by the same amount."))
        elif abs(diferenca) > FOLGA_DO_RELOGIO:
            sentido = t("adiantado", "ahead of") if diferenca > timedelta(0) else t("atrasado", "behind")
            avisos.append(t(f"O relógio do PC está {abs(diferenca)} {sentido} em relação à hora certa. "
                            "As datas deste relatório podem ter o mesmo erro.",
                            f"The PC clock is {abs(diferenca)} {sentido} the correct time. "
                            "Dates in this report may be off by the same amount."))
        if self.depois_do_relogio():
            avisos.append(t("Há registros com data depois do relógio do PC: o relógio de agora ou o da época está errado.",
                            "Some records are dated later than the PC clock: the clock is or was wrong."))
        if caso.ausentes:
            avisos.append(t("Arquivos não encontrados ou ilegíveis: ", "Files missing or unreadable: ")
                          + ", ".join(caso.ausentes))
        if caso.pendentes:
            avisos.append(t("Mudanças recentes ainda não gravadas em: ", "Recent changes not yet written to: ")
                          + ", ".join(caso.pendentes)
                          + t(". Datas de redes e de desligamento pelo registro podem estar atrasadas.",
                              ". Network and registry shutdown dates may be outdated."))
        for log in caso.logs:
            if log.ilegiveis:
                avisos.append(t(f"{log.ilegiveis} registro(s) de {log.nome} não puderam ser lidos.",
                                f"{log.ilegiveis} record(s) in {log.nome} could not be read."))
        return [t("AVISOS", "WARNINGS"), *(f"  - {_limpo(aviso)}" for aviso in avisos)] if avisos else []

    def depois_do_relogio(self):
        relogio, ultimo = self.relogio_do_pc(), self.ultimo_registro()
        folga = FOLGA_DO_RELOGIO if self.fuso_do_relogio() else FOLGA_SEM_FUSO
        return bool(relogio and ultimo) and ultimo[0] > relogio + folga

    def _data_da_coleta(self, nome, fuso):
        try:
            return datetime.fromisoformat(self.caso.coleta.get(nome, "")).replace(tzinfo=fuso)
        except ValueError:
            return None

    def fuso_do_relogio(self):
        """O Windows guarda a hora local no relógio do PC, a não ser que tenha sido configurado para UTC."""
        return timezone.utc if self.caso.sistema.relogio_em_utc else self.caso.sistema.fuso

    def relogio_do_pc(self):
        return self._data_da_coleta("relogio_rtc", self.fuso_do_relogio() or timezone.utc)

    def hora_certa(self):
        return self._data_da_coleta("hora_certa", timezone.utc)

    def erro_do_relogio(self):
        """Quanto o relógio do PC está adiantado, ou None quando não dá para comparar."""
        relogio, certa = self.relogio_do_pc(), self.hora_certa()
        return relogio - certa if relogio and certa and self.fuso_do_relogio() else None

    def ultimos_eventos(self):
        if not self.eventos:
            return []
        t = self.t
        linhas = [f"  {self.instante(e.quando)}  {t(*DESCRICOES[e.tipo])}" + (f"  {_limpo(e.detalhe)}" if e.detalhe else "")
                  for e in reversed(self.eventos[-LINHAS_NO_RELATORIO:])]
        return [t(f"LINHA DO TEMPO (últimos {len(linhas)} de {len(self.eventos)}; completa em linha-do-tempo.csv)",
                  f"TIMELINE (last {len(linhas)} of {len(self.eventos)}; full list in linha-do-tempo.csv)"), *linhas]

    def redes(self):
        t, redes = self.t, self.caso.programas.redes
        if not redes:
            return []
        linhas = []
        for rede in redes:
            primeira = self.data(rede.primeira) if rede.primeira else "?"
            linhas.append(f"  {self.data(rede.ultima)}  {_limpo(rede.nome)}  ({t('primeira vez', 'first seen')}: {primeira})")
        return [t("REDES USADAS (última conexão, na hora local do Windows)",
                  "NETWORKS USED (last connection, Windows local time)"), *linhas]

    def registros(self):
        t, linhas = self.t, []
        for log in self.caso.logs:
            if log.registros:
                datas = [r.quando for r in log.registros]
                linhas.append(f"  {_limpo(log.nome)}: {len(datas)}, "
                              f"{self.instante(min(datas))} {t('até', 'to')} {self.instante(max(datas))}")
            else:
                linhas.append(f"  {_limpo(log.nome)}: {t('vazio', 'empty')}")
        return [t("REGISTROS LIDOS", "RECORDS READ"), *linhas] if linhas else []

    def integridade(self):
        t, coleta = self.t, self.caso.coleta
        antes, depois = coleta.get("gravados_antes", ""), coleta.get("gravados_depois", "")
        if antes.isdigit() and depois.isdigit():
            contagem = t(f"  Setores gravados no disco desde o boot do BB Diag: {antes} antes, {depois} depois da leitura.",
                         f"  Sectors written to the disk since BB Diag started: {antes} before, {depois} after reading.")
            alerta = [] if antes == depois == "0" else [
                t("  ATENÇÃO: houve gravação neste disco desde o boot. O relatório não prova que ele está intacto.",
                  "  WARNING: this disk was written to since boot. This report does not prove it is intact.")]
        else:
            contagem = t("  Setores gravados no disco: não foi possível contar.",
                         "  Sectors written to the disk: could not be counted.")
            alerta = []
        return [t("INTEGRIDADE", "INTEGRITY"),
                t("  Disco bloqueado para gravação antes da leitura e partição aberta só para leitura.",
                  "  Disk set to read-only before reading; partition opened read-only."),
                contagem, *alerta,
                t("  O SHA-256 de cada arquivo está em SHA256.txt.", "  The SHA-256 of each file is in SHA256.txt.")]

    def limites(self):
        t = self.t
        return [t("LIMITES", "LIMITS"),
                t("  As datas vêm do relógio do próprio PC, que pode estar errado ou ter sido alterado.",
                  "  Dates come from the computer's own clock, which may be wrong or may have been changed."),
                t("  O Windows apaga registros antigos sozinho, e pode ligar sem ninguém usando o PC.",
                  "  Windows discards old records by itself, and it can start with nobody using the PC."),
                t("  Este relatório ajuda a assistência técnica e não substitui um laudo pericial.",
                  "  This report supports technical service and does not replace a forensic examination.")]


def montar_relatorio(caso, t):
    return _Relatorio(caso, t).montar()


def _celula(texto):
    """Impede que a planilha trate como fórmula um texto vindo do disco."""
    limpo = _limpo(texto)
    return f"'{limpo}" if limpo[:1] in ("=", "+", "-", "@") else limpo


def montar_csv(eventos, fuso, t):
    saida = io.StringIO()
    planilha = csv.writer(saida, lineterminator="\n")
    planilha.writerow([t("data_utc", "date_utc"), t("data_local", "date_local"), t("evento", "event"),
                       "log", t("numero", "number"), t("detalhe", "detail")])
    for e in eventos:
        local = f"{e.quando.astimezone(fuso):%Y-%m-%d %H:%M:%S}" if fuso else ""
        planilha.writerow([f"{e.quando:%Y-%m-%d %H:%M:%S}", local, t(*DESCRICOES[e.tipo]),
                           _celula(e.log), e.numero, _celula(e.detalhe)])
    return saida.getvalue()


# ---------------------------------------------------------------- leitura dos arquivos

def ler_log(arquivo):
    import pyevtx  # pacote python3-libevtx, só existe no BB Diag e no CI

    evtx = pyevtx.file()
    evtx.open(str(arquivo))
    registros, ilegiveis = [], 0
    try:
        for indice in range(evtx.get_number_of_records()):
            try:
                registro = evtx.get_record(indice)
                quando = registro.get_written_time().replace(tzinfo=timezone.utc)
                origem, numero = registro.get_source_name() or "", registro.get_event_identifier() & 0xFFFF
                textos = tuple(texto or "" for texto in registro.strings) if (origem, numero) in EVENTOS else ()
            except (OSError, ValueError, OverflowError):
                ilegiveis += 1
                continue
            registros.append(Registro(quando, origem, numero, textos))
    finally:
        evtx.close()
    return Log(arquivo.name.removesuffix(".evtx").replace("%4", "/"), tuple(registros), ilegiveis)


def ler_colmeia(arquivo, leitor):
    import pyregf  # pacote python3-libregf

    hive = pyregf.file()
    hive.open(str(arquivo))
    try:
        return leitor(hive)
    finally:
        hive.close()


def ler_coleta(arquivo):
    linhas = arquivo.read_text(encoding="utf-8", errors="replace").splitlines()
    return dict(linha.split("=", 1) for linha in linhas if "=" in linha)


def ler_caso(pasta):
    logs, pendentes, ausentes, lidas = [], [], [], {}
    for nome in LOGS_ESPERADOS:
        try:
            logs.append(ler_log(pasta / nome))
        except OSError:
            ausentes.append(nome)
    for nome, leitor in zip(COLMEIAS, (ler_sistema, ler_programas)):
        try:
            lidas[nome] = ler_colmeia(pasta / nome, leitor)
            if tem_dados_pendentes(pasta / nome):
                pendentes.append(nome)
        except OSError:
            ausentes.append(nome)
    return Caso(ler_coleta(pasta / "coleta.txt"), logs, lidas.get("SYSTEM", Sistema()),
                lidas.get("SOFTWARE", Programas()), pendentes, ausentes)


def main(argumentos):
    coleta, saida = map(Path, argumentos)
    t = Textos(os.environ.get("LC_ALL") or os.environ.get("LANG", ""))
    caso = ler_caso(coleta)
    # utf-8-sig: o Bloco de Notas e o Excel reconhecem os acentos.
    (saida / "relatorio.txt").write_text(montar_relatorio(caso, t), encoding="utf-8-sig")
    (saida / "linha-do-tempo.csv").write_text(
        montar_csv(linha_do_tempo(caso.logs), caso.sistema.fuso, t), encoding="utf-8-sig")


if __name__ == "__main__":
    main(sys.argv[1:])
