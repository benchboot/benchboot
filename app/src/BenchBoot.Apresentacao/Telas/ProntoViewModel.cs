using BenchBoot.Aplicacao.Montagem;
using BenchBoot.Apresentacao.Comum;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Menu;
using BenchBoot.Dominio.Montagem;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BenchBoot.Apresentacao.Telas;

/// <summary>Passo 4: o pendrive pronto, o menu de boot e a conferência.</summary>
public sealed partial class ProntoViewModel(JanelaViewModel janela, ServicosDoApp servicos, ResumoDaMontagem resumo)
    : ObservableObject
{
    public string Titulo => Textos.ProntoTitulo(resumo.Letra);

    public string Subtitulo =>
        Textos.ProntoSubtitulo(resumo.Versao, resumo.NoMenu.Count, Formatar.Tamanho(resumo.Total), Formatar.Duracao(resumo.Duracao));

    public IReadOnlyList<string> Menu
    {
        get
        {
            var padrao = MenuDoVentoy.Padrao(resumo.NoMenu);
            return [.. resumo.NoMenu.Select(iso => iso == padrao
                ? Textos.MenuPadrao(iso.Nome, new OpcoesDoMenu().TempoEmSegundos)
                : iso.Nome)];
        }
    }

    public IReadOnlyList<LinhaComValor> Verificacao =>
    [
        new(Textos.HashesConferidos, Textos.DeTotal(resumo.NoMenu.Count, resumo.NoMenu.Count), Destaque: true),
        new("Ventoy", resumo.VentoyInstalado ? (resumo.Ventoy.Gpt ? Textos.VentoyInstaladoGpt : Textos.VentoyInstaladoMbr) : Textos.VentoyMantido),
        new("Secure Boot", resumo.VentoyInstalado ? (resumo.Ventoy.SecureBoot ? Textos.Ativado : Textos.Desativado) : Textos.ComoEstava),
        new(Textos.RegistroNoPendrive, $"{resumo.Letra}:\\{RegistroDoPendrive.NomeDoArquivo}"),
    ];

    [ObservableProperty]
    public partial string? MensagemDeEjecao { get; private set; }

    [RelayCommand]
    private void MontarOutro() => janela.MostrarInicio();

    [RelayCommand]
    private void Ejetar()
    {
        var resultado = servicos.Ejetor.Ejetar(resumo.Letra);
        MensagemDeEjecao = resultado.Sucesso
            ? Textos.PodeTirar
            : resultado.Erro!.Mensagem;
    }

    [RelayCommand]
    private void AbrirRegistro() => servicos.Registro.Abrir();

    /// <summary>Tamanho total para testes e para leitores de tela.</summary>
    public Tamanho Total => resumo.Total;
}
