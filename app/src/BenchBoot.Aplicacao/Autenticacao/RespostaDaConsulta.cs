namespace BenchBoot.Aplicacao.Autenticacao;

public enum EstadoDaAutorizacao
{
    Pendente,
    Devagar,
    Negado,
    Expirou,
    Concedido,
}

/// <summary>Resposta do GitHub enquanto o técnico ainda não terminou de autorizar no navegador.</summary>
public sealed record RespostaDaConsulta(EstadoDaAutorizacao Estado, SessaoDoGitHub? Sessao, TimeSpan? NovoIntervalo)
{
    public static RespostaDaConsulta Pendente { get; } = new(EstadoDaAutorizacao.Pendente, null, null);

    public static RespostaDaConsulta Negado { get; } = new(EstadoDaAutorizacao.Negado, null, null);

    public static RespostaDaConsulta Expirou { get; } = new(EstadoDaAutorizacao.Expirou, null, null);

    public static RespostaDaConsulta Devagar(TimeSpan? novoIntervalo) => new(EstadoDaAutorizacao.Devagar, null, novoIntervalo);

    public static RespostaDaConsulta Concedido(SessaoDoGitHub sessao) => new(EstadoDaAutorizacao.Concedido, sessao, null);
}
