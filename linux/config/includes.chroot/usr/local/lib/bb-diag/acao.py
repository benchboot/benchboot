#!/usr/bin/python3 -I
"""Ajudante do BB Diag: a única parte que roda como root.

Aceita só as ações de ACOES, com parâmetros conferidos, e nunca recebe um comando. Escreve na saída
um objeto JSON por linha:

  inicio    acao, duracao_s (quando a ação tem duração)
  texto     linha (o que o menu de terminal mostra, com cores)
  laudo     arquivo
  pasta     caminho, na_memoria
  hora      local, utc (a BIOS lida das duas formas), situacao
  amostra   cpu, limite, gpu (°C), v12, v5, v33 (volts); vazio quando o equipamento não informa; conforme o teste,
            erros_cpu, erros_memoria, energia, taxa, percentual
  retomada  último registro de um teste cortado por um desligamento: acao, minutos, decorrido, laudo, mesmo e a amostra
  medida    peca, nome, valor, unidade (peca e unidade são opcionais)
  veredito  peca, resultado, motivo, outros (demais motivos, um por linha), local (pc ou usb, só em disco)
  erro      mensagem
  fim       estado (concluido, falhou ou interrompido), codigo

Uso: acao.py [--controle] ACAO [MINUTOS]
     acao.py acertar-hora local|utc|"AAAA-MM-DD HH:MM"
     acao.py --terminal ACAO

Com --controle, a linha "parar" ou o fim da entrada interrompe a ação. É assim que um programa sem
privilégio, que não pode enviar sinal a um processo do root, para um teste. Com --terminal, a ação
conversa direto com o terminal, sem JSON.
"""
import json
import os
import re
import secrets
import selectors
import signal
import subprocess
import sys
import time
from pathlib import Path

TESTES = Path(__file__).resolve().parent / "testes.sh"
MINUTOS_MAXIMO = 240
# nome: (tem duração, conversa com o terminal)
ACOES = {
    "laudos": (False, False),
    "hora": (False, False),
    "acertar-hora": (False, False),
    "inventario": (False, False),
    "laudo-completo": (False, False),
    "bateria": (False, False),
    "bateria-descarga": (True, False),
    "video": (False, False),
    "video-carga": (True, False),
    "cpu-memoria": (True, False),
    "fonte": (True, False),
    "discos": (False, False),
    "sensores-ao-vivo": (False, False),
    "retomada": (False, False),
    "sensores": (False, True),
    "historico": (False, True),
}
# "local" e "utc" usam o relógio da BIOS, lido na hora de acertar.
FORMATO_DA_HORA = r"local|utc|[0-9]{4}-[0-9]{2}-[0-9]{2} [0-9]{2}:[0-9]{2}"
# Só estas variáveis passam para os testes, e só com um valor do formato esperado.
AMBIENTE = {
    "DISPLAY": r"[\w.-]*:\d+(\.\d+)?",
    "XAUTHORITY": r"/[^\0\n]+",
    "LANG": r"[\w.@-]+",
    "LC_ALL": r"[\w.@-]+",
    "TERM": r"[\w.+-]+",
    "SUDO_USER": r"[a-z_][a-z0-9_-]*",
}
# Começo das linhas que o testes.sh escreve como evento. A parte sorteada a cada execução impede que um
# texto vindo do equipamento, como o nome de um disco, passe por evento.
MARCA = f"\x1e{secrets.token_hex(8)} "
# O carga.sh mantém estes registros enquanto um teste roda. Se sobrarem, é porque o equipamento desligou.
REGISTROS_DO_TESTE = (".bb-diag-teste-1.json", ".bb-diag-teste-2.json")
AVISO_INTERROMPIDO = "TESTE INTERROMPIDO antes do fim. O resultado não aprova a peça."


class Recusada(Exception):
    """Pedido fora da lista ou com parâmetro inválido."""


def conferir(argumentos):
    """Devolve (modo, ação, parâmetro) ou levanta Recusada."""
    modo = "eventos"
    if argumentos and argumentos[0] in ("--controle", "--terminal"):
        modo, argumentos = argumentos[0][2:], argumentos[1:]
    if not argumentos or argumentos[0] not in ACOES:
        raise Recusada("Ação desconhecida.")
    acao, resto = argumentos[0], argumentos[1:]
    tem_duracao, no_terminal = ACOES[acao]
    if no_terminal != (modo == "terminal"):
        raise Recusada("Esta ação não funciona neste modo.")
    if acao == "acertar-hora":
        if len(resto) != 1 or not re.fullmatch(FORMATO_DA_HORA, resto[0], re.ASCII):
            raise Recusada("Informe a data e a hora no formato AAAA-MM-DD HH:MM.")
        return modo, acao, resto[0]
    if not tem_duracao:
        if resto:
            raise Recusada("Esta ação não aceita parâmetro.")
        return modo, acao, None
    if len(resto) != 1 or not re.fullmatch(r"[0-9]{1,3}", resto[0], re.ASCII):
        raise Recusada("Informe a duração em minutos, só com números.")
    if not 1 <= int(resto[0]) <= MINUTOS_MAXIMO:
        raise Recusada(f"A duração deve ficar entre 1 e {MINUTOS_MAXIMO} minutos.")
    return modo, acao, int(resto[0])


def ambiente(origem):
    limpo = {nome: origem[nome] for nome, formato in AMBIENTE.items()
             if re.fullmatch(formato, origem.get(nome, ""))}
    return {**limpo, "PATH": "/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin", "HOME": "/root"}


