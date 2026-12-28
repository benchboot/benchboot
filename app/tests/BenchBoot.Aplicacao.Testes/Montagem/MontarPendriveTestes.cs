using BenchBoot.Aplicacao.Catalogo;
using BenchBoot.Aplicacao.Discos;
using BenchBoot.Aplicacao.Downloads;
using BenchBoot.Aplicacao.Gravacao;
using BenchBoot.Aplicacao.Montagem;
using BenchBoot.Aplicacao.Testes.Autenticacao;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Comum;
using BenchBoot.Dominio.Discos;
using BenchBoot.Dominio.Menu;
using BenchBoot.Dominio.Montagem;
using BenchBoot.Dominio.Versoes;
using NSubstitute;

namespace BenchBoot.Aplicacao.Testes.Montagem;

public class MontarPendriveTestes
{
    private const string HashA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string HashB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    private static readonly OpcoesDoVentoy Ventoy = new(Gpt: true, SecureBoot: true);
    private static readonly Disco Pendrive = new(2, 'F', "Kingston", Tamanho.DeGiB(32), Barramento.Usb, true, false);
    private static readonly IsoDoCatalogo Diag = Iso("BB-Diag-Linux", 1400, HashA, GrupoDeIso.BenchBoot);
    private static readonly IsoDoCatalogo Gparted = Iso("gparted", 600, HashA, GrupoDeIso.Terceiros);

    private readonly IListaDeDiscos _lista = Substitute.For<IListaDeDiscos>();
    private readonly IVentoy _ventoy = Substitute.For<IVentoy>();
    private readonly IArquivosDoPendrive _arquivos = Substitute.For<IArquivosDoPendrive>();
    private readonly ICacheDeIsos _cache = Substitute.For<ICacheDeIsos>();
    private readonly IBaixadorDeArquivos _baixador = Substitute.For<IBaixadorDeArquivos>();
    private readonly ICalculadoraDeHash _hash = Substitute.For<ICalculadoraDeHash>();
    private readonly RelogioFalso _relogio = new(new DateTimeOffset(2026, 12, 18, 20, 0, 0, TimeSpan.Zero));
    private readonly List<AvisoDeProgresso> _avisos = [];
    private readonly Dictionary<string, string> _gravados = [];

    public MontarPendriveTestes()
    {
        Discos(Pendrive);
        _ventoy.InstalarAsync(default!, default!, default).ReturnsForAnyArgs(Resultado.Sucedeu());
        Estado(new EstadoDoPendrive(Tamanho.DeGiB(31), TemVentoy: true, Registro: null));
        _arquivos.CopiarAsync(default!, default, default!, default, default).ReturnsForAnyArgs(Resultado.Sucedeu());
        _arquivos.Apagar(default, default!).ReturnsForAnyArgs(Resultado.Sucedeu());
        _arquivos.CriarPasta(default, default!).ReturnsForAnyArgs(Resultado.Sucedeu());
        _arquivos.GravarTema(default).ReturnsForAnyArgs(Resultado.Sucedeu());
        _arquivos.GravarTexto(default, default!, default!).ReturnsForAnyArgs(c =>
        {
            _gravados[c.ArgAt<string>(1)] = c.ArgAt<string>(2);
            return Resultado.Sucedeu();
        });

        // Cache vazio: toda ISO é baixada e o hash do download confere.
        _cache.CaminhoFinal(default!).ReturnsForAnyArgs(c => "/cache/" + c.Arg<IsoDoCatalogo>().Arquivo);
        _cache.CaminhoParcial(default!).ReturnsForAnyArgs(c => "/cache/" + c.Arg<IsoDoCatalogo>().Arquivo + ".parcial");
        _baixador.BaixarAsync(default!, default!, default, default).ReturnsForAnyArgs(Resultado.Sucedeu());
        _hash.Sha256Async(default!, default).ReturnsForAnyArgs(HashA);
    }

    private MontarPendrive CasoDeUso => new(
        new PrepararPendrive(_lista, _ventoy),
        _lista,
        _arquivos,
        new ObterIsoVerificada(_cache, _baixador, _hash),
        _relogio);

    private static IsoDoCatalogo Iso(string nome, long mib, string hash, GrupoDeIso grupo) =>
        IsoDoCatalogo.Criar(nome.ToLowerInvariant(), NomesDasIsos.Nome(nome + ".iso"), nome + ".iso", Tamanho.DeMiB(mib), hash, grupo).Valor!;

