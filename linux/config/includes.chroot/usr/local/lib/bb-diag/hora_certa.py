#!/usr/bin/env python3
"""Mostra a hora UTC da internet, sem acertar o relógio do PC. Sem resposta, não mostra nada.

O BB Diag não tem serviço de acerto de hora de propósito: ele poderia regravar o relógio do PC.
"""
import os
import socket
import struct
from datetime import datetime, timezone

SERVIDOR, PORTA = "2.debian.pool.ntp.org", 123
SEGUNDOS_DE_1900_A_1970 = 2208988800
PEDIDO_DE_CLIENTE = 0x23  # versão 4, modo cliente
MODO_SERVIDOR = 4
SEM_HORA = 3


def consultar(servidor=SERVIDOR, porta=PORTA, espera=3.0):
    """Uma consulta SNTP (RFC 4330). Devolve a hora UTC, ou None."""
    marca = os.urandom(8)  # volta na resposta e mostra que ela é deste pedido
    try:
        endereco = socket.getaddrinfo(servidor, porta, type=socket.SOCK_DGRAM)[0]
        with socket.socket(endereco[0], socket.SOCK_DGRAM) as conexao:
            conexao.settimeout(espera)
            conexao.connect(endereco[4])
            conexao.send(struct.pack("!B39x", PEDIDO_DE_CLIENTE) + marca)
            dados = conexao.recv(512)
    except OSError:
        return None
    if len(dados) < 48 or dados[24:32] != marca:
        return None
    alerta, modo, estrato = dados[0] >> 6, dados[0] & 7, dados[1]
    segundos = struct.unpack("!I", dados[40:44])[0]
    if alerta == SEM_HORA or modo != MODO_SERVIDOR or not 1 <= estrato <= 15 or not segundos:
        return None
    if segundos < 2**31:  # a contagem de 32 bits recomeça em 2036
        segundos += 2**32
    return datetime.fromtimestamp(segundos - SEGUNDOS_DE_1900_A_1970, timezone.utc)


if __name__ == "__main__":
    hora = consultar()
    if hora:
        print(f"{hora:%Y-%m-%d %H:%M:%S}")
