using System.ComponentModel;
using BenchBoot.Aplicacao.Discos;
using BenchBoot.Aplicacao.Downloads;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Discos;
using BenchBoot.Infraestrutura.Discos;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace BenchBoot.Infraestrutura.Testes.Discos;

public sealed class VentoyPelaLinhaDeComandoTestes : IDisposable
{
    private const string HashCerto = "abc123";

    private static readonly string[] ArgumentosDeInstalar = ["VTOYCLI", "/I", "/PhyDrive:2", "/GPT"];
    private static readonly string[] ArgumentosDeAtualizar = ["VTOYCLI", "/U", "/PhyDrive:2", "/NOSB"];

    private static readonly Disco Pendrive = new(2, 'E', "SanDisk", Tamanho.DeGiB(64), Barramento.Usb, true, false);

    private readonly PastaTemporaria _pasta = new();
    private readonly ICalculadoraDeHash _hash = Substitute.For<ICalculadoraDeHash>();
    private readonly IExecutorDeProcessos _executor = Substitute.For<IExecutorDeProcessos>();
    private readonly List<int> _progresso = [];
    private readonly VentoyFixado _ventoy;

    public VentoyPelaLinhaDeComandoTestes()
    {
        _ventoy = new VentoyFixado(_pasta.Caminho, HashCerto);
        File.WriteAllText(_ventoy.Executavel, "exe");
        _hash.Sha256Async(_ventoy.Executavel, Arg.Any<CancellationToken>()).Returns("ABC123");
    }

    public void Dispose() => _pasta.Dispose();

    private VentoyPelaLinhaDeComando Ventoy => new(_ventoy, _hash, _executor, TimeSpan.FromMilliseconds(1));

    private Progresso Progresso => new(_progresso);

    private void VentoyTermina(string conclusao, string? log = null)
    {
        _executor.ExecutarAsync(_ventoy.Executavel, Arg.Any<IReadOnlyList<string>>(), _pasta.Caminho).Returns(async _ =>
        {
            File.WriteAllText(_pasta.Arquivo("cli_percent.txt"), "40");
            await Task.Delay(50);
            File.WriteAllText(_pasta.Arquivo("cli_percent.txt"), "100");
            File.WriteAllText(_pasta.Arquivo("cli_done.txt"), conclusao);
            if (log is not null)
            {
                File.WriteAllText(_pasta.Arquivo("cli_log.txt"), log);
            }

            return 0;
        });
    }

    [Fact]
    public async Task Instalar_ArgumentosEProgresso()
    {
        VentoyTermina("0\r\n");

        var resultado = await Ventoy.InstalarAsync(Pendrive, new OpcoesDoVentoy(Gpt: true, SecureBoot: true), Progresso);

        resultado.Sucesso.ShouldBeTrue();
        await _executor.Received(1).ExecutarAsync(
            _ventoy.Executavel,
            Arg.Is<IReadOnlyList<string>>(a => a.SequenceEqual(ArgumentosDeInstalar)),
            _pasta.Caminho);
        _progresso.ShouldContain(40);
        _progresso[^1].ShouldBe(100);
    }

    [Fact]
    public async Task Atualizar_SemSecureBoot_NaoMandaGpt()
    {
        VentoyTermina("0");

        await Ventoy.AtualizarAsync(Pendrive, new OpcoesDoVentoy(Gpt: true, SecureBoot: false), null);

        await _executor.Received(1).ExecutarAsync(
            _ventoy.Executavel,
            Arg.Is<IReadOnlyList<string>>(a => a.SequenceEqual(ArgumentosDeAtualizar)),
            _pasta.Caminho);
    }

    [Fact]
    public async Task VentoyFalhou_MostraAUltimaLinhaDoLog()
    {
        VentoyTermina("1", "inicio\nDisk is not USB\n");

        var resultado = await Ventoy.InstalarAsync(Pendrive, new OpcoesDoVentoy(true, true), null);

        resultado.Erro!.Codigo.ShouldBe("ventoy.falhou");
        resultado.Erro.Mensagem.ShouldEndWith("Disk is not USB");
    }

    [Fact]
    public async Task VentoyFalhou_MostraOPrimeiroErroDaUltimaExecucao()
    {
        VentoyTermina("1", string.Join('\n',
            "[1] Ventoy CLI install PhyDrive:2 GPT",
            "[2] [ERROR] Erro de uma execução anterior",
            "[3] Ventoy CLI install PhyDrive:2 GPT",
            "[4] [ERROR] Disk is not USB",
            "[5] [ERROR] ######### Ventoy CLI FAILED #########"));

        var resultado = await Ventoy.InstalarAsync(Pendrive, new OpcoesDoVentoy(true, true), null);

        resultado.Erro!.Codigo.ShouldBe("ventoy.falhou");
        resultado.Erro.Mensagem.ShouldBe("O Ventoy não conseguiu gravar o pendrive. [4] [ERROR] Disk is not USB");
    }