    private static CatalogoCarregado Catalogo(params IsoDoCatalogo[] isos)
    {
        TagDeRelease.TentarLer("v0.1.0", out var versao);
        return new CatalogoCarregado(
            versao, null, CatalogoDeIsos.Criar(isos).Valor!,
            isos.ToDictionary(i => i.Id, i => new Uri("https://api.github.com/assets/" + i.Arquivo)), []);
    }

    private static PedidoDeMontagem Pedido(ModoDeMontagem modo, params IsoDoCatalogo[] isos) =>
        new(Pendrive, modo, "F", Ventoy, Catalogo(isos), isos, new OpcoesDoMenu());

    private void Discos(params Disco[] discos) =>
        _lista.ListarAsync(default).ReturnsForAnyArgs(Resultado.Sucedeu<IReadOnlyList<Disco>>(discos));

    private void Estado(EstadoDoPendrive estado) =>
        _arquivos.LerAsync(default, default).ReturnsForAnyArgs(Resultado.Sucedeu(estado));

    private Task<Resultado<ResumoDaMontagem>> Montar(PedidoDeMontagem pedido) =>
        CasoDeUso.ExecutarAsync(pedido, new Imediato(_avisos), TestContext.Current.CancellationToken);

    [Fact]
    public async Task DoZero_InstalaVentoyCopiaIsosEGravaMenuRegistroELaudos()
    {
        var resultado = await Montar(Pedido(ModoDeMontagem.DoZero, Gparted, Diag));

        resultado.Sucesso.ShouldBeTrue(resultado.Erro?.Mensagem);
        await _ventoy.Received(1).InstalarAsync(Pendrive, Ventoy, Arg.Any<IProgress<int>?>());
        await _arquivos.Received(1).CopiarAsync("/cache/gparted.iso", 'F', "gparted.iso", Arg.Any<IProgress<long>?>(), Arg.Any<CancellationToken>());
        await _arquivos.Received(1).CopiarAsync("/cache/BB-Diag-Linux.iso", 'F', "BB-Diag-Linux.iso", Arg.Any<IProgress<long>?>(), Arg.Any<CancellationToken>());
        _gravados[MontarPendrive.ArquivoDoMenu].ShouldContain("\"VTOY_DEFAULT_IMAGE\": \"/BB-Diag-Linux.iso\"");
        var registro = RegistroDoPendrive.Ler(_gravados[RegistroDoPendrive.NomeDoArquivo]).Valor!;
        registro.Versao.ShouldBe("v0.1.0");
        registro.Arquivos.Select(a => a.Nome).ShouldBe(["gparted.iso", "BB-Diag-Linux.iso"]);
        _arquivos.Received(1).GravarTema('F');
        _arquivos.Received(1).CriarPasta('F', "Laudos");

        var resumo = resultado.Valor!;
        resumo.Letra.ShouldBe('F');
        resumo.Versao.ShouldBe("v0.1.0");
        resumo.NoMenu.ShouldBe([Diag, Gparted]);
        resumo.Total.ShouldBe(Tamanho.DeMiB(2000));
        resumo.VentoyInstalado.ShouldBeTrue();
        resumo.Ventoy.ShouldBe(Ventoy);
    }

    [Fact]
    public async Task DoZero_InformaCadaPassoNoProgresso()
    {
        await Montar(Pedido(ModoDeMontagem.DoZero, Gparted));

        _avisos.ShouldContain(a => a.Etapa == EtapaDaMontagem.Ventoy && a.Linha != null && a.Linha.Contains("PhysicalDrive2 (GPT, Secure Boot)"));
        _avisos.Where(a => a.Arquivo == "gparted.iso").Select(a => a.Situacao).Distinct()
            .ShouldBe([SituacaoDoArquivo.NaFila, SituacaoDoArquivo.Obtendo, SituacaoDoArquivo.Copiando, SituacaoDoArquivo.Copiado]);
        _avisos.ShouldContain(a => a.Etapa == EtapaDaMontagem.Menu && a.Feito == 1);
    }

