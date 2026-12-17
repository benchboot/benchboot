using BenchBoot.Aplicacao.Autenticacao;

namespace BenchBoot.Aplicacao.Testes.Autenticacao;

/// <summary>Relógio que avança na hora em que alguém espera, sem esperar de verdade.</summary>
internal sealed class RelogioFalso(DateTimeOffset inicio) : IRelogio
{
    public DateTimeOffset Agora { get; private set; } = inicio;

    public List<TimeSpan> Esperas { get; } = [];

    public Task AguardarAsync(TimeSpan tempo, CancellationToken cancelamento)
    {
        cancelamento.ThrowIfCancellationRequested();
        Esperas.Add(tempo);
        Agora += tempo;
        return Task.CompletedTask;
    }
}
