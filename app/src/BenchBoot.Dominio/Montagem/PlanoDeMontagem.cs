using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Discos;

namespace BenchBoot.Dominio.Montagem;

/// <summary>O que copiar, manter e remover, e se cabe no pendrive.</summary>
public sealed class PlanoDeMontagem
{
    /// <summary>Partição VTOYEFI que o Ventoy cria no fim do pendrive.</summary>
    public static readonly Tamanho ReservaDoVentoy = Tamanho.DeMiB(32);

    /// <summary>Folga para o sistema de arquivos e para o ventoy.json e o benchboot.json.</summary>
    public static readonly Tamanho Margem = Tamanho.DeMiB(64);

    private PlanoDeMontagem(
        IReadOnlyList<IsoDoCatalogo> copiar,
        IReadOnlyList<IsoDoCatalogo> manter,
        IReadOnlyList<ArquivoGerenciado> remover,
        Tamanho espacoDisponivel)
    {
        Copiar = copiar;
        Manter = manter;
        Remover = remover;
        EspacoNecessario = Tamanho.Somar(copiar.Select(i => i.Tamanho));
        EspacoDisponivel = espacoDisponivel;
    }

    public IReadOnlyList<IsoDoCatalogo> Copiar { get; }

    public IReadOnlyList<IsoDoCatalogo> Manter { get; }

    /// <summary>Removidos antes da cópia, liberando espaço.</summary>
    public IReadOnlyList<ArquivoGerenciado> Remover { get; }

    public Tamanho EspacoNecessario { get; }

    public Tamanho EspacoDisponivel { get; }

    public bool Cabe => EspacoNecessario <= EspacoDisponivel;

    public Tamanho Falta => EspacoNecessario.SubtrairAteZero(EspacoDisponivel);

    /// <summary>Pendrive que vai ser apagado e receber o Ventoy do zero.</summary>
    public static PlanoDeMontagem ParaPendriveNovo(Disco pendrive, IReadOnlyList<IsoDoCatalogo> selecionadas)
    {
        var disponivel = pendrive.Capacidade.SubtrairAteZero(ReservaDoVentoy).SubtrairAteZero(Margem);
        return new PlanoDeMontagem(selecionadas, [], [], disponivel);
    }

    /// <summary>Pendrive BenchBoot que já tem Ventoy: só muda o que for diferente.</summary>
    public static PlanoDeMontagem ParaAtualizar(
        Tamanho espacoLivre, IReadOnlyCollection<ArquivoGerenciado> atuais, IReadOnlyList<IsoDoCatalogo> selecionadas)
    {
        var porNome = atuais.ToDictionary(a => a.Nome, StringComparer.OrdinalIgnoreCase);

        var manter = selecionadas.Where(iso => MesmoConteudo(porNome, iso)).ToList();
        var copiar = selecionadas.Except(manter).ToList();
        var nomesMantidos = manter.Select(i => i.Arquivo).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var remover = atuais.Where(a => !nomesMantidos.Contains(a.Nome)).ToList();

        var liberado = Tamanho.Somar(remover.Select(a => a.Tamanho));
        var disponivel = (espacoLivre + liberado).SubtrairAteZero(Margem);
        return new PlanoDeMontagem(copiar, manter, remover, disponivel);
    }

    private static bool MesmoConteudo(Dictionary<string, ArquivoGerenciado> porNome, IsoDoCatalogo iso) =>
        porNome.TryGetValue(iso.Arquivo, out var atual)
        && string.Equals(atual.Sha256, iso.Sha256, StringComparison.OrdinalIgnoreCase);
}
