using BenchBoot.Dominio.Catalogo;

namespace BenchBoot.Dominio.Montagem;

/// <summary>
/// ISO que o próprio app gravou no pendrive (registrada no benchboot.json).
/// Arquivos que o técnico copiou por conta própria nunca entram aqui e nunca são apagados.
/// </summary>
public sealed record ArquivoGerenciado(string Nome, Tamanho Tamanho, string Sha256);
