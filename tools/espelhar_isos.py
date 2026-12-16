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


def main() -> None:
    cfg = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8"))
    saida = Path(sys.argv[2])
    saida.mkdir(parents=True, exist_ok=True)
    linhas, notas = [], []

    for iso in cfg["isos"]:
        print(f"[{iso['id']}]")
        if iso["tipo"] == "github":
            versao, nome, _ = asset_github(iso["repo"], iso["padrao"])
            subprocess.check_call(["gh", "release", "download", versao, "--repo", iso["repo"],
                                   "--pattern", nome, "--dir", str(saida), "--clobber"])
            arquivo = saida / nome
        else:
            versao, arquivo = iso["versao"], saida / iso["arquivo"]
            baixar(iso["url"], arquivo)

        if arquivo.suffix == ".zip":
            with zipfile.ZipFile(arquivo) as z:
                isos = [n for n in z.namelist() if n.lower().endswith(".iso")]
                z.extract(isos[0], saida)
            arquivo.unlink()
            arquivo = saida / isos[0]

        tamanho = arquivo.stat().st_size
        if tamanho < 10 * 1024**2:
            raise SystemExit(f"{arquivo.name} tem só {tamanho} bytes: download provavelmente falhou")
        if tamanho > LIMITE:
            raise SystemExit(f"{arquivo.name} passa de 2 GiB e não cabe num Release")

        soma = sha256(arquivo)
        if iso.get("sha256") and iso["sha256"].lower() != soma:
            raise SystemExit(f"SHA256 de {arquivo.name} não confere: {soma}")
        linhas.append(f"{soma}  {arquivo.name}")
        notas.append(f"- **{iso['nome']}** {versao} ({iso['licenca']}): `{arquivo.name}`")
        print(f"  ok {arquivo.name} {tamanho / 1024**2:.0f} MB {soma}")

    (saida / "SHA256SUMS").write_text("\n".join(linhas) + "\n", encoding="utf-8")
    (saida / "NOTAS.md").write_text(
        "ISOs de terceiros espelhadas das fontes oficiais. Confira com `SHA256SUMS`.\n\n"
        + "\n".join(notas) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
