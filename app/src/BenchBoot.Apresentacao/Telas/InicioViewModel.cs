using System.Collections.ObjectModel;
using BenchBoot.Aplicacao.Catalogo;
using BenchBoot.Aplicacao.Discos;
using BenchBoot.Aplicacao.Montagem;
using BenchBoot.Apresentacao.Comum;
using BenchBoot.Dominio.Catalogo;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BenchBoot.Apresentacao.Telas;

/// <summary>Uma linha de texto com valor à direita (versão publicada, histórico).</summary>
public sealed record LinhaComValor(string Texto, string Valor, bool Destaque = false);

/// <summary>Tela inicial: pendrives conectados, versão publicada, cache e últimas montagens.</summary>
public sealed partial class InicioViewModel(ServicosDoApp servicos, JanelaViewModel janela) : ObservableObject
{
    public ObservableCollection<PendriveNaLista> Pendrives { get; } = [];

    public ObservableCollection<LinhaComValor> ItensDaVersao { get; } = [];

    public ObservableCollection<string> Avisos { get; } = [];

    public ObservableCollection<LinhaComValor> Historico { get; } = [];

    public CatalogoCarregado? Catalogo { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PrepararNovoCommand), nameof(AtualizarPendriveCommand))]
    public partial bool Carregando { get; private set; }

    [ObservableProperty]
    public partial string VersaoPublicada { get; private set; } = "…";

    [ObservableProperty]
    public partial string? Erro { get; private set; }

    [ObservableProperty]
    public partial string TextoDoCache { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AtualizarPendriveCommand))]
    [NotifyPropertyChangedFor(nameof(TextoDeAtualizar))]
    public partial PendriveNaLista? Selecionado { get; set; }

    public string TextoDeAtualizar => Selecionado switch
    {
        { PodeAtualizar: true, EmDia: true } p => Textos.PendriveJaEmDia(p.Letra, Catalogo?.NomeDaVersao),
        { PodeAtualizar: true } p => Textos.AtualizarParaVersao(p.Letra, Catalogo?.NomeDaVersao),
        _ => Textos.AtualizarPendrive,
    };

    public bool SemPendrive => Pendrives.Count == 0;

    [RelayCommand]
    public async Task CarregarAsync()
    {
        Carregando = true;
        Erro = null;
        try
        {
            var catalogo = await servicos.Catalogo.ExecutarAsync(CancellationToken.None);
            MostrarCatalogo(catalogo.Sucesso ? catalogo.Valor : null, catalogo.Erro?.Mensagem);
            await CarregarPendrivesAsync();
            MostrarCacheEHistorico();
        }
        finally
        {
            Carregando = false;
        }
    }

    private void MostrarCatalogo(CatalogoCarregado? catalogo, string? erro)
    {
        Catalogo = catalogo;
        Erro = erro;
        VersaoPublicada = catalogo?.NomeDaVersao ?? Textos.Indisponivel;
        ItensDaVersao.Clear();
        Avisos.Clear();
        if (catalogo is null)
        {
            return;
        }

        foreach (var iso in catalogo.Catalogo.Isos.Where(i => i.Grupo == GrupoDeIso.BenchBoot))
        {
            ItensDaVersao.Add(new LinhaComValor(iso.Nome, Formatar.Tamanho(iso.Tamanho)));
        }

        var terceiros = catalogo.Catalogo.Isos.Count(i => i.Grupo == GrupoDeIso.Terceiros);
        if (terceiros > 0)
        {
            ItensDaVersao.Add(new LinhaComValor(Textos.FerramentasDeTerceiros, Textos.QuantasIsos(terceiros)));
        }

        foreach (var aviso in catalogo.Avisos)
        {
            Avisos.Add(aviso);
        }
    }

    private async Task CarregarPendrivesAsync()
    {
        var discos = await servicos.Pendrives.ExecutarAsync(CancellationToken.None);
        var anterior = Selecionado?.Disco.Numero;
        Pendrives.Clear();
        if (!discos.Sucesso)
        {
            Erro ??= discos.Erro!.Mensagem;
        }

        foreach (var disco in discos.Valor ?? [])
        {
            var estado = disco.Letra is { } letra ? await servicos.Arquivos.LerAsync(letra, CancellationToken.None) : null;
            Pendrives.Add(new PendriveNaLista(disco, estado is { Sucesso: true } ? estado.Valor : null, Catalogo?.NomeDaVersao));
        }

        Selecionado = Pendrives.FirstOrDefault(p => p.Disco.Numero == anterior)
            ?? Pendrives.FirstOrDefault(p => p.PodeAtualizar)
            ?? Pendrives.FirstOrDefault();
        OnPropertyChanged(nameof(SemPendrive));
    }

    private void MostrarCacheEHistorico()
    {
        TextoDoCache = Textos.CacheJaBaixado(Formatar.Tamanho(servicos.Cache.Ocupado()), servicos.Cache.Pasta);
        Historico.Clear();
        foreach (var montagem in servicos.Historico.Ler().Take(5))
        {
            Historico.Add(new LinhaComValor(
                Textos.HistoricoLinha(Formatar.Data(montagem.Quando), montagem.Pendrive, montagem.Isos),
                montagem.Concluida ? Textos.HistoricoOk(montagem.Versao) : Textos.HistoricoIncompleto,
                !montagem.Concluida));
        }
    }

    private bool PodePrepararNovo() => !Carregando && Catalogo is not null && Pendrives.Count > 0;

    [RelayCommand(CanExecute = nameof(PodePrepararNovo))]
    private void PrepararNovo() => janela.MostrarEscolhaDoPendrive();

    private bool PodeAtualizar() => !Carregando && Catalogo is not null && Selecionado is { PodeAtualizar: true, EmDia: false };

    [RelayCommand(CanExecute = nameof(PodeAtualizar))]
    private void AtualizarPendrive() =>
        janela.MostrarConteudo(Selecionado!, ModoDeMontagem.Atualizar, new OpcoesDoVentoy(Gpt: true, SecureBoot: true), string.Empty);
}
