# Privacy Policy / Política de privacidade

*(English below / Português acima)*

## Português

O núcleo aberto do **BenchBoot** (BB Maker, BB Live, BB Diag, scripts e ISOs espelhadas) é
desenvolvido pela **Fabrintek** sob a licença MIT e foi projetado para rodar **sem conta, sem
telemetria e sem envio de dados pessoais**.

### O que cada produto acessa ou armazena

- **BB Maker (Windows):**
  - Não coleta nem envia telemetria, métricas ou dados de uso.
  - Acessa apenas os endereços necessários para baixar as imagens e metadados solicitados
    pelo usuário (Releases do GitHub em `api.github.com` / `github.com` e, quando solicitado
    explicitamente, os servidores oficiais da Microsoft para ISOs do Windows).
  - **Login opcional no GitHub:** usado apenas para acessar Releases privados autorizados
    pela própria conta do usuário. O token fica armazenado **somente na máquina do usuário**,
    em `%LOCALAPPDATA%\BenchBoot\sessao.bin`, criptografado com **Windows DPAPI**
    (`DataProtectionScope.CurrentUser`).
  - Histórico de montagens, logs locais e cache de ISOs ficam exclusivamente em
    `%LOCALAPPDATA%\BenchBoot`.
- **BB Diag (Linux Live) e BB Live (Windows Live):**
  - Rodam **100% offline**.
  - Os laudos de diagnóstico são gravados apenas na pasta `Laudos` do próprio pendrive.
  - Os relatórios podem conter informações técnicas da máquina testada (modelo, componentes e,
    em alguns casos, número de série); quem controla, guarda e decide compartilhar esses
    arquivos é o técnico/usuário que executou a ferramenta.

### Regra de telemetria

Nenhuma telemetria é coletada hoje. Se um recurso opcional de telemetria existir no futuro,
ele será **desligado por padrão**, exigirá consentimento explícito, informará exatamente o
que será enviado, poderá ser desligado a qualquer momento e não incluirá identificadores
pessoais.

### Contato

Dúvidas sobre privacidade ou segurança podem ser encaminhadas conforme descrito em
[SECURITY.md](SECURITY.md) ou em uma issue pública no repositório.

---

## English

The open-source core of **BenchBoot** (BB Maker, BB Live, BB Diag, scripts, and mirrored ISOs)
is maintained by **Fabrintek** under the MIT License and is built to run **without accounts,
without telemetry, and without sending personal data**.

### What each product accesses or stores

- **BB Maker (Windows):**
  - Does not collect or send telemetry, analytics, or usage data.
  - Connects only to the endpoints required to fetch the images and release metadata requested
    by the user (GitHub Releases via `api.github.com` / `github.com`, and official Microsoft
    endpoints when downloading Windows ISOs).
  - **Optional GitHub sign-in:** used only to access private Releases authorized by the
    user's own account. The token is stored **locally only** at
    `%LOCALAPPDATA%\BenchBoot\sessao.bin`, encrypted with **Windows DPAPI**
    (`DataProtectionScope.CurrentUser`).
  - Build history, local logs, and cached ISOs remain strictly inside
    `%LOCALAPPDATA%\BenchBoot`.
- **BB Diag (Linux Live) and BB Live (Windows Live):**
  - Run **100% offline**.
  - Diagnostic reports are saved only to the `Laudos` folder on the USB drive itself.
  - Reports may contain hardware details from the tested machine (model, components, and
    sometimes serial numbers); the technician/user running the tool fully controls those
    files and decides whether to share them.

### Telemetry rule

No telemetry is collected today. If optional telemetry is ever introduced, it must be **off
by default**, require explicit opt-in consent, explain clearly what is sent, be easy to turn
off at any time, and contain no personal identifiers.

### Contact

Privacy or security questions can be reported as described in [SECURITY.md](SECURITY.md) or
via a public issue in this repository.
