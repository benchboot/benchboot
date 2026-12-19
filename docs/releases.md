# ISOs nos Releases do GitHub

Todas as ISOs do pendrive ficam nos **Releases** deste repositório, nunca no Git
(o Git aceita até 100 MB por arquivo; Release aceita até 2 GiB por arquivo e não consome
a cota de LFS).

| Release | Conteúdo | Quem publica |
| --- | --- | --- |
| `vX.Y.Z` (SemVer) | `BB-Diag-Linux.iso` + `.sha256`, lista de pacotes `.packages`, SBOM `.cdx.json` e procedência | Workflow **Linux Live de diagnóstico**, automático ao criar a tag (também roda em todo PR que mexe em `linux/`, sem publicar) |
| `vX.Y.Z` no repositório **privado** [`bb-live`](https://github.com/benchboot/bb-live) | `BB-Live.iso` (ou partes `.7z.001`, `.002`… se passar de 2 GB) + `.sha256` | `tools/publicar-winpe.ps1` na máquina de build |
| `app-vX.Y.Z` (SemVer) | `BB-Maker-X.Y.Z-win-x64.zip` (app + Ventoy fixado) + `.sha256`, SBOM `.cdx.json` e `procedencia.intoto.jsonl` | Workflow **Release do BB Maker**, manual (ver abaixo) |
| `isos-vX.Y.Z` (SemVer) | Rescuezilla, Memtest86+, Clonezilla, GParted + `SHA256SUMS` | Workflow **Espelhar ISOs de terceiros** (todo dia 1º ou manual). Versão automática: MENOR se `isos/terceiros.json` mudou, senão CORREÇÃO. Lista em `isos/terceiros.json` |

**WinPE:** a ISO do WinPE fica num repositório privado separado porque contém arquivos
da mídia do Windows, drivers de fabricantes e freewares que não podem ser redistribuídos
publicamente. Só a equipe técnica tem acesso.

**Windows:** os termos da Microsoft não permitem redistribuir as ISOs do Windows, então
elas nunca vão para os Releases deste repositório. As ISOs do Windows 10 e 11 em pt-BR,
x64, com a última atualização cumulativa, ficam nos Releases `win11-v…` e `win10-v…` do
repositório privado [`bb-live`](https://github.com/benchboot/bb-live),
só para uso interno. `tools/baixar-windows.ps1` baixa de lá, confere o SHA-256 de cada parte
e da ISO inteira, e junta. Sem acesso a esse repositório, ele baixa a ISO oficial da
Microsoft pelo Fido, que vem sem as atualizações do mês (`-Fonte Microsoft` força isso).

## Lançar uma versão

1. Gere o WinPE (`winpe/build.ps1` + PEBakery) e publique no repositório privado:
   `.\tools\publicar-winpe.ps1 -Iso <caminho da ISO> -Versao v0.1.0`
2. Crie a tag SemVer no mesmo commit: `git tag v0.1.0 && git push origin v0.1.0`
   (pré-lançamento: `v0.2.0-beta.1`, publicado como *pre-release*). Regras em `CONTRIBUTING.md`.
   O workflow gera o Linux Live e anexa ao mesmo Release (~30 a 60 min).

### BB Maker (`app-vX.Y.Z`)

Em **Actions > Release do BB Maker > Run workflow**, na `main`, informe a versão sem o
prefixo (`0.1.0`; com sufixo, como `0.2.0-beta.1`, sai como *pre-release*). O workflow
roda os testes, baixa o Ventoy fixado em `app/build/ventoy.json` e confere o SHA-256,
embute no app o hash do `Ventoy2Disk.exe`, gera o app autocontido (pasta com o `BenchBoot.exe` e o runtime do .NET), testa se ele abre, gera o SBOM
e a procedência, e só então cria a tag e o Release. Para trocar a versão do Ventoy,
atualize `versao`, `arquivo`, `endereco`, `pasta`, `codigoFonte` e `sha256` (o publicado
em `sha256.txt` do Release oficial do Ventoy) num PR.

## Montar um pendrive a partir dos Releases

```powershell
.\tools\baixar-isos.ps1 -Destino E:\          # WinPE, Linux e ISOs de terceiros, com hash conferido
.\tools\baixar-windows.ps1 -Destino E:\ -Windows 11   # já com a última atualização
```

Depois copie `ventoy\ventoy\` para `E:\ventoy\`.

## Custos e limites

- Repositório privado: os workflows usam minutos do GitHub Actions da org (o plano Free
  inclui 2.000 min/mês; um build do Linux leva ~30 a 60 min; o espelhamento, ~10 min).
- Armazenamento de Releases não é cobrado, mas cada arquivo precisa ter menos de 2 GiB.
