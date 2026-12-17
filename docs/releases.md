# ISOs nos Releases do GitHub

Todas as ISOs do pendrive ficam nos **Releases** deste repositório, nunca no Git
(o Git aceita até 100 MB por arquivo; Release aceita até 2 GiB por arquivo e não consome
a cota de LFS).

| Release | Conteúdo | Quem publica |
| --- | --- | --- |
| `vX.Y.Z` (SemVer) | `BB-Diag-Linux.iso` + `.sha256` | Workflow **Linux Live de diagnóstico**, automático ao criar a tag |
| `vX.Y.Z` no repositório **privado** [`bb-live`](https://github.com/benchboot/bb-live) | `BB-Live.iso` (ou partes `.7z.001`, `.002`… se passar de 2 GB) + `.sha256` | `tools/publicar-winpe.ps1` na máquina de build |
| `isos-vX.Y.Z` (SemVer) | Rescuezilla, Memtest86+, Clonezilla, GParted + `SHA256SUMS` | Workflow **Espelhar ISOs de terceiros** (todo dia 1º ou manual). Versão automática: MENOR se `isos/terceiros.json` mudou, senão CORREÇÃO. Lista em `isos/terceiros.json` |

**WinPE:** a ISO do WinPE fica num repositório privado separado porque contém arquivos
da mídia do Windows, drivers de fabricantes e freewares que não podem ser redistribuídos
publicamente. Só a equipe técnica tem acesso.

**Windows:** as ISOs do Windows não vão para os Releases, porque os termos da Microsoft
não permitem redistribuir. `tools/baixar-windows.ps1` baixa direto da Microsoft
(link oficial via Fido).

## Lançar uma versão

1. Gere o WinPE (`winpe/build.ps1` + PEBakery) e publique no repositório privado:
   `.\tools\publicar-winpe.ps1 -Iso <caminho da ISO> -Versao v0.1.0`
2. Crie a tag SemVer no mesmo commit: `git tag v0.1.0 && git push origin v0.1.0`
   (pré-lançamento: `v0.2.0-beta.1`, publicado como *pre-release*). Regras em `CONTRIBUTING.md`.
   O workflow gera o Linux Live e anexa ao mesmo Release (~30 a 60 min).

## Montar um pendrive a partir dos Releases

```powershell
.\tools\baixar-isos.ps1 -Destino E:\          # WinPE, Linux e ISOs de terceiros, com hash conferido
.\tools\baixar-windows.ps1 -Destino E:\ -Windows 11
```

Depois copie `ventoy\ventoy\` para `E:\ventoy\`.

## Custos e limites

- Repositório privado: os workflows usam minutos do GitHub Actions da org (o plano Free
  inclui 2.000 min/mês; um build do Linux leva ~30 a 60 min; o espelhamento, ~10 min).
- Armazenamento de Releases não é cobrado, mas cada arquivo precisa ter menos de 2 GiB.