    [Fact]
    public async Task DoZero_ProgressoDoVentoyEDaCopia_ChegaNaTela()
    {
        _ventoy.InstalarAsync(default!, default!, default).ReturnsForAnyArgs(c =>
        {
            c.Arg<IProgress<int>?>()!.Report(40);
            return Resultado.Sucedeu();
        });
        _arquivos.CopiarAsync(default!, default, default!, default, default).ReturnsForAnyArgs(c =>
        {
            c.Arg<IProgress<long>?>()!.Report(123);
            return Resultado.Sucedeu();
        });

        await Montar(Pedido(ModoDeMontagem.DoZero, Gparted));

        _avisos.ShouldContain(a => a.Etapa == EtapaDaMontagem.Ventoy && a.Feito == 40 && a.Total == 100);
        _avisos.ShouldContain(a => a.Situacao == SituacaoDoArquivo.Copiando && a.Feito == 123);
    }

    [Fact]
    public async Task DoZero_ConfirmacaoErrada_NaoApagaNada()
    {
        var resultado = await Montar(Pedido(ModoDeMontagem.DoZero, Gparted) with { Confirmacao = "E" });

        resultado.Erro!.Codigo.ShouldBe("disco.confirmacao-errada");
        await _ventoy.DidNotReceiveWithAnyArgs().InstalarAsync(default!, default!, default);
        _arquivos.DidNotReceiveWithAnyArgs().GravarTexto(default, default!, default!);
    }

    [Fact]
    public async Task DoZero_QueNaoCabe_FalhaAntesDeApagar()
    {
        var grande = Iso("grande", 40 * 1024, HashA, GrupoDeIso.Terceiros);

        var resultado = await Montar(Pedido(ModoDeMontagem.DoZero, grande));

        resultado.Erro!.Codigo.ShouldBe("montagem.sem-espaco");
        resultado.Erro.Mensagem.ShouldContain("MB no pendrive");
        await _ventoy.DidNotReceiveWithAnyArgs().InstalarAsync(default!, default!, default);
    }

    [Fact]
    public async Task DoZero_LetraMudouDepoisDoVentoy_UsaANovaLetra()
    {
        var chamadas = 0;
        _lista.ListarAsync(default).ReturnsForAnyArgs(_ => ++chamadas switch
        {
            1 => Resultado.Sucedeu<IReadOnlyList<Disco>>([Pendrive]),
            2 => Resultado.Sucedeu<IReadOnlyList<Disco>>([Pendrive with { Letra = null }]),
            _ => Resultado.Sucedeu<IReadOnlyList<Disco>>([Pendrive with { Letra = 'G' }]),
        });

        var resultado = await Montar(Pedido(ModoDeMontagem.DoZero, Gparted));

        resultado.Valor!.Letra.ShouldBe('G');
        _relogio.Esperas.ShouldBe([MontarPendrive.EsperaPelaUnidade]);
        _arquivos.Received(1).CriarPasta('G', "Laudos");
    }

    [Fact]
    public async Task DoZero_UnidadeNuncaAparece_Falha()
    {
        var chamadas = 0;
        _lista.ListarAsync(default).ReturnsForAnyArgs(_ => ++chamadas == 1
            ? Resultado.Sucedeu<IReadOnlyList<Disco>>([Pendrive])
            : Resultado.Sucedeu<IReadOnlyList<Disco>>([]));

        var resultado = await Montar(Pedido(ModoDeMontagem.DoZero, Gparted));

        resultado.Erro!.Codigo.ShouldBe("montagem.unidade-sumiu");
        _relogio.Esperas.Count.ShouldBe(MontarPendrive.TentativasDeAcharAUnidade);
    }

    [Fact]
    public async Task DoZero_SemEspacoReal_DepoisDoVentoy_Falha()
    {
        Estado(new EstadoDoPendrive(Tamanho.DeMiB(100), TemVentoy: true, Registro: null));

        var resultado = await Montar(Pedido(ModoDeMontagem.DoZero, Gparted));

        resultado.Erro!.Codigo.ShouldBe("montagem.sem-espaco");
    }

