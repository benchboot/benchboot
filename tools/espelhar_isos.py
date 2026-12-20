#!/usr/bin/env python3
"""Baixa as ISOs de terceiros listadas em isos/terceiros.json para uma pasta.

Uso: python3 tools/espelhar_isos.py isos/terceiros.json <pasta_saida>
Precisa do `gh` autenticado (GH_TOKEN) para resolver releases do GitHub.
Gera SHA256SUMS na pasta de saída. Falha se algum arquivo passar de 2 GiB
(limite de arquivo em Release do GitHub) ou se um sha256 informado não bater.
"""
import hashlib
import json
import re
import subprocess
import sys
import urllib.request
import zipfile
from pathlib import Path

LIMITE = 2 * 1024**3


def sha256(caminho: Path) -> str:
    h = hashlib.sha256()
    with caminho.open("rb") as f:
        for bloco in iter(lambda: f.read(1024 * 1024), b""):
            h.update(bloco)
    return h.hexdigest()


def baixar(url: str, destino: Path) -> None:
    print(f"  baixando {url}")
    req = urllib.request.Request(url, headers={"User-Agent": "benchboot-mirror"})
    with urllib.request.urlopen(req, timeout=600) as r, destino.open("wb") as f:
        if "text/html" in r.headers.get("Content-Type", ""):
            raise SystemExit(f"{url} devolveu uma página HTML em vez do arquivo")
        while bloco := r.read(1024 * 1024):
            f.write(bloco)


def asset_github(repo: str, padrao: str) -> tuple[str, str, str]:
    dados = json.loads(subprocess.check_output(
        ["gh", "release", "view", "--repo", repo, "--json", "tagName,assets"], text=True))
    rx = re.compile(padrao)
    for a in dados["assets"]:
        if rx.search(a["name"]):
            return dados["tagName"], a["name"], a["url"]
    raise SystemExit(f"Nenhum asset em {repo} {dados['tagName']} casa com {padrao!r}")


def formatar_nota(iso: dict, versao: str, nome_arquivo: str) -> str:
    linha = f"- **{iso['nome']}** {versao} ({iso['licenca']}): `{nome_arquivo}`"
    codigo_fonte = iso.get("codigoFonte", "")
    if codigo_fonte:
        if not codigo_fonte.startswith("https://"):
            raise SystemExit(f"codigoFonte inválido para {iso['nome']}: {codigo_fonte!r} (use https://)")
        linha += f" — [código-fonte]({codigo_fonte})"
    return linha


def main() -> None:
    cfg = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8"))
    saida = Path(sys.argv[2])
    saida.mkdir(parents=True, exist_ok=True)
    linhas, notas, falhas = [], [], []

    for iso in cfg["isos"]:
        print(f"[{iso['id']}]")
        try:
            linha, nota = processar(iso, saida)
            linhas.append(linha)
            notas.append(nota)
        except (Exception, SystemExit) as erro:  # uma ISO com problema não derruba as outras
            print(f"::error::{iso['id']}: {erro}")
            falhas.append(f"- **{iso['nome']}**: {erro}")

    (saida / "SHA256SUMS").write_text("\n".join(linhas) + "\n", encoding="utf-8")
    texto = ("ISOs de terceiros espelhadas das fontes oficiais. Confira com `SHA256SUMS`.\n\n"
             + "\n".join(notas) + "\n\n"
             "Oferta de código-fonte (GPL) e avisos completos em `THIRD-PARTY-NOTICES.md`.\n")
    if falhas:
        texto += "\n**Não espelhadas nesta execução:**\n\n" + "\n".join(falhas) + "\n"
        (saida / "FALHAS").write_text("\n".join(falhas) + "\n", encoding="utf-8")
    (saida / "NOTAS.md").write_text(texto, encoding="utf-8")
    if not linhas:
        raise SystemExit("Nenhuma ISO foi baixada.")


def processar(iso: dict, saida: Path) -> tuple[str, str]:
    if iso["tipo"] == "github":
        versao, nome, _ = asset_github(iso["repo"], iso["padrao"])
        arquivo = saida / nome
        subprocess.check_call(["gh", "release", "download", versao, "--repo", iso["repo"],
                               "--pattern", nome, "--dir", str(saida), "--clobber"])
    else:
        versao, arquivo = iso["versao"], saida / iso["arquivo"]
        baixar(iso["url"], arquivo)

    try:
        if arquivo.suffix == ".zip":
            final = saida / arquivo.stem  # mt86plus_9.20_64.iso.zip -> mt86plus_9.20_64.iso
            with zipfile.ZipFile(arquivo) as z:
                isos = [n for n in z.namelist() if n.lower().endswith(".iso")]
                if not isos:
                    raise SystemExit(f"{arquivo.name} não contém .iso")
                with z.open(isos[0]) as origem, final.open("wb") as destino:
                    while bloco := origem.read(1024 * 1024):
                        destino.write(bloco)
            arquivo.unlink()
            arquivo = final

        tamanho = arquivo.stat().st_size
        if tamanho < 1024**2:
            raise SystemExit(f"{arquivo.name} tem só {tamanho} bytes: download provavelmente falhou")
        if tamanho > LIMITE:
            raise SystemExit(f"{arquivo.name} passa de 2 GiB e não cabe num Release")

        soma = sha256(arquivo)
        if iso.get("sha256") and iso["sha256"].lower() != soma:
            raise SystemExit(f"SHA256 de {arquivo.name} não confere: {soma}")
    except (Exception, SystemExit):
        arquivo.unlink(missing_ok=True)  # não publicar arquivo quebrado
        raise

    print(f"  ok {arquivo.name} {tamanho / 1024**2:.0f} MB {soma}")
    return (f"{soma}  {arquivo.name}",
            formatar_nota(iso, versao, arquivo.name))


if __name__ == "__main__":
    main()
