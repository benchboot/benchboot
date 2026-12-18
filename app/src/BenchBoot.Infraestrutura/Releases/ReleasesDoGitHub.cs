using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using BenchBoot.Aplicacao.Catalogo;
using BenchBoot.Dominio.Comum;

namespace BenchBoot.Infraestrutura.Releases;

/// <summary>
/// Lê os Releases pela API REST do GitHub. Os arquivos são baixados pelo endereço da API
/// (<c>/releases/assets/{id}</c>), que serve tanto repositório público quanto privado.
/// </summary>
public sealed class ReleasesDoGitHub(HttpClient cliente) : IFonteDeReleases
{
    /// <summary>Um SHA256SUMS de verdade tem poucos KB; mais que isso não é lista de hashes.</summary>
    public const int TamanhoMaximoDoTexto = 1024 * 1024;

    private const string TipoBinario = "application/octet-stream";
    private const string TipoJson = "application/vnd.github+json";

    public async Task<Resultado<IReadOnlyList<ReleasePublicado>>> ListarAsync(
        string repositorio, CancellationToken cancelamento)
    {
        var endereco = new Uri($"https://{AcessoAoGitHub.HostDaApi}/repos/{repositorio}/releases?per_page=100");
        var resposta = await PedirAsync(endereco, TipoJson, cancelamento);
        if (!resposta.Sucesso)
        {
            return Resultado.Falhou<IReadOnlyList<ReleasePublicado>>(resposta.Erro!.Codigo, resposta.Erro.Mensagem);
        }

        try
        {
            using var json = JsonDocument.Parse(resposta.Valor!);
            return Resultado.Sucedeu<IReadOnlyList<ReleasePublicado>>([.. json.RootElement.EnumerateArray()
                .Where(r => !Booleano(r, "draft"))
                .Select(LerRelease)]);
        }
        catch (Exception erro) when (erro is JsonException or InvalidOperationException or KeyNotFoundException or UriFormatException)
        {
            return Resultado.Falhou<IReadOnlyList<ReleasePublicado>>("releases.invalido", "O GitHub respondeu num formato inesperado.");
        }
    }

    public async Task<Resultado<string>> LerTextoAsync(ArquivoDoRelease arquivo, CancellationToken cancelamento)
    {
        if (arquivo.Bytes > TamanhoMaximoDoTexto)
        {
            return Resultado.Falhou<string>("releases.texto-grande", $"{arquivo.Nome} é grande demais para ser uma lista de hashes.");
        }

        var resposta = await PedirAsync(arquivo.Endereco, TipoBinario, cancelamento);
        return resposta.Sucesso
            ? Resultado.Sucedeu(Encoding.UTF8.GetString(resposta.Valor!))
            : Resultado.Falhou<string>(resposta.Erro!.Codigo, resposta.Erro.Mensagem);
    }

    private static ReleasePublicado LerRelease(JsonElement release) => new(
        release.GetProperty("tag_name").GetString()!,
        [.. release.GetProperty("assets").EnumerateArray().Select(a => new ArquivoDoRelease(
            a.GetProperty("name").GetString()!,
            a.GetProperty("size").GetInt64(),
            new Uri(a.GetProperty("url").GetString()!)))]);

    private static bool Booleano(JsonElement json, string nome) =>
        json.TryGetProperty(nome, out var valor) && valor.ValueKind == JsonValueKind.True;

    private async Task<Resultado<byte[]>> PedirAsync(Uri endereco, string aceita, CancellationToken cancelamento)
    {
        if (endereco is not { Scheme: "https", Host: AcessoAoGitHub.HostDaApi })
        {
            return Resultado.Falhou<byte[]>("releases.endereco", "Endereço fora da API do GitHub recusado.");
        }

        try
        {
            using var pedido = new HttpRequestMessage(HttpMethod.Get, endereco);
            pedido.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(aceita));
            using var resposta = await cliente.SendAsync(pedido, HttpCompletionOption.ResponseHeadersRead, cancelamento);
            var erro = ErroDaResposta(resposta.StatusCode);
            if (erro is not null)
            {
                return Resultado.Falhou<byte[]>(erro.Codigo, erro.Mensagem);
            }

            return Resultado.Sucedeu(await LerLimitadoAsync(resposta.Content, cancelamento));
        }
        catch (HttpRequestException)
        {
            return Resultado.Falhou<byte[]>("releases.rede", "Sem conexão com o GitHub. Confira a internet.");
        }
        catch (TaskCanceledException) when (!cancelamento.IsCancellationRequested)
        {
            return Resultado.Falhou<byte[]>("releases.rede", "O GitHub demorou demais para responder.");
        }
        catch (InvalidDataException)
        {
            return Resultado.Falhou<byte[]>("releases.texto-grande", "A resposta do GitHub veio grande demais.");
        }
    }

    // A lista de Releases tem dezenas de KB; o limite evita guardar na memória algo que não devia vir.
    private static async Task<byte[]> LerLimitadoAsync(HttpContent conteudo, CancellationToken cancelamento)
    {
        const int Limite = 8 * TamanhoMaximoDoTexto;
        await using var corpo = await conteudo.ReadAsStreamAsync(cancelamento);
        using var memoria = new MemoryStream();
        var bloco = new byte[81920];
        int lidos;
        while ((lidos = await corpo.ReadAsync(bloco, cancelamento)) > 0)
        {
            if (memoria.Length + lidos > Limite)
            {
                throw new InvalidDataException();
            }

            memoria.Write(bloco, 0, lidos);
        }

        return memoria.ToArray();
    }

    private static Erro? ErroDaResposta(HttpStatusCode status) => status switch
    {
        HttpStatusCode.OK => null,
        HttpStatusCode.NotFound or HttpStatusCode.Unauthorized =>
            new Erro("releases.sem-acesso", "Repositório não encontrado ou sem acesso para esta conta."),
        HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests =>
            new Erro("releases.limite", "O GitHub limitou os acessos deste PC. Entre com o GitHub ou tente mais tarde."),
        _ => new Erro("releases.servidor", $"O GitHub respondeu {(int)status}. Tente de novo mais tarde."),
    };
}
