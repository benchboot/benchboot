using BenchBoot.Aplicacao.Autenticacao;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BenchBoot.Apresentacao.Telas;

/// <summary>O quadro do login: o código para digitar no navegador e o estado da espera.</summary>
public sealed partial class LoginViewModel(Action cancelar, Action<Uri> abrir) : ObservableObject
{
    [ObservableProperty]
    public partial string Codigo { get; set; } = "…";

    [ObservableProperty]
    public partial string Endereco { get; set; } = "github.com/login/device";

    [ObservableProperty]
    public partial string Mensagem { get; set; } = "Pedindo um código ao GitHub…";

    [ObservableProperty]
    public partial bool Falhou { get; set; }

    private Uri? _endereco;

    public void Mostrar(CodigoDeAcesso codigo)
    {
        _endereco = codigo.Endereco;
        Codigo = codigo.CodigoDoUsuario;
        Endereco = codigo.Endereco.Host + codigo.Endereco.AbsolutePath;
        Mensagem = "Digite o código no navegador e autorize o BenchBoot. Esta janela continua sozinha.";
    }

    public void MostrarErro(string mensagem)
    {
        Falhou = true;
        Mensagem = mensagem;
    }

    [RelayCommand]
    private void AbrirNavegador()
    {
        if (_endereco is not null)
        {
            abrir(_endereco);
        }
    }

    [RelayCommand]
    private void Cancelar() => cancelar();
}
