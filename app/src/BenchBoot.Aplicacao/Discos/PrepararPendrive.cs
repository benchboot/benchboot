using BenchBoot.Dominio.Comum;
using BenchBoot.Dominio.Discos;

namespace BenchBoot.Aplicacao.Discos;

/// <summary>O disco que o técnico escolheu na tela e a letra que ele digitou para confirmar.</summary>
public sealed record PedidoDeInstalacao(Disco Escolhido, string Confirmacao, OpcoesDoVentoy Opcoes);

/// <summary>
/// Instala ou atualiza o Ventoy só depois de reler os discos e conferir que o escolhido ainda
/// é o mesmo pendrive, que ele pode ser usado e, para apagar, que a letra digitada confere.
/// </summary>
public sealed class PrepararPendrive(IListaDeDiscos lista, IVentoy ventoy)
{
    public async Task<Resultado> InstalarAsync(
        PedidoDeInstalacao pedido, IProgress<int>? progresso, CancellationToken cancelamento)
    {
        if (!RegrasDoDisco.ConfirmacaoConfere(pedido.Escolhido, pedido.Confirmacao))
        {
            return Resultado.Falhou(
                "disco.confirmacao-errada", "A letra digitada não é a do pendrive escolhido. Nada foi apagado.");
        }

        var conferencia = await ConferirAsync(pedido.Escolhido, cancelamento);
        return conferencia.Sucesso ? await ventoy.InstalarAsync(pedido.Escolhido, pedido.Opcoes, progresso) : conferencia;
    }

    public async Task<Resultado> AtualizarAsync(
        Disco escolhido, OpcoesDoVentoy opcoes, IProgress<int>? progresso, CancellationToken cancelamento)
    {
        var conferencia = await ConferirAsync(escolhido, cancelamento);
        return conferencia.Sucesso ? await ventoy.AtualizarAsync(escolhido, opcoes, progresso) : conferencia;
    }

    private async Task<Resultado> ConferirAsync(Disco escolhido, CancellationToken cancelamento)
    {
        cancelamento.ThrowIfCancellationRequested();
        var regra = RegrasDoDisco.PodeSerUsado(escolhido);
        if (!regra.Sucesso)
        {
            return regra;
        }

        var discos = await lista.ListarAsync(cancelamento);
        cancelamento.ThrowIfCancellationRequested();
        if (!discos.Sucesso)
        {
            return Resultado.Falhou(discos.Erro!.Codigo, discos.Erro.Mensagem);
        }

        var atual = discos.Valor!.FirstOrDefault(d => d.Numero == escolhido.Numero);
        if (atual is null)
        {
            return Resultado.Falhou("disco.nao-encontrado", "O pendrive não está mais conectado.");
        }

        return atual == escolhido
            ? Resultado.Sucedeu()
            : Resultado.Falhou("disco.mudou", "Os discos mudaram desde a escolha. Escolha o pendrive de novo.");
    }
}
