namespace BenchBoot.Infraestrutura.Discos;

/// <summary>Roda um programa e devolve o código de saída. Separado para o Ventoy ser testado sem disco.</summary>
public interface IExecutorDeProcessos
{
    Task<int> ExecutarAsync(string programa, IReadOnlyList<string> argumentos, string pasta);
}
