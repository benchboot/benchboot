"""Testes dos cards de compartilhamento (Open Graph e Twitter Card) das páginas do site.

Rodar: python3 -m unittest discover -s tools/painel -v
"""
from html.parser import HTMLParser
import struct
import unittest
from pathlib import Path

import painel
import test_painel

RAIZ = Path(__file__).resolve().parents[2]
SITE = RAIZ / "site"
URL_BASE = "https://benchboot.com"
LIMITE_BYTES_IMAGEM = 500 * 1024  # WhatsApp e outros crawlers descartam previews muito pesados


class _LeitorDeCabecalho(HTMLParser):
    """Extrai tags <meta> e <link> do <head> sem depender de pacotes externos."""

    def __init__(self):
        super().__init__()
        self.og = {}
        self.meta = {}
        self.links = {}

    def handle_starttag(self, tag, attrs):
        mapa = dict(attrs)
        if tag == "meta":
            if "property" in mapa and "content" in mapa:
                self.og[mapa["property"]] = mapa["content"]
            if "name" in mapa and "content" in mapa:
                self.meta[mapa["name"]] = mapa["content"]
        elif tag == "link" and "rel" in mapa and "href" in mapa:
            self.links[mapa["rel"]] = mapa["href"]


def _ler_cabecalho(documento_html):
    leitor = _LeitorDeCabecalho()
    leitor.feed(documento_html)
    return leitor


def _dimensoes_png(caminho):
    dados = caminho.read_bytes()
    if dados[:8] != b"\x89PNG\r\n\x1a\n" or dados[12:16] != b"IHDR":
        raise ValueError(f"{caminho} não é um PNG válido")
    return struct.unpack(">II", dados[16:24])


class CardsDeCompartilhamento(unittest.TestCase):
    def _verificar_card(self, documento_html, url_esperada, arquivo_imagem):
        cab = _ler_cabecalho(documento_html)
        url_imagem = f"{URL_BASE}/imagens/{arquivo_imagem}"

        self.assertEqual(cab.links.get("canonical"), url_esperada)

        self.assertEqual(cab.og.get("og:type"), "website")
        self.assertEqual(cab.og.get("og:locale"), "pt_BR")
        self.assertEqual(cab.og.get("og:site_name"), "BenchBoot")
        self.assertEqual(cab.og.get("og:url"), url_esperada)
        self.assertTrue(cab.og.get("og:title"))
        self.assertTrue(cab.og.get("og:description"))
        self.assertEqual(cab.og.get("og:image"), url_imagem)
        self.assertEqual(cab.og.get("og:image:type"), "image/png")
        self.assertEqual(cab.og.get("og:image:width"), "1200")
        self.assertEqual(cab.og.get("og:image:height"), "630")
        self.assertTrue(cab.og.get("og:image:alt"))

        self.assertEqual(cab.meta.get("twitter:card"), "summary_large_image")
        self.assertEqual(cab.meta.get("twitter:title"), cab.og.get("og:title"))
        self.assertEqual(cab.meta.get("twitter:description"), cab.og.get("og:description"))
        self.assertEqual(cab.meta.get("twitter:image"), url_imagem)
        self.assertEqual(cab.meta.get("twitter:image:alt"), cab.og.get("og:image:alt"))

        caminho = SITE / "imagens" / arquivo_imagem
        self.assertTrue(caminho.is_file(), f"Imagem de compartilhamento ausente: {caminho}")
        self.assertEqual(_dimensoes_png(caminho), (1200, 630))
        self.assertLessEqual(caminho.stat().st_size, LIMITE_BYTES_IMAGEM)
        self.assertEqual(painel.termos_proibidos(documento_html), [])

    def test_pagina_principal_tem_card_completo_e_imagem_valida(self):
        html_index = (SITE / "index.html").read_text(encoding="utf-8")
        self._verificar_card(html_index, f"{URL_BASE}/", "compartilhar.png")

    def test_painel_tem_card_completo_e_imagem_valida(self):
        dados = painel.coletar(test_painel.api_completa(), test_painel.REPO, test_painel.ROTEIRO)
        html_painel = painel.renderizar(dados, test_painel.REPO)
        self._verificar_card(html_painel, f"{URL_BASE}/painel.html", "compartilhar-painel.png")

    def test_painel_escapa_nome_do_repositorio_na_url_do_site(self):
        dados = painel.coletar(test_painel.api_completa(), test_painel.REPO, test_painel.ROTEIRO)
        html_painel = painel.renderizar(dados, 'org"/repo<x>')
        self.assertNotIn("<x>", html_painel)
        self.assertNotIn('org"/', html_painel)


if __name__ == "__main__":
    unittest.main()
