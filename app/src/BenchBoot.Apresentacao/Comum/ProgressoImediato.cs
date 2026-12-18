namespace BenchBoot.Apresentacao.Comum;

/// <summary>Leva cada notícia de progresso para a thread da tela, na ordem em que chegou.</summary>
internal sealed class ProgressoImediato<T>(IDespachante despachante, Action<T> acao) : IProgress<T>
{
    public void Report(T value) => despachante.Executar(() => acao(value));
}
