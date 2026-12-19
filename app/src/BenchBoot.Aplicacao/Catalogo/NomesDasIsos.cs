namespace BenchBoot.Aplicacao.Catalogo;

/// <summary>Nome e descrição que o técnico vê na tela e no menu de boot, a partir do nome do arquivo.</summary>
public static class NomesDasIsos
{
    // Do prefixo mais específico para o mais geral. Textos lidos a cada chamada: seguem o idioma do Windows.
    private static (string Prefixo, string Nome, string Descricao)[] Conhecidas =>
    [
        ("BB-Live", "BB Live: Windows Live (WinPE)", Textos.IsoBbLiveDescricao),
        ("BB-Diag", Textos.IsoBbDiagNome, Textos.IsoBbDiagDescricao),
        ("rescuezilla", "Rescuezilla", Textos.IsoRescuezillaDescricao),
        ("mt86plus", "Memtest86+", Textos.IsoMemtestDescricao),
        ("memtest", "Memtest86+", Textos.IsoMemtestDescricao),
        ("clonezilla", "Clonezilla Live", Textos.IsoClonezillaDescricao),
        ("gparted", "GParted Live", Textos.IsoGpartedDescricao),
    ];

    public static string Nome(string arquivo) => Buscar(arquivo)?.Nome ?? SemExtensao(arquivo);

    public static string Descricao(string arquivo) => Buscar(arquivo)?.Descricao ?? string.Empty;

    /// <summary>Identificador estável da ISO: o nome do arquivo sem extensão, em minúsculas.</summary>
    public static string Id(string arquivo) => SemExtensao(arquivo).ToLowerInvariant();

    private static (string Prefixo, string Nome, string Descricao)? Buscar(string arquivo) =>
        Conhecidas.Cast<(string Prefixo, string Nome, string Descricao)?>()
            .FirstOrDefault(c => arquivo.StartsWith(c!.Value.Prefixo, StringComparison.OrdinalIgnoreCase));

    private static string SemExtensao(string arquivo)
    {
        var ponto = arquivo.LastIndexOf('.');
        return ponto > 0 ? arquivo[..ponto] : arquivo;
    }
}
