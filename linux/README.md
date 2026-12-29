# BB Diag

O Linux Live de diagnóstico do BenchBoot: Debian 13 (trixie) Live com XFCE, Firefox e o utilitário **BB Diag**
(`bb-diag`, atalho na área de trabalho). Cobre os testes que o BB Live (WinPE) não
consegue fazer, porque o Linux já traz drivers de vídeo abertos (AMD, Intel e nouveau para
NVIDIA) e leitura de bateria e sensores.

## O que o `bb-diag` faz

| Opção | Ferramentas | Laudo |
| --- | --- | --- |
| Inventário do equipamento | inxi, smartctl | `Inventario_<modelo>_<data>.txt` |
| Bateria: laudo de saúde | upower | capacidade atual x fábrica, ciclos, BOA / DESGASTADA / TROCAR |
| Bateria: teste de descarga | upower + glmark2 (carga constante) | CSV com energia, consumo médio e autonomia estimada |
| GPU: informações | lspci, glxinfo | avisa se estiver em renderização por software |
| GPU: estresse | glmark2 em tela cheia | detecta queda do teste, temperaturas, pontuação |
| CPU e RAM | stress-ng com verificação | erros de memória/cálculo, temperaturas |
| Fonte | stress-ng + glmark2 juntos, sensores a cada 5 s com `sync` | log de tensões; se a máquina desligar, o log fica no pendrive |
| Sensores ao vivo | s-tui | — |
| Disco: laudo de saúde | smartctl | HD, SSD SATA e NVMe: BOM / ATENÇÃO / TROCAR, com o motivo |
| Histórico de Uso | ntfs-3g, cryptsetup, libevtx, libregf | quando o Windows do PC foi usado, sem alterar o disco |

Os laudos são gravados na pasta `Laudos` do pendrive que iniciou o PC ou, se ele não aceitar
gravação, de outro disco USB em exFAT, FAT32 ou NTFS. Os discos internos nunca são usados. Num
pendrive feito com Ventoy, isso exige o Ventoy 1.1.18 ou mais novo.

Sem disco USB gravável, os laudos ficam na memória, em `/tmp/Laudos`, e se perdem ao desligar: o
menu avisa em vermelho. Basta conectar um pendrive e teclar Enter para eles irem para lá.

Ao abrir, o BB Diag pede que o técnico confira a data e a hora com o celular, porque o relógio do
PC pode estar errado e guarda a hora local no Windows e UTC no Linux. O laudo diz se a hora foi
conferida e o que a BIOS marcava. O acerto vale até desligar e não muda o relógio da BIOS. A opção
`h` do menu repete a conferência.

## A janela

A janela mostra o mesmo resultado dos laudos: ao abrir, verifica discos, bateria e vídeo, junta o
inventário e diz o que trocar. Essa verificação só lê. Ela abre sozinha quando a área de trabalho
carrega, e o atalho **BB Diag** a abre de novo. Se ela não aparecer em 90 s, ou se cair, o menu de terminal abre
no lugar e diz isso. O menu também está em Aplicativos > Sistema > **BB Diag (terminal)**.

- Antes da primeira verificação, a janela pede a mesma conferência de data e hora do menu.
- Peça ausente ou que não respondeu aparece como não avaliada, nunca como boa.
- Os testes com carga (CPU e memória, vídeo, fonte e descarga da bateria) só começam quando o técnico
  manda. A tela mostra o tempo que falta, as temperaturas, os erros e as tensões. O botão ou Esc para o
  teste, e um teste parado não aprova a peça.
- Tensão ou temperatura que o equipamento não informa aparece como não informada, nunca como zero. A
  tensão só vale quando o sensor traz o nome da linha (+12V, +5V, +3.3V).
- Sensores mostra as mesmas leituras, sem carga, enquanto a tela está aberta.
- **Salvar laudo completo** junta num arquivo só os laudos feitos desde que o BB Diag iniciou.
- **Histórico de Uso** mostra cada etapa da leitura: o bloqueio de gravação aparece antes do campo da
  chave do BitLocker. Se o bloqueio falhar, nada é aberto e a tela diz o motivo.
- Teclado: Alt+1 a Alt+9 e Alt+0 trocam de tela, F5 verifica de novo, Esc volta.
- Com o sistema em português, a janela fica em português; em qualquer outra língua, em inglês. Os
  laudos em arquivo continuam em português.

## Se o equipamento desligar durante um teste

Enquanto um teste com carga roda, o último registro (tempo, temperaturas e tensões) é gravado na pasta
dos laudos a cada 5 s, ora em `.bb-diag-teste-1.json`, ora em `.bb-diag-teste-2.json`. Os arquivos somem
quando o teste termina ou é parado. Se sobraram, o equipamento desligou: no próximo início pelo mesmo pendrive, a janela e o menu mostram o
registro uma vez e o anotam no laudo do teste. Sem pendrive, os laudos ficam na memória e o registro se perde.

