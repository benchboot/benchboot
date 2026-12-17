using System.Net;
using System.Text;

namespace BenchBoot.Infraestrutura.Testes.Autenticacao;

/// <summary>Responde como o github.com, uma resposta por pedido, e guarda o formulário recebido.</summary>
internal sealed class GitHubFalso : HttpMessageHandler
{
    private readonly Queue<(HttpStatusCode Status, string Json)> _fila = new();
    private readonly List<HttpResponseMessage> _respostas = [];

    public List<(Uri Endereco, string Accept, Dictionary<string, string> Formulario)> Pedidos { get; } = [];

    public GitHubFalso Responde(string json, HttpStatusCode status = HttpStatusCode.OK)
    {
        _fila.Enqueue((status, json));
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var corpo = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var formulario = corpo.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(par => par.Split('='))
            .ToDictionary(par => Uri.UnescapeDataString(par[0]), par => Uri.UnescapeDataString(par[1]));
        Pedidos.Add((request.RequestUri!, request.Headers.Accept.ToString(), formulario));

        var (status, json) = _fila.Dequeue();
        var resposta = new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        _respostas.Add(resposta);
        return resposta;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var resposta in _respostas)
            {
                resposta.Dispose();
            }

            _respostas.Clear();
        }

        base.Dispose(disposing);
    }
}