    [Fact]
    public async Task VentoySemAdministrador_ExplicaComoAbrirComoAdministrador()
    {
        VentoyTermina("1", string.Join('\n',
            "[2026/12/19 14:41:15.811] Ventoy CLI install PhyDrive:1 GPT SecureBoot:1",
            @"[2026/12/19 14:41:15.827] Create file Handle:FFFFFFFF \\.\PhysicalDrive1 status:5",
            "[2026/12/19 14:41:15.827] [ERROR] Failed to get phydrive1 info",
            "[2026/12/19 14:41:15.827] [ERROR] ######### Ventoy CLI FAILED #########"));

        var resultado = await Ventoy.InstalarAsync(Pendrive, new OpcoesDoVentoy(true, true), null);

        resultado.Erro!.Codigo.ShouldBe("ventoy.sem-admin");
        resultado.Erro.Mensagem.ShouldContain("Executar como administrador");
    }

    [Fact]
    public async Task AcessoNegadoDeUmaExecucaoAnterior_NaoConta()
    {
        VentoyTermina("1", string.Join('\n',
            "[1] Ventoy CLI install PhyDrive:1",
            "[2] Create file status:5",
            "[3] Ventoy CLI update PhyDrive:1",
            "[4] Create file status:50",
            "[5] [ERROR] Disk is not USB"));

        (await Ventoy.AtualizarAsync(Pendrive, new OpcoesDoVentoy(true, true), null)).Erro!.Codigo.ShouldBe("ventoy.falhou");
    }

    [Fact]
    public async Task VentoyFechouSemResultado()
    {
        _executor.ExecutarAsync(default!, default!, default!).ReturnsForAnyArgs(1);

        (await Ventoy.InstalarAsync(Pendrive, new OpcoesDoVentoy(true, true), null)).Erro!.Codigo.ShouldBe("ventoy.sem-resultado");
    }

    [Fact]
    public async Task ResultadoDeUmaExecucaoAnterior_NaoConta()
    {
        File.WriteAllText(_pasta.Arquivo("cli_done.txt"), "0");
        _executor.ExecutarAsync(default!, default!, default!).ReturnsForAnyArgs(1);

        (await Ventoy.InstalarAsync(Pendrive, new OpcoesDoVentoy(true, true), null)).Sucesso.ShouldBeFalse();
    }

    [Fact]
    public async Task ExecutavelAlterado_NaoRoda()
    {
        _hash.Sha256Async(_ventoy.Executavel, Arg.Any<CancellationToken>()).Returns("outro");

        var resultado = await Ventoy.InstalarAsync(Pendrive, new OpcoesDoVentoy(true, true), null);

        resultado.Erro!.Codigo.ShouldBe("ventoy.adulterado");
        await _executor.DidNotReceiveWithAnyArgs().ExecutarAsync(default!, default!, default!);
    }

    [Fact]
    public async Task ExecutavelAusente_NaoRoda()
    {
        File.Delete(_ventoy.Executavel);

        (await Ventoy.InstalarAsync(Pendrive, new OpcoesDoVentoy(true, true), null)).Erro!.Codigo.ShouldBe("ventoy.ausente");
    }

    [Fact]
    public async Task WindowsNaoAbriu()
    {
        _executor.ExecutarAsync(default!, default!, default!).ThrowsAsyncForAnyArgs(new Win32Exception(5));

        (await Ventoy.InstalarAsync(Pendrive, new OpcoesDoVentoy(true, true), null)).Erro!.Codigo.ShouldBe("ventoy.nao-abriu");
    }

    [Fact]
    public async Task ElevacaoRecusada_ExplicaQuePrecisaDoAdministrador()
    {
        _executor.ExecutarAsync(default!, default!, default!).ThrowsAsyncForAnyArgs(new Win32Exception(1223));

        var resultado = await Ventoy.InstalarAsync(Pendrive, new OpcoesDoVentoy(true, true), null);

        resultado.Erro!.Codigo.ShouldBe("ventoy.cancelado");
        resultado.Erro.Mensagem.ShouldContain("administrador");
    }

    [Fact]
    public async Task EnquantoOVentoyRoda_OExecutavelNaoPodeSerTrocado()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "O bloqueio de compartilhamento de arquivo é do Windows.");
        var trocou = true;
        _executor.ExecutarAsync(_ventoy.Executavel, Arg.Any<IReadOnlyList<string>>(), _pasta.Caminho).Returns(_ =>
        {
            trocou = TentarEscrever(_ventoy.Executavel);
            File.WriteAllText(_pasta.Arquivo("cli_done.txt"), "0");
            return Task.FromResult(0);
        });

        (await Ventoy.InstalarAsync(Pendrive, new OpcoesDoVentoy(true, true), null)).Sucesso.ShouldBeTrue();

        trocou.ShouldBeFalse();
        TentarEscrever(_ventoy.Executavel).ShouldBeTrue();
    }

    private static bool TentarEscrever(string caminho)
    {
        try
        {
            using var escrita = new FileStream(caminho, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }
}

/// <summary>Progress síncrono: o <see cref="Progress{T}"/> do .NET entrega depois, fora de ordem.</summary>
internal sealed class Progresso(List<int> valores) : IProgress<int>
{
    public void Report(int value) => valores.Add(value);
}
