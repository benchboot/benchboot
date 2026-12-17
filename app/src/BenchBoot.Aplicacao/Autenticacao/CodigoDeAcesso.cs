namespace BenchBoot.Aplicacao.Autenticacao;

/// <summary>
/// O que o técnico digita no navegador (<paramref name="CodigoDoUsuario"/> em
/// <paramref name="Endereco"/>) e o que o app usa para saber se ele autorizou.
/// </summary>
public sealed record CodigoDeAcesso(
    string CodigoDoUsuario,
    Uri Endereco,
    string CodigoDoDispositivo,
    TimeSpan Intervalo,
    DateTimeOffset ExpiraEm);
