using BenchBoot.Dominio.Comum;
using BenchBoot.Dominio.Discos;

namespace BenchBoot.Aplicacao.Discos;

/// <summary>Pendrives que podem aparecer na tela. Discos internos nem chegam lá.</summary>
public sealed class ListarPendrives(IListaDeDiscos lista)
{
    public async Task<Resultado<IReadOnlyList<Disco>>> ExecutarAsync(CancellationToken cancelamento)
    {
        var discos = await lista.ListarAsync(cancelamento);
        return discos.Sucesso ? Resultado.Sucedeu(RegrasDoDisco.FiltrarPendrives(discos.Valor!)) : discos;
    }
}
