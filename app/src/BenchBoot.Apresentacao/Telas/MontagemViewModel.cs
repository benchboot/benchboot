using System.Collections.ObjectModel;
using BenchBoot.Aplicacao.Historico;
using BenchBoot.Aplicacao.Montagem;
using BenchBoot.Apresentacao.Comum;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BenchBoot.Apresentacao.Telas;

public enum EstadoNaTela
{
    Aguardando,
    EmAndamento,
    Concluido,
    Falhou,
}

/// <summary>Uma etapa da lista à esquerda da tela de montagem.</summary>
public sealed partial class EtapaNaTela(string nome) : ObservableObject
{
    public string Nome { get; } = nome;

    [ObservableProperty]
    public partial EstadoNaTela Estado { get; set; }

    [ObservableProperty]
    public partial string Situacao { get; set; } = "Aguardando";
}

/// <summary>Uma ISO da lista à direita da tela de montagem.</summary>
public sealed partial class ArquivoNaTela(string nome, long bytes) : ObservableObject
{
    public string Nome { get; } = nome;

    public long Bytes { get; } = bytes;

    public string Tamanho => Formatar.Bytes(Bytes);

    [ObservableProperty]
    public partial double Fracao { get; set; }

    [ObservableProperty]
    public partial EstadoNaTela Estado { get; set; }

    [ObservableProperty]
    public partial string Situacao { get; set; } = "Na fila";

    /// <summary>De 0 a 1: metade para obter (baixar e conferir) e metade para copiar.</summary>
    public double Andamento { get; set; }
}

/// <summary>Passo 3: acompanha a montagem e permite cancelar com segurança.</summary>
public sealed partial class MontagemViewModel : ObservableObject, IDisposable
{
    private readonly JanelaViewModel _janela;
    private readonly ServicosDoApp _servicos;
    private readonly PedidoDeMontagem _pedido;
    private readonly CancellationTokenSource _cancelamento = new();
    private readonly EtapaNaTela? _ventoy;
    private readonly EtapaNaTela _isos = new("Baixar, conferir o SHA-256 e copiar as ISOs");
    private readonly EtapaNaTela _menu = new("Gravar menu BenchBoot (ventoy.json) e pasta Laudos");

    public MontagemViewModel(JanelaViewModel janela, ServicosDoApp servicos, PedidoDeMontagem pedido)
    {
        _janela = janela;
        _servicos = servicos;
        _pedido = pedido;
        if (pedido.Modo == ModoDeMontagem.DoZero)
        {
            _ventoy = new EtapaNaTela($"Instalar o Ventoy no {pedido.Pendrive.Letra}:");
            Etapas.Add(_ventoy);
        }

        Etapas.Add(_isos);
        Etapas.Add(_menu);
        foreach (var iso in pedido.Selecionadas)
        {
            Arquivos.Add(new ArquivoNaTela(iso.Arquivo, iso.Tamanho.Bytes));
        }
    }

    public string Titulo => $"Montando o pendrive {_pedido.Pendrive.Letra}:";

    public ObservableCollection<EtapaNaTela> Etapas { get; } = [];

    public ObservableCollection<ArquivoNaTela> Arquivos { get; } = [];

    public ObservableCollection<string> Registro { get; } = [];

    [ObservableProperty]
    public partial double Fracao { get; private set; }

