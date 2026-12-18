using System.Collections.ObjectModel;
using System.ComponentModel;
using BenchBoot.Aplicacao.Catalogo;
using BenchBoot.Aplicacao.Discos;
using BenchBoot.Aplicacao.Downloads;
using BenchBoot.Aplicacao.Montagem;
using BenchBoot.Apresentacao.Comum;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Menu;
using BenchBoot.Dominio.Montagem;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BenchBoot.Apresentacao.Telas;

/// <summary>Uma ISO com a caixa de marcar.</summary>
public sealed partial class IsoParaMarcar(IsoDoCatalogo iso, bool noCache) : ObservableObject
{
    public IsoDoCatalogo Iso { get; } = iso;

    public bool NoCache { get; } = noCache;

    public string Nome => Iso.Nome;

    public string Descricao => NomesDasIsos.Descricao(Iso.Arquivo);

    public string Tamanho => Formatar.Tamanho(Iso.Tamanho);

    [ObservableProperty]
    public partial bool Marcada { get; set; } = true;
}

/// <summary>Passo 2: o que vai no pendrive, se cabe e quanto falta baixar.</summary>
public sealed partial class ConteudoViewModel : ObservableObject
{
    private readonly JanelaViewModel _janela;
    private readonly CatalogoCarregado _catalogo;
    private readonly PendriveNaLista _pendrive;
    private readonly ModoDeMontagem _modo;
    private readonly OpcoesDoVentoy _ventoy;
    private readonly string _confirmacao;

    public ConteudoViewModel(
        JanelaViewModel janela, ICacheDeIsos cache, CatalogoCarregado catalogo, PendriveNaLista pendrive,
        ModoDeMontagem modo, OpcoesDoVentoy ventoy, string confirmacao)
    {
        _janela = janela;
        _catalogo = catalogo;
        _pendrive = pendrive;
        _modo = modo;
        _ventoy = ventoy;
        _confirmacao = confirmacao;
        var todas = catalogo.Catalogo.Isos.Select(i => new IsoParaMarcar(i, cache.Existe(cache.CaminhoFinal(i)))).ToList();
        BenchBoot = [.. todas.Where(i => i.Iso.Grupo == GrupoDeIso.BenchBoot)];
        Terceiros = [.. todas.Where(i => i.Iso.Grupo == GrupoDeIso.Terceiros)];
        Avisos = [.. catalogo.Avisos];
        foreach (var iso in todas)
        {
            iso.PropertyChanged += AoMarcar;
        }

        Recalcular();
    }

    public ObservableCollection<IsoParaMarcar> BenchBoot { get; }

    public ObservableCollection<IsoParaMarcar> Terceiros { get; }

    public ObservableCollection<string> Avisos { get; }

    public string Subtitulo =>
        $"Versão {_catalogo.NomeDaVersao} dos Releases. Cada ISO tem o SHA-256 conferido antes de ir para o pendrive.";

    public string TituloDoEspaco => $"Espaço no pendrive {_pendrive.Letra}";

    public string TextoDoBotao => _modo == ModoDeMontagem.DoZero ? "Montar pendrive" : $"Atualizar {_pendrive.Letra}";

    [ObservableProperty]
    public partial string EspacoUsado { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string EspacoTotal { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial double FracaoUsada { get; private set; }

    [ObservableProperty]
    public partial string TextoDaSobra { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool Cabe { get; private set; }

    [ObservableProperty]
    public partial string JaNoCache { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string BaixarAgora { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Selecionadas { get; private set; } = string.Empty;

    private List<IsoDoCatalogo> Marcadas =>
        [.. BenchBoot.Concat(Terceiros).Where(i => i.Marcada).Select(i => i.Iso)];

    private void AoMarcar(object? remetente, PropertyChangedEventArgs evento) => Recalcular();

    private void Recalcular()
    {
        var marcadas = BenchBoot.Concat(Terceiros).Where(i => i.Marcada).ToList();
        var plano = Plano([.. marcadas.Select(i => i.Iso)]);
        EspacoUsado = Formatar.Tamanho(plano.EspacoNecessario);
        EspacoTotal = $"de {Formatar.Tamanho(plano.EspacoDisponivel)}";
        FracaoUsada = plano.EspacoDisponivel.Bytes == 0 ? 1 : Math.Min(1, (double)plano.EspacoNecessario.Bytes / plano.EspacoDisponivel.Bytes);
        Cabe = plano.Cabe;
        TextoDaSobra = plano.Cabe
            ? $"Sobram {Formatar.Tamanho(plano.EspacoDisponivel.SubtrairAteZero(plano.EspacoNecessario))} livres"
            : $"Faltam {Formatar.Tamanho(plano.Falta)}: desmarque alguma ISO";
        var copiar = plano.Copiar.ToHashSet();
        var aCopiar = marcadas.Where(i => copiar.Contains(i.Iso)).ToList();
        JaNoCache = Formatar.Tamanho(Tamanho.Somar(aCopiar.Where(i => i.NoCache).Select(i => i.Iso.Tamanho)));
        BaixarAgora = Formatar.Tamanho(Tamanho.Somar(aCopiar.Where(i => !i.NoCache).Select(i => i.Iso.Tamanho)));
        Selecionadas = marcadas.Count == 1 ? "1 ISO selecionada" : $"{marcadas.Count} ISOs selecionadas";
        MontarCommand.NotifyCanExecuteChanged();
    }

    private PlanoDeMontagem Plano(IReadOnlyList<IsoDoCatalogo> marcadas) => _modo == ModoDeMontagem.DoZero
        ? PlanoDeMontagem.ParaPendriveNovo(_pendrive.Disco, marcadas)
        : PlanoDeMontagem.ParaAtualizar(
            _pendrive.Estado!.EspacoLivre, _pendrive.Estado.Registro?.Arquivos ?? [], marcadas);

    private bool PodeMontar() => Cabe && BenchBoot.Concat(Terceiros).Any(i => i.Marcada);

    [RelayCommand(CanExecute = nameof(PodeMontar))]
    private void Montar() => _janela.MostrarMontagem(new PedidoDeMontagem(
        _pendrive.Disco, _modo, _confirmacao, _ventoy, _catalogo, Marcadas, new OpcoesDoMenu()));

    [RelayCommand]
    private void Voltar()
    {
        if (_modo == ModoDeMontagem.DoZero)
        {
            _janela.MostrarEscolhaDoPendrive();
        }
        else
        {
            _janela.MostrarInicio();
        }
    }
}
