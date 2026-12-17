using BenchBoot.Aplicacao.Autenticacao;

namespace BenchBoot.Infraestrutura.Autenticacao;

public sealed class RelogioDoSistema(TimeProvider relogio) : IRelogio
{
    public RelogioDoSistema()
        : this(TimeProvider.System)
    {
    }

    public DateTimeOffset Agora => relogio.GetUtcNow();

    public Task AguardarAsync(TimeSpan tempo, CancellationToken cancelamento) => Task.Delay(tempo, relogio, cancelamento);
}
