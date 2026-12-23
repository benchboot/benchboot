using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace BenchBoot.Arquitetura.Testes;

/// <summary>
/// O app segue o idioma do Windows: todo texto visível mora nos recursos <c>Textos.resx</c> (inglês, usado
/// também quando o Windows está num idioma sem tradução) e <c>Textos.pt.resx</c> (português), e a classe
/// <c>Textos</c> de cada camada é gerada por <c>build/gerar_textos.py</c>.
/// </summary>
public partial class TextosTestes
{
    private static readonly string[] Idiomas = ["pt", "es"];

    // Textos que não mudam com o idioma: marcas, nomes técnicos e nomes de arquivo.
    private static readonly HashSet<string> TextosFixos =
    [
        "BB Maker",
        "BB Maker · BenchBoot",
        "Secure Boot",
        "GitHub",
        "BB Live: Windows Live (WinPE)",
        "Clonezilla Live",
        "GParted Live",
        "Ventoy2Disk.exe",
        "BENCHBOOT",

        // Textos que o app lê de outros programas (log do Ventoy e WMI), não mostra.
        "] Ventoy CLI install",
        "] Ventoy CLI update",
        "CLI FAILED",
        "Removable Media",
    ];

    public static TheoryData<string> CamadasComTextos =>
        [Camadas.Dominio, Camadas.Aplicacao, Camadas.Infraestrutura, Camadas.Apresentacao];

    [Theory]
    [MemberData(nameof(CamadasComTextos))]
    public void Recursos_CadaIdiomaTemAsMesmasChavesEOsMesmosEspacos(string camada)
    {
        var ingles = LerRecursos(camada, null);
        ingles.ShouldNotBeEmpty();
        foreach (var idioma in Idiomas)
        {
            var traducao = LerRecursos(camada, idioma);
            traducao.Keys.ShouldBe(ingles.Keys, ignoreOrder: true, $"{camada}: Textos.{idioma}.resx");
            foreach (var (chave, texto) in ingles)
            {
                traducao[chave].ShouldNotBeNullOrWhiteSpace($"{camada}: {chave} vazio em {idioma}");
                Espacos(traducao[chave]).ShouldBe(Espacos(texto), $"{camada}: {chave} em {idioma}");
            }
        }
    }

    [Theory]
    [MemberData(nameof(CamadasComTextos))]
    public void ClasseTextos_TemUmMembroPorChaveComOsArgumentosDoTexto(string camada)
    {
        var classe = Camadas.Carregar(camada).GetType($"{camada}.Textos");
        classe.ShouldNotBeNull($"{camada}.Textos não existe: rode build/gerar_textos.py");
        const BindingFlags Estaticos = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var membros = classe.GetProperties(Estaticos).Select(p => (p.Name, Argumentos: 0))
            .Concat(classe.GetMethods(Estaticos).Where(m => !m.IsSpecialName && m.Name != "Obter")
                .Select(m => (m.Name, Argumentos: m.GetParameters().Length)))
            .ToDictionary(m => m.Name, m => m.Argumentos);

        var recursos = LerRecursos(camada, null);
        membros.Keys.ShouldBe(recursos.Keys, ignoreOrder: true, $"{camada}.Textos desatualizado: rode build/gerar_textos.py");
        foreach (var (chave, texto) in recursos)
        {
            membros[chave].ShouldBe(Espacos(texto).Count, $"{camada}.Textos.{chave}");
        }
    }