def emitir(evento, **dados):
    print(json.dumps({"evento": evento, **dados}, ensure_ascii=False), flush=True)


def processos_da_sessao(sessao):
    """Processos vivos da sessão. O "timeout" cria um grupo próprio, então o grupo não basta."""
    achados = []
    for pasta in Path("/proc").glob("[0-9]*"):
        try:
            estado, _, _, dono = (pasta / "stat").read_text().rpartition(")")[2].split()[:4]
        except OSError:
            continue
        if int(dono) == sessao and estado != "Z":
            achados.append(int(pasta.name))
    return achados


def encerrar(sessao, espera=5.0):
    """Encerra tudo o que a ação iniciou: pede primeiro e força depois."""
    for sinal, prazo in ((signal.SIGTERM, espera), (signal.SIGKILL, 2.0)):
        limite = time.monotonic() + prazo
        while vivos := processos_da_sessao(sessao):
            for pid in vivos:
                try:
                    os.kill(pid, sinal)
                except ProcessLookupError:
                    pass  # terminou sozinho entre a listagem e o sinal
            if time.monotonic() > limite:
                break
            time.sleep(0.1)
        else:
            return


def anotar_interrupcao(laudo):
    if laudo:
        with open(laudo, "a", encoding="utf-8") as arquivo:
            arquivo.write(f"\n{AVISO_INTERROMPIDO}\n")
            arquivo.flush()
            os.fsync(arquivo.fileno())


def apagar_registro(laudo):
    for nome in REGISTROS_DO_TESTE if laudo else ():
        try:
            (Path(laudo).parent / nome).unlink(missing_ok=True)
        except OSError:
            pass   # pendrive retirado no meio do teste


class Execucao:
    def __init__(self, comando, env, controle=False, com_registro=False):
        self.comando, self.env, self.controle, self.com_registro = comando, env, controle, com_registro
        self.laudo = None
        self.parar = False
        self.sobra = b""

    def tratar(self, bruta):
        linha = bruta.decode("utf-8", "replace")
        if linha.startswith(MARCA):
            dados = json.loads(linha[len(MARCA):])
            if dados["evento"] == "laudo":
                self.laudo = dados["arquivo"]
            emitir(**dados)
        else:
            emitir("texto", linha=linha)

    def ler(self, saida):
        """Lê o que houver. Devolve False no fim da saída."""
        bloco = os.read(saida.fileno(), 65536)
        *linhas, self.sobra = (self.sobra + bloco).split(b"\n")
        if not bloco and self.sobra:
            linhas, self.sobra = [self.sobra], b""
        for linha in linhas:
            self.tratar(linha)
        return bool(bloco)

    def ler_controle(self):
        pedido = os.read(sys.stdin.fileno(), 4096)
        if not pedido or b"parar" in pedido.split():
            self.parar = True

    def rodar(self):
        """Devolve (estado, código)."""
        for sinal in (signal.SIGINT, signal.SIGTERM, signal.SIGHUP):
            signal.signal(sinal, lambda *_: setattr(self, "parar", True))
        with subprocess.Popen(self.comando, env={**self.env, "BB_DIAG_MARCA": MARCA}, stdin=subprocess.DEVNULL, stdout=subprocess.PIPE,
                              stderr=subprocess.STDOUT, start_new_session=True) as processo:
            try:
                with selectors.DefaultSelector() as seletor:
                    seletor.register(processo.stdout, selectors.EVENT_READ)
                    if self.controle:
                        seletor.register(sys.stdin, selectors.EVENT_READ)
                    lendo = True
                    while lendo and not self.parar:
                        # Um processo preso no disco pode manter a saída aberta depois do fim da ação.
                        terminou = processo.poll() is not None
                        prontos = seletor.select(timeout=0.2)
                        if terminou and not prontos:
                            break
                        for chave, _ in prontos:
                            if chave.fileobj is processo.stdout:
                                lendo = self.ler(processo.stdout)
                            else:
                                self.ler_controle()
            finally:
                # Também quando quem lia a saída fechou: nenhum teste fica rodando sem dono.
                encerrar(processo.pid)
                codigo = processo.wait()
                if self.com_registro:
                    apagar_registro(self.laudo)
                if self.parar or sys.exc_info()[0]:
                    anotar_interrupcao(self.laudo)
        if self.parar:
            return "interrompido", codigo
        return ("concluido" if codigo == 0 else "falhou"), codigo


def main(argumentos):
    try:
        modo, acao, parametro = conferir(argumentos)
    except Recusada as motivo:
        emitir("erro", mensagem=str(motivo))
        return 2
    comando = ["/bin/bash", str(TESTES), acao, *([str(parametro)] if parametro else [])]
    env = ambiente(os.environ)
    if modo == "terminal":
        os.execve(comando[0], comando, env)
    try:
        emitir("inicio", acao=acao, **({"duracao_s": parametro * 60} if ACOES[acao][0] else {}))
        estado, codigo = Execucao(comando, env, modo == "controle", ACOES[acao][0]).rodar()
        emitir("fim", estado=estado, codigo=codigo)
    except BrokenPipeError:
        with open(os.devnull, "w", encoding="utf-8") as nulo:
            os.dup2(nulo.fileno(), sys.stdout.fileno())
        return 1
    return 0 if estado == "concluido" else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
