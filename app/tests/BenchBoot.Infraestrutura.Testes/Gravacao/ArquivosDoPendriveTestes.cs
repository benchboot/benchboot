using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Montagem;
using BenchBoot.Infraestrutura.Gravacao;

namespace BenchBoot.Infraestrutura.Testes.Gravacao;

public sealed class ArquivosDoPendriveTestes : IDisposable
{
    private const string Hash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    private readonly PastaTemporaria _pendrive = new();
    private readonly PastaTemporaria _cache = new();
    private VolumeDaUnidade _volume = new(10_000_000, "Ventoy");

    private ArquivosDoPendrive Arquivos => new(_ => _pendrive.Caminho, _ => _volume);

    public void Dispose()
    {
        _pendrive.Dispose();
        _cache.Dispose();
    }

    [Fact]
    public async Task Ler_PendriveVentoySemRegistro()
    {
        var estado = await Arquivos.LerAsync('F', TestContext.Current.CancellationToken);

        estado.Valor!.EspacoLivre.ShouldBe(Tamanho.DeBytes(10_000_000));
        estado.Valor.TemVentoy.ShouldBeTrue();
        estado.Valor.Registro.ShouldBeNull();
        estado.Valor.RegistroDanificado.ShouldBeFalse();
    }

    [Fact]
    public async Task Ler_ComRegistro_LeOBenchbootJson()
    {
        var registro = new RegistroDoPendrive("v0.1.0", DateTimeOffset.UnixEpoch, [new ArquivoGerenciado("a.iso", Tamanho.DeBytes(3), Hash)]);
        await File.WriteAllTextAsync(_pendrive.Arquivo("benchboot.json"), registro.ParaJson(), TestContext.Current.CancellationToken);

        var estado = await Arquivos.LerAsync('F', TestContext.Current.CancellationToken);

        estado.Valor!.Registro!.Arquivos.ShouldBe(registro.Arquivos);
    }

    [Fact]
    public async Task Ler_RegistroDanificadoEOutroRotulo()
    {
        _volume = new VolumeDaUnidade(1, "KINGSTON");
        await File.WriteAllTextAsync(_pendrive.Arquivo("benchboot.json"), "{", TestContext.Current.CancellationToken);

        var estado = await Arquivos.LerAsync('F', TestContext.Current.CancellationToken);

        estado.Valor!.TemVentoy.ShouldBeFalse();
        estado.Valor.Registro.ShouldBeNull();
        estado.Valor.RegistroDanificado.ShouldBeTrue();
    }

    [Fact]
    public async Task Ler_UnidadeQueNaoAbre_Falha()
    {
        var arquivos = new ArquivosDoPendrive(_ => _pendrive.Caminho, _ => throw new IOException("A unidade não está pronta."));

        var estado = await arquivos.LerAsync('F', TestContext.Current.CancellationToken);

        estado.Erro!.Codigo.ShouldBe("pendrive.leitura");
    }

    [Fact]
    public async Task Copiar_GravaComONomeFinalEInformaOProgresso()
    {
        var origem = _cache.Arquivo("a.iso");
        await File.WriteAllBytesAsync(origem, [1, 2, 3], TestContext.Current.CancellationToken);
        var progresso = new List<long>();

        var resultado = await Arquivos.CopiarAsync(origem, 'F', "a.iso", new Imediato(progresso), TestContext.Current.CancellationToken);

        resultado.Sucesso.ShouldBeTrue();
        (await File.ReadAllBytesAsync(_pendrive.Arquivo("a.iso"), TestContext.Current.CancellationToken)).ShouldBe([1, 2, 3]);
        File.Exists(_pendrive.Arquivo("a.iso.parcial")).ShouldBeFalse();
        progresso.ShouldBe([3]);
    }

    [Fact]
    public async Task Copiar_OrigemQueNaoExiste_FalhaSemDeixarParcial()
    {
        var resultado = await Arquivos.CopiarAsync(_cache.Arquivo("sumiu.iso"), 'F', "a.iso", null, TestContext.Current.CancellationToken);

        resultado.Erro!.Codigo.ShouldBe("pendrive.gravacao");
        Directory.GetFiles(_pendrive.Caminho).ShouldBeEmpty();
    }

    [Fact]
    public async Task Copiar_Cancelada_ApagaOParcial()
    {
        var origem = _cache.Arquivo("a.iso");
        await File.WriteAllBytesAsync(origem, [1, 2, 3], TestContext.Current.CancellationToken);
        using var cancelado = new CancellationTokenSource();
        await cancelado.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => Arquivos.CopiarAsync(origem, 'F', "a.iso", null, cancelado.Token));

