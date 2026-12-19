using BenchBoot.Aplicacao.Discos;
using BenchBoot.Aplicacao.Gravacao;
using BenchBoot.Aplicacao.Montagem;
using BenchBoot.Apresentacao.Comum;
using BenchBoot.Dominio.Discos;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BenchBoot.Apresentacao.Telas;

/// <summary>A janela: cabeçalho com o GitHub, os passos do assistente e a tela atual.</summary>
public sealed partial class JanelaViewModel : ObservableObject, IDisposable
{
    private readonly ServicosDoApp _servicos;
    private CancellationTokenSource? _login;

    public JanelaViewModel(ServicosDoApp servicos, string versaoDoApp)
    {
        _servicos = servicos;
        VersaoDoApp = versaoDoApp;
        Inicio = new InicioViewModel(servicos, this);
        TelaAtual = Inicio;
    }

    public string VersaoDoApp { get; }

    public InicioViewModel Inicio { get; }

    [ObservableProperty]
    public partial ObservableObject TelaAtual { get; private set; }

    /// <summary>0 = tela inicial; 1 a 4 = Pendrive, Conteúdo, Montagem e Pronto.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MostraPassos))]
    public partial int Passo { get; private set; }

    public bool MostraPassos => Passo > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoDoGitHub))]
    public partial bool Conectado { get; private set; }

    public string TextoDoGitHub => Conectado ? Textos.GitHubConectado : Textos.GitHubNaoConectado;

    [ObservableProperty]
    public partial LoginViewModel? Login { get; private set; }

    /// <summary>Retoma a sessão guardada (se houver) e carrega a tela inicial.</summary>
    public async Task IniciarAsync()
    {
        var sessao = await _servicos.ObterSessao.ExecutarAsync(CancellationToken.None);
        if (sessao.Sucesso)
        {
            _servicos.SessaoEmUso.Usar(sessao.Valor);
            Conectado = true;
        }

        await Inicio.CarregarAsync();
    }

    public void MostrarInicio()
    {
        Passo = 0;
        TelaAtual = Inicio;
        _ = Inicio.CarregarAsync();
    }

    public void MostrarEscolhaDoPendrive()
    {
        if (Inicio.Catalogo is null)
        {
            return;
        }

        Passo = 1;
        TelaAtual = new PendriveViewModel(this, Inicio.Pendrives);
    }

    public void MostrarConteudo(PendriveNaLista pendrive, ModoDeMontagem modo, OpcoesDoVentoy ventoy, string confirmacao)
    {
        if (Inicio.Catalogo is null)
        {
            return;
        }

        Passo = 2;
        TelaAtual = new ConteudoViewModel(this, _servicos.Cache, Inicio.Catalogo, pendrive, modo, ventoy, confirmacao);
    }

    public void MostrarMontagem(PedidoDeMontagem pedido)
    {
        Passo = 3;
        var montagem = new MontagemViewModel(this, _servicos, pedido);
        TelaAtual = montagem;
        _ = montagem.ExecutarAsync();
    }

    public void MostrarPronto(ResumoDaMontagem resumo)
    {
        Passo = 4;
        TelaAtual = new ProntoViewModel(this, _servicos, resumo);
    }

    [RelayCommand]
    private async Task EntrarAsync()
    {
        _login?.Dispose();
        _login = new CancellationTokenSource();
        var cancelamento = _login.Token;
        var quadro = new LoginViewModel(() => _login?.Cancel(), _servicos.Navegador.Abrir);
        Login = quadro;
        try
        {
            var resultado = await _servicos.Entrar.ExecutarAsync(
                codigo => _servicos.Despachante.Executar(() =>
                {
                    quadro.Mostrar(codigo);
                    _servicos.Navegador.Abrir(codigo.Endereco);
                }),
                cancelamento);
            if (!resultado.Sucesso)
            {
                quadro.MostrarErro(resultado.Erro!.Mensagem);
                return;
            }

            _servicos.SessaoEmUso.Usar(resultado.Valor);
            Conectado = true;
            Login = null;
            MostrarInicio();
        }
        catch (OperationCanceledException)
        {
            Login = null;
        }
    }

    [RelayCommand]
    private void FecharLogin()
    {
        _login?.Cancel();
        Login = null;
    }

    public void Dispose() => _login?.Dispose();

    // A tela de montagem guarda o cancelamento; ao sair dela, ele é liberado.
    partial void OnTelaAtualChanged(ObservableObject oldValue, ObservableObject newValue) =>
        (oldValue as IDisposable)?.Dispose();

    [RelayCommand]
    private void Sair()
    {
        _servicos.Cofre.Apagar();
        _servicos.SessaoEmUso.Usar(null);
        Conectado = false;
        MostrarInicio();
    }
}
