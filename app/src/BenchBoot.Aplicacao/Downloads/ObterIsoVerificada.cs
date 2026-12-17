using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Comum;

namespace BenchBoot.Aplicacao.Downloads;

/// <summary>
/// Entrega o caminho de uma ISO com o SHA-256 conferido: do cache, se estiver íntegra,
/// ou baixada do Release. Arquivo com hash diferente nunca chega ao caminho final.
/// </summary>
public sealed class ObterIsoVerificada(ICacheDeIsos cache, IBaixadorDeArquivos baixador, ICalculadoraDeHash hash)
{
    public async Task<Resultado<string>> ExecutarAsync(
        IsoDoCatalogo iso, Uri origem, IProgress<long>? progresso, CancellationToken cancelamento)
    {
        if (origem.Scheme != Uri.UriSchemeHttps)
        {
            return Resultado.Falhou<string>("download.sem-https", $"A origem de {iso.Nome} não usa HTTPS.");
        }

        var final = cache.CaminhoFinal(iso);
        if (cache.Existe(final))
        {
            if (await ConfereAsync(final, iso, cancelamento))
            {
                return Resultado.Sucedeu(final);
            }

            cache.Apagar(final);
        }

        return await BaixarEConferirAsync(iso, origem, final, progresso, cancelamento);
    }

    private async Task<Resultado<string>> BaixarEConferirAsync(
        IsoDoCatalogo iso, Uri origem, string final, IProgress<long>? progresso, CancellationToken cancelamento)
    {
        var parcial = cache.CaminhoParcial(iso);
        var download = await baixador.BaixarAsync(origem, parcial, progresso, cancelamento);
        if (!download.Sucesso)
        {
            return Resultado.Falhou<string>(download.Erro!.Codigo, download.Erro.Mensagem);
        }

        if (!await ConfereAsync(parcial, iso, cancelamento))
        {
            cache.Apagar(parcial);
            return Resultado.Falhou<string>(
                "download.hash-divergente", $"{iso.Nome} chegou diferente do publicado e foi descartada. Tente de novo.");
        }

        cache.Promover(parcial, final);
        return Resultado.Sucedeu(final);
    }

    private async Task<bool> ConfereAsync(string caminho, IsoDoCatalogo iso, CancellationToken cancelamento) =>
        string.Equals(await hash.Sha256Async(caminho, cancelamento), iso.Sha256, StringComparison.OrdinalIgnoreCase);
}