    [Theory]
    [MemberData(nameof(CamadasComTextos))]
    public void ClasseTextos_DevolveOTextoDeCadaIdiomaJaPreenchido(string camada)
    {
        var classe = Camadas.Carregar(camada).GetType($"{camada}.Textos")!;
        (string Cultura, string? Idioma)[] idiomas = [("en-US", null), ("pt-BR", "pt"), ("es-MX", "es")];
        foreach (var (cultura, idioma) in idiomas)
        {
            using var _ = BenchBoot.Testes.Comum.Idioma.Usar(cultura);
            foreach (var (chave, texto) in LerRecursos(camada, idioma))
            {
                var argumentos = Enumerable.Range(0, Espacos(texto).Count).Select(i => (object?)$"<{i}>").ToArray();
                var obtido = argumentos.Length == 0
                    ? (string)classe.GetProperty(chave, BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!
                    : (string)classe.GetMethod(chave, BindingFlags.Public | BindingFlags.Static)!.Invoke(null, argumentos)!;
                obtido.ShouldBe(Espaco().Replace(texto, m => $"<{m.Groups[1].Value}>"), $"{camada}.Textos.{chave} em {cultura}");
            }
        }
    }

    [Fact]
    public void CodigoFonte_NaoTemTextoVisivelForaDosRecursos()
    {
        var achados = new List<string>();
        foreach (var arquivo in ArquivosDoApp("*.cs"))
        {
            var linhas = File.ReadAllLines(arquivo);
            for (var i = 0; i < linhas.Length; i++)
            {
                var linha = SemComentario(linhas[i]);
                var linhaAtual = i + 1;
                achados.AddRange(Literais().Matches(linha)
                    .Select(m => m.Groups["texto"].Value)
                    .Where(texto => ParecemPalavras(texto))
                    .Select(texto => $"{Relativo(arquivo)}:{linhaAtual}: \"{texto}\""));
            }
        }

        achados.ShouldBeEmpty("Texto visível fora de Textos.resx. Leve-o para os recursos da camada.");
    }

    [Fact]
    public void Xaml_NaoTemTextoVisivelForaDosRecursos()
    {
        var achados = new List<string>();
        foreach (var arquivo in ArquivosDoApp("*.xaml"))
        {
            var xaml = XDocument.Load(arquivo, LoadOptions.SetLineInfo);
            foreach (var elemento in xaml.Descendants())
            {
                var atributos = elemento.Attributes().Where(a => AtributosVisiveis.Contains(a.Name.LocalName)
                    && !a.Value.StartsWith('{') && ParecemPalavras(a.Value, minimoDePalavras: 1));
                achados.AddRange(atributos.Select(a => $"{Relativo(arquivo)}:{((System.Xml.IXmlLineInfo)a).LineNumber}: {a.Name.LocalName}=\"{a.Value}\""));
                var textoSolto = string.Concat(elemento.Nodes().OfType<XText>().Select(t => t.Value)).Trim();
                if (ParecemPalavras(textoSolto, minimoDePalavras: 1))
                {
                    achados.Add($"{Relativo(arquivo)}:{((System.Xml.IXmlLineInfo)elemento).LineNumber}: <{elemento.Name.LocalName}>{textoSolto}");
                }
            }
        }

        achados.ShouldBeEmpty("Texto visível no XAML. Use {x:Static t:Textos.Chave}.");
    }

    private static readonly HashSet<string> AtributosVisiveis =
        ["Text", "Content", "Header", "ToolTip", "Title", "Name.AutomationProperties", "HelpText", "Watermark"];

    /// <summary>Chave → texto de <c>Textos.resx</c> (idioma nulo) ou <c>Textos.{idioma}.resx</c>.</summary>
    private static Dictionary<string, string> LerRecursos(string camada, string? idioma)
    {
        var caminho = Path.Join(Camadas.PastaSrc(), camada, idioma is null ? "Textos.resx" : $"Textos.{idioma}.resx");
        File.Exists(caminho).ShouldBeTrue(caminho);
        return XDocument.Load(caminho).Root!.Elements("data")
            .ToDictionary(d => (string)d.Attribute("name")!, d => (string?)d.Element("value") ?? string.Empty);
    }

    private static List<string> Espacos(string texto) =>
        [.. Espaco().Matches(texto).Select(m => m.Groups[1].Value).Distinct().Order(StringComparer.Ordinal)];

    private static IEnumerable<string> ArquivosDoApp(string padrao) =>
        Directory.EnumerateFiles(Camadas.PastaSrc(), padrao, SearchOption.AllDirectories)
            .Where(a => !a.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !a.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && Path.GetFileName(a) != "Textos.cs");

    private static string Relativo(string arquivo) => Path.GetRelativePath(Camadas.PastaSrc(), arquivo);

    /// <summary>Texto para pessoas: palavras com letras, fora as marcas e os nomes técnicos.</summary>
    private static bool ParecemPalavras(string texto, int minimoDePalavras = 2)
    {
        var semBuracos = Buraco().Replace(texto, " ").Trim();
        if (TextosFixos.Contains(texto) || TextosFixos.Contains(semBuracos)
            || texto.StartsWith("SELECT ", StringComparison.Ordinal) || texto.StartsWith("pack://", StringComparison.Ordinal))
        {
            return false;
        }

        var palavras = Palavra().Count(semBuracos);
        return minimoDePalavras == 1
            ? palavras >= 1 && !Tecnico().IsMatch(semBuracos)
            : palavras >= minimoDePalavras && Frase().IsMatch(semBuracos);
    }

    // Sem o comentário de fim de linha (fora de literais simples) nem linhas de documentação.
    private static string SemComentario(string linha)
    {
        var aparada = linha.TrimStart();
        if (aparada.StartsWith("//", StringComparison.Ordinal) || aparada.StartsWith('*'))
        {
            return string.Empty;
        }

        var aspas = false;
        for (var i = 0; i < linha.Length - 1; i++)
        {
            if (linha[i] == '"' && (i == 0 || linha[i - 1] != '\\'))
            {
                aspas = !aspas;
            }
            else if (!aspas && linha[i] == '/' && linha[i + 1] == '/')
            {
                return linha[..i];
            }
        }

        return linha;
    }

    [GeneratedRegex("""(?<![\w@])\$?"(?<texto>(?:[^"\\]|\\.)*)"(?!")""")]
    private static partial Regex Literais();

    [GeneratedRegex(@"\{(\d+)(?:[,:][^}]*)?\}")]
    private static partial Regex Espaco();

    [GeneratedRegex(@"\{[^{}]*\}")]
    private static partial Regex Buraco();

    [GeneratedRegex(@"\p{L}{2,}")]
    private static partial Regex Palavra();

    // Duas palavras seguidas, separadas por espaço (ignora caminhos, chaves e códigos como "disco.do-sistema").
    [GeneratedRegex(@"\p{L}{2,}[,:]? +\p{L}{2,}")]
    private static partial Regex Frase();

    // Valores do XAML que não são texto: cores, números, uma letra só e símbolos.
    [GeneratedRegex(@"^(#|\d|\p{L}$|[·•✓✕×…›→\-–—:]+$)")]
    private static partial Regex Tecnico();
}
