using BenchBoot.Aplicacao.Autenticacao;
using BenchBoot.Aplicacao.Discos;
using BenchBoot.Aplicacao.Downloads;
using BenchBoot.Aplicacao.Gravacao;
using BenchBoot.Dominio.Catalogo;
using BenchBoot.Dominio.Comum;
using BenchBoot.Dominio.Discos;
using BenchBoot.Dominio.Menu;
using BenchBoot.Dominio.Montagem;

namespace BenchBoot.Aplicacao.Montagem;

/// <summary>
/// Monta o pendrive de ponta a ponta: Ventoy (no modo do zero), ISOs com SHA-256 conferido,
/// menu de boot, benchboot.json e pasta Laudos. Nenhuma ISO chega ao pendrive sem o hash
/// conferido, e só ISOs registradas pelo próprio app são removidas.
/// </summary>
public sealed class MontarPendrive(
    PrepararPendrive preparar,
    IListaDeDiscos lista,
    IArquivosDoPendrive arquivos,
    ObterIsoVerificada obter,
    IRelogio relogio)
{
    public const string ArquivoDoMenu = "ventoy/ventoy.json";
    public const string PastaDeLaudos = "Laudos";

    /// <summary>Quantas vezes esperar o Windows montar a unidade depois de instalar o Ventoy.</summary>
    public const int TentativasDeAcharAUnidade = 30;

    public static readonly TimeSpan EsperaPelaUnidade = TimeSpan.FromSeconds(1);

    public async Task<Resultado<ResumoDaMontagem>> ExecutarAsync(
        PedidoDeMontagem pedido, IProgress<AvisoDeProgresso>? progresso, CancellationToken cancelamento)
    {
        var inicio = relogio.Agora;
        var menu = MenuDoVentoy.Gerar([.. pedido.Selecionadas.Select(i => new ItemDoMenu(i))], pedido.Menu);
        if (!menu.Sucesso)
        {
            return Falhou(menu.Erro!);
        }

        var unidade = pedido.Modo == ModoDeMontagem.DoZero
            ? await InstalarVentoyAsync(pedido, progresso, cancelamento)
            : await AbrirPendriveAsync(pedido.Pendrive, cancelamento);
        if (!unidade.Sucesso)
        {
            return Falhou(unidade.Erro!);
        }

        var (letra, estado) = unidade.Valor;
        var plano = PlanoDeMontagem.ParaAtualizar(
            estado.EspacoLivre, estado.Registro?.Arquivos ?? [], pedido.Selecionadas);
        if (!plano.Cabe)
        {
            return Falhou(SemEspaco(plano));
        }

        var copia = await CopiarIsosAsync(pedido, letra, plano, progresso, cancelamento);
        if (!copia.Sucesso)
        {
            return Falhou(copia.Erro!);
        }

        var final = GravarMenu(letra, menu.Valor!, progresso);
        if (!final.Sucesso)
        {
            return Falhou(final.Erro!);
        }

        var noMenu = MenuDoVentoy.Ordenar(pedido.Selecionadas);
        return Resultado.Sucedeu(new ResumoDaMontagem(
            letra,
            pedido.Catalogo.NomeDaVersao,
            noMenu,
            Tamanho.Somar(noMenu.Select(i => i.Tamanho)),
            relogio.Agora - inicio,
            pedido.Modo == ModoDeMontagem.DoZero,
            pedido.Ventoy));
    }

    private async Task<Resultado<(char Letra, EstadoDoPendrive Estado)>> InstalarVentoyAsync(
        PedidoDeMontagem pedido, IProgress<AvisoDeProgresso>? progresso, CancellationToken cancelamento)
    {
        // Confere o espaço antes de apagar qualquer coisa.
        var previsto = PlanoDeMontagem.ParaPendriveNovo(pedido.Pendrive, pedido.Selecionadas);
        if (!previsto.Cabe)
        {
            return Resultado.Falhou<(char, EstadoDoPendrive)>(SemEspaco(previsto).Codigo, SemEspaco(previsto).Mensagem);
        }

        var porcentagem = new Progresso<int>(p => progresso?.Report(new AvisoDeProgresso(EtapaDaMontagem.Ventoy, Feito: p, Total: 100)));
        var instalacao = await preparar.InstalarAsync(
            new PedidoDeInstalacao(pedido.Pendrive, pedido.Confirmacao, pedido.Ventoy), porcentagem, cancelamento);
        if (!instalacao.Sucesso)
        {
            return Resultado.Falhou<(char, EstadoDoPendrive)>(instalacao.Erro!.Codigo, instalacao.Erro.Mensagem);
        }

        progresso?.Report(new AvisoDeProgresso(
            EtapaDaMontagem.Ventoy, Feito: 100, Total: 100,
            Linha: $"Ventoy instalado em \\\\.\\PhysicalDrive{pedido.Pendrive.Numero} ({(pedido.Ventoy.Gpt ? "GPT" : "MBR")}{(pedido.Ventoy.SecureBoot ? ", Secure Boot" : string.Empty)})"));
        return await AguardarUnidadeAsync(pedido.Pendrive.Numero, cancelamento);
    }

    // Depois do Ventoy, o Windows remonta o pendrive e pode trocar a letra.
    private async Task<Resultado<(char Letra, EstadoDoPendrive Estado)>> AguardarUnidadeAsync(
        int numero, CancellationToken cancelamento)
    {
        for (var tentativa = 0; tentativa < TentativasDeAcharAUnidade; tentativa++)
        {
            cancelamento.ThrowIfCancellationRequested();
            var discos = await lista.ListarAsync(cancelamento);
            if (discos.Sucesso && discos.Valor!.FirstOrDefault(d => d.Numero == numero)?.Letra is { } letra)
            {
                var estado = await arquivos.LerAsync(letra, cancelamento);
                if (estado.Sucesso && estado.Valor!.TemVentoy)
                {
                    return Resultado.Sucedeu((letra, estado.Valor));
                }
            }

            await relogio.AguardarAsync(EsperaPelaUnidade, cancelamento);
        }

        return Resultado.Falhou<(char, EstadoDoPendrive)>(
            "montagem.unidade-sumiu", "O Ventoy foi instalado, mas o Windows não montou o pendrive. Reconecte e use Atualizar.");
    }

    private async Task<Resultado<(char Letra, EstadoDoPendrive Estado)>> AbrirPendriveAsync(
        Disco pendrive, CancellationToken cancelamento)
    {
        var regra = RegrasDoDisco.PodeSerUsado(pendrive);
        if (!regra.Sucesso)
        {
            return Resultado.Falhou<(char, EstadoDoPendrive)>(regra.Erro!.Codigo, regra.Erro.Mensagem);
        }

        if (pendrive.Letra is not { } letra)
        {
            return Resultado.Falhou<(char, EstadoDoPendrive)>("montagem.sem-letra", "O pendrive está sem letra de unidade no Windows.");
        }

        var estado = await arquivos.LerAsync(letra, cancelamento);
        if (!estado.Sucesso)
        {
            return Resultado.Falhou<(char, EstadoDoPendrive)>(estado.Erro!.Codigo, estado.Erro.Mensagem);
        }

        if (!estado.Valor!.TemVentoy)
        {
            return Resultado.Falhou<(char, EstadoDoPendrive)>(
                "montagem.sem-ventoy", "Este pendrive ainda não tem o Ventoy. Use Preparar pendrive novo.");
        }

        return estado.Valor.RegistroDanificado
            ? Resultado.Falhou<(char, EstadoDoPendrive)>(
                "registro.invalido", "O benchboot.json do pendrive está danificado. Monte o pendrive do zero.")
            : Resultado.Sucedeu((letra, estado.Valor));
    }

    private async Task<Resultado> CopiarIsosAsync(
        PedidoDeMontagem pedido, char letra, PlanoDeMontagem plano,
        IProgress<AvisoDeProgresso>? progresso, CancellationToken cancelamento)
    {
        var gravados = plano.Manter.Select(Gerenciado).ToList();
        foreach (var iso in plano.Manter)
        {
            progresso?.Report(new AvisoDeProgresso(EtapaDaMontagem.Isos, iso.Arquivo, SituacaoDoArquivo.Mantido, iso.Tamanho.Bytes, iso.Tamanho.Bytes));
        }

        foreach (var iso in plano.Copiar)
        {
            progresso?.Report(new AvisoDeProgresso(EtapaDaMontagem.Isos, iso.Arquivo, SituacaoDoArquivo.NaFila, 0, iso.Tamanho.Bytes));
        }

        try
        {
            foreach (var antigo in plano.Remover)
            {
                var apagado = arquivos.Apagar(letra, antigo.Nome);
                if (!apagado.Sucesso)
                {
                    return apagado;
                }

                progresso?.Report(new AvisoDeProgresso(EtapaDaMontagem.Isos, antigo.Nome, SituacaoDoArquivo.Removido, Linha: $"{antigo.Nome}: removida (saiu da seleção ou mudou de versão)"));
            }

            foreach (var iso in plano.Copiar)
            {
                cancelamento.ThrowIfCancellationRequested();
                var copiada = await CopiarAsync(pedido, letra, iso, progresso, cancelamento);
                if (!copiada.Sucesso)
                {
                    progresso?.Report(new AvisoDeProgresso(EtapaDaMontagem.Isos, iso.Arquivo, SituacaoDoArquivo.Falhou, Linha: $"{iso.Arquivo}: {copiada.Erro!.Mensagem}"));
                    return copiada;
                }

                gravados.Add(Gerenciado(iso));
            }

            return Resultado.Sucedeu();
        }
        finally
        {
            // Mesmo cancelada ou com erro, o registro diz exatamente o que o app gravou.
            arquivos.GravarTexto(letra, RegistroDoPendrive.NomeDoArquivo,
                new RegistroDoPendrive(pedido.Catalogo.NomeDaVersao, relogio.Agora, gravados).ParaJson());
        }
    }

    private async Task<Resultado> CopiarAsync(
        PedidoDeMontagem pedido, char letra, IsoDoCatalogo iso, IProgress<AvisoDeProgresso>? progresso, CancellationToken cancelamento)
    {
        var total = iso.Tamanho.Bytes;
        var obtendo = new Progresso<long>(b => progresso?.Report(new AvisoDeProgresso(EtapaDaMontagem.Isos, iso.Arquivo, SituacaoDoArquivo.Obtendo, b, total)));
        obtendo.Report(0);
        var local = await obter.ExecutarAsync(iso, pedido.Catalogo.Origem(iso), obtendo, cancelamento);
        if (!local.Sucesso)
        {
            return Resultado.Falhou(local.Erro!.Codigo, local.Erro.Mensagem);
        }

        progresso?.Report(new AvisoDeProgresso(EtapaDaMontagem.Isos, iso.Arquivo, SituacaoDoArquivo.Copiando, 0, total, $"{iso.Arquivo}: SHA-256 confere com o publicado no Release"));
        var copiando = new Progresso<long>(b => progresso?.Report(new AvisoDeProgresso(EtapaDaMontagem.Isos, iso.Arquivo, SituacaoDoArquivo.Copiando, b, total)));
        var copia = await arquivos.CopiarAsync(local.Valor!, letra, iso.Arquivo, copiando, cancelamento);
        if (copia.Sucesso)
        {
            progresso?.Report(new AvisoDeProgresso(EtapaDaMontagem.Isos, iso.Arquivo, SituacaoDoArquivo.Copiado, total, total, $"{iso.Arquivo}: copiada para {letra}:"));
        }

        return copia;
    }

    private Resultado GravarMenu(char letra, string menu, IProgress<AvisoDeProgresso>? progresso)
    {
        var gravado = arquivos.GravarTexto(letra, ArquivoDoMenu, menu);
        if (!gravado.Sucesso)
        {
            return gravado;
        }

        var laudos = arquivos.CriarPasta(letra, PastaDeLaudos);
        if (laudos.Sucesso)
        {
            progresso?.Report(new AvisoDeProgresso(EtapaDaMontagem.Menu, Feito: 1, Total: 1, Linha: $"Menu BenchBoot gravado em {letra}:\\ventoy\\ventoy.json"));
        }

        return laudos;
    }

    private static ArquivoGerenciado Gerenciado(IsoDoCatalogo iso) => new(iso.Arquivo, iso.Tamanho, iso.Sha256);

    private static Erro SemEspaco(PlanoDeMontagem plano) => new(
        "montagem.sem-espaco",
        $"Faltam {plano.Falta.Bytes / (1024 * 1024)} MB no pendrive. Desmarque alguma ISO ou use um pendrive maior.");

    private static Resultado<ResumoDaMontagem> Falhou(Erro erro) => Resultado.Falhou<ResumoDaMontagem>(erro.Codigo, erro.Mensagem);

    /// <summary>Repassa o progresso na hora, na mesma thread (o <see cref="Progress{T}"/> do .NET posta depois).</summary>
    private sealed class Progresso<T>(Action<T> acao) : IProgress<T>
    {
        public void Report(T value) => acao(value);
    }
}
