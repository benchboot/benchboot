namespace BenchBoot.Aplicacao.Autenticacao;

/// <summary>Hora atual e espera, para os testes não dependerem do relógio de verdade.</summary>
public interface IRelogio
{
    DateTimeOffset Agora { get; }

    Task AguardarAsync(TimeSpan tempo, CancellationToken cancelamento);
}
