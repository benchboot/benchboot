"""Testes para geração das notas de Release com links de código-fonte GPL."""
import json
import sys
from pathlib import Path

RAIZ = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(RAIZ / "tools"))

import espelhar_isos  # noqa: E402


def test_terceiros_json_tem_codigo_fonte_https_para_cada_iso():
    cfg = json.loads((RAIZ / "isos" / "terceiros.json").read_text(encoding="utf-8"))
    for iso in cfg["isos"]:
        codigo_fonte = iso.get("codigoFonte", "")
        assert codigo_fonte.startswith("https://"), (
            f"ISO {iso['id']!r} deve ter 'codigoFonte' com URL https://"
        )


def test_formatar_nota_inclui_link_codigo_fonte():
    iso = {
        "nome": "Rescuezilla",
        "licenca": "GPL-3.0",
        "codigoFonte": "https://github.com/rescuezilla/rescuezilla",
    }
    nota = espelhar_isos.formatar_nota(iso, "v2.6.2", "rescuezilla-2.6.2-64bit.noble.iso")
    assert nota == (
        "- **Rescuezilla** v2.6.2 (GPL-3.0): `rescuezilla-2.6.2-64bit.noble.iso`"
        " — [código-fonte](https://github.com/rescuezilla/rescuezilla)"
    )


def test_formatar_nota_sem_codigo_fonte():
    iso = {"nome": "Exemplo", "licenca": "MIT"}
    nota = espelhar_isos.formatar_nota(iso, "1.0.0", "exemplo.iso")
    assert nota == "- **Exemplo** 1.0.0 (MIT): `exemplo.iso`"


def test_formatar_nota_rejeita_codigo_fonte_nao_https():
    iso = {
        "nome": "Exemplo",
        "licenca": "GPL-2.0",
        "codigoFonte": "javascript:alert(1)",
    }
    try:
        espelhar_isos.formatar_nota(iso, "1.0.0", "exemplo.iso")
        raise AssertionError("Era esperado SystemExit para URL não https://")
    except SystemExit:
        pass


def test_main_gera_notas_com_links_e_oferta_gpl(tmp_path, monkeypatch):
    cfg = {
        "isos": [
            {
                "id": "memtest86plus",
                "nome": "Memtest86+",
                "licenca": "GPL-2.0",
                "codigoFonte": "https://github.com/memtest86plus/memtest86plus",
            }
        ]
    }
    cfg_path = tmp_path / "terceiros.json"
    cfg_path.write_text(json.dumps(cfg), encoding="utf-8")
    saida = tmp_path / "saida"

    def fake_processar(iso, pasta):
        return (
            "abc123  mt86plus_9.10_x86_64.iso",
            espelhar_isos.formatar_nota(iso, "9.10", "mt86plus_9.10_x86_64.iso"),
        )

    monkeypatch.setattr(espelhar_isos, "processar", fake_processar)
    monkeypatch.setattr(sys, "argv", ["espelhar_isos.py", str(cfg_path), str(saida)])

    espelhar_isos.main()

    notas = (saida / "NOTAS.md").read_text(encoding="utf-8")
    assert "[código-fonte](https://github.com/memtest86plus/memtest86plus)" in notas
    assert "THIRD-PARTY-NOTICES.md" in notas
