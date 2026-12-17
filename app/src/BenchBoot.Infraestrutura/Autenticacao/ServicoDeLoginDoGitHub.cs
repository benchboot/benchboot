using System.Net.Http.Headers;
using System.Text.Json;
using BenchBoot.Aplicacao.Autenticacao;
using BenchBoot.Dominio.Comum;

namespace BenchBoot.Infraestrutura.Autenticacao;

/// <summary>
/// Device flow do GitHub App: pede o código, consulta a autorização e renova o token.
/// Nenhum token aparece em mensagem de erro.
/// </summary>
public sealed class ServicoDeLoginDoGitHub(HttpClient cliente, string clientId, TimeProvider relogio)
    : IServicoDeLoginDoGitHub
{
    private static readonly Uri EnderecoDoCodigo = new("https://github.com/login/device/code");
    private static readonly Uri EnderecoDoToken = new("https://github.com/login/oauth/access_token");

    public Task<Resultado<CodigoDeAcesso>> IniciarAsync(CancellationToken cancelamento) =>
        PedirAsync(EnderecoDoCodigo, [new("client_id", clientId)], LerCodigo, cancelamento);

    public Task<Resultado<RespostaDaConsulta>> ConsultarAsync(string codigoDoDispositivo, CancellationToken cancelamento) =>
        PedirAsync(
            EnderecoDoToken,
            [
                new("client_id", clientId),
                new("device_code", codigoDoDispositivo),
                new("grant_type", "urn:ietf:params:oauth:grant-type:device_code"),
            ],
            LerConsulta,
            cancelamento);

    public Task<Resultado<SessaoDoGitHub>> RenovarAsync(string tokenDeRenovacao, CancellationToken cancelamento) =>
        PedirAsync(
            EnderecoDoToken,
            [
                new("client_id", clientId),
                new("grant_type", "refresh_token"),
                new("refresh_token", tokenDeRenovacao),
            ],
            LerRenovacao,
            cancelamento);

    private async Task<Resultado<T>> PedirAsync<T>(
        Uri endereco,
        KeyValuePair<string, string>[] campos,
        Func<JsonElement, Resultado<T>> ler,
        CancellationToken cancelamento)
    {
        try
        {
            using var pedido = new HttpRequestMessage(HttpMethod.Post, endereco) { Content = new FormUrlEncodedContent(campos) };
            pedido.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var resposta = await cliente.SendAsync(pedido, cancelamento);
            if (!resposta.IsSuccessStatusCode)
            {
                return Resultado.Falhou<T>(
                    "login.servidor", $"O GitHub respondeu {(int)resposta.StatusCode}. Tente de novo mais tarde.");
            }

            await using var corpo = await resposta.Content.ReadAsStreamAsync(cancelamento);
            using var json = await JsonDocument.ParseAsync(corpo, cancellationToken: cancelamento);
            return ler(json.RootElement);
        }
        catch (HttpRequestException)
        {
            return Resultado.Falhou<T>("login.rede", "Sem conexão com o GitHub. Confira a internet.");
        }
        catch (TaskCanceledException) when (!cancelamento.IsCancellationRequested)
        {
            return Resultado.Falhou<T>("login.rede", "O GitHub demorou demais para responder.");
        }
        catch (JsonException)
        {
            return RespostaInvalida<T>();
        }
    }

    private Resultado<CodigoDeAcesso> LerCodigo(JsonElement json)
    {
        if (Texto(json, "error") is { } erro)
        {
            return erro == "device_flow_disabled"
                ? Resultado.Falhou<CodigoDeAcesso>("login.desativado", "O login pelo navegador está desligado no GitHub App.")
                : ErroDoGitHub<CodigoDeAcesso>(erro);
        }

        if (Texto(json, "device_code") is not { } dispositivo
            || Texto(json, "user_code") is not { } usuario
            || Texto(json, "verification_uri") is not { } endereco
            || Segundos(json, "expires_in") is not { } validade
            || Segundos(json, "interval") is not { } intervalo
            || !EnderecoDoGitHub(endereco, out var uri))
        {
            return RespostaInvalida<CodigoDeAcesso>();
        }

        return Resultado.Sucedeu(new CodigoDeAcesso(usuario, uri, dispositivo, intervalo, relogio.GetUtcNow() + validade));
    }

    private Resultado<RespostaDaConsulta> LerConsulta(JsonElement json) => Texto(json, "error") switch
    {
        null => LerSessao(json) is { } sessao
            ? Resultado.Sucedeu(RespostaDaConsulta.Concedido(sessao))
            : RespostaInvalida<RespostaDaConsulta>(),
        "authorization_pending" => Resultado.Sucedeu(RespostaDaConsulta.Pendente),
        "slow_down" => Resultado.Sucedeu(RespostaDaConsulta.Devagar(Segundos(json, "interval"))),
        "expired_token" => Resultado.Sucedeu(RespostaDaConsulta.Expirou),
        "access_denied" => Resultado.Sucedeu(RespostaDaConsulta.Negado),
        var erro => ErroDoGitHub<RespostaDaConsulta>(erro),
    };

    private Resultado<SessaoDoGitHub> LerRenovacao(JsonElement json) => Texto(json, "error") switch
    {
        null => LerSessao(json) is { } sessao ? Resultado.Sucedeu(sessao) : RespostaInvalida<SessaoDoGitHub>(),
        "bad_refresh_token" => Resultado.Falhou<SessaoDoGitHub>(
            "login.renovacao-recusada", "O GitHub não aceitou mais a sessão guardada. Entre de novo."),
        var erro => ErroDoGitHub<SessaoDoGitHub>(erro),
    };

    private SessaoDoGitHub? LerSessao(JsonElement json)
    {
        if (Texto(json, "access_token") is not { Length: > 0 } acesso)
        {
            return null;
        }

        var agora = relogio.GetUtcNow();
        return new SessaoDoGitHub(
            acesso,
            agora + Segundos(json, "expires_in"),
            Texto(json, "refresh_token"),
            agora + Segundos(json, "refresh_token_expires_in"));
    }

    private static bool EnderecoDoGitHub(string texto, out Uri endereco) =>
        Uri.TryCreate(texto, UriKind.Absolute, out endereco!)
        && endereco.Scheme == Uri.UriSchemeHttps
        && string.Equals(endereco.Host, "github.com", StringComparison.OrdinalIgnoreCase);

    private static string? Texto(JsonElement json, string nome) =>
        json.ValueKind == JsonValueKind.Object
        && json.TryGetProperty(nome, out var valor)
        && valor.ValueKind == JsonValueKind.String
            ? valor.GetString()
            : null;

    private static TimeSpan? Segundos(JsonElement json, string nome) =>
        json.ValueKind == JsonValueKind.Object
        && json.TryGetProperty(nome, out var valor)
        && valor.ValueKind == JsonValueKind.Number
        && valor.TryGetInt32(out var segundos)
        && segundos > 0
            ? TimeSpan.FromSeconds(segundos)
            : null;

    private static Resultado<T> ErroDoGitHub<T>(string erro) =>
        Resultado.Falhou<T>("login.servidor", $"O GitHub recusou o pedido ({erro}).");

    private static Resultado<T> RespostaInvalida<T>() =>
        Resultado.Falhou<T>("login.resposta-invalida", "O GitHub mandou uma resposta inesperada. Tente de novo.");
}
