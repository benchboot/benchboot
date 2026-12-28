# Ventoy (motor de boot)

Usamos o [Ventoy](https://www.ventoy.net) (GPLv3) sem modificações: boot em BIOS e UEFI,
com Secure Boot. Baixe sempre do [GitHub oficial](https://github.com/ventoy/Ventoy/releases).

## Montar o pendrive (manual, até o BB Maker ficar pronto)

1. Rode o `Ventoy2Disk.exe`, escolha o pendrive, em **Opção > Suporte Secure Boot** marque
   a opção e clique em **Instalar** (apaga o pendrive).
2. Baixe as ISOs dos Releases do GitHub para a raiz do pendrive (hash conferido):
   `.\tools\baixar-isos.ps1 -Destino E:\` e, para o Windows,
   `.\tools\baixar-windows.ps1 -Destino E:\ -Windows 11`.
   Detalhes em [`docs/releases.md`](../docs/releases.md).
3. Copie a pasta `ventoy/ventoy/` deste repositório para `/ventoy/` do pendrive.
4. Crie a pasta `Laudos` na raiz do pendrive e, dentro dela, um arquivo vazio chamado
   `.ventoyignore` (para o Ventoy não procurar ISOs nessa pasta).

Na primeira inicialização com Secure Boot, o Ventoy pede para registrar a chave
(*Enroll key*): é uma vez por máquina.

## `ventoy.json`

Define os nomes no menu, o tema e a ISO que abre sozinha. A ordem é a do nome do arquivo.

## Tema BenchBoot

`ventoy/benchboot/` tem o fundo, o logo, as fontes e os ícones do menu. As imagens saem dos SVGs
de `marca/`, com `./ventoy/marca/gerar-tema.sh`. Os ícones são desenhos próprios, sem
logotipos de terceiros. O BB Maker leva a pasta dentro do app e a grava no pendrive.
