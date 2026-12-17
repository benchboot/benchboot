namespace BenchBoot.Infraestrutura.Testes.Autenticacao;

internal sealed class RelogioFixo(DateTimeOffset agora) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => agora;
}
