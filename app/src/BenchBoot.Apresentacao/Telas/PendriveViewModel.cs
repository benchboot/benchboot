using System.Collections.ObjectModel;
using BenchBoot.Aplicacao.Discos;
using BenchBoot.Aplicacao.Montagem;
using BenchBoot.Dominio.Discos;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BenchBoot.Apresentacao.Telas;

/// <summary>Passo 1: escolher o pendrive que será apagado e confirmar digitando a letra.</summary>
public sealed partial class PendriveViewModel : ObservableObject
{
    private readonly JanelaViewModel _janela;

    public PendriveViewModel(JanelaViewModel janela, IEnumerable<PendriveNaLista> pendrives)
    {
        _janela = janela;
        Pendrives = [.. pendrives.Where(p => p.Disco.Letra is not null)];
        Selecionado = Pendrives.FirstOrDefault(p => !p.TemBenchBoot) ?? Pendrives.FirstOrDefault();
    }

    public ObservableCollection<PendriveNaLista> Pendrives { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TituloDoAviso), nameof(TextoDoAviso), nameof(TextoDoBotao), nameof(PodeAvancar))]
    [NotifyCanExecuteChangedFor(nameof(AvancarCommand))]
    public partial PendriveNaLista? Selecionado { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Mbr))]
    public partial bool Gpt { get; set; } = true;

    public bool Mbr
    {
        get => !Gpt;
        set => Gpt = !value;
    }

    [ObservableProperty]
    public partial bool SecureBoot { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoDoBotao), nameof(PodeAvancar))]
    [NotifyCanExecuteChangedFor(nameof(AvancarCommand))]
    public partial string Confirmacao { get; set; } = string.Empty;

    private string LetraEscolhida => Selecionado?.Disco.Letra?.ToString() ?? "?";

    public string TituloDoAviso => $"Tudo em {LetraEscolhida}: será apagado";

    public string TextoDoAviso =>
        $"O Ventoy será instalado e o pendrive {LetraEscolhida}: formatado em exFAT. Tudo o que está nele será perdido.";

    public string TextoDoBotao => PodeAvancar ? "Avançar" : $"Digite {LetraEscolhida} para avançar";

    public bool PodeAvancar => Selecionado?.Disco is { } disco && RegrasDoDisco.ConfirmacaoConfere(disco, Confirmacao);

    [RelayCommand(CanExecute = nameof(PodeAvancar))]
    private void Avancar() =>
        _janela.MostrarConteudo(Selecionado!, ModoDeMontagem.DoZero, new OpcoesDoVentoy(Gpt, SecureBoot), Confirmacao.Trim());

    [RelayCommand]
    private void Voltar() => _janela.MostrarInicio();

    partial void OnSelecionadoChanged(PendriveNaLista? value) => Confirmacao = string.Empty;
}
