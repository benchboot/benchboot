# Saídas reais do `smartctl --json`

Usadas pelos testes do laudo de saúde do disco. Mudança feita nas cópias: números de série e
identificadores únicos foram removidos, e o JSON foi reformatado.

| Projeto | Licença | Arquivos |
| --- | --- | --- |
| [smartctl_exporter](https://github.com/prometheus-community/smartctl_exporter) 0.15.0, pasta `testdata` | [Apache 2.0](LICENSE-smartctl_exporter.txt) | `disco-sas`, `hd-sem-defeito`, `hd-1-setor-realocado`, `hd-304-setores-realocados`, `nvme-reprovado`, `nvme-sem-defeito`, `ssd-85-por-cento-gasto` |
| [Scrutiny](https://github.com/AnalogJ/scrutiny) 0.11.0, pasta `webapp/backend/pkg/models/testdata` | [MIT](LICENSE-scrutiny.txt) | `hd-reprovado-em-adaptador-usb`, `nvme-com-erros-de-midia`, `sem-acesso-ao-disco`, `sem-autoavaliacao`, `ssd-sem-defeito`, `volume-raid` |
