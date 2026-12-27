# Perfil de build do BB Live

Seleção de scripts no PEBakery para o protótipo. Regra: só marcar ferramenta paga se
houver licença válida financiada pela comunidade técnica (ver o catálogo em `tools/manifest.json`).

## Base

| Script PhoenixPE | Marcar | Motivo |
| --- | --- | --- |
| Core (todos os obrigatórios) | Sim | Base |
| Shell > Explorer | Sim | Interface gráfica igual ao Windows |
| Shell > OpenShellMenu | Sim | Menu Iniciar |
| Components > WindowsPowerShell | Sim | Scripts BenchBoot (laudos) |
| Components > 310-Networking / PENetwork | Sim | Rede, internet e navegador |
| Components > 320-Audio | Sim | Teste de som |
| Components > DirectX | **Sim** | Necessário para teste 3D de GPU |
| Components > Visual C++ Runtime / .NET Runtime | Sim | Dependência de várias ferramentas |
| Drivers > Display Drivers | Sim | Driver básico de vídeo |
| Drivers > Driver Integration (Load Drivers At Startup) | **Sim** | Drivers NVIDIA/AMD/Intel da pasta `winpe/drivers` |
| Drivers > IntelRSTDriver | Sim | Enxergar SSD em modo RAID/VMD |
| MyApps > BenchBoot > BenchBoot Toolkit | **Sim** (obrigatório) | Protege os discos internos do equipamento |
| Applications > Forensic Tools > WinFE Write Protect Tool | **Não** | Troca a política de discos do BenchBoot por outra, que pode esconder o próprio pendrive |

## Ferramentas (livres ou com redistribuição permitida)

Benchmarking: CrystalDiskMark, FurMark2, Prime95 · Diagnostics: CrystalDiskInfo, Victoria ·
File Management: 7Zip, Explorer++ · File Recovery: TestDiskPhotoRec · Networking: Firefox ·
Password Recovery: NTPWEdit · System Tools: WinNTSetup, DISM++ · System Information: CPU-Z, GPU-Z ·
MyApps > BenchBoot: BenchBoot Toolkit, BatteryInfoView (BenchBoot)

> CPU-Z, GPU-Z, Victoria, WinNTSetup, NTPWEdit e FurMark2 estão como "Avaliar licença" no
> catálogo. Liberados para o protótipo interno; confirmar os termos antes de distribuir.

## Só com licença paga (deixar desmarcado até haver licença financiada pela comunidade técnica)

AIDA64 (Engineer), HWiNFO (Pro), OCCT, HD Tune Pro, MiniTool Partition Wizard,
AOMEI Partition Assistant (Technician), Emsisoft Emergency Kit, Acronis True Image,
Macrium Reflect, e qualquer outro script de ferramenta comercial do PhoenixPE.
