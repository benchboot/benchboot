using BenchBoot.Aplicacao.Autenticacao;
using BenchBoot.Aplicacao.Catalogo;
using BenchBoot.Aplicacao.Discos;
using BenchBoot.Aplicacao.Downloads;
using BenchBoot.Aplicacao.Gravacao;
using BenchBoot.Aplicacao.Historico;
using BenchBoot.Aplicacao.Montagem;

namespace BenchBoot.Apresentacao.Comum;

/// <summary>Casos de uso e serviços que as telas usam, montados uma vez na abertura do app.</summary>
public sealed record ServicosDoApp(
    CarregarCatalogo Catalogo,
    ListarPendrives Pendrives,
    IArquivosDoPendrive Arquivos,
    MontarPendrive Montar,
    ICacheDeIsos Cache,
    IHistoricoDeMontagens Historico,
    EntrarComGitHub Entrar,
    ObterSessaoDoGitHub ObterSessao,
    ICofreDeCredenciais Cofre,
    ISessaoEmUso SessaoEmUso,
    IRelogio Relogio,
    IDespachante Despachante,
    INavegadorExterno Navegador,
    IEjetorDeUnidade Ejetor,
    IRegistroDoApp Registro);
