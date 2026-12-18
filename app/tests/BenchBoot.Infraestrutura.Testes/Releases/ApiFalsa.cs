using System.Net;
using System.Text;

namespace BenchBoot.Infraestrutura.Testes.Releases;

/// <summary>Responde por endereço e guarda os pedidos (endereço, Accept e Authorization).</summary>
internal sealed class ApiFalsa : HttpMessageHandler
{
    private readonly Dictionary<string, (HttpStatusCode Status, byte[] Corpo)> _respostas = [];
    private readonly List<HttpResponseMessage> _criadas = [];

    public List<HttpRequestMessage> Pedidos { get; } = [];

    public Exception? Lancar { get; set; }

    public ApiFalsa Em(string endereco, string corpo, HttpStatusCode status = HttpStatusCode.OK) =>
        Em(endereco, Encoding.UTF8.GetBytes(corpo), status);

    public ApiFalsa Em(string endereco, byte[] corpo, HttpStatusCode status = HttpStatusCode.OK)
    {
        _respostas[endereco] = (status, corpo);
        return this;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Pedidos.Add(request);
        if (Lancar is not null)
        {
            throw Lancar;
        }

        var (status, corpo) = _respostas.TryGetValue(request.RequestUri!.ToString(), out var r) ? r : (HttpStatusCode.NotFound, []);
        var resposta = new HttpResponseMessage(status) { Content = new ByteArrayContent(corpo) };
        _criadas.Add(resposta);
        return Task.FromResult(resposta);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _criadas.ForEach(r => r.Dispose());
            _criadas.Clear();
        }

        base.Dispose(disposing);
    }
}
