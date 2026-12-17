using System.Text.Json;
using BenchBoot.Aplicacao.Autenticacao;

namespace BenchBoot.Infraestrutura.Autenticacao;

/// <summary>Formato da sessão dentro do cofre. Conteúdo que não dá para ler vira "sem sessão".</summary>
internal static class SerializacaoDaSessao
{
    public static byte[] ParaBytes(SessaoDoGitHub sessao) => JsonSerializer.SerializeToUtf8Bytes(
        new Guardada(sessao.TokenDeAcesso, sessao.AcessoExpiraEm, sessao.TokenDeRenovacao, sessao.RenovacaoExpiraEm));

    public static SessaoDoGitHub? DeBytes(ReadOnlySpan<byte> conteudo)
    {
        try
        {
            return JsonSerializer.Deserialize<Guardada>(conteudo) is { Acesso.Length: > 0 } guardada
                ? new SessaoDoGitHub(guardada.Acesso, guardada.AcessoExpira, guardada.Renovacao, guardada.RenovacaoExpira)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record Guardada(
        string? Acesso, DateTimeOffset? AcessoExpira, string? Renovacao, DateTimeOffset? RenovacaoExpira);
}