    [ObservableProperty]
    public partial string TextoDoAndamento { get; private set; } = "0% concluído";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Terminou))]
    public partial string? Erro { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CancelarCommand))]
    public partial bool Rodando { get; private set; }

    public bool Terminou => Erro is not null;

    public async Task ExecutarAsync()
    {
        Rodando = true;
        Escrever($"Montagem {_pedido.Modo} em {_pedido.Pendrive.Letra}: ({_pedido.Pendrive.Modelo}), versão {_pedido.Catalogo.NomeDaVersao}");
        var progresso = new ProgressoImediato<AvisoDeProgresso>(_servicos.Despachante, Mostrar);
        try
        {
            var resultado = await _servicos.Montar.ExecutarAsync(_pedido, progresso, _cancelamento.Token);
            if (resultado.Sucesso)
            {
                Registrar(concluida: true);
                Escrever("Pendrive pronto.");
                _janela.MostrarPronto(resultado.Valor!);
                return;
            }

            Falhar(resultado.Erro!.Mensagem);
        }
        catch (OperationCanceledException)
        {
            Falhar("Montagem cancelada. O pendrive pode ser atualizado depois, sem perder o que já foi copiado.");
        }
        finally
        {
            Rodando = false;
        }
    }

    public void Dispose() => _cancelamento.Dispose();

    private void Falhar(string mensagem)
    {
        Registrar(concluida: false);
        Escrever(mensagem);
        Erro = mensagem;
        foreach (var etapa in Etapas.Where(e => e.Estado == EstadoNaTela.EmAndamento))
        {
            etapa.Estado = EstadoNaTela.Falhou;
            etapa.Situacao = "Interrompido";
        }
    }

    private void Registrar(bool concluida) => _servicos.Historico.Adicionar(new MontagemRegistrada(
        _servicos.Relogio.Agora, _pedido.Pendrive.Modelo, _pedido.Selecionadas.Count, _pedido.Catalogo.NomeDaVersao, concluida));

    private void Mostrar(AvisoDeProgresso aviso)
    {
        if (aviso.Linha is { } linha)
        {
            Escrever(linha);
        }

        switch (aviso.Etapa)
        {
            case EtapaDaMontagem.Ventoy when _ventoy is not null:
                // Só o aviso final da montagem (com a linha "Ventoy instalado") conclui a etapa:
                // o Ventoy chega a 100% mesmo quando falha no fim.
                Andar(_ventoy, aviso.Linha is not null ? null : $"{aviso.Feito}%");
                break;
            case EtapaDaMontagem.Isos:
                Concluir(_ventoy);
                MostrarArquivo(aviso);
                break;
            case EtapaDaMontagem.Menu:
                Concluir(_ventoy);
                Concluir(_isos);
                Concluir(_menu);
                break;
            default:
                break;
        }

        AtualizarAndamento();
    }

    private void MostrarArquivo(AvisoDeProgresso aviso)
    {
        var arquivo = Arquivos.FirstOrDefault(a => a.Nome == aviso.Arquivo);
        if (arquivo is null)
        {
            return;
        }

        var parte = aviso.Total > 0 ? Math.Clamp((double)aviso.Feito / aviso.Total, 0, 1) : 0;
        (arquivo.Estado, arquivo.Situacao, arquivo.Andamento) = aviso.Situacao switch
        {
            SituacaoDoArquivo.Obtendo => (EstadoNaTela.EmAndamento, $"Baixando e conferindo · {(int)(parte * 100)}%", parte / 2),
            SituacaoDoArquivo.Copiando => (EstadoNaTela.EmAndamento, $"Hash OK · copiando {(int)(parte * 100)}%", 0.5 + (parte / 2)),
            SituacaoDoArquivo.Copiado => (EstadoNaTela.Concluido, "Hash OK · copiada", 1),
            SituacaoDoArquivo.Mantido => (EstadoNaTela.Concluido, "Já estava no pendrive", 1),
            SituacaoDoArquivo.Falhou => (EstadoNaTela.Falhou, "Falhou", arquivo.Andamento),
            _ => (EstadoNaTela.Aguardando, "Na fila", 0),
        };
        arquivo.Fracao = arquivo.Andamento;
        var prontas = Arquivos.Count(a => a.Estado == EstadoNaTela.Concluido);
        Andar(_isos, $"{prontas} de {Arquivos.Count}");
    }

    private void AtualizarAndamento()
    {
        var total = Arquivos.Sum(a => (double)Math.Max(1, a.Bytes));
        var isos = Arquivos.Count == 0 ? 1 : Arquivos.Sum(a => a.Andamento * Math.Max(1, a.Bytes)) / total;
        var ventoy = _ventoy is null || _ventoy.Estado == EstadoNaTela.Concluido ? 1 : 0;
        var menu = _menu.Estado == EstadoNaTela.Concluido ? 1 : 0;
        Fracao = (_ventoy is null ? 0 : 0.05 * ventoy) + ((_ventoy is null ? 0.95 : 0.9) * isos) + (0.05 * menu);
        TextoDoAndamento = $"{(int)(Fracao * 100)}% concluído";
    }

    private static void Andar(EtapaNaTela etapa, string? situacao)
    {
        if (situacao is null)
        {
            Concluir(etapa);
            return;
        }

        etapa.Estado = EstadoNaTela.EmAndamento;
        etapa.Situacao = situacao;
    }

    private static void Concluir(EtapaNaTela? etapa)
    {
        if (etapa is { Estado: not EstadoNaTela.Concluido })
        {
            etapa.Estado = EstadoNaTela.Concluido;
            etapa.Situacao = "Concluído";
        }
    }

    private void Escrever(string linha)
    {
        var texto = $"{Formatar.Hora(_servicos.Relogio.Agora)} {linha}";
        Registro.Add(texto);
        _servicos.Registro.Escrever(texto);
    }

    [RelayCommand(CanExecute = nameof(Rodando))]
    private void Cancelar()
    {
        Escrever("Cancelando com segurança: a ISO em andamento é descartada e o registro do pendrive é atualizado.");
        _cancelamento.Cancel();
    }

    [RelayCommand]
    private void Voltar() => _janela.MostrarInicio();

    [RelayCommand]
    private void AbrirRegistro() => _servicos.Registro.Abrir();
}
