"""Chama o acao.py, a única parte que roda como root, e entrega os eventos dele."""
import json
import subprocess
import threading

COMANDO = ("sudo", "-n", "--preserve-env=DISPLAY,XAUTHORITY,LANG,LC_ALL,TERM", "/usr/local/lib/bb-diag/acao.py")


class Ajudante:
    """Roda uma ação por vez, numa thread. ao_receber(evento) e ao_terminar(estado, motivo) são chamadas
    por entregar, que na janela é o GLib.idle_add e nos testes chama direto."""

    def __init__(self, entregar, comando=COMANDO):
        self.entregar, self.comando = entregar, tuple(comando)
        self.processo, self.parado = None, False

    def outro(self):
        """Para uma leitura que corre ao lado da ação principal."""
        return Ajudante(self.entregar, self.comando)

    def rodar(self, acao, ao_receber, ao_terminar, *parametros):
        self.parado = False
        thread = threading.Thread(target=self._rodar, args=((acao, *parametros), ao_receber, ao_terminar), daemon=True)
        thread.start()
        return thread

    def _rodar(self, pedido, ao_receber, ao_terminar):
        estado, motivo = "falhou", ""
        try:
            # A entrada fica aberta enquanto a janela existe: se ela fechar, o acao.py para o teste.
            with subprocess.Popen([*self.comando, "--controle", *pedido], stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                                  stderr=subprocess.PIPE, text=True, encoding="utf-8", errors="replace") as processo:
                self.processo = processo
                if self.parado:   # o pedido de parada chegou antes de o processo existir
                    self.parar()
                for linha in processo.stdout:
                    try:
                        evento = json.loads(linha)
                    except ValueError:
                        continue
                    if evento["evento"] == "fim":
                        estado = evento["estado"]
                    elif evento["evento"] == "erro":
                        motivo = evento["mensagem"]
                    else:
                        self.entregar(ao_receber, evento)
                motivo = motivo or processo.stderr.read().strip()
        except OSError as erro:
            motivo = str(erro)
        self.entregar(ao_terminar, estado, motivo)

    def responder(self, resposta):
        """Responde ao que a ação perguntou. É por aqui que passa a chave do BitLocker, nunca por parâmetro."""
        if self.processo and self.processo.poll() is None:
            try:
                self.processo.stdin.write(f"{resposta}\n")
                self.processo.stdin.flush()
            except (OSError, ValueError):
                pass   # a ação terminou ou foi parada neste instante

    def parar(self):
        self.parado = True
        if self.processo and self.processo.poll() is None:
            try:
                self.processo.stdin.close()
            except OSError:
                pass   # o acao.py terminou neste instante
