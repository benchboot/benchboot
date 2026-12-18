using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Unicode;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Comum;

namespace BenchBoot.Dominio.Menu;

/// <summary>Gera o <c>ventoy/ventoy.json</c> com o menu BenchBoot (formato do plugin do Ventoy).</summary>
public static class MenuDoVentoy
{
    public const int TempoMaximoEmSegundos = 3600;

    private static readonly JsonSerializerOptions Formato = new()
    {
        WriteIndented = true,
        IndentSize = 2,
        // Acentos saem legíveis; aspas e < > continuam escapados.
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    public static Resultado<string> Gerar(IReadOnlyCollection<ItemDoMenu> itens, OpcoesDoMenu opcoes)
    {
        if (itens.Count == 0)
        {
            return Resultado.Falhou<string>("menu.vazio", "Escolha pelo menos uma ISO para o menu.");
        }

        if (opcoes.TempoEmSegundos is < 0 or > TempoMaximoEmSegundos)
        {
            return Resultado.Falhou<string>("menu.tempo-invalido", "O tempo do menu vai de 0 a 3600 segundos.");
        }

        var ordenados = itens.OrderBy(i => OrdemDoGrupo(i.Iso.Grupo)).ToList();
        var padrao = opcoes.ArquivoPadrao ?? ordenados[0].Iso.Arquivo;
        if (!ordenados.Any(i => string.Equals(i.Iso.Arquivo, padrao, StringComparison.OrdinalIgnoreCase)))
        {
            return Resultado.Falhou<string>("menu.padrao-fora-do-menu", $"A ISO padrão \"{padrao}\" não está no menu.");
        }

        var json = new JsonObject
        {
            ["control"] = Controles(opcoes.TempoEmSegundos, padrao),
            ["menu_alias"] = Apelidos(ordenados),
            ["menu_class"] = Classes(ordenados),
        };
        return Resultado.Sucedeu(json.ToJsonString(Formato));
    }

    /// <summary>As ISOs na ordem em que aparecem no menu de boot.</summary>
    public static IReadOnlyList<IsoDoCatalogo> Ordenar(IEnumerable<IsoDoCatalogo> isos) =>
        [.. isos.OrderBy(i => OrdemDoGrupo(i.Grupo))];

    // BenchBoot (WinPE, Linux) primeiro, depois instalar Windows, depois ferramentas de terceiros.
    private static int OrdemDoGrupo(GrupoDeIso grupo) => grupo switch
    {
        GrupoDeIso.BenchBoot => 0,
        GrupoDeIso.WindowsOficial => 1,
        _ => 2,
    };

    private static JsonArray Controles(int tempo, string padrao)
    {
        var controles = new JsonArray
        {
            Controle("VTOY_DEFAULT_MENU_MODE", "0"),
            Controle("VTOY_TREE_VIEW_MENU_STYLE", "0"),
        };
        if (tempo > 0)
        {
            controles.Add(Controle("VTOY_MENU_TIMEOUT", tempo.ToString(CultureInfo.InvariantCulture)));
        }

        controles.Add(Controle("VTOY_DEFAULT_IMAGE", Caminho(padrao)));
        controles.Add(Controle("VTOY_FILT_DOT_UNDERSCORE_FILE", "1"));
        return controles;
    }

    private static JsonArray Apelidos(List<ItemDoMenu> itens) =>
        [.. itens.Select((item, i) => new JsonObject
        {
            ["image"] = Caminho(item.Iso.Arquivo),
            ["alias"] = $"{i + 1}. {TextoDeUmaLinha(item.Iso.Nome)}",
        })];

    private static JsonArray Classes(List<ItemDoMenu> itens) =>
        [.. itens
            .Where(i => !string.IsNullOrWhiteSpace(i.ClasseDoTema))
            .Select(i => new JsonObject
            {
                ["key"] = SemExtensao(i.Iso.Arquivo),
                ["class"] = i.ClasseDoTema,
            })];

    private static JsonObject Controle(string chave, string valor) => new() { [chave] = valor };

    private static string Caminho(string arquivo) => "/" + arquivo;

    private static string SemExtensao(string arquivo) => arquivo[..arquivo.LastIndexOf('.')];

    // O menu do Ventoy é de uma linha: quebras e caracteres de controle viram espaço.
    private static string TextoDeUmaLinha(string texto) =>
        string.Join(' ', new string([.. texto.Select(c => char.IsControl(c) ? ' ' : c)])
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
