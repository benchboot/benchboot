using BenchBoot.Dominio.Comum;
using BenchBoot.Dominio.Discos;

namespace BenchBoot.Aplicacao.Discos;

/// <summary>Opções do Ventoy escolhidas na tela do pendrive.</summary>
public sealed record OpcoesDoVentoy(bool Gpt, bool SecureBoot);

/// <summary>
/// Instala ou atualiza o Ventoy num disco. Sem <see cref="CancellationToken"/> de propósito:
/// parar no meio da gravação deixaria o pendrive inutilizável.
/// </summary>
public interface IVentoy
{
    /// <summary>Apaga o disco e instala o Ventoy.</summary>
    /// <param name="progresso">Porcentagem de 0 a 100.</param>
    Task<Resultado> InstalarAsync(Disco disco, OpcoesDoVentoy opcoes, IProgress<int>? progresso);

    /// <summary>Atualiza o Ventoy sem mexer nas ISOs.</summary>
    /// <param name="progresso">Porcentagem de 0 a 100.</param>
    Task<Resultado> AtualizarAsync(Disco disco, OpcoesDoVentoy opcoes, IProgress<int>? progresso);
}
