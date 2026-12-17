# Arquitetura (resumo)

Resumo das decisões de arquitetura do pendrive BenchBoot.

```
Pendrive (Ventoy, BIOS + UEFI + Secure Boot)
├── BB-Live.iso        PhoenixPE + scripts BenchBoot + drivers de vídeo (interface gráfica completa)
├── BB-Diag-Linux.iso   Debian Live: GPU, bateria, fonte, CPU/RAM com laudos
├── *.iso                      Windows oficial, Clonezilla, Rescuezilla, GParted, Memtest86+ ...
├── Laudos/                    Laudos gerados pelos dois sistemas
└── ventoy/ventoy.json         Menu e nomes BenchBoot
```

Decisões tomadas (16/12/2026):

1. Motor de boot: Ventoy, sem fork.
2. WinPE: PhoenixPE com interface gráfica completa, como no Windows comum.
3. Testes de GPU, bateria e fonte: nas duas frentes (WinPE e Linux Live) até o protótipo
   mostrar qual funciona melhor em cada caso.
4. Nada de software pirata: só livre, gratuito com uso comercial permitido, ou licenciado.
5. Binários de terceiros nunca vão para o Git; os scripts baixam da fonte oficial.
6. ISOs ficam nos Releases do GitHub, com versões SemVer (ver `CONTRIBUTING.md`).
