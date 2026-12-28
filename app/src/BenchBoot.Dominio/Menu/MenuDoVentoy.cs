using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Comum;

namespace BenchBoot.Dominio.Menu;

/// <summary>Gera o <c>ventoy/ventoy.json</c> com o menu BenchBoot (formato do plugin do Ventoy).</summary>
public static class MenuDoVentoy
{
    public const int TempoMaximoEmSegundos = 3600;

    private const string PrefixoDoBbLive = "BB-Live";

    private static readonly JsonSerializerOptions Formato = new()
    {
        WriteIndented = true,
        IndentSize = 2,
        // O Ventoy não entende \uXXXX: "Memtest86+" apareceria como "Memtest86\u002B".
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Pasta do tema no pendrive, dentro de <c>ventoy/</c>.</summary>
    public const string PastaDoTema = "ventoy/benchboot";

    // Nome do arquivo -> ícone do tema (ventoy/ventoy/benchboot/icons). Sem ícone próprio, vale o genérico.
    private static readonly (string Prefixo, string Icone)[] Icones =
    [
        (PrefixoDoBbLive, "bb-live"),
        ("BB-Diag", "bb-diag"),
        ("Windows", "windows"),
        ("rescuezilla", "resgate"),
        ("mt86plus", "memoria"),
        ("memtest", "memoria"),
        ("clonezilla", "clonar"),
        ("gparted", "particoes"),
    ];

    public static Resultado<string> Gerar(IReadOnlyCollection<IsoDoCatalogo> isos, OpcoesDoMenu opcoes)
    {
        if (isos.Count == 0)
        {
            return Resultado.Falhou<string>("menu.vazio", Textos.MenuVazio);
        }

        if (opcoes.TempoEmSegundos is < 0 or > TempoMaximoEmSegundos)
        {
            return Resultado.Falhou<string>("menu.tempo-invalido", Textos.MenuTempoInvalido);
        }

        var padrao = opcoes.ArquivoPadrao ?? Padrao(isos).Arquivo;
        if (!isos.Any(i => string.Equals(i.Arquivo, padrao, StringComparison.OrdinalIgnoreCase)))
        {
            return Resultado.Falhou<string>("menu.padrao-fora-do-menu", Textos.MenuPadraoForaDoMenu(padrao));
        }

        var ordenadas = Ordenar(isos);
        var json = new JsonObject
        {
            ["control"] = Controles(opcoes.TempoEmSegundos, padrao),
            ["theme"] = Tema(),
            ["menu_alias"] = Apelidos(ordenadas),
            ["menu_class"] = Classes(ordenadas),
        };
        return Resultado.Sucedeu(json.ToJsonString(Formato));
    }

    /// <summary>As ISOs na ordem em que o Ventoy as mostra: pelo nome do arquivo, sem diferenciar maiúsculas.</summary>
    public static IReadOnlyList<IsoDoCatalogo> Ordenar(IEnumerable<IsoDoCatalogo> isos) =>
        [.. isos.OrderBy(i => i.Arquivo, StringComparer.OrdinalIgnoreCase)];

    /// <summary>A ISO que abre sozinha: o BB Live; sem ele, a primeira do BenchBoot, do Windows ou de terceiros.</summary>
    public static IsoDoCatalogo Padrao(IEnumerable<IsoDoCatalogo> isos) =>
        Ordenar(isos)
            .OrderBy(i => i.Arquivo.StartsWith(PrefixoDoBbLive, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(i => OrdemDoGrupo(i.Grupo))
            .First();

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
        // Sem isto, o Ventoy para em "Boot in normal mode" e a ISO padrão não abre sozinha.
        controles.Add(Controle("VTOY_SECONDARY_BOOT_MENU", "0"));
        controles.Add(Controle("VTOY_MENU_LANGUAGE", IdiomaDoVentoy()));
        return controles;
    }

    // O mesmo idioma dos textos do app.
    private static string IdiomaDoVentoy() => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName switch
    {
        "pt" => "pt_BR",
        "es" => "es_ES",
        _ => "en_US",
    };

    private static JsonObject Tema() => new()
    {
        ["file"] = $"/{PastaDoTema}/theme.txt",
        // O Ventoy usa a primeira resolução que a tela aceitar.
        ["gfxmode"] = "1920x1080,1366x768,1280x720,1024x768,auto",
        ["ventoy_left"] = "8%",
        ["ventoy_top"] = "100%-30",
        ["ventoy_color"] = "#6E6B66",
        ["fonts"] = new JsonArray($"/{PastaDoTema}/manrope-22.pf2", $"/{PastaDoTema}/manrope-14.pf2"),
    };

    private static JsonArray Apelidos(IReadOnlyList<IsoDoCatalogo> isos) =>
        [.. isos.Select(iso => new JsonObject
        {
            ["image"] = Caminho(iso.Arquivo),
            ["alias"] = TextoDeUmaLinha(iso.Nome),
        })];

    private static JsonArray Classes(IReadOnlyList<IsoDoCatalogo> isos) =>
        [.. from iso in isos
            let icone = Icones.FirstOrDefault(i => iso.Arquivo.StartsWith(i.Prefixo, StringComparison.OrdinalIgnoreCase)).Icone
            where icone is not null
            select new JsonObject
            {
                ["key"] = SemExtensao(iso.Arquivo),
                ["class"] = icone,
            }];

    private static JsonObject Controle(string chave, string valor) => new() { [chave] = valor };

    private static string Caminho(string arquivo) => "/" + arquivo;

    private static string SemExtensao(string arquivo) => arquivo[..arquivo.LastIndexOf('.')];

    // O menu do Ventoy é de uma linha: quebras e caracteres de controle viram espaço.
    private static string TextoDeUmaLinha(string texto) =>
        string.Join(' ', new string([.. texto.Select(c => char.IsControl(c) ? ' ' : c)])
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
