# BenchBoot (English summary)

**The open-source service USB drive for computer repair shops.**

BenchBoot boots any PC, in BIOS or UEFI mode and with Secure Boot on, from a single USB
drive built on [Ventoy](https://www.ventoy.net). The main documentation is in Brazilian
Portuguese ([README.md](README.md)); this page is a short English overview.

## What is in the drive

| Component | What it is |
| --- | --- |
| **BB Live** | Windows Live environment (WinPE, built with PhoenixPE) with a full graphical shell and the usual repair tools |
| **BB Diag** | Debian Live with `bb-diag`: GPU, battery, power supply, CPU, RAM and disk health tests, with a report saved on the drive |
| **BB Maker** | Windows app (C#/.NET) that prepares the drive: installs Ventoy, downloads the images and checks every SHA-256 before copying |
| Third-party tools | Clonezilla, Rescuezilla, GParted and Memtest86+, unchanged, mirrored with SHA-256 |

No cracked or "activated" software: only free/open-source tools, freeware allowed for
commercial use, or licensed tools.

## What is open and what is separate

**Open and free, including for commercial use:** BB Maker, BB Live, BB Diag and everything on
the drive, under the [MIT License](LICENSE). No account, no data sent anywhere, and the tests
run offline. Reports are saved in the `Laudos` folder on the drive itself.

**BenchBoot Cloud *(coming later)*:** a paid online service by Fabrintek, separate from this
repository and not covered by the MIT License. It will bring together reports with the
shop's own branding, the history of each device and sending the report to the customer. The
open core does not depend on it.

## Use and build

- Download images from the [Releases](https://github.com/benchboot/benchboot/releases);
  every file has a SHA-256 checksum.
- Build steps: [`winpe/README.md`](winpe/README.md) (BB Live), [`linux/README.md`](linux/README.md)
  (BB Diag), [`app/README.md`](app/README.md) (BB Maker).
- Run the app tests with `dotnet test app/BenchBoot.slnx`.

## Contributing and security

- Bug reports and comments in English are welcome in the
  [issues](https://github.com/benchboot/benchboot/issues). Contribution rules:
  [CONTRIBUTING.md](CONTRIBUTING.md) (Portuguese).
- Report vulnerabilities privately, as described in [SECURITY.md](SECURITY.md).
- See [PRIVACY.md](PRIVACY.md) and [CODE_SIGNING_POLICY.md](CODE_SIGNING_POLICY.md) for privacy and code signing policies.

## License

Code under the [MIT License](LICENSE), © Fabrintek. Third-party tools keep their own
licenses: see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
