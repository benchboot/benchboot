using BenchBoot.Infraestrutura.Discos;

namespace BenchBoot.Infraestrutura.Testes.Discos;

public class ExecutorDeProcessosTestes
{
    [Fact]
    public async Task DevolveOCodigoDeSaida()
    {
        var codigo = await new ExecutorDeProcessos().ExecutarAsync("dotnet", ["--version"], Path.GetTempPath());

        codigo.ShouldBe(0);
    }

    [Fact]
    public async Task ProgramaQueNaoExiste_LancaErroDoSistema()
    {
        await Should.ThrowAsync<System.ComponentModel.Win32Exception>(() =>
            new ExecutorDeProcessos().ExecutarAsync("programa-que-nao-existe-benchboot", [], Path.GetTempPath()));
    }
}
