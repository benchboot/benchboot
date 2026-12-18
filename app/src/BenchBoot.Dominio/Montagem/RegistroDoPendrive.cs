using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Comum;

namespace BenchBoot.Dominio.Montagem;

/// <summary>
/// O <c>benchboot.json</c> na raiz do pendrive: qual versão foi montada, quando e quais ISOs
/// o app gravou. Só os arquivos listados aqui podem ser removidos numa atualização.
/// </summary>
public sealed record RegistroDoPendrive(string Versao, DateTimeOffset MontadoEm, IReadOnlyList<ArquivoGerenciado> Arquivos)
{
    public const string NomeDoArquivo = "benchboot.json";

    private const int Formato = 1;

    private static readonly JsonSerializerOptions Escrita = new() { WriteIndented = true, IndentSize = 2 };

    public string ParaJson()
    {
        var json = new JsonObject
        {
            ["formato"] = Formato,
            ["versao"] = Versao,
            ["montadoEm"] = MontadoEm.ToString("O", CultureInfo.InvariantCulture),
            ["arquivos"] = new JsonArray([.. Arquivos.Select(a => (JsonNode)new JsonObject
            {
                ["nome"] = a.Nome,
                ["tamanho"] = a.Tamanho.Bytes,
                ["sha256"] = a.Sha256,
            })]),
        };
        return json.ToJsonString(Escrita);
    }

    /// <summary>Lê o registro. Qualquer coisa fora do formato é recusada, nunca adivinhada.</summary>
    public static Resultado<RegistroDoPendrive> Ler(string texto)
    {
        try
        {
            return LerJson(JsonNode.Parse(texto));
        }
        catch (Exception erro) when (erro is JsonException or InvalidOperationException or FormatException or ArgumentOutOfRangeException)
        {
            return Invalido();
        }
    }

    private static Resultado<RegistroDoPendrive> LerJson(JsonNode? raiz)
    {
        if (raiz is not JsonObject objeto
            || objeto["formato"]?.GetValue<int>() != Formato
            || objeto["versao"]?.GetValue<string>() is not { Length: > 0 } versao
            || objeto["montadoEm"]?.GetValue<string>() is not { } data
            || objeto["arquivos"] is not JsonArray lista)
        {
            return Invalido();
        }

        var arquivos = new List<ArquivoGerenciado>();
        foreach (var item in lista)
        {
            var nome = item?["nome"]?.GetValue<string>() ?? string.Empty;
            var sha256 = item?["sha256"]?.GetValue<string>() ?? string.Empty;
            var bytes = item?["tamanho"]?.GetValue<long>() ?? -1;
            if (!IsoDoCatalogo.NomeDeArquivoSeguro(nome) || bytes < 0 || sha256.Length != 64 || !sha256.All(char.IsAsciiHexDigit))
            {
                return Invalido();
            }

            arquivos.Add(new ArquivoGerenciado(nome, Tamanho.DeBytes(bytes), sha256.ToLowerInvariant()));
        }

        var montadoEm = DateTimeOffset.Parse(data, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        return Resultado.Sucedeu(new RegistroDoPendrive(versao, montadoEm, arquivos));
    }

    private static Resultado<RegistroDoPendrive> Invalido() =>
        Resultado.Falhou<RegistroDoPendrive>(
            "registro.invalido", "O benchboot.json do pendrive está danificado. Monte o pendrive do zero.");
}
