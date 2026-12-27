"""Testes da consulta à hora da internet (hora_certa.py), com um servidor falso neste PC."""
import importlib.util
import socket
import struct
import threading
import unittest
from datetime import datetime, timezone
from pathlib import Path

SCRIPT = Path(__file__).resolve().parents[1] / "config/includes.chroot/usr/local/lib/bb-diag/hora_certa.py"
_spec = importlib.util.spec_from_file_location("hora_certa", SCRIPT)
hc = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(hc)

SEGUNDOS_DE_1900_A_1970 = 2208988800
HORA = datetime(2026, 6, 10, 12, 0, 0, tzinfo=timezone.utc)


def resposta(pedido, hora=HORA, primeiro_byte=0x24, estrato=2, origem=None):
    segundos = int(hora.timestamp()) + SEGUNDOS_DE_1900_A_1970
    return (struct.pack("!BB22x", primeiro_byte, estrato) + (origem or pedido[40:48]) + bytes(8)
            + struct.pack("!II", segundos % 2**32, 0))


class TestHoraCerta(unittest.TestCase):
    def consultar(self, montar):
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as servidor:
            servidor.bind(("127.0.0.1", 0))
            servidor.settimeout(2)

            def atender():
                pedido, cliente = servidor.recvfrom(100)
                dados = montar(pedido)
                if dados:
                    servidor.sendto(dados, cliente)

            linha = threading.Thread(target=atender)
            linha.start()
            try:
                return hc.consultar("127.0.0.1", servidor.getsockname()[1], espera=0.5)
            finally:
                linha.join()

    def test_le_a_hora(self):
        self.assertEqual(self.consultar(resposta), HORA)

    def test_contagem_de_segundos_que_recomeca_em_2036(self):
        depois = datetime(2040, 1, 1, tzinfo=timezone.utc)
        self.assertEqual(self.consultar(lambda p: resposta(p, hora=depois)), depois)

    def test_recusa_resposta_que_nao_serve(self):
        casos = {
            "sem resposta": lambda p: None,
            "curta": lambda p: resposta(p)[:40],
            "servidor sem hora": lambda p: resposta(p, primeiro_byte=0xE4),
            "recusa do servidor": lambda p: resposta(p, estrato=0),
            "resposta a outro pedido": lambda p: resposta(p, origem=b"12345678"),
        }
        for nome, montar in casos.items():
            with self.subTest(nome):
                self.assertIsNone(self.consultar(montar))


if __name__ == "__main__":
    unittest.main()
