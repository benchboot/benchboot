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
    public string Titulo => $"Pendrive {resumo.Letra}: pronto";

    public string Subtitulo =>
        $"BenchBoot {resumo.Versao} · {resumo.NoMenu.Count} ISOs · {Formatar.Tamanho(resumo.Total)} · montado em {Formatar.Duracao(resumo.Duracao)}";

    public IReadOnlyList<string> Menu => [.. resumo.NoMenu.Select((iso, i) => i == 0
        ? $"{i + 1}. {iso.Nome} · abre sozinho em {new OpcoesDoMenu().TempoEmSegundos} s"
        : $"{i + 1}. {iso.Nome}")];

    public IReadOnlyList<LinhaComValor> Verificacao =>
    [
        new("Hashes SHA-256 conferidos", $"{resumo.NoMenu.Count} de {resumo.NoMenu.Count}", Destaque: true),
        new("Ventoy", resumo.VentoyInstalado ? (resumo.Ventoy.Gpt ? "instalado · GPT" : "instalado · MBR") : "mantido"),
        new("Secure Boot", resumo.VentoyInstalado ? (resumo.Ventoy.SecureBoot ? "Ativado" : "Desativado") : "como estava"),
        new("Registro no pendrive", $"{resumo.Letra}:\\{RegistroDoPendrive.NomeDoArquivo}"),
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
            ? "Pode tirar o pendrive."
            : resultado.Erro!.Mensagem;
    }

    [RelayCommand]
    private void AbrirRegistro() => servicos.Registro.Abrir();

    /// <summary>Tamanho total para testes e para leitores de tela.</summary>
    public Tamanho Total => resumo.Total;
}
