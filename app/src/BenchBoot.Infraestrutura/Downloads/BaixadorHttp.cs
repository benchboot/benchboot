using System.Net;
using System.Net.Http.Headers;
using BenchBoot.Aplicacao.Downloads;
using BenchBoot.Dominio.Comum;

namespace BenchBoot.Infraestrutura.Downloads;

/// <summary>
/// Download por HTTPS que continua de onde parou (cabeçalho Range). Se o servidor ignorar
/// o Range, recomeça do zero. A integridade é conferida depois, pelo SHA-256.
/// </summary>
public sealed class BaixadorHttp(HttpClient cliente) : IBaixadorDeArquivos
{
    private const int TamanhoDoBloco = 1024 * 1024;

    public async Task<Resultado> BaixarAsync(
        Uri origem, string destino, IProgress<long>? progresso, CancellationToken cancelamento)
    {
        if (origem.Scheme != Uri.UriSchemeHttps)
        {
            return Resultado.Falhou("download.sem-https", "O download só é feito por HTTPS.");
        }

        try
        {
            return await BaixarComRetomadaAsync(origem, destino, progresso, cancelamento);
        }
        catch (HttpRequestException erro)
        {
            return Resultado.Falhou("download.rede", $"Falha de rede ao baixar: {erro.Message}");
        }
        catch (IOException erro)
        {
            return Resultado.Falhou("download.disco", $"Falha ao gravar o download: {erro.Message}");
        }
    }

    private async Task<Resultado> BaixarComRetomadaAsync(
        Uri origem, string destino, IProgress<long>? progresso, CancellationToken cancelamento)
    {
        var jaBaixado = File.Exists(destino) ? new FileInfo(destino).Length : 0;

        using var pedido = new HttpRequestMessage(HttpMethod.Get, origem);

        // A API do GitHub só entrega o arquivo (e não o JSON dele) com este Accept.
        pedido.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
        if (jaBaixado > 0)
        {
            pedido.Headers.Range = new RangeHeaderValue(jaBaixado, null);
        }

        using var resposta = await cliente.SendAsync(pedido, HttpCompletionOption.ResponseHeadersRead, cancelamento);
        if (resposta.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable && jaBaixado > 0)
        {
            // O arquivo parcial já tem tudo; o SHA-256 confirma depois.
            progresso?.Report(jaBaixado);
            return Resultado.Sucedeu();
        }

        var erro = ErroDaResposta(resposta.StatusCode);
        if (erro is not null)
        {
            return erro;
        }

        var continuar = resposta.StatusCode == HttpStatusCode.PartialContent;
        var modo = continuar ? FileMode.Append : FileMode.Create;
        await using var arquivo = new FileStream(destino, modo, FileAccess.Write, FileShare.None, TamanhoDoBloco, useAsync: true);
        await using var corpo = await resposta.Content.ReadAsStreamAsync(cancelamento);
        await CopiarAsync(corpo, arquivo, continuar ? jaBaixado : 0, progresso, cancelamento);
        return Resultado.Sucedeu();
    }

    private static async Task CopiarAsync(
        Stream origem, Stream destino, long inicio, IProgress<long>? progresso, CancellationToken cancelamento)
    {
        var bloco = new byte[TamanhoDoBloco];
        var total = inicio;
        int lidos;
        while ((lidos = await origem.ReadAsync(bloco, cancelamento)) > 0)
        {
            await destino.WriteAsync(bloco.AsMemory(0, lidos), cancelamento);
            total += lidos;
            progresso?.Report(total);
        }
    }

    private static Resultado? ErroDaResposta(HttpStatusCode status) => status switch
    {
        HttpStatusCode.OK or HttpStatusCode.PartialContent => null,
        HttpStatusCode.NotFound => Resultado.Falhou("download.nao-encontrado", "O arquivo não está mais no Release."),
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
            Resultado.Falhou("download.sem-permissao", "Sua conta do GitHub não tem acesso a este arquivo."),
        _ => Resultado.Falhou("download.servidor", $"O servidor respondeu {(int)status}. Tente de novo mais tarde."),
    };
}
