using BenchBoot.Dominio.Comum;

namespace BenchBoot.Aplicacao.Downloads;

/// <summary>Baixa um arquivo, continuando de onde parou se o destino já existir.</summary>
public interface IBaixadorDeArquivos
{
    /// <summary>Baixa <paramref name="origem"/> para <paramref name="destino"/>, retomando o que já existir.</summary>
    /// <param name="progresso">Bytes já gravados no destino.</param>
    Task<Resultado> BaixarAsync(Uri origem, string destino, IProgress<long>? progresso, CancellationToken cancelamento);
}
