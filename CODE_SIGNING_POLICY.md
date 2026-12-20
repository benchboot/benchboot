# Code Signing Policy / Política de assinatura de código

This program uses free code signing provided by [SignPath.io](https://signpath.io/) and a
certificate issued by the [SignPath Foundation](https://signpath.org/).

> Este programa utiliza assinatura de código gratuita fornecida por [SignPath.io](https://signpath.io/)
> e certificado emitido pela [SignPath Foundation](https://signpath.org/).

> **Status:** Candidatura em preparação / Application in progress. Releases anteriores a essa
> aprovação são publicados sem assinatura Authenticode, mas com hash SHA-256, SBOM CycloneDX e
> *attestation* de procedência do GitHub Actions (`gh attestation verify`).

## Project scope / Escopo

- **Signed artifacts:** Windows binaries and installers of **BB Maker** (`BenchBoot.exe` and
  `BB-Maker-*-win-x64-setup.exe`), built exclusively from the public repository
  `github.com/benchboot/benchboot` via GitHub Actions.
- **Third-party binaries:** Third-party tools redistributed alongside BB Maker (for example,
  Ventoy and mirrored ISOs) are **not** modified and are **not** re-signed by this project.

## Team roles / Papéis

- **Committers and reviewers:** Members of the `benchboot` organization with write access to
  `benchboot/benchboot`. All changes to `main` require a pull request with passing CI and
  security checks (CodeQL, Trivy, gitleaks, dependency review, and automated tests).
- **Approvers (signing requests):** Fábio Mendes (`@mendsec`), project maintainer at Fabrintek.

## Build and release integrity / Integridade do build

- Every signed build must originate from a GitHub Actions workflow run on the `main` branch
  with pinned commit SHAs for third-party actions.
- Builds publish SHA-256 checksums, a CycloneDX SBOM, and GitHub artifact provenance
  attestations.

## Privacy policy / Política de privacidade

See [PRIVACY.md](PRIVACY.md) for what data BenchBoot tools process and what network
endpoints they contact.

> Consulte [PRIVACY.md](PRIVACY.md) para saber quais dados as ferramentas do BenchBoot tratam
> e quais endereços de rede acessam.

## Contact and security reports / Contato e segurança

To report a security vulnerability or suspected misuse of a signed binary, follow
[SECURITY.md](SECURITY.md).
