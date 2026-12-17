using BenchBoot.Dominio.Comum;
using BenchBoot.Dominio.Discos;

namespace BenchBoot.Aplicacao.Discos;

/// <summary>Todos os discos físicos que o Windows enxerga agora, sem filtro.</summary>
public interface IListaDeDiscos
{
    Task<Resultado<IReadOnlyList<Disco>>> ListarAsync(CancellationToken cancelamento);
}
