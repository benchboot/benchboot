# Avisos de terceiros

O código deste repositório (scripts, workflows, configurações e documentação) é da
Fabrintek e está sob a licença MIT (ver [`LICENSE`](LICENSE)). Ele **não contém binários
de terceiros**: os scripts baixam cada ferramenta da fonte oficial na hora do build.

Este arquivo lista o que é de terceiros e aparece nos **Releases** ou é baixado pelos
scripts, com a licença de cada um. As marcas citadas pertencem aos respectivos donos;
a Fabrintek não é afiliada a eles.

## 1. ISOs espelhadas nos Releases (`isos-vX.Y.Z`)

Publicadas sem nenhuma alteração, com o SHA-256 conferido contra a fonte oficial.

| Projeto | Licença | Site e código-fonte |
| --- | --- | --- |
| Rescuezilla | GPL-3.0 | <https://github.com/rescuezilla/rescuezilla> |
| Clonezilla Live | GPL-2.0 | <https://clonezilla.org> (fontes em <https://sourceforge.net/projects/clonezilla/files/>) |
| GParted Live | GPL-2.0 | <https://gparted.org> (fontes em <https://sourceforge.net/projects/gparted/files/>) |
| Memtest86+ | GPL-2.0 | <https://github.com/memtest86plus/memtest86plus> |

Cada ISO é uma distribuição com centenas de pacotes, cada um com a própria licença
(GPL, LGPL, MIT, BSD e outras). As licenças completas estão dentro da própria ISO
(normalmente em `/usr/share/doc/*/copyright` do sistema).

## 2. Linux Live de diagnóstico (BB Diag) (`vX.Y.Z`)

Gerado com `live-build` a partir de pacotes do **Debian**, sem alteração nos pacotes.
A lista de pacotes está em [`linux/config/package-lists/`](linux/config/package-lists/)
e as licenças de cada pacote ficam na ISO, em `/usr/share/doc/*/copyright`.
O código-fonte de cada pacote, na versão exata, está em <https://snapshot.debian.org>
e <https://sources.debian.org>.

O papel de parede, o menu de boot e a tela de carregamento do BB Diag trazem texto desenhado
com a fonte Manrope (seção 5), já convertido em curvas. Os ícones de pasta são links para o
pacote `papirus-icon-theme` do Debian (GPL-3.0), sem cópia neste repositório.

Inclui firmwares das seções `non-free-firmware` e `non-free` do Debian (por exemplo
`firmware-amd-graphics`, `firmware-iwlwifi`, `firmware-realtek`), redistribuídos nos
termos que o Debian publica para cada um.

Os testes do BB Diag usam saídas do `smartctl` copiadas de dois projetos de código aberto. Elas
ficam só no repositório, não vão na ISO. Origem e licenças em
[`linux/testes/saidas-smartctl/`](linux/testes/saidas-smartctl/LEIAME.md).

## 3. Oferta de código-fonte (GPL)

Para os programas sob GPL ou LGPL distribuídos nos Releases deste repositório
(seções 1, 2 e 6), a Fabrintek fornece, a quem pedir, o código-fonte correspondente
completo, por um período de **três anos** a partir da data de cada Release, pelo custo
de mídia e envio ou sem custo por download. Peça abrindo uma issue neste repositório
com o nome do Release e do programa.

## 4. Baixados pelos scripts de build (nunca publicados aqui)

| Componente | Licença | Observação |
| --- | --- | --- |
| [PhoenixPE](https://github.com/PhoenixPE/PhoenixPE) | MIT | Projeto base do WinPE |
| [PEBakery](https://github.com/pebakery/pebakery) | GPL-3.0 | Motor de build do WinPE |
| [Ventoy](https://www.ventoy.net) | GPL-3.0 | Motor de boot do pendrive (também vai no pacote do BB Maker, ver seção 6) |
| Windows ADK, WinPE e mídia do Windows | Termos da Microsoft | Não redistribuível: cada técnico usa a própria cópia |
| Drivers NVIDIA, AMD e Intel | EULAs dos fabricantes | Não redistribuível: baixados do site do fabricante |
| BatteryInfoView (NirSoft) e demais freewares do catálogo | Freeware, termos de cada autor | Ver `decisao` e `uso_comercial` em [`tools/manifest.json`](tools/manifest.json) |
| ISOs do Windows 10/11 | Termos da Microsoft | Baixadas direto da Microsoft por `tools/baixar-windows.ps1` |

Por causa da mídia do Windows, dos drivers e dos freewares acima, **a ISO do WinPE
BenchBoot não pode ser publicada em Release público**.

## 5. Fontes do site e do BB Maker

O site (`site/`) e o app BB Maker (`app/src/BenchBoot.App/Fontes`) levam as próprias fontes,
sem buscar nada em serviços externos. No app, a Manrope vai em instâncias estáticas
(Regular, SemiBold e Bold) geradas da fonte variável, sem outra alteração. O tema do menu de boot
(`ventoy/ventoy/benchboot`) usa a SemiBold convertida para o formato do GRUB (`.pf2`).

| Fonte | Licença | Arquivo |
| --- | --- | --- |
| [Manrope](https://github.com/googlefonts/manrope) | SIL Open Font License 1.1 | [`site/fontes/OFL-Manrope.txt`](site/fontes/OFL-Manrope.txt) |
| [JetBrains Mono](https://github.com/JetBrains/JetBrainsMono) | SIL Open Font License 1.1 | [`site/fontes/OFL-JetBrains-Mono.txt`](site/fontes/OFL-JetBrains-Mono.txt) |

O app também usa o [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) (licença MIT).

## 6. BB Maker nos Releases (`app-vX.Y.Z`)

O pacote `BB-Maker-X.Y.Z-win-x64.zip` e o instalador `BB-Maker-X.Y.Z-win-x64-setup.exe` levam o app (código MIT deste repositório), o runtime
do .NET embutido (MIT, da .NET Foundation) e, na pasta `ventoy/`, o
[Ventoy](https://www.ventoy.net) (GPL-3.0) **sem nenhuma alteração**. A versão e o SHA-256
do Ventoy ficam fixados em [`app/build/ventoy.json`](app/build/ventoy.json); o código-fonte
correspondente está no endereço `codigoFonte` desse arquivo e vale a oferta da seção 3.
A lista completa de pacotes do app vai em cada Release, no SBOM `BB-Maker-X.Y.Z.cdx.json`.

O instalador é gerado com o [Inno Setup](https://jrsoftware.org/isinfo.php), de Jordan Russell
e Martijn Laan, sob a [licença do Inno Setup](https://jrsoftware.org/files/is/license.txt)
(permissiva, permite uso comercial). O código do instalador e do desinstalador vem do Inno
Setup; a versão e o SHA-256 ficam fixados em [`app/build/inno.json`](app/build/inno.json).
