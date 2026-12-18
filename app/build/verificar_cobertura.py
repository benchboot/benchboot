"""Barra o merge quando a cobertura de linhas de uma camada fica abaixo da meta do plano.

Uso: python build/verificar_cobertura.py <pasta com *.cobertura.xml>

Cada projeto de teste gera seu próprio arquivo; para cada camada vale o maior valor
encontrado (o projeto de testes de arquitetura carrega o Domínio sem exercitá-lo).
Camada ainda sem código não aparece nos arquivos e não é cobrada.
"""
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

METAS = {
    "BenchBoot.Dominio": 0.95,
    "BenchBoot.Aplicacao": 0.90,
    "BenchBoot.Apresentacao": 0.85,
}


def main(pasta: str) -> int:
    arquivos = sorted(Path(pasta).rglob("*.cobertura.xml"))
    if not arquivos:
        print(f"::error::Nenhum relatório de cobertura em {pasta}.")
        return 1

    melhor: dict[str, float] = {}
    for arquivo in arquivos:
        for pacote in ET.parse(arquivo).getroot().iter("package"):
            nome = pacote.get("name", "")
            taxa = float(pacote.get("line-rate", "0"))
            melhor[nome] = max(melhor.get(nome, 0.0), taxa)

    falhou = False
    for camada, meta in METAS.items():
        if camada not in melhor:
            print(f"{camada}: sem código ainda, meta não cobrada")
            continue
        taxa = melhor[camada]
        situacao = "OK" if taxa >= meta else "ABAIXO DA META"
        print(f"{camada}: {taxa:.1%} de linhas (meta {meta:.0%}) {situacao}")
        if taxa < meta:
            print(f"::error::{camada} com {taxa:.1%} de cobertura de linhas, abaixo da meta de {meta:.0%}.")
            falhou = True
    return 1 if falhou else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1] if len(sys.argv) > 1 else "."))
