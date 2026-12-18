using System.Text.Json;
using BenchBoot.Aplicacao.Historico;

namespace BenchBoot.Infraestrutura.Historico;

/// <summary>As últimas montagens num JSON local. Arquivo danificado vira histórico vazio.</summary>
public sealed class HistoricoEmArquivo(string arquivo) : IHistoricoDeMontagens
{
    public const int Maximo = 20;

    private static readonly JsonSerializerOptions Formato = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <summary>Histórico padrão: %LOCALAPPDATA%\BenchBoot\historico.json.</summary>
    public static HistoricoEmArquivo DoUsuario() => new(Path.Join(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BenchBoot", "historico.json"));

    public IReadOnlyList<MontagemRegistrada> Ler()
    {
        try
        {
            return File.Exists(arquivo)
                ? JsonSerializer.Deserialize<List<MontagemRegistrada>>(File.ReadAllText(arquivo), Formato) ?? []
                : [];
        }
        catch (Exception erro) when (erro is JsonException or IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public void Adicionar(MontagemRegistrada montagem)
    {
        var lista = Ler().Prepend(montagem).Take(Maximo).ToList();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(arquivo))!);
            File.WriteAllText(arquivo, JsonSerializer.Serialize(lista, Formato));
        }
        catch (Exception erro) when (erro is IOException or UnauthorizedAccessException)
        {
            // Histórico é só conveniência: não pode atrapalhar a montagem.
        }
    }
}