    [Fact]
    public async Task Atualizar_MantemIgualRemoveAntigaECopiaNova()
    {
        var registro = new RegistroDoPendrive("v0.0.9", _relogio.Agora, [
            new ArquivoGerenciado("BB-Diag-Linux.iso", Diag.Tamanho, HashA),
            new ArquivoGerenciado("velha.iso", Tamanho.DeMiB(300), HashB),
        ]);
        Estado(new EstadoDoPendrive(Tamanho.DeGiB(10), TemVentoy: true, registro));

        var resultado = await Montar(Pedido(ModoDeMontagem.Atualizar, Diag, Gparted));

        resultado.Sucesso.ShouldBeTrue(resultado.Erro?.Mensagem);
        resultado.Valor!.VentoyInstalado.ShouldBeFalse();
        await _ventoy.DidNotReceiveWithAnyArgs().InstalarAsync(default!, default!, default);
        _arquivos.Received(1).Apagar('F', "velha.iso");
        await _arquivos.Received(1).CopiarAsync(Arg.Any<string>(), 'F', "gparted.iso", Arg.Any<IProgress<long>?>(), Arg.Any<CancellationToken>());
        await _arquivos.DidNotReceive().CopiarAsync(Arg.Any<string>(), 'F', "BB-Diag-Linux.iso", Arg.Any<IProgress<long>?>(), Arg.Any<CancellationToken>());
        _avisos.ShouldContain(a => a.Arquivo == "BB-Diag-Linux.iso" && a.Situacao == SituacaoDoArquivo.Mantido);
        _avisos.ShouldContain(a => a.Arquivo == "velha.iso" && a.Situacao == SituacaoDoArquivo.Removido);
        RegistroDoPendrive.Ler(_gravados[RegistroDoPendrive.NomeDoArquivo]).Valor!.Arquivos.Select(a => a.Nome)
            .ShouldBe(["BB-Diag-Linux.iso", "gparted.iso"]);
    }

    [Fact]
    public async Task Atualizar_PendriveSemVentoy_Falha()
    {
        Estado(new EstadoDoPendrive(Tamanho.DeGiB(10), TemVentoy: false, null));

        var resultado = await Montar(Pedido(ModoDeMontagem.Atualizar, Gparted));

        resultado.Erro!.Codigo.ShouldBe("montagem.sem-ventoy");
    }

    [Fact]
    public async Task Atualizar_RegistroDanificado_Falha()
    {
        Estado(new EstadoDoPendrive(Tamanho.DeGiB(10), TemVentoy: true, null, RegistroDanificado: true));

        var resultado = await Montar(Pedido(ModoDeMontagem.Atualizar, Gparted));

        resultado.Erro!.Codigo.ShouldBe("registro.invalido");
    }

    [Fact]
    public async Task Atualizar_DiscoInterno_Falha()
    {
        var pedido = Pedido(ModoDeMontagem.Atualizar, Gparted) with { Pendrive = Pendrive with { EhDiscoDoSistema = true } };

        var resultado = await Montar(pedido);

        resultado.Erro!.Codigo.ShouldBe("disco.do-sistema");
    }

    [Fact]
    public async Task Atualizar_SemLetra_Falha()
    {
        var resultado = await Montar(Pedido(ModoDeMontagem.Atualizar, Gparted) with { Pendrive = Pendrive with { Letra = null } });

        resultado.Erro!.Codigo.ShouldBe("montagem.sem-letra");
    }

    [Fact]
    public async Task Atualizar_LeituraFalha_RepassaOErro()
    {
        _arquivos.LerAsync(default, default).ReturnsForAnyArgs(Resultado.Falhou<EstadoDoPendrive>("pendrive.leitura", "x"));

        var resultado = await Montar(Pedido(ModoDeMontagem.Atualizar, Gparted));

        resultado.Erro!.Codigo.ShouldBe("pendrive.leitura");
    }

    [Fact]
    public async Task Atualizar_ApagarFalha_ParaERegistraOQueSobrou()
    {
        var registro = new RegistroDoPendrive("v0.0.9", _relogio.Agora, [new ArquivoGerenciado("velha.iso", Tamanho.DeMiB(300), HashB)]);
        Estado(new EstadoDoPendrive(Tamanho.DeGiB(10), TemVentoy: true, registro));
        _arquivos.Apagar(default, default!).ReturnsForAnyArgs(Resultado.Falhou("pendrive.gravacao", "Somente leitura."));

        var resultado = await Montar(Pedido(ModoDeMontagem.Atualizar, Gparted));

        resultado.Erro!.Codigo.ShouldBe("pendrive.gravacao");
        _gravados.ShouldContainKey(RegistroDoPendrive.NomeDoArquivo);
        _gravados.ShouldNotContainKey(MontarPendrive.ArquivoDoMenu);
    }

