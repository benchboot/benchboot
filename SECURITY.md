# Política de segurança

## Versões com suporte

| Componente | Versão com correções de segurança |
| --- | --- |
| Sistema Live (tags `vX.Y.Z`) | Só a versão estável mais recente |
| App do pendrive (tags `app-vX.Y.Z`) | Só a versão estável mais recente |
| Espelho de ISOs de terceiros (tags `isos-vX.Y.Z`) | Só o Release mais recente; falhas nas ferramentas em si devem ser relatadas ao projeto de origem |

## Como relatar uma vulnerabilidade

**Não abra uma issue pública.** Use o [relato privado de vulnerabilidades do GitHub](https://github.com/benchboot/benchboot/security/advisories/new)
(aba **Security** > **Report a vulnerability**).

Inclua, se puder:

- o componente e a versão (tag) afetados;
- os passos para reproduzir;
- o impacto esperado (por exemplo: execução de código ao montar o pendrive, ISO
  adulterada aceita sem erro de hash, token exposto em log de workflow).

Prazos que a Fabrintek se compromete a seguir:

- confirmação de recebimento em até **5 dias úteis**;
- avaliação inicial em até **10 dias úteis**;
- correção ou mitigação publicada assim que possível, com crédito a quem relatou (se
  desejar), por meio de um GitHub Security Advisory.

## Escopo

Dentro do escopo: scripts e workflows deste repositório, o app do pendrive, a
verificação de hash e de assinatura das ISOs e dos binários publicados nos Releases.

Fora do escopo: falhas nas ferramentas de terceiros (Ventoy, Clonezilla, GParted,
Rescuezilla, Memtest86+, PhoenixPE, pacotes Debian etc.). Relate ao projeto de origem;
se a falha afetar o pendrive BenchBoot, avise também por aqui para atualizarmos a versão.

## Integridade dos downloads

Todo arquivo publicado nos Releases vem com SHA-256 (`*.sha256` ou `SHA256SUMS`).
Quando o repositório for público, os builds feitos no GitHub Actions também terão
*attestation* de procedência, que pode ser conferida com:

```sh
gh attestation verify <arquivo> --repo benchboot/benchboot
```
