#!/usr/bin/env python3
"""Fuzzing (Atheris) das funções do painel que leem dados de fora do repositório.

O painel baixa da API do GitHub o zip de cobertura do app e as tags dos Releases. Este alvo
gera entradas aleatórias para essas funções e confere as invariantes:
- zip/XML malformado só pode virar uma das exceções esperadas (o painel mostra a seção como
  "indisponível"); qualquer outra exceção, travamento ou estouro de memória é bug;
- a cobertura nunca tem mais linhas cobertas que linhas totais;
- `versao_semver` nunca lança exceção e só aceita tags com o prefixo pedido;
- `escapar` nunca deixa passar marcação HTML.

Rodar (fora do repositório de testes normais, precisa do Atheris):
    pip install --require-hashes -r tools/painel/requirements-fuzz.txt
    python3 tools/painel/fuzz_painel.py -max_total_time=60
"""
import io
import sys
import xml.etree.ElementTree as ET
import zipfile

import atheris

import painel

ERROS_ESPERADOS = (
    zipfile.BadZipFile,
    zipfile.LargeZipFile,
    ET.ParseError,
    UnicodeDecodeError,
    ValueError,
    EOFError,
    NotImplementedError,  # método de compressão não suportado
    RuntimeError,         # zip criptografado
    OSError,
)

PREFIXOS = ("v", "app-v", "isos-v")


def _zip_com_xml(texto):
    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w") as z:
        z.writestr("cobertura/relatorio.cobertura.xml", texto)
    return buffer.getvalue()


def _conferir_cobertura(xmls):
    try:
        pacotes = painel.cobertura(xmls)
    except ERROS_ESPERADOS:
        return
    for nome, (cobertas, total) in pacotes.items():
        if not 0 <= cobertas <= total:
            raise AssertionError(f"cobertura inválida em {nome!r}: {cobertas}/{total}")
        pct = painel.percentual(cobertas, total)
        if pct is not None and not 0 <= pct <= 100:
            raise AssertionError(f"percentual inválido em {nome!r}: {pct}")


def TestOneInput(dados):
    fdp = atheris.FuzzedDataProvider(dados)
    modo = fdp.ConsumeIntInRange(0, 3)

    if modo == 0:  # zip arbitrário vindo do artefato
        try:
            xmls = painel.xmls_do_zip(fdp.ConsumeBytes(fdp.remaining_bytes()))
        except ERROS_ESPERADOS:
            return
        _conferir_cobertura(xmls)
    elif modo == 1:  # zip válido com XML arbitrário dentro
        texto = fdp.ConsumeUnicodeNoSurrogates(fdp.remaining_bytes())
        _conferir_cobertura(painel.xmls_do_zip(_zip_com_xml(texto)))
    elif modo == 2:  # tag de Release
        prefixo = PREFIXOS[fdp.ConsumeIntInRange(0, len(PREFIXOS) - 1)]
        tag = fdp.ConsumeUnicodeNoSurrogates(64)
        chave = painel.versao_semver(tag, prefixo)
        if chave is not None and not tag.startswith(prefixo):
            raise AssertionError(f"tag {tag!r} aceita sem o prefixo {prefixo!r}")
    else:  # texto publicado na página
        saida = painel.escapar(fdp.ConsumeUnicodeNoSurrogates(256))
        if "<" in saida or ">" in saida or '"' in saida:
            raise AssertionError(f"escape incompleto: {saida!r}")


def main():
    # Instrumenta também zipfile e xml.etree: são eles que leem a entrada de verdade.
    atheris.instrument_all()
    atheris.Setup(sys.argv, TestOneInput)
    atheris.Fuzz()


if __name__ == "__main__":
    main()
