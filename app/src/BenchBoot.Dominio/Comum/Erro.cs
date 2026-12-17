namespace BenchBoot.Dominio.Comum;

/// <summary>Erro esperado, com código estável (para testes e log) e mensagem para o técnico.</summary>
public sealed record Erro(string Codigo, string Mensagem);
