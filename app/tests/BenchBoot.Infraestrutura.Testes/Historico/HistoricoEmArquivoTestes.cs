using BenchBoot.Aplicacao.Historico;
using BenchBoot.Infraestrutura.Historico;

namespace BenchBoot.Infraestrutura.Testes.Historico;

public sealed class HistoricoEmArquivoTestes : IDisposable
{
    private readonly PastaTemporaria _pasta = new();

    private string Arquivo => Path.Join(_pasta.Caminho, "sub", "historico.json");

    public void Dispose() => _pasta.Dispose();

    private static MontagemRegistrada Montagem(int i) =>
        new(DateTimeOffset.UnixEpoch.AddDays(i), $"Pendrive {i}", i, "v0.1.0", i % 2 == 0);

    [Fact]
    public void SemArquivo_Vazio()
    {
        new HistoricoEmArquivo(Arquivo).Ler().ShouldBeEmpty();
    }

    [Fact]
    public void Adicionar_MaisRecentePrimeiroEGuardaNoMaximoVinte()
    {
        var historico = new HistoricoEmArquivo(Arquivo);
        for (var i = 0; i < HistoricoEmArquivo.Maximo + 5; i++)
        {
            historico.Adicionar(Montagem(i));
        }

        var lido = new HistoricoEmArquivo(Arquivo).Ler();

        lido.Count.ShouldBe(HistoricoEmArquivo.Maximo);
        lido[0].ShouldBe(Montagem(HistoricoEmArquivo.Maximo + 4));
    }

    [Fact]
    public void ArquivoDanificado_ViraVazio()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Arquivo)!);
        File.WriteAllText(Arquivo, "[{");

        new HistoricoEmArquivo(Arquivo).Ler().ShouldBeEmpty();
    }

    [Fact]
    public void NaoConsegueGravar_NaoLancaErro()
    {
        Directory.CreateDirectory(Arquivo);

        Should.NotThrow(() => new HistoricoEmArquivo(Arquivo).Adicionar(Montagem(1)));
    }

    [Fact]
    public void DoUsuario_PodeSerCriado()
    {
        HistoricoEmArquivo.DoUsuario().ShouldNotBeNull();
    }
}