        Directory.GetFiles(_pendrive.Caminho).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("../fora.iso")]
    [InlineData("ventoy.json")]
    public async Task Copiar_NomeInseguro_Recusa(string nome)
    {
        var resultado = await Arquivos.CopiarAsync(_cache.Arquivo("a.iso"), 'F', nome, null, TestContext.Current.CancellationToken);

        resultado.Erro!.Codigo.ShouldBe("pendrive.nome-recusado");
    }

    [Fact]
    public void Apagar_RemoveAIso_EArquivoQueNaoExisteNaoEhErro()
    {
        File.WriteAllText(_pendrive.Arquivo("a.iso"), "x");

        Arquivos.Apagar('F', "a.iso").Sucesso.ShouldBeTrue();
        Arquivos.Apagar('F', "a.iso").Sucesso.ShouldBeTrue();

        File.Exists(_pendrive.Arquivo("a.iso")).ShouldBeFalse();
    }

    [Theory]
    [InlineData("benchboot.json")]
    [InlineData("..\\Windows\\system.iso")]
    public void Apagar_NomeQueNaoEhIsoSegura_Recusa(string nome)
    {
        Arquivos.Apagar('F', nome).Erro!.Codigo.ShouldBe("pendrive.nome-recusado");
    }

    [Fact]
    public void GravarTexto_MenuERegistro()
    {
        Arquivos.GravarTexto('F', "ventoy/ventoy.json", "{}").Sucesso.ShouldBeTrue();
        Arquivos.GravarTexto('F', "benchboot.json", "{\"a\": 1}").Sucesso.ShouldBeTrue();

        File.ReadAllText(Path.Join(_pendrive.Caminho, "ventoy", "ventoy.json")).ShouldBe("{}");
        File.ReadAllText(_pendrive.Arquivo("benchboot.json")).ShouldBe("{\"a\": 1}");
    }

    [Theory]
    [InlineData("autorun.inf")]
    [InlineData("../benchboot.json")]
    public void GravarTexto_OutroArquivo_Recusa(string caminho)
    {
        Arquivos.GravarTexto('F', caminho, "x").Erro!.Codigo.ShouldBe("pendrive.nome-recusado");
    }

    [Fact]
    public void GravarTexto_FalhaDeDisco_ViraErro()
    {
        Directory.CreateDirectory(_pendrive.Arquivo("benchboot.json"));

        Arquivos.GravarTexto('F', "benchboot.json", "x").Erro!.Codigo.ShouldBe("pendrive.gravacao");
    }

    [Fact]
    public void GravarTema_GravaTudoOQueOMenuUsaEPreservaOutrosTemas()
    {
        var outro = Path.Join(_pendrive.Caminho, "ventoy", "theme", "theme.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outro)!);
        File.WriteAllText(outro, "do técnico");

        Arquivos.GravarTema('F').Sucesso.ShouldBeTrue();
        Arquivos.GravarTema('F').Sucesso.ShouldBeTrue();

        var tema = Path.Join(_pendrive.Caminho, "ventoy", "benchboot");
        string[] usados = ["theme.txt", "fundo.png", "logo.png", "manrope-22.pf2", "manrope-14.pf2", "OFL-Manrope.txt",
            "icons/bb-live.png", "icons/bb-diag.png", "icons/windows.png", "icons/resgate.png",
            "icons/memoria.png", "icons/clonar.png", "icons/particoes.png", "icons/vtoyiso.png"];
        usados.Where(a => !File.Exists(Path.Join(tema, a))).ShouldBeEmpty();
        File.ReadAllText(outro).ShouldBe("do técnico");
    }

    [Fact]
    public void CriarPasta_SoLaudosEGravaVentoyIgnoreVazio()
    {
        Arquivos.CriarPasta('F', "Laudos").Sucesso.ShouldBeTrue();
        Directory.Exists(_pendrive.Arquivo("Laudos")).ShouldBeTrue();
        var ignorar = Path.Join(_pendrive.Caminho, "Laudos", ArquivosDoPendrive.ArquivoIgnorarDoVentoy);
        File.Exists(ignorar).ShouldBeTrue();
        File.ReadAllText(ignorar).ShouldBeEmpty();

        var laudo = Path.Join(_pendrive.Caminho, "Laudos", "laudo.txt");
        File.WriteAllText(laudo, "ok");
        Arquivos.CriarPasta('F', "Laudos").Sucesso.ShouldBeTrue();
        File.ReadAllText(laudo).ShouldBe("ok");
        File.Exists(ignorar).ShouldBeTrue();

        Arquivos.CriarPasta('F', "Outra").Erro!.Codigo.ShouldBe("pendrive.nome-recusado");
    }

    [Fact]
    public void DoWindows_PodeSerCriado()
    {
        ArquivosDoPendrive.DoWindows().ShouldNotBeNull();
    }

    private sealed class Imediato(List<long> lista) : IProgress<long>
    {
        public void Report(long value) => lista.Add(value);
    }
}
