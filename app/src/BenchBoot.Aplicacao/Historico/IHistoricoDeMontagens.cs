namespace BenchBoot.Aplicacao.Historico;

/// <summary>Uma montagem feita neste PC, para a lista da tela inicial.</summary>
public sealed record MontagemRegistrada(DateTimeOffset Quando, string Pendrive, int Isos, string Versao, bool Concluida);

/// <summary>Últimas montagens feitas neste PC, da mais recente para a mais antiga.</summary>
public interface IHistoricoDeMontagens
{
    IReadOnlyList<MontagemRegistrada> Ler();

    void Adicionar(MontagemRegistrada montagem);
}