## Como o programa é dividido

| Parte | Roda como | O que faz |
| --- | --- | --- |
| `bin/bb-diag` | usuário da área de trabalho | menu de terminal |
| `bin/bb-diag-janela`, `lib/bb-diag/janela/` | usuário da área de trabalho | a janela, em Python e GTK 4, desenhada pela CPU para não depender da placa em teste |
| `lib/bb-diag/acao.py` | root | aceita só as ações da lista dele, com a duração conferida, e para o teste inteiro quando pedido |
| `lib/bb-diag/testes.sh` | root, chamado só pelo `acao.py` | os testes; os programas gráficos voltam a rodar como o usuário |

O `acao.py` escreve um objeto JSON por linha (`inicio`, `texto`, `laudo`, `amostra`,
`medida`, `veredito`, `retomada`, `erro`, `fim`), descrito no começo do arquivo. O menu mostra só o `texto`. Para testar à mão:

```bash
sudo /usr/local/lib/bb-diag/acao.py discos
```

Ctrl+C durante um teste encerra o teste e volta ao menu. No teste de vídeo em tela cheia, use Esc: as
teclas vão para o teste, não para o menu. O laudo de um teste fechado antes do fim diz que ele não
terminou, e não aprova nem reprova a peça.

## Como o laudo classifica o disco

Vale o pior sinal encontrado. O laudo sempre mostra o motivo.

| Sinal | ATENÇÃO | TROCAR |
| --- | --- | --- |
| Autoavaliação do disco | não se aplica | reprovada |
| Atributo abaixo do limite do fabricante | já ficou abaixo, ou não indica falha próxima | está abaixo e indica falha próxima |
| Setores realocados | 1 ou mais | 50 ou mais, só em HD |
| Setores pendentes | 1 ou mais | 10 ou mais |
| Setores que não puderam ser lidos | 1 ou mais | 10 ou mais |
| Erros que o disco não corrigiu | 1 ou mais | não chega a TROCAR |
| Último autoteste | falhou | não chega a TROCAR |
| Vida útil de gravação usada (SSD) | 80% ou mais | 100% ou mais |
| Temperatura na hora da leitura | HD: 60 °C · SSD SATA: 70 °C · NVMe: aviso do próprio disco | não chega a TROCAR |
| Outros avisos críticos do NVMe | aviso não reconhecido | reserva de blocos no fim, confiabilidade perdida, somente leitura, falha na proteção contra queda de energia |

- **BOM** exige a autoavaliação aprovada e ao menos um indicador de setores ou de desgaste.
  Sem isso, o laudo diz **NÃO FOI POSSÍVEL AVALIAR**.
- Os limites de 1, 10, 50, 80%, 60 °C e 70 °C são critérios do BenchBoot para a bancada, não
  da norma nem do fabricante. Estão no começo de `saude-disco.jq`.
- **ATENÇÃO** quer dizer copiar os dados e acompanhar o disco.
- Um disco pode falhar sem aviso, mesmo com resultado BOM.

O teste só consulta o disco: não grava nele, não liga o SMART e não inicia autoteste.

O laudo separa os discos do PC, os outros discos USB e o disco do BenchBoot. Cada disco aparece na
tela assim que é lido. A saúde do disco USB de onde o BB Diag iniciou não é consultada: se o
adaptador não aceitar o comando e cair, o sistema inteiro trava.

Em adaptador ou case USB, o `smartctl` escolhe o modo pelo modelo do adaptador (`auto`). Se o
modelo não está na tabela dele, o BB Diag tenta só o modo `sat`, que é padronizado. Os modos
próprios de fabricante nunca são forçados, porque outro adaptador pode interpretar mal esses
comandos.

O disco que não responde em 60 s (30 s por tentativa em USB) é deixado de lado, e o laudo segue
com os outros. Ele só é consultado de novo depois de reconectado ou de reiniciar o BB Diag.

Discos SAS, volumes RAID, eMMC, cartões e a maioria dos pendrives não podem ser avaliados.

## Histórico de Uso

Mostra quando o Windows instalado no PC foi usado pela última vez, sem iniciar esse Windows e
sem gravar no disco. Use só em equipamento seu ou com autorização do dono.

1. Bloqueia a gravação no disco interno e em todas as partições, e confere. Se o bloqueio falhar,
   ou se o disco já estiver aberto, para sem ler nada.
2. Abre cada partição do Windows só para leitura. Com BitLocker, pede a chave de recuperação e
   não a guarda. Na janela, a chave vai da tela ao `cryptsetup` só pela entrada dos programas: não passa
   por parâmetro, arquivo nem evento. Um número digitado errado é apontado antes da tentativa.