    [Fact]
    public async Task HashDoDownloadNaoConfere_ParaSemCopiarEMarcaFalha()
    {
        _hash.Sha256Async(default!, default).ReturnsForAnyArgs(HashB);

        var resultado = await Montar(Pedido(ModoDeMontagem.DoZero, Gparted, Diag));

        resultado.Erro!.Codigo.ShouldBe("download.hash-divergente");
        await _arquivos.DidNotReceiveWithAnyArgs().CopiarAsync(default!, default, default!, default, default);
        _avisos.ShouldContain(a => a.Arquivo == "gparted.iso" && a.Situacao == SituacaoDoArquivo.Falhou);
        RegistroDoPendrive.Ler(_gravados[RegistroDoPendrive.NomeDoArquivo]).Valor!.Arquivos.ShouldBeEmpty();
    }

    [Fact]
    public async Task CopiaFalha_Para()
    {
        _arquivos.CopiarAsync(default!, default, default!, default, default).ReturnsForAnyArgs(Resultado.Falhou("pendrive.gravacao", "Cheio."));

        var resultado = await Montar(Pedido(ModoDeMontagem.DoZero, Gparted));

        resultado.Erro!.Codigo.ShouldBe("pendrive.gravacao");
    }

    [Fact]
    public async Task Cancelado_GravaORegistroDoQueJaFoiCopiado()
    {
        using var cancelamento = new CancellationTokenSource();
        _arquivos.CopiarAsync(default!, default, default!, default, default).ReturnsForAnyArgs(c =>
        {
            if (c.ArgAt<string>(2) == "BB-Diag-Linux.iso")
            {
                cancelamento.Cancel();
                throw new OperationCanceledException(cancelamento.Token);
            }

            return Resultado.Sucedeu();
        });

        await Should.ThrowAsync<OperationCanceledException>(
            () => CasoDeUso.ExecutarAsync(Pedido(ModoDeMontagem.DoZero, Gparted, Diag), null, cancelamento.Token));

        RegistroDoPendrive.Ler(_gravados[RegistroDoPendrive.NomeDoArquivo]).Valor!.Arquivos.Select(a => a.Nome).ShouldBe(["gparted.iso"]);
    }

    [Fact]
    public async Task MenuInvalido_FalhaSemTocarNoPendrive()
    {
        var resultado = await Montar(Pedido(ModoDeMontagem.DoZero));

        resultado.Erro!.Codigo.ShouldBe("menu.vazio");
        await _ventoy.DidNotReceiveWithAnyArgs().InstalarAsync(default!, default!, default);
    }

    [Fact]
    public async Task GravarMenuFalha_Falha()
    {
        _arquivos.GravarTexto('F', MontarPendrive.ArquivoDoMenu, Arg.Any<string>()).Returns(Resultado.Falhou("pendrive.gravacao", "x"));

        var resultado = await Montar(Pedido(ModoDeMontagem.DoZero, Gparted));

        resultado.Erro!.Codigo.ShouldBe("pendrive.gravacao");
        _arquivos.DidNotReceiveWithAnyArgs().CriarPasta(default, default!);
    }

    [Fact]
    public async Task GravarTemaFalha_NaoGravaOMenu()
    {
        _arquivos.GravarTema(default).ReturnsForAnyArgs(Resultado.Falhou("pendrive.gravacao", "x"));

        var resultado = await Montar(Pedido(ModoDeMontagem.DoZero, Gparted));

        resultado.Erro!.Codigo.ShouldBe("pendrive.gravacao");
        _gravados.ShouldNotContainKey(MontarPendrive.ArquivoDoMenu);
    }

    [Fact]
    public async Task CriarLaudosFalha_Falha()
    {
        _arquivos.CriarPasta(default, default!).ReturnsForAnyArgs(Resultado.Falhou("pendrive.gravacao", "x"));

        var resultado = await Montar(Pedido(ModoDeMontagem.DoZero, Gparted));

        resultado.Erro!.Codigo.ShouldBe("pendrive.gravacao");
    }

    [Fact]
    public async Task SemProgresso_FuncionaIgual()
    {
        var resultado = await CasoDeUso.ExecutarAsync(Pedido(ModoDeMontagem.DoZero, Gparted), null, TestContext.Current.CancellationToken);

        resultado.Sucesso.ShouldBeTrue();
    }

    private sealed class Imediato(List<AvisoDeProgresso> avisos) : IProgress<AvisoDeProgresso>
    {
        public void Report(AvisoDeProgresso value) => avisos.Add(value);
    }
}
