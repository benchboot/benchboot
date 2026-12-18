using System.Net;
using System.Net.Http.Headers;

namespace BenchBoot.Infraestrutura.Testes.Downloads;

/// <summary>Servidor HTTP em memória que respeita (ou ignora) o cabeçalho Range.</summary>
internal sealed class HttpFalso(byte[] conteudo, bool aceitaRange = true, HttpStatusCode? statusFixo = null)
    : HttpMessageHandler
{
    private readonly List<HttpResponseMessage> _respostas = [];

    public List<RangeHeaderValue?> RangesRecebidos { get; } = [];

    public List<string> AcceptsRecebidos { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RangesRecebidos.Add(request.Headers.Range);
        AcceptsRecebidos.Add(request.Headers.Accept.ToString());
        if (statusFixo is { } status)
        {
            return Responder(new HttpResponseMessage(status));
        }

        var inicio = request.Headers.Range?.Ranges.First().From;
        if (aceitaRange && inicio is { } de)
        {
            if (de >= conteudo.Length)
            {
                return Responder(new HttpResponseMessage(HttpStatusCode.RequestedRangeNotSatisfiable));
            }

            var parte = new ByteArrayContent(conteudo, (int)de, conteudo.Length - (int)de);
            parte.Headers.ContentRange = new ContentRangeHeaderValue(de, conteudo.Length - 1, conteudo.Length);
            return Responder(new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = parte });
        }

        return Responder(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(conteudo) });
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

    private Task<HttpResponseMessage> Responder(HttpResponseMessage resposta)
    {
        _respostas.Add(resposta);
        return Task.FromResult(resposta);
    }
}