3. Copia os registros de eventos (`System`, `Security`, redes e Wi-Fi) e os arquivos `SYSTEM` e
   `SOFTWARE` do registro do Windows. Nenhum documento é copiado.
4. Fecha o disco e monta o relatório como usuário sem privilégios.

A pasta `HistoricoDeUso_<modelo>_<data>_<partição>`, dentro de `Laudos`, tem:

| Arquivo | Conteúdo |
| --- | --- |
| `relatorio.txt` | último uso, avisos, linha do tempo recente, redes usadas e setores gravados no disco |
| `linha-do-tempo.csv` | todos os eventos de ligar, desligar, suspender e entrar na sessão |
| `registros/` | cópia dos arquivos lidos e dados da leitura (`coleta.txt`) |
| `SHA256.txt` | SHA-256 de cada arquivo da pasta |

O menu de terminal e a janela fazem a mesma leitura e gravam a mesma pasta. Enquanto ela é gravada, o nome
termina em `.parcial`; parar a leitura fecha a partição e apaga o que ficou pela metade.

A pasta traz nomes de usuários, do PC e de redes. Guarde como dado pessoal e apague quando não
precisar mais.

Limites:

- As datas vêm do relógio e do fuso do PC. O relatório mostra esse relógio: compare com a hora
  certa no momento da leitura.
- O relatório avisa quando o relógio foi alterado, sem contar o acerto que o Windows faz ao voltar
  da suspensão (ele aparece na linha do tempo), ou os registros foram
  apagados, mas só quando o próprio Windows anotou isso.
- O Windows apaga registros antigos sozinho e pode ligar sem ninguém usando o PC.
- Com a Inicialização Rápida, desligar pode aparecer como suspensão.
- Mudanças que ainda estão só nos arquivos `.LOG` do registro não entram; o relatório avisa.
- Discos USB, volumes RAID e BitLocker suspenso não são lidos.
- O disco continua bloqueado para gravação até reiniciar o BB Diag.
- O relatório ajuda a assistência técnica e não substitui um laudo pericial.

O relatório sai em português ou, em sistema em outro idioma, em inglês.

## Identidade visual

A área de trabalho, o menu de boot e a tela de carregamento usam a marca do BenchBoot.

| O quê | Onde fica em `config/` |
| --- | --- |
| Papel de parede e fundo da tela de entrada | `includes.chroot/usr/share/backgrounds/benchboot/` |
| Ícones do BB Diag e do BenchBoot (cópias de `docs/marca` e `site`) | `includes.chroot/usr/share/icons/hicolor/` |
| Tema das janelas e ícones de pasta (Papirus em laranja) | `includes.chroot/usr/share/themes/BenchBoot/`, `icons/BenchBoot/` |
| Painel, fontes e cores do terminal | `includes.chroot/etc/xdg/xfce4/` |
| Tela de carregamento (Plymouth) | `includes.chroot/usr/share/plymouth/themes/benchboot/` |
| Menu de boot em UEFI e BIOS | `includes.binary/` |

Os PNGs saem dos SVGs de `linux/marca/`: edite o SVG e rode `./linux/marca/gerar-imagens.sh`. Nos
SVGs, o texto em Manrope já está em curvas, então nenhuma fonte precisa ser instalada.

## Testes automatizados

```bash
sudo apt install jq ntfs-3g python3-libevtx python3-libregf
python3 -m unittest discover -s linux/testes -v
# a janela de verdade, com um ajudante de exemplo (sem GTK 4 ou sem tela, o comando acima pula)
sudo apt install xvfb python3-gi gir1.2-gtk-4.0 librsvg2-common
xvfb-run -a /usr/bin/python3 -m unittest discover -s linux/testes -p 'test_janela_gtk.py' -v
# leitura de uma partição NTFS de verdade, numa imagem temporária (precisa de root)
sudo python3 -m unittest discover -s linux/testes -p 'test_historico_uso_coleta.py' -v
```

## Gerar a ISO

Numa máquina ou VM Debian 13 / Ubuntu 24.04+ com internet:

```bash
sudo apt install live-build
sudo ./linux/build.sh
# saída: out/BB-Diag-Linux.iso (~1,5 GB)
```

## Limites conhecidos

- NVIDIA recente com nouveau tem desempenho 3D baixo: o teste serve para estabilidade e
  artefatos, não para comparar desempenho. Se for preciso, dá para criar uma variante com o
  driver proprietário da NVIDIA.
- Tensões da fonte só aparecem em placas-mãe cujo chip de sensores o Linux reconhece
  (comum em desktops; raro em notebooks).
